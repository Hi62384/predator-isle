using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace PredatorIsle.Terrain;

/// <summary>
/// Numerical ring streaming. The host supplies the shared terrain/cave worker allowance and
/// publishes a complete hidden GPU/collision cut only after its own safety checks succeed.
/// </summary>
public sealed class TerrainRingStream : IDisposable
{
    private const int PriorityLayerCount=3;
    internal readonly record struct Key(TerrainRingLayout.Patch Patch,int Resolution,long SourceRevision);
    private sealed class BuildProgress
    {
        public string Stage="queued";
        public readonly Dictionary<string,double> Milliseconds=new();
        public readonly Dictionary<string,long> Allocations=new();
        private ulong start;
        private long allocationStart;
        private long stageAllocationStart;
        public long AllocatedBytes;
        public long CanonicalEvaluations;
        public long GpuSampleHits;
        public int GpuSamples;
        public bool GpuRejected;
        public bool ReusedNumericalProducts;
        public double GpuPreparationMilliseconds;
        public double GpuMaximumHeightError;
        public Vector3[] GroundFaces=Array.Empty<Vector3>();
        public bool GroundFacesCaptured;
        public void CaptureGroundFaces(Vector3[] faces){GroundFaces=faces;GroundFacesCaptured=true;}
        public double PhysicsMainAssignmentMilliseconds;
        public ConcavePolygonShape3D? UnpublishedShape;
        public TerrainPhysicsPreparation? PhysicsPreparation;
        public void Mark(string next)
        {
            ulong now=Time.GetTicksUsec();long allocated=GC.GetAllocatedBytesForCurrentThread();
            if(start!=0)
            {
                Milliseconds[Stage]=Milliseconds.GetValueOrDefault(Stage)+(now-start)/1000.0;
                Allocations[Stage]=Allocations.GetValueOrDefault(Stage)+allocated-stageAllocationStart;
            }
            else allocationStart=allocated;
            start=now;stageAllocationStart=allocated;Volatile.Write(ref Stage,next);
        }
        public void Finish(){Mark("complete");AllocatedBytes=GC.GetAllocatedBytesForCurrentThread()-allocationStart;}
    }
    private readonly Dictionary<string,double> stageMilliseconds=new();
    private readonly Dictionary<string,long> stageAllocations=new();
    private long allocatedWorkerBytes,completedJobs,gpuSamples,gpuSampleHits,gpuRejected,reusedNumericalProducts;
    private double gpuPreparationMilliseconds,gpuMaximumHeightError,physicsMainAssignmentMilliseconds;
    private double workerRegistrationMilliseconds,builderSetupMilliseconds;
    private readonly Queue<double> completionLatencyMilliseconds=new();
    private readonly record struct PublicationTiming(ulong Requested,ulong Ready=0,
        double GenerationMilliseconds=0,bool CacheHit=false,bool NumericalReuse=false);
    private readonly record struct PublishedTiming(Vector3I Key,long SourceRevision,long Generation,
        double GenerationMilliseconds,double ReadyMilliseconds,double RequestedMilliseconds,
        bool CacheHit,bool NumericalReuse);
    // One scalar record per currently missing owner, and a bounded completed
    // history. Godot diagnostic dictionaries are built only when requested.
    private readonly Dictionary<Key,PublicationTiming> publicationTimings=new();
    private readonly Queue<PublishedTiming> publicationLatency=new();
    private readonly record struct SchedulingEvent(ulong Time,long Generation,Vector3I Key,string Event,double Distance,int Tier,string Reason);
    private readonly Queue<SchedulingEvent> schedulingHistory=new();
    internal bool CaptureSchedulingHistory{get;set;}
    private void RecordScheduling(Key key,string kind,string reason)
    {
        if(!CaptureSchedulingHistory)return;
        if(schedulingHistory.Count>=1024)schedulingHistory.Dequeue();
        schedulingHistory.Enqueue(new(Time.GetTicksUsec(),generation,key.Patch.Key,kind,
            Math.Sqrt(LiveDistance(key.Patch)),Priority(key).Tier,reason));
    }
    internal Godot.Collections.Array SchedulingHistory()
    {
        var result=new Godot.Collections.Array();
        foreach(var item in schedulingHistory)
            result.Add(new Godot.Collections.Dictionary
            {
                ["time_usec"]=(long)item.Time,["generation"]=item.Generation,["key"]=item.Key,
                ["event"]=item.Event,["distance_metres"]=item.Distance,["tier"]=item.Tier,["reason"]=item.Reason
            });
        return result;
    }
    private readonly List<TerrainPhysicsPreparation> physicsPreparations=new();
    private (TerrainRingResidency.Window Window,long Revision,int Resolution)? outerTimingIdentity;
    private readonly Dictionary<Vector3I,(ulong Started,ulong Completed,int Ordinal)> outerTimings=new();
    private readonly Dictionary<Vector3I,double> outerStartDistances=new();
    private int outerStarts,outerCoreStartCount;
    private ulong outerCoreReady;
    private int OuterDistanceLayer(TerrainRingLayout.Patch patch)=>requested?.Residency is {} state&&patch.Key.Z==3
        ?TerrainRingResidency.DistanceLayer(new(patch.Key.X,patch.Key.Y),state.Far.Anchor):0;
    internal Godot.Collections.Dictionary OuterLayerProgress
    {
        get
        {
            var layers=new Godot.Collections.Array();
            if(requested?.Residency is not null)
            foreach(var group in requested.Patches.Where(p=>p.Key.Z==3).GroupBy(OuterDistanceLayer).OrderBy(g=>g.Key))
            {
                var records=group.Select(p=>outerTimings.GetValueOrDefault(p.Key)).ToArray();
                layers.Add(new Godot.Collections.Dictionary
                {
                    ["distance_layer"]=group.Key,["chunk_metres"]=group.First().Size,["requested"]=group.Count(),
                    ["ready"]=group.Count(IsReady),["active_jobs"]=group.Count(p=>jobs.ContainsKey(KeyFor(p))),
                    ["first_started_usec"]=records.Where(r=>r.Started>0).Select(r=>(long)r.Started).DefaultIfEmpty(0).Min(),
                    ["first_start_ordinal"]=records.Where(r=>r.Ordinal>0).Select(r=>r.Ordinal).DefaultIfEmpty(0).Min(),
                    ["last_completed_usec"]=records.Select(r=>(long)r.Completed).DefaultIfEmpty(0).Max()
                });
            }
            var starts=new Godot.Collections.Array();
            foreach(var entry in outerTimings.OrderBy(pair=>pair.Value.Ordinal))
                starts.Add(new Godot.Collections.Dictionary{["key"]=entry.Key,["ordinal"]=entry.Value.Ordinal,
                    ["distance_metres"]=outerStartDistances.GetValueOrDefault(entry.Key)});
            return new(){["layers"]=layers,["starts"]=starts,["inner_three_ready_usec"]=(long)outerCoreReady,
                ["starts_when_inner_three_ready"]=outerCoreStartCount,["total_starts"]=outerStarts};
        }
    }
    public Godot.Collections.Dictionary Profile
    {
        get
        {
            var stages=new Godot.Collections.Dictionary();
            foreach(var pair in stageMilliseconds)stages[pair.Key]=pair.Value;
            var allocations=new Godot.Collections.Dictionary();
            foreach(var pair in stageAllocations)allocations[pair.Key]=pair.Value;
            return new Godot.Collections.Dictionary
            {
                ["worker_stage_ms"]=stages,["worker_stage_allocated_bytes"]=allocations,
                ["managed_worker_allocated_bytes"]=allocatedWorkerBytes,
                ["completed_jobs"]=completedJobs,["fresh_surface_builds"]=completedJobs-reusedNumericalProducts,
                ["reused_surface_builds"]=reusedNumericalProducts,["cancelled_jobs"]=CancelledJobs,
                ["gpu_generated_samples"]=gpuSamples,["gpu_sample_cache_hits"]=gpuSampleHits,
                ["gpu_rejected_batches"]=gpuRejected,["gpu_preparation_ms"]=gpuPreparationMilliseconds,
                ["gpu_maximum_checked_height_error"]=gpuMaximumHeightError,
                ["main_worker_registration_ms"]=workerRegistrationMilliseconds,
                ["main_builder_setup_ms"]=builderSetupMilliseconds,
                ["physics_main_assignment_ms"]=physicsMainAssignmentMilliseconds,
                ["physics_native_build_ms"]=physicsPreparations.Sum(p=>p.Milliseconds),
                ["physics_native_builds"]=physicsPreparations.Sum(p=>p.Completed),
                ["physics_native_active"]=physicsPreparations.Count(p=>p.IsPreparing),
                ["physics_preparation_spaces"]=physicsPreparations.Count,
                ["transition_scratch_bytes"]=transitionCache.BoundaryScratchBytes,
                ["incremental_boundary_skips"]=transitionCache.IncrementalBoundarySkips,
                ["incremental_seam_skips"]=transitionCache.IncrementalSeamSkips,
                ["preserved_publications"]=preservedPublications,["rejected_publication_rebases"]=rejectedRebases,
                ["independent_publications"]=IndependentPublications,["independent_rejections"]=IndependentRejections,
                ["flight_interest_active"]=flightWindow is not null,["flight_queue_patches"]=flightQueue.Count,
                ["flight_focus"]=FlightFocus,["flight_velocity"]=flightVelocity,
                ["outer_distance_layers"]=OuterLayerProgress,["recovered_canonical_patches"]=RecoveredCanonicalPatches,
                ["recent_completion_latency_ms"]=completionLatencyMilliseconds.ToArray(),
                ["recent_publication_latency_ms"]=publicationLatency.Select(p=>p.ReadyMilliseconds).ToArray(),
                ["recent_chunk_latencies"]=PublicationLatencySnapshot(),
                ["generation_latency_includes_native_collision"]=true,
                ["publication_latency_endpoint"]="main-thread visible mesh and collision activation"
            };
        }
    }
    private Godot.Collections.Array PublicationLatencySnapshot()
    {
        var result=new Godot.Collections.Array();
        foreach(var timing in publicationLatency)
            result.Add(new Godot.Collections.Dictionary
            {
                ["key"]=timing.Key,["source_revision"]=timing.SourceRevision,["generation"]=timing.Generation,
                ["generation_ms"]=timing.GenerationMilliseconds,["ready_to_publication_ms"]=timing.ReadyMilliseconds,
                ["requested_to_publication_ms"]=timing.RequestedMilliseconds,
                ["cache_hit"]=timing.CacheHit,["numerical_reuse"]=timing.NumericalReuse
            });
        return result;
    }
    private void RecordReady(Key key,ulong now,double elapsed,bool cached,bool reused)
    {
        RecordScheduling(key,"ready",cached?"cached product":reused?"reused numerical lattice":"generation and native preparation complete");
        if(publicationTimings.TryGetValue(key,out var timing))
            publicationTimings[key]=timing with{Ready=now,GenerationMilliseconds=elapsed,CacheHit=cached,NumericalReuse=reused};
    }
    // The scene host calls this after both visibility and collision activation.
    // Standalone stream consumers use Acknowledge's default publication contract.
    internal void RecordPublishedVisibility()
    {
        if(committed is null)return;
        ulong now=Time.GetTicksUsec();lastPublication=now;
        foreach(var patch in committed.Patches)
        {
            var key=KeyFor(patch);
            if(!publicationTimings.Remove(key,out var timing)||timing.Ready==0)continue;
            if(publicationLatency.Count==256)publicationLatency.Dequeue();
            RecordScheduling(key,"published","visible scene and collision activation");
            publicationLatency.Enqueue(new(patch.Key,revision,generation,timing.GenerationMilliseconds,
                (now-timing.Ready)/1000.0,(now-timing.Requested)/1000.0,timing.CacheHit,timing.NumericalReuse));
        }
    }
    private sealed record Job(Key Key,TerrainMeshBuilder Builder,CancellationTokenSource Cancellation,Task<TerrainRingMeshGeometry.Data> Task,ulong Started,BuildProgress Progress,bool NativePrepared=false);
    private sealed record Cached(TerrainRingMeshGeometry.Data Data,long Bytes,LinkedListNode<Key> Order);
    private readonly TerrainRingMeshGeometry geometry;
    internal TerrainGpuPreparation? GpuPreparation{get;set;}
    private readonly TerrainRingTransitions.Cache transitionCache=new(){Incremental=true};
    private TerrainSharedSamples sharedSamples=new();
    private TerrainRingGround.Cache groundCells=new();
    internal long GroundCellCacheHits=>groundCells.Hits;
    internal long GroundCellCacheMisses=>groundCells.Misses;
    internal long GroundCellCacheBytes=>groundCells.Bytes;
    public bool ShareSamples {get;set;}=true;
    public bool GpuGrids{get;set;}
    public bool GenerateShapeRefinement
    {
        get=>geometry.GenerateShapeRefinement;
        set=>geometry.GenerateShapeRefinement=value;
    }
    public long SharedSampleHits=>sharedSamples.Hits;
    public long SharedSampleMisses=>sharedSamples.Misses;
    private long canonicalEvaluations;
    public long CanonicalEvaluations=>canonicalEvaluations;
    private readonly Dictionary<Key,Job> jobs=new();
    private readonly Dictionary<Key,TerrainRingMeshGeometry.Data> ready=new();
    private readonly Dictionary<Key,Cached> cache=new();
    private readonly LinkedList<Key> lru=new();
    private readonly Queue<(long Revision,TerrainMeshBuilder Builder)> idle=new();
    // Ring workers are managed RefCounted scripts. Geometry helpers still
    // use some native Get/Call/Callable bridges (including reference paths).
    // Keep a native ref for the whole pool lifetime, so temporary Variants
    // and their finalizers cannot toggle an active builder's GCHandle between
    // weak and strong ownership while its numerical task is reading it.
    // Only the main-thread pool owns these leases; no worker adds/releases one.
    private readonly Dictionary<TerrainMeshBuilder,Variant> workerReferences=new(ReferenceEqualityComparer.Instance);
    internal int RetainedWorkerCount=>workerReferences.Count;
    internal bool StableWorkerOwnership=>workerReferences.Count==jobs.Count+idle.Count&&
        workerReferences.Keys.All(builder=>GodotObject.IsInstanceValid(builder)&&builder.GetReferenceCount()>=2);

