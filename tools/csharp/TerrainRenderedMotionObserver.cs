using Godot;
using PredatorIsle.Terrain;
using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Threading;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

/// <summary>
/// Additive diagnostics for the unchanged rendered TerrainFlightCheck. This
/// node does not participate in that fixture's acceptance, move its camera,
/// request terrain work, change a budget, or call SceneTree.Quit.
/// </summary>
public partial class TerrainRenderedMotionObserver : Node
{
    private const int FrameCapacity=512,SnapshotCapacity=12,RowLimit=24;
    private const ulong MinimumSnapshotUsec=500000;
    private const string Mode="terrain-rendered-motion";
    private const BindingFlags Fields=BindingFlags.Instance|BindingFlags.NonPublic;
    private static readonly JsonSerializerOptions JsonOptions=new()
    {WriteIndented=true,PropertyNamingPolicy=JsonNamingPolicy.SnakeCaseLower};
    private static readonly JsonSerializerOptions Compact=new()
    {PropertyNamingPolicy=JsonNamingPolicy.SnakeCaseLower};
    private static readonly string[] ProgressScalars={
        "requested","ready","pending","jobs","priority_focus","terrain_worker_allowance","cave_active_jobs",
        "terrain_worker_demand","terrain_urgent_worker_needed","distant_surface_deferred","shared_worker_capacity",
        "publication_native_reserved_slots","publication_native_dispatches","publication_wait","seconds_since_publication",
        "active","staged","complete","generation","error","workers","streaming_last_ms","streaming_frames",
        "nearby_published","local_publications","last_upload_ms","renderer","display","shader_quality","generation_backend"};
    private readonly Dictionary<string,FieldInfo> fixtureFields=new(StringComparer.Ordinal);
    private readonly Dictionary<string,FieldInfo> terrainFields=new(StringComparer.Ordinal);
    private FieldInfo? dependencyGroupsField;
    private global::TerrainFlightCheck? fixture;
    private readonly TimingSample[] frames=new TimingSample[FrameCapacity];
    private readonly List<object> snapshots=new(SnapshotCapacity);
    // Four scalar records at most. Signal callbacks never reacquire scene state.
    private const int FirstDrawLimit=2;
    private readonly ConcurrentQueue<object> firstDrawMarkers=new();
    private readonly ConcurrentQueue<string> firstDrawErrors=new();
    private Callable firstPreDrawCallable,firstPostDrawCallable;
    private bool firstPreDrawConnected,firstPostDrawConnected;
    private int firstPreDrawCount,firstPostDrawCount,firstDrawStopped,observerThreadId,firstDrawThreadMismatches;
    private long firstDrawErrorCount;
    private DrawContext? firstDrawContext;
    private sealed record DrawContext(long Callback,ulong SampledUsec,string Phase,
        long TerrainSerial,double? SceneWallSeconds,bool FixtureProcessing);
    private const string FirstDrawScope="First two signals of each kind after this observer subscribes, not necessarily the first engine draws. Signal context is an immutable copy of the last ordinary observer callback, never a fresh terrain/tree/viewport query. CLR total-memory is sampled without collection; heap/committed/fragmentation values describe the last reported GC. Rendering counters cover Godot-tracked textures/render buffers and geometry buffers; video total overlaps those categories and excludes compiler/JIT, Jolt, other native allocations and untracked driver memory. Sequential counters are not an atomic memory breakdown. scalar_capture_ms ends before marker serialization and console flushing. Signal capture, reporting and disconnection add observation overhead outside observer_total_ms.";
    private readonly List<string> errors=new(8);
    private readonly Dictionary<string,string> sourceHashes=new(StringComparer.Ordinal);
    private readonly Dictionary<string,long> phaseCallbacks=new(StringComparer.Ordinal);
    private readonly Dictionary<string,double> phaseWallSums=new(StringComparer.Ordinal);
    private readonly Dictionary<string,double> phaseDeltaSums=new(StringComparer.Ordinal);
    private readonly Dictionary<string,double> phaseMaximumWall=new(StringComparer.Ordinal);
    private long callbacks;
    private int frameCount,frameCursor,previousTicks,previousNear,startupSnapshots,snapshotIntervalSkips,snapshotBudgetSkips;
    private ulong lastCallback,lastSnapshot,readyUsec,firstFlightMs,firstStoppedMs;
    private string priorPhase="",lastSnapshotReason="",finalUnavailable="No completed fixture callback observed.";
    private bool? previousNearObservation;
    private bool everProcessing,finalLiveCaptured,recorded,initialized;
    private double observerMs,snapshotMs;
    private string reportPath="",assemblySha="",moduleId="",assemblyHashStatus="";
    private BlockingState? sampledBlocking;
    private TimingSample? lastLive;
    private object? finalCounters;
    private readonly record struct BlockingState(int Partition,int Committed,int Active,int Staged,int Ready,int Jobs,int UploadIndex,string Wait);
    private readonly record struct TimingSample(long Callback,ulong Usec,double? WallIntervalMs,double ProcessDeltaMs,string Phase,
        ulong FixtureStartMs,ulong FlightStartMs,ulong StationaryStartMs,ulong StoppedMs,
        double? SceneWallSeconds,double? SinceFlightSeconds,float X,float Y,float Z,
        int FineX,int FineZ,int FixtureTicks,int FixtureNear,int TickDelta,int NearDelta,bool? NearAtThisFixtureCallback,
        bool FixtureProcessing,long TerrainSerial,double TerrainStreamingMs,double ViewportCpuMs,double ViewportGpuMs,
        int Partition,int Committed,int Active,int Staged,int Ready,int Jobs,int UploadIndex,string PublicationWait);

