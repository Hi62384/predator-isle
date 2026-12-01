using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text.Json;
using System.Threading;

namespace PredatorIsle.Terrain;

/// <summary>
/// Explicit, default-off characterization overlay. All worker observations use
/// only scalar CLR counters and the existing calling-thread CPU clock. This
/// type never stores terrain products, Godot objects, delegates or native IDs.
/// </summary>
internal sealed class TerrainWorkCharacterization
{
    internal const string EnvironmentName="PREDATOR_TERRAIN_CHARACTERIZATION";
    internal const string EnvironmentValue="transition-work-v1";
    internal static readonly bool Enabled=Environment.GetEnvironmentVariable(EnvironmentName)==EnvironmentValue;
    internal const string Prefix="TERRAIN_WORK_CHARACTERIZATION ";
    internal const int MaximumSnapshots=128,MaximumPublications=256,MaximumWorstTerrain=32;
    private static readonly JsonSerializerOptions JsonOptions=new(){PropertyNamingPolicy=JsonNamingPolicy.SnakeCaseLower};
    private static long nextStream;
    [ThreadStatic] private static Work? currentPublication;

    // Inclusive scopes are intentionally separate. Numerical stages are inside
    // NumericalSynchronous; normalization/witness scopes are inside Stitch,
    // which is inside PublicationTask. They must never be added together as CPU.
    internal enum Phase
    {
        NumericalSynchronous,SurfaceSamples,FilteredNormals,Collision,FeatureGeometry,
        FeatureOwnership,StructureGeometry,CoverageRemask,PhysicsFaces,OtherNumerical,
        NativePreparation,PublicationTask,Stitch,NormalizeBoundaries,WitnessEdgeCopy,
        WitnessBoundaryCopy,Count
    }
    internal static readonly string[] PhaseNames={
        "numerical_synchronous","surface_samples","filtered_normals","collision","feature_geometry",
        "feature_ownership","structure_geometry","coverage_remask","physics_faces","other_numerical",
        "native_preparation","publication_task","stitch","normalize_boundaries","witness_edge_copy",
        "witness_boundary_copy"
    };