    private TerrainMeshBuilder AcquireBuilder(Func<TerrainMeshBuilder> createBuilder)
    {
        if(idle.TryDequeue(out var entry))return entry.Builder;
        var builder=createBuilder();
        try
        {
            var reference=Variant.From(builder);
            try{workerReferences.Add(builder,reference);}
            catch{reference.Dispose();throw;}
            return builder;
        }
        catch{builder.Dispose();throw;}
    }
    // All callers have joined the numerical/native continuation, or never
    // dispatched it. Drop the private native ref while the wrapper is still
    // alive, then dispose the exclusively owned builder and its settings scope.
    private void ReleaseBuilder(TerrainMeshBuilder builder)
    {
        try{if(workerReferences.Remove(builder,out var reference))reference.Dispose();}
        finally{builder.Dispose();}
    }
    private readonly HashSet<Key> wanted=new();
    private readonly Dictionary<Vector3I,Key> wantedByTile=new();
    // Intermediate coverage masks are not part of the canonical requested
    // layout. They have a bounded, separately pinned worker/ready inventory.
    private readonly Dictionary<Key,TerrainLocalPublication.CellTransfer> transfers=new();
    private readonly Dictionary<Key,TerrainRingMeshGeometry.Data> transferReady=new();
    private (long Generation,int Ready,TerrainRingLayout.Plan? Published,long EntranceVersion,long SurfaceRevision)? transferScan;
    private long transferRevision;
    internal long CellTransfersPublished{get;private set;}
    internal int PendingCellTransfers=>transfers.Count;
    internal int ReadyCellTransfers=>transfers.Keys.Count(HasTransferProduct);
    private bool WorkWanted(Key key)=>wanted.Contains(key)||transfers.ContainsKey(key);
    private bool HasTransferProduct(Key key)=>ready.ContainsKey(key)||!wanted.Contains(key)&&transferReady.ContainsKey(key);

    // A temporary parent remask can become an exact canonical owner on a
    // later request. Its pinned transfer product must then live in ready,
    // not merely satisfy the temporary-transfer queue's completion test.
    private void PromoteCanonicalTransfer(Key key)
    {
        if(!wanted.Contains(key)||!transferReady.Remove(key,out var product))return;
        if(ready.TryAdd(key,product))RecordReady(key,Time.GetTicksUsec(),0,true,true);
    }

    internal long RecoveredCanonicalPatches{get;private set;}

    // Requests and transfer retirement may race logically with completed
    // numerical products, although all inventory changes run on this thread.
    // If the queue drains before the exact requested set is ready, restore
    // missing obligations from immutable products or the ordinary work queue.
    // Run only at quiescence; never scan the horizon on every active frame.
    internal int ReconcileIdleCanonicalWork()
    {
        if(requested is null||IsCoverageComplete||LastError.Length>0||jobs.Count!=0||
            pending.Count!=0||ready.Count>=wanted.Count)return 0;
        int recovered=0;
        foreach(var key in wanted)
        {
            if(ready.ContainsKey(key))continue;
            PromoteCanonicalTransfer(key);
            if(!ready.ContainsKey(key))
            {
                if(flightReady.TryGetValue(key,out var flight))
                {ready[key]=flight;RecordReady(key,Time.GetTicksUsec(),0,true,true);}
                else if(cache.TryGetValue(key,out var cached))
                {ready[key]=cached.Data;Touch(cached);RecordReady(key,Time.GetTicksUsec(),0,true,true);}
                else pending.Add(key);
            }
            recovered++;
        }
        if(recovered>0){RecoveredCanonicalPatches+=recovered;SortPending();}
        return recovered;
    }

    private readonly HashSet<Key> prefetch=new();
    private readonly HashSet<Key> prefetched=new();
    public int PrefetchPatches=>prefetch.Count;
    public long PrefetchCompletions{get;private set;}
    public long PrefetchHits{get;private set;}
    public double NearBuildSeconds{get;private set;}=.15;
    private readonly List<Key> pending=new();
    private TerrainRingLayout.Plan? requested,committed;
    private Vector2 liveFocus;
    private long priorityRevision,rankedPriorityRevision=-1;
    private long dependencyGeneration=-1,dependencyEntranceVersion=-1;
    private TerrainRingLayout.Plan? dependencyCommitted;
    private bool dependencyAdditive;
    private Dictionary<TerrainRingLayout.Patch,int> dependencyGroups=new();
    private HashSet<TerrainRingLayout.Patch>[] entranceGroups=Array.Empty<HashSet<TerrainRingLayout.Patch>>();
    private TerrainPublicationDependencies.Workspace? dependencyWorkspace;
    private readonly Dictionary<Key,TerrainWorkPriority> priorities=new();
    private readonly HashSet<Key> essentialSurfaceOwners=new();
    private readonly HashSet<Key> essentialSurfaceWork=new();
    private Rect2[] requiredSurfaceRegions=Array.Empty<Rect2>();
    private readonly HashSet<Vector2I> urgentCaveRims=new();
    private readonly HashSet<Vector3I> foregroundEntranceRimOwners=new();
    private readonly HashSet<Vector2I> foregroundEntranceRimPreviews=new();
    private long requiredSurfaceRevision,essentialSurfaceRevision=-1,essentialGeneration=-1,essentialEntranceVersion=-1;
    private Dictionary<TerrainRingLayout.Patch,int>? essentialDependencyGroups;
    internal void RequireSurfaceRegions(Rect2[] regions)
    {
        if(requiredSurfaceRegions.AsSpan().SequenceEqual(regions))return;
        requiredSurfaceRegions=regions;requiredSurfaceRevision++;priorityRevision++;
    }
    internal void RequireForegroundEntranceRimOwners(IReadOnlyCollection<Vector3I> owners,
        IReadOnlyCollection<Vector2I>? previews=null)
    {
        previews??=Array.Empty<Vector2I>();
        bool previewsChanged=!foregroundEntranceRimPreviews.SetEquals(previews);
        if(!previewsChanged&&foregroundEntranceRimOwners.SetEquals(owners))return;
        foregroundEntranceRimOwners.Clear();foregroundEntranceRimOwners.UnionWith(owners);
        if(previewsChanged)
        {
            foregroundEntranceRimPreviews.Clear();
            foregroundEntranceRimPreviews.UnionWith(previews);
            FlightProductRevision++;
        }
        priorityRevision++;requiredSurfaceRevision++;
    }
    // Pending, unpublished cuts have actual publication dependencies.
    // Keep them separate from the retained/predictive surface region set:
    // a published distant cave must not displace ordinary nearby work.
    private Rect2[] pendingEntranceRegions=Array.Empty<Rect2>();
    internal void RequirePendingEntranceRegions(Rect2[] regions)
    {
        if(pendingEntranceRegions.AsSpan().SequenceEqual(regions))return;
        pendingEntranceRegions=regions;requiredSurfaceRevision++;priorityRevision++;
    }
    internal void RequireUrgentCaveRims(IEnumerable<Vector2I> cells)
    {
        var next=cells.ToHashSet();
        if(urgentCaveRims.SetEquals(next))return;
        urgentCaveRims.Clear();urgentCaveRims.UnionWith(next);
        priorityRevision++;requiredSurfaceRevision++;
    }
    private readonly Dictionary<TerrainRingLayout.Patch,Rect2[]> priorityRegions=new();
    private readonly Dictionary<TerrainRingLayout.Patch,int> coverageTiers=new();
    private ulong lastPublication;
    internal Vector2 PriorityFocus=>liveFocus;
    internal void UpdateFocus(Vector2 focus)
    {
        if(!focus.IsFinite()||focus==liveFocus)return;
        liveFocus=focus;priorityRevision++;
    }
    private void EnsureDependencies()
    {
        if(requested is null)return;
        bool sameRequest=dependencyGeneration==generation;
        bool sameEntrances=dependencyEntranceVersion==EntranceSupportVersion;
        if(sameRequest&&sameEntrances&&ReferenceEquals(dependencyCommitted,committed))return;
        bool additive=committed is null||committedSourceRevision==revision&&
            committed.Patches.All(p=>wanted.Contains(KeyFor(p)));
        // Startup only adds owners from one disjoint requested cut. Its
        // dependency graph does not change whenever another tile appears.
        if(sameRequest&&sameEntrances&&dependencyAdditive&&additive)
        {dependencyCommitted=committed;return;}
        if(!sameRequest||!sameEntrances)
        {
            entranceGroups=TerrainPublicationDependencies.EntranceGroups(requested.Patches,EntranceSupport);
            dependencyWorkspace=new TerrainPublicationDependencies.Workspace(requested.Patches,entranceGroups);
        }
        dependencyWorkspace??=new TerrainPublicationDependencies.Workspace(requested.Patches,entranceGroups);
        dependencyGroups=dependencyWorkspace.Build(committedSourceRevision==revision
            ?committed?.Patches??Array.Empty<TerrainRingLayout.Patch>():Array.Empty<TerrainRingLayout.Patch>());
        if(!sameRequest)
        {
            priorityRegions.Clear();coverageTiers.Clear();
            foreach(var patch in requested.Patches)
            {
                if(!patch.Hole.Empty)priorityRegions[patch]=patch.OwnedRegions();
                // A replacement closure cannot remove an old cover until all
                // successors are ready. Unready owners retain this coverage
                // classification throughout the same requested generation.
                if(patch.Key.Z>=PriorityLayerCount)coverageTiers[patch]=PriorityTier(patch,requested,committed);
            }
        }
        dependencyGeneration=generation;dependencyCommitted=committed;dependencyAdditive=additive;
        dependencyEntranceVersion=EntranceSupportVersion;priorityRevision++;
    }
    private double LiveDistance(TerrainRingLayout.Patch patch)
    {
        priorityRegions.TryGetValue(patch,out var regions);
        double distance=DistanceTo(patch,liveFocus,regions);
        if(requested is not null)foreach(var interest in requested.CollisionInterests)
            distance=Math.Min(distance,DistanceTo(patch,interest,regions));
        return distance;
    }
    private bool RequiredSurfaceSupport(TerrainRingLayout.Patch patch)
    {
        if(foregroundEntranceRimOwners.Contains(patch.Key)||EntranceSupport?.Invoke(patch)==true)return true;
        return IntersectsOwnedSurface(patch,requiredSurfaceRegions)||
            IntersectsOwnedSurface(patch,pendingEntranceRegions);
    }
    private bool PendingEntranceSupport(TerrainRingLayout.Patch patch)
        =>IntersectsOwnedSurface(patch,pendingEntranceRegions);
    private bool IntersectsOwnedSurface(TerrainRingLayout.Patch patch,Rect2[] regions)
    {
        if(regions.Length==0)return false;
        var origin=new Vector2((float)patch.OriginX,(float)patch.OriginZ);
        var envelope=new Rect2(origin,Vector2.One*(float)patch.Size);
        foreach(var required in regions)
        {
            if(!envelope.Intersects(required))continue;
            if(patch.Hole.Empty)return true;
            if(!priorityRegions.TryGetValue(patch,out var owned))owned=patch.OwnedRegions();
            foreach(var region in owned)
                if(new Rect2(region.Position+origin,region.Size).Intersects(required))return true;
        }
        return false;
    }
    private TerrainWorkPriority BasePriority(Key key,bool requestedWork,bool? requiredSupport=null)
    {
        double distance=LiveDistance(key.Patch);
        if(requestedWork||flightQueue.Contains(key))
        {
            bool contains=key.Patch.Contains(liveFocus.X,liveFocus.Y);
            if(!contains&&requested is not null)
                foreach(var point in requested.CollisionInterests)
                    if(key.Patch.Contains(point.X,point.Y)){contains=true;break;}
            if(contains)return new(0,0);
            if(key.Patch.Key.Z==0&&foregroundEntranceRimPreviews.Contains(new(key.Patch.Key.X,key.Patch.Key.Y)))
                return new(1,Math.Min(distance,Math.Pow((requested?.BaseSize??32)*.5,2)));
            // Preserve tier zero for the actual player footprint, but let
            // the first mouth's exact missing canonical owners (including a
            // coarse parent) run before unrelated near/middle ring work.
            if(requestedWork&&foregroundEntranceRimOwners.Contains(key.Patch.Key))
                return new(1,Math.Min(distance,Math.Pow(requested?.BaseSize??32,2)));
            if(key.Patch.Key.Z==0&&urgentCaveRims.Contains(new Vector2I(key.Patch.Key.X,key.Patch.Key.Y)))
                return new(1,Math.Min(distance,Math.Pow(requested?.BaseSize??32,2)));
            if(distance<=Math.Pow((requested?.BaseSize??32)*2,2))return new(1,distance);
            // Fine support for an already known entrance must be ready before
            // its cave edge is fitted against a distant coarse parent. The
            // camera footprint remains tier zero; other rim work competes with
            // the near ring instead of waiting for an observed large correction.
            if(key.Patch.Key.Z==0&&(requiredSupport??RequiredSurfaceSupport(key.Patch)))
                return new(1,Math.Min(distance,Math.Pow((requested?.BaseSize??32)*2,2)));
            // A long walking portal can span beyond the fine ring. A
            // missing coarse rim owner is just as mandatory as a fine one.
            // Promote only its real owned footprint, not its hole or the
            // entire replacement component. Camera ground remains tier 0.
            if(requestedWork&&key.Patch.Key.Z>0&&PendingEntranceSupport(key.Patch))
                return new(1,Math.Min(distance,Math.Pow((requested?.BaseSize??32)*2,2)));
            // A requested middle tile can also be the forward flight preview.
            // Do not let its requested status demote it behind an endless
            // supply of farther near-ring work; immediate ground/rim stays
            // in tier 0/1.
            if(sprinting&&key.Patch.Key.Z==2&&flightQueue.Contains(key))
                return new(2,Math.Min(distance,Math.Pow((requested?.BaseSize??32)*4,2)));
            if(requestedWork&&(requiredSupport??RequiredSurfaceSupport(key.Patch)))return new(3,distance);
            if(requestedWork&&key.Patch.Key.Z<PriorityLayerCount)
                return new(2,distance);
            if(!requestedWork)return new(4,distance);
            return new(coverageTiers.GetValueOrDefault(key.Patch,1)==2?6:5,distance);
        }
        return new(4,distance);
    }
    private void EnsureEssentialSurfaceWork()
    {
        if(essentialGeneration==generation&&essentialEntranceVersion==EntranceSupportVersion&&
            essentialSurfaceRevision==requiredSurfaceRevision&&ReferenceEquals(essentialDependencyGroups,dependencyGroups))return;
        essentialSurfaceOwners.Clear();essentialSurfaceWork.Clear();
        var groups=new HashSet<int>();
        foreach(var key in wanted)
            if(RequiredSurfaceSupport(key.Patch))
            {
                essentialSurfaceOwners.Add(key);
                if(dependencyGroups.TryGetValue(key.Patch,out int group))groups.Add(group);
            }
        // A mixed component can inherit ordinary near priority 2 from one
        // child. Its essential parent/rim still runs when the horizon is parked.
        foreach(var key in wanted)
            if(dependencyGroups.TryGetValue(key.Patch,out int group)&&groups.Contains(group))essentialSurfaceWork.Add(key);
        essentialGeneration=generation;essentialEntranceVersion=EntranceSupportVersion;
        essentialSurfaceRevision=requiredSurfaceRevision;essentialDependencyGroups=dependencyGroups;
    }
    private void EnsurePriorities()
    {
        EnsureDependencies();
        if(rankedPriorityRevision==priorityRevision)return;
        // Geometry/support membership changes with owners and mouth demand,
        // not each sub-cell movement. Only distances are reranked live.
        EnsureEssentialSurfaceWork();priorities.Clear();
        // Ownership components describe publication barriers, not a numerical
        // priority. Promoting every member to the closest member's rank can
        // put a distant remask ahead of genuinely missing nearby ground.
        // Essential cave components remain eligible in deferred mode.
        foreach(var key in wanted)
            priorities[key]=BasePriority(key,true,essentialSurfaceOwners.Contains(key));
        rankedPriorityRevision=priorityRevision;
    }
    private TerrainWorkPriority Priority(Key key)
    {
        var direct=priorities.TryGetValue(key,out var rank)?rank:BasePriority(key,wanted.Contains(key));
        if(transfers.TryGetValue(key,out var transfer))
        {
            // Inherit only the specific remask required by one ready child.
            var child=KeyFor(transfer.Child);
            var dependent=priorities.TryGetValue(child,out var childRank)?childRank:BasePriority(child,true);
            if(dependent.CompareTo(direct)<0)return dependent;
        }
        return direct;
    }
    private int CompareWork(Key a,Key b)
    {
        int rank=Priority(a).CompareTo(Priority(b));if(rank!=0)return rank;
        int distance=LiveDistance(a.Patch).CompareTo(LiveDistance(b.Patch));if(distance!=0)return distance;
        int level=a.Patch.Key.Z.CompareTo(b.Patch.Key.Z);if(level!=0)return level;
        int row=a.Patch.Key.Y.CompareTo(b.Patch.Key.Y);return row!=0?row:a.Patch.Key.X.CompareTo(b.Patch.Key.X);
    }
    // Sorting used to recompute dictionary lookups and owned-region distances
    // for every comparison. Snapshot them once per patch; retain the original
    // order when all priority and coordinate keys compare equal.
    private TerrainRingLayout.Patch[] RankPatches(TerrainRingLayout.Patch[] patches)
    {
        var ranked=new (TerrainRingLayout.Patch Patch,TerrainWorkPriority Rank,double Distance,int Index)[patches.Length];
        for(int index=0;index<patches.Length;index++)
        {
            var patch=patches[index];
            var key=KeyFor(patch);
            ranked[index]=(patch,Priority(key),LiveDistance(patch),index);
        }
        Array.Sort(ranked,static (left,right)=>
        {
            int value=left.Rank.CompareTo(right.Rank);if(value!=0)return value;
            value=left.Distance.CompareTo(right.Distance);if(value!=0)return value;
            value=left.Patch.Key.Z.CompareTo(right.Patch.Key.Z);if(value!=0)return value;
            value=left.Patch.Key.Y.CompareTo(right.Patch.Key.Y);if(value!=0)return value;
            value=left.Patch.Key.X.CompareTo(right.Patch.Key.X);return value!=0?value:left.Index.CompareTo(right.Index);
        });
        var result=new TerrainRingLayout.Patch[ranked.Length];
        for(int index=0;index<ranked.Length;index++)result[index]=ranked[index].Patch;
        return result;
    }
    internal bool NeedsUrgentWorker
    {
        get
        {
            if(requested is null)return false;
            EnsureDependencies();
            // Collision interests are populated only by AuthorityPlan. Ordinary
            // streaming ranks against liveFocus, not the retained ring anchor.
            double radiusSquared=requested.BaseSize*requested.BaseSize*4;
            foreach(var key in wanted)
                if(!ready.ContainsKey(key)&&LiveDistance(key.Patch)<=radiusSquared)return true;
            foreach(var (key,transfer) in transfers)
                if(!HasTransferProduct(key)&&LiveDistance(transfer.Child)<=radiusSquared)return true;
            return flightQueue.Any(key=>!FlightFinished(key)&&LiveDistance(key.Patch)<=radiusSquared);
        }
    }
    internal Godot.Collections.Array PendingWork
    {
        get
        {
            EnsurePriorities();var result=new Godot.Collections.Array();
            foreach(var key in wanted.Concat(transfers.Keys).Distinct().Where(key=>!HasTransferProduct(key))
                .OrderBy(key=>key,Comparer<Key>.Create(CompareWork)))
            {
                var rank=Priority(key);jobs.TryGetValue(key,out var job);
                result.Add(new Godot.Collections.Dictionary
                {
                    ["key"]=key.Patch.Key,["distance_metres"]=Math.Sqrt(LiveDistance(key.Patch)),
                    ["effective_priority"]=rank.Tier,["inherited_distance_metres"]=Math.Sqrt(rank.Distance),
                    ["priority_reason"]=transfers.TryGetValue(key,out var transfer)
                        ?"specific parent remask for ready child "+transfer.Child.Key
                        :"direct owned-region distance; component retained for publication only",
                    ["dependency_group"]=dependencyGroups.GetValueOrDefault(key.Patch,-1),
                    ["required_surface_dependency"]=essentialSurfaceWork.Contains(key),
                    ["state"]=job is null?"queued":Volatile.Read(ref job.Progress.Stage),
                    ["seconds"]=job is null?0:(Time.GetTicksUsec()-job.Started)/1000000.0,
                    ["requested_seconds"]=publicationTimings.TryGetValue(key,out var timing)
                        ?(Time.GetTicksUsec()-timing.Requested)/1000000.0:0
                });
            }
            return result;
        }
    }
    internal Godot.Collections.Array PendingPublication
    {
        get
        {
            EnsurePriorities();var result=new Godot.Collections.Array();
            var visible=committedSourceRevision==revision?committed?.Patches.ToHashSet():null;
            var missing=wanted.Where(key=>!ready.ContainsKey(key)&&visible?.Contains(key.Patch)!=true)
                .GroupBy(key=>dependencyGroups.GetValueOrDefault(key.Patch,-1))
                .ToDictionary(group=>group.Key,group=>group.ToArray());
            ulong now=Time.GetTicksUsec();
            foreach(var key in wanted.Where(key=>ready.ContainsKey(key)&&visible?.Contains(key.Patch)!=true)
                .OrderBy(key=>key,Comparer<Key>.Create(CompareWork)))
            {
                int group=dependencyGroups.GetValueOrDefault(key.Patch,-1);
                var dependencies=new Godot.Collections.Array();
                if(missing.TryGetValue(group,out var members))
                    foreach(var member in members)
                    {
                        jobs.TryGetValue(member,out var job);
                        dependencies.Add(new Godot.Collections.Dictionary
                        {
                            ["key"]=member.Patch.Key,["distance_metres"]=Math.Sqrt(LiveDistance(member.Patch)),
                            ["state"]=job is null?"queued":Volatile.Read(ref job.Progress.Stage),
                            ["seconds"]=job is null?0:(now-job.Started)/1000000.0
                        });
                    }
                bool prepared=preparedCut is not null&&preparedPlan?.Patches.Contains(key.Patch)==true;
                publicationTimings.TryGetValue(key,out var timing);
                result.Add(new Godot.Collections.Dictionary
                {
                    ["key"]=key.Patch.Key,["distance_metres"]=Math.Sqrt(LiveDistance(key.Patch)),
                    ["effective_priority"]=Priority(key).Tier,["dependency_group"]=group,
                    ["required_surface_dependency"]=essentialSurfaceWork.Contains(key),
                    ["unready_dependencies"]=dependencies,
                    ["ready_seconds"]=timing.Ready==0?0:(now-timing.Ready)/1000000.0,
                    ["state"]=prepared?"prepared; awaiting scene upload or cave transaction":
                        dependencies.Count>0?"waiting for local ownership or entrance dependencies":
                        preparation is not null?"ready; a publication cut is stitching":"ready; awaiting publication selection"
                });
            }
            return result;
        }
    }
    internal string PreparationState=>LastError.Length>0?"worker error":preparedCut is not null?"prepared cut awaiting upload":
        preparation is not null?"stitching publication dependencies":IsCoverageComplete?"requested coverage published":
        ready.Count==0?"waiting for numerical terrain and collision":NeedsUrgentWorker?"waiting for nearby terrain dependencies":
        DeferDistantSurface?"distant surface deferred during confirmed deep cave exploration":"waiting for remaining terrain";
    internal double SecondsSincePublication=>lastPublication==0?-1:(Time.GetTicksUsec()-lastPublication)/1000000.0;

