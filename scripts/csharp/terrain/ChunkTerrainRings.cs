using Godot;
using System;
using System.Linq;
using System.Collections.Generic;
using PredatorIsle.Caves;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Terrain;

public partial class ChunkTerrain
{
    internal static Rect2[] CaveRimSupportRegions(IEnumerable<Vector2I> pending,
        IEnumerable<Vector2I> published,float margin) => pending.Concat(published).Distinct()
        .OrderBy(key=>key.Y).ThenBy(key=>key.X)
        .Select(key=>new Rect2((Vector2)key*64,Vector2.One*64).Grow(margin)).ToArray();

    [ExportCategory("Terrain streaming")]
    [Export] public bool nested_rings{get;set;}
    private TerrainRingSettings? configuredRingSettings;
    // Resolve the typed preset when terrain actually uses it. Godot queries
    // export initializers while C# scripts are still being reattached after a
    // reload; at that moment the saved resource can have only its native
    // Resource wrapper and cannot yet be cast to TerrainRingSettings.
    [Export] public TerrainRingSettings ring_settings
    {
        get=>configuredRingSettings??=TerrainSavedConfiguration.Load<TerrainRingSettings>("res://config/world/terrain_rings.tres");
        set=>configuredRingSettings=value;
    }
    private TerrainRingLayout? ringLayout;
    private TerrainRingStream? ringStream;
    internal D RingFlightTileWorkState(Vector3I tile)=>ringStream?.FlightTileWorkState(tile)??new D();
    internal TerrainRingLayout.Plan? RequestedRingPlan => ringStream?.Requested;
    private TerrainRingBudget? ringBudget;
    internal TerrainFrameGate? NumericalFrameGate {get;private set;}
    private int FrameWorkerLimit=>ringBudget?.WorkerAllowance??worker_count;
    // Called on the main thread immediately before a cave numerical task is
    // launched. Count live terrain and all cave workers against the same cap.
    internal bool HasCaveCutWorkerSlot()
    {
        if(ringStream is null)return true; // isolated collision fixtures
        int capacity=Math.Min(worker_count,FrameWorkerLimit);
        return TerrainWorkerAllocation.CanStartBackgroundCut(capacity,ringStream.RunningJobs,
            CaveStreams().Sum(stream=>stream.job_count()));
    }
    private readonly TerrainGpuGrids ringGpuGrids=new();
    private TerrainGpuSampler? ringGpuSampler;
    private TerrainRingTransitions.Result? ringUploading;
    private D ringNext=new();
    private TerrainIndependentPublication.Transaction? ringIndependent;
    private D ringIndependentNext=new();
    private int ringIndependentIndex;
    private readonly HashSet<Vector3I> ringIndependentStaged=new();
    private long ringUploadGeneration=-1,ringSourceRevision;
    internal long RingPublicationGeneration=>ringUploadGeneration;
    private int ringUploadIndex;
    private double ringLastUploadMilliseconds;
    private double ringLastStreamingMilliseconds,ringWorstStreamingMilliseconds;
    private long ringStreamingFrames,ringOverBudgetFrames;
    private bool ringMeasureThreadCpu;
    private readonly record struct RingTimingStamp(ulong Ticks,long Allocated,long PauseTicks,long CpuBefore,long CpuAfter);
    private RingTimingStamp BeginRingTiming()
    {
        // Bracket the wall timestamp: a GC safe point between independent
        // native clock reads must remain visible as measurement uncertainty.
        long before=ringMeasureThreadCpu?TerrainThreadCpuClock.ReadTicks():-1;
        ulong ticks=Time.GetTicksUsec();
        long allocated=GC.GetAllocatedBytesForCurrentThread(),pause=GC.GetTotalPauseDuration().Ticks;
        long after=ringMeasureThreadCpu?TerrainThreadCpuClock.ReadTicks():-1;
        return new(ticks,allocated,pause,before,after);
    }
    private readonly Dictionary<string,(double Total,double Worst,long Calls,long Allocated,double Pause,
        long WorstAllocated,double WorstPause,ulong WorstAt,long CpuTicks,long CpuSamples,long WorstCpuTicks,
        long WorstCpuLower,long WorstCpuUpper)> ringMainTimings=new();
    private RingTimingStamp RecordRingTiming(string phase,RingTimingStamp began)
    {
        var now=BeginRingTiming();double elapsed=(now.Ticks-began.Ticks)/1000.0;
        long allocated=now.Allocated-began.Allocated;
        double pause=(now.PauseTicks-began.PauseTicks)/(double)TimeSpan.TicksPerMillisecond;
        bool sampled=began.CpuBefore>=0&&began.CpuAfter>=began.CpuBefore&&
            now.CpuBefore>=began.CpuAfter&&now.CpuAfter>=now.CpuBefore;
        long lower=sampled?now.CpuBefore-began.CpuAfter:-1,upper=sampled?now.CpuAfter-began.CpuBefore:-1;
        long cpu=sampled?lower+(upper-lower)/2:-1;
        var prior=ringMainTimings.GetValueOrDefault(phase);
        bool worst=elapsed>=prior.Worst;
        ringMainTimings[phase]=(prior.Total+elapsed,Math.Max(prior.Worst,elapsed),prior.Calls+1,
            prior.Allocated+allocated,prior.Pause+pause,worst?allocated:prior.WorstAllocated,
            worst?pause:prior.WorstPause,worst?now.Ticks:prior.WorstAt,
            prior.CpuTicks+Math.Max(0,cpu),prior.CpuSamples+(cpu>=0?1:0),worst?cpu:prior.WorstCpuTicks,
            worst?lower:prior.WorstCpuLower,worst?upper:prior.WorstCpuUpper);
        return now;
    }
    private D RingMainTimingSnapshot()
    {
        var result=new D();
        foreach(var item in ringMainTimings)result[item.Key]=new D
            {["total_ms"]=item.Value.Total,["worst_ms"]=item.Value.Worst,["calls"]=item.Value.Calls,
             ["main_allocated_bytes"]=item.Value.Allocated,["observed_gc_pause_counter_delta_ms"]=item.Value.Pause,
             ["worst_main_allocated_bytes"]=item.Value.WorstAllocated,["worst_observed_gc_pause_counter_delta_ms"]=item.Value.WorstPause,
             ["worst_end_usec"]=(long)item.Value.WorstAt,
             ["sampled_thread_cpu_ms"]=item.Value.CpuTicks/(double)TimeSpan.TicksPerMillisecond,
             ["thread_cpu_samples"]=item.Value.CpuSamples,
             ["worst_thread_cpu_ms"]=item.Value.WorstCpuTicks<0?-1:item.Value.WorstCpuTicks/(double)TimeSpan.TicksPerMillisecond,
             ["worst_thread_cpu_lower_ms"]=item.Value.WorstCpuLower<0?-1:item.Value.WorstCpuLower/(double)TimeSpan.TicksPerMillisecond,
             ["worst_thread_cpu_upper_ms"]=item.Value.WorstCpuUpper<0?-1:item.Value.WorstCpuUpper/(double)TimeSpan.TicksPerMillisecond};
        return result;
    }
    private readonly long[] ringRecenters=new long[TerrainRingResidency.LevelCount];
    private readonly int[] ringRetained=new int[4],ringIncoming=new int[4],ringCoverageChanges=new int[4],ringRetired=new int[4];
    private MeshInstance3D[] ringCollisionNodes=Array.Empty<MeshInstance3D>();
    private TerrainRingDebugMap? ringDebugMap;
    private CanvasLayer? ringDebugOverlay;
    private readonly Queue<(ulong Time,long Transaction,int Added,int Retired,int Staged,double Elapsed,string Kind)> publicationHistory=new();
    private ulong publicationStartUsec,independentStartUsec;
    [Export] public bool show_ring_debug_map{get;set;}
    private ulong ringLastPlanTime;
    private int ringCaveCursor;
    private (Vector2 Position,ulong Ticks)? ringFlightSample;
    private Vector2 ringFlightVelocity;
    private readonly Dictionary<CaveStreamer,(D Detail,D Rim,D? Prepared,long LocalRevision)> previousEntranceSupports=new();
    private readonly HashSet<Vector3I> foregroundEntranceRimOwners=new();
    private readonly HashSet<Vector2I> foregroundEntranceRimPreviews=new();
    private bool preferCaveLane=true;
    private string ringPublicationWait="";
    private int ringTerrainSlots,ringCaveJobs,ringCapacity,ringPublicationNativeReservation;
    private long ringPublicationNativeDispatches;
    private Dictionary<CaveStreamer,ulong> publicationColumnSignatures=new();
    private Godot.Collections.Array RingResidencyProgress()
    {
        var result=new Godot.Collections.Array();
        if(ringLayout is not {} layout||ringStream is not {} stream||stream.Requested is not {} requested||requested.Residency is not {} state)return result;
        var committed=stream.Committed;
        var player=Valid(target)?target!.GlobalPosition:new Vector3(requested.Camera.X,0,requested.Camera.Y);
        double scale=32/layout.BaseSize;
        for(int level=0;level<=layout.OuterRings;level++)
        {
            var window=state.At(level);
            var cell=TerrainRingResidency.At(player.X*scale,player.Z*scale,level);
            var patches=requested.Patches.Where(p=>p.Key.Z==level).ToArray();
            var entry=new D
            {
                ["ring"]=level+1,["chunk_metres"]=layout.Size(level),
                ["player_chunk"]=new Vector2I(cell.X,cell.Z),
                ["requested_anchor"]=new Vector2I(window.Anchor.X,window.Anchor.Z),
                ["requested_layer"]=TerrainRingResidency.Layer(cell,window.Anchor),
                ["requested_tiles"]=patches.Length,
                ["requested_full_tiles"]=patches.Count(p=>p.Hole.Empty),
                ["requested_partial_tiles"]=patches.Count(p=>!p.Hole.Empty),
                ["committed_tiles"]=committed?.Patches.Count(p=>p.Key.Z==level)??0,
                ["recenter_requests"]=ringRecenters[level],["retained"]=ringRetained[level],["incoming"]=ringIncoming[level],
                ["coverage_changes"]=ringCoverageChanges[level],["retiring"]=ringRetired[level],
                ["ready_requested_tiles"]=stream.RingReady(level),["generating_requested_tiles"]=stream.RingRequestedJobs(level),
                ["staged_tiles"]=_staged.Keys.Count(key=>key.AsVector3I().Z==level),
                ["published_tiles"]=_active_chunks.Keys.Count(key=>key.AsVector3I().Z==level),
                ["retained_fallback_tiles"]=committed?.Patches.Count(p=>p.Key.Z==level&&!patches.Contains(p))??0,
                ["cache_hits"]=stream.RingCacheHits[level],["cache_misses"]=stream.RingCacheMisses[level],
                ["fresh_builds"]=stream.RingFreshBuilds[level],["remasked_builds"]=stream.RingRemasks[level],["worker_jobs"]=stream.RingJobs(level)
            };
            bool exact=committed is not null&&
                patches.ToHashSet().SetEquals(committed.Patches.Where(p=>p.Key.Z==level));
            entry["committed_matches_requested"]=exact;
            if(exact||committed?.Residency is not null)
            {
                var anchor=exact?window.Anchor:committed!.Residency!.Value.At(level).Anchor;
                entry["committed_anchor"]=new Vector2I(anchor.X,anchor.Z);
                entry["committed_layer"]=TerrainRingResidency.Layer(cell,anchor);
                entry["anchor_pending"]=!exact;
            }
            else entry["anchor_pending"]=true;
            if(level>0)
                entry["nominal_covered_tiles"]=window.Cells().Count(p=>TerrainRingResidency.VisibleMask(p,state.At(level-1))==0);
            result.Add(entry);
        }
        return result;
    }
    public D get_ring_progress()
    {
        if(ringStream is null)return new D();
        return new D
        {
            ["rings"]=RingResidencyProgress(),
            ["requested"]=ringStream.Requested?.Patches.Length??0,
            ["ready"]=ringStream.ReadyPatches,
            ["pending"]=ringStream.PendingPatches,
            ["jobs"]=ringStream.RunningJobs,
            ["job_stages"]=ringStream.JobStages,
            ["pending_work"]=ringStream.PendingWork,
            ["pending_publication"]=ringStream.PendingPublication,
            ["pending_cell_transfers"]=ringStream.PendingCellTransfers,
            ["ready_cell_transfers"]=ringStream.ReadyCellTransfers,
            ["published_cell_transfers"]=ringStream.CellTransfersPublished,
            ["priority_focus"]=ringStream.PriorityFocus,
            ["terrain_worker_allowance"]=ringTerrainSlots,["cave_active_jobs"]=ringCaveJobs,
            ["terrain_worker_demand"]=ringStream.NeedsWorker,["terrain_urgent_worker_needed"]=ringStream.NeedsUrgentWorker,
            ["distant_surface_deferred"]=ringStream.DeferDistantSurface,
            ["shared_worker_capacity"]=ringCapacity,
            ["publication_native_reserved_slots"]=ringPublicationNativeReservation,
            ["publication_native_dispatches"]=ringPublicationNativeDispatches,
            ["renderer"]=RenderingServer.GetCurrentRenderingMethod(),["display"]=DisplayServer.GetName(),
            ["shader_quality"]=ring_settings.shader_detail_quality,
            ["cave_interest"]=new A(CaveStreams().Select(stream=>(Variant)new D
            {
                ["state"]=stream.UndergroundState,
                ["required_rim_columns"]=stream.PendingRimColumns.Count,
                ["entrance_cache"]=stream.EntranceCacheProfile,
                ["cover"]=double.IsFinite(stream.UndergroundCover)&&stream.UndergroundState!="awaiting canonical field"
                    ?Variant.From(stream.UndergroundCover):default(Variant)
            })),
            ["publication_wait"]=ringPublicationWait.Length>0?ringPublicationWait:ringStream.PreparationState,
            ["seconds_since_publication"]=ringStream.SecondsSincePublication,
            ["active"]=_active_chunks.Count,
            ["staged"]=_staged.Count,
            ["upload_index"]=ringUploadIndex,["upload_total"]=ringUploading?.Meshes.Length??0,
            ["complete"]=ringStream.IsCoverageComplete,
            ["generation"]=ringStream.Generation,
            ["error"]=ringStream.LastError,
            ["workers"]=ringBudget?.WorkerAllowance??0,
            ["streaming_last_ms"]=ringLastStreamingMilliseconds,
            ["streaming_worst_ms"]=ringWorstStreamingMilliseconds,
            ["streaming_frames"]=ringStreamingFrames,
            ["streaming_over_4ms"]=ringOverBudgetFrames,
            ["main_stage_timings"]=RingMainTimingSnapshot(),
            ["thread_cpu_profiling_requested"]=ringMeasureThreadCpu,
            ["thread_cpu_clock"]=ringMeasureThreadCpu?TerrainThreadCpuClock.Source:"disabled",
            ["cave_parent_collision"]=CaveSurfaceTransaction.CollisionProfile,
            ["cave_parent_preparation"]=new A(CaveStreams().Select(stream=>(Variant)stream.ParentCollisionProfile)),
            ["fine_preview_nodes"]=flightNodes.Count,
            ["middle_preview_nodes"]=middleNodes.Count,
            ["visible_middle_preview_nodes"]=VisibleMiddle.Count,
            ["middle_preview_pruned_triangles"]=MiddlePrunedTriangles,["middle_preview_index_uploads"]=middleIndexUploads,
            ["preview_rebuilds"]=previewRebuilds,
            ["preview_idle_skips"]=previewIdleSkips,
            ["nearby_published"]=ringStream.IsNearbyPublished,
            ["local_publications"]=ringStream.LocalPublications,
            ["shared_samples"]=ringStream.ShareSamples,
            ["gpu_render_grids"]=ringStream.GpuGrids,
            ["generation_backend"]=ring_settings.generation_backend,
            ["gpu_generation_available"]=ringGpuSampler?.Available??false,
            ["gpu_completed_requests"]=ringGpuSampler?.CompletedRequests??0,
            ["gpu_completed_samples"]=ringGpuSampler?.CompletedSamples??0,
            ["gpu_failed_requests"]=ringGpuSampler?.FailedRequests??0,
            ["gpu_readback_bytes"]=ringGpuSampler?.ReadbackBytes??0,
            ["gpu_readbacks"]=ringGpuSampler?.Readbacks??0,
            ["gpu_raw_samples"]=ringGpuSampler?.GeneratedRawSamples??0,
            ["gpu_raw_cache_hits"]=ringGpuSampler?.RawCacheHits??0,
            ["gpu_raw_cache_entries"]=ringGpuSampler?.RawCacheEntries??0,
            ["gpu_render_targets_created"]=ringGpuSampler?.CreatedRenderTargets??0,
            ["gpu_render_targets_reused"]=ringGpuSampler?.ReusedRenderTargets??0,
            ["gpu_plan_textures_reused"]=ringGpuSampler?.ReusedPlanTextures??0,
            ["gpu_vertex_bake_flights"]=ringGpuSampler?.VertexBakeFlights??0,
            ["gpu_biome_noise_scalars"]=ringGpuSampler?.BiomeNoise?.CompletedScalars??0,
            ["gpu_biome_noise_hits"]=ringGpuSampler?.BiomeNoise?.CacheHits??0,
            ["gpu_biome_noise_rejected"]=ringGpuSampler?.BiomeNoise?.Rejected??0,
            ["gpu_biome_shape_scalars"]=ringGpuSampler?.BiomeShape?.CompletedScalars??0,
            ["gpu_biome_shape_hits"]=ringGpuSampler?.BiomeShape?.CacheHits??0,
            ["gpu_biome_shape_rejected"]=ringGpuSampler?.BiomeShape?.Rejected??0,
            ["gpu_parity_rejections"]=ringGpuSampler?.RejectedNumericalBatches??0,
            ["gpu_readback_ms"]=ringGpuSampler?.ReadbackMilliseconds??0,
            ["gpu_last_failure"]=ringGpuSampler?.LastFailure??"",
            ["gpu_frame_operations"]=NumericalFrameGate?.Operations??0,
            ["gpu_frame_deferrals"]=NumericalFrameGate?.Deferrals??0,
            ["gpu_pressure_pauses"]=NumericalFrameGate?.PressurePauses??0,
            ["gpu_under_frame_pressure"]=NumericalFrameGate is {AllowSubmission:false},
            ["frame_average_ms"]=NumericalFrameGate?.FrameMilliseconds??0,
            ["grid_templates_created"]=ringGpuGrids.TemplatesCreated,
            ["grid_page_uploads"]=ringGpuGrids.PageUploads,
            ["grid_page_bytes_uploaded"]=ringGpuGrids.PageBytesUploaded,
            ["grid_page_cache_hits"]=ringGpuGrids.PageReuseHits,
            ["grid_page_cache_entries"]=ringGpuGrids.CachedPages,
            ["grid_page_cached_bytes"]=ringGpuGrids.CachedPageBytes,
            ["profile"]=ringStream.Profile,
            ["shared_sample_hits"]=ringStream.SharedSampleHits,
            ["shared_sample_misses"]=ringStream.SharedSampleMisses,
            ["canonical_evaluations"]=ringStream.CanonicalEvaluations,
            ["cave_discovery_cache_hits"]=CaveStreams().Sum(stream=>stream.discovery_cache_hits),
            ["cave_compiled_cache_hits"]=CaveStreams().Sum(stream=>stream.compiled_field_cache_hits),
            ["cave_compiled_field_builds"]=CaveStreams().Sum(stream=>stream.compiled_field_builds),
            ["cave_discovery_cache_bytes"]=CaveStreams().Sum(stream=>stream.discovery_cache_bytes),
            ["prefetch_patches"]=ringStream.PrefetchPatches,
            ["prefetch_completions"]=ringStream.PrefetchCompletions,
            ["prefetch_hits"]=ringStream.PrefetchHits,
            ["cache_hits"]=ringStream.CacheHits,
            ["cache_misses"]=ringStream.CacheMisses,
            ["cache_bytes"]=ringStream.ResidentCacheBytes,
            ["ground_shape_cache_hits"]=_collision.GroundShapeHits,["ground_shape_builds"]=_collision.GroundShapeBuilds,
            ["ground_cell_cache_hits"]=ringStream.GroundCellCacheHits,["ground_cell_cache_misses"]=ringStream.GroundCellCacheMisses,["ground_cell_cache_bytes"]=ringStream.GroundCellCacheBytes,
            ["last_upload_ms"]=ringLastUploadMilliseconds,
        };
    }
    private void InitializeRings()
    {
        authority_only|=OS.HasFeature("dedicated_server")||OS.GetCmdlineUserArgs().Contains("terrain-server");if(authority_only)nested_rings=true;
        if(!nested_rings)return;
        ringMeasureThreadCpu=OS.GetCmdlineUserArgs().Contains("terrain-thread-cpu");
        ring_settings=(TerrainRingSettings)ring_settings.Duplicate();
        foreach(string argument in OS.GetCmdlineUserArgs())if(argument.StartsWith("terrain-profile=",StringComparison.OrdinalIgnoreCase)){string name=argument["terrain-profile=".Length..];int selected=Array.FindIndex(new[]{"low","medium","high","ultra"},p=>p.Equals(name,StringComparison.OrdinalIgnoreCase));if(selected<0)throw new ArgumentException("Unknown terrain profile: "+name);ring_settings.apply_profile(selected);}
        foreach(string argument in OS.GetCmdlineUserArgs())if(argument.StartsWith("terrain-generation=",StringComparison.OrdinalIgnoreCase))
        {
            string name=argument["terrain-generation=".Length..];int backend=Array.FindIndex(new[]{"cpu","gpu","auto"},value=>value.Equals(name,StringComparison.OrdinalIgnoreCase));
            if(backend<0)throw new ArgumentException("Unknown terrain generation backend: "+name);ring_settings.generation_backend=backend;
        }
        // Production world coordinates always use the specified physical sizes.
        // Smaller layouts remain available to standalone numerical fixtures.
        ring_settings.base_patch_metres=32;
        if(!authority_only)ring_settings.outer_rings=3;
        if(authority_only){ring_settings.nearby_vertex_metres=1;ring_settings.outer_rings=0;ring_settings.filtered_distant_heights=false;ring_settings.selective_geometry_refinement=false;ring_settings.generation_backend=0;Visible=false;}
        var errors=ring_settings.validation_errors();if(errors.Count>0)throw new InvalidOperationException("Invalid ring configuration: "+string.Join(" ",errors));
        chunk_size=ring_settings.base_patch_metres;maximum_lod=ring_settings.outer_rings;chunk_resolution=close_resolution=middle_resolution=ring_settings.subdivisions();worker_count=Math.Max(1,Math.Min(worker_count,ring_settings.maximum_workers));upload_budget_ms=ring_settings.upload_budget_ms;ringLayout=new TerrainRingLayout(chunk_size,maximum_lod,ring_settings.render_distance_metres);maximum_lod=ringLayout.OuterRings;
        var topology=new TerrainRingTopology();
        ringStream=new TerrainRingStream(topology,ring_settings.filtered_distant_heights){GenerateShapeRefinement=false,ShareSamples=(ring_settings.shared_samples||OS.GetCmdlineUserArgs().Contains("terrain-shared-samples=on"))&&!OS.GetCmdlineUserArgs().Contains("terrain-shared-samples=off"),GpuGrids=!authority_only&&(ring_settings.gpu_render_grids||OS.GetCmdlineUserArgs().Contains("terrain-render=grid"))&&!OS.GetCmdlineUserArgs().Contains("terrain-render=cpu"),MaximumWorkers=worker_count,CacheBudgetBytes=(long)ring_settings.cache_mebibytes*1024*1024};ringBudget=new TerrainRingBudget(ring_settings);
        if(!authority_only&&(show_ring_debug_map||OS.GetCmdlineUserArgs().Contains("terrain-ring-debug-map")))
        {
            SetRingDebugMap(true);
        }
        ringStream.CaptureSchedulingHistory=ringDebugMap is not null||OS.GetCmdlineUserArgs().Contains("terrain-streaming-history");
        // Automatic generation selects CPU/GPU using completed job latency.
        // Do not globally pause generation or shrink GPU batches due to FPS.
        NumericalFrameGate=null;
        if(UseGpuGeneration(ring_settings.generation_backend,authority_only,DisplayServer.GetName(),RenderingServer.GetVideoAdapterName()))
        {
            ringGpuSampler=new TerrainGpuSampler
            {
                Name="TerrainGpuGeneration",ProcessMode=ProcessModeEnum.Always,
                FrameGate=NumericalFrameGate,MaximumInFlight=NumericalFrameGate is null?2:1,
                PreferVertexBake=ring_settings.gpu_vertex_bake||OS.GetCmdlineUserArgs().Contains("terrain-gpu-bake=vertex"),
                // Automatic mode measures complete CPU and GPU worker latencies.
                EnableBiomeNoise=(ring_settings.generation_backend!=0||OS.GetCmdlineUserArgs().Contains("terrain-biome-noise=on"))&&
                    !OS.GetCmdlineUserArgs().Contains("terrain-biome-noise=off")
            };AddChild(ringGpuSampler);
            ringStream.GpuPreparation=new TerrainGpuPreparation(ringGpuSampler,topology,ring_settings.filtered_distant_heights,
                ring_settings.generation_backend==2,ring_settings.selective_geometry_refinement);
        }
    }
    private void SetRingDebugMap(bool enabled)
    {
        if(enabled&&ringDebugMap is null)
        {
            ringDebugOverlay=new CanvasLayer{Layer=90};AddChild(ringDebugOverlay);
            ringDebugMap=new TerrainRingDebugMap{Position=new Vector2(14,106),MouseFilter=Control.MouseFilterEnum.Ignore,
                ExportReport=()=>export_terrain_streaming_report()};
            ringDebugOverlay.AddChild(ringDebugMap);
        }
        else if(!enabled&&ringDebugOverlay is not null)
        {ringDebugOverlay.QueueFree();ringDebugOverlay=null;ringDebugMap=null;}
        if(ringStream is not null)
            ringStream.CaptureSchedulingHistory=enabled||OS.GetCmdlineUserArgs().Contains("terrain-streaming-history");
    }
    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if(!nested_rings||authority_only||@event is not InputEventKey{Pressed:true,Echo:false,CtrlPressed:true,ShiftPressed:true} key)return;
        if(key.Keycode==Key.F8){SetRingDebugMap(ringDebugMap is null);GetViewport().SetInputAsHandled();}
        else if(key.Keycode==Key.F9&&ringDebugMap is null)
        {export_terrain_streaming_report();GetViewport().SetInputAsHandled();}
    }
    internal static bool UseGpuGeneration(int backend,bool authority,string displayServer,string adapter)
    {
        if(backend==0||authority||displayServer.Equals("headless",StringComparison.OrdinalIgnoreCase))return false;
        if(backend==1)return true;
        return !new[]{"llvmpipe","lavapipe","softpipe","swiftshader","software","microsoft basic render"}.Any(name=>adapter.Contains(name,StringComparison.OrdinalIgnoreCase));
    }
    private double TileSpan(int level)=>nested_rings?ring_settings.base_patch_metres*Math.Pow(TerrainRingLayout.Nesting,Math.Clamp(level,0,3)):chunk_size*(1L<<level);
    private void RefreshRings(Vector3 destination,bool forceAtomic=false)
    {
        if(ringLayout is null||ringStream is null||!Valid(target))return;var focus=destination.IsFinite()?destination:_teleport_pending?_teleport_destination:target!.GlobalPosition;
        try
        {
            var focusXZ = new Vector2(focus.X,focus.Z);
            var detail=CaveStreams().SelectMany(stream=>stream.detail_rectangles()).ToArray();
            var plan = authority_only
                ? AuthorityPlan(focusXZ, detail.ToList())
                : TerrainRingGround.Apply(TerrainRingRefinement.Apply(ringLayout.Select(focusXZ,_teleport_pending?null:ringStream.Requested),detail),detail);
            var previousPlan=ringStream.Requested;
            var previousResidency=previousPlan?.Residency;
            ringStream.AllowLocalPublication=!_teleport_pending;
            if(!ringStream.Request(plan,ring_settings.subdivisions(),ringSourceRevision,forceAtomic))return;
            var changes=TerrainRingLayout.Compare(previousPlan,plan);
            var replacementKeys=changes.Replaced.Select(p=>p.Key).ToHashSet();
            for(int level=0;level<=ringLayout.OuterRings;level++)
            {
                ringRetained[level]=changes.Retained.Count(p=>p.Key.Z==level);
                ringIncoming[level]=changes.Required.Count(p=>p.Key.Z==level&&!replacementKeys.Contains(p.Key));
                ringCoverageChanges[level]=changes.Replaced.Count(p=>p.Key.Z==level);
                ringRetired[level]=changes.Retired.Count(p=>p.Key.Z==level);
            }
            if(previousResidency is {} previous&&plan.Residency is {} next)
                for(int level=0;level<=ringLayout.OuterRings;level++)
                    if(previous.At(level).Anchor!=next.At(level).Anchor)ringRecenters[level]++;
            last_error="";DiscardIndependentStaging();
            if(ringUploading is not null&&!ringStream.IsCurrent(ringUploadGeneration))DiscardRingStaging();ringLastPlanTime=Time.GetTicksMsec();_last_plan_position=new Vector2(focus.X,focus.Z);_target_chunk=world_to_chunk(focus);_wanted=new D();foreach(var patch in plan.Patches)_wanted[patch.Key]=true;partition_revision++;_update_water_position();
        }
        catch(Exception error){last_error=error.ToString();GD.PushError("Terrain ring plan rejected; existing terrain retained: "+error.Message);}
    }
    private bool CanPrimeInitialCpuRings=>nested_rings&&!authority_only&&ringStream is not null&&
        ringGpuSampler is null&&worker_count>1;

    private TerrainMeshBuilder CreateRingWorker()
    {
        var builder=new TerrainMeshBuilder{settings=_settings_snapshot,world_seed=world_seed,water_level=water_level,chunk_size=chunk_size};
        try{builder._configure_noise();return builder;}
        catch{builder.Dispose();throw;}
    }

    private int PrimeInitialCpuRings()
    {
        if(!CanPrimeInitialCpuRings||ringStream?.Requested is null||last_error.Length>0)return 0;
        // The first Tick has no ready products. It only admits numerical
        // work through the normal queue and shares the normal settings/cache.
        // Keep a slot for cave discovery and leave the main thread room to
        // load materials. No upload, publication or scene mutation occurs
        // until the regular frame tick after the visual resources exist.
        int slots=Math.Min(2,Math.Min(worker_count,FrameWorkerLimit)-1);
        if(slots<=0)return 0;
        ringStream.ConcurrentPublication=true;
        ringStream.Tick(slots,CreateRingWorker);
        return ringStream.RunningJobs;
    }

    private bool AdvancePrimedCpuRings()
    {
        if(!CanPrimeInitialCpuRings||ringStream is not {} stream||stream.Requested is null||
            stream.LastError.Length!=0||last_error.Length!=0||!stream.HasCompletedWork)return false;
        int allowance=Math.Min(2,Math.Max(0,Math.Min(worker_count,FrameWorkerLimit)-Math.Max(1,_cave_streamer?.job_count()??0)));
        if(allowance==0)return false;
        // The initial numerical tasks may already be finished after the
        // material bank loads. Collect them and start their existing native
        // continuation/stitch on a real free lane instead of serializing
        // those phases after _Ready. No new numerical jobs or scene uploads.
        int priorStarts=stream.MaxStartsPerTick;
        bool priorConcurrent=stream.ConcurrentPublication;
        try
        {
            stream.MaxStartsPerTick=0;
            stream.ConcurrentPublication=false;
            stream.Tick(allowance,CreateRingWorker);
        }
        finally
        {
            stream.MaxStartsPerTick=priorStarts;
            stream.ConcurrentPublication=priorConcurrent;
        }
        return true;
    }

    private void TickRings(double delta,Vector3 point)
    {
        if(ringStream is null||ringBudget is null){last_error="Restart the scene after changing the terrain streaming mode.";return;}
        bool trace=OS.GetCmdlineUserArgs().Contains("trace");
        ulong frameStart=Time.GetTicksUsec();
        ulong began=Time.GetTicksMsec();
        ulong queued=began;
        var frameTiming=ringMeasureThreadCpu?BeginRingTiming():default;
        var phaseTiming=frameTiming;
        if(ringMeasureThreadCpu)BeginPreviewDiagnosticFrame(frameStart);
        void Mark(string phase)
        {
            if(ringMeasureThreadCpu)
            {
                var phaseBegan=phaseTiming;phaseTiming=RecordRingTiming("frame_"+phase,phaseTiming);
                CapturePreviewDiagnosticFramePhase(phase,phaseBegan,phaseTiming);
            }
            if(!trace)return;
            ulong now=Time.GetTicksMsec();
            if(now-queued>12)GD.Print($"Terrain flight frame {phase} took {now-queued} ms");
            queued=now;
        }
        var planar=new Vector2(point.X,point.Z);
        var collisionCell=(point/256f).Floor();if(collisionCell!=_last_structure_collision_cell){_last_structure_collision_cell=collisionCell;foreach(var node in ringCollisionNodes)_update_near_collision(node,false,true);}
        if(authority_only){long signature=AuthorityInterestSignature();if(signature!=authorityPlanSignature&&(ringStream.IsCoverageComplete||Time.GetTicksMsec()-ringLastPlanTime>=500)){authorityPlanSignature=signature;RefreshRings(Vector3.Inf);}authorityCollisionRefresh+=delta;if(authorityCollisionRefresh>=1){authorityCollisionRefresh=0;foreach(var value in _active_chunks.Values)_update_near_collision(Obj<MeshInstance3D>(value),false,true);}}
        else if(!_teleport_pending&&ringLayout!.NeedsUpdate(planar,ringStream.Requested))
        {
            ulong now=Time.GetTicksMsec();
            // Recenter from the live camera independently of an upload.
            // TerrainRingStream revalidates compatible staged transactions.
            if(ringStream.IsCoverageComplete || now-ringLastPlanTime>=100)
                RefreshRings(Vector3.Inf);
        }
        Mark("plan");
        // The preview/prefetch queues must follow the live camera before
        // worker admission. Previously their producer methods had no caller,
        // so exact support was never requested ahead of fast movement.
        ulong motionTicks=frameStart;
        if(authority_only||_teleport_pending){ringFlightSample=null;ringFlightVelocity=Vector2.Zero;}
        else if(ringFlightSample is not {} prior)ringFlightSample=(planar,motionTicks);
        else if(motionTicks-prior.Ticks>=50000)
        {
            // A short real-time displacement window avoids quantized input
            // and very short frames repeatedly disabling a live interest.
            ringFlightVelocity=(planar-prior.Position)*(float)(1000000.0/(motionTicks-prior.Ticks));
            ringFlightSample=(planar,motionTicks);
        }
        var caves=CaveStreams().ToArray();
        bool supportChanged=previousEntranceSupports.Count!=caves.Length;
        foreach(var cave in caves)
        {
            if(!previousEntranceSupports.TryGetValue(cave,out var priorSupport)||
                !ReferenceEquals(priorSupport.Detail,cave._detail_columns)||!ReferenceEquals(priorSupport.Rim,cave.PendingRimColumns)||
                !ReferenceEquals(priorSupport.Prepared,cave.PreparedEntranceRimColumns)||priorSupport.LocalRevision!=cave.LocalRimRevision)supportChanged=true;
            previousEntranceSupports[cave]=(cave._detail_columns,cave.PendingRimColumns,cave.PreparedEntranceRimColumns,cave.LocalRimRevision);
        }
        if(supportChanged)
        {
            foreach(var old in previousEntranceSupports.Keys.Where(cave=>!caves.Contains(cave)).ToArray())previousEntranceSupports.Remove(old);
            ringStream.EntranceSupportVersion++;
            // These column dictionaries are replaced whenever their demand
            // changes. Snapshot their exact geometry once instead of crossing
            // the Godot Variant/Keys bridge for every priority comparison.
            var support=CaveRimSupportRegions(
                caves.SelectMany(stream=>(stream.PreparedEntranceRimColumns??stream._detail_columns).Keys).Select(key=>key.AsVector2I()),
                caves.SelectMany(stream=>stream.PendingRimColumns.Keys).Select(key=>key.AsVector2I()),0);
            ringStream.EntranceSupport=support.Length==0?null:patch=>patch.Key.Z==0&&
                support.Any(region=>region.Intersects(patch.Bounds));
        }
        bool protectionChanged=publicationColumnSignatures.Count!=caves.Length;
        foreach(var cave in caves)
        {
            // Column dictionaries may be changed in place. Hash membership
            // only, with stable order-independent combination; never include
            // transient mesh/worker state in protection identity.
            ulong signature=0;
            foreach(var key in cave._surface_columns.Keys)signature^=unchecked((ulong)key.AsVector2I().GetHashCode()*11400714819323198485UL);
            signature^=unchecked((ulong)cave._surface_columns.Count*0x9e3779b97f4a7c15UL);
            foreach(var key in cave._detail_columns.Keys)signature^=unchecked((ulong)key.AsVector2I().GetHashCode()*14029467366897019727UL);
            signature^=unchecked((ulong)cave._detail_columns.Count*0xc2b2ae3d27d4eb4fUL);
            if(!publicationColumnSignatures.TryGetValue(cave,out var priorSignature)||priorSignature!=signature)protectionChanged=true;
            publicationColumnSignatures[cave]=signature;
        }
        if(protectionChanged)
        {
            foreach(var old in publicationColumnSignatures.Keys.Where(cave=>!caves.Contains(cave)).ToArray())publicationColumnSignatures.Remove(old);
            ringStream.ProtectPublicationRegions(caves.SelectMany(cave=>cave._surface_columns.Keys.Concat(cave._detail_columns.Keys))
                .Select(key=>key.AsVector2I()).Distinct().OrderBy(key=>key.Y).ThenBy(key=>key.X)
                .Select(key=>new Rect2((Vector2)key*64,Vector2.One*64)).ToArray());
        }
        if(supportChanged||protectionChanged)
        {
            // Keep both the pending entrance and already-published cave rim
            // eligible for fine flight work. A different pending mouth can
            // otherwise replace the only rim request while the first cave is
            // still on screen, leaving its edge fitted to coarse terrain.
            ringStream.RequireSurfaceRegions(CaveRimSupportRegions(
                caves.SelectMany(stream=>stream.PendingRimColumns.Keys.Concat((stream.PreparedEntranceRimColumns??stream._detail_columns).Keys)).Select(key=>key.AsVector2I()),
                caves.SelectMany(stream=>stream._surface_columns.Keys).Select(key=>key.AsVector2I()),
                (float)chunk_size).Concat(caves.SelectMany(stream=>stream.LocalRimCells).Distinct()
                    .OrderBy(cell=>cell.X).ThenBy(cell=>cell.Y)
                    .Select(cell=>new Rect2((Vector2)cell*(float)chunk_size,Vector2.One*(float)chunk_size))).ToArray());
            // Long tunnel mouths straddle fine and middle rings. The
            // canonical owners needed by the current uncommitted mouth
            // must not wait behind every unrelated middle/outer tile.
            // Use current cut demand before the successor lookahead.
            ringStream.RequirePendingEntranceRegions(CaveRimSupportRegions(
                caves.SelectMany(stream=>stream.PreparedEntranceRimColumns is {} prepared?prepared.Keys:
                    stream._detail_columns.Keys.Any(key=>!stream._surface_columns.ContainsKey(key))
                    ?stream._detail_columns.Keys:stream.PendingRimColumns.Keys).Select(key=>key.AsVector2I()),
                Array.Empty<Vector2I>(),(float)chunk_size));
        }
        // A selected hidden mouth must not wait behind unrelated terrain
        // work for the owners that actually supply its missing rim, including
        // after a previous entrance has committed or a forecast was selected.
        // Recompute against current displayed coverage and the current plan.
        foregroundEntranceRimOwners.Clear();
        foregroundEntranceRimPreviews.Clear();
        if(!authority_only&&!_teleport_pending&&ringStream.Requested is {} rimPlan)
            foreach(var cave in caves)
                if(cave.ForegroundEntranceRimColumns(point) is {} columns)
                    CollectMissingEntranceRimOwners(columns,rimPlan,foregroundEntranceRimOwners,
                        world_to_chunk(point),foregroundEntranceRimPreviews);
        ringStream.RequireForegroundEntranceRimOwners(foregroundEntranceRimOwners,foregroundEntranceRimPreviews);
        bool underground=caves.Length==1&&caves[0].underground_interest(point);
        bool deepUnderground=caves.Length==1&&caves[0].DeepUndergroundInterest(point);
        // Every authoritative requested owner is an actor/entrance collision
        // interest. None is an optional surface horizon, even with one actor.
        ringStream.DeferDistantSurface=deepUnderground&&!_teleport_pending&&!authority_only;
        var velocity=ringFlightVelocity;
        bool moving=!authority_only&&!_teleport_pending&&!deepUnderground&&velocity.LengthSquared()>25*25;
        var priorityFocus=_teleport_pending?new Vector2(_teleport_destination.X,_teleport_destination.Z):planar;
        ringStream.FollowCamera(priorityFocus,moving,velocity);
        if(!authority_only&&!_teleport_pending&&!deepUnderground&&velocity.LengthSquared()>.01)
            ringStream.Prefetch(planar,velocity);
        int capacity=Math.Min(worker_count,FrameWorkerLimit);
        bool terrainDemand=ringStream.NeedsWorker;
        bool urgentTerrain=ringStream.NeedsUrgentWorker;
        bool forecastDemand=caves.Any(stream=>stream.NeedsForecastWorker(point));
        bool parallelDiscoveryDemand=caves.Any(stream=>stream.NeedsParallelDiscoveryWork&&!stream.PreparingEntrance);
        int entranceLanes=caves.Sum(stream=>stream.EntranceLaneDemand);
        bool caveDemand=forecastDemand||parallelDiscoveryDemand||caves.Any(stream=>stream.NeedsWorker||stream.PreparingEntrance);
        bool deepDiscovery=caves.Any(stream=>stream.DeepDiscoveryPriority(point));
        int reserve=TerrainWorkerAllocation.CaveReservation(capacity,terrainDemand,urgentTerrain,
            caveDemand,underground||deepDiscovery,preferCaveLane,entranceLanes>0,forecastDemand,parallelDiscoveryDemand,entranceLanes,
            overlappingEntranceUpload:caves.Any(stream=>stream.NeedsUrgentEntranceOverlap),
            foregroundInterior:underground&&caves.Any(stream=>stream._pending.Count>0));
        bool caveTurn=capacity==1&&reserve>0;
        int terrainReservation=terrainDemand?Math.Max(0,capacity-reserve):0;
        int caveJobs=caves.Sum(stream=>stream.job_count());
        bool currentPublication=ringUploading is not null&&ringUploadIndex==ringUploading.Meshes.Length&&
            ringStream.IsCurrent(ringUploadGeneration)&&ringStream.LastError.Length==0;
        bool nativeDependency=currentPublication&&caves.Any(stream=>stream.HasPublicationNativeDependency);
        ringPublicationNativeReservation=TerrainWorkerAllocation.PublicationNativeReservation(capacity,caveJobs,
            nativeDependency&&ringStream.HasNumericalWork,urgentTerrain,nativeDependency,caveTurn);
        int terrainSlots=Math.Max(0,capacity-Math.Max(caveJobs+ringPublicationNativeReservation,reserve));
        ringCapacity=capacity;ringTerrainSlots=terrainSlots;ringCaveJobs=caveJobs;
        ringStream.MaximumWorkers=capacity;ringStream.MaxStartsPerTick=int.MaxValue;
        ringStream.ConcurrentPublication=capacity>1;ringStream.CacheBudgetBytes=(long)ring_settings.cache_mebibytes*1024*1024;
        // ConfigurePreviews already isolated and finalized this settings tree
        // before workers started. Samplers only read it; their noise generators,
        // parameter caches and geometry state belong to each individual builder.
        // Copying the entire immutable tree per worker caused 10–27 ms main-thread
        // stalls per builder. The coast-only override duplicates its child before
        // modifying it, so it cannot mutate this shared snapshot.
        ringStream.AllowLocalPublication=!_teleport_pending;
        ringStream.Tick(terrainSlots,CreateRingWorker);
        if(capacity==1&&!caveTurn&&ringStream.RunningJobs>0)preferCaveLane=true;
        Mark("jobs");
        // Keep both the published cut and preview moving. Ready geometry
        // cannot be held until a render frame happens to have spare budget.
        if(ringStream.LastError.Length>0)last_error=ringStream.LastError;ulong begin=Time.GetTicksUsec();if(ringStream.LastError.Length==0)try{UploadRings();}catch(Exception error){ringStream.RejectPrepared(ringUploadGeneration,error);last_error=error.ToString();DiscardRingStaging();GD.PushError("Terrain publication failed; existing terrain retained: "+error.Message);}ringLastUploadMilliseconds=(Time.GetTicksUsec()-begin)/1000.0;
        Mark("upload");
        bool publicationNativeDispatched=false;
        void DispatchPublicationDependency()
        {
            if(publicationNativeDispatched||ringUploading is null||ringUploadIndex!=ringUploading.Meshes.Length||
                !ringStream.IsCurrent(ringUploadGeneration)||ringStream.LastError.Length>0||ringStream.NeedsUrgentWorker)return;
            int activeCaves=caves.Sum(stream=>stream.job_count());
            int free=capacity-ringStream.RunningJobs-activeCaves;
            if(free>0&&TerrainWorkerAllocation.PublicationNativeReservation(capacity,activeCaves,
                ringStream.HasNumericalWork,false,true,caveTurn)>0)
                for(int index=0;index<caves.Length;index++)
                    if(caves[(ringCaveCursor+index)%caves.Length].DispatchPublicationNative(free))
                    {
                        publicationNativeDispatched=true;ringPublicationNativeDispatches++;
                        if(capacity==1)preferCaveLane=false;
                        break;
                    }
        }
        // A previously validated parent gets the protected slot before a new
        // preview can consume it, including on a fair single-worker cave turn.
        DispatchPublicationDependency();
        double savedBudget=upload_budget_ms;try{upload_budget_ms=ringBudget.UploadMilliseconds/Math.Max(1,caves.Length);for(int index=0;index<caves.Length;index++){var stream=caves[(ringCaveCursor+index)%caves.Length];var actor=authorityCaves.FirstOrDefault(pair=>pair.Value==stream);var protectedPoint=actor.Value is not null&&authorityActors.TryGetValue(actor.Key,out var body)?body.GlobalPosition:point;int otherJobs=caves.Where(other=>other!=stream).Sum(other=>other.job_count());int caveSlots=Math.Max(0,Math.Min(capacity-terrainReservation-otherJobs,capacity-ringStream.NumericalJobs-otherJobs));stream.tick(_teleport_pending?_teleport_destination:protectedPoint,protectedPoint,caveSlots,!caveTurn&&ringStream.LastError.Length==0&&urgentTerrain);}ringCaveCursor=caves.Length>0?(ringCaveCursor+1)%caves.Length:0;}finally{upload_budget_ms=savedBudget;}
        if(capacity==1&&caveTurn&&ringStream.RunningJobs==0)preferCaveLane=false;
        Mark("cave");CommitRings();CompletePublishedRingTeleport();
        // CommitRings may have just prepared a new exact dependency. Admit it
        // immediately if capacity is still free; never dispatch twice here.
        DispatchPublicationDependency();
        Mark("commit");
        UpdateFlightSurface(point);Mark("edges");RefreshAuthorityGroundCuts();
        if(ringDebugMap is not null)ringDebugMap.SetSnapshot(ringStream.Requested,ringStream.Committed,planar,
            _staged.Keys.Select(k=>k.AsVector3I()),
            flightNodes.Keys.Select(k=>new Vector3I(k.X,k.Y,0)).Concat(middleNodes.Keys));
        RecordStreamingFrame((Time.GetTicksUsec()-frameStart)/1000.0);
        if(ringMeasureThreadCpu)
        {
            RecordRingTiming("frame_total",frameTiming);
            FinishPreviewDiagnosticFrame(point,ringLastStreamingMilliseconds);
        }
    }
    internal double LastTerrainStreamingMilliseconds=>ringLastStreamingMilliseconds;
    internal long StreamingFrameSerial=>ringStreamingFrames;
    private void RecordStreamingFrame(double milliseconds)
    {
        ringLastStreamingMilliseconds=milliseconds;
        ringWorstStreamingMilliseconds=Math.Max(ringWorstStreamingMilliseconds,milliseconds);
        ringStreamingFrames++;
        if(milliseconds>4)ringOverBudgetFrames++;
    }
    internal static void AttachRingOwnership(ArrayMesh mesh,TerrainRingLayout.Patch patch)
    {
        using var owned=new A();
        var bounds=new Rect2(Vector2.Zero,Vector2.One*(float)patch.Size);
        foreach(var region in patch.OwnedRegions())
        {
            owned.Add(region);
            // Include the actual emitted float rectangles, even when a
            // fractional cell span rounds just beyond the nominal patch size.
            bounds=bounds.Merge(region);
        }
        // Nodes share this array with their mesh. Freeze the producer data so
        // a bound stays valid for its entire lifetime, including CPU conversion.
        owned.MakeReadOnly();
        mesh.SetMeta("terrain_owned_regions",owned);
        mesh.SetMeta("terrain_owned_bounds",bounds);
    }
    private void RecordPublicationTransaction(Dictionary<Vector3I,TerrainRingMeshGeometry.Data> old,
        Dictionary<Vector3I,TerrainRingMeshGeometry.Data> next,int staged,ulong began,string kind)
    {
        if(ringStream?.CaptureSchedulingHistory!=true)return;
        if(publicationHistory.Count>=256)publicationHistory.Dequeue();
        ulong now=Time.GetTicksUsec();
        publicationHistory.Enqueue((now,ringUploadGeneration,next.Keys.Count(key=>!old.ContainsKey(key)),
            old.Keys.Count(key=>!next.ContainsKey(key)),staged,(now-began)/1000.0,kind));
    }
    private A PublicationHistory()
    {
        var result=new A();
        foreach(var item in publicationHistory)result.Add(new D
        {
            ["time_usec"]=(long)item.Time,["transaction"]=item.Transaction,["kind"]=item.Kind,
            ["new_owner_keys"]=item.Added,["retired_owner_keys"]=item.Retired,["uploaded_or_replaced"]=item.Staged,
            ["upload_and_dependency_wait_ms"]=item.Elapsed
        });
        return result;
    }

    /// <summary>On-demand actual scene inventory, separate from desired ownership.</summary>
    public D get_terrain_ownership_inventory()
    {
        var entries=new A();
        var requested=ringStream?.Requested?.Patches.ToHashSet()??new HashSet<TerrainRingLayout.Patch>();
        int canonical=0,retained=0,staged=0,fine=0,middle=0,visible=0;
        int unknownVisible=0,retiringNodes=0,missingMetadata=0,mismatchedMetadata=0;
        long visibleVertices=0,visibleIndices=0,visibleSurfaces=0,visibleTriangles=0;
        var known=new HashSet<ulong>();
        var actualRegions=new List<(Vector3I Key,Rect2 Bounds)>();
        void Add(Vector3I key,MeshInstance3D node,string role)
        {
            known.Add(node.GetInstanceId());
            long vertices=0,indices=0,surfaces=0,triangles=0;
            bool drawn=false;
            void Count(MeshInstance3D? instance)
            {
                if(instance?.Mesh is not ArrayMesh mesh||!instance.IsVisibleInTree()||instance.Layers==0)return;
                drawn=true;
                for(int i=0;i<mesh.GetSurfaceCount();i++)
                {
                    int vertexCount=mesh.SurfaceGetArrayLen(i),indexCount=mesh.SurfaceGetArrayIndexLen(i);
                    vertices+=vertexCount;indices+=indexCount;surfaces++;
                    if(mesh.SurfaceGetPrimitiveType(i)==Mesh.PrimitiveType.Triangles)
                        triangles+=(indexCount>0?indexCount:vertexCount)/3;
                }
            }
            Count(node);Count(node.GetNodeOrNull<MeshInstance3D>("TerrainGrid"));
            bool groundDrawn=drawn;
            foreach(string name in new[]{"TerrainFeatures","BiomeStructures","SwampWater"})
                Count(node.GetNodeOrNull<MeshInstance3D>(name));
            if(drawn){visible++;visibleVertices+=vertices;visibleIndices+=indices;visibleSurfaces+=surfaces;visibleTriangles+=triangles;}
            var body=node.GetNodeOrNull<StaticBody3D>("NearTerrainCollision");
            var shape=body?.GetNodeOrNull<CollisionShape3D>("Heightfield");
            var entry=new D{["key"]=key,["role"]=role,["visible"]=drawn,["ground_drawn"]=groundDrawn,["node_id"]=(long)node.GetInstanceId(),
                ["visible_array_vertices"]=vertices,["visible_array_indices"]=indices,["visible_array_surfaces"]=surfaces,
                ["visible_array_triangles"]=triangles,["physical_ground"]=body is not null&&(body.CollisionLayer&1)!=0&&shape is {Disabled:false,Shape:not null}};
            if(role is "canonical" or "retained_fallback")
            {
                if(!node.HasMeta("terrain_owned_regions"))missingMetadata++;
                else
                {
                    var owned=node.GetMeta("terrain_owned_regions").AsGodotArray();
                    var local=owned.Select(raw=>raw.AsRect2()).ToArray();
                    if(!committedRender.TryGetValue(key,out var product)||!product.Patch.OwnedRegions().SequenceEqual(local))mismatchedMetadata++;
                    if(groundDrawn)
                        foreach(var rect in local)actualRegions.Add((key,new Rect2(rect.Position+new Vector2(node.GlobalPosition.X,node.GlobalPosition.Z),rect.Size)));
                    entry["owned_regions"]=owned;
                }
            }
            entries.Add(entry);
        }
        foreach(var pair in _active_chunks)
        {
            var key=pair.Key.AsVector3I();
            bool exact=committedRender.TryGetValue(key,out var data)&&requested.Contains(data.Patch);
            if(exact)canonical++;else retained++;
            Add(key,pair.Value.As<MeshInstance3D>(),exact?"canonical":"retained_fallback");
        }
        foreach(var pair in _staged){staged++;Add(pair.Key.AsVector3I(),pair.Value.As<MeshInstance3D>(),"staged");}
        foreach(var pair in flightNodes){fine++;Add(new Vector3I(pair.Key.X,pair.Key.Y,0),pair.Value.Node,"fine_preview");}
        foreach(var pair in middleNodes){middle++;Add(pair.Key,pair.Value,"middle_preview");}
        foreach(var child in GetChildren())
        {
            if(child is not MeshInstance3D mesh||!mesh.HasMeta("terrain_streaming_role")||known.Contains(mesh.GetInstanceId()))continue;
            if(mesh.IsQueuedForDeletion()){retiringNodes++;continue;}
            if(mesh.Mesh is not null&&mesh.IsVisibleInTree())unknownVisible++;
        }
        double overlap=0,uncovered=0;
        for(int i=0;i<actualRegions.Count;i++)for(int j=i+1;j<actualRegions.Count;j++)
        {
            if(actualRegions[i].Key==actualRegions[j].Key)continue;
            var intersection=actualRegions[i].Bounds.Intersection(actualRegions[j].Bounds);
            overlap+=(double)intersection.Size.X*intersection.Size.Y;
        }
        foreach(var patch in requested)foreach(var local in patch.OwnedRegions())
        {
            var wanted=new Rect2(local.Position+new Vector2((float)patch.OriginX,(float)patch.OriginZ),local.Size);
            double remaining=(double)wanted.Size.X*wanted.Size.Y;
            foreach(var owner in actualRegions)
            {
                var intersection=wanted.Intersection(owner.Bounds);
                remaining-=(double)intersection.Size.X*intersection.Size.Y;
            }
            uncovered+=Math.Max(0,remaining);
        }
        double previewOverlap=0;
        if(ringLayout is not null)
        {
            var cells=new HashSet<Vector2I>(flightNodes.Where(pair=>pair.Value.Node.IsVisibleInTree()).Select(pair=>pair.Key));
            foreach(var key in VisibleMiddle)
            {
                int span=key.Z==1?5:25;
                for(int z=0;z<span;z++)for(int x=0;x<span;x++)
                {
                    int wx=key.X*span+x,wz=key.Y*span+z;var pixel=MiddlePixel(wx,wz);
                    if(pixel.A>0&&pixel.R==wx&&pixel.G==wz&&pixel.B==key.Z)cells.Add(new Vector2I(wx,wz));
                }
            }
            previewOverlap=cells.Count(cell=>CommittedSurface(cell) is not null)*ringLayout.BaseSize*ringLayout.BaseSize;
        }
        return new D
        {
            ["requested"]=requested.Count,["canonical"]=canonical,["retained_fallback"]=retained,
            ["staged"]=staged,["fine_preview"]=fine,["middle_preview"]=middle,["visible_mesh_nodes"]=visible,
            ["visible_array_vertices"]=visibleVertices,["visible_array_indices"]=visibleIndices,["visible_array_surfaces"]=visibleSurfaces,
            ["visible_array_triangles"]=visibleTriangles,["untracked_visible_terrain_nodes"]=unknownVisible,["retiring_scene_nodes"]=retiringNodes,
            ["missing_ownership_metadata"]=missingMetadata,["mismatched_ownership_metadata"]=mismatchedMetadata,
            ["canonical_owned_overlap_m2"]=overlap,["requested_uncovered_canonical_m2"]=uncovered,
            ["preview_over_canonical_m2"]=previewOverlap,["middle_preview_pruned_triangles"]=MiddlePrunedTriangles,
            ["surface_count_note"]="Visible submitted ArrayMesh terrain surfaces and selected sidecars before shader discard/culling; canonical coverage uses actual scene owner metadata, not rasterized pixels. Preview overlap is intentional masked coverage, not proof of visible z-fighting.",
            ["entries"]=entries
        };
    }

    internal D AuditPublishedGroundIndices()
    {
        int checkedMeshes=0,missing=0,mismatched=0,unexpectedDraws=0;
        long actualIndices=0,expectedIndices=0;
        var failures=new A();
        foreach(var pair in _active_chunks)
        {
            var key=pair.Key.AsVector3I();var node=pair.Value.As<MeshInstance3D>();
            if(!committedRender.TryGetValue(key,out var data)){missing++;continue;}
            var grid=node.GetNodeOrNull<MeshInstance3D>("TerrainGrid");
            bool cpuDraw=node.Mesh is ArrayMesh&&node.IsVisibleInTree()&&node.Layers!=0;
            bool gpuDraw=grid?.Mesh is ArrayMesh&&grid.IsVisibleInTree()&&grid.Layers!=0;
            if(cpuDraw&&gpuDraw)unexpectedDraws++;
            var mesh=gpuDraw?grid!.Mesh as ArrayMesh:cpuDraw?node.Mesh as ArrayMesh:null;
            if(mesh is null||mesh.GetSurfaceCount()==0){missing++;continue;}
            using var arrays=mesh.SurfaceGetArrays(0);
            var indices=arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
            checkedMeshes++;actualIndices+=indices.Length;expectedIndices+=data.Topology.Indices.Length;
            if(mesh.SurfaceGetPrimitiveType(0)==Mesh.PrimitiveType.Triangles&&
                mesh.SurfaceGetArrayLen(0)==data.Topology.VertexCount&&
                indices.AsSpan().SequenceEqual(data.Topology.Indices.Span))continue;
            mismatched++;
            if(failures.Count<16)failures.Add(new D{["key"]=key,["actual_indices"]=indices.Length,
                ["expected_indices"]=data.Topology.Indices.Length,["actual_vertices"]=mesh.SurfaceGetArrayLen(0),
                ["expected_vertices"]=data.Topology.VertexCount});
        }
        return new D{["checked_meshes"]=checkedMeshes,["missing_meshes"]=missing,["mismatched_meshes"]=mismatched,
            ["double_drawn_ground_meshes"]=unexpectedDraws,["actual_indices"]=actualIndices,
            ["expected_indices"]=expectedIndices,["failures"]=failures,
            ["scope"]="Canonical ground surface index readback (CPU ArrayMesh or shared GPU grid); excludes cave-owned replacement mesh and sidecar geometry."};
    }

    internal A RingSchedulingHistory()=>ringStream?.SchedulingHistory()??new A();
    public string export_terrain_streaming_report()
    {
        string path="user://terrain-streaming-report.json";
        var report=new D
        {
            ["position"]=Valid(target)?target!.GlobalPosition:Vector3.Zero,
            ["planar_velocity"]=ringFlightVelocity,["speed_mps"]=ringFlightVelocity.Length(),["progress"]=get_ring_progress(),
            ["scene_inventory"]=get_terrain_ownership_inventory(),
            ["history_enabled"]=ringStream?.CaptureSchedulingHistory==true,
            ["scheduling_history"]=ringStream?.SchedulingHistory()??new A(),["publication_history"]=PublicationHistory(),
            ["managed_memory_bytes"]=GC.GetTotalMemory(false),
            ["rendered_frame_objects"]=RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalObjectsInFrame),
            ["rendered_frame_primitives"]=RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame),
            ["rendered_frame_draw_calls"]=RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame),
            ["gpu_video_memory_bytes"]=RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.VideoMemUsed)
        };
        using var file=FileAccess.Open(path,FileAccess.ModeFlags.Write);
        if(file is null){GD.PushError("Cannot export terrain report: "+FileAccess.GetOpenError());return "";}
        file.StoreString(Json.Stringify(report,"\t"));
        string absolute=ProjectSettings.GlobalizePath(path);GD.Print("Terrain streaming report: "+absolute);return absolute;
    }

    private void UploadRings()
    {
        if(ringStream is null||ringBudget is null)return;if(ringUploading is null){if(!ringStream.TryPrepare(out ringUploadGeneration,out ringUploading)||ringUploading is null)return;
            var focus=ringStream.PriorityFocus;
            bool Reusable(TerrainRingMeshGeometry.Data data)=>committedRender.TryGetValue(data.Patch.Key,out var prior)&&
                prior.GeometryFingerprint==data.GeometryFingerprint&&_active_chunks.ContainsKey(data.Patch.Key);
            double Distance(TerrainRingMeshGeometry.Data data)
            {
                if(Reusable(data))return -1;
                return data.Patch.OwnedRegions().Min(region=>
                {
                    double x=data.Patch.OriginX+region.Position.X,z=data.Patch.OriginZ+region.Position.Y;
                    double dx=Math.Max(0,Math.Max(x-focus.X,focus.X-x-region.Size.X));
                    double dz=Math.Max(0,Math.Max(z-focus.Y,focus.Y-z-region.Size.Y));return dx*dx+dz*dz;
                });
            }
            ringUploading=ringUploading with{Meshes=ringUploading.Meshes.OrderBy(Distance).ToArray()};
            ringNext=new D();ringUploadIndex=0;publicationStartUsec=Time.GetTicksUsec();}
        if(!ringStream.IsCurrent(ringUploadGeneration)){DiscardRingStaging();return;}ulong begin=Time.GetTicksUsec();int uploaded=0;
        while(ringUploadIndex<ringUploading.Meshes.Length)
        {
            var data=ringUploading.Meshes[ringUploadIndex++];var key=data.Patch.Key;
            if(committedRender.TryGetValue(key,out var published)&&published.GeometryFingerprint==data.GeometryFingerprint&&
                _active_chunks.TryGetValue(key,out var existing))
            {
                ringNext[key]=existing;
                continue;
            }
            ringNext[key]=StageRingSurface(data);uploaded++;
            if(uploaded>=chunks_created_per_frame||(Time.GetTicksUsec()-begin)/1000.0>=ringBudget.PublicationMilliseconds(_teleport_pending))break;
        }
        UploadIndependentRings(begin,uploaded);
    }
    private MeshInstance3D StageRingSurface(TerrainRingMeshGeometry.Data data)
    {
        var stage=BeginRingTiming();var key=data.Patch.Key;
        var mesh=UploadRing(data,data.GpuPage is null?data.Arrays:new A());
        if(data.GpuPage is not null)ringGpuGrids.AttachPayload(mesh,data);
        stage=RecordRingTiming("upload_surface",stage);
        mesh.SetMeta("terrain_canonical_surface",true);AttachRingOwnership(mesh,data.Patch);
        _stage_chunk(key,data.Topology.Axis.Length-1,mesh);
        var node=Obj<MeshInstance3D>(_staged[key]);
        node.SetMeta("ring_source_revision",ringSourceRevision);
        node.SetMeta("ring_geometry_fingerprint",data.GeometryFingerprint);
        node.SetMeta("terrain_streaming_role","canonical");
        RecordRingTiming("upload_nodes_and_collision",stage);return node;
    }

    private void UploadIndependentRings(ulong begin,int uploaded)
    {
        if(ringStream is null||ringBudget is null||ringUploading is null||
            ringUploadIndex<ringUploading.Meshes.Length)return;
        if(ringIndependent is null)
        {
            ringIndependent=ringStream.ReadyIndependent(ringUploadGeneration);
            if(ringIndependent is null)return;
            ringIndependentNext=new D();ringIndependentIndex=0;independentStartUsec=Time.GetTicksUsec();
        }
        if(!ReferenceEquals(ringIndependent,ringStream.ReadyIndependent(ringUploadGeneration)))
        {DiscardIndependentStaging();return;}
        var work=ringIndependent;
        while(ringIndependentIndex<work.PublishedCut.Meshes.Length)
        {
            var data=work.PublishedCut.Meshes[ringIndependentIndex];var key=data.Patch.Key;
            if(committedRender.TryGetValue(key,out var old)&&old.GeometryFingerprint==data.GeometryFingerprint&&
                _active_chunks.TryGetValue(key,out var existing))
            {ringIndependentNext[key]=existing;ringIndependentIndex++;continue;}
            if(uploaded>=chunks_created_per_frame||(Time.GetTicksUsec()-begin)/1000.0>=ringBudget.UploadMilliseconds)return;
            // The independent proof excludes all staged keys, including seam
            // neighbors changed by the parked transaction.
            if(_staged.ContainsKey(key)){ringStream.RejectIndependent(work);DiscardIndependentStaging();return;}
            ringIndependentStaged.Add(key);
            ringIndependentNext[key]=StageRingSurface(data);ringIndependentIndex++;uploaded++;
        }
    }

    private void DiscardIndependentStaging()
    {
        foreach(var key in ringIndependentStaged)
            if(_staged.TryGetValue(key,out var value)){_release_node(Obj<MeshInstance3D>(value));_staged.Remove(key);}
        ringIndependentStaged.Clear();ringIndependent=null;ringIndependentNext=new D();ringIndependentIndex=0;
    }

    private bool CommitIndependentRings()
    {
        if(ringIndependent is not {} work||ringStream is null||ringUploading is null||
            ringIndependentIndex<work.PublishedCut.Meshes.Length)return false;
        // This is a fresh main-thread native parent identity proof. A newly
        // admitted mouth can invalidate the speculative bypass, never the
        // parked cut or the currently visible ground.
        if(!ReferenceEquals(ringStream.ReadyIndependent(ringUploadGeneration),work)||
            CaveStreams().Any(cave=>!cave.CanPublishUnrelatedParents(Values(ringIndependentNext))))
        {ringStream.RejectIndependent(work);DiscardIndependentStaging();return false;}
        var nextRender=work.PublishedCut.Meshes.ToDictionary(d=>d.Patch.Key);
        var mergedNext=new D();
        foreach(var data in work.MergedCut.Meshes)
        {
            var key=data.Patch.Key;
            if(nextRender.TryGetValue(key,out var next)&&next.GeometryFingerprint==data.GeometryFingerprint)
                mergedNext[key]=ringIndependentNext[key];
            else if(ringNext.TryGetValue(key,out var parked))mergedNext[key]=parked;
            else {ringStream.RejectIndependent(work);DiscardIndependentStaging();return false;}
        }
        if(!ringStream.AcknowledgeIndependent(ringUploadGeneration,work))
        {DiscardIndependentStaging();return false;}
        foreach(var (key,old) in committedRender)
            if(!nextRender.TryGetValue(key,out var next)||next.GeometryFingerprint!=old.GeometryFingerprint)
                if(_active_chunks.TryGetValue(key,out var node))_release_node(Obj<MeshInstance3D>(node));
        RecordPublicationTransaction(committedRender,nextRender,ringIndependentStaged.Count,independentStartUsec,"independent");
        _active_chunks=ringIndependentNext;committedRender=nextRender;
        ringCollisionNodes=committedRender.Values.Where(d=>d.Patch.Key.Z<=1||d.HasStructureCollision)
            .Select(d=>Obj<MeshInstance3D>(_active_chunks[d.Patch.Key])).ToArray();
        foreach(var key in ringIndependentStaged)
        {
            var node=Obj<MeshInstance3D>(_staged[key]);_staged.Remove(key);
            node.SetMeta("published_usec",(long)Time.GetTicksUsec());node.Visible=true;
            _collision.activate(node,terrain_collision_enabled);
        }
        // The affected cave parents have exactly the same live/staged node
        // identities. Do not call partition_committed, which would cancel a
        // still-hidden rebind against the parked parents.
        ringIndependentStaged.Clear();ringIndependent=null;ringIndependentNext=new D();ringIndependentIndex=0;
        ringNext=mergedNext;ringUploading=work.MergedCut;ringUploadIndex=ringUploading.Meshes.Length;
        _startup_coverage_complete=false;_ready_edge_certificates.Clear();
        ringStream.RecordPublishedVisibility();return true;
    }

    private readonly HashSet<Vector3I> ringProposedParentKeys=new();
    private readonly HashSet<Vector3I> ringChangedParentKeys=new();
    private IReadOnlyCollection<Vector3I>? CollectRingParentChanges()
    {
        // UploadRings and CommitIndependentRings construct ringNext from the
        // committed owner or a new staged node. No other path changes it.
        // Count guards fall back to exhaustive native identity comparison for
        // noncanonical/externally assembled partitions.
        if(ringUploading is null||ringNext.Count!=ringUploading.Meshes.Length||
            _active_chunks.Count!=committedRender.Count)return null;
        ringProposedParentKeys.Clear();ringChangedParentKeys.Clear();
        foreach(var data in ringUploading.Meshes)
            if(!ringProposedParentKeys.Add(data.Patch.Key))return null;
        foreach(var raw in _staged.Keys)ringChangedParentKeys.Add(raw.AsVector3I());
        foreach(var key in committedRender.Keys)
            if(!ringProposedParentKeys.Contains(key))ringChangedParentKeys.Add(key);
        // A wholly new key must have a staged owner. This guard also catches
        // a missing or inconsistent staging delta without scanning native nodes.
        foreach(var key in ringProposedParentKeys)
            if(!committedRender.ContainsKey(key)&&!ringChangedParentKeys.Contains(key))return null;
        return ringChangedParentKeys;
    }

    // Request can reuse an already published cut, for example when only the
    // teleport altitude changes. No upload/acknowledgement will follow in that
    // case. Complete the teleport only after the same cave/collision gates
    // used for a new cut have certified the existing parent set.
    private void CompletePublishedRingTeleport()
    {
        if(!_teleport_pending||ringStream is null||!ringStream.IsCoverageComplete||
            ringStream.LastError.Length>0||ringUploading is not null||!Valid(target))return;
        if(_cave_streamer is not null&&!_cave_streamer.position_ready(_teleport_destination))
        {ringPublicationWait="teleport destination cave collision";return;}
        var caves=CaveStreams().ToArray();
        foreach(var stream in caves)
        {
            if(!stream.PartitionReady(_active_chunks,null))
            {ringPublicationWait="teleport existing cave opening mesh/collision transaction";return;}
        }
        foreach(var stream in caves)stream.partition_committed();
        target!.GlobalPosition=_teleport_destination;
        _teleport_pending=false;ringPublicationWait="";ringStream.AllowLocalPublication=true;
        _update_water_position();
    }

    private void CommitRings()
    {
        if(ringStream is null||ringStream.LastError.Length>0||ringUploading is null||ringUploadIndex<ringUploading.Meshes.Length)return;if(!ringStream.IsCurrent(ringUploadGeneration)){DiscardRingStaging();return;}
        if(ringIndependent is not null)
        {
            if(ringIndependentIndex<ringIndependent.PublishedCut.Meshes.Length)return;
            if(CommitIndependentRings())return;
        }
        var stage=BeginRingTiming();
        ringPublicationWait="";
        if(_teleport_pending&&_cave_streamer is not null&&!_cave_streamer.position_ready(_teleport_destination))
        {ringPublicationWait="teleport destination cave collision";RecordRingTiming("commit_parent_readiness",stage);return;}
        var caves=CaveStreams().ToArray();
        var changedParents=caves.Any(cave=>cave._surface_transaction is not null)?CollectRingParentChanges():null;
        foreach(var stream in caves)
        {
            bool trace=OS.GetCmdlineUserArgs().Contains("trace-scheduling");
            ulong started=trace?Time.GetTicksUsec():0;
            bool ready=stream.PartitionReady(ringNext,changedParents);
            if(trace&&Time.GetTicksUsec()-started>4000)
            {
                using var detail=stream.PartitionReadinessDiagnostics;
                GD.Print($"CAVE_PARTITION_SLOW ms={(Time.GetTicksUsec()-started)/1000.0:F2} reason={detail["reason"]} ready={ready}");
            }
            if(!ready)
            {ringPublicationWait="affected cave opening mesh/collision transaction";ringStream.MarkPublicationBlocked(ringUploadGeneration);RecordRingTiming("commit_parent_readiness",stage);return;}
        }
        stage=RecordRingTiming("commit_parent_readiness",stage);
        if(!ringStream.Acknowledge(ringUploadGeneration,recordVisibility:false))return;
        var previousRender=committedRender;
        committedRender=ringUploading.Meshes.ToDictionary(data=>data.Patch.Key);
        RecordPublicationTransaction(previousRender,committedRender,_staged.Count,publicationStartUsec,"canonical");
        stage=RecordRingTiming("commit_render_map",stage);
        ulong begin=Time.GetTicksUsec();
        // Every staged key replaces its former node. Other existing keys can
        // be checked in the managed render map without converting Godot Variants.
        foreach(var (key,previous) in previousRender)
        {
            if(committedRender.TryGetValue(key,out var current)&&current.GeometryFingerprint==previous.GeometryFingerprint)continue;
            if(_active_chunks.TryGetValue(key,out var old))_release_node(Obj<MeshInstance3D>(old));
        }
        stage=RecordRingTiming("commit_retire_nodes",stage);
        _active_chunks=ringNext;
        ringCollisionNodes=committedRender.Values.Where(d=>d.Patch.Key.Z<=1||d.HasStructureCollision)
            .Select(d=>Obj<MeshInstance3D>(_active_chunks[d.Patch.Key])).ToArray();
        stage=RecordRingTiming("commit_collision_registry",stage);
        // Staged owners have already prepared their collision. Unchanged owners
        // retain their nodes, shapes, material state and cave cut bindings.
        foreach(var value in _staged.Values)
        {
            var node=Obj<MeshInstance3D>(value);
            node.SetMeta("published_usec",(long)Time.GetTicksUsec());node.Visible=true;
            _collision.activate(node,terrain_collision_enabled);
        }
        stage=RecordRingTiming("commit_activation",stage);
        _staged.Clear();
        if(ringStream.IsCoverageComplete)committed_revision=partition_revision;_startup_coverage_complete=ringStream.IsCoverageComplete;_ready_edge_certificates.Clear();foreach(var stream in CaveStreams())stream.partition_committed();ringNext=new D();ringUploading=null;
        RecordRingTiming("commit_cave_bindings",stage);
        ringStream.RecordPublishedVisibility();
        if(_teleport_pending&&ringStream.IsCoverageComplete){target!.GlobalPosition=_teleport_destination;_teleport_pending=false;ringStream.AllowLocalPublication=true;_update_water_position();}if(profile_streaming)max_partition_swap_ms=Math.Max(max_partition_swap_ms,(Time.GetTicksUsec()-begin)/1000.0);
    }
    private void DiscardRingStaging()
    {
        DiscardIndependentStaging();
        foreach(var value in _staged.Values)_release_node(Obj<MeshInstance3D>(value));_staged.Clear();ringNext=new D();ringUploading=null;ringUploadIndex=0;ringUploadGeneration=-1;ringPublicationWait="";
    }
    private string RingDebug()
    {
        string message=$"Nested 5×5 rings · {_active_chunks.Count} active · {_staged.Count} staged · {ringStream?.RunningJobs??0} jobs\nCut {committed_revision}/{partition_revision} · {ring_settings.nearby_vertex_metres:0.##} m nearby vertices · {(ringStream?.ResidentCacheBytes??0)/1048576.0:0.0} MiB numerical cache";if(_cave_streamer is not null)message+="\n"+_cave_streamer.debug_text();if(last_error.Length>0)message+="\nTerrain retained after failure: "+last_error;return message;
    }
}