    internal readonly record struct Stamp(long Clock,int Thread,long CpuTicks,long Allocated,
        long PauseTicks,int Gen0,int Gen1,int Gen2,long ReadWallTicks)
    {
        internal static Stamp Read()
        {
            long began=Stopwatch.GetTimestamp();
            int thread=Environment.CurrentManagedThreadId;
            long cpu=TerrainThreadCpuClock.ReadTicks(),allocated=GC.GetAllocatedBytesForCurrentThread();
            long pause=GC.GetTotalPauseDuration().Ticks;
            int gen0=GC.CollectionCount(0),gen1=GC.CollectionCount(1),gen2=GC.CollectionCount(2);
            long clock=Stopwatch.GetTimestamp();
            return new(clock,thread,cpu,allocated,pause,gen0,gen1,gen2,clock-began);
        }
    }
    internal struct Metric
    {
        public long Calls,WallTicks,CpuTicks,CpuSamples,CpuUnavailable,ThreadChanges,
            AllocatedBytes,AllocationSamples,AllocationUnavailable,GlobalPauseTicks,
            GlobalGen0,GlobalGen1,GlobalGen2,CounterReadCalls,CounterReadWallTicks;
        public long MaximumWallTicks,MaximumCpuTicks,InvalidWallIntervals;
        internal void Add(Stamp first,Stamp last)
        {
            Calls++;
            if(last.Clock<first.Clock)InvalidWallIntervals++;
            long wall=Math.Max(0,last.Clock-first.Clock);
            WallTicks+=wall;MaximumWallTicks=Math.Max(MaximumWallTicks,wall);
            bool same=first.Thread==last.Thread;
            if(!same)ThreadChanges++;
            if(same&&first.CpuTicks>=0&&last.CpuTicks>=first.CpuTicks)
            {long cpu=last.CpuTicks-first.CpuTicks;CpuTicks+=cpu;CpuSamples++;MaximumCpuTicks=Math.Max(MaximumCpuTicks,cpu);}
            else CpuUnavailable++;
            if(same&&last.Allocated>=first.Allocated)
            {AllocatedBytes+=last.Allocated-first.Allocated;AllocationSamples++;}
            else AllocationUnavailable++;
            // These process-global deltas may overlap scopes/threads. They are
            // correlation evidence, never attributed GC CPU or additive pauses.
            GlobalPauseTicks+=Math.Max(0,last.PauseTicks-first.PauseTicks);
            GlobalGen0+=Math.Max(0,last.Gen0-first.Gen0);
            GlobalGen1+=Math.Max(0,last.Gen1-first.Gen1);
            GlobalGen2+=Math.Max(0,last.Gen2-first.Gen2);
            CounterReadCalls+=2;CounterReadWallTicks+=first.ReadWallTicks+last.ReadWallTicks;
        }
        internal void Merge(Metric value)
        {
            InvalidWallIntervals+=value.InvalidWallIntervals;
            Calls+=value.Calls;WallTicks+=value.WallTicks;CpuTicks+=value.CpuTicks;CpuSamples+=value.CpuSamples;
            CpuUnavailable+=value.CpuUnavailable;ThreadChanges+=value.ThreadChanges;
            AllocatedBytes+=value.AllocatedBytes;AllocationSamples+=value.AllocationSamples;AllocationUnavailable+=value.AllocationUnavailable;
            GlobalPauseTicks+=value.GlobalPauseTicks;GlobalGen0+=value.GlobalGen0;GlobalGen1+=value.GlobalGen1;GlobalGen2+=value.GlobalGen2;
            CounterReadCalls+=value.CounterReadCalls;CounterReadWallTicks+=value.CounterReadWallTicks;
            MaximumWallTicks=Math.Max(MaximumWallTicks,value.MaximumWallTicks);MaximumCpuTicks=Math.Max(MaximumCpuTicks,value.MaximumCpuTicks);
        }
        internal object Report()=>new{
            calls=Calls,invalid_wall_intervals=InvalidWallIntervals,wall_ms=Milliseconds(WallTicks),maximum_wall_ms=Milliseconds(MaximumWallTicks),
            thread_cpu_ms=CpuTicks/(double)TimeSpan.TicksPerMillisecond,maximum_thread_cpu_ms=MaximumCpuTicks/(double)TimeSpan.TicksPerMillisecond,
            cpu_samples=CpuSamples,cpu_unavailable=CpuUnavailable,thread_changes=ThreadChanges,
            allocated_bytes=AllocatedBytes,allocation_samples=AllocationSamples,allocation_unavailable=AllocationUnavailable,
            overlapping_global_gc_pause_ms=GlobalPauseTicks/(double)TimeSpan.TicksPerMillisecond,
            overlapping_global_gc_counts=new[]{GlobalGen0,GlobalGen1,GlobalGen2},
            counter_endpoint_samples=CounterReadCalls,counter_endpoint_read_wall_ms=Milliseconds(CounterReadWallTicks)
        };
    }