    public override void _Ready()
    {
        // SceneTree's pinned process loop continues the node snapshot after
        // Quit merely sets _quit. The late callback can therefore capture the
        // fixture's true->false process transition before world teardown.
        ProcessPriority=int.MaxValue;
        SetPhysicsProcess(false);
        try
        {
            readyUsec=Time.GetTicksUsec();observerThreadId=System.Environment.CurrentManagedThreadId;
            reportPath=ProjectSettings.GlobalizePath("res://data/csharp_check_"+Mode+"_latest.json");
            fixture=GetParent() as global::TerrainFlightCheck ??
                throw new InvalidOperationException("Motion observer requires the original TerrainFlightCheck parent.");
            foreach(string name in new[]{"terrain","camera","start","flight","stationaryStart","stopped","ticks","near",
                "movingRings","initialRings","seen","groundChecks","holes","caveChecks","caveGaps","firstSecond","firstThird"})
                fixtureFields.Add(name,Field(typeof(global::TerrainFlightCheck),name));
            foreach(string name in new[]{"ringStream","ringUploadIndex","ringPublicationWait"})
                terrainFields.Add(name,Field(typeof(ChunkTerrain),name));
            dependencyGroupsField=Field(typeof(TerrainRingStream),"dependencyGroups");
            string[] expected={"frame-pacing","frame-pacing-fixture","warm","audit-ground"};
            if(!OS.GetCmdlineUserArgs().SequenceEqual(expected))
                throw new InvalidOperationException("Diagnostic requires exactly the original straight rendered-flight arguments.");
            using(var identity=MigrationEvidence.AssemblyIdentity())
            {
                assemblySha=ReadString(identity,"sha256");
                moduleId=ReadString(identity,"module_version_id");
                assemblyHashStatus=ReadString(identity,"hash_status");
            }
            foreach(string path in new[]{"tools/csharp/TerrainFlightCheck.cs","tools/csharp/terrain_flight_check.tscn",
                "tools/csharp/TerrainRenderedMotionObserver.cs","tools/csharp/terrain_rendered_motion_diagnostic.tscn",
                "project.godot","config/world/terrain_settings.tres","config/world/terrain_rings.tres"})
            {
                string absolute=ProjectSettings.GlobalizePath("res://"+path);
                using var input=File.OpenRead(absolute);
                sourceHashes[path]=Convert.ToHexString(SHA256.HashData(input)).ToLowerInvariant();
            }
            initialized=true;
            SubscribeFirstDrawSignals();
            GD.Print("RENDERED_MOTION_START "+System.Text.Json.JsonSerializer.Serialize(new
            {ready_usec=readyUsec,mode=Mode,process_priority=ProcessPriority,arguments=expected,
             frame_capacity=FrameCapacity,snapshot_capacity=SnapshotCapacity,minimum_snapshot_usec=MinimumSnapshotUsec,
             first_draw_limit_per_signal=FirstDrawLimit,observer_managed_thread_id=observerThreadId,first_draw_scope=FirstDrawScope,
             fixture_acceptance_participant=false,original_result_recomputed=false},Compact));
        }
        catch(Exception exception){RecordError("ready",exception);RetireFirstDrawSignals(stop:true);SetProcess(false);}
    }


    private void SubscribeFirstDrawSignals()
    {
        firstPreDrawCallable=Callable.From(()=>CaptureFirstDraw(pre:true));
        firstPostDrawCallable=Callable.From(()=>CaptureFirstDraw(pre:false));
        if(RenderingServer.Singleton.Connect(RenderingServer.SignalName.FramePreDraw,firstPreDrawCallable)!=Error.Ok)
            throw new InvalidOperationException("Could not subscribe to frame_pre_draw.");
        firstPreDrawConnected=true;
        if(RenderingServer.Singleton.Connect(RenderingServer.SignalName.FramePostDraw,firstPostDrawCallable)!=Error.Ok)
            throw new InvalidOperationException("Could not subscribe to frame_post_draw.");
        firstPostDrawConnected=true;
    }