    private long generation,revision,cacheBytes;
    private long preparedGeneration=-1,nextPublicationId;
    private int committedResolution=-1;
    private long preservedPublications,rejectedRebases;
    private TerrainRingTransitions.Result? preparedCut,committedCut;
    private TerrainRingTransitions.Cache? committedTransition;
    private sealed record IndependentAttempt(long Request,long Publication,TerrainIndependentPublication.Transaction? Work);
    private Task<IndependentAttempt>? independentTask;
    private CancellationTokenSource? independentCancellation;
    private TerrainIndependentPublication.Transaction? independentReady;
    private long blockedPublication=-1;
    private (long Generation,long Publication,int Ready,long Protection,long Entrances,int Published)? lastIndependentAttempt;
    internal long IndependentPublications{get;private set;}
    internal long IndependentRejections{get;private set;}
    internal void MarkPublicationBlocked(long publication)
    {
        if(IsCurrent(publication)&&AllowLocalPublication)blockedPublication=publication;
    }
    private void CancelIndependent()
    {
        independentCancellation?.Cancel();independentReady=null;blockedPublication=-1;lastIndependentAttempt=null;
    }
    internal TerrainIndependentPublication.Transaction? ReadyIndependent(long publication)=>
        IsCurrent(publication)&&blockedPublication==publication?independentReady:null;
    internal void RejectIndependent(TerrainIndependentPublication.Transaction work)
    {
        if(!ReferenceEquals(independentReady,work))return;
        IndependentRejections++;independentReady=null;
    }
    private sealed record Prepared(long Generation,TerrainRingLayout.Plan Plan,TerrainRingTransitions.Result? Cut,bool Complete,TerrainRingMeshGeometry.Data[] Source);
    private Task<Prepared>? preparation;
    private TerrainRingMeshGeometry.Data[] committedSources=Array.Empty<TerrainRingMeshGeometry.Data>(),preparedSources=Array.Empty<TerrainRingMeshGeometry.Data>();
    private long committedSourceRevision=-1;
    private (long Generation,int Ready,int Published,bool AllowLocal,long EntranceVersion,long SurfaceRevision,long TransferRevision,long ProtectionVersion,bool MayRetire)? lastPreparationAttempt;
    public long LocalPublications{get;private set;}
    public bool AllowLocalPublication{get;set;}=true;
    public bool IsNearbyPublished
    {
        get
        {
            if(requested is null||committed is null||committedSourceRevision!=revision)return false;
            int x=(int)Math.Floor(liveFocus.X/requested.BaseSize),z=(int)Math.Floor(liveFocus.Y/requested.BaseSize);
            for(int dz=-1;dz<=1;dz++)for(int dx=-1;dx<=1;dx++)if(!committed.Patches.Contains(new TerrainRingLayout.Patch(new Godot.Vector3I(x+dx,z+dz,0),requested.BaseSize,TerrainRingLayout.Mask.None)))return false;
            return true;
        }
    }
    private TerrainRingLayout.Plan? preparedPlan;
    private bool completeEver;
    private int publishedCount;
    private CancellationTokenSource? preparationCancellation;
    private long preparationGeneration=-1;
    private int resolution;
    private Key KeyFor(TerrainRingLayout.Patch patch)=>new(patch,patch.VisualResolution(resolution),revision);
    private bool disposed;
    public long CacheBudgetBytes{get;set;}=128L*1024*1024;
    public int MaximumWorkers{get;set;}=4;
    public string LastError{get;private set;}="";
    internal readonly long[] RingCacheHits=new long[4],RingCacheMisses=new long[4],RingFreshBuilds=new long[4],RingRemasks=new long[4];
    internal int RingJobs(int level)=>jobs.Keys.Count(k=>k.Patch.Key.Z==level);
    internal int RingReady(int level)=>ready.Keys.Count(k=>k.Patch.Key.Z==level);
    internal int RingRequestedJobs(int level)=>jobs.Keys.Count(k=>k.Patch.Key.Z==level&&wanted.Contains(k));
    public long CacheHits{get;private set;}
    public long CacheMisses{get;private set;}
    public long CancelledJobs{get;private set;}
    public string LastRetiredWorkerError{get;private set;}="";
    internal bool WantsFlightTile(TerrainRingMeshGeometry.Data data) => wanted.Contains(KeyFor(data.Patch));
    internal TerrainRingMeshGeometry.Data? ReadyFine(Vector2I cell)
    {
        return ReadyFlight(new Vector3I(cell.X,cell.Y,0));
    }
    internal TerrainRingMeshGeometry.Data? ReadyFlight(Vector3I tile)
    {
        if(requested is null)return null;
        // Requested middle tiles carry authoritative-ground flags that are
        // absent from the temporary full-patch key. Reuse their actual key
        // instead of rebuilding an otherwise identical unmasked tile.
        if(wantedByTile.TryGetValue(tile,out var requestedKey)&&requestedKey.Patch.Hole.Empty&&
            ready.TryGetValue(requestedKey,out var requestedData))return requestedData;
        var patch=new TerrainRingLayout.Patch(tile,requested.BaseSize*Math.Pow(TerrainRingLayout.Nesting,tile.Z),default);
        var key=KeyFor(patch);
        if(!wanted.Contains(key)&&!flightQueue.Contains(key))return null;
        var data=ready.GetValueOrDefault(key)??flightReady.GetValueOrDefault(key)??cache.GetValueOrDefault(key)?.Data;
        return data;
    }
    private readonly List<Key> flightQueue=new();
    internal bool HasFlightTile(Vector3I tile)=>flightQueue.Any(key=>key.Patch.Key==tile);
    private readonly Dictionary<Key,TerrainRingMeshGeometry.Data> flightReady=new();
    private (Vector2I Cell,Vector2I Ahead,long Revision,int Resolution,bool Moving)? flightWindow;
    private long flightRimRevision=-1,flightEntranceRevision=-1;
    private TerrainRingLayout.Plan? flightCoverage;
    private (Vector2I Current,Vector2I Ahead,long Revision)? prefetchWindow;
    private bool sprinting;
    private int nearBuildsSinceForward;
    private Vector2 flightVelocity;
    internal Vector2I FlightFocus { get; private set; }
    internal bool HasFlightInterest=>flightWindow is {Moving:true};
    internal void FollowCamera(Vector2 position,bool enabled,Vector2 velocity=default)
    {
        UpdateFocus(position);
        flightVelocity=velocity;
        sprinting=enabled && velocity.LengthSquared()>60*60;
        if(requested is null||!enabled&&foregroundEntranceRimPreviews.Count==0)
        {
            if(flightWindow is not null||flightQueue.Count>0){priorityRevision++;FlightProductRevision++;}
            if(requested is not null)FlightFocus=(Vector2I)(position/(float)requested.BaseSize).Floor();
            flightWindow=null;flightCoverage=null;flightReady.Clear();flightQueue.Clear();return;
        }
        var size=(float)requested.BaseSize;
        var cell=(Vector2I)(position/size).Floor();
        FlightFocus=enabled?(Vector2I)((position+(velocity*.55f).LimitLength(size*2))/size).Floor():cell;
        var window=(cell,FlightFocus,revision,resolution,enabled);
        if(flightWindow==window&&ReferenceEquals(flightCoverage,committed)&&
            flightRimRevision==requiredSurfaceRevision&&flightEntranceRevision==EntranceSupportVersion)return;
        flightWindow=window;priorityRevision++;
        flightRimRevision=requiredSurfaceRevision;flightEntranceRevision=EntranceSupportVersion;
        flightCoverage=committed;
        flightQueue.Clear();
        if(enabled)QueueMovingFlightTiles(position,velocity,size,cell);
        foreach(var rim in foregroundEntranceRimPreviews.OrderBy(cell=>cell.Y).ThenBy(cell=>cell.X))
        {
            var patch=new TerrainRingLayout.Patch(new Vector3I(rim.X,rim.Y,0),size,default);
            var key=KeyFor(patch);
            if(!flightQueue.Contains(key))flightQueue.Add(key);
        }
        var outerCenter=(Vector2I)(position/(size*TerrainRingLayout.Nesting*TerrainRingLayout.Nesting)).Floor();
        foreach(var key in flightReady.Keys.ToArray())
            if(!flightQueue.Contains(key)&&!(sprinting&&key.Patch.Key.Z==2&&
                RetainForwardFlightProduct(new Vector2I(key.Patch.Key.X,key.Patch.Key.Y),outerCenter,velocity)))
                flightReady.Remove(key);
        // Worker preemption is centralized in Tick.
    }
    private void QueueMovingFlightTiles(Vector2 position,Vector2 velocity,float size,Vector2I cell)
    {
        var plan=requested!;
        var velocityLead=(velocity*.7f).LimitLength(size*2.5f);
        var lead = position + velocityLead;
        var nearby = new HashSet<Vector2I>();
        for(int z=-1;z<=1;z++)
        for(int x=-1;x<=1;x++)nearby.Add(cell+new Vector2I(x,z));
        if(sprinting)
        {
            for(int step=1;step<=3;step++)
            {
                var ahead=(Vector2I)((position+velocityLead*(step/3f))/size).Floor();
                // Support the approaching physical footprint before it enters
                // the visible near window, including both sides of the path.
                // A center-only lead left those cells waiting an entire build
                // after they were already drawn by a distant, nonphysical ring.
                for(int z=-1;z<=1;z++)for(int x=-1;x<=1;x++)nearby.Add(ahead+new Vector2I(x,z));
            }
        }
        // The flight window normally only prepares the immediate camera and
        // its lead. An entrance can reach the screen just outside that window,
        // where a coarse committed tile is coverage but may differ sharply
        // from the cave edge. Prepare nearby rim cells while the hidden mouth
        // is being extracted. Exclude the cave-owned cells themselves; their
        // ground is supplied by the entrance transaction.
        if(requiredSurfaceRegions.Length>0)
        foreach(var pivot in new[]{cell,FlightFocus}.Distinct())
        for(int z=-ChunkTerrain.FineRimPrefetchRadius;z<=ChunkTerrain.FineRimPrefetchRadius;z++)
        for(int x=-ChunkTerrain.FineRimPrefetchRadius;x<=ChunkTerrain.FineRimPrefetchRadius;x++)
        {
            var rimCell=pivot+new Vector2I(x,z);
            var rimPatch=new TerrainRingLayout.Patch(new Vector3I(rimCell.X,rimCell.Y,0),size,default);
            if(EntranceSupport?.Invoke(rimPatch)==true||!RequiredSurfaceSupport(rimPatch))continue;
            nearby.Add(rimCell);
        }
        foreach(var rimCell in urgentCaveRims)
        {
            if(Math.Min(Math.Max(Math.Abs(rimCell.X-cell.X),Math.Abs(rimCell.Y-cell.Y)),
                Math.Max(Math.Abs(rimCell.X-FlightFocus.X),Math.Abs(rimCell.Y-FlightFocus.Y)))>ChunkTerrain.FineRimPrefetchRadius)continue;
            var rimPatch=new TerrainRingLayout.Patch(new Vector3I(rimCell.X,rimCell.Y,0),size,default);
            if(EntranceSupport?.Invoke(rimPatch)!=true)nearby.Add(rimCell);
        }
        foreach(var nextCell in nearby.OrderBy(p=>((Vector2)p*size+Vector2.One*size*.5f).DistanceSquaredTo(lead)))
        {
            var patch=new TerrainRingLayout.Patch(new Vector3I(nextCell.X,nextCell.Y,0),size,default);
            flightQueue.Add(KeyFor(patch));
        }
        for(int radius=0;radius<=1;radius++)
        for(int level=1;level<=Math.Min(2,plan.OuterRings);level++)
        {
            double span=size*Math.Pow(TerrainRingLayout.Nesting,level);
            var middle=(Vector2I)(position/(float)span).Floor();
            for(int z=-radius;z<=radius;z++)
            for(int x=-radius;x<=radius;x++)
            {
                if(Math.Max(Math.Abs(x),Math.Abs(z))!=radius)continue;
                if(level==2&&radius>0)
                {
                    // Limit speculative 800 m work to the direction of
                    // travel. Generating all eight neighbors competes with
                    // the nearer ring even though most are behind the player.
                    int dx=Math.Sign(velocity.X),dz=Math.Sign(velocity.Y);
                    if(dx==0&&dz!=0)
                    {if(z!=dz)continue;}
                    else if(dz==0&&dx!=0)
                    {if(x!=dx)continue;}
                    else if((x!=0&&x!=dx)||(z!=0&&z!=dz))continue;
                }
                var patch=new TerrainRingLayout.Patch(new Vector3I(middle.X+x,middle.Y+z,level),span,default);
                // A 4 km fallback covers the ground but cannot substitute for
                // the approaching 800 m ring. Request its local preview while
                // the canonical ownership transaction is still assembling.
                if(!CoveredBounds(patch,committed,level==2?level:int.MaxValue))flightQueue.Add(KeyFor(patch));
            }
        }
        if(sprinting&&plan.OuterRings>=2)
        {
            // The visible 800 m window extends two tiles from its anchor.
            // Its next leading edge is therefore three tiles ahead, not the
            // adjacent tile already covered by the current five-by-five cut.
            // Prepare that strip before the anchor crosses the next boundary;
            // the normal worker cap and near/cave priorities still apply.
            double span=size*Math.Pow(TerrainRingLayout.Nesting,2);
            var middle=(Vector2I)(position/(float)span).Floor();
            bool alongX=Math.Abs(velocity.X)>=Math.Abs(velocity.Y);
            int direction=alongX?Math.Sign(velocity.X):Math.Sign(velocity.Y);
            for(int side=-2;side<=2;side++)
            {
                var next=alongX?new Vector2I(middle.X+direction*3,middle.Y+side):
                    new Vector2I(middle.X+side,middle.Y+direction*3);
                var patch=new TerrainRingLayout.Patch(new Vector3I(next.X,next.Y,2),span,default);
                var key=KeyFor(patch);
                if(!CoveredBounds(patch,committed,2)&&!flightQueue.Contains(key))flightQueue.Add(key);
            }
        }
    }
    internal static bool RetainForwardFlightProduct(Vector2I tile,Vector2I center,Vector2 velocity)
    {
        if(!velocity.IsFinite()||velocity.LengthSquared()<=60*60)return false;
        bool alongX=Math.Abs(velocity.X)>=Math.Abs(velocity.Y);
        int direction=alongX?Math.Sign(velocity.X):Math.Sign(velocity.Y);
        var delta=tile-center;
        int forward=(alongX?delta.X:delta.Y)*direction;
        int lateral=alongX?delta.Y:delta.X;
        // At most four 5-tile strips survive; old products behind a turn or
        // outside the upcoming window are released on the next update.
        return forward>=0&&forward<=3&&Math.Abs(lateral)<=2;
    }
    private static bool SameLattice(Key a,Key b)=>a.Patch.Key==b.Patch.Key && a.Patch.Size==b.Patch.Size &&
        a.Resolution==b.Resolution && a.SourceRevision==b.SourceRevision;
    private bool ReusableJob(Key key)=>key.Patch.Key.Z>0 && wanted.Any(candidate=>SameLattice(candidate,key));
    private bool FlightFinished(Key key)=>flightReady.ContainsKey(key)||ready.ContainsKey(key)||cache.ContainsKey(key);
    internal Godot.Collections.Dictionary FineWorkState(Vector2I cell)
    {
        var key=KeyFor(new TerrainRingLayout.Patch(new Vector3I(cell.X,cell.Y,0),requested?.BaseSize??32,default));
        jobs.TryGetValue(key,out var job);
        EnsurePriorities();
        var rank=Priority(key);
        var ahead=new Godot.Collections.Array();
        foreach(var candidate in OS.GetCmdlineUserArgs().Contains("trace")
            ? pending.Concat(flightQueue).Distinct()
                .Where(candidate=>!FlightFinished(candidate)&&!LatticeJobPending(candidate)&&CompareWork(candidate,key)<0)
                .OrderBy(candidate=>candidate,Comparer<Key>.Create(CompareWork)).Take(8)
            : Enumerable.Empty<Key>())
        {
            var candidateRank=Priority(candidate);
            ahead.Add(new Godot.Collections.Dictionary{["key"]=candidate.Patch.Key,
                ["tier"]=candidateRank.Tier,["distance"]=Math.Sqrt(candidateRank.Distance)});
        }
        return new(){["flight_queued"]=flightQueue.Contains(key),["requested"]=wanted.Contains(key),
            ["prefetched"]=prefetch.Contains(key),["cached"]=cache.ContainsKey(key),
            ["job_stage"]=job is null?"":Volatile.Read(ref job.Progress.Stage),
            ["job_seconds"]=job is null?0:(Time.GetTicksUsec()-job.Started)/1000000.0,
            ["job_cancelled"]=job?.Cancellation.IsCancellationRequested??false,
            ["tier"]=rank.Tier,["distance"]=Math.Sqrt(rank.Distance),["ahead"]=ahead};
    }
    internal Godot.Collections.Dictionary FlightTileWorkState(Vector3I tile)
    {
        double size=(requested?.BaseSize??32)*Math.Pow(TerrainRingLayout.Nesting,tile.Z);
        var key=KeyFor(new TerrainRingLayout.Patch(tile,size,default));
        jobs.TryGetValue(key,out var job);
        EnsurePriorities();
        var ahead=new Godot.Collections.Array();
        if(OS.GetCmdlineUserArgs().Contains("trace-ring"))
            foreach(var candidate in pending.Concat(flightQueue).Distinct()
                .Where(candidate=>!FlightFinished(candidate)&&!LatticeJobPending(candidate)&&CompareWork(candidate,key)<0)
                .OrderBy(candidate=>candidate,Comparer<Key>.Create(CompareWork)).Take(8))
                ahead.Add(new Godot.Collections.Dictionary{["key"]=candidate.Patch.Key,["tier"]=Priority(candidate).Tier,
                    ["distance"]=Math.Sqrt(Priority(candidate).Distance)});
        return new(){["queued"]=flightQueue.Contains(key),["requested"]=wanted.Contains(key),["tier"]=Priority(key).Tier,["ahead"]=ahead,
            ["flight_ready"]=flightReady.ContainsKey(key),["ready"]=ready.ContainsKey(key),
            ["cached"]=cache.ContainsKey(key),["job_stage"]=job is null?"":Volatile.Read(ref job.Progress.Stage),
            ["job_seconds"]=job is null?0:(Time.GetTicksUsec()-job.Started)/1000000.0};
    }
    private bool LatticeJobPending(Key key)
    {
        if(jobs.ContainsKey(key))return true;
        if(key.Patch.Key.Z<=0)return false;
        foreach(var other in jobs.Keys)if(SameLattice(other,key))return true;
        return false;
    }
    internal bool DeferDistantSurface{get;set;}
    private bool RunnableInMode(Key key)=>!DeferDistantSurface||Priority(key).Tier<=1||essentialSurfaceWork.Contains(key)||
        wanted.Contains(key)&&key.Patch.Key.Z<=1;
    internal bool NextBuild(out Key key)
    {
        EnsurePriorities();
        // Retain just the current winner's rank. The previous per-dispatch
        // dictionary allocated a second copy of almost the entire pending
        // queue, even though each candidate only competes with the winner.
        Key? best=null,forward=null;
        TerrainWorkPriority bestRank=default,forwardRank=default;
        double bestDistance=0,forwardDistance=0;
        bool needForward=sprinting&&nearBuildsSinceForward>=8;
        static bool Before(Key candidate,TerrainWorkPriority rank,double distance,
            Key? prior,TerrainWorkPriority oldRank,double oldDistance)
        {
            if(prior is not {} previous)return true;
            int order=rank.CompareTo(oldRank);if(order!=0)return order<0;
            order=distance.CompareTo(oldDistance);if(order!=0)return order<0;
            order=candidate.Patch.Key.Z.CompareTo(previous.Patch.Key.Z);if(order!=0)return order<0;
            order=candidate.Patch.Key.Y.CompareTo(previous.Patch.Key.Y);
            return order!=0?order<0:candidate.Patch.Key.X<previous.Patch.Key.X;
        }
        void Consider(Key candidate,bool flight)
        {
            var rank=Priority(candidate);double distance=LiveDistance(candidate.Patch);
            if(Before(candidate,rank,distance,best,bestRank,bestDistance))
            {best=candidate;bestRank=rank;bestDistance=distance;}
            if(needForward&&flight&&candidate.Patch.Key.Z==2&&
                Before(candidate,rank,distance,forward,forwardRank,forwardDistance))
            {forward=candidate;forwardRank=rank;forwardDistance=distance;}
        }
        for(int index=0;index<pending.Count;)
        {
            var candidate=pending[index];
            PromoteCanonicalTransfer(candidate);
            if(!(WorkWanted(candidate)||prefetch.Contains(candidate))||HasTransferProduct(candidate))
            {pending.RemoveAt(index);continue;}
            if(RunnableInMode(candidate)&&!LatticeJobPending(candidate))Consider(candidate,false);
            index++;
        }
        foreach(var candidate in flightQueue)
            if(RunnableInMode(candidate)&&!FlightFinished(candidate)&&!LatticeJobPending(candidate))Consider(candidate,true);
        if(best is not {} selected){key=default;return false;}
        double immediateRadius=requested?.BaseSize??32;
        bool critical=Priority(selected).Tier==0||LiveDistance(selected.Patch)<=immediateRadius*immediateRadius||
            foregroundEntranceRimOwners.Contains(selected.Patch.Key)||
            (selected.Patch.Key.Z==0&&RequiredSurfaceSupport(selected.Patch))||
            (wanted.Contains(selected)&&PendingEntranceSupport(selected.Patch));
        if(needForward&&!critical&&forward is {} nextForward)selected=nextForward;
        if(selected.Patch.Key.Z==2)nearBuildsSinceForward=0;
        else if(selected.Patch.Key.Z<=1)nearBuildsSinceForward=Math.Min(8,nearBuildsSinceForward+1);
        pending.Remove(selected);key=selected;return true;
    }
    public int RunningJobs=>jobs.Count+(preparation is not null?1:0)+(independentTask is not null?1:0);
    internal int NumericalJobs=>ConcurrentPublication?jobs.Count:RunningJobs;
    internal long CompletedJobs=>completedJobs;
    // Read only on the main thread. This enables nonblocking startup
    // collection without walking the requested plan when no result is ready.
    internal bool HasCompletedWork=>jobs.Values.Any(job=>job.Task.IsCompleted)||
        preparation is {IsCompleted:true}||independentTask is {IsCompleted:true};
    public int PendingPatches=>pending.Count(key=>wanted.Contains(key));
    // NeedsWorker also includes a completed cut awaiting publication. That
    // acknowledgment must not withhold an otherwise idle slot from its own
    // clipped-parent collision dependency.
    internal bool HasNumericalWork
    {
        get
        {
            if(jobs.Count>0)return true;
            if(requested is null||LastError.Length>0)return false;
            EnsurePriorities();
            return pending.Any(key=>(WorkWanted(key)||prefetch.Contains(key))&&
                !HasTransferProduct(key)&&RunnableInMode(key)&&!LatticeJobPending(key))||
                flightQueue.Any(key=>RunnableInMode(key)&&!FlightFinished(key)&&!LatticeJobPending(key));
        }
    }
    internal bool NeedsWorker
    {
        get
        {
            if(requested is null)return false;
            if(!DeferDistantSurface)return !IsCoverageComplete||pending.Count>0||
                flightQueue.Any(key=>!FlightFinished(key)&&!jobs.ContainsKey(key));
            if(jobs.Count>0||preparation is not null||preparedCut is not null)return true;
            EnsurePriorities();
            if(pending.Any(key=>RunnableInMode(key))||flightQueue.Any(key=>RunnableInMode(key)&&!FlightFinished(key)))return true;
            // Completed local products can still stitch/publish while unrelated
            // horizon work remains parked. No useful products are invalidated.
            return ready.Keys.Any(key=>committed?.Patches.Contains(key.Patch)!=true);
        }
    }
    public int ReadyPatches=>ready.Count;
    public Godot.Collections.Array JobStages{get{var result=new Godot.Collections.Array();foreach(var job in jobs.Values)result.Add(new Godot.Collections.Dictionary{["key"]=job.Key.Patch.Key,["level"]=job.Key.Patch.Key.Z,["seconds"]=(Time.GetTicksUsec()-job.Started)/1000000.0,["stage"]=Volatile.Read(ref job.Progress.Stage)});return result;}}
    public long ResidentCacheBytes=>cacheBytes;
    public long Generation=>generation;
    internal long FlightProductRevision{get;private set;}
    internal int MaxStartsPerTick{get;set;}=int.MaxValue;
    internal bool ConcurrentPublication{get;set;}
    public TerrainRingLayout.Plan? Requested=>requested;
    public TerrainRingLayout.Plan? Committed=>committed;
    public bool IsCoverageComplete=>requested is not null&&ReferenceEquals(requested,committed)&&committedSourceRevision==revision&&committedResolution==resolution;
    public bool HasCompletedCoverage=>completeEver;
    public TerrainRingStream(TerrainRingTopology topology,bool filterDistant=true){geometry=new TerrainRingMeshGeometry(topology,filterDistant);}
    public bool Request(TerrainRingLayout.Plan plan,int subdivisions,long sourceRevision,bool forceAtomic=false)
    {
        ObjectDisposedException.ThrowIf(disposed,this);UpdateFocus(plan.Camera);if(subdivisions<1||subdivisions>256)throw new ArgumentOutOfRangeException(nameof(subdivisions));
        // An explicit teleport cannot inherit a partial local publication even
        // if the horizontal requested ownership set did not change. Keep ready
        // numerical products, but retire the old transaction and restitch it.
        if((!forceAtomic||IsCoverageComplete)&&requested is not null&&sourceRevision==revision&&subdivisions==resolution&&requested.BaseSize==plan.BaseSize&&requested.Patches.SequenceEqual(plan.Patches)){bool fullyPublished=IsCoverageComplete;requested=plan;priorityRevision++;if(fullyPublished)committed=plan;return false;}
        if(plan.Residency is {} state && outerTimingIdentity!=(state.Far,sourceRevision,subdivisions))
        {
            outerTimingIdentity=(state.Far,sourceRevision,subdivisions);
            outerTimings.Clear();outerStartDistances.Clear();outerStarts=outerCoreStartCount=0;outerCoreReady=0;
        }
        CancelIndependent();
        bool compatibleRequest=!forceAtomic&&AllowLocalPublication&&requested is not null&&sourceRevision==revision&&
            subdivisions==resolution&&requested.BaseSize==plan.BaseSize;
        FlightProductRevision++;bool newSource=sourceRevision!=revision;if(newSource)prefetch.Clear();
        // Numerical request generations may advance during an independent
        // publication. Keep an in-flight seam task if its source is compatible;
        // its eventual result must still pass the latest-cut delta proof.
        if(!compatibleRequest)
        {preparationCancellation?.Cancel();preparationGeneration=-1;}
        if(preparedCut is not null&&preparedPlan is not null)
        {
            if(compatibleRequest&&TerrainLocalPublication.CanRebase(
                committed?.Patches??Array.Empty<TerrainRingLayout.Patch>(),preparedPlan.Patches,plan.Patches))
                preservedPublications++;
            else
            {
                rejectedRebases++;preparedGeneration=-1;preparedCut=null;preparedPlan=null;
                preparedSources=Array.Empty<TerrainRingMeshGeometry.Data>();
            }
        }
        requested=plan;revision=sourceRevision;resolution=subdivisions;generation++;
        publishedCount=committed?.Patches.Length??0;LastError="";
        wanted.Clear();wantedByTile.Clear();pending.Clear();
        transferScan=null;transferRevision++;
        foreach(var patch in plan.Patches){var key=KeyFor(patch);wanted.Add(key);wantedByTile[patch.Key]=key;}
        if(!compatibleRequest||committed is null||committedSourceRevision!=revision||committedResolution!=resolution)
        {transfers.Clear();transferReady.Clear();}
        else
        {
            foreach(var key in transfers.Keys.ToArray())
            {
                var transfer=transfers[key];
                PromoteCanonicalTransfer(key);
                if(!wanted.Contains(KeyFor(transfer.Child))||
                    RequiredSurfaceSupport(transfer.Child)||RequiredSurfaceSupport(transfer.Parent)||
                    !TerrainLocalPublication.TryCellTransfer(committed.Patches,transfer.Child,out var current)||current!=transfer)
                {transfers.Remove(key);transferReady.Remove(key);continue;}
                if(!wanted.Contains(key)&&ready.TryGetValue(key,out var retained))transferReady[key]=retained;
                if(!wanted.Contains(key)&&!HasTransferProduct(key)&&!jobs.ContainsKey(key))pending.Add(key);
            }
        }
        foreach(var job in jobs.Values)if(!WorkWanted(job.Key)&&!prefetch.Contains(job.Key)&&!flightQueue.Contains(job.Key)&&!ReusableJob(job.Key)&&!job.Cancellation.IsCancellationRequested){job.Cancellation.Cancel();CancelledJobs++;}
        foreach(var key in ready.Keys.ToArray())if(!wanted.Contains(key))
        {
            // Active tiles can outlive their LRU entries. Keep the most recently retired
            // exact products available for a return trip, within the same cache budget.
            if(key.SourceRevision==sourceRevision){Store(key,ready[key]);Trim();}
            ready.Remove(key);
        }
        foreach(var key in publicationTimings.Keys.ToArray())if(!wanted.Contains(key))publicationTimings.Remove(key);
        if(newSource){sharedSamples=new();groundCells=new();foreach(var item in idle)ReleaseBuilder(item.Builder);idle.Clear();foreach(var key in cache.Keys.Where(k=>k.SourceRevision!=sourceRevision).ToArray())RemoveCache(key);}
        sharedSamples.Protect(plan.Camera.X,plan.Camera.Y,plan.BaseSize*2+2);
        ulong requestedAt=Time.GetTicksUsec();
        var visible=committedSourceRevision==revision&&committedResolution==resolution?committed?.Patches.ToHashSet():null;
        var retainedSources=visible is null?null:committedSources.ToDictionary(data=>KeyFor(data.Patch));
        foreach(var key in wanted)
        {
            if(visible?.Contains(key.Patch)==true)publicationTimings.Remove(key);
            else publicationTimings.TryAdd(key,new(requestedAt));
            if(ready.ContainsKey(key))
            {
                if(publicationTimings.TryGetValue(key,out var timing)&&timing.Ready==0)
                    RecordReady(key,requestedAt,0,true,false);
                continue;
            }
            if(retainedSources is not null&&retainedSources.TryGetValue(key,out var activeProduct))
            {ready[key]=activeProduct;RecordReady(key,requestedAt,0,true,true);continue;}
            if(jobs.TryGetValue(key,out var job)&&!job.Cancellation.IsCancellationRequested)continue;
            if(cache.TryGetValue(key,out var entry)){ready[key]=entry.Data;RecordReady(key,requestedAt,0,true,false);Touch(entry);CacheHits++;RingCacheHits[Math.Clamp(key.Patch.Key.Z,0,3)]++;if(prefetched.Remove(key))PrefetchHits++;}else{pending.Add(key);CacheMisses++;RingCacheMisses[Math.Clamp(key.Patch.Key.Z,0,3)]++;}
        }
        SortPending();
        Trim();
        return true;
    }