    internal readonly struct Scope:IDisposable
    {
        private readonly Work? owner;
        private readonly Phase phase;
        private readonly Stamp began;
        private readonly Work? previous;
        private readonly bool publication;
        internal Scope(Work owner,Phase phase,bool publication=false)
        {
            this.owner=owner;this.phase=phase;this.publication=publication;
            previous=publication?currentPublication:null;
            if(publication)currentPublication=owner;
            began=owner.ReadStamp();
        }
        public void Dispose()
        {
            if(owner is null)return;
            Stamp ended=owner.ReadStamp();
            try
            {
                if(phase==Phase.NumericalSynchronous)owner.CloseStage(ended);
                owner.Metrics[(int)phase].Add(began,ended);
                if(phase==Phase.NumericalSynchronous)owner.NumericalEnd=ended.Clock;
                else if(phase==Phase.NativePreparation)owner.NativeEnd=ended.Clock;
                else if(phase==Phase.PublicationTask)owner.TaskEnd=ended.Clock;
            }
            finally{if(publication)currentPublication=previous;}
        }
    }
    internal readonly struct TaskLifetime:IDisposable
    {
        private readonly Work? owner;
        internal TaskLifetime(Work owner){this.owner=owner;owner.TaskEntry=Stopwatch.GetTimestamp();}
        public void Dispose(){if(owner is not null)owner.TaskEnd=Stopwatch.GetTimestamp();}
    }

    internal sealed class Work
    {
        internal readonly long Id,Generation,SourceRevision,Queued;
        internal readonly bool Publication;
        internal readonly int X,Y,Level,Resolution,InitialPlanCount;
        internal readonly Metric[] Metrics=new Metric[(int)Phase.Count];
        internal long TaskEntry,TaskEnd,NumericalStart,NumericalEnd,NativeQueued,NativeEntry,NativeEnd,
            FirstCollected,FinalCollected,ReadyAdmitted;
        internal long CounterReads,CounterReadWallTicks;
        internal long EdgeWitnessCopies,EdgeWitnessSamples,EdgeWitnessBytes,BoundaryWitnessCopies,BoundaryWitnessSamples,BoundaryWitnessBytes;
        internal long PrimaryHits,PrimaryMisses,BoundaryHits;
        internal long ExactEdgeHits=-1,ExactBoundaryHits=-1,RetainedWitnessBytes=-1;
        internal bool CacheObserved,Completed;
        internal int FinalPlanCount;
        private Phase stage;
        private Stamp stageStart;
        private bool stageActive;
        internal Work(long id,long generation,long revision,bool publication,int x,int y,int level,int resolution,int planCount)
        {Id=id;Generation=generation;SourceRevision=revision;Publication=publication;X=x;Y=y;Level=level;Resolution=resolution;InitialPlanCount=FinalPlanCount=planCount;Queued=Stopwatch.GetTimestamp();}
        internal Stamp ReadStamp(){var stamp=Stamp.Read();CounterReads++;CounterReadWallTicks+=stamp.ReadWallTicks;return stamp;}
        internal TaskLifetime EnterTask()=>new(this);
        internal Scope BeginNumerical(){NumericalStart=Stopwatch.GetTimestamp();return new(this,Phase.NumericalSynchronous);}
        internal void QueueNative(){NativeQueued=Stopwatch.GetTimestamp();}
        internal Scope BeginNative(){NativeEntry=Stopwatch.GetTimestamp();return new(this,Phase.NativePreparation);}
        internal Scope BeginPublication(){TaskEntry=Stopwatch.GetTimestamp();return new(this,Phase.PublicationTask,true);}
        internal void Collected(bool native)
        {long now=Stopwatch.GetTimestamp();if(native)FinalCollected=now;else FirstCollected=now;}
        internal void Admitted(){ReadyAdmitted=Stopwatch.GetTimestamp();}
        internal void MarkStage(string next)
        {
            Stamp now=ReadStamp();CloseStage(now);
            if(next=="complete")return;
            stage=next switch{
                "surface samples"=>Phase.SurfaceSamples,"filtered normals"=>Phase.FilteredNormals,
                "collision"=>Phase.Collision,"feature geometry"=>Phase.FeatureGeometry,
                "feature ownership"=>Phase.FeatureOwnership,"structure geometry"=>Phase.StructureGeometry,
                "coverage remask"=>Phase.CoverageRemask,"physics faces"=>Phase.PhysicsFaces,
                _=>Phase.OtherNumerical};
            stageStart=now;stageActive=true;
        }
        internal void CloseStage(Stamp now)
        {if(stageActive){Metrics[(int)stage].Add(stageStart,now);stageActive=false;}}
        internal void Cache(long hits,long misses,long boundary,long exactEdge,long exactBoundary,long witnessBytes,int finalPlanCount)
        {PrimaryHits=hits;PrimaryMisses=misses;BoundaryHits=boundary;ExactEdgeHits=exactEdge;ExactBoundaryHits=exactBoundary;RetainedWitnessBytes=witnessBytes;FinalPlanCount=finalPlanCount;CacheObserved=true;}
    }
    internal static Scope MeasurePublication(Phase phase)=>currentPublication is {} work?new Scope(work,phase):default;
    internal static void Witness(bool boundary,int samples,long bytes)
    {
        if(currentPublication is not {} work)return;
        if(boundary){work.BoundaryWitnessCopies++;work.BoundaryWitnessSamples+=samples;work.BoundaryWitnessBytes+=bytes;}
        else{work.EdgeWitnessCopies++;work.EdgeWitnessSamples+=samples;work.EdgeWitnessBytes+=bytes;}
    }