    private void CaptureFirstDraw(bool pre)
    {
        if(Volatile.Read(ref firstDrawStopped)!=0)return;
        int ordinal=pre?Interlocked.Increment(ref firstPreDrawCount):Interlocked.Increment(ref firstPostDrawCount);
        if(ordinal>FirstDrawLimit)return;
        long began=System.Diagnostics.Stopwatch.GetTimestamp();
        int thread=System.Environment.CurrentManagedThreadId;
        try
        {
            // Godot4.6.1 emits pre_draw on the main thread and defers threaded
            // post_draw steps to it. Still avoid all native counter queries if
            // an unexpected callback thread is observed.
            bool onObserverThread=thread==observerThreadId;
            if(!onObserverThread)Interlocked.Increment(ref firstDrawThreadMismatches);
            ulong? engineUsec=onObserverThread?Time.GetTicksUsec():null;
            var context=Volatile.Read(ref firstDrawContext);
            long managedBytes=GC.GetTotalMemory(forceFullCollection:false);
            var gc=GC.GetGCMemoryInfo();
            ulong? textures=null,buffers=null,video=null;
            if(onObserverThread)
            {
                textures=(ulong)RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TextureMemUsed);
                buffers=(ulong)RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.BufferMemUsed);
                video=(ulong)RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.VideoMemUsed);
            }
            var marker=new
            {
                kind=pre?"frame_pre_draw":"frame_post_draw",ordinal,
                utc=DateTime.UtcNow.ToString("O"),engine_usec=engineUsec,
                managed_thread_id=thread,observer_managed_thread_id=observerThreadId,
                latest_observer_context=context,
                managed_total_memory_bytes=managedBytes,
                gc_collection_counts=new[]{GC.CollectionCount(0),GC.CollectionCount(1),GC.CollectionCount(2)},
                gc_last_info=new{index=gc.Index,generation=gc.Generation,heap_size_bytes=gc.HeapSizeBytes,
                    fragmented_bytes=gc.FragmentedBytes,total_committed_bytes=gc.TotalCommittedBytes},
                gc_is_server=System.Runtime.GCSettings.IsServerGC,
                rendering_counters_read=onObserverThread,
                rendering_counter_status=onObserverThread?"read on observer thread":"skipped: callback thread differs",
                rendering_texture_and_render_buffer_bytes=textures,
                rendering_geometry_buffer_bytes=buffers,rendering_video_total_bytes=video,
                scalar_capture_ms=System.Diagnostics.Stopwatch.GetElapsedTime(began).TotalMilliseconds
            };
            firstDrawMarkers.Enqueue(marker);
            // Flush before returning to the potentially expensive draw. These
            // markers survive a native bound failure without a semantic report.
            Console.WriteLine("RENDERED_MOTION_DRAW "+System.Text.Json.JsonSerializer.Serialize(marker,Compact));
            Console.Out.Flush();
        }
        catch(Exception exception)
        {
            RecordFirstDrawError((pre?"pre_draw":"post_draw")+": "+exception.GetType().FullName+": "+exception.Message);
            Console.WriteLine("RENDERED_MOTION_DIAGNOSTIC_FAILURE first-draw "+exception.GetType().FullName);
            Console.Out.Flush();
        }
        finally
        {
            // Connect/disconnect stays on the observer thread. An unexpected
            // signal thread only records CLR data; Process/ExitTree retires it.
            if(thread==observerThreadId)RetireFirstDrawSignals();
        }
    }

    private void RecordFirstDrawError(string detail)
    {
        if(Interlocked.Increment(ref firstDrawErrorCount)<=8)firstDrawErrors.Enqueue(detail);
        Interlocked.Exchange(ref firstDrawStopped,1);
    }

    private void RetireFirstDrawSignals(bool stop=false)
    {
        if(stop)Interlocked.Exchange(ref firstDrawStopped,1);
        if(!firstPreDrawConnected&&!firstPostDrawConnected)
        {
            firstPreDrawCallable=default;firstPostDrawCallable=default;
            Volatile.Write(ref firstDrawContext,null);return;
        }
        if(System.Environment.CurrentManagedThreadId!=observerThreadId)return;
        bool stopped=Volatile.Read(ref firstDrawStopped)!=0;
        if(firstPreDrawConnected&&(stopped||Volatile.Read(ref firstPreDrawCount)>=FirstDrawLimit))
            Disconnect(RenderingServer.SignalName.FramePreDraw,ref firstPreDrawCallable,ref firstPreDrawConnected);
        if(firstPostDrawConnected&&(stopped||Volatile.Read(ref firstPostDrawCount)>=FirstDrawLimit))
            Disconnect(RenderingServer.SignalName.FramePostDraw,ref firstPostDrawCallable,ref firstPostDrawConnected);
        if(!firstPreDrawConnected&&!firstPostDrawConnected)
        {Interlocked.Exchange(ref firstDrawStopped,1);Volatile.Write(ref firstDrawContext,null);}
        void Disconnect(StringName signal,ref Callable callable,ref bool connected)
        {
            try
            {
                if(RenderingServer.Singleton.IsConnected(signal,callable))
                    RenderingServer.Singleton.Disconnect(signal,callable);
                connected=false;callable=default;
            }
            catch(Exception exception)
            {
                RecordFirstDrawError("disconnect "+signal+": "+exception.GetType().FullName+": "+exception.Message);
            }
        }
    }

    private static FieldInfo Field(Type type,string name)=>type.GetField(name,Fields)??
        throw new MissingFieldException(type.FullName,name);
    private T Fixture<T>(string name)=>(T)(fixtureFields[name].GetValue(fixture) ??
        throw new InvalidOperationException("Fixture field is unavailable: "+name));

    public override void _Process(double delta)
    {
        RetireFirstDrawSignals();
        if(!initialized||recorded||fixture is null)return;
        ulong entered=Time.GetTicksUsec();
        try
        {
            bool processing=fixture.IsProcessing();
            everProcessing|=processing;
            if(fixtureFields["terrain"].GetValue(fixture) is not ChunkTerrain terrain ||
                fixtureFields["camera"].GetValue(fixture) is not Node3D camera ||
                !GodotObject.IsInstanceValid(terrain)||!GodotObject.IsInstanceValid(camera)||
                !terrain.IsInsideTree()||!camera.IsInsideTree())
            {finalUnavailable="Terrain/camera unavailable at observer callback; no native owner query attempted.";return;}
            var stream=terrainFields["ringStream"].GetValue(terrain) as TerrainRingStream;
            ulong start=Fixture<ulong>("start"),flight=Fixture<ulong>("flight"),stationary=Fixture<ulong>("stationaryStart"),
                stopped=Fixture<ulong>("stopped");
            if(flight!=0&&firstFlightMs==0)firstFlightMs=flight;
            if(stopped!=0&&firstStoppedMs==0)firstStoppedMs=stopped;
            string phase=flight!=0?(stopped!=0?"stopped":"moving"):stationary!=0?"stationary":"startup";
            int ticks=Fixture<int>("ticks"),near=Fixture<int>("near");
            int tickDelta=ticks-previousTicks,nearDelta=near-previousNear;
            bool? observedNear=tickDelta==1?nearDelta==1:null;
            previousTicks=ticks;previousNear=near;
            Vector3 position=camera.GlobalPosition;Vector2I cell=terrain.world_to_chunk(position);
            int upload=(int)(terrainFields["ringUploadIndex"].GetValue(terrain)??-1);
            string wait=(string?)terrainFields["ringPublicationWait"].GetValue(terrain)??"";
            var blocking=new BlockingState(terrain.partition_revision,terrain.committed_revision,
                terrain._active_chunks.Count,terrain._staged.Count,stream?.ReadyPatches??0,stream?.RunningJobs??0,upload,wait);
            Rid viewport=GetViewport().GetViewportRid();
            double? interval=lastCallback==0?null:(entered-lastCallback)/1000.0;
            var sample=new TimingSample(++callbacks,entered,interval,delta*1000.0,phase,start,flight,stationary,stopped,
                start==0?null:(entered/1000.0-start)/1000.0,flight==0?null:(entered/1000.0-flight)/1000.0,
                position.X,position.Y,position.Z,cell.X,cell.Y,ticks,near,tickDelta,nearDelta,observedNear,processing,
                terrain.StreamingFrameSerial,terrain.LastTerrainStreamingMilliseconds,
                RenderingServer.ViewportGetMeasuredRenderTimeCpu(viewport),RenderingServer.ViewportGetMeasuredRenderTimeGpu(viewport),
                blocking.Partition,blocking.Committed,blocking.Active,blocking.Staged,blocking.Ready,blocking.Jobs,upload,wait);
            lastLive=sample;lastCallback=entered;
            if(Volatile.Read(ref firstDrawStopped)==0)
                Volatile.Write(ref firstDrawContext,new DrawContext(sample.Callback,sample.Usec,sample.Phase,
                    sample.TerrainSerial,sample.SceneWallSeconds,sample.FixtureProcessing));
            frames[frameCursor]=sample;frameCursor=(frameCursor+1)%FrameCapacity;frameCount=Math.Min(frameCount+1,FrameCapacity);
            phaseCallbacks[phase]=phaseCallbacks.GetValueOrDefault(phase)+1;
            phaseDeltaSums[phase]=phaseDeltaSums.GetValueOrDefault(phase)+sample.ProcessDeltaMs;
            if(interval is {} elapsed)
            {
                phaseWallSums[phase]=phaseWallSums.GetValueOrDefault(phase)+elapsed;
                phaseMaximumWall[phase]=Math.Max(phaseMaximumWall.GetValueOrDefault(phase),elapsed);
            }
            bool finish=everProcessing&&!processing;
            string? reason=finish?"fixture-processing-disabled":
                observedNear is false&&previousNearObservation is not false?"first-near-detail-loss":
                observedNear is true&&previousNearObservation is false?"near-detail-recovery":
                priorPhase!=phase?"phase-"+phase:
                observedNear is false&&sampledBlocking!=blocking?"changed-blocking-state-during-loss":
                observedNear is false&&entered-lastSnapshot>=2000000?"sustained-near-detail-loss":
                phase=="startup"&&startupSnapshots<2&&(lastSnapshot==0||entered-lastSnapshot>=5000000)?"startup-progress":null;
            if(reason is not null)
            {
                if(lastSnapshot!=0&&entered-lastSnapshot<MinimumSnapshotUsec)
                {
                    snapshotIntervalSkips++;
                    if(finish)finalUnavailable="Final scalar sample captured; full progress snapshot skipped because the last snapshot is less than500ms old.";
                }
                else if(snapshots.Count>=SnapshotCapacity-(finish?0:1))
                {
                    snapshotBudgetSkips++;
                    if(finish)finalUnavailable="Final scalar sample captured; full progress snapshot budget exhausted.";
                }
                else if(phase!="startup"||startupSnapshots<2||finish)
                {
                    CaptureProgress(terrain,stream,position,cell,sample,reason);
                    sampledBlocking=blocking;lastSnapshot=entered;lastSnapshotReason=reason;
                    if(phase=="startup")startupSnapshots++;
                    if(finish)finalUnavailable="";
                }
            }
            if(observedNear.HasValue)previousNearObservation=observedNear;
            priorPhase=phase;
            if(finish)
            {
                finalLiveCaptured=true;
                finalCounters=FixtureCounters();
                observerMs+=(Time.GetTicksUsec()-entered)/1000.0;
                WriteReport(beforeTeardown:true);
                SetProcess(false);
                return;
            }
        }
        catch(Exception exception){RecordError("process",exception);RetireFirstDrawSignals(stop:true);SetProcess(false);}
        observerMs+=(Time.GetTicksUsec()-entered)/1000.0;
    }

    private object FixtureCounters()
    {
        var moving=Fixture<HashSet<Vector3I>>("movingRings");
        return new
        {
            moving_middle160_tiles=moving.Count(key=>key.Z==1),moving_middle800_tiles=moving.Count(key=>key.Z==2),
            initial_tiles=Fixture<HashSet<Vector3I>>("initialRings").Count,
            fine_covered_cells=Fixture<HashSet<Vector3I>>("seen").Count,
            logical_ground_checks=Fixture<int>("groundChecks"),logical_ground_holes=Fixture<int>("holes"),
            cave_checks=Fixture<int>("caveChecks"),cave_gaps=Fixture<int>("caveGaps"),
            first160_seconds=Fixture<double>("firstSecond"),first800_seconds=Fixture<double>("firstThird"),
            scope="Read-only original fixture counters, not a recomputation or replacement of its final boolean/exit."
        };
    }

    private void CaptureProgress(ChunkTerrain terrain,TerrainRingStream? stream,Vector3 position,Vector2I cell,
        TimingSample sample,string reason)
    {
        ulong began=Time.GetTicksUsec();
        using D progress=terrain.get_ring_progress();
        var targets=new HashSet<Vector3I>{new(cell.X,cell.Y,0)};
        var groups=new HashSet<int>();
        var owners=new List<object>(10);
        var dependencies=stream is null?null:dependencyGroupsField?.GetValue(stream) as Dictionary<TerrainRingLayout.Patch,int>;
        TerrainRingLayout.Plan? requested=terrain.RequestedRingPlan,committed=stream?.Committed;
        void Owner(string point,double x,double z)
        {
            var want=requested?.Owner(x,z);var current=committed?.Owner(x,z);
            if(want is {} patch)
            {
                targets.Add(patch.Key);
                if(dependencies is not null&&dependencies.TryGetValue(patch,out int group)&&group>=0)groups.Add(group);
            }
            owners.Add(new{point,x,z,requested_equals_committed=want==current,
                requested=PatchState(want,terrain,dependencies),committed=PatchState(current,terrain,dependencies)});
        }
        Owner("camera",position.X,position.Z);
        for(int z=-1;z<=1;z++)for(int x=-1;x<=1;x++)
            Owner($"logical-ground-cell({x},{z})",(cell.X+x+.5)*terrain.chunk_size,(cell.Y+z+.5)*terrain.chunk_size);
        // Match the original fixture's middle-tile neighborhood without
        // enumerating any live inventory on ordinary callbacks.
        var middleTargets=new List<object>(18);
        var initial=Fixture<HashSet<Vector3I>>("initialRings");
        if(requested is not null)
            foreach(var patch in requested.Patches)
            {
                if(patch.Key.Z is <1 or >2)continue;
                if(Math.Abs(patch.Key.X-Math.Floor(position.X/patch.Size))>1||
                    Math.Abs(patch.Key.Y-Math.Floor(position.Z/patch.Size))>1)continue;
                targets.Add(patch.Key);
                if(dependencies is not null&&dependencies.TryGetValue(patch,out int group)&&group>=0)groups.Add(group);
                middleTargets.Add(new{initial_key=initial.Contains(patch.Key),state=PatchState(patch,terrain,dependencies)});
            }
        var scalars=new Dictionary<string,object?>(StringComparer.Ordinal);
        foreach(string name in ProgressScalars)scalars[name]=ReadValue(progress,name,new CopyBudget());
        using D ground=terrain.GroundPublicationState(cell);
        var details=new Dictionary<string,object?>
        {
            ["number"]=snapshots.Count+1,["reason"]=reason,["sample"]=sample,
            ["requested_plan_camera"]=requested is null?null:new[]{requested.Camera.X,requested.Camera.Y},
            ["requested_plan_patch_count"]=requested?.Patches.Length??0,
            ["committed_plan_patch_count"]=committed?.Patches.Length??0,
            ["camera_and_nine_logical_ground_owners"]=owners,["camera_middle160_and800_neighborhood"]=middleTargets,
            ["target_dependency_groups"]=groups.OrderBy(v=>v).ToArray(),["progress_scalars"]=scalars,
            ["pending_work"]=SelectedRows(progress,"pending_work",targets,groups),
            ["pending_publication"]=SelectedRows(progress,"pending_publication",targets,groups),
            ["job_stages"]=SelectedRows(progress,"job_stages",targets,groups),
            ["rings"]=ReadValue(progress,"rings",new CopyBudget()),
            ["ground_publication"]=CopyDictionary(ground,new CopyBudget(),0),
            ["main_stage_timings"]=ReadValue(progress,"main_stage_timings",new CopyBudget()),
            ["scope"]="One bounded diagnostic query of the existing progress getters; requested/committed geometry owners and published node identity are distinct. Coverage is logical, not new physical rays. Owner/dependency rows are point-in-time; truncation counts remain explicit."
        };
        double elapsed=(Time.GetTicksUsec()-began)/1000.0;snapshotMs+=elapsed;details["observer_snapshot_ms"]=elapsed;
        snapshots.Add(details);
        string line=System.Text.Json.JsonSerializer.Serialize(details,Compact);
        if(System.Text.Encoding.UTF8.GetByteCount(line)<=65536)GD.Print("RENDERED_MOTION_SNAPSHOT "+line);
        else GD.Print("RENDERED_MOTION_SNAPSHOT "+System.Text.Json.JsonSerializer.Serialize(new
        {number=snapshots.Count,reason,sample,console_details_omitted=true,full_details_retained_in_report=true,
         complete_snapshot_bytes=System.Text.Encoding.UTF8.GetByteCount(line),
         complete_snapshot_sha256=Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(line))).ToLowerInvariant()},Compact));
    }

    private static object? PatchState(TerrainRingLayout.Patch? nullable,ChunkTerrain terrain,
        Dictionary<TerrainRingLayout.Patch,int>? groups)
    {
        if(nullable is not {} patch)return null;
        ulong? nodeId=null;bool? visible=null;ulong? published=null;
        if(terrain._active_chunks.TryGetValue(patch.Key,out var raw))
        {
            using(raw)
            {
                if(raw.AsGodotObject() is MeshInstance3D node&&GodotObject.IsInstanceValid(node))
                {
                    nodeId=node.GetInstanceId();visible=node.IsVisibleInTree();
                    using var when=node.GetMeta("published_usec",0);
                    published=(ulong)Math.Max(0,when.AsInt64());
                }
            }
        }
        return new{key=new[]{patch.Key.X,patch.Key.Y,patch.Key.Z},patch.Size,patch.OriginX,patch.OriginZ,
            hole_bits=patch.Hole.CoveredBits,patch.DetailDivisor,patch.LocalGround,patch.ExactGroundCells,
            dependency_group=groups is not null&&groups.TryGetValue(patch,out int group)?group:-1,
            active_same_key_node_id=nodeId,active_same_key_visible=visible,published_usec=published,
            staged_same_key=terrain._staged.ContainsKey(patch.Key),
            same_key_note="A same-key node alone does not prove equal requested coverage/source or physical readiness."};
    }

    private static object SelectedRows(D progress,string name,HashSet<Vector3I> targets,HashSet<int> groups)
    {
        using var key=Variant.From(name);
        if(!progress.TryGetValue(key,out var value))return new{available=false};
        using(value)
        {
            if(value.VariantType!=Variant.Type.Array)return new{available=false,actual_type=value.VariantType.ToString()};
            using A rows=value.AsGodotArray();
            var preferred=new List<int>(RowLimit);var groupRows=new List<int>(RowLimit);
            var fallback=new List<int>(RowLimit);int matchedKeys=0,matchedGroups=0;
            for(int i=0;i<rows.Count;i++)
            {
                using var raw=rows[i];
                if(raw.VariantType!=Variant.Type.Dictionary)continue;
                using D row=raw.AsGodotDictionary();
                bool target=false,dependency=false;
                using(var field=Variant.From("key"))
                    if(row.TryGetValue(field,out var rowKey))
                    {using(rowKey)target=rowKey.VariantType==Variant.Type.Vector3I&&targets.Contains(rowKey.AsVector3I());}
                using(var field=Variant.From("dependency_group"))
                    if(row.TryGetValue(field,out var group))
                    {using(group)dependency=group.VariantType==Variant.Type.Int&&groups.Contains(group.AsInt32());}
                if(target){matchedKeys++;if(preferred.Count<RowLimit)preferred.Add(i);}
                else if(dependency){matchedGroups++;if(groupRows.Count<RowLimit)groupRows.Add(i);}
                else if(fallback.Count<RowLimit)fallback.Add(i);
            }
            foreach(int i in groupRows){if(preferred.Count==RowLimit)break;preferred.Add(i);}
            foreach(int i in fallback){if(preferred.Count==RowLimit)break;preferred.Add(i);}
            var copies=new List<object?>(preferred.Count);var budget=new CopyBudget();
            foreach(int i in preferred){using var raw=rows[i];copies.Add(CopyValue(raw,budget,0));}
            return new{available=true,total_rows=rows.Count,matched_target_keys=matchedKeys,matched_additional_dependency_rows=matchedGroups,
                retained_rows=copies.Count,omitted_rows=rows.Count-copies.Count,rows=copies,
                selection="Camera/nine logical-ground owners and middle160/800 neighborhood keys first, then their dependency groups, then existing priority order; at most24rows. Omitted rows remain counted."};
        }
    }

    private sealed class CopyBudget{public int Remaining=512;}
    private static string ReadString(D source,string name)
    {
        using var key=Variant.From(name);
        if(!source.TryGetValue(key,out var value))return "";
        using(value)return value.AsString();
    }
    private static object? ReadValue(D source,string name,CopyBudget budget)
    {
        using var key=Variant.From(name);
        if(!source.TryGetValue(key,out var value))return new{missing=true};
        using(value)return CopyValue(value,budget,0);
    }
    private static object? CopyValue(Variant value,CopyBudget budget,int depth)
    {
        if(--budget.Remaining<0||depth>5)return new{truncated=true,reason="Value/depth budget"};
        switch(value.VariantType)
        {
            case Variant.Type.Nil:return null;
            case Variant.Type.Bool:return value.AsBool();
            case Variant.Type.Int:return value.AsInt64();
            case Variant.Type.Float:
                double number=value.AsDouble();return double.IsFinite(number)?number:new{nonfinite=number.ToString(System.Globalization.CultureInfo.InvariantCulture)};
            case Variant.Type.String:
            case Variant.Type.StringName:
                string text=value.AsString();return text.Length<=512?text:new{text=text[..512],omitted_characters=text.Length-512};
            case Variant.Type.Vector2:var v2=value.AsVector2();return new[]{v2.X,v2.Y};
            case Variant.Type.Vector2I:var i2=value.AsVector2I();return new[]{i2.X,i2.Y};
            case Variant.Type.Vector3:var v3=value.AsVector3();return new[]{v3.X,v3.Y,v3.Z};
            case Variant.Type.Vector3I:var i3=value.AsVector3I();return new[]{i3.X,i3.Y,i3.Z};
            case Variant.Type.Dictionary:
                using(var dictionary=value.AsGodotDictionary())return CopyDictionary(dictionary,budget,depth+1);
            case Variant.Type.Array:
                using(var array=value.AsGodotArray())
                {
                    var items=new List<object?>(Math.Min(array.Count,RowLimit));
                    for(int i=0;i<array.Count&&i<RowLimit&&budget.Remaining>0;i++)
                    {using var item=array[i];items.Add(CopyValue(item,budget,depth+1));}
                    return new{total_items=array.Count,retained_items=items.Count,omitted_items=array.Count-items.Count,items};
                }
            default:return new{unsupported_variant_type=value.VariantType.ToString(),native_object_retained=false};
        }
    }
    private static object CopyDictionary(D source,CopyBudget budget,int depth)
    {
        var fields=new Dictionary<string,object?>(StringComparer.Ordinal);
        foreach(var pair in source)
        {
            using var key=pair.Key;using var value=pair.Value;
            if(fields.Count==32||budget.Remaining<=0)break;
            fields[key.AsString()]=CopyValue(value,budget,depth+1);
        }
        return new{total_fields=source.Count,retained_fields=fields.Count,omitted_fields=source.Count-fields.Count,fields};
    }

    private void RecordError(string phase,Exception exception)
    {
        if(errors.Count<8)errors.Add(phase+": "+exception.GetType().FullName+": "+exception.Message);
        finalUnavailable="Observer capture failed; original native result remains authoritative.";
        GD.Print("RENDERED_MOTION_DIAGNOSTIC_FAILURE "+phase+" "+exception.GetType().FullName);
    }

    private void WriteReport(bool beforeTeardown)
    {
        RetireFirstDrawSignals(stop:true);
        while(firstDrawErrors.TryDequeue(out string? detail))
            RecordError("first-draw",new InvalidOperationException(detail));
        if(recorded||reportPath.Length==0)return;
        var chronological=new TimingSample[frameCount];
        for(int i=0;i<frameCount;i++)chronological[i]=frames[(frameCursor-frameCount+i+FrameCapacity)%FrameCapacity];
        bool complete=initialized&&finalLiveCaptured&&lastLive.HasValue&&snapshots.Count>0&&errors.Count==0&&assemblySha.Length==64;
        var result=new
        {
            passed=complete,checks=0,mode=Mode,utc=DateTime.UtcNow.ToString("O"),assembly_sha256=assemblySha,
            assembly_identity=new{module_version_id=moduleId,sha256=assemblySha,hash_status=assemblyHashStatus},
            source_sha256=sourceHashes,
            measurements=new
            {
                ready_usec=readyUsec,first_fixture_flight_ms=firstFlightMs,first_fixture_stopped_ms=firstStoppedMs,
                final_live_sample_captured=finalLiveCaptured,report_written_before_teardown=beforeTeardown,
                final_full_progress_unavailable_reason=finalUnavailable,last_full_snapshot_reason=lastSnapshotReason,
                last_scene_sample=lastLive,final_fixture_counters=finalCounters,
                callbacks,retained_callbacks=frameCount,omitted_earlier_callbacks=Math.Max(0,callbacks-frameCount),
                callback_ring_capacity=FrameCapacity,callback_samples=chronological,
                phase_callbacks=phaseCallbacks,phase_wall_interval_sum_ms=phaseWallSums,phase_process_delta_sum_ms=phaseDeltaSums,
                phase_maximum_wall_interval_ms=phaseMaximumWall,
                full_progress_snapshot_count=snapshots.Count,snapshot_capacity=SnapshotCapacity,
                minimum_snapshot_spacing_usec=MinimumSnapshotUsec,snapshot_interval_skips=snapshotIntervalSkips,
                snapshot_budget_skips=snapshotBudgetSkips,snapshots,
                observer_total_ms=observerMs,observer_snapshot_ms=snapshotMs,errors,
                first_draw=new
                {
                    limit_per_signal=FirstDrawLimit,observer_managed_thread_id=observerThreadId,
                    selected_pre_draw_callbacks=Math.Min(FirstDrawLimit,Volatile.Read(ref firstPreDrawCount)),
                    selected_post_draw_callbacks=Math.Min(FirstDrawLimit,Volatile.Read(ref firstPostDrawCount)),
                    retained_scalar_markers=firstDrawMarkers.Count,markers=firstDrawMarkers.ToArray(),
                    unexpected_thread_callbacks=Volatile.Read(ref firstDrawThreadMismatches),
                    errors_observed=Interlocked.Read(ref firstDrawErrorCount),
                    omitted_error_details=Math.Max(0,Interlocked.Read(ref firstDrawErrorCount)-8),
                    pre_draw_signal_connected=firstPreDrawConnected,post_draw_signal_connected=firstPostDrawConnected,
                    scope=FirstDrawScope
                },
                original_native_exit=(int?)null,original_result_recomputed=false,
                timing_scope="Wall intervals are successive late-observer callback starts; process_delta is Godot's supplied potentially clamped delta. Viewport CPU/GPU are existing RenderingServer measured values for its most recent measured pass, not hardware FPS or same-callback exclusive cost. Terrain milliseconds are the existing last completed terrain timing and must be deduplicated by terrain_serial. Snapshot construction cost is included in observer callback total and can perturb later frames; final report serialization/I/O is outside those durations.",
                coverage_scope="Original fixture near/tick deltas and logical ground counters only; no new physical rays. Fine-covered cells are not the number of visited cells. A diagnostic passed flag means evidence capture completed, not original gameplay acceptance."
            },
            error=errors.Count==0?"":string.Join("\n",errors),
            scope="Additive rendered-motion evidence only. The original TerrainFlightCheck script, route, four arguments, settings and final assertions are unchanged. This Node is not TerrainFlightObserver and is absent from its acceptance enumeration. The outer controller must preserve the actual native exit and all native errors/leaks. No hardware FPS, native-crash fix or performance acceptance is inferred."
        };
        Directory.CreateDirectory(Path.GetDirectoryName(reportPath)!);
        string temporary=reportPath+".writing";
        File.WriteAllText(temporary,System.Text.Json.JsonSerializer.Serialize(result,JsonOptions));
        File.Move(temporary,reportPath,true);recorded=true;
        GD.Print("RENDERED_MOTION_FINAL "+System.Text.Json.JsonSerializer.Serialize(new
        {capture_complete=complete,callbacks,full_snapshots=snapshots.Count,final_live_captured=finalLiveCaptured,
         before_teardown=beforeTeardown,original_result_recomputed=false,original_native_exit=(int?)null,
         final_full_progress_unavailable_reason=finalUnavailable},Compact));
    }

    public override void _ExitTree()
    {
        // Children of the saved world have already begun teardown here. Never
        // reacquire terrain, camera, viewport, progress, or original counters.
        try{WriteReport(beforeTeardown:false);}
        catch(Exception exception){GD.Print("RENDERED_MOTION_DIAGNOSTIC_WRITE_FAILURE "+exception.GetType().FullName);}
        finally{fixture=null;fixtureFields.Clear();terrainFields.Clear();dependencyGroupsField=null;}
    }
}