    private void SortPending()
    {
        if(requested is null||pending.Count<2)return;
        EnsurePriorities();
        // A sort compares each entry many times. The camera and ownership
        // state cannot change during this main-thread call, so calculate the
        // same priority and distance once per key instead of at every compare.
        var ranks=new Dictionary<Key,(TerrainWorkPriority Priority,double Distance)>(pending.Count);
        foreach(var key in pending)ranks[key]=(Priority(key),LiveDistance(key.Patch));
        pending.Sort((a,b)=>
        {
            var left=ranks[a];var right=ranks[b];
            int rank=left.Priority.CompareTo(right.Priority);if(rank!=0)return rank;
            int distance=left.Distance.CompareTo(right.Distance);if(distance!=0)return distance;
            int level=a.Patch.Key.Z.CompareTo(b.Patch.Key.Z);if(level!=0)return level;
            int row=a.Patch.Key.Y.CompareTo(b.Patch.Key.Y);return row!=0?row:a.Patch.Key.X.CompareTo(b.Patch.Key.X);
        });
    }

    internal static int PriorityTier(TerrainRingLayout.Patch patch, TerrainRingLayout.Plan desired,
        TerrainRingLayout.Plan? published)
    {
        if (patch.Key.Z < PriorityLayerCount) return 0;
        if (published is null) return 1;
        Span<Rect2> candidateRegions=stackalloc Rect2[TerrainRingLayout.Nesting*TerrainRingLayout.Nesting];
        Span<Rect2> ownerRegions=stackalloc Rect2[TerrainRingLayout.Nesting*TerrainRingLayout.Nesting];
        foreach (var local in candidateRegions[..patch.CopyOwnedRegions(candidateRegions)])
        {
            var region = new Rect2(local.Position + new Vector2((float)patch.OriginX, (float)patch.OriginZ), local.Size);
            double uncovered = (double)region.Size.X * region.Size.Y;
            foreach (var owner in published.Patches)
            {
                if (owner.OriginX >= region.End.X || owner.OriginX + owner.Size <= region.Position.X ||
                    owner.OriginZ >= region.End.Y || owner.OriginZ + owner.Size <= region.Position.Y)
                    continue;
                foreach (var owned in ownerRegions[..owner.CopyOwnedRegions(ownerRegions)])
                {
                    var intersection = region.Intersection(new Rect2(
                        owned.Position + new Vector2((float)owner.OriginX, (float)owner.OriginZ), owned.Size));
                    uncovered -= (double)intersection.Size.X * intersection.Size.Y;
                }
                if (uncovered <= .01) break;
            }
            if (uncovered > .01) return 1;
        }
        return 2;
    }