    private readonly long streamId=Interlocked.Increment(ref nextStream),origin=Stopwatch.GetTimestamp();
    private readonly Metric[] totals=new Metric[(int)Phase.Count];
    private readonly List<object> publications=new(),worstTerrain=new();
    private readonly List<long> worstScores=new();
    private readonly Dictionary<string,Timing> timings=new(StringComparer.Ordinal);
    private readonly Dictionary<string,long> outcomes=new(StringComparer.Ordinal);
    private readonly long initialProcessAllocated=GC.GetTotalAllocatedBytes(false);
    private readonly long initialPause=GC.GetTotalPauseDuration().Ticks;
    private readonly int[] initialCollections={GC.CollectionCount(0),GC.CollectionCount(1),GC.CollectionCount(2)};
    private long actualCounterReads,actualCounterReadWallTicks,terrainWithoutNative,terrainWithoutTaskEntry,publicationWithoutTaskEntry,terrainNotAdmitted;
    private long nextWork,terrainCompleted,publicationCompleted,publicationOmitted,snapshotCount,snapshotOmitted,
        bookkeepingTicks,bookkeepingAllocated,serializationTicks,serializationAllocated,
        totalEdgeCopies,totalEdgeSamples,totalEdgeBytes,totalBoundaryCopies,totalBoundarySamples,totalBoundaryBytes;
    private bool closed;
    internal static TerrainWorkCharacterization? Create()=>Enabled?new TerrainWorkCharacterization():null;
    internal Work QueueTerrain(long generation,long revision,int x,int y,int level,int resolution)
        =>Queue(generation,revision,false,x,y,level,resolution,0);
    internal Work QueuePublication(long generation,long revision,int count)
        =>Queue(generation,revision,true,0,0,-1,0,count);
    private Work Queue(long generation,long revision,bool publication,int x,int y,int level,int resolution,int count)
    {
        long before=Stopwatch.GetTimestamp(),allocated=GC.GetAllocatedBytesForCurrentThread();
        var work=new Work(++nextWork,generation,revision,publication,x,y,level,resolution,count);
        bookkeepingAllocated+=GC.GetAllocatedBytesForCurrentThread()-allocated;bookkeepingTicks+=Stopwatch.GetTimestamp()-before;
        return work;
    }
    internal void Complete(Work? work,string outcome)
    {
        if(work is null||work.Completed)return;
        long before=Stopwatch.GetTimestamp(),allocated=GC.GetAllocatedBytesForCurrentThread();
        work.Completed=true;
        actualCounterReads+=work.CounterReads;actualCounterReadWallTicks+=work.CounterReadWallTicks;
        if(work.FinalCollected==0)work.FinalCollected=before;
        for(int i=0;i<totals.Length;i++)totals[i].Merge(work.Metrics[i]);
        string result=(work.Publication?"publication:":"terrain:")+outcome;
        outcomes[result]=outcomes.GetValueOrDefault(result)+1;
        if(work.Publication)
        {
            publicationCompleted++;if(work.TaskEntry==0)publicationWithoutTaskEntry++;
            AddTiming("publication_queue_to_entry",work.Queued,work.TaskEntry);
            AddTiming("publication_end_to_collection",work.TaskEnd,work.FinalCollected);
            if(publications.Count<MaximumPublications)publications.Add(Row(work,outcome));
            else publicationOmitted++;
        }
        else
        {
            terrainCompleted++;if(work.NativeQueued==0)terrainWithoutNative++;if(work.TaskEntry==0)terrainWithoutTaskEntry++;if(work.ReadyAdmitted==0)terrainNotAdmitted++;
            AddTiming("terrain_queue_to_entry",work.Queued,work.TaskEntry);
            AddTiming("terrain_entry_to_synchronous_start",work.TaskEntry,work.NumericalStart);
            AddTiming("terrain_task_end_to_first_collection",work.TaskEnd,work.FirstCollected);
            if(work.NativeQueued!=0){AddTiming("native_queue_to_entry",work.NativeQueued,work.NativeEntry);
                AddTiming("native_end_to_final_collection",work.NativeEnd,work.FinalCollected);}
            AddTiming("terrain_queued_to_ready_admission",work.Queued,work.ReadyAdmitted);
            AddTiming("terrain_first_collection_to_native_queue",work.FirstCollected,work.NativeQueued);
            long score=work.FinalCollected-work.Queued;
            int slot=worstScores.Count<MaximumWorstTerrain?worstScores.Count:worstScores.IndexOf(worstScores.Min());
            if(slot==worstScores.Count){worstScores.Add(score);worstTerrain.Add(Row(work,outcome));}
            else if(score>worstScores[slot]){worstScores[slot]=score;worstTerrain[slot]=Row(work,outcome);}
        }
        totalEdgeCopies+=work.EdgeWitnessCopies;totalEdgeSamples+=work.EdgeWitnessSamples;totalEdgeBytes+=work.EdgeWitnessBytes;
        totalBoundaryCopies+=work.BoundaryWitnessCopies;totalBoundarySamples+=work.BoundaryWitnessSamples;totalBoundaryBytes+=work.BoundaryWitnessBytes;
        bookkeepingAllocated+=GC.GetAllocatedBytesForCurrentThread()-allocated;bookkeepingTicks+=Stopwatch.GetTimestamp()-before;
    }
    private sealed class Timing
    {
        internal long Count,Missing,Reversed,Total,Minimum=long.MaxValue,Maximum;
        internal void Add(long ticks){Count++;Total+=ticks;Minimum=Math.Min(Minimum,ticks);Maximum=Math.Max(Maximum,ticks);}
        internal object Report()=>new{count=Count,missing_endpoint_count=Missing,reversed_endpoint_count=Reversed,total_ms=Milliseconds(Total),minimum_ms=Count==0?0:Milliseconds(Minimum),maximum_ms=Milliseconds(Maximum)};
    }
    private void AddTiming(string name,long first,long last)
    {
        if(!timings.TryGetValue(name,out var value))timings[name]=value=new();
        if(first==0||last==0){value.Missing++;return;}
        if(last<first){value.Reversed++;return;}
        value.Add(last-first);
    }
    private object Row(Work work,string outcome)=>new{
        work_id=work.Id,kind=work.Publication?"publication":"terrain",generation=work.Generation,source_revision=work.SourceRevision,
        key=new[]{work.X,work.Y,work.Level},resolution=work.Resolution,outcome,
        initial_plan_count=work.InitialPlanCount,final_plan_count=work.FinalPlanCount,
        queued_ms=Relative(work.Queued),task_entry_ms=Relative(work.TaskEntry),task_end_ms=Relative(work.TaskEnd),
        numerical_start_ms=Relative(work.NumericalStart),numerical_end_ms=Relative(work.NumericalEnd),
        native_queued_ms=Relative(work.NativeQueued),native_entry_ms=Relative(work.NativeEntry),native_end_ms=Relative(work.NativeEnd),
        first_collected_ms=Relative(work.FirstCollected),final_collected_ms=Relative(work.FinalCollected),ready_admitted_ms=Relative(work.ReadyAdmitted),
        phases=PhaseRows(work.Metrics),cache_observed=work.CacheObserved,
        cache_cumulative=new{exact_cache_counters_available=work.ExactEdgeHits>=0,primary_hits=work.PrimaryHits,primary_misses=work.PrimaryMisses,boundary_hits=work.BoundaryHits,
            exact_edge_hits=work.ExactEdgeHits,exact_boundary_hits=work.ExactBoundaryHits,witness_payload_bytes=work.RetainedWitnessBytes},
        witness_copies=new{edge_count=work.EdgeWitnessCopies,edge_samples=work.EdgeWitnessSamples,edge_bytes=work.EdgeWitnessBytes,
            boundary_count=work.BoundaryWitnessCopies,boundary_samples=work.BoundaryWitnessSamples,boundary_bytes=work.BoundaryWitnessBytes}
    };
    private static Dictionary<string,object> PhaseRows(Metric[] metrics)
    {
        var rows=new Dictionary<string,object>(StringComparer.Ordinal);
        for(int i=0;i<metrics.Length;i++)if(metrics[i].Calls>0)rows[PhaseNames[i]]=metrics[i].Report();
        return rows;
    }
    private double? Relative(long clock)=>clock==0?null:Milliseconds(clock-origin);
    private static double Milliseconds(long ticks)=>ticks*1000.0/Stopwatch.Frequency;