    private static double Distance(TerrainRingLayout.Patch patch, TerrainRingLayout.Plan plan)
    {
        return plan.CollisionInterests.Length == 0
            ? DistanceTo(patch, plan.Camera)
            : plan.CollisionInterests.Min(point => DistanceTo(patch, point));
    }

    internal static bool CoveredBounds(TerrainRingLayout.Patch candidate,TerrainRingLayout.Plan? published,int maximumOwnerLevel=int.MaxValue)
    {
        if(published is null)return false;
        double area=candidate.Size*candidate.Size;
        foreach(var owner in published.Patches)
        {
            if(owner.Key.Z>maximumOwnerLevel)continue;
            double x0=Math.Max(candidate.OriginX,owner.OriginX),z0=Math.Max(candidate.OriginZ,owner.OriginZ),
                x1=Math.Min(candidate.OriginX+candidate.Size,owner.OriginX+owner.Size),
                z1=Math.Min(candidate.OriginZ+candidate.Size,owner.OriginZ+owner.Size);
            if(x1<=x0||z1<=z0)continue;
            if(owner.Hole.Empty)area-=(x1-x0)*(z1-z0);
            else
            {
                double step=owner.Size/TerrainRingLayout.Nesting;
                for(int z=0;z<TerrainRingLayout.Nesting;z++)for(int x=0;x<TerrainRingLayout.Nesting;x++)
                {
                    if(owner.Hole.Covers(x,z))continue;
                    double ax=Math.Max(x0,owner.OriginX+x*step),az=Math.Max(z0,owner.OriginZ+z*step),
                        bx=Math.Min(x1,owner.OriginX+(x+1)*step),bz=Math.Min(z1,owner.OriginZ+(z+1)*step);
                    if(bx>ax&&bz>az)area-=(bx-ax)*(bz-az);
                }
            }
            if(area<=.0001)return true;
        }
        return false;
    }

    private static double DistanceTo(TerrainRingLayout.Patch patch, Vector2 focus,Rect2[]? ownedRegions=null)
    {
        if(patch.Hole.Empty)
        {
            double dx=Math.Max(0,Math.Max(patch.OriginX-focus.X,focus.X-patch.OriginX-patch.Size));
            double dz=Math.Max(0,Math.Max(patch.OriginZ-focus.Y,focus.Y-patch.OriginZ-patch.Size));
            return dx*dx+dz*dz;
        }
        double nearest = double.PositiveInfinity;
        Span<Rect2> scratch=stackalloc Rect2[TerrainRingLayout.Nesting*TerrainRingLayout.Nesting];
        ReadOnlySpan<Rect2> regions=ownedRegions is null?scratch[..patch.CopyOwnedRegions(scratch)]:ownedRegions;
        foreach (var region in regions)
        {
            double dx = Math.Max(0, Math.Max(patch.OriginX + region.Position.X - focus.X, focus.X - patch.OriginX - region.End.X));
            double dz = Math.Max(0, Math.Max(patch.OriginZ + region.Position.Y - focus.Y, focus.Y - patch.OriginZ - region.End.Y));
            nearest = Math.Min(nearest, dx * dx + dz * dz);
        }
        return nearest;
    }

    /// <summary>Bounded incoming rows; speculative work uses only spare terrain slots after current requests.</summary>
    public void Prefetch(Vector2 focus,Vector2 velocity)
    {
        if(!completeEver||requested is null||CacheBudgetBytes<=0)return;
        if(TerrainPrefetch.Window(focus,velocity,NearBuildSeconds,requested.BaseSize) is not {} window)return;
        var identity=(window.Current,window.Ahead,revision);
        if(prefetchWindow==identity)return;
        prefetchWindow=identity;priorityRevision++;
        var candidates=TerrainPrefetch.Select(focus,velocity,NearBuildSeconds,requested.BaseSize);
        prefetch.Clear();foreach(var patch in candidates){var key=KeyFor(patch);if(!wanted.Contains(key))prefetch.Add(key);}
        pending.RemoveAll(key=>!WorkWanted(key));
        foreach(var job in jobs.Values)if(!WorkWanted(job.Key)&&!prefetch.Contains(job.Key)&&!flightQueue.Contains(job.Key)&&!ReusableJob(job.Key)&&!job.Cancellation.IsCancellationRequested){job.Cancellation.Cancel();CancelledJobs++;}
        foreach(var key in prefetch)if(!cache.ContainsKey(key)&&!jobs.ContainsKey(key))pending.Add(key);
    }
    // An in-flight cancelled job may still own a key. Examine the bounded queue
    // rather than blocking runnable work behind that key.
    internal static bool TryDequeueAvailable<T>(List<T> queue,Func<T,bool> eligible,Func<T,bool> busy,out T item)
    {
        for(int index=0;index<queue.Count;)
        {
            T candidate=queue[index];
            if(!eligible(candidate)){queue.RemoveAt(index);continue;}
            if(busy(candidate)){index++;continue;}
            queue.RemoveAt(index);
            item=candidate;
            return true;
        }
        item=default!;return false;
    }
    public void Tick(int availableSharedWorkers,Func<TerrainMeshBuilder> createBuilder)
    {
        ObjectDisposedException.ThrowIf(disposed,this);
        if(IsCoverageComplete&&jobs.Count==0&&pending.Count==0&&preparation is null&&independentTask is null&&flightQueue.Count==0){Trim();return;}
        bool traceScheduling=OS.GetCmdlineUserArgs().Contains("trace-scheduling");
        ulong schedulingPhase=traceScheduling?Time.GetTicksUsec():0;
        long schedulingAllocated=traceScheduling?GC.GetAllocatedBytesForCurrentThread():0;
        void MarkScheduling(string phase)
        {
            if(!traceScheduling)return;
            ulong now=Time.GetTicksUsec();
            long allocated=GC.GetAllocatedBytesForCurrentThread();
            if(now-schedulingPhase>4000||allocated-schedulingAllocated>100000)
                GD.Print($"TERRAIN_SCHEDULING {phase} ms={(now-schedulingPhase)/1000.0:F2} allocated={allocated-schedulingAllocated} jobs={jobs.Count} pending={pending.Count} ready={ready.Count}");
            schedulingPhase=now;
            schedulingAllocated=allocated;
        }
        ulong registrationStart=Time.GetTicksUsec();
        TerrainWorkerScripts.Prepare();
        workerRegistrationMilliseconds+=(Time.GetTicksUsec()-registrationStart)/1000.0;
        foreach(var job in jobs.Values.ToArray())
        {
            if(!job.Task.IsCompleted)continue;
            bool continuing=false;
            try
            {
                var data=job.Task.GetAwaiter().GetResult();
                job.Cancellation.Token.ThrowIfCancellationRequested();
                if(!job.NativePrepared&&BeginPhysicsPreparation(job,data))
                {continuing=true;continue;}
                completedJobs++;
                if(wanted.Contains(job.Key)&&job.Key.Patch.Key.Z==3&&outerTimings.TryGetValue(job.Key.Patch.Key,out var timing))
                    outerTimings[job.Key.Patch.Key]=(timing.Started,Time.GetTicksUsec(),timing.Ordinal);
                if(job.Progress.ReusedNumericalProducts){reusedNumericalProducts++;RingRemasks[Math.Clamp(job.Key.Patch.Key.Z,0,3)]++;}
                else RingFreshBuilds[Math.Clamp(job.Key.Patch.Key.Z,0,3)]++;
                double latency=(Time.GetTicksUsec()-job.Started)/1000.0;
                if(completionLatencyMilliseconds.Count==256)completionLatencyMilliseconds.Dequeue();
                completionLatencyMilliseconds.Enqueue(latency);
                if(job.Key.Patch.Key.Z==0)NearBuildSeconds=NearBuildSeconds*.8+Math.Clamp(latency/1000,.001,2)*.2;
                canonicalEvaluations+=job.Progress.CanonicalEvaluations;allocatedWorkerBytes+=job.Progress.AllocatedBytes;
                gpuSamples+=job.Progress.GpuSamples;gpuSampleHits+=job.Progress.GpuSampleHits;
                if(job.Progress.GpuRejected)gpuRejected++;
                gpuPreparationMilliseconds+=job.Progress.GpuPreparationMilliseconds;
                gpuMaximumHeightError=Math.Max(gpuMaximumHeightError,job.Progress.GpuMaximumHeightError);
                physicsMainAssignmentMilliseconds+=job.Progress.PhysicsMainAssignmentMilliseconds;
                foreach(var pair in job.Progress.Milliseconds)stageMilliseconds[pair.Key]=stageMilliseconds.GetValueOrDefault(pair.Key)+pair.Value;
                foreach(var pair in job.Progress.Allocations)stageAllocations[pair.Key]=stageAllocations.GetValueOrDefault(pair.Key)+pair.Value;
                if(job.Key.SourceRevision==revision)
                {
                    Store(job.Key,data);if(job.Key.Patch.Key.Z<=2)FlightProductRevision++;
                    if(flightQueue.Contains(job.Key))flightReady[job.Key]=data;
                    if(wanted.Contains(job.Key)){ready[job.Key]=data;RecordReady(job.Key,Time.GetTicksUsec(),latency,false,job.Progress.ReusedNumericalProducts);}
                    else if(transfers.ContainsKey(job.Key)){transferReady[job.Key]=data;transferRevision++;}
                    else{PrefetchCompletions++;if(cache.ContainsKey(job.Key))prefetched.Add(job.Key);}
                    // A ready/cache record owns the shape only after admission.
                    // Cancelled, stale or over-budget speculative results must
                    // release their newly allocated native resource immediately.
                    if(HasTransferProduct(job.Key)||flightReady.ContainsKey(job.Key)||cache.ContainsKey(job.Key))
                        job.Progress.UnpublishedShape=null;
                }
            }
            catch(OperationCanceledException){if(WorkWanted(job.Key)&&!pending.Contains(job.Key)){pending.Add(job.Key);SortPending();}}
            catch(Exception error){if(WorkWanted(job.Key))LastError=error.ToString();else LastRetiredWorkerError=error.ToString();}
            finally
            {
                if(!continuing)
                {
                    job.Progress.UnpublishedShape?.Dispose();job.Progress.UnpublishedShape=null;
                    job.Progress.PhysicsPreparation=null;
                    jobs.Remove(job.Key);job.Cancellation.Dispose();
                    if(job.Key.SourceRevision==revision&&idle.Count<Math.Max(Math.Max(availableSharedWorkers,MaximumWorkers),1))idle.Enqueue((revision,job.Builder));
                    else ReleaseBuilder(job.Builder);
                }
            }
        }
        if(preparation is not null&&preparation.IsCompleted)
        {
            try
            {
                var result=preparation.GetAwaiter().GetResult();
                if(result.Generation==preparationGeneration&&result.Cut is not null&&requested is not null)
                {
                    bool current=result.Generation==generation;
                    if(current||AllowLocalPublication&&TerrainLocalPublication.CanRebase(
                        committed?.Patches??Array.Empty<TerrainRingLayout.Patch>(),result.Plan.Patches,requested.Patches))
                    {
                        if(!current)preservedPublications++;
                        preparedCut=result.Cut;preparedGeneration=++nextPublicationId;preparedPlan=result.Plan;
                        preparedSources=result.Source;
                    }
                    else rejectedRebases++;
                }
            }
            catch(OperationCanceledException){}
            catch(Exception error){if(preparationGeneration==generation)LastError=error.ToString();else LastRetiredWorkerError=error.ToString();}
            finally{preparation=null;preparationCancellation?.Dispose();preparationCancellation=null;preparationGeneration=-1;}
        }
        if(independentTask is {IsCompleted:true})
        {
            try
            {
                var result=independentTask.GetAwaiter().GetResult();
                if(result.Request==generation&&result.Publication==blockedPublication&&IsCurrent(result.Publication))
                {
                    independentReady=result.Work;
                    if(result.Work is null)IndependentRejections++;
                }
            }
            catch(OperationCanceledException){}
            catch(Exception error)
            {
                // The parked transaction remains valid if the optional
                // independent stitch fails; expose the failure in diagnostics.
                IndependentRejections++;LastRetiredWorkerError=error.ToString();
            }
            finally{independentTask=null;independentCancellation?.Dispose();independentCancellation=null;}
        }
        MarkScheduling("collect");
        Trim();if(LastError.Length>0)return;ReconcileIdleCanonicalWork();int allowance=Math.Max(0,Math.Min(MaximumWorkers,availableSharedWorkers));
        if(outerCoreReady==0 && requested?.Residency is not null)
        {
            bool found=false,allReady=true;
            foreach(var patch in requested.Patches)
            {
                if(patch.Key.Z!=3||OuterDistanceLayer(patch)>3)continue;
                found=true;
                if(!IsReady(patch)){allReady=false;break;}
            }
            if(found&&allReady)
            {outerCoreReady=Time.GetTicksUsec();outerCoreStartCount=outerStarts;}
        }
        MarkScheduling("trim and outer readiness");
        PreemptDistantWork(allowance);
        MarkScheduling("preempt");
        TryStartPreparation(allowance);
        MarkScheduling("prepare before dispatch");
        // Near terrain changes priority, not numerical concurrency. Live
        // multi-worker streams can stitch on a separate publication lane.
        int startedJobs=0;
        while((ConcurrentPublication?jobs.Count:RunningJobs)<allowance && startedJobs<MaxStartsPerTick && NextBuild(out var key))
        {
            MarkScheduling("select next job");
            startedJobs++;
            TerrainMeshBuilder builder;ulong builderStart=Time.GetTicksUsec();
            try{builder=AcquireBuilder(createBuilder);}
            catch(Exception error){LastError=error.ToString();pending.Insert(0,key);return;}
            finally{builderSetupMilliseconds+=(Time.GetTicksUsec()-builderStart)/1000.0;}
            MarkScheduling("acquire builder");
            var cancellation=new CancellationTokenSource();var token=cancellation.Token;
            var progress=new BuildProgress();TerrainSharedSamples? samples=ShareSamples&&key.Patch.Key.Z<=1?sharedSamples:null;ulong started=Time.GetTicksUsec();var sameTile=key.Patch.Key.Z>0
                ? ready.FirstOrDefault(pair=>SameLattice(pair.Key,key)).Value
                    ??flightReady.FirstOrDefault(pair=>SameLattice(pair.Key,key)).Value
                    ??cache.FirstOrDefault(pair=>SameLattice(pair.Key,key)).Value?.Data : null;
            // Committed products are already resident even if their LRU entry
            // was evicted. Every ring uses the same vertex lattice for all
            // ownership masks; changing a hole never needs new field samples.
            if(sameTile is null&&key.Patch.Key.Z>0&&committedSourceRevision==key.SourceRevision)
                sameTile=committedSources.FirstOrDefault(data=>data.Patch.Key==key.Patch.Key&&
                    data.Patch.Size==key.Patch.Size&&data.Topology.Denominator==key.Resolution*TerrainRingLayout.Nesting);
            // Remask the actual committed parent's lattice rather than an
            // arbitrary cached ownership variant of that lattice.
            if(transfers.TryGetValue(key,out var activeTransfer)&&committedSourceRevision==key.SourceRevision)
                sameTile=committedSources.FirstOrDefault(data=>data.Patch==activeTransfer.Parent)??sameTile;
            TerrainRingMeshGeometry.Data? sameWorldTile=null;
            if(sameTile is null&&key.Patch.Key.Z==3)
            {
                bool Matches(Key other)=>other.SourceRevision==key.SourceRevision&&other.Patch.Key==key.Patch.Key&&other.Patch.Size==key.Patch.Size;
                sameWorldTile=ready.FirstOrDefault(pair=>Matches(pair.Key)&&pair.Value.Sidecars is not null).Value
                    ??cache.FirstOrDefault(pair=>Matches(pair.Key)&&pair.Value.Data.Sidecars is not null).Value?.Data;
                if(sameWorldTile is null&&committedSourceRevision==key.SourceRevision)
                    sameWorldTile=committedSources.FirstOrDefault(data=>data.Patch.Key==key.Patch.Key&&data.Patch.Size==key.Patch.Size&&data.Sidecars is not null);
            }
            bool prepareFlightWater=key.Patch.Key.Z<=2 && key.Patch.Hole.Empty;
            bool backdrop=key.Resolution!=key.Patch.VisualResolution(resolution);
            var gpuPreparation=sameTile is null&&!backdrop?GpuPreparation:null;
            var groundCache=groundCells;
            bool prepareNativePhysics=TerrainPhysicsPreparation.IsSupported;
            MarkScheduling("find reusable data");
            try
            {
                var task=Task.Run(async ()=>
                {
                    long evaluations=builder._native_height.CanonicalEvaluations,hits=builder._native_grass.GpuSampleHits;
                    using var attempt=gpuPreparation?.Begin(builder,key.Patch,key.Resolution,key.SourceRevision);
                    TerrainBiomeNoiseCache? biomeNoise=null;
                    Godot.Collections.Array? prebuiltGround=null;
                    try
                    {
                    if(gpuPreparation is not null&&attempt is {UseGpu:true})
                    {
                        // The shared collision-cell cache contains only CPU-canonical samples.
                        // GPU approximations are limited to the visual/feature products.
                        if(key.Patch.LocalGround)
                            prebuiltGround=TerrainRingMeshGeometry.BuildLocalGround(builder,key.Patch,groundCache,()=>token.IsCancellationRequested);
                        Volatile.Write(ref progress.Stage,"GPU heightmap");ulong gpuStart=Time.GetTicksUsec();
                        var result=await gpuPreparation.PrepareAsync(builder,key.Patch,key.Resolution,token).ConfigureAwait(false);
                        biomeNoise=await gpuPreparation.PrepareBiomeNoiseAsync(builder,key.Patch,key.Resolution,token).ConfigureAwait(false);
                        progress.GpuPreparationMilliseconds=(Time.GetTicksUsec()-gpuStart)/1000.0;
                        progress.GpuSamples=result.Samples;progress.GpuRejected=result.Rejected;progress.GpuMaximumHeightError=result.MaximumHeightError;
                        if(result.Samples>0||biomeNoise is {Count:>0})
                        {builder._native_height.ClearSampleCaches();geometry.InvalidateHeightFilter(builder);}
                        // Never populate the shared exact CPU cache with GPU approximations.
                        samples=null;
                    }
                    token.ThrowIfCancellationRequested();
                    // Allocation measurement begins after the await, on the same thread
                    // that performs the numerical build; thread-local counters cannot span awaits.
                    using var biomeScope=biomeNoise?.Activate();
                    var data=geometry.Build(builder,key.Patch,key.Resolution,()=>token.IsCancellationRequested,progress.Mark,samples,sameTile,surfaceOnly:backdrop,sameWorldTile:sameWorldTile,groundCache:groundCache,prebuiltGround:prebuiltGround,captureGroundFaces:progress.CaptureGroundFaces);
                    if(!backdrop&&data.AuthoritativeGround.Count>0&&data.PreparedGroundShape is null)
                    {
                        progress.Mark("physics faces");
                        // Geometry already owns the exact expanded triangles.
                        // Keep that temporary array through native preparation
                        // instead of copying it back out of the packed payload.
                        var faces=progress.GroundFacesCaptured?progress.GroundFaces:data.Collision["ground_faces"].AsVector3Array();
                        if(prepareNativePhysics)progress.GroundFaces=faces;
                        else if(faces.Length>0)
                        {
                            // Preserve the established exact-shape path on
                            // engines/thread modes without safe private queries.
                            token.ThrowIfCancellationRequested();
                            var shape=TerrainCollision.CreateRingGroundShape(faces);
                            progress.UnpublishedShape=shape;
                            long bytes=faces.LongLength*48+4096;
                            data=data with{PreparedGroundShape=shape,PreparedGroundShapeBytes=bytes,
                                AdditionalBytes=data.AdditionalBytes+bytes};
                            progress.GroundFaces=Array.Empty<Vector3>();
                        }
                    }
                    progress.ReusedNumericalProducts=sameTile?.Products is not null&&ReferenceEquals(data.Products,sameTile.Products);
                    if(prepareFlightWater)
                    {
                        var water=TerrainRingWater.Build(data,data.WaterLevel,data.BeachesEnabled,data.WaterEnabled);
                        data=data with{LocalWater=water,AdditionalBytes=data.AdditionalBytes+TerrainPayloadMemory.Estimate(water)};
                    }
                    progress.CanonicalEvaluations=builder._native_height.CanonicalEvaluations-evaluations;
                    progress.GpuSampleHits=builder._native_grass.GpuSampleHits-hits;progress.Finish();attempt?.Complete();return data;
                    }
                    finally
                    {
                        if(attempt is {UseGpu:true})
                        {
                            // Purge derived heights too: the next job may use
                            // the authoritative CPU path or shared CPU cache.
                            builder._native_grass.DiscardGpuSamples();
                            builder._native_height.ClearSampleCaches();
                            geometry.InvalidateHeightFilter(builder);
                        }
                    }
                },token);
                jobs[key]=new Job(key,builder,cancellation,task,started,progress);
                RecordScheduling(key,"started",transfers.ContainsKey(key)?"specific ready-child parent remask":wanted.Contains(key)?"requested owner":"speculative flight/prefetch");
                if(wanted.Contains(key)&&key.Patch.Key.Z==3&&!outerTimings.ContainsKey(key.Patch.Key))
                {
                    outerTimings[key.Patch.Key]=(started,0,++outerStarts);
                    outerStartDistances[key.Patch.Key]=Math.Sqrt(LiveDistance(key.Patch));
                }
                MarkScheduling("start worker");
            }
            catch(Exception error)
            {
                // A diagnostic failure after successful admission must not
                // release a worker still owned by the task. Collection/stop
                // will join it and release its reference exactly once.
                if(jobs.TryGetValue(key,out var admitted)&&ReferenceEquals(admitted.Builder,builder))
                    admitted.Cancellation.Cancel();
                else{ReleaseBuilder(builder);cancellation.Dispose();}
                LastError=error.ToString();pending.Insert(0,key);return;
            }
        }
        MarkScheduling("dispatch");
        TryStartPreparation(allowance);
        MarkScheduling("prepare after dispatch");
    }