    // Only the existing main-thread progress query calls this during the
    // workload (the fixed fixture queries at 500 ms and phase boundaries).
    // There is no new timer. A final shutdown record is labelled separately.
    // Serialization costs are reported by the following record (and final).
    internal void Observe(long engineMicroseconds,long generation,long revision,int requested,int ready,int published,
        int terrainJobs,bool publicationJob,long primaryHits,long primaryMisses,long boundaryHits,
        long exactEdge,long exactBoundary,long witnessBytes,bool final=false)
    {
        if(closed)return;
        long now=Stopwatch.GetTimestamp();
        if(!final&&snapshotCount>=MaximumSnapshots-1){snapshotOmitted++;return;}
        snapshotCount++;
        if(final)closed=true;
        long began=Stopwatch.GetTimestamp(),allocated=GC.GetAllocatedBytesForCurrentThread();
        double? processCpu=null;string? processIssue=null;
        try{using var process=Process.GetCurrentProcess();processCpu=process.TotalProcessorTime.TotalMilliseconds;}
        catch(Exception error)when(error is InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException)
        {processIssue=error.GetType().Name;}
        var pause=GC.GetTotalPauseDuration().Ticks;
        var context=new{
            schema_version=1,diagnostic="transition-work-v1",pid=Environment.ProcessId,stream_id=streamId,sequence=snapshotCount,
            phase=final?"shutdown_after_joins":"progress_query",engine_microseconds=engineMicroseconds,
            elapsed_ms=Milliseconds(now-origin),generation,source_revision=revision,requested,ready,published,
            terrain_jobs=terrainJobs,publication_job=publicationJob,completed_terrain_observations=terrainCompleted,
            completed_publication_observations=publicationCompleted,
            endpoint_availability=new{terrain_without_native_phase=terrainWithoutNative,terrain_without_task_entry=terrainWithoutTaskEntry,
                publication_without_task_entry=publicationWithoutTaskEntry,terrain_without_ready_admission=terrainNotAdmitted},
            thread_cpu_clock=TerrainThreadCpuClock.Source,process_cpu_ms=processCpu,process_cpu_issue=processIssue,
            process_allocated_bytes_since_stream_start=GC.GetTotalAllocatedBytes(false)-initialProcessAllocated,
            global_gc_pause_ms_since_stream_start=(pause-initialPause)/(double)TimeSpan.TicksPerMillisecond,
            global_gc_counts_since_stream_start=new[]{GC.CollectionCount(0)-initialCollections[0],GC.CollectionCount(1)-initialCollections[1],GC.CollectionCount(2)-initialCollections[2]},
            phases=PhaseRows(totals),timings=timings.ToDictionary(pair=>pair.Key,pair=>pair.Value.Report()),outcomes=new Dictionary<string,long>(outcomes),
            cache_cumulative=new{exact_cache_counters_available=exactEdge>=0,primary_hits=primaryHits,primary_misses=primaryMisses,boundary_hits=boundaryHits,
                exact_edge_hits=exactEdge,exact_boundary_hits=exactBoundary,witness_payload_bytes=witnessBytes},
            witness_copies=new{edge_count=totalEdgeCopies,edge_samples=totalEdgeSamples,edge_bytes=totalEdgeBytes,
                boundary_count=totalBoundaryCopies,boundary_samples=totalBoundarySamples,boundary_bytes=totalBoundaryBytes},
            overhead=new{actual_worker_counter_reads=actualCounterReads,actual_worker_counter_read_wall_ms=Milliseconds(actualCounterReadWallTicks),main_bookkeeping_wall_ms=Milliseconds(bookkeepingTicks),main_bookkeeping_allocated_bytes=bookkeepingAllocated,
                prior_snapshot_wall_ms=Milliseconds(serializationTicks),prior_snapshot_allocated_bytes=serializationAllocated,
                current_snapshot_not_yet_measured=true},
            bounds=new{maximum_snapshots=MaximumSnapshots,snapshot_omissions=snapshotOmitted,maximum_publications=MaximumPublications,
                publication_omissions=publicationOmitted,maximum_worst_terrain=MaximumWorstTerrain,
                terrain_rows_omitted_from_worst_set=Math.Max(0,terrainCompleted-worstTerrain.Count)},
            // Complete scalar records only at terminal flush; progress snapshots
            // carry aggregates and queue/counter context, not growing histories.
            publication_rows=final?publications.ToArray():Array.Empty<object>(),
            worst_terrain_rows=final?worstTerrain.ToArray():Array.Empty<object>(),
            scope="Diagnostic only; unchanged 420 m fixture/strict native limits. Ready admission follows any required native collision work and main-thread collection. Queue/start/end timestamps are wall time. CPU and allocation require the same synchronous thread. Publication_task includes Stitch; Stitch includes normalization and witness scopes; do not add inclusive scopes. Global GC deltas overlap threads/scopes and are not attributed GC CPU. Process CPU includes cave/native/JIT/GC and other work outside these terrain scopes. Measurements include counter/scope bookkeeping and existing terrain-thread-cpu diagnostics; reported counter-read/main/snapshot overhead is partial and must not be subtracted to manufacture an uninstrumented result. Shutdown records occur after joins and are outside the workload interval."
        };
        string json=JsonSerializer.Serialize(context,JsonOptions);
        if(System.Text.Encoding.UTF8.GetByteCount(json)>1024*1024)
            Console.WriteLine(Prefix+JsonSerializer.Serialize(new{schema_version=1,diagnostic="transition-work-v1",stream_id=streamId,
                sequence=snapshotCount,phase=final?"shutdown_after_joins":"progress_query",incomplete=true,issue="snapshot-exceeds-one-MiB"},JsonOptions));
        else Console.WriteLine(Prefix+json);
        serializationAllocated+=GC.GetAllocatedBytesForCurrentThread()-allocated;serializationTicks+=Stopwatch.GetTimestamp()-began;
    }
}