    private void PreemptDistantWork(int allowance)
    {
        if(allowance<=0||jobs.Count<allowance||!NeedsUrgentWorker)return;
        EnsurePriorities();
        // Count distinct runnable urgent work, not all members of an atomic
        // replacement component and not urgent jobs already using a lane.
        var urgent=new HashSet<Key>();
        foreach(var key in pending)
            if(WorkWanted(key)&&!HasTransferProduct(key)&&!LatticeJobPending(key)&&Priority(key).Tier<=1)
                urgent.Add(key);
        foreach(var key in flightQueue)
            if(!FlightFinished(key)&&!LatticeJobPending(key)&&Priority(key).Tier<=1)
                urgent.Add(key);
        if(urgent.Count==0)return;
        // A forward tile admitted by NextBuild must be allowed to finish.
        // Otherwise a steady stream of nearby (but noncritical) work cancels
        // it on the very next tick, so the third ring never follows flight.
        // Camera-footprint and cave-support work can still reclaim every lane.
        double immediateRadius=requested?.BaseSize??32;
        bool criticalUrgent=urgent.Any(key=>Priority(key).Tier==0||
            LiveDistance(key.Patch)<=immediateRadius*immediateRadius||
            (key.Patch.Key.Z==0&&RequiredSurfaceSupport(key.Patch))||
            (wanted.Contains(key)&&PendingEntranceSupport(key.Patch)));
        var protectedForward=!sprinting||criticalUrgent?null:jobs.Values
            .Where(job=>job.Key.Patch.Key.Z==2&&flightQueue.Contains(job.Key)&&
                !job.Cancellation.IsCancellationRequested&&!job.Task.IsCompleted)
            .OrderBy(job=>job.Started).FirstOrDefault();
        int cancelling=jobs.Values.Count(job=>job.Cancellation.IsCancellationRequested);
        var victims=jobs.Values.Where(job=>!job.NativePrepared&&!job.Task.IsCompleted&&
            !job.Cancellation.IsCancellationRequested&&Priority(job.Key).Tier>1&&
            !ReferenceEquals(job,protectedForward)&&
            !transfers.ContainsKey(job.Key)&&(wanted.Contains(job.Key)||!ReusableJob(job.Key)))
            .OrderByDescending(job=>job.Key,Comparer<Key>.Create(CompareWork)).ToArray();
        int count=TerrainWorkerAllocation.UrgentPreemptionCount(allowance,jobs.Count,cancelling,urgent.Count,victims.Length);
        // Multiple urgent requests can free multiple lanes. Never issue more
        // cancellations while previously retired lanes will satisfy demand.
        for(int i=0;i<count;i++){RecordScheduling(victims[i].Key,"cancelled","urgent waiting terrain needed worker capacity");victims[i].Cancellation.Cancel();CancelledJobs++;}
    }

    private bool BeginPhysicsPreparation(Job job,TerrainRingMeshGeometry.Data data)
    {
        var faces=job.Progress.GroundFaces;
        if(data.PreparedGroundShape is not null||faces.Length==0)return false;
        ulong began=Time.GetTicksUsec();
        // A private space is exclusively leased to one existing worker slot.
        // Independent native BVHs must not serialize behind a global lock, but
        // their concurrency and resident spaces stay within the stream's jobs.
        var service=physicsPreparations.FirstOrDefault(candidate=>
            !jobs.Values.Any(active=>ReferenceEquals(active.Progress.PhysicsPreparation,candidate)));
        if(service is null){service=new TerrainPhysicsPreparation();physicsPreparations.Add(service);}
        job.Progress.PhysicsPreparation=service;
        var shape=TerrainCollision.CreateRingGroundShape(faces);
        try{TerrainPhysicsPreparation.InitializeShape(shape);}
        catch{shape.Dispose();throw;}
        job.Progress.UnpublishedShape=shape;
        job.Progress.PhysicsMainAssignmentMilliseconds=(Time.GetTicksUsec()-began)/1000.0;
        long shapeBytes=faces.LongLength*48+4096;
        job.Progress.GroundFaces=Array.Empty<Vector3>();
        Volatile.Write(ref job.Progress.Stage,"native collision preparation");
        var token=job.Cancellation.Token;
        // Deliberately do not pass token to Task.Run: the body must execute its
        // cleanup even if the request is cancelled before scheduling begins.
        var task=Task.Run(()=>
        {
            ulong start=Time.GetTicksUsec();long allocation=GC.GetAllocatedBytesForCurrentThread();
            try
            {
                service.Prepare(shape,token);
                return data with{PreparedGroundShape=shape,PreparedGroundShapeBytes=shapeBytes,
                    AdditionalBytes=data.AdditionalBytes+shapeBytes};
            }
            // The main-thread completion/Dispose path owns this shape until
            // admission. Cancellation must not release a native shape here.
            finally
            {
                job.Progress.Milliseconds["native collision preparation"]=(Time.GetTicksUsec()-start)/1000.0;
                long allocated=GC.GetAllocatedBytesForCurrentThread()-allocation;
                job.Progress.AllocatedBytes+=allocated;
                job.Progress.Allocations["native collision preparation"]=allocated;
                Volatile.Write(ref job.Progress.Stage,"complete");
            }
        });
        jobs[job.Key]=job with{Task=task,NativePrepared=true};
        return true;
    }

    private Rect2[] publicationProtection=Array.Empty<Rect2>();
    private long publicationProtectionRevision;
    internal void ProtectPublicationRegions(Rect2[] regions)
    {
        if(publicationProtection.AsSpan().SequenceEqual(regions))return;
        publicationProtection=regions;publicationProtectionRevision++;lastPreparationAttempt=null;
    }
    private bool IsProtectedPublicationOwner(TerrainRingLayout.Patch patch)
    {
        if(publicationProtection.Length==0)return false;
        // Include one owned-patch seam halo; a neighboring numerical product
        // can change a cave parent's stitched endpoints without changing its key.
        var bounds=patch.Bounds.Grow((float)Math.Min(patch.Size,800));
        foreach(var region in publicationProtection)if(bounds.Intersects(region,true))return true;
        return false;
    }
    internal Func<TerrainRingLayout.Patch,bool>? EntranceSupport { get; set; }
    internal long EntranceSupportVersion{get;set;}
    private void RefreshCellTransfers()
    {
        if(requested is null||committed is null||committedSourceRevision!=revision)return;
        var scan=(generation,ready.Count,committed,EntranceSupportVersion,requiredSurfaceRevision);
        if(transferScan==scan)return;
        transferScan=scan;
        var published=committed.Patches;
        var existing=published.ToHashSet();
        var occupied=new HashSet<Vector3I>();
        // A completed transfer, a competing ordinary commit or new entrance
        // support may invalidate a pending parent mask. Keep unrelated valid
        // remasks across commits; their original numerical products stay useful.
        foreach(var key in transfers.Keys.ToArray())
        {
            var transfer=transfers[key];
            PromoteCanonicalTransfer(key);
            if(!existing.Contains(transfer.Parent)||existing.Contains(transfer.Child)||
                !wanted.Contains(KeyFor(transfer.Child))||RequiredSurfaceSupport(transfer.Child)||
                RequiredSurfaceSupport(transfer.Parent)||
                !TerrainLocalPublication.TryCellTransfer(published,transfer.Child,out var current)||current!=transfer)
            {
                transfers.Remove(key);transferReady.Remove(key);transferRevision++;
            }
            else occupied.Add(transfer.Parent.Key);
        }
        if(ready.Count==wanted.Count)return; // no partial mask is necessary once the final cut is ready
        // Never schedule unbounded intermediate mask variants. Each parent has
        // at most one in-flight replacement and all remasks use the normal
        // worker cap, native shape preparation and numerical product cache.
        int limit=Math.Clamp(MaximumWorkers,1,4);
        if(transfers.Count>=limit)return;
        foreach(var child in ready.Keys.Where(key=>!existing.Contains(key.Patch))
            .OrderBy(key=>key,Comparer<Key>.Create(CompareWork)))
        {
            if(transfers.Count>=limit)break;
            if(RequiredSurfaceSupport(child.Patch)||
                !TerrainLocalPublication.TryCellTransfer(published,child.Patch,out var transfer)||
                occupied.Contains(transfer.Parent.Key))continue;
            // A changing mouth/rim stays with the established atomic entrance
            // path. Ordinary solid ground can use the smaller transaction.
            if(RequiredSurfaceSupport(transfer.Parent))continue;
            var key=KeyFor(transfer.Remainder);
            transfers.Add(key,transfer);occupied.Add(transfer.Parent.Key);transferRevision++;
            if(ready.ContainsKey(key))continue;
            if(cache.TryGetValue(key,out var cached))
            {
                if(wanted.Contains(key)){ready[key]=cached.Data;RecordReady(key,Time.GetTicksUsec(),0,true,true);}
                else transferReady[key]=cached.Data;
                Touch(cached);
            }
            else if(!pending.Contains(key)&&!jobs.ContainsKey(key))pending.Add(key);
        }
    }

    private void TryStartIndependent(int allowance)
    {
        if(!AllowLocalPublication||blockedPublication!=preparedGeneration||!IsCurrent(blockedPublication)||
            independentTask is not null||independentReady is not null||allowance<=0||
            !ConcurrentPublication&&RunningJobs>=allowance||
            requested is null||committed is null||committedCut is null||committedTransition is null||
            preparedPlan is null||preparedCut is null||committedSourceRevision!=revision||committedResolution!=resolution)return;
        EnsurePriorities();
        var stamp=(generation,blockedPublication,ready.Count,publicationProtectionRevision,EntranceSupportVersion,publishedCount);
        if(lastIndependentAttempt==stamp)return;
        lastIndependentAttempt=stamp;
        var desired=requested;var active=committed;var parked=preparedPlan;
        var activeSources=committedSources;var parkedSources=preparedSources;
        var activeCut=committedCut;var parkedCut=preparedCut;
        var products=ready.Values.ToArray();var ranked=RankPatches(desired.Patches);
        var protectedOwners=ranked.Concat(active.Patches).Concat(parked.Patches).Where(IsProtectedPublicationOwner).ToHashSet();
        var groups=entranceGroups;var activeCache=committedTransition.Fork();var parkedCache=transitionCache.Fork();
        long request=generation,publication=blockedPublication;bool gpu=GpuGrids;
        independentCancellation=new CancellationTokenSource();var token=independentCancellation.Token;
        independentTask=Task.Run(()=>new IndependentAttempt(request,publication,
            TerrainIndependentPublication.Prepare(desired,ranked,products,active,activeSources,activeCut,activeCache,
                parked,parkedSources,parkedCut,parkedCache,groups,protectedOwners,gpu,()=>token.IsCancellationRequested)),token);
    }

    private void TryStartPreparation(int allowance)
    {
        bool trace=OS.GetCmdlineUserArgs().Contains("trace-scheduling");
        ulong phase=trace?Time.GetTicksUsec():0;
        void MarkPreparation(string name)
        {
            if(!trace)return;
            ulong now=Time.GetTicksUsec();
            if(now-phase>3000)GD.Print($"TERRAIN_PREPARATION {name} ms={(now-phase)/1000.0:F2} ready={ready.Count} transfers={transfers.Count}");
            phase=now;
        }
        if(preparedCut is not null){TryStartIndependent(allowance);return;}
        if(preparation is not null||independentTask is not null||requested is null||IsCoverageComplete||allowance<=0)return;
        int available=ready.Count;
        bool complete=available==wanted.Count;
        // An incompatible source revision/base size must still swap atomically.
        // Within one source, both initial additions and mixed replacements use
        // the same bounded transaction selector.
        bool compatible=committed is null||(committedSourceRevision==revision&&committedResolution==resolution&&requested.BaseSize==committed.BaseSize);
        bool local=AllowLocalPublication&&compatible;
        if(!complete&&!local)return;
        if(!complete&&committed is null&&available==0)return;
        if(RunningJobs>=allowance&&(!ConcurrentPublication||!complete&&!local))return;
        EnsurePriorities();
        MarkPreparation("priorities");
        if(local)RefreshCellTransfers();
        MarkPreparation("transfers");
        bool retireObsolete=IsNearbyPublished;
        var stamp=(generation,available,publishedCount,AllowLocalPublication,EntranceSupportVersion,requiredSurfaceRevision,transferRevision,publicationProtectionRevision,retireObsolete);
        if(lastPreparationAttempt==stamp)return;
        lastPreparationAttempt=stamp;
        var desired=requested;var prior=committed;var originals=committedSources;
        var source=desired.Patches.Select(KeyFor).Where(ready.ContainsKey).Select(key=>ready[key]).ToArray();
        var ranked=RankPatches(desired.Patches);
        var publicationGroups=entranceGroups;
        var protectedOwners=ranked.Concat(prior?.Patches??Array.Empty<TerrainRingLayout.Patch>()).Where(IsProtectedPublicationOwner).ToHashSet();
        MarkPreparation("snapshot and rank");
        int readyBudget=Math.Clamp(MaximumWorkers*2,1,8);
        // Only a ready remask and its ready child enter the atomic cut. Other
        // independent transactions can prepare while this mask is generating.
        var transferProducts=local&&!complete?transfers.Keys.Where(HasTransferProduct)
            .OrderBy(key=>key,Comparer<Key>.Create(CompareWork)).ToArray():Array.Empty<Key>();
        TerrainLocalPublication.CellTransfer? selectedTransfer=null;
        TerrainRingMeshGeometry.Data? selectedRemainder=null;
        if(transferProducts.Length>0)
        {
            var key=transferProducts[0];selectedTransfer=transfers[key];
            selectedRemainder=ready.TryGetValue(key,out var canonical)?canonical:transferReady[key];
        }
        long requestedGeneration=generation;preparationGeneration=generation;
        preparationCancellation=new CancellationTokenSource();var token=preparationCancellation.Token;
        preparation=Task.Run(()=>
        {
            var plan=desired;
            if(selectedTransfer is {} transfer&&selectedRemainder is {} remainder)
            {
                var child=source.First(data=>data.Patch==transfer.Child);
                source=originals.Where(data=>data.Patch!=transfer.Parent).Append(remainder).Append(child).ToArray();
                plan=desired with{Patches=source.Select(data=>data.Patch).ToArray(),Residency=prior?.Residency};
                complete=false;
            }
            else if(local)
            {
                var next=source.ToDictionary(d=>d.Patch);
                var oldPatches=prior?.Patches??Array.Empty<TerrainRingLayout.Patch>();
                var readyPatches=next.Keys.ToHashSet();
                // Never wait for a batch to become ready. If several already
                // ready ordinary owners are available, consume bounded ready
                // work in this frame's publication rather than recomputing the
                // entire visible cut once for every single numerical result.
                var patches=TerrainLocalPublication.Select(oldPatches,ranked,readyPatches,
                    ()=>token.IsCancellationRequested,readyBudget,entranceGroups:publicationGroups,
                    retireObsolete:retireObsolete,protectedOwners:protectedOwners);
                if(patches is null)
                {
                    if(!complete)return new Prepared(requestedGeneration,plan,null,false,Array.Empty<TerrainRingMeshGeometry.Data>());
                    // Final exact-cut reconciliation, including retirement-only
                    // requests or an already identical ownership set.
                }
                else if(!complete||!readyPatches.SetEquals(patches))
                {
                    var old=originals.ToDictionary(d=>d.Patch);
                    source=patches.Select(p=>next.TryGetValue(p,out var data)?data:old[p]).ToArray();
                    plan=desired with{Patches=patches,Residency=prior?.Residency};
                    complete=false;
                }
            }
            var cut=TerrainRingTransitions.Stitch(plan,source,()=>token.IsCancellationRequested,transitionCache,GpuGrids);
            return new Prepared(requestedGeneration,plan,cut,complete,source);
        },token);
    }
    private bool IsReady(TerrainRingLayout.Patch patch) => ready.ContainsKey(KeyFor(patch));
    public bool TryPrepare(out long preparedGeneration,out TerrainRingTransitions.Result? cut)
    {
        preparedGeneration=this.preparedGeneration;cut=null;if(requested is null||IsCoverageComplete||LastError.Length>0)return false;
        if(preparedGeneration>=0&&preparedCut is not null){cut=preparedCut;return true;}
        return false;
    }
    public bool IsCurrent(long preparedGeneration)=>!disposed&&preparedGeneration>=0&&this.preparedGeneration==preparedGeneration&&preparedCut is not null;
    public void RejectPrepared(long preparedGeneration,Exception error)
    {
        if(!IsCurrent(preparedGeneration))return;CancelIndependent();LastError=error.ToString();preparedCut=null;preparedPlan=null;preparedSources=Array.Empty<TerrainRingMeshGeometry.Data>();this.preparedGeneration=-1;
    }
    internal bool AcknowledgeIndependent(long publication,TerrainIndependentPublication.Transaction work)
    {
        if(!ReferenceEquals(ReadyIndependent(publication),work)||requested is null)return false;
        committed=work.PublishedPlan with{Camera=requested.Camera,CollisionInterests=requested.CollisionInterests,Residency=committed?.Residency};
        committedSources=work.PublishedSources;committedCut=work.PublishedCut;
        committedTransition=work.PublishedCache;
        committedSourceRevision=revision;committedResolution=resolution;
        preparedPlan=work.MergedPlan;preparedSources=work.MergedSources;preparedCut=work.MergedCut;
        transitionCache.Adopt(work.MergedCache);
        independentReady=null;lastIndependentAttempt=null;lastPreparationAttempt=null;transferScan=null;
        publishedCount=committed.Patches.Length;lastPublication=Time.GetTicksUsec();priorityRevision++;
        IndependentPublications++;if(completeEver)LocalPublications++;
        return true;
    }

    public bool Acknowledge(long preparedGeneration,bool recordVisibility=true)
    {
        if(!IsCurrent(preparedGeneration)||preparedCut is null||preparedPlan is null||requested is null)return false;
        CancelIndependent();
        bool exact=preparedPlan.Patches.ToHashSet().SetEquals(requested.Patches);
        if(completeEver&&!exact)LocalPublications++;
        committed=exact?requested:preparedPlan with{Camera=requested.Camera,CollisionInterests=requested.CollisionInterests,Residency=committed?.Residency};
        committedSources=preparedSources;committedCut=preparedCut;committedTransition=transitionCache.Fork();
        committedSourceRevision=revision;committedResolution=resolution;
        lastPreparationAttempt=null;lastPublication=Time.GetTicksUsec();priorityRevision++;
        preparedSources=Array.Empty<TerrainRingMeshGeometry.Data>();completeEver|=exact;
        publishedCount=preparedCut.Meshes.Length;preparedCut=null;preparedPlan=null;this.preparedGeneration=-1;
        foreach(var transfer in transfers.Values)
            if(committed.Patches.Contains(transfer.Child)&&committed.Patches.Contains(transfer.Remainder))
                CellTransfersPublished++;
        transferScan=null;
        if(recordVisibility)RecordPublishedVisibility();
        return true;
    }
    private void Store(Key key,TerrainRingMeshGeometry.Data data)
    {
        if(cache.TryGetValue(key,out var prior)){Touch(prior);return;}long bytes=Estimate(data);if(bytes>Math.Max(CacheBudgetBytes,0))return;var node=lru.AddLast(key);cache[key]=new Cached(data,bytes,node);cacheBytes+=bytes;
    }
    private static long Estimate(TerrainRingMeshGeometry.Data data)
    {
        // This builder always emits position, normal, color, two UVs and four RGBA float controls.
        // Use the owned layout lengths instead of copying packed arrays just to count their bytes.
        return data.ExtensionData.LongLength+data.AlienFlow.LongLength+data.AdditionalBytes+256+(long)data.Topology.VertexCount*120+(long)data.Topology.Indices.Length*sizeof(int);
    }
    private void Touch(Cached entry){lru.Remove(entry.Order);lru.AddLast(entry.Order);}
    private void RemoveCache(Key key){if(!cache.Remove(key,out var entry))return;prefetched.Remove(key);lru.Remove(entry.Order);cacheBytes-=entry.Bytes;}
    private void Trim(){while(cacheBytes>Math.Max(CacheBudgetBytes-(ShareSamples?TerrainSharedSamples.BudgetBytes:0)-groundCells.Bytes-transitionCache.BoundaryScratchBytes,0)&&lru.First is not null)RemoveCache(lru.First.Value);}
    public void Dispose()
    {
        if(disposed)return;
        if(OS.GetThreadCallerId()!=OS.GetMainThreadId())
            throw new InvalidOperationException("Terrain ring resources must be disposed on the Godot main thread.");
        disposed=true;
        CancelIndependent();
        preparationCancellation?.Cancel();
        foreach(var job in jobs.Values)job.Cancellation.Cancel();
        foreach(var job in jobs.Values)
        {
            try{job.Task.GetAwaiter().GetResult();}
            catch(OperationCanceledException){}
            catch(Exception error){LastError=error.ToString();}
            finally
            {
                job.Progress.UnpublishedShape?.Dispose();job.Progress.UnpublishedShape=null;
                job.Cancellation.Dispose();ReleaseBuilder(job.Builder);
            }
        }
        jobs.Clear();
        if(preparation is not null)
        {
            try{preparation.GetAwaiter().GetResult();}
            catch(OperationCanceledException){}
            catch(Exception error){LastError=error.ToString();}
            preparation=null;
        }
        preparationCancellation?.Dispose();preparationCancellation=null;
        if(independentTask is not null)
        {
            try{independentTask.GetAwaiter().GetResult();}
            catch(OperationCanceledException){}
            catch(Exception error){LastRetiredWorkerError=error.ToString();}
            independentTask=null;
        }
        independentCancellation?.Dispose();independentCancellation=null;
        committedTransition?.Clear();committedTransition=null;committedCut=null;
        foreach(var service in physicsPreparations)service.Dispose();
        physicsPreparations.Clear();
        foreach(var entry in idle)ReleaseBuilder(entry.Builder);
        idle.Clear();ready.Clear();cache.Clear();lru.Clear();wanted.Clear();wantedByTile.Clear();
        prefetch.Clear();prefetched.Clear();pending.Clear();transitionCache.Clear();
        outerTimings.Clear();outerStartDistances.Clear();outerTimingIdentity=null;
        // Flight products own prepared native shapes too. A disposed stream
        // must not retain the last speculative window until the host is GC'd.
        flightReady.Clear();flightQueue.Clear();flightWindow=null;flightCoverage=null;prefetchWindow=null;
        committedSources=preparedSources=Array.Empty<TerrainRingMeshGeometry.Data>();
        preparedCut=null;committed=preparedPlan=requested=null;cacheBytes=0;
        priorities.Clear();transfers.Clear();transferReady.Clear();transferScan=null;essentialSurfaceOwners.Clear();essentialSurfaceWork.Clear();essentialDependencyGroups=null;
        requiredSurfaceRegions=Array.Empty<Rect2>();pendingEntranceRegions=Array.Empty<Rect2>();
        foregroundEntranceRimOwners.Clear();foregroundEntranceRimPreviews.Clear();
        priorityRegions.Clear();coverageTiers.Clear();dependencyGroups.Clear();
        publicationTimings.Clear();publicationLatency.Clear();completionLatencyMilliseconds.Clear();schedulingHistory.Clear();
        entranceGroups=Array.Empty<HashSet<TerrainRingLayout.Patch>>();dependencyCommitted=null;
    }
}
