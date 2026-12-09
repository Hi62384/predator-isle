using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using PredatorIsle.Terrain;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Caves;

/// <summary>Shares the terrain worker allowance and commits complete cave entrance cuts atomically.</summary>
public partial class CaveStreamer : Node3D
{
    public Node3D? host {get;set;}
    public Resource? configuration {get;set;}
    public D _jobs {get;set;}=new();
    public A _idle {get;set;}=new();
    public A _ready {get;set;}=new();
    public D _cells {get;set;}=new();
    public D _wanted {get;set;}=new();
    public A _pending {get;set;}=new();
    public D _inflight {get;set;}=new();
    public D _bundle {get;set;}=new();
    public Vector2I _region {get;set;}=new(int.MaxValue,int.MaxValue);
    public long _generation {get;set;}
    public bool _discovery_pending {get;set;}
    // A partially evaluated cave graph belongs to exactly one worker. Returning
    // that worker to the general pool can restart another worker's cursor.
    // This lease exists only between completed discovery tasks, never while
    // the worker is running.
    private CaveWorkload? parkedDiscoveryWorker;
    private SurfaceBatch? parallelEntrance;
    private long parallelEntranceSerial;
    private bool parallelEntranceDisabled;
    private readonly HashSet<Vector2I> discoveryRegionsStarted=new();
    private readonly Dictionary<Vector2I,D> discoveryRegionsReady=new();
    private readonly Dictionary<Vector2I,D> provisionalRegionMaps=new();
    private readonly HashSet<Vector2I> provisionalRegionMapsBuilding=new();
    // Entrance slices may be extracted against a completed regional product
    // before the player crosses into that region. Keep them hidden until that
    // exact provisional bundle becomes the active bundle at the boundary.
    private readonly Dictionary<long,D> provisionalEntranceSurfaces=new();
    private readonly HashSet<long> provisionalEntranceBuilds=new();
    public long discovery_worker_resumes {get;private set;}
    public D discovery_progress{get;set;}=new();
    private readonly CaveDiscoveryCache discoveryCache=new();
    private readonly CaveRegionProductCache regionProductCache=new();
    private readonly bool regionReuseEnabled=!OS.GetCmdlineUserArgs().Contains("disable-cave-region-reuse");
    private readonly CaveCompiledFields compiledFields=new();
    private readonly CaveWorkerPreparation workerPreparation=new();
    private bool workerPreparationFailed;
    public long compiled_field_cache_hits=>compiledFields.Hits;
    public long compiled_field_builds=>compiledFields.Compiles;
    public long discovery_cache_bytes=>discoveryCache.ResidentBytes;
    public long discovery_cache_hits=>discoveryCache.Hits;
    public long discovery_cache_misses=>discoveryCache.Misses;
    public Vector3 _last_plan {get;set;}=Vector3.Inf;
    public D _materials {get;set;}=new();
    public string last_error {get;set;}="";
    public string surface_status {get;set;}="awaiting discovery";
    public CaveSurfaceTransaction? _surface_transaction {get;set;}
    public D _surface_snapshot {get;set;}=new();
    public D _surface_owned {get;set;}=new();
    public D _surface_request {get;set;}=new();
    public D _surface_staging {get;set;}=new();
    public CaveSurfaceTransaction? _surface_prepared {get;set;}
    public bool _surface_build_pending {get;set;}
    public SurfaceBatch? _surface_batch {get;set;}
    public long _surface_serial {get;set;}
    public D _surface_columns {get;set;}=new();
    public Vector3 _surface_interest {get;set;}
    public A _rebuild_nodes {get;set;}=new();
    public D _rebuild_columns {get;set;}=new();
    public Vector3 _protected_point {get;set;}
    public long _surface_poll_usec {get;set;}
    public bool _close_surface_on_partition {get;set;}
    public D _detail_columns {get;set;}=new();
    internal D PendingRimColumns {get;private set;}=new();
    private bool frontierDirty,frontierFullRefresh;
    public bool _frontiers_dirty {get=>frontierDirty;set{frontierDirty=value;if(value)frontierFullRefresh=true;}}
    public string _biome_debug {get;set;}="";
    public A _biome_runtime_controllers {get;set;}=new();
    private CaveComputePipeline? caveCompute;
    private readonly CaveMotionPrediction motion=new();
    private readonly CaveCellProductCache meshCache=new();
    private readonly CavePipelineDiagnostics pipelineDiagnostics=new();
    private readonly CavePublicationBudget publicationBudget=new();
    private double PublicationBudgetMilliseconds=>Math.Min(host!.Get("upload_budget_ms").AsDouble(),
        configuration is SharedCaveSettings settings?settings.cave_upload_budget_ms:2);
    private double previousPublicationFrameMilliseconds;
    private double EntrancePublicationBudgetMilliseconds=>host is ChunkTerrain terrain&&terrain.nested_rings&&!terrain.authority_only?
        CavePublicationBudget.EntranceMilliseconds(PublicationBudgetMilliseconds,previousPublicationFrameMilliseconds,
            terrain.LastTerrainStreamingMilliseconds,terrain.ring_settings.adaptive_budgets):PublicationBudgetMilliseconds;
    private readonly Dictionary<long,Task> asynchronousJobs=new();
    private long asynchronousSerial;
    private readonly HashSet<Vector3I> changedFrontierCells=new();
    private bool localMapPending;
    private D? deferredRegionalPromotion;
    private readonly HashSet<Vector2I> localDiscoveryOwners=new();
    private readonly CaveDiscoveryCache localMapCache=new();
    private D? localOwnerBundle;
    private readonly HashSet<Vector2I> localOwners=new();
    internal bool DiagnosticsEnabled
    {
        get=>pipelineDiagnostics.Enabled;
        set
        {
            pipelineDiagnostics.Enabled=value;
            if(caveCompute is not null)caveCompute.CaptureGpuTimings=value;
        }
    }
    internal string GenerationBackendSummary=>caveCompute is null?"Cave backend: CPU (headless or authority)":
        $"Cave backend: {caveCompute.Mode}; compute {(caveCompute.IsAvailable?"available":caveCompute.FallbackReason)}";
    private readonly CaveSurfaceRenderer _renderer=new();
    private readonly CaveSurfaceCut parentCut=new();
    private readonly CaveParentCollisionPreparation parentCollision=new();
    internal CaveParentCollisionPreparation ParentCollisionPreparation=>parentCollision;
    private CaveCellUpload? cellUpload,stagedCellUpload;
    private CaveCellPublication? cellPublication;
    private bool renderTimingEnabled;
    private CaveSurfaceRenderer.Publication? stagedSurfacePublication;
    private D? stagedSurfaceData;
    private CaveBorderPreparation? stagedBorderPreparation;
    private Vector3I cellUploadKey;
    private long cellUploadGeneration;
    private readonly CaveWaterRenderer _water=new();
    private readonly CaveMaterialPalette _palette=new();
    private ShaderMaterial? defaultMaterialTemplate;
    private readonly CaveStreamFrontiers _frontiers=new();
    private readonly CaveBiomeRegions _regions=new();
    private readonly CaveBiomeMaterials _biomeMaterials=new();
    private readonly CaveFeatureRenderer _features=new();
    private readonly TraversalEnvelope _traversal=new();
    private readonly SurfaceStreamingPolicy _surfacePolicy=new();
    private D? reservationBundle;
    private readonly Dictionary<(Vector2I Region,Vector3 Point,Aabb Bounds),D> mouthReservations=new();
    internal D MouthColumns(D mouth)
    {
        if(!ReferenceEquals(reservationBundle,_bundle))
        {mouthReservations.Clear();reservationBundle=_bundle;}
        if(!Get(mouth,"natural_surface_opening",false).AsBool())return Get(mouth,"columns",new D()).AsGodotDictionary();
        var key=(Get(mouth,"region",Vector2I.Zero).AsVector2I(),mouth["point"].AsVector3(),Get(mouth,"bounds",new Aabb()).AsAabb());
        if(!mouthReservations.TryGetValue(key,out var columns))
            mouthReservations[key]=columns=CaveWorkload.FootprintColumns(mouth,Get(_bundle,"regions",new A()).AsGodotArray());
        return columns;
    }
    private static Variant Get(D data,string key,Variant fallback=default)=>data.ContainsKey(key)?data[key]:fallback;
    private static Variant ObjectValue(GodotObject? value)=>value==null?default:Variant.From(value);
    private static bool Valid(GodotObject? value)=>GodotObject.IsInstanceValid(value);
    private double Number(string key)=>configuration!.Get(key).AsDouble();
    private bool Flag(string key)=>configuration!.Get(key).AsBool();
    private Resource? Registry=>configuration==null?null:configuration.Get("biome_regions").As<Resource>();
    private bool HostFlag(string key){var value=host!.Get(key);return value.VariantType!=Variant.Type.Bool||value.AsBool();}
    private bool Teleport=>host!.Get("_teleport_pending").AsBool();
    private static Vector2I Region(Vector3 point)=>new((int)Math.Floor(point.X/1536.0),(int)Math.Floor(point.Z/1536.0));
    public void initialize(Node3D terrain_node)
    {
        stopped=false;workerPreparationFailed=false;discoveryCache.Clear();compiledFields.Clear();meshCache.Clear();motion.Reset();host=terrain_node;
        ResetPartitionReadiness();
        interestBundleId=-1;confirmedUnderground=false;groundSamplePosition=Vector2.Inf;lastInterestFrame=ulong.MaxValue;
        configuration=host.Get("cave_settings").As<Resource>().DuplicateDeep(Resource.DeepDuplicateMode.All);
        if(Flag("enabled") && terrain_node is not ChunkTerrain { authority_only:true })
        {
            _palette.PrepareStandard();
            defaultMaterialTemplate ??= new ShaderMaterial { Shader=GD.Load<Shader>("res://shaders/default_cave_rock.gdshader") };
        }
        // Cave selection is independent of surface terrain settings. A CPU
        // surface configuration must not silently disable cave compute.
        var args=OS.GetCmdlineUserArgs();partitionReadinessTrace=args.Contains("trace");
        pipelineDiagnostics.Enabled=args.Contains("cave-diagnostics")||partitionReadinessTrace||configuration is SharedCaveSettings {cave_diagnostics_enabled:true};
        if(caveCompute is null&&terrain_node is ChunkTerrain {authority_only:false})
        {
            var mode=(CaveGenerationMode)(configuration is SharedCaveSettings settings?settings.cave_generation_backend:2);
            if(args.Contains("terrain-cave-gpu=on")||args.Contains("cave-generation=gpu"))mode=CaveGenerationMode.Gpu;
            if(args.Contains("terrain-cave-gpu=off")||args.Contains("cave-generation=cpu"))mode=CaveGenerationMode.Cpu;
            if(args.Contains("cave-generation=auto"))mode=CaveGenerationMode.Auto;
            caveCompute=new CaveComputePipeline{Name="CaveComputeGeneration",Mode=mode,
                MaximumInFlight=configuration is SharedCaveSettings limits?limits.cave_gpu_in_flight:3,
                MaximumQueued=configuration is SharedCaveSettings queue?queue.cave_gpu_queue_limit:24,
                CaptureGpuTimings=DiagnosticsEnabled};
            AddChild(caveCompute);
        }
        configure_biome_runtime();
        if(DisplayServer.GetName()!="headless"&&terrain_node is not ChunkTerrain {authority_only:true})
            AddChild(new CaveDiagnosticsPanel{Stream=this});
    }
    public void configure_biome_runtime()
    {
        foreach(var item in _biome_runtime_controllers)item.AsGodotObject().Call("release");_biome_runtime_controllers.Clear();
        var registry=Registry;if(configuration==null||!Flag("enabled")||registry==null||!registry.Get("enabled").AsBool())return;
        foreach(var item in registry.Get("definitions").AsGodotArray())
        {
            var definition=item.As<Resource>();var providerScript=definition.Get("surface_provider").As<Script>();
            if(!definition.Get("enabled").AsBool()||definition.Get("spawn_chance_percent").AsDouble()<=0||providerScript==null)continue;
            using var provider=providerScript.Call("new").AsGodotObject();if(!provider.HasMethod("create_runtime_controller"))continue;
            var controller=provider.Call("create_runtime_controller",definition.Get("material_configuration"));if(controller.VariantType==Variant.Type.Object&&controller.AsGodotObject()!=null)_biome_runtime_controllers.Add(controller);
        }
    }
    private readonly Dictionary<long,CancellationTokenSource> jobCancellation=new();
    private bool stopped;
    internal long CancelledJobs {get;private set;}
    internal void AcceptEntranceOceanSamples(D result,D job)
    {
        if(host is not ChunkTerrain terrain||!Get(result,"valid",false).AsBool()||
            !result.TryGetValue("ocean_ground_columns",out var raw)||raw.VariantType!=Variant.Type.Dictionary||
            !result.TryGetValue("owned_columns",out var ownership)||ownership.VariantType!=Variant.Type.Dictionary)return;
        long revision=Get(job,"ocean_revision",-1L).AsInt64();
        var owned=ownership.AsGodotDictionary();
        foreach(var item in raw.AsGodotDictionary())
            if(owned.ContainsKey(item.Key)&&item.Key.VariantType==Variant.Type.Vector2I&&item.Value.VariantType==Variant.Type.PackedFloat32Array)
                terrain.AcceptCaveOceanColumnSamples(item.Key.AsVector2I(),item.Value.AsFloat32Array(),revision);
    }
    private void StartJob(D job,Func<D> execute)
    {
        if(stopped)throw new InvalidOperationException("Cannot dispatch to a stopped cave stream");
        if(host is ChunkTerrain oceanHost)job["ocean_revision"]=oceanHost.CaveOceanRevision;
        if(job["kind"].AsString()=="entrance-preview")deferredEntrancePreview=null;
        var cancellation=new CancellationTokenSource();
        var result=job["result"].AsGodotArray();var work=job["work"].As<CaveWorkload>();
        work.CaptureGenerationDiagnostics=DiagnosticsEnabled;
        ulong dispatchedAt=Time.GetTicksUsec();job["started_usec"]=dispatchedAt;
        bool captureWorker=DiagnosticsEnabled;
        string kind=job["kind"].AsString();
        // Current entrance work already owns one shared worker slot. Give that
        // admitted publication dependency precedence over queued interior jobs;
        // discovery, meshes and speculative preloads retain normal priority.
        long task=WorkerThreadPool.AddTask(Callable.From(()=>
        {
            using var scope=CaveJobCancellation.Enter(cancellation.Token);
            ulong workerStarted=captureWorker?Time.GetTicksUsec():0;
            long threadStarted=captureWorker?TerrainThreadCpuClock.ReadTicks():-1;
            long allocationStarted=captureWorker?GC.GetAllocatedBytesForCurrentThread():0;
            D data;
            try
            {
                CaveJobCancellation.Checkpoint();
                ulong numericStart=Time.GetTicksUsec();
                data=execute();CaveJobCancellation.Checkpoint();
                if(kind=="mesh")
                {
                    CaveMeshPartitions.Prepare(data,configuration is SharedCaveSettings upload?upload.cave_upload_triangles_per_step:4096);
                    data["generation"]=new D{["backend"]="CPU",["cell_worker_ms"]=(Time.GetTicksUsec()-numericStart)/1000.0};
                    data["payload_bytes"]=TerrainPayloadMemory.Estimate(data);
                }
                else if(kind is "entrance-preview" or "entrance-part" or "portal")
                {
                    if(Get(data,"valid",false).AsBool())
                        foreach(var cell in Get(data,"cells",new A()).AsGodotArray())
                            CaveMeshPartitions.PrepareSurface(cell.AsGodotDictionary(),configuration is SharedCaveSettings surfaceUpload?surfaceUpload.cave_upload_triangles_per_step:4096);
                }
            }
            catch(OperationCanceledException)
            {work.CancelDiscovery();data=new D{["cancelled"]=true};}
            catch(Exception error)
            {work.CancelDiscovery();data=new D{["valid"]=false,["error"]=error.ToString()};}
            if(captureWorker)
            {
                // This callback never awaits: both thread CPU and allocation
                // counters describe the same worker, including partitioning.
                long threadFinished=TerrainThreadCpuClock.ReadTicks();
                long allocated=GC.GetAllocatedBytesForCurrentThread()-allocationStarted;
                ulong completedAt=Time.GetTicksUsec();
                data["worker_profile"]=new D{["queue_wait_ms"]=(workerStarted-dispatchedAt)/1000.0,
                    ["worker_elapsed_ms"]=(completedAt-workerStarted)/1000.0,
                    ["worker_cpu_ms"]=threadStarted>=0&&threadFinished>=threadStarted?(threadFinished-threadStarted)/(double)TimeSpan.TicksPerMillisecond:-1,
                    ["managed_allocated_bytes"]=allocated,["completed_usec"]=completedAt,["thread_cpu_clock"]=TerrainThreadCpuClock.Source};
            }
            result.Add(data);
        }),highPriority:kind is "authoritative-local" or "entrance-preview" or "entrance-part" or "discovery-region" or "prefetch");
        _jobs[task]=job;jobCancellation[task]=cancellation;
    }

    private void StartAsynchronousCell(D job,D bundle,Vector3I key)
    {
        if(stopped)throw new InvalidOperationException("Cannot dispatch to a stopped cave stream");
        var cancellation=new CancellationTokenSource();
        var work=job["work"].As<CaveWorkload>();var result=job["result"].AsGodotArray();
        work.CaptureGenerationDiagnostics=DiagnosticsEnabled;
        long task=--asynchronousSerial;
        job["started_usec"]=Time.GetTicksUsec();job["bundle_id"]=Get(bundle,CaveCompiledFields.BundleId,-1L);
        _jobs[task]=job;jobCancellation[task]=cancellation;
        asynchronousJobs[task]=Execute();
        async Task Execute()
        {
            try
            {
                bool valid=await Task.Run(()=>
                {using var scope=CaveJobCancellation.Enter(cancellation.Token);CaveJobCancellation.Checkpoint();return work.use_bundle(bundle);},cancellation.Token).ConfigureAwait(false);
                if(!valid){result.Add(new D{["key"]=key,["arrays"]=new A(),["valid"]=false});return;}
                var data=await work.BuildCellAsync(key,cancellation.Token).ConfigureAwait(false);
                cancellation.Token.ThrowIfCancellationRequested();
                using(var scope=CaveJobCancellation.Enter(cancellation.Token))
                    CaveMeshPartitions.Prepare(data,configuration is SharedCaveSettings upload?upload.cave_upload_triangles_per_step:4096);
                data["payload_bytes"]=TerrainPayloadMemory.Estimate(data);result.Add(data);
            }
            catch(OperationCanceledException){work.CancelDiscovery();result.Add(new D{["cancelled"]=true});}
            catch(Exception error){work.CancelDiscovery();result.Add(new D{["valid"]=false,["error"]=error.ToString()});}
        }
    }
    private bool TaskComplete(long task)=>task<0?asynchronousJobs.TryGetValue(task,out var work)&&work.IsCompleted:WorkerThreadPool.IsTaskCompleted(task);
    private void JoinTask(long task)
    {
        if(task<0){if(asynchronousJobs.Remove(task,out var work))work.GetAwaiter().GetResult();}
        else WorkerThreadPool.WaitForTaskCompletion(task);
    }
    private void CancelObsoleteJobs()
    {
        deferredEntrancePreview=null;
        foreach(var pair in jobCancellation)
        {
            if(!_jobs.TryGetValue(pair.Key,out var value))continue;
            var job=value.AsGodotDictionary();string kind=job["kind"].AsString();
            if(kind=="prefetch")continue;
            // A region product directly ahead is valid after a player-cell
            // transition and is expensive to restart. Let that one finish;
            // its immutable result is also useful to the new generation.
            if(kind=="discovery-region"&&forecastRegion==job["region"].AsVector2I())continue;
            if(kind=="entrance-part"&&parallelEntrance is {} entranceBatch&&
                entranceBatch.id==Get(job,"batch_id",-1L).AsInt64()&&
                forecastRegion==Get(entranceBatch.request["bundle"].AsGodotDictionary(),"cell",Vector2I.Zero).AsVector2I())continue;
            // The provisional entrance map is the fast fallback for a region
            // whose canonical discovery bundle has not arrived yet. Keep it
            // alive across the same boundary transition as its region product.
            if(kind=="provisional-map"&&(job["region"].AsVector2I()==_region||job["region"].AsVector2I()==forecastRegion))continue;
            pair.Value.Cancel();
        }
    }
    private void CancelSpeculativeJobs()
    {
        foreach(var pair in jobCancellation)
            if(_jobs.TryGetValue(pair.Key,out var value)&&value.AsGodotDictionary()["kind"].AsString()=="prefetch")
                pair.Value.Cancel();
    }
    public int job_count()=>_jobs.Count+workerPreparation.RunningCount+parentCollision.Running+(ringCutBatch is {IsCompleted:false}?1:0)+
        (initialUpload?.GroundBatch is {IsCompleted:false}?1:0);
    internal void RetainRegionalProducts(CaveWorkload work)
    {
        if(!regionReuseEnabled||work.network is null)return;
        foreach(var entry in work.network._regions)
        {
            if(entry.Key.VariantType!=Variant.Type.Vector2I||entry.Value.VariantType!=Variant.Type.Dictionary)continue;
            var key=entry.Key.AsVector2I();
            if(!regionProductCache.Contains(key)&&work.network.TryRegionPayloadBytes(key,out long bytes))
                regionProductCache.Add(key,entry.Value.AsGodotDictionary(),bytes);
        }
    }
    private void StoreProvisionalRegionMap(Vector2I region,D local)
    {
        // Multiple discovery workers can finish the same immutable regional
        // product. Keep its first stamped map while an entrance extraction or
        // active bundle refers to it; replacing the stamp makes an otherwise
        // valid completed portal impossible to adopt at the region boundary.
        // Region products are deterministic for this configured stream. A
        // second worker's copy receives a different runtime stamp even when
        // its numeric contents are the same. Keep the first map so forecast
        // portal results remain adoptable across the region transition.
        if(!local.ContainsKey("authoritative_local")||provisionalRegionMaps.ContainsKey(region))return;
        provisionalRegionMaps[region]=local;
        while(provisionalRegionMaps.Count>3)
        {
            var evict=provisionalRegionMaps.Keys.OrderByDescending(key=>key.DistanceSquaredTo(_region)).First();
            provisionalRegionMaps.Remove(evict);
        }
        // A ready provisional entrance map is sufficient to publish the
        // surface cut while the broader discovery cursor continues. Do not
        // gate this on discovery_pending: a cache hit or forecast can clear
        // that flag before the corresponding map reaches the main thread.
        if(region==_region&&_bundle.Count==0){_bundle=local;_surface_poll_usec=0;}
        if(OS.GetCmdlineUserArgs().Contains("trace"))
        {
            var mouths=Get(local,"entrances",new A()).AsGodotArray();
            GD.Print($"CAVE_LOCAL_REGION_READY region={region} current={_region} bundle_count={_bundle.Count} mouths={mouths.Count}");
        }
    }
    internal void ImportCachedRegions(CaveWorkload work,Vector2I region)
    {
        if(!regionReuseEnabled||Registry is null)return;
        int halo=Registry.Call("discovery_halo").AsInt32();
        for(int z=-halo;z<=halo;z++)for(int x=-halo;x<=halo;x++)
        {
            var key=region+new Vector2I(x,z);
            if(!work.network._regions.ContainsKey(key)&&regionProductCache.TryGet(key,out var cachedRegion))
                work.network.ImportCompletedRegion(key,cachedRegion);
        }
    }
    internal D ParentCollisionProfile=>new()
    {
        ["running"]=parentCollision.Running,["pending"]=parentCollision.HasPending,
        ["native_active"]=parentCollision.NativeActive,["completed_shapes"]=parentCollision.Completed,
        ["native_ms"]=parentCollision.NativeMilliseconds,
        ["pending_cell_uploads"]=(cellPublication is null?0:1)+(cellUpload is null?0:1)+(stagedCellUpload is null?0:1)+(stagedSurfacePublication is null?0:1)+(initialUpload?.Publication is null?0:1)+(initialUpload?.PendingNodes.Count??0)
    };
    public CaveWorkload? worker()
    {
        if(stopped)return null;
        CollectPreparedWorker();
        if(_idle.Count>0){var value=_idle[^1].As<CaveWorkload>();_idle.RemoveAt(_idle.Count-1);return value;}
        // Explicit offline/test acquisition is synchronous. Gameplay admission
        // below prepares the same private worker under its shared slot budget.
        return CaveWorkerPreparation.Create(WorkerPreparationRequest());
    }
    private CaveWorkerPreparation.Request WorkerPreparationRequest()=>new(
        host!.Get("_settings_snapshot").As<Resource>(),configuration!,
        host.Get("world_seed").AsInt64(),host.Get("water_level").AsDouble(),
        ComputePipeline:caveCompute,CompiledFields:compiledFields,
        TrackRegionPayloadBytes:regionReuseEnabled,CaptureDiagnostics:DiagnosticsEnabled);
    internal CaveWorkload? AcquireStreamingWorker(long preparationLimit)
    {
        if(stopped)return null;
        CollectPreparedWorker();
        if(job_count()>=preparationLimit)return null;
        if(_idle.Count>0)
        {
            var work=_idle[^1].As<CaveWorkload>();_idle.RemoveAt(_idle.Count-1);return work;
        }
        // A collision product already waiting to attach must get its native
        // lane before another worker is constructed for later generation.
        if(workerPreparationFailed||workerPreparation.HasPending||
            parentCollision.HasPending&&parentCollision.Running==0)return null;
        ulong started=DiagnosticsEnabled?Time.GetTicksUsec():0;
        // Capture Node-owned settings on the main thread. The background task
        // owns only immutable inputs and its new worker until collection.
        if(workerPreparation.TryStart(WorkerPreparationRequest())&&DiagnosticsEnabled)
            pipelineDiagnostics.Record("worker_setup_admission",(Time.GetTicksUsec()-started)/1000.0);
        return null;
    }
    private void CollectPreparedWorker()
    {
        if(!workerPreparation.TryTake(out var work,out string failure))return;
        if(work is not null)_idle.Add(work);
        if(failure.Length>0&&!stopped)
        {workerPreparationFailed=true;last_error="Cave worker preparation failed: "+failure;}
    }
    public int dispatch_allowance(long terrain_free_slots,long cave_jobs,bool terrain_waiting)=>dispatch_allowance(terrain_free_slots,cave_jobs,terrain_waiting,4,1);
    public int dispatch_allowance(long terrain_free_slots,long cave_jobs,bool terrain_waiting,long total_workers,long reserved_cave_lanes=1)
    {long free=Math.Max(0,terrain_free_slots-cave_jobs),reserved=total_workers>1?Math.Clamp(reserved_cave_lanes,1,total_workers-1):0;return checked((int)(terrain_waiting?Math.Min(free,Math.Max(0,reserved-cave_jobs)):free));}
    private Vector2 groundSamplePosition=Vector2.Inf;
    private double sampledGround;
    private CaveField? interestField;
    private long interestBundleId=-1;
    private bool interestPending;
    private bool NeedsInterestCompilation=>!_bundle.ContainsKey("local_only")&&
        _bundle.TryGetValue(CaveCompiledFields.BundleId,out var stamp)&&stamp.AsInt64()!=interestBundleId;
    private bool CompleteRegionalBundle=>_bundle.Count>0&&!_bundle.ContainsKey("local_only")&&
        !_bundle.ContainsKey("partial_region")&&!_bundle.ContainsKey("authoritative_local");
    private bool LocalInfluenceReady(Vector3 point,int marginCells=0)
    {
        if(CompleteRegionalBundle)return true;
        if(!_bundle.ContainsKey("authoritative_local")||!point.IsFinite())return false;
        if(!ReferenceEquals(localOwnerBundle,_bundle))
        {
            localOwners.Clear();localOwnerBundle=_bundle;
            foreach(var owner in Get(_bundle,"authoritative_regions",new D()).AsGodotDictionary().Keys)localOwners.Add(owner.AsVector2I());
        }
        var cell=CaveStreamingPriority.CellAt(point);
        foreach(int z in new[]{-marginCells,marginCells})foreach(int x in new[]{-marginCells,marginCells})
            foreach(var owner in CaveTraversalPlan.LocalAffectedRegions(cell+new Vector3I(x,0,z)))
                if(!localOwners.Contains(owner))return false;
        return true;
    }
    private bool HasLocalEntranceWork=>previewPending||initialUpload is not null||
        _surface_batch is not null||_surface_prepared is not null||_surface_staging.Count>0||_surface_request.Count>0||
        (generatedSurface is not null&&Get(generatedSurface,"columns",new D()).AsGodotDictionary().RecursiveEqual(_detail_columns));
    private void PromoteRegionalBundle(D data)
    {
        deferredRegionalPromotion=null;deferredEntrancePreview=null;_bundle=data;_surface_poll_usec=0;_last_plan=Vector3.Inf;
        _biome_debug=_regions.description(Get(data,"cave_biome_regions",new D()).AsGodotDictionary());
    }
    private void TryPromoteRegionalBundle(Vector3 point)
    {
        if(deferredRegionalPromotion is not {} full)return;
        // A finite local field is already authoritative. Let its matching
        // portal finish rather than invalidating the bundle stamp mid-upload.
        // Never keep that smaller scope once the actor leaves its coverage.
        if(LocalInfluenceReady(point)&&EntranceInStreamingRange(point,128)&&HasLocalEntranceWork)return;
        PromoteRegionalBundle(full);
    }
    private bool NeedsProvisionalMap(Vector2I key)=>!provisionalRegionMaps.ContainsKey(key)&&
        !provisionalRegionMapsBuilding.Contains(key)&&
        (key==_region?_bundle.Count==0&&!localMapPending:key==forecastRegion);
    private void ScheduleLocalDiscovery(Vector3 point,long freeSlots)
    {
        // The first bounded discovery step validates an available complete
        // startup map. Taking its only lane for a new regional plan bypasses
        // that cache and needlessly rebuilds both the graph and entrance.
        // A missing or stale map clears this flag on collection, then uses
        // the same authoritative local path as any uncached location.
        if(checkingStartupMap||localMapPending||deferredRegionalPromotion is not null||CompleteRegionalBundle||LocalInfluenceReady(point,2)||freeSlots<=job_count())return;
        bool currentReady=LocalInfluenceReady(point);
        // First finish the finite owners of the actor's actual cell. A wider
        // speculative window can cross a regional boundary even while every
        // part of this entrance belongs to the current region.
        int margin=currentReady?2:0;
        if(currentReady&&(PreparingEntrance||
            _surface_transaction?.committed!=true&&EntranceInStreamingRange(point,128)))return;
        var focus=CaveStreamingPriority.CellAt(point);var cacheKey=new Vector2I(focus.X,focus.Z);
        var owners=CaveWorkload.AuthoritativeLocalOwners(focus,margin);
        if(localMapCache.TryGet(cacheKey,out var cached)&&cached.TryGetValue("authoritative_regions",out var coverage)&&
            owners.All(owner=>coverage.AsGodotDictionary().ContainsKey(owner)))
        {_bundle=cached;_last_plan=Vector3.Inf;_surface_poll_usec=0;return;}
        var work=AcquireStreamingWorker(freeSlots);if(work is null)return;
        ImportCachedRegions(work,Region(point));
        localMapPending=true;localDiscoveryOwners.Clear();localDiscoveryOwners.UnionWith(owners);
        StartJob(new D{["kind"]="authoritative-local",["generation"]=_generation,["key"]=focus,
            ["work"]=work,["result"]=new A()},()=>work.BuildAuthoritativeLocalMap(focus,margin));
    }
    private bool confirmedUnderground;
    internal string UndergroundState {get;private set;}="awaiting canonical field";
    internal double UndergroundCover=>sampledGround-lastInterestPoint.Y;
    private Vector3 lastInterestPoint=Vector3.Inf;
    private ulong lastInterestFrame=ulong.MaxValue;
    public bool underground_interest(Vector3 point)
    {
        if(host is not ChunkTerrain terrain||!point.IsFinite()||configuration is null||!Flag("enabled"))return false;
        bool stamped=_bundle.TryGetValue(CaveCompiledFields.BundleId,out var stamp);
        if(stamped&&stamp.AsInt64()!=interestBundleId)
        {
            interestField??=new CaveField();
            if(compiledFields.TryAdopt(stamp.AsInt64(),interestField,new Callable(terrain._sampler,"_sample_normal_height")))
            {
                interestField.maximum_depth=CaveDepthLimit.FromSettings(configuration);
                interestField.minimum_roof=Number("minimum_rock_cover_metres");
                interestField.opening_rock_cover=0;
                interestBundleId=stamp.AsInt64();lastInterestFrame=ulong.MaxValue;groundSamplePosition=Vector2.Inf;
            }
        }
        if(!stamped||interestField is null||interestBundleId<0||stamp.AsInt64()!=interestBundleId||!LocalInfluenceReady(point))
        {confirmedUnderground=false;lastInterestPoint=Vector3.Inf;lastInterestFrame=ulong.MaxValue;groundSamplePosition=Vector2.Inf;UndergroundState="awaiting canonical field";return false;}
        ulong frame=Engine.GetProcessFrames();
        if(point==lastInterestPoint&&frame==lastInterestFrame)return confirmedUnderground;
        lastInterestPoint=point;lastInterestFrame=frame;
        var horizontal=new Vector2(point.X,point.Z);
        if(horizontal!=groundSamplePosition)
        {sampledGround=interestField.ground_height(point);groundSamplePosition=horizontal;}
        double cover=sampledGround-point.Y;
        // A coarse height estimate or a camera grazing a hillside is not a
        // cave. Require actual canonical empty-space membership; small entry/
        // exit margins prevent numerical chatter without preserving stale mode.
        double distance=interestField.has_chunk(interestField.cell(point))?interestField.sample(point):CaveField.Far;
        confirmedUnderground=double.IsFinite(cover)&&cover>(confirmedUnderground?.1:.75)&&
            distance<(confirmedUnderground?.15:-.1);
        UndergroundState=confirmedUnderground?"inside canonical cave":cover<=.75?"surface":"below terrain outside cave";
        return confirmedUnderground;
    }
    internal bool DeepUndergroundInterest(Vector3 point)
        =>underground_interest(point)&&sampledGround-point.Y>48&&!EntranceInStreamingRange(point,128);
    private Vector2I discoveryDepthCell=new(int.MinValue,int.MinValue);
    private double discoveryGround=double.NaN;
    internal static bool DeepDiscoveryCandidate(Vector3 point,double ground,bool pending)=>
        pending&&point.IsFinite()&&double.IsFinite(ground)&&ground-point.Y>128;
    internal bool DeepDiscoveryPriority(Vector3 point)
    {
        // This is a scheduling hint only. It never certifies cave membership
        // or permits provisional geometry to be published. Before the full
        // canonical field exists, an actor far below sampled terrain should not
        // wait for distant surface tiles to finish before parallel discovery.
        if(!NeedsDiscoveryWork||host is not ChunkTerrain terrain||!point.IsFinite()||
            _bundle.ContainsKey(CaveCompiledFields.BundleId))return false;
        var cell=new Vector2I(Mathf.FloorToInt(point.X/32),Mathf.FloorToInt(point.Z/32));
        if(cell!=discoveryDepthCell)
        {
            discoveryDepthCell=cell;
            discoveryGround=terrain._sampler._sample_normal_height(point.X,point.Z);
        }
        return DeepDiscoveryCandidate(point,discoveryGround,true);
    }
    // Published-mouth proximity is a separate predicate from speculative
    // streaming interest. Hidden mouths may prewarm, but cannot be reported
    // as already-open entrances to published-state consumers.
    private bool ApproachingEntrance(Vector3 point,double radius=96)
        =>EntranceWithinRange(point,radius,requirePublished:true);
    private bool EntranceInStreamingRange(Vector3 point,double radius=1024)
        =>EntranceWithinRange(point,radius,requirePublished:false);
    private bool EntranceWithinRange(Vector3 point,double radius,bool requirePublished)
    {
        if(!_bundle.TryGetValue("entrances",out var rawEntrances))return false;
        var entrances=rawEntrances.AsGodotArray();
        var horizontal=new Vector2(point.X,point.Z);
        for(int i=0,count=entrances.Count;i<count;i++)
        {
            var entrance=entrances[i].AsGodotDictionary();
            var mouth=entrance["point"].AsVector3();
            if(Math.Abs(point.Y-mouth.Y)>radius)continue;
            var columns=entrance["columns"].AsGodotDictionary();
            if(requirePublished)
            {
                bool intersects=false;
                foreach(var entry in columns)
                    if(_surface_columns.ContainsKey(entry.Key)){intersects=true;break;}
                if(!intersects)continue;
            }
            foreach(var entry in columns)
            {
                var first=(Vector2)entry.Key.AsVector2I()*64;
                if(horizontal.DistanceSquaredTo(horizontal.Clamp(first,first+Vector2.One*64))<=radius*radius)return true;
            }
        }
        return false;
    }
    private bool wasUnderground;
    private Vector2 previousFocus = Vector2.Inf, flightLead;
    private ulong previousFocusTime;
    internal bool PreparingEntrance => parentCollision.HasPending || previewPending || initialUpload != null || _surface_batch?.pending() == true || _surface_request.Count > 0;
    // Reserve only lanes that can actually run. A cached preview uses one
    // numerical lane; a hidden upload can overlap one ground cut/cache read
    // with its native collision lane, while a multi-part extraction may
    // genuinely use more. Waiting for a rim is not a four-worker workload.
    internal int EntranceLaneDemand
    {
        get
        {
            if(!PreparingEntrance)return 0;
            int parts=0;
            if(parallelEntrance is {} parallel&&parallel.pending())parts+=parallel.groups.Count-parallel.cursor;
            if(_surface_batch is {} batch&&batch.pending())parts+=batch.groups.Count-batch.cursor;
            if(parts>0)return Math.Min(4,job_count()+parts);
            if(initialUpload is {} upload)
            {
                bool uploadingCells=upload.Cursor<upload.Cells.Count||upload.Publication is not null||upload.PendingNodes.Count>0;
                return uploadingCells||upload.GroundBatch is {IsCompleted:false}||previewPending
                    ?2:1;
            }
            return 1;
        }
    }
    internal bool NeedsWorker=>parentCollision.HasPending||AwaitingLocalMap||_discovery_pending||localMapPending||NeedsInterestCompilation||_surface_request.Count>0||
        _surface_batch?.pending()==true||_pending.Count>0&&(wasUnderground||initialUpload is not null||EntranceInStreamingRange(_surface_interest,128))||
        _detail_columns.Count>0&&initialUpload is null&&!previewPending&&
        (attemptedColumns is null||attemptedCacheOnly||!attemptedColumns.RecursiveEqual(_detail_columns));
    private bool checkingStartupMap;
    private bool NeedsDiscoveryWork=>_discovery_pending||parkedDiscoveryWorker is not null||
        _jobs.Values.Any(value=>value.AsGodotDictionary()["kind"].AsString()=="discovery");
    // The verified full-halo bake is tried first by the coordinator. Do not
    // spend scarce lanes rebuilding its regions until that probe actually
    // returns a pending result (missing, stale or invalid bake).
    internal bool NeedsParallelDiscoveryWork=>!checkingStartupMap&&NeedsDiscoveryWork;
    // Predictive discovery is optional, but it must be allowed to use the
    // cave lane already reserved by the shared terrain scheduler. Do not
    // advertise it when foreground cave work has priority or terrain is
    // already carrying the cave lane's capacity.
    internal bool NeedsForecastWorker(Vector3 point)
    {
        // Start regional discovery as soon as heading is stable enough to
        // forecast. Waiting for 128 m of measured travel consumed almost a
        // second of the lead time at 105 m/s; a mouth one region ahead then
        // finished discovery only after the player had reached it.
        // Cave occupants can be travelling toward a surface exit. Suppressing
        // directional discovery underground delayed the regional map until
        // after the player had already flown through the opening.
        if(stopped||prefetchPending||flightLead.LengthSquared()<32*32)return false;
        // Predict far enough ahead to give the immutable regional map and its
        // minimum entrance representation time to finish before high speed
        // travel reaches the region boundary.
        var lead=flightLead.Normalized()*Math.Clamp(flightLead.Length(),1152f,1400f);
        var ahead=new Vector3(point.X+lead.X,point.Y,point.Z+lead.Y);
        return Region(ahead)!=Region(point)&&forecastRegion!=Region(ahead);
    }
    private long auxiliaryWorkerLimit=long.MaxValue;
    public void tick(Vector3 point,Vector3 protected_point,long terrain_free_slots,bool terrain_waiting)
    {
        if(stopped)return;
        bool surfaceDemand=terrain_waiting&&!DeepUndergroundInterest(point);
        auxiliaryWorkerLimit=surfaceDemand?Math.Min(Math.Max(0,terrain_free_slots),host!.Get("worker_count").AsInt64()>1?1:0):Math.Max(0,terrain_free_slots);
        var focus = new Vector2(point.X,point.Z);
        ulong now = Time.GetTicksUsec();
        previousPublicationFrameMilliseconds=previousFocusTime>0&&now>previousFocusTime?
            (now-previousFocusTime)/1000.0:0;
        motion.Update(point,now);pipelineDiagnostics.Frame(now);
        if(IsInsideTree()&&DisplayServer.GetName()!="headless")
        {
            if(renderTimingEnabled!=DiagnosticsEnabled)
            {
                renderTimingEnabled=DiagnosticsEnabled;
                RenderingServer.ViewportSetMeasureRenderTime(GetViewport().GetViewportRid(),renderTimingEnabled);
            }
            if(renderTimingEnabled)
            {
                var viewport=GetViewport().GetViewportRid();
                pipelineDiagnostics.RenderFrame(RenderingServer.ViewportGetMeasuredRenderTimeCpu(viewport)+RenderingServer.GetFrameSetupTimeCpu(),
                    RenderingServer.ViewportGetMeasuredRenderTimeGpu(viewport),Performance.GetMonitor(Performance.Monitor.TimeProcess)*1000);
            }
        }
        bool trace=OS.GetCmdlineUserArgs().Contains("trace");
        ulong phaseStart=now;
        void Mark(string phase)
        {
            if(!trace)return;
            ulong current=Time.GetTicksUsec();
            if(current-phaseStart>12000)GD.Print($"Cave streaming {phase} took {(current-phaseStart)/1000.0:F1} ms");
            phaseStart=current;
        }
        if (previousFocus.IsFinite() && now > previousFocusTime)
        {
            float seconds = (now-previousFocusTime)/1000000f;
            var travel = focus-previousFocus;
            flightLead = travel.Length() > 128 ? Vector2.Zero : flightLead.Lerp((travel * (16 / seconds)).LimitLength(700),1-Mathf.Exp(-seconds*3));
        }
        previousFocus=focus; previousFocusTime=now;
        _protected_point=protected_point;CollectCompletedJobs();Mark("collect");var cell=Region(point);
        foreach(var controller in _biome_runtime_controllers)controller.AsGodotObject().Call("update",this,protected_point);
        if(cell!=_region)
        {
            discoveryDepthCell=new(int.MinValue,int.MinValue);discoveryGround=double.NaN;
            CancelObsoleteJobs();
            bool keepForecastEntrance=parallelEntrance is {} enteringBatch&&
                Get(enteringBatch.request["bundle"].AsGodotDictionary(),"cell",Vector2I.Zero).AsVector2I()==cell;
            if(!keepForecastEntrance){parallelEntrance=null;previewPending=false;}
            parallelEntranceDisabled=false;
            discoveryRegionsStarted.Clear();discoveryRegionsReady.Clear();
            foreach(var value in _jobs.Values)
            {
                var job=value.AsGodotDictionary();
                if(job["kind"].AsString()=="discovery-region"&&forecastRegion==job["region"].AsVector2I())
                    discoveryRegionsStarted.Add(job["region"].AsVector2I());
            }
            // The old discovery cursor is idle between steps. Old in-flight
            // jobs are NOT parked and remain owned by their thread-pool tasks.
            if(parkedDiscoveryWorker is not null)
            {RetainRegionalProducts(parkedDiscoveryWorker);parkedDiscoveryWorker.CancelDiscovery();_idle.Add(parkedDiscoveryWorker);parkedDiscoveryWorker=null;}
            clear_surface_staging();_surface_request=new();_surface_batch=null;_surface_build_pending=false;_rebuild_nodes=new();_rebuild_columns=new();
            CancelRingRebind();_close_surface_on_partition=false;
            CancelInitialUpload();
            CancelCellUpload();
            PendingRimColumns=new();
            attemptedColumns=null;generatedSurface=null;reserve_detail(new D());
            deferredRegionalPromotion=null;_region=cell;_generation++;ResetPartitionReadiness();_wanted.Clear();_pending.Clear();_ready.Clear();_last_plan=Vector3.Inf;_discovery_pending=!discoveryCache.TryGet(cell,out var cached);_bundle=cached;
            bool adoptedForecast=_bundle.Count==0&&AdoptCompletedForecast(cell);
            if(_bundle.Count==0&&provisionalRegionMaps.TryGetValue(cell,out var provisional))_bundle=provisional;
            if(_bundle.TryGetValue(CaveCompiledFields.BundleId,out var activeBundle)&&
                provisionalEntranceSurfaces.Remove(activeBundle.AsInt64(),out var preparedEntrance))
                generatedSurface=preparedEntrance;
            checkingStartupMap=_discovery_pending&&_bundle.Count==0&&ResourceLoader.Exists(CaveWorkload.StartupMapPath(cell));
            _surface_poll_usec=0;
            discovery_progress=new D{["cached"]=!_discovery_pending,["forecast"]=adoptedForecast};
        }
        // Foreground cave work must not cancel or suppress the one directional
        // region forecast. Its center product is what lets the next entrance
        // start extraction before the player reaches the boundary.
        TryPromoteRegionalBundle(point);
        ScheduleLocalDiscovery(point,terrain_free_slots);
        PreloadAcrossBoundary(point);
        bool parallelDiscovery=NeedsParallelDiscoveryWork;
        long workerCount=host!.Get("worker_count").AsInt64();
        long parallelLanes=Math.Min(4,Math.Max(1,workerCount-2));
        long baseCaveLanes=parallelDiscovery&&workerCount>2?parallelLanes:workerCount>1?1:0;
        // Keep the native and numerical lanes already reserved by terrain.
        long wantedCaveLanes=Math.Max(baseCaveLanes,Math.Min(EntranceLaneDemand,Math.Max(0,workerCount-1)));
        auxiliaryWorkerLimit=surfaceDemand?Math.Min(Math.Max(0,terrain_free_slots),wantedCaveLanes):Math.Max(0,terrain_free_slots);
        Mark("region and preload");
        bool underground=underground_interest(point);
        // Once the entrance geometry exists, its immediately connected
        // interior can be prepared behind the still-solid terrain. Do not
        // wait until the cut is already visible before requesting those cells.
        // The broad mouth search is for portal prewarming, not for ordinary
        // interior meshes. Avoid filling the shared pool with unrelated cells
        // while a surface actor still has no entrance to traverse.
        bool caveInterest=underground||initialUpload is not null||EntranceInStreamingRange(point,128);
        if(underground!=wasUnderground)
        {
            _last_plan=Vector3.Inf;wasUnderground=underground;
            if(!underground){_wanted.Clear();_pending.Clear();_ready.Clear();}
        }
        if(!underground&&now-lastInteriorTrim>=250000)
        {
            lastInteriorTrim=now;TrimInterior(point,protected_point);
        }
        Mark("interest and trim");
        // Start the nearest surface publication before optional interior
        // planning. While the first mouth is hidden the dispatcher cannot
        // consume those speculative meshes anyway. Underground traversal
        // remains eligible, including when it approaches a surface exit.
        // Surface actors need the hidden opening to publish before speculative
        // interior uploads spend the shared budget. Underground actors retain
        // first claim on their current collision cells.
        if(underground)PublishReadyCells(trace);
        if(host!.HasMethod("_commit_partition"))service_surface(point);
        if(!underground)PublishReadyCells(trace);
        Mark("surface service");
        if(caveInterest&&_bundle.Count>0&&LocalInfluenceReady(point))
        {
            if(!_last_plan.IsFinite()||_last_plan.DistanceTo(point)>=16)plan(point,protected_point);
            else if(_pending.Count==0)refill_pending();
            ReprioritizePending(point);
        }
        Mark("interior planning");
        if(_surface_batch==null&&_surface_request.Count>0)
        {
            _surface_serial++;var batch=new SurfaceBatch();if(batch.configure(_surface_serial,_generation,_surface_request)){_surface_batch=batch;_surface_build_pending=true;}else surface_status="Invalid bounded surface batch";_surface_request=new();
        }
        // Entrance columns are independent immutable surface extractions.
        // Reserving only one lane here serialized a four-part portal into
        // several consecutive multi-second jobs, even when the shared pool
        // had spare workers. Give an active entrance batch the same bounded
        // cave reservation used by parallel discovery; dispatch_allowance
        // still caps it to genuinely free global worker slots.
        bool entranceBatchActive=parallelEntrance?.pending()==true||_surface_batch?.pending()==true;
        int caveLanes=entranceBatchActive?(int)Math.Min(4,Math.Max(1,workerCount-1)):
            parallelDiscovery?(int)parallelLanes:1;
        caveLanes=Math.Max(caveLanes,EntranceLaneDemand);
        auxiliaryWorkerLimit=surfaceDemand?Math.Min(Math.Max(0,terrain_free_slots),
            Math.Min(caveLanes,Math.Max(0,workerCount-1))):Math.Max(0,terrain_free_slots);
        int allowance=dispatch_allowance(terrain_free_slots,job_count(),surfaceDemand,workerCount,caveLanes);
        bool entranceBuildUrgent=previewPending||initialUpload is not null||_surface_prepared is not null;
        if(entranceBuildUrgent)
        {
            // Make the hidden portal/rim transaction the next cave work to
            // finish. The preempted products are safely requeued after its
            // publication and are not removed from the wanted-cell set.
            foreach(var pair in jobCancellation)
            {
                if(pair.Value.IsCancellationRequested||!_jobs.TryGetValue(pair.Key,out var raw))continue;
                var active=raw.AsGodotDictionary();string kind=active["kind"].AsString();
                if(kind=="mesh"&&(!CanPreemptForEntrance(active["key"].AsVector3I(),point,protected_point)||
                    CaveStreamingPriority.DistanceSquared(active["key"].AsVector3I(),point)<=96*96))continue;
                // Predictive discovery owns the entrance region currently
                // ahead of the player. Cancelling it here restarted the same
                // halo on nearly every urgent portal update and prevented a
                // local map from ever getting a useful head start.
                if(kind=="prefetch")continue;
                if(kind=="discovery-region"&&
                    (active["region"].AsVector2I()==forecastRegion||active["region"].AsVector2I()==_region))continue;
                if(kind is not ("mesh" or "discovery-region"))continue;
                pair.Value.Cancel();break;
            }
        }
        if(allowance==0&&surfaceDemand&&parentCollision.HasPending&&parentCollision.Running==0&&
            (initialUpload is not null||_surface_prepared is not null||stagedCellUpload is not null||stagedSurfacePublication is not null))
        {
            // A distant interior mesh may have taken the only cave lane just
            // before the entrance's required native collision was queued.
            // Yield that lane, while retaining cells needed by either actor.
            foreach(var pair in jobCancellation)
            {
                if(pair.Value.IsCancellationRequested||!_jobs.TryGetValue(pair.Key,out var raw))continue;
                var running=raw.AsGodotDictionary();
                string kind=running["kind"].AsString();
                // A hidden entrance already waiting for collision cannot be
                // published until this native work gets a lane. Regional
                // discovery is resumable and may yield even when it was the
                // forecast that originally found this entrance.
                bool speculative=kind=="discovery-region";
                if(!speculative&&(kind!="mesh"||!CanPreemptForEntrance(running["key"].AsVector3I(),point,protected_point)))continue;
                pair.Value.Cancel();break;
            }
        }
        if(parentCollision.Dispatch(allowance,initialUpload is not null?3:1))allowance--;
        if(allowance>0&&!entranceBuildUrgent&&!interestPending&&NeedsInterestCompilation)
        {
            var work=AcquireStreamingWorker(terrain_free_slots);
            if(work!=null)
            {
                var map=_bundle;
                StartJob(new D{["kind"]="membership",["generation"]=_generation,["work"]=work,["result"]=new A()},
                    ()=>work.PrepareMembership(map)?new D{["valid"]=true}:new D{["error"]="Canonical cave membership compilation rejected"});
                interestPending=true;allowance--;
            }
        }
        // Membership may have admitted worker setup without starting a job.
        // Recount that lane before a leased discovery worker can resume.
        allowance=Math.Min(allowance,dispatch_allowance(terrain_free_slots,job_count(),surfaceDemand,workerCount,caveLanes));
        while(allowance>0)
        {
            // A player already underground needs the cell containing them
            // before speculative entrance parts. The ordinary interior path
            // below used to be unreachable throughout an urgent entrance
            // batch, even though these traversal cells cannot be preempted.
            bool interiorCapacity=CanAdmitNumericalJob(allowance,_ready.Count,false);
            int traversalIndex=interiorCapacity&&(underground||!entranceBuildUrgent&&EntranceInStreamingRange(point,96))
                ?TraversalDispatchIndex(point,protected_point):-1;
            bool prioritizeTraversal=traversalIndex>=0&&_bundle.Count>0;
            bool parallelPending=parallelEntrance?.pending()==true;
            bool portalPending = _surface_batch?.pending() == true;
            bool waitingForMouth = PreparingEntrance && _detail_columns.Count > 0 && _surface_transaction == null;
            bool discoverNow = _discovery_pending && !entranceBuildUrgent && !parallelPending && !portalPending && !waitingForMouth && !(surfaceDemand&&localMapPending);
            if(discoverNow && discovery_progress.TryGetValue("awaiting_region",out var waitingRegion))
            {
                var key=waitingRegion.AsVector2I();
                if(localDiscoveryOwners.Contains(key)||_jobs.Values.Any(value=>{var job=value.AsGodotDictionary();return
                    job["kind"].AsString()=="discovery-region" && job["generation"].AsInt64()==_generation &&
                    job["region"].AsVector2I()==key;}))discoverNow=false;
            }
            // A saturated interior queue must not prevent a mouth dependency
            // or the discovery that supplies its authoritative geometry.
            if(!CanAdmitNumericalJob(allowance,_ready.Count,discoverNow||parallelPending||portalPending))break;
            if (!prioritizeTraversal && !discoverNow && !parallelPending && !portalPending && !(caveInterest && !entranceBuildUrgent && _pending.Count > 0 && _bundle.Count > 0)) break;
            int pendingIndex=0;
            if(prioritizeTraversal){pendingIndex=traversalIndex;discoverNow=false;}
            else if(!discoverNow&&!parallelPending&&!portalPending)
            {pendingIndex=InteriorDispatchIndex(allowance,point);if(pendingIndex<0)break;}
            var resuming=discoverNow&&parkedDiscoveryWorker is not null;
            var work=resuming?parkedDiscoveryWorker:AcquireStreamingWorker(terrain_free_slots);
            if(resuming){parkedDiscoveryWorker=null;discovery_worker_resumes++;
                foreach(var pair in discoveryRegionsReady.ToArray())
                    if(work!.network.ImportCompletedRegion(pair.Key,pair.Value))discoveryRegionsReady.Remove(pair.Key);
            }
            if(work is null)break;
            if(discoverNow)ImportCachedRegions(work,_region);
            var result=new A();long generation=_generation;var job=new D{["work"]=work,["result"]=result,["generation"]=generation,["kind"]=discoverNow?"discovery":"mesh"};Func<D> execute;
            if(discoverNow)
            {
                _discovery_pending=false;var region=_region;
                // Amortize thread-pool dispatch overhead while keeping individual
                // steps small enough to release old interests promptly.
                var regionsInFlight=new HashSet<Vector2I>(localDiscoveryOwners);
                foreach(var value in _jobs.Values)
                {
                    var active=value.AsGodotDictionary();
                    if(active["kind"].AsString()=="discovery-region" && active["generation"].AsInt64()==generation)
                        regionsInFlight.Add(active["region"].AsVector2I());
                }
                execute=()=>work.DiscoverStep(region,16,25,regionsInFlight);
            }
            else if(!prioritizeTraversal&&parallelEntrance!=null&&parallelEntrance.pending())
            {
                var part=parallelEntrance.take();job["kind"]="entrance-part";job["batch_id"]=part["batch_id"];job["part"]=part["part"];
                job["generation"]=part["generation"];
                var bundle=parallelEntrance.request["bundle"].AsGodotDictionary();var columns=parallelEntrance.request["columns"].AsGodotDictionary();
                var parents=parallelEntrance.ParentSnapshot;
                var owned=part["columns"].AsGodotDictionary();bool ground=part["part"].AsInt32()==0;
                execute=()=>work.BuildEntranceSurfacePart(bundle,columns,owned,ground,parents);
            }
            else if(!prioritizeTraversal&&_surface_batch!=null&&_surface_batch.pending())
            {
                var part=_surface_batch.take();job["kind"]="portal";job["batch_id"]=part["batch_id"];job["part"]=part["part"];
                var bundle=_surface_batch.request["bundle"].AsGodotDictionary();var columns=_surface_batch.request["columns"].AsGodotDictionary();var parents=_surface_batch.request["snapshot"].AsGodotDictionary()["records"].AsGodotArray();var owned=part["columns"].AsGodotDictionary();bool ground=part["part"].AsInt32()==0;
                execute=()=>work.portal(bundle,columns,parents,owned,ground);
            }
            else if(caveInterest&&_pending.Count>0&&_bundle.Count>0)
            {
                var key=_pending[pendingIndex].AsVector3I();_pending.RemoveAt(pendingIndex);var bundle=_bundle;job["key"]=key;_inflight[key]=generation;
                job["bundle_id"]=Get(bundle,CaveCompiledFields.BundleId,-1L);
                if(host is ChunkTerrain oceanOwner)job["ocean_revision"]=oceanOwner.CaveOceanRevision;
                if(meshCache.TryGet(Get(bundle,CaveCompiledFields.BundleId,-1L).AsInt64(),key,out var cachedProduct))
                {_inflight.Remove(key);_ready.Add(cachedProduct);_idle.Add(work);continue;}
                if(caveCompute is not null)
                {
                    var priority=RankCell(key,point);
                    work.ComputePriority=priority.Tier*1_000_000+(int)Math.Clamp(priority.Distance,0,999999);
                    StartAsynchronousCell(job,bundle,key);allowance--;continue;
                }
                execute=()=>work.use_bundle(bundle)?work.build_cell(key):new D{["key"]=key,["arrays"]=new A(),["valid"]=false};
            }
            else{_idle.Add(work);break;}
            StartJob(job,execute);allowance--;
        }
        ScheduleLocationQuery(auxiliaryWorkerLimit);
        // Spare cave lanes can prepare other canonical halo regions while
        // the leased discovery worker advances its current region. Results
        // are imported only after that worker yields; no network is mutated
        // concurrently and the coordinator retains its original ordering.
        allowance=Math.Min(allowance,Math.Max(0,(int)terrain_free_slots-job_count()));
        bool discoveryRunning=_jobs.Values.Any(value=>value.AsGodotDictionary()["kind"].AsString()=="discovery");
        // DiscoverStep yields its coordinator between slices. Keep warming
        // the highest priority immutable regions while that cursor is parked;
        // otherwise it stops after the first slice and the player outruns the
        // entrance map for the next region.
        if(allowance>0&&!checkingStartupMap&&!(surfaceDemand&&localMapPending)&&(_discovery_pending||discoveryRunning||parkedDiscoveryWorker is not null)&&Registry is not null)
        {
            int halo=Registry.Call("discovery_halo").AsInt32(),width=halo*2+1;
            var heading=flightLead.LengthSquared()>128*128?flightLead.Normalized():Vector2.Zero;
            // The discovery cursor visits the center first, not row-major.
            // A completed count cannot identify which regional keys are done.
            // Existing started/cache checks below prevent duplicate work.
            var candidates=Enumerable.Range(0,width*width)
                .Select(index=>
                {
                    var key=_region+new Vector2I(index%width-halo,index/width-halo);
                    var offset=new Vector2((key.X+.5f-_region.X)*1536f,(key.Y+.5f-_region.Y)*1536f);
                    // Warm the active region and the area the player is
                    // travelling toward before filling remote halo corners.
                    double priority=key==_region?double.NegativeInfinity:
                        key==forecastRegion?double.MinValue:
                        offset.LengthSquared()-heading.Dot(offset)*1536.0;
                    return (index,key,priority);
                })
                .OrderBy(item=>item.priority).ThenBy(item=>item.index).ToArray();
            foreach(var item in candidates)
            {
                if(allowance<=0)break;
                var key=item.key;
                if(localDiscoveryOwners.Contains(key))continue;
                // Do not immediately restart halo jobs that the entrance
                // reservation preempted above. The current/forecast regions
                // can still supply this mouth; remote halo work resumes once
                // its extraction and native publication have finished.
                if(entranceBuildUrgent&&key!=_region&&key!=forecastRegion)continue;
                D? cachedRegion=null;
                if(regionReuseEnabled&&regionProductCache.TryGet(key,out var retainedRegion))cachedRegion=retainedRegion;
                bool needsLocalMap=NeedsProvisionalMap(key);
                if(cachedRegion is not null&&!needsLocalMap)continue;
                if(!discoveryRegionsStarted.Add(key))continue;
                var work=AcquireStreamingWorker(terrain_free_slots);if(work is null){discoveryRegionsStarted.Remove(key);break;}
                var results=new A();
                StartJob(new D{["kind"]="discovery-region",["generation"]=_generation,["work"]=work,["result"]=results,["region"]=key},()=>
                {
                    var value=cachedRegion??work.network.region(key);
                    var product=new D{["region"]=key,["value"]=value};
                    // Compile a bounded center-region entrance map alongside
                    // its reusable regional product. This is an early local
                    // representation; the canonical halo remains authoritative.
                    if(needsLocalMap)
                    {
                        var local=work.BuildProvisionalMap(key,value);
                        if(!local.ContainsKey("error"))product["local_map"]=local;
                    }
                    return product;
                });
                allowance--;
            }
        }
        Mark("dispatch");
    }
    internal static bool CanAdmitNumericalJob(int allowance,int readyInteriorCount,bool independentDependency)
        =>allowance>0&&(independentDependency||readyInteriorCount<8);

    public void collect()
    {
        CollectCompletedJobs();
        PublishReadyCells(OS.GetCmdlineUserArgs().Contains("trace"));
    }
    private void CollectCompletedJobs()
    {
        CollectPreparedWorker();
        parentCollision.Collect();
        if(parentCollision.LastError.Length>0)last_error=parentCollision.LastError;
        bool trace=OS.GetCmdlineUserArgs().Contains("trace");
        ulong collectStart=Time.GetTicksUsec();
        foreach(var taskValue in _jobs.Keys.ToArray())
        {
            long task=taskValue.AsInt64();if(!TaskComplete(task))continue;JoinTask(task);
            var job=_jobs[task].AsGodotDictionary();_jobs.Remove(task);
            if(jobCancellation.Remove(task,out var cancellation))cancellation.Dispose();
            string kind=job["kind"].AsString();long generation=job["generation"].AsInt64();
            pipelineDiagnostics.Record(kind,(Time.GetTicksUsec()-Get(job,"started_usec",Time.GetTicksUsec()).AsUInt64())/1000.0,
                Get(job,"key",Vector3I.Zero).AsVector3I());
            if(kind=="discovery"&&generation==_generation)checkingStartupMap=false;
            if(kind=="membership")interestPending=false;
            if(kind=="authoritative-local"){localMapPending=false;localDiscoveryOwners.Clear();}
            var work=job["work"].As<CaveWorkload>();
            if(kind is "discovery" or "discovery-region" or "prefetch" or "authoritative-local")RetainRegionalProducts(work);
            if(kind=="mesh"&&Get(_inflight,job["key"].AsVector3I(),-1).AsInt64()==generation)_inflight.Remove(job["key"]);
            var results=job["result"].AsGodotArray();
            if(results.Count>0)pipelineDiagnostics.CompletedJob(kind,Get(job,"key",Vector3I.Zero).AsVector3I(),results[0].AsGodotDictionary());
            if(results.Count>0&&Get(results[0].AsGodotDictionary(),"cancelled",false).AsBool())
            {
                CancelledJobs++;_idle.Add(work);
                if(kind=="entrance-part"&&parallelEntrance?.id==Get(job,"batch_id",-1L).AsInt64())
                {parallelEntrance=null;parallelEntranceDisabled=true;previewPending=false;attemptedColumns=null;}
                if(kind=="prefetch"){prefetchPending=false;forecastRegion=null;}
                if(kind=="location")locationPending=false;
                if(kind=="entrance-preview"){previewPending=false;deferredEntrancePreview=null;}
                if(kind=="discovery"&&generation==_generation)_discovery_pending=true;
                if(kind=="discovery-region"&&generation==_generation)discoveryRegionsStarted.Remove(job["region"].AsVector2I());
                if(kind=="provisional-map")provisionalRegionMapsBuilding.Remove(job["region"].AsVector2I());
                continue;
            }
            if(results.Count>0&&results[0].AsGodotDictionary().ContainsKey("error"))
            {
                if(kind=="entrance-part")
                {
                    if(parallelEntrance?.id==Get(job,"batch_id",-1L).AsInt64())
                    {parallelEntrance=null;parallelEntranceDisabled=true;previewPending=false;attemptedColumns=null;}
                    _idle.Add(work);continue;
                }
                if(kind=="discovery-region")
                {
                    // The coordinator remains authoritative; a speculative
                    // worker failure falls back to its normal serial path.
                    if(generation==_generation)discoveryRegionsStarted.Remove(job["region"].AsVector2I());
                    _idle.Add(work);continue;
                }
                last_error=results[0].AsGodotDictionary()["error"].AsString();
                if(kind=="prefetch")
                {
                    if(trace)GD.Print($"CAVE_FORECAST_ERROR target={forecastRegion} error={last_error}");
                    prefetchPending=false;forecastRegion=null;
                }
                if(kind=="provisional-map")provisionalRegionMapsBuilding.Remove(job["region"].AsVector2I());
                if(kind=="location")locationPending=false;
                if(kind=="entrance-preview"){previewPending=false;deferredEntrancePreview=null;}
                if(kind=="portal"){_surface_batch=null;_surface_build_pending=false;}
                _idle.Add(work);continue;
            }
            if(kind=="prefetch"){
                prefetchPending=false;
                if(results.Count>0&&Get(results[0].AsGodotDictionary(),"discovery_pending",false).AsBool())
                {
                    // A forecast cursor can already own the target region's
                    // immutable product even while its wider halo is still
                    // incomplete. Turn that product into a bounded local map
                    // immediately so the entrance can prewarm before crossing
                    // the region boundary.
                    if(forecastRegion is {} targetRegion&&work.network is not null&&
                        work.network._regions.ContainsKey(targetRegion)&&NeedsProvisionalMap(targetRegion)&&
                        provisionalRegionMapsBuilding.Add(targetRegion))
                    {
                        var localWork=AcquireStreamingWorker(auxiliaryWorkerLimit);
                        if(localWork is not null)
                        {
                            var localResult=new A();var localProduct=work.network._regions[targetRegion].AsGodotDictionary();
                            StartJob(new D{["kind"]="provisional-map",["generation"]=_generation,["work"]=localWork,
                                ["result"]=localResult,["region"]=targetRegion},()=>new D{
                                    ["region"]=targetRegion,
                                    ["map"]=localWork.BuildProvisionalMap(targetRegion,localProduct)
                                });
                        }
                        else provisionalRegionMapsBuilding.Remove(targetRegion);
                    }
                    // Keep the incremental cursor on its owning worker. The
                    // next slice imports any regional products completed in
                    // the meantime and waits instead of regenerating them.
                    parkedForecastWorker=work;
                    if(results[0].AsGodotDictionary().TryGetValue("awaiting_region",out var waiting))
                        parkedForecastWaitingRegion=waiting.AsVector2I();
                    if(trace)GD.Print($"CAVE_FORECAST_STEP target={forecastRegion} ready={Get(results[0].AsGodotDictionary(),"regions_ready",0)} total={Get(results[0].AsGodotDictionary(),"regions_total",0)} stage={Get(results[0].AsGodotDictionary(),"region_stage","")} wait={parkedForecastWaitingRegion}");
                    continue;
                }
                if(results.Count>0 && Get(results[0].AsGodotDictionary(),"valid",false).AsBool()){
                    forecastSurface=results[0].AsGodotDictionary();
                    if(OS.GetCmdlineUserArgs().Contains("trace"))GD.Print($"CAVE_FORECAST_DONE region={forecastRegion} valid={Get(forecastSurface,"valid",false).AsBool()} map_bytes={Get(forecastSurface,"map_bytes",0L).AsInt64()} has_columns={forecastSurface.ContainsKey("columns")}");
                    if(_bundle.Count==0 && forecastRegion==_region){
                        deferredEntrancePreview=null;
                        // If no coordinator owns a cursor, the just-finished
                        // forecast can satisfy this region immediately. An
                        // active/parked coordinator keeps ownership until it
                        // finishes or is explicitly cancelled.
                        bool coordinatorActive=parkedDiscoveryWorker is not null||_jobs.Values.Any(value=>
                            value.AsGodotDictionary()["kind"].AsString()=="discovery");
                        if(coordinatorActive){_bundle=forecastSurface["map"].AsGodotDictionary();_surface_poll_usec=0;}
                        else AdoptCompletedForecast(_region);
                    }
                    attemptedColumns=null;
                }
                _idle.Add(work);continue;
            }
            if(kind=="location")
            {
                locationPending=false;
                if(generation==_generation&&results.Count>0)
                {
                    locationResultGeneration=generation;locationResultPoint=job["point"].AsVector3();
                    locationName=results[0].AsGodotDictionary()["name"].AsString();
                }
                _idle.Add(work);continue;
            }
            if(kind=="discovery-region")
            {
                if(results.Count>0)
                {
                    var product=results[0].AsGodotDictionary();
                    var productRegion=product["region"].AsVector2I();
                    if(generation==_generation)discoveryRegionsReady[productRegion]=product["value"].AsGodotDictionary();
                    if(product.TryGetValue("local_map",out var rawLocal)&&rawLocal.VariantType==Variant.Type.Dictionary)
                    {
                        var local=rawLocal.AsGodotDictionary();
                        if(local.TryGetValue("cell",out var localCell)&&localCell.AsVector2I()==productRegion&&local.ContainsKey("partial_region"))
                            StoreProvisionalRegionMap(productRegion,local);
                    }
                    else if(NeedsProvisionalMap(productRegion)&&
                        provisionalRegionMapsBuilding.Add(productRegion))
                    {
                        StartJob(new D{["kind"]="provisional-map",["generation"]=_generation,["work"]=work,
                            ["result"]=new A(),["region"]=productRegion},()=>new D{
                                ["region"]=productRegion,
                                ["map"]=work.BuildProvisionalMap(productRegion,product["value"].AsGodotDictionary())
                            });
                        continue;
                    }
                }
                _idle.Add(work);continue;
            }
            if(kind=="provisional-map")
            {
                provisionalRegionMapsBuilding.Remove(job["region"].AsVector2I());
                if(results.Count>0&&results[0].AsGodotDictionary().TryGetValue("map",out var rawMap)&&
                    rawMap.VariantType==Variant.Type.Dictionary)
                {
                    var local=rawMap.AsGodotDictionary();
                    if(local.TryGetValue("cell",out var localCell)&&localCell.AsVector2I()==job["region"].AsVector2I()&&local.ContainsKey("partial_region"))
                        StoreProvisionalRegionMap(job["region"].AsVector2I(),local);
                }
                _idle.Add(work);continue;
            }
            if(kind=="membership"){_idle.Add(work);continue;}
            if(kind=="entrance-part")
            {
                _idle.Add(work);
                if(parallelEntrance is not {} batch||batch.id!=job["batch_id"].AsInt64()||batch.generation!=generation)continue;
                if(results.Count==0||!batch.accept(batch.id,generation,job["part"].AsInt32(),results[0].AsGodotDictionary()))
                {parallelEntrance=null;parallelEntranceDisabled=true;previewPending=false;attemptedColumns=null;continue;}
                AcceptEntranceOceanSamples(results[0].AsGodotDictionary(),job);
                if(batch.complete())
                {
                    var assembled=batch.assemble();var request=batch.request;parallelEntrance=null;previewPending=false;
                    if(!Get(assembled,"valid",false).AsBool())
                    {parallelEntranceDisabled=true;attemptedColumns=null;continue;}
                    long bundleId=Get(request["bundle"].AsGodotDictionary(),CaveCompiledFields.BundleId,-1L).AsInt64();
                    var columns=request["columns"].AsGodotDictionary();
                    var sourceColumns=Get(request,"source_columns",columns).AsGodotDictionary();
                    assembled["bundle_id"]=bundleId;assembled["source_columns"]=sourceColumns;
                    assembled["material_columns"]=sourceColumns;assembled["mouth"]=request["focus"];
                    assembled["append"]=Get(request,"append",false);assembled["cache_hit"]=false;
                    if(bundleId==Get(_bundle,CaveCompiledFields.BundleId,-1L).AsInt64())generatedSurface=assembled;
                    else if(Get(request,"provisional",false).AsBool()&&provisionalRegionMaps.Values.Any(map=>Get(map,CaveCompiledFields.BundleId,-1L).AsInt64()==bundleId))
                    {
                        provisionalEntranceSurfaces[bundleId]=assembled;
                        while(provisionalEntranceSurfaces.Count>3)provisionalEntranceSurfaces.Remove(provisionalEntranceSurfaces.Keys.First());
                    }
                    attemptedColumns=null;
                    RecordEntranceCache(new D{["cache_hit"]=false,["cache_miss"]="no canonical bake signature",["cache_read_ms"]=0.0});
                }
                continue;
            }
            if(kind=="entrance-preview"){previewPending=false;deferredEntrancePreview=null;}
            if(generation!=_generation||results.Count==0){_idle.Add(work);continue;}
            var data=results[0].AsGodotDictionary();
            if(kind=="authoritative-local")
            {
                _idle.Add(work);
                var focus=job["key"].AsVector3I();
                localMapCache.Add(new Vector2I(focus.X,focus.Z),data,work.DiscoveryBytes);
                if(!CompleteRegionalBundle&&deferredRegionalPromotion is null)
                {_bundle=data;_last_plan=Vector3.Inf;_surface_poll_usec=0;attemptedColumns=null;}
                continue;
            }
            if(kind=="entrance-preview")
            {
                _idle.Add(work);
                long currentBundle=Get(_bundle,CaveCompiledFields.BundleId,-1L).AsInt64();
                if(Get(job,"bundle_id",-1L).AsInt64()!=currentBundle){attemptedColumns=null;continue;}
                AcceptEntranceOceanSamples(data,job);
                RecordEntranceCache(data);
                if(Get(data,"valid",false).AsBool()){
                    generatedSurface=data;
                    generatedSurface["columns"]=job["columns"];
                    generatedSurface["bundle_id"]=currentBundle;
                    attemptedColumns=null;
                }
                else if(Get(job,"allow_build",true).AsBool()&&_detail_columns.RecursiveEqual(job["columns"].AsGodotDictionary()))
                {
                    host!.Call("_refresh_visible_chunks",Teleport?host.Get("_teleport_destination").AsVector3():Vector3.Inf);
                }
                continue;
            }
            if(kind=="discovery"&&!data.ContainsKey("error")&&Get(data,"discovery_pending",false).AsBool())
            {
                // An incomplete graph can resume only on this exact worker.
                // Keep it out of the shared pool until it completes, fails,
                // or the player moves to another discovery region.
                if (data.TryGetValue("local_bundle",out var local))
                {
                    // Legacy discovery previews carry incomplete influence
                    // membership. They must never displace an authoritative
                    // local field already feeding live meshes and collision.
                    if(!_bundle.ContainsKey("authoritative_local"))
                    {deferredEntrancePreview=null;_bundle=local.AsGodotDictionary();_surface_poll_usec=0;}
                    data.Remove("local_bundle");
                }
                parkedDiscoveryWorker=work;discovery_progress=data;_discovery_pending=true;continue;
            }
            _idle.Add(work);
            if(kind=="discovery")
            {if(data.ContainsKey("error")){last_error=data["error"].AsString();continue;}discovery_progress=new D{["complete"]=true};
                // Extra regional products are useful only while this
                // coordinator can still import them. Once its canonical
                // bundle is complete they must not compete with its entrance.
                foreach(var running in jobCancellation)
                    if(_jobs.TryGetValue(running.Key,out var value))
                    {
                        var extra=value.AsGodotDictionary();
                        if(extra["kind"].AsString()=="discovery-region"&&extra["generation"].AsInt64()==generation)
                            running.Value.Cancel();
                    }
                discoveryRegionsReady.Clear();
                // The completed discovery owns its own cache provenance.
                // Never copy a previous provisional or neighbouring scope.
                discoveryCache.Add(_region,data,work.DiscoveryBytes);
                if(_bundle.ContainsKey("authoritative_local")&&HasLocalEntranceWork)deferredRegionalPromotion=data;
                else PromoteRegionalBundle(data);
            }
            else if(kind=="portal")
            {
                if(_surface_batch==null||job["batch_id"].AsInt64()!=_surface_batch.id)continue;
                bool accepted=_surface_batch.accept(job["batch_id"].AsInt64(),generation,job["part"].AsInt32(),data);
                if(accepted)AcceptEntranceOceanSamples(data,job);
                if(_surface_batch.failure.Length>0){last_error=surface_status=_surface_batch.failure;_surface_batch=null;_surface_build_pending=false;continue;}
                if(_surface_batch.complete())
                {
                    var assembled=_surface_batch.assemble();var request=_surface_batch.request;_surface_batch=null;_surface_build_pending=false;
                    if(Get(assembled,"valid",false).AsBool())
                    {
                        stagedBorderPreparation?.Clear();stagedBorderPreparation=null;
                        _surface_staging=new D{["request"]=request,["data"]=assembled,["remaining"]=assembled["cells"].AsGodotArray().Duplicate(),["nodes"]=new A()};
                    }
                    else surface_status=Get(assembled,"reason","Portal extraction failed").AsString();
                }
            }
            else
            {
                if(kind=="mesh"&&Get(data,"valid",false).AsBool())
                {
                    pipelineDiagnostics.CompletedCell(data["key"].AsVector3I(),data,
                        (Time.GetTicksUsec()-Get(job,"started_usec",Time.GetTicksUsec()).AsUInt64())/1000.0);
                    meshCache.Add(Get(job,"bundle_id",-1L).AsInt64(),data["key"].AsVector3I(),data,Get(data,"payload_bytes",0L).AsInt64());
                }
                if(host is ChunkTerrain oceanOwner && data.TryGetValue("ocean_ground_samples",out var sampleData) &&
                    data.TryGetValue("key",out var sampleKey))
                    oceanOwner.AcceptCaveOceanSamples(sampleKey.AsVector3I(),sampleData.AsFloat32Array(),Get(job,"ocean_revision",-1L).AsInt64());
                _ready.Add(data);
            }
        }
        if(trace && Time.GetTicksUsec()-collectStart>12000)
            GD.Print($"Cave completed jobs took {(Time.GetTicksUsec()-collectStart)/1000.0:F1} ms");
    }
    private void PublishReadyCells(bool trace)
    {
        using var publication=publicationBudget.Begin(PublicationBudgetMilliseconds);
        ulong begin=publication.Started,deadline=publication.Deadline;
        if(publication.Available){ContinueCellPublication(deadline);if(Time.GetTicksUsec()<deadline)CompleteCellUpload();}
        while(cellUpload==null&&cellPublication==null&&_ready.Count>0&&publication.Available&&Time.GetTicksUsec()<deadline)
        {
            int next=NextReadyIndex();var data=_ready[next].AsGodotDictionary();_ready.RemoveAt(next);var key=data["key"].AsVector3I();
            if(!_wanted.ContainsKey(key)||_cells.ContainsKey(key)||initialUpload?.CellKeys.Contains(key)==true)continue;
            if(!data["valid"].AsBool()){last_error="Cave worker field compilation rejected";continue;}
            var arrays=data["arrays"].AsGodotArray();var features=Get(data,"features",new A()).AsGodotArray();var frontiers=Get(data,"frontiers",new D()).AsGodotDictionary();
            if(arrays.Count==0&&features.Count==0&&frontiers.Count==0)
            {
                if(host is ChunkTerrain waterOwner&&!waterOwner.PrepareCaveOceanCellMask(key))
                {_ready.Insert(0,data);break;}
                _cells[key]=default(Variant);MarkFrontierChanged(key);continue;
            }
            ulong materialStart=Time.GetTicksUsec();
            var interior=material_for(key,Get(data,"biome_ids",new A()).AsGodotArray());
            if(interior==null){last_error="Cave biome material rejected";continue;}
            pipelineDiagnostics.Record("material",(Time.GetTicksUsec()-materialStart)/1000.0,key);
            bool common=Flag("common_vertex_projection"),shadows=HostFlag("terrain_shadows");
            cellPublication=new CaveCellPublication(key,data,interior,HostFlag("terrain_collision_enabled"),shadows,
                (node,batches)=>_features.attach(node,batches,Registry,common,shadows),
                (node,water)=>_water.attach(node,water,common),
                (node,guards,material)=>_frontiers.attach(node,guards,material,shadows));
            cellUploadKey=key;cellUploadGeneration=_generation;
            ContinueCellPublication(deadline);
        }
        pipelineDiagnostics.Record("publication_frame",(Time.GetTicksUsec()-begin)/1000.0,cellUploadKey);
        if(trace && Time.GetTicksUsec()-begin>12000)
            GD.Print($"Cave mesh uploads took {(Time.GetTicksUsec()-begin)/1000.0:F1} ms");
        begin=Time.GetTicksUsec();refresh_frontiers();
        if(trace && Time.GetTicksUsec()-begin>12000)
            GD.Print($"Cave frontier refresh took {(Time.GetTicksUsec()-begin)/1000.0:F1} ms");
    }
    private void CancelCellUpload()
    {cellPublication?.Dispose();cellPublication=null;cellUpload?.Dispose();cellUpload=null;}
    private void ContinueCellPublication(ulong deadline)
    {
        if(cellPublication is null)return;
        if(cellUploadGeneration!=_generation||!_wanted.ContainsKey(cellUploadKey)||_cells.ContainsKey(cellUploadKey)||initialUpload?.CellKeys.Contains(cellUploadKey)==true)
        {CancelCellUpload();return;}
        try
        {
            while(!cellPublication.Complete&&Time.GetTicksUsec()<deadline)
            {
                string operation=cellPublication.NextOperation;ulong began=Time.GetTicksUsec();cellPublication.Step();
                pipelineDiagnostics.Record(operation,(Time.GetTicksUsec()-began)/1000.0,cellUploadKey);
            }
            if(!cellPublication.Complete)return;
            var node=cellPublication.Take();cellPublication.Dispose();cellPublication=null;
            cellUpload=new CaveCellUpload(node,parentCollision);CompleteCellUpload();
        }
        catch(Exception error){last_error="Cave staged upload failed: "+error.Message;CancelCellUpload();}
    }
    private void CompleteCellUpload()
    {
        if(cellUpload is null)return;
        if(cellUploadGeneration!=_generation||!_wanted.ContainsKey(cellUploadKey)||_cells.ContainsKey(cellUploadKey)||initialUpload?.CellKeys.Contains(cellUploadKey)==true)
        {CancelCellUpload();return;}
        if(cellUpload.Failed)
        {last_error="Cave cell collision preparation failed: "+cellUpload.Error;CancelCellUpload();return;}
        if(!cellUpload.Ready)return;
        if(host is ChunkTerrain waterOwner&&!waterOwner.PrepareCaveOceanCellMask(cellUploadKey))return;
        pipelineDiagnostics.Record("collision_queue_and_preparation",cellUpload.QueueAndPreparationMilliseconds,cellUploadKey);
        ulong attachStart=Time.GetTicksUsec();
        _cells[cellUploadKey]=cellUpload.Attach(this);
        pipelineDiagnostics.Record("collision_attach",(Time.GetTicksUsec()-attachStart)/1000.0,cellUploadKey);cellUpload.Dispose();cellUpload=null;MarkFrontierChanged(cellUploadKey);
    }
    private static Variant Get(D data,Vector3I key,Variant fallback)=>data.ContainsKey(key)?data[key]:fallback;
    private void MarkFrontierChanged(Vector3I key){changedFrontierCells.Add(key);frontierDirty=true;}
    public void refresh_frontiers()
    {
        if(!_frontiers_dirty)return;
        ulong began=Time.GetTicksUsec();
        bool collision=HostFlag("terrain_collision_enabled");
        bool render=host is not ChunkTerrain {authority_only:true}&&DisplayServer.GetName()!="headless";
        if(!frontierFullRefresh&&changedFrontierCells.Count>0)_frontiers.SynchronizeChanged(_cells,changedFrontierCells,collision,render);
        else _frontiers.Synchronize(_cells,collision,render);
        changedFrontierCells.Clear();frontierDirty=false;frontierFullRefresh=false;
        pipelineDiagnostics.Record("frontier_update",(Time.GetTicksUsec()-began)/1000.0);
    }
    private ulong lastInteriorTrim;
    private void TrimInterior(Vector3 point,Vector3 protectedPoint)
    {
        double radius=Number("preload_radius_metres")+64;
        foreach(var raw in _cells.Keys.ToArray())
        {
            var key=raw.AsVector3I();if(_surface_owned.ContainsKey(key))continue;
            var lo=(Vector3)key*64;var hi=lo+Vector3.One*64;
            if(point.DistanceTo(point.Clamp(lo,hi))<=radius||
                protectedPoint.DistanceTo(protectedPoint.Clamp(lo,hi))<=radius)continue;
            var node=_cells[key].As<MeshInstance3D>();
            if(Valid(node)){node!.Visible=false;node.GetNode<StaticBody3D>("CaveCollision").CollisionLayer=0;node.QueueFree();}
            _cells.Remove(key);MarkFrontierChanged(key);
        }
        refresh_frontiers();
    }
    private D? indexedBundle;
    private readonly Dictionary<Vector3I,int> cellOrdinals=new();
    private CaveStreamingPriority.Rank RankCell(Vector3I key,Vector3 focus)=>
        CaveStreamingPriority.For(key,focus,_protected_point,motion.Velocity);
    private int NextReadyIndex()
    {
        if(_ready.Count<2||!_surface_interest.IsFinite())return 0;
        int best=0;var rank=RankCell(_ready[0].AsGodotDictionary()["key"].AsVector3I(),_surface_interest);
        for(int i=1;i<_ready.Count;i++)
        {
            var candidate=RankCell(_ready[i].AsGodotDictionary()["key"].AsVector3I(),_surface_interest);
            if(candidate.CompareTo(rank)<0){best=i;rank=candidate;}
        }
        return best;
    }
    public void plan(Vector3 point,Vector3 protected_point)
    {
        _last_plan=point;var ranked=new List<(Vector3I Key,double Distance,int Ordinal)>();
        var keys=Get(_bundle,"cells",new A()).AsGodotArray();
        if(!ReferenceEquals(indexedBundle,_bundle)||cellOrdinals.Count!=keys.Count)
        {
            cellOrdinals.Clear();int ordinal=0;
            foreach(var raw in keys)cellOrdinals.TryAdd(raw.AsVector3I(),ordinal++);
            indexedBundle=_bundle;
        }
        double radius=Number("preload_radius_metres");
        var lead=motion.Velocity.LengthSquared()>1?motion.Velocity.Normalized()*Math.Clamp(motion.Velocity.Length()*1.5f,32,384):Vector3.Zero;
        var predicted=point+lead;
        var first=CaveStreamingPriority.CellAt((point-Vector3.One*(float)radius).Min(predicted-Vector3.One*64));
        var last=CaveStreamingPriority.CellAt((point+Vector3.One*(float)radius).Max(predicted+Vector3.One*64));
        for(int z=first.Z;z<=last.Z;z++)for(int y=first.Y;y<=last.Y;y++)for(int x=first.X;x<=last.X;x++)
        {
            var key=new Vector3I(x,y,z);
            if(!cellOrdinals.TryGetValue(key,out int ordinal))continue;
            var origin=(Vector3)key*64;
            double distance=point.DistanceTo(point.Clamp(origin,origin+Vector3.One*64));
            // A sparse compiled cave index prevents empty surrounding rock
            // from entering the queue. The lead also includes vertical travel.
            if(distance<=radius||CaveStreamingPriority.DistanceSquared(key,predicted)<=64*64)ranked.Add((key,distance,ordinal));
        }
        ranked.Sort((a,b)=>
        {
            int priority=RankCell(a.Key,point).CompareTo(RankCell(b.Key,point));
            if(priority!=0)return priority;
            bool first=initialUpload?.PriorityNeighbors.Contains(a.Key)==true;
            bool second=initialUpload?.PriorityNeighbors.Contains(b.Key)==true;
            if(first!=second)return first?-1:1;
            return a.Distance!=b.Distance?a.Distance.CompareTo(b.Distance):a.Ordinal.CompareTo(b.Ordinal);
        });_wanted.Clear();foreach(var record in ranked.Take((int)Number("resident_cell_limit")))_wanted[record.Key]=true;
        _pending.Clear();refill_pending();
        foreach(var pair in jobCancellation)
        {
            if(pair.Value.IsCancellationRequested||!_jobs.TryGetValue(pair.Key,out var raw))continue;
            var job=raw.AsGodotDictionary();if(job["kind"].AsString()!="mesh")continue;
            var key=job["key"].AsVector3I();
            if(!_wanted.ContainsKey(key)&&CaveStreamingPriority.DistanceSquared(key,point)>128*128&&
                CaveStreamingPriority.DistanceSquared(key,protected_point)>128*128)pair.Value.Cancel();
        }
        foreach(var value in _cells.Keys.ToArray())
        {
            var key=value.AsVector3I();if(_wanted.ContainsKey(key)||_surface_owned.ContainsKey(key))continue;var origin=(Vector3)key*64;if(protected_point.DistanceTo(protected_point.Clamp(origin,origin+Vector3.One*64))<=96)continue;
            var node=_cells[key].As<MeshInstance3D>();if(Valid(node)){node!.Visible=false;node.GetNode<StaticBody3D>("CaveCollision").CollisionLayer=0;node.QueueFree();}_cells.Remove(key);MarkFrontierChanged(key);
        }
        refresh_frontiers();
    }
    private void ReprioritizePending(Vector3 point)
    {
        if(_pending.Count<2)return;
        var ordered=_pending.Select(value=>value.AsVector3I()).Distinct()
            .OrderBy(key=>RankCell(key,point)).ToArray();
        _pending.Clear();foreach(var key in ordered)_pending.Add(key);
    }
    public void refill_pending()
    {
        var queued=new HashSet<Vector3I>(_pending.Select(value=>value.AsVector3I()));
        var completed=new HashSet<Vector3I>();foreach(var value in _ready)completed.Add(value.AsGodotDictionary()["key"].AsVector3I());
        if(cellUpload!=null||cellPublication!=null)completed.Add(cellUploadKey);
        foreach(var value in _wanted.Keys){if(_pending.Count>=Number("pending_job_limit"))break;var key=value.AsVector3I();if(initialUpload?.CellKeys.Contains(key)==true)continue;if(!_cells.ContainsKey(key)&&!_inflight.ContainsKey(key)&&!completed.Contains(key)&&queued.Add(key))_pending.Add(key);}
    }
    public bool position_ready()=>position_ready(Vector3.Inf);
    public bool position_ready(Vector3 point)
    {
        if(point.IsFinite())
        {
            if(!underground_interest(point))
            {
                if(host is not ChunkTerrain terrain||configuration is null||!Flag("enabled"))return true;
                bool known=_region==Region(point)&&LocalInfluenceReady(point)&&
                    _bundle.TryGetValue(CaveCompiledFields.BundleId,out var stamp)&&stamp.AsInt64()==interestBundleId;
                if(known)return true;
                // Unknown membership permits surface scheduling, but cannot
                // certify an actor buried below terrain. Otherwise authority
                // admission can finish before the first cave cell exists.
                double ground=terrain._sampler._sample_normal_height(point.X,point.Z);
                return double.IsFinite(ground)&&point.Y>=ground-.75;
            }
            if(_region!=Region(point)||!_last_plan.IsFinite()||_last_plan.DistanceTo(point)>=16)return false;
        }
        if(_bundle.Count==0||_bundle.ContainsKey("local_only")||point.IsFinite()&&!LocalInfluenceReady(point)||!point.IsFinite()&&(!CompleteRegionalBundle||_discovery_pending))return false;
        foreach(var key in _wanted.Keys)if(!_cells.ContainsKey(key))return false;
        return true;
    }
    public bool traversal_ready(Vector3 point)
    {
        if(Flag("seal_stream_frontiers")){if(!_traversal.ready(point,_cells,_wanted))return false;}else if(!_cells.ContainsKey(new Vector3I((int)Math.Floor(point.X/64.0),(int)Math.Floor(point.Y/64.0),(int)Math.Floor(point.Z/64.0))))return false;
        foreach(var value in Get(_bundle,"entrances",new A()).AsGodotArray()){var entrance=value.AsGodotDictionary();if(!entrance_needed(entrance,point))continue;var columns=MouthColumns(entrance);if(!columns.ContainsKey(new Vector2I(Mathf.FloorToInt(point.X/64),Mathf.FloorToInt(point.Z/64))))continue;if(_surface_transaction==null||!_surface_transaction.committed)return false;foreach(var column in columns.Keys)if(!_surface_columns.ContainsKey(column))return false;}return true;
    }
    public bool entrance_needed(D entrance,Vector3 point)
    {
        var mouth = entrance["point"].AsVector3();
        if(configuration==null || !point.IsFinite() || !mouth.IsFinite())return false;
        double radius = Number("preload_radius_metres");
        // Surface rings follow horizontal position even far underground. Their
        // openings must use the same interest rule: a deep cavern can expose
        // an exit above the camera, and climbing must not reveal a solid lid
        // while a portal is queued. The existing bounded column budget and
        // rim-coverage transaction still govern publication.
        return new Vector2(point.X-mouth.X,point.Z-mouth.Z).LengthSquared()<=radius*radius*9;

    }
    public bool defer_surface_plan(Vector3 point)
    {if(configuration==null||!Flag("retain_deep_surface_cut")||_bundle.Count==0||!point.IsFinite()||!Valid(host)||!DeepUndergroundInterest(point))return false;return _surfacePolicy.can_defer(point,sampledGround,true,false)&&PreparationColumns(point).Count==0;}
    public ShaderMaterial? material_for(Vector3I key)=>material_for(key,new A());
    public ShaderMaterial? material_for(Vector3I key,A biome_ids)
    {
        var region=new Vector2I((int)Math.Floor(key.X/24.0),(int)Math.Floor(key.Z/24.0));int style=0;var pools=new A();double hiveRegion=1;
        foreach(var value in Get(_bundle,"regions",new A()).AsGodotArray()){var data=value.AsGodotDictionary();if(data["id"].AsVector2I()!=region)continue;style=Get(data,"render_style",Get(data,"geology",0)).AsInt32();pools=Get(data,"pools",new A()).AsGodotArray();hiveRegion=Get(data,"hive_region",1.0).AsDouble();break;}
        Variant cacheKey=biome_ids.Count==0?Variant.From(region):Variant.From(region.ToString()+"/"+biome_ids.ToString());if(_materials.ContainsKey(cacheKey))return _materials[cacheKey].As<ShaderMaterial>();if(_materials.Count>=16)_materials.Remove(_materials.Keys.First());
        bool trace=OS.GetCmdlineUserArgs().Contains("trace");
        ulong materialPhase=Time.GetTicksUsec();
        var material=style==7||defaultMaterialTemplate==null
            ? new ShaderMaterial()
            : (ShaderMaterial)defaultMaterialTemplate.Duplicate();
        if(style==7)
        {
            bool variation=true;double strength=.7;var snapshot=Valid(host)?host!.Get("_settings_snapshot").AsGodotObject():null;
            if(snapshot!=null){var alien=snapshot.Get("alien_infected").AsGodotObject();variation=alien.Get("nerve_material_variation").AsBool();strength=alien.Get("normal_strength").AsDouble();}
            material.Shader=GD.Load<Shader>("res://shaders/hive_cave.gdshader");material.SetShaderParameter("biological_colors",GD.Load<Resource>("res://materials/biological_colors_v3.tres"));material.SetShaderParameter("hive_region",hiveRegion);material.SetShaderParameter("alien_tissue_variation_enabled",variation);material.SetShaderParameter("normal_strength",strength);
        }
        else
        {
            if(material.Shader==null)material.Shader=GD.Load<Shader>("res://shaders/default_cave_rock.gdshader");
            if(trace&&Time.GetTicksUsec()-materialPhase>12000)GD.Print($"Cave shader assignment took {(Time.GetTicksUsec()-materialPhase)/1000.0:F1} ms");
            materialPhase=Time.GetTicksUsec();
            _palette.bind(material,style,pools,configuration==null||Flag("specialize_insect_palette"));
        }
        if(trace&&Time.GetTicksUsec()-materialPhase>12000)GD.Print($"Cave base material took {(Time.GetTicksUsec()-materialPhase)/1000.0:F1} ms, style={style}");
        materialPhase=Time.GetTicksUsec();
        var context=new D{["pools"]=pools,["geology"]=style};if(biome_ids.Count>0){var adapted=_biomeMaterials.shader(material.Shader,biome_ids,Registry);if(adapted==null)return null;material.Shader=adapted;_biomeMaterials.bind(material,biome_ids,Registry,context);}
        if(trace&&Time.GetTicksUsec()-materialPhase>12000)GD.Print($"Cave biome material took {(Time.GetTicksUsec()-materialPhase)/1000.0:F1} ms, biomes={biome_ids}");
        material.SetMeta("biome_context",context);bool common=configuration==null||Flag("common_vertex_projection");material.SetShaderParameter("cave_common_projection",common);material.SetMeta("cave_common_projection",common);material.SetMeta("cave_style",style);material.SetMeta("biome_ids",biome_ids);material.SetMeta("biome_registry",ObjectValue(Registry));_materials[cacheKey]=material;return material;
    }
    public void shutdown()
    {
        if(stopped)return;stopped=true;
        if(renderTimingEnabled&&IsInsideTree())
            RenderingServer.ViewportSetMeasureRenderTime(GetViewport().GetViewportRid(),false);
        renderTimingEnabled=false;
        // Cancellation drops transient holders before the native queue joins.
        // Keep their outer transactions until that join, then release only
        // owned references without restoring obsolete shared patches.
        var transactions=new HashSet<CaveSurfaceTransaction>();
        void Retain(CaveSurfaceTransaction? transaction){if(transaction is not null)transactions.Add(transaction);}
        Retain(_surface_transaction);Retain(_surface_prepared);Retain(ringRebind);Retain(initialUpload?.Transaction);
        ResetPartitionReadiness();
        mouthReservations.Clear();reservationBundle=null;
        foreach(var cancellation in jobCancellation.Values)cancellation.Cancel();
        // Join worker construction before releasing its captured settings,
        // compiled-field cache or compute owner. Unclaimed workers are owned
        // and disposed by the preparation helper.
        workerPreparation.CancelAndJoin();
        CancelCellUpload();stagedCellUpload?.Dispose();stagedCellUpload=null;
        CancelInitialUpload();
        CancelRingRebind();
        _surface_prepared?.CancelPreparation();
        parentCollision.Dispose();
        if(caveCompute is not null&&GodotObject.IsInstanceValid(caveCompute))caveCompute.Shutdown();
        discoveryCache.Clear();regionProductCache.Clear();
        provisionalRegionMaps.Clear();provisionalRegionMapsBuilding.Clear();
        provisionalEntranceSurfaces.Clear();provisionalEntranceBuilds.Clear();
        foreach(var controller in _biome_runtime_controllers)controller.AsGodotObject().Call("release");_biome_runtime_controllers.Clear();foreach(var task in _jobs.Keys)JoinTask(task.AsInt64());
        locationRequested=Vector3.Inf;locationResultPoint=Vector3.Inf;locationPending=false;locationName="";
        indexedBundle=null;cellOrdinals.Clear();
        if(parkedDiscoveryWorker is not null){_idle.Add(parkedDiscoveryWorker);parkedDiscoveryWorker=null;}
        if(parkedForecastWorker is not null){_idle.Add(parkedForecastWorker);parkedForecastWorker=null;parkedForecastWaitingRegion=null;}
        var workers=new HashSet<CaveWorkload>();
        foreach(var value in _idle)workers.Add(value.As<CaveWorkload>());
        foreach(var value in _jobs.Values)workers.Add(value.AsGodotDictionary()["work"].As<CaveWorkload>());
        foreach(var work in workers){work.CancelDiscovery();work.Dispose();}
        foreach(var cancellation in jobCancellation.Values)cancellation.Dispose();jobCancellation.Clear();
        interestField?.Dispose();interestField=null;interestBundleId=-1;interestPending=false;PendingRimColumns=new();
        compiledFields.Clear();meshCache.Clear();localMapCache.Clear();localMapPending=false;deferredRegionalPromotion=null;localDiscoveryOwners.Clear();localOwnerBundle=null;localOwners.Clear();motion.Reset();changedFrontierCells.Clear();
        _jobs.Clear();_ready.Clear();_idle.Clear();parallelEntrance=null;_surface_batch=null;_surface_request=new();_surface_build_pending=false;_surface_transaction?.reset();clear_surface_staging();_frontiers.Synchronize(_cells,false,false);
        // All native tickets have joined and committed parents were restored.
        // Remove the scene's remaining collision references explicitly.
        using(var cells=(A)_cells.Values)
            for(int i=0;i<cells.Count;i++)
            {
                using var value=cells[i];var node=value.As<Node3D>();
                if(!Valid(node))continue;
                var body=node!.GetNodeOrNull<StaticBody3D>("CaveCollision");
                if(body is null)continue;
                body.CollisionLayer=0;body.CollisionMask=0;
                foreach(var child in body.GetChildren())
                    if(child is CollisionShape3D shape){shape.Disabled=true;shape.Shape=null;}
            }
        _cells.Clear();
        foreach(var transaction in transactions)transaction.ReleaseOwnedReferences();
        _surface_transaction=null;_surface_snapshot=new();_rebuild_nodes=new();_surface_owned=new();_surface_columns=new();
        // These completed products may still hold large native packed arrays
        // or shared maps. Drop only our references; another reader may retain
        // the same immutable dictionaries and resource/configuration graph.
        generatedSurface=null;forecastSurface=null;forecastRegion=null;previewPending=false;prefetchPending=false;
        attemptedColumns=null;_bundle=new();_detail_columns=new();
        _materials.Clear();defaultMaterialTemplate=null;
        _renderer.ReleaseCachedReferences();parentCut.ReleaseCachedReferences();
        _water.ReleaseCachedReferences();_palette.ReleaseCachedReferences();_frontiers.ReleaseCachedReferences();
        _biomeMaterials.ReleaseCachedReferences();_features.ReleaseCachedReferences();
        caveCompute=null;configuration=null;host=null;
    }
    public override void _ExitTree()=>shutdown();
    // Godot Dictionary.Values already returns a fresh owning native Array.
    // Preserve that independent snapshot without copying all values through
    // another managed enumeration and native Add for every readiness retry.
    public A active_parent_nodes()=>(A)host!.Get("_active_chunks").AsGodotDictionary().Values;
    public Godot.Collections.Array<Rect2> detail_rectangles()
    {
        var result=new Godot.Collections.Array<Rect2>();
        var deferred=CurrentDeferredEntranceColumns();
        foreach(var key in _detail_columns.Keys)
        {
            var bounds=new Rect2((Vector2)key.AsVector2I()*64,Vector2.One*64);
            if(!Teleport && host is ChunkTerrain { nested_rings:true, authority_only:false })
            {
                // A prepared entrance owns its surface and collider. Do not
                // split a distant ring into fine tiles just to make a preview.
                if(_surface_transaction?.committed==true && _surface_columns.ContainsKey(key))continue;
                if((previewPending || initialUpload!=null) && attemptedColumns?.ContainsKey(key)==true)continue;
                if(deferred?.ContainsKey(key)==true)continue;
                var focus=new Vector2(_protected_point.X,_protected_point.Z);
                if(focus.DistanceSquaredTo(focus.Clamp(bounds.Position,bounds.End))>160*160)continue;
            }
            result.Add(bounds);
        }
        return result;
    }
    internal bool AwaitingLocalMap => _bundle.Count == 0 && last_error.Length == 0;
    internal bool DeferFinePreview(Vector3I key) => needs_fine_surface(key);
    public bool needs_fine_surface(Vector3I key)
    {if(key.Z!=0)return false;float span=(float)host!.Get("chunk_size").AsDouble();var bounds=new Rect2(new Vector2(key.X,key.Y)*span,Vector2.One*span);foreach(var keyValue in _detail_columns.Keys.Concat(PendingRimColumns.Keys))if(bounds.Intersects(new Rect2((Vector2)keyValue.AsVector2I()*64,Vector2.One*64)))return true;return false;}
    public void reserve_detail(D columns)
    {if(deferredEntrancePreview is {} deferred&&!deferred.Columns.RecursiveEqual(columns))deferredEntrancePreview=null;
        if(host is ChunkTerrain oceanTerrain)oceanTerrain.RequestCaveOceanMask(columns);
        if(columns.RecursiveEqual(_detail_columns))return;_detail_columns=columns.Duplicate();_rebuild_nodes=new();host!.Call("_refresh_visible_chunks",Teleport?host.Get("_teleport_destination").AsVector3():Vector3.Inf);}
    // A local preview proves only one region, never the absence of an
    // existing entrance in another region. During a discovery handoff retain
    // the old canonical cut and rebind its current parents.
    internal bool CanRetireSurface => _bundle.Count>0 && !_bundle.ContainsKey("local_only") && !_discovery_pending;
    private enum PartitionReadinessReason
    {
        Unobserved,Stopped,SolidCoverage,UnchangedParents,RingRebind,
        TeleportExistingCut,TeleportPreparedCut,TeleportClosingCut,
        DetailPreparedCut,FallbackAlreadyRequested,CanonicalPreviewRebind,
        CanonicalPreviewWait,FallbackCaptured,NoPublishedCut,CurrentParentSnapshot,
        RetiringCut,PreparedParentSnapshot,RingRebindPrepared,RingRebindWaiting,
        FallbackPreparation,FallbackParentSnapshot
    }
    private enum RingRebindResult { Unobserved,NoCommittedCut,NoncanonicalParent,PreparationRejected,Waiting,Ready }
    private PartitionReadinessReason partitionReadinessReason;
    private RingRebindResult ringRebindResult;
    private bool partitionReadinessObserved,partitionReadinessReady,partitionReadinessTrace;
    private int partitionProposedParents;
    private long partitionReadinessChecks,partitionReadinessFailures,ringRebindCancellations;
    private readonly Dictionary<string,long> ringRebindCancellationReasons=new();
    private ulong partitionDecisionUsec,partitionReasonUsec,partitionBlockedUsec,partitionTraceUsec;
    private void ResetPartitionReadiness()
    {
        partitionReadinessReason=stopped?PartitionReadinessReason.Stopped:PartitionReadinessReason.Unobserved;
        ringRebindResult=RingRebindResult.Unobserved;
        partitionReadinessObserved=false;partitionReadinessReady=false;partitionProposedParents=0;
        partitionReadinessChecks=0;partitionReadinessFailures=0;ringRebindCancellations=0;
        ringRebindCancellationReasons.Clear();
        partitionDecisionUsec=0;partitionReasonUsec=0;partitionBlockedUsec=0;partitionTraceUsec=0;
    }
    private bool RecordPartitionReadiness(bool ready,PartitionReadinessReason reason,int proposedParents)
    {
        // The ordinary path retains only bounded scalar state. Detailed native
        // container/transaction observations are made on demand or under trace.
        ulong now=Time.GetTicksUsec();
        bool changed=!partitionReadinessObserved||partitionReadinessReady!=ready||partitionReadinessReason!=reason;
        if(ready)partitionBlockedUsec=0;
        else if(!partitionReadinessObserved||partitionReadinessReady)partitionBlockedUsec=now;
        if(changed)partitionReasonUsec=now;
        partitionReadinessObserved=true;partitionReadinessReady=ready;partitionReadinessReason=reason;
        partitionProposedParents=proposedParents;partitionDecisionUsec=now;
        partitionReadinessChecks++;if(!ready)partitionReadinessFailures++;
        if(partitionReadinessTrace&&(changed||!ready&&now-partitionTraceUsec>=500000))
        {
            partitionTraceUsec=now;
            using var snapshot=PartitionReadinessDiagnostics;
            GD.Print("CAVE_PARTITION_READINESS "+Json.Stringify(snapshot));
        }
        return ready;
    }
    private static int DiagnosticArrayCount(D data,string key)=>
        data.TryGetValue(key,out var value)&&value.VariantType==Variant.Type.Array?value.AsGodotArray().Count:0;
    internal D PartitionReadinessDiagnostics
    {
        get
        {
            ulong now=Time.GetTicksUsec();
            var batch=_surface_batch;
            var cancelReasons=new D();
            foreach(var pair in ringRebindCancellationReasons)cancelReasons[pair.Key]=pair.Value;
            return new D
            {
                ["time_ms"]=now/1000.0,["observed"]=partitionReadinessObserved,
                ["ready"]=partitionReadinessObserved?Variant.From(partitionReadinessReady):default,
                ["reason"]=partitionReadinessReason.ToString(),["stopped"]=stopped,
                ["blocked"]=partitionReadinessObserved&&!partitionReadinessReady&&!stopped,
                ["blocked_ms"]=partitionBlockedUsec==0?0:(now-partitionBlockedUsec)/1000.0,
                ["reason_ms"]=partitionReasonUsec==0?0:(now-partitionReasonUsec)/1000.0,
                ["decision_age_ms"]=partitionDecisionUsec==0?0:(now-partitionDecisionUsec)/1000.0,
                ["checks"]=partitionReadinessChecks,["failed_checks"]=partitionReadinessFailures,
                ["proposed_parents"]=partitionProposedParents,["generation"]=_generation,
                ["terrain_partition_revision"]=host is ChunkTerrain terrain?terrain.partition_revision:-1L,
                ["interest"]=_surface_interest,["protected_point"]=_protected_point,["status"]=surface_status,
                ["detail_columns"]=new A(_detail_columns.Keys),["published_columns"]=new A(_surface_columns.Keys),
                ["rebuild_columns"]=new A(_rebuild_columns.Keys),["rebuild_parents"]=_rebuild_nodes.Count,
                ["preview_pending"]=previewPending,["generated_surface"]=generatedSurface is not null,
                ["attempted_columns"]=attemptedColumns is null?new A():new A(attemptedColumns.Keys),
                ["attempted_cache_only"]=attemptedCacheOnly,["deferred_preview"]=deferredEntrancePreview is not null,
                ["surface_serial"]=_surface_serial,["surface_request"]=_surface_request.Count>0,
                ["surface_build_pending"]=_surface_build_pending,["surface_staging"]=_surface_staging.Count>0,
                ["staging_remaining_cells"]=DiagnosticArrayCount(_surface_staging,"remaining"),
                ["staging_attached_cells"]=DiagnosticArrayCount(_surface_staging,"nodes"),
                ["staging_pending_cell"]=stagedCellUpload is not null,
                ["staging_pending_cell_ready"]=stagedCellUpload?.Ready??false,
                ["staging_pending_cell_failed"]=stagedCellUpload?.Failed??false,
                ["batch"]=batch is null?new D():new D
                {
                    ["id"]=batch.id,["generation"]=batch.generation,["groups"]=batch.groups.Count,
                    ["dispatched"]=batch.cursor,["received"]=batch.received.Count,["failure"]=batch.failure
                },
                ["initial_upload"]=initialUpload is not {} upload?new D():new D
                {
                    ["mouth"]=upload.Mouth,["cursor"]=upload.Cursor,["cells"]=upload.Cells.Count,
                    ["attached"]=upload.Nodes.Count,["pending_cell"]=upload.PendingNode is not null,
                    ["staging_mesh_parts"]=upload.Publication is not null,["pending_native_cells"]=upload.PendingNodes.Count,
                    ["surface_parts_uploaded"]=upload.Publication?.UploadedSurfaceParts??0,
                    ["surface_parts_total"]=upload.Publication?.TotalSurfaceParts??0,
                    ["collision_parts_uploaded"]=upload.Publication?.UploadedCollisionParts??0,
                    ["collision_parts_total"]=upload.Publication?.TotalCollisionParts??0,
                    ["material_templates"]=upload.Publication?.MaterialTemplateCount??0,
                    ["pending_cell_ready"]=upload.PendingNode?.Ready??false,
                    ["parent_transaction"]=upload.Transaction is not null
                },
                ["ring_rebind_result"]=ringRebindResult.ToString(),["ring_rebind_cancellations"]=ringRebindCancellations,
                ["ring_rebind_cancel_reasons"]=cancelReasons,
                ["ring_rebind_previous_current"]=ringRebind is not null&&ReferenceEquals(ringRebind.previous,_surface_transaction),
                ["ring_rebind"]=ringRebind?.ReadinessDiagnostics??new D(),
                ["prepared_previous_current"]=_surface_prepared is not null&&ReferenceEquals(_surface_prepared.previous,_surface_transaction),
                ["surface_prepared"]=_surface_prepared?.ReadinessDiagnostics??new D(),
                ["native"]=ParentCollisionProfile,["worker_limit"]=auxiliaryWorkerLimit,["jobs"]=JobDiagnostics()
            };
        }
    }
    // A speculative independent terrain cut must not disturb a pending
    // rebind, its native tickets, or a currently visible mouth. Compare only
    // real main-thread parent identities and ownership; no state is mutated.
    internal bool CanPublishUnrelatedParents(A nodes)
    {
        if(Teleport||stopped)return false;
        using var affected=_detail_columns.Duplicate();
        foreach(var key in _surface_columns.Keys)affected[key]=true;
        return _renderer.SameParents(active_parent_nodes(),nodes,affected);
    }

    // The ring publisher already owns a unique tile-keyed dictionary.
    // A disjoint publication need not materialize arrays of all parents or
    // convert every unchanged node into a native instance identity.
    internal bool PartitionReady(D proposed)
    {
        _close_surface_on_partition=false;
        if(!Teleport&&_surface_transaction==null)
            return RecordPartitionReadiness(true,PartitionReadinessReason.SolidCoverage,proposed.Count);
        if(!Teleport&&host is ChunkTerrain terrain)
        {
            using var affected=_detail_columns.Duplicate();
            foreach(var key in _surface_columns.Keys)affected[key]=true;
            if(_renderer.SameKeyedParents(terrain._active_chunks,proposed,affected))
                return RecordPartitionReadiness(true,PartitionReadinessReason.UnchangedParents,proposed.Count);
            // The complex path may retain its proposed parent array until a
            // hidden replacement completes. Do not dispose that borrowed view.
            return PartitionReadyCore((A)proposed.Values,false);
        }
        return PartitionReadyCore((A)proposed.Values,true);
    }
    public bool partition_ready(A nodes)=>PartitionReadyCore(nodes,true);
    private bool PartitionReadyCore(A nodes,bool checkUnchanged)
    {
        _close_surface_on_partition=false;
        // Until the first opening commits, every terrain parent still has its
        // complete visual surface and collision. Let that solid coverage publish
        // while the independent entrance upload binds to the current parents.
        // Teleports still require the destination opening to be ready.
        if(!Teleport&&_surface_transaction==null)return RecordPartitionReadiness(true,PartitionReadinessReason.SolidCoverage,nodes.Count);
        // The proposed partition contains all surviving terrain, including
        // old parents around a still-hidden entrance. Their mere presence must
        // not make an unrelated publication wait for that entrance.
        if(!Teleport&&checkUnchanged)
        {
            using var affected=_detail_columns.Duplicate();
            foreach(var key in _surface_columns.Keys)affected[key]=true;
            using var active=active_parent_nodes();
            if(_renderer.SameParents(active,nodes,affected))return RecordPartitionReadiness(true,PartitionReadinessReason.UnchangedParents,nodes.Count);
        }
        // A prepared replacement may predate current entrance interests.
        if(_surface_prepared is not null&&!PreservesRetainedSurface(_surface_prepared.columns))
        {
            clear_surface_staging();attemptedColumns=null;_rebuild_nodes=new();_rebuild_columns=new();
        }
        if(ringRebind is not null)
        {
            string? reason=Teleport?"teleport":ringRebind.previous!=_surface_transaction?"superseded cut":
                !ringRebind.columns.RecursiveEqual(_surface_columns)?"changed columns":
                !_renderer.matches(new D{["sources"]=ringRebindSources!},nodes,_surface_columns)?"different candidate parents":null;
            // Several independent terrain candidates can be examined while
            // one exact parent collider is still being prepared. Do not
            // cancel that current native ticket merely because a different
            // candidate was inspected; wait for the bounded preparation to
            // finish, then reassess the candidate against the completed cut.
            if(reason=="different candidate parents"&&RebindStillPreparing())
                return RecordPartitionReadiness(false,PartitionReadinessReason.RingRebindWaiting,nodes.Count);
            if(reason is not null)CancelRingRebindFor(reason);
            else
            {
                // A new ring request may retain these exact staged parents.
                // Reassociate only after the exhaustive current snapshot match;
                // the worker admission path never makes that assumption itself.
                ringRebindPublication=(host as ChunkTerrain)?.RingPublicationGeneration??-1;
                return RecordPartitionReadiness(ringRebind.ready_to_commit(),PartitionReadinessReason.RingRebind,nodes.Count);
            }
        }
        if(Teleport)
        {
            var destination=nearby_columns(host!.Get("_teleport_destination").AsVector3());
            if(destination.Count>0)
            {
                if(_surface_transaction!=null&&destination.RecursiveEqual(_surface_columns)&&_renderer.matches(_surface_snapshot,nodes,_surface_columns))return RecordPartitionReadiness(true,PartitionReadinessReason.TeleportExistingCut,nodes.Count);
                _rebuild_nodes=nodes;_rebuild_columns=destination;
                return RecordPartitionReadiness(_surface_prepared!=null&&_surface_prepared.ready_to_commit()&&OceanReady(destination)&&_surface_staging["request"].AsGodotDictionary()["columns"].AsGodotDictionary().RecursiveEqual(destination)&&_renderer.matches(_surface_staging["request"].AsGodotDictionary()["snapshot"].AsGodotDictionary(),nodes,destination),PartitionReadinessReason.TeleportPreparedCut,nodes.Count);
            }
            if(_surface_transaction!=null){_close_surface_on_partition=true;return RecordPartitionReadiness(true,PartitionReadinessReason.TeleportClosingCut,nodes.Count);}
        }
        // Build against the incoming terrain while it is still staged. Commit
        // its collision, surface cut and cave lining in the same publication.
        if (_bundle.Count > 0 && _detail_columns.Count > 0 && (_surface_transaction == null || !_detail_columns.RecursiveEqual(_surface_columns)))
        {
            if (_surface_prepared != null && _surface_prepared.ready_to_commit())
            {
                var prepared = _surface_staging["request"].AsGodotDictionary();
                if (_renderer.matches(prepared["snapshot"].AsGodotDictionary(),nodes,_detail_columns))
                    return RecordPartitionReadiness(OceanReady(_detail_columns),PartitionReadinessReason.DetailPreparedCut,nodes.Count);
            }
            if (_rebuild_nodes.Count > 0 && _rebuild_nodes.RecursiveEqual(nodes)) return RecordPartitionReadiness(false,PartitionReadinessReason.FallbackAlreadyRequested,nodes.Count);
            if(host is ChunkTerrain { nested_rings:true,authority_only:false }&&!Teleport&&
                (previewPending||initialUpload!=null||generatedSurface!=null||attemptedColumns is null||
                    !attemptedColumns.RecursiveEqual(_detail_columns)))
            {
                // The preview will cut whatever parent terrain is current.
                // Rebind a previously published mouth without rebuilding it.
                if(_surface_transaction!=null&&RebindRingParents(nodes))return RecordPartitionReadiness(true,PartitionReadinessReason.CanonicalPreviewRebind,nodes.Count);
                return RecordPartitionReadiness(!_renderer.TouchesAny(nodes,_detail_columns)&&_surface_transaction==null,PartitionReadinessReason.CanonicalPreviewWait,nodes.Count);
            }
            var staged = _renderer.capture(nodes,_detail_columns);
            if (staged["valid"].AsBool())
            {
                _rebuild_nodes = nodes;
                _rebuild_columns = _detail_columns.Duplicate();
                if (_surface_batch == null && !_surface_build_pending && _surface_staging.Count == 0)
                    _surface_request = new D { ["bundle"]=_bundle, ["snapshot"]=staged, ["columns"]=_rebuild_columns };
                return RecordPartitionReadiness(false,PartitionReadinessReason.FallbackCaptured,nodes.Count);
            }
            _rebuild_nodes = new();
        }
        if(_surface_transaction==null)return RecordPartitionReadiness(true,PartitionReadinessReason.NoPublishedCut,nodes.Count);
        if(_renderer.matches(_surface_snapshot,nodes,_surface_columns))return RecordPartitionReadiness(true,PartitionReadinessReason.CurrentParentSnapshot,nodes.Count);
        if((CanRetireSurface && surface_distance(_protected_point)>96 &&
            RetainedSurfaceColumns(_surface_interest).Count==0 &&
            !_surface_columns.Keys.Any(key=>_detail_columns.ContainsKey(key)))||Teleport){_close_surface_on_partition=true;return RecordPartitionReadiness(true,PartitionReadinessReason.RetiringCut,nodes.Count);}
        if(_surface_prepared?.ready_to_commit()==true)
        {
            var prepared=_surface_staging["request"].AsGodotDictionary();
            if(_renderer.matches(prepared["snapshot"].AsGodotDictionary(),nodes,prepared["columns"].AsGodotDictionary()))
                return RecordPartitionReadiness(OceanReady(prepared["columns"].AsGodotDictionary()),PartitionReadinessReason.PreparedParentSnapshot,nodes.Count);
        }
        if (host is ChunkTerrain { nested_rings: true, authority_only: false })
        {
            if(RebindRingParents(nodes))return RecordPartitionReadiness(true,PartitionReadinessReason.RingRebindPrepared,nodes.Count);
            if(ringRebind is not null||ringCutBatch is not null||ringCutAwaitingSlot)return RecordPartitionReadiness(false,PartitionReadinessReason.RingRebindWaiting,nodes.Count);
        }
        _rebuild_nodes=nodes;_rebuild_columns=_surface_columns.Duplicate();
        if(_surface_prepared==null||!_surface_prepared.ready_to_commit())return RecordPartitionReadiness(false,PartitionReadinessReason.FallbackPreparation,nodes.Count);
        var request=_surface_staging["request"].AsGodotDictionary();return RecordPartitionReadiness(_renderer.matches(request["snapshot"].AsGodotDictionary(),nodes,request["columns"].AsGodotDictionary())&&OceanReady(request["columns"].AsGodotDictionary()),PartitionReadinessReason.FallbackParentSnapshot,nodes.Count);
    }
    // The ring portal is carved on a canonical grid. Changing the LOD around
    // an existing cut only needs new parent masks and clipped parent colliders.
    private CaveSurfaceTransaction? ringRebind;
    private D? ringRebindSources;
    private long ringRebindPublication=-1;
    private CaveGroundCutBatch? ringCutBatch;
    private D? ringCutSources,ringCutColumns;
    private CaveSurfaceTransaction? ringCutPrevious;
    private bool ringCutAwaitingSlot;
    private bool RebindStillPreparing()
    {
        if(stopped||host is not ChunkTerrain terrain||Teleport||
            ringRebind is not {prepared:true,committed:false} next||
            next.NativePreparation is not {Complete:false,Cancelled:false}||
            _surface_transaction is not {committed:true} current||next.previous!=current||
            ringRebindPublication!=terrain.RingPublicationGeneration||
            !next.columns.RecursiveEqual(_surface_columns))return false;
        return next.InputsCurrent();
    }
    internal bool HasPublicationNativeDependency
    {
        get
        {
            return !stopped&&!Teleport&&_surface_transaction is {committed:true}&&
                (ringCutAwaitingSlot||parentCollision.Running==0&&RebindStillPreparing());
        }
    }
    internal bool DispatchPublicationNative(int availableWorkers)
    {
        if(availableWorkers<=0||stopped)return false;
        // A completed task still owns its ticket until collection. Recheck
        // after joining so an already-ready dependency cannot admit unrelated
        // queued work through this narrowly scoped reservation.
        parentCollision.Collect();
        if(!RebindStillPreparing())return false;
        // Preserve the bounded FIFO, including earlier protected cell uploads.
        return parentCollision.Dispatch(1);
    }
    private void CancelRingRebind()=>CancelRingRebindFor("lifecycle");
    private void CancelRingRebindFor(string reason)
    {if(ringRebind is not null){ringRebindCancellations++;ringRebindCancellationReasons[reason]=ringRebindCancellationReasons.GetValueOrDefault(reason)+1;ringRebind.Abandon();}ringRebind=null;ringRebindSources=null;ringRebindPublication=-1;
        ringCutBatch?.Dispose();ringCutBatch=null;ringCutSources=null;ringCutColumns=null;ringCutPrevious=null;ringCutAwaitingSlot=false;}
    private bool RebindRingParents(A nodes)
    {
        ringCutAwaitingSlot=false;
        ringRebindResult=RingRebindResult.NoCommittedCut;
        if (_surface_transaction is not { committed: true } current) return false;
        var parents = new A();
        var sources = new D();
        var columnBounds = CaveSurfaceRenderer.ColumnBounds(_surface_columns);
        foreach (var value in nodes)
        {
            var node = value.As<MeshInstance3D>();
            if (!_renderer.Touches(node, columnBounds)) continue;
            if (!node.Mesh.GetMeta("terrain_canonical_surface", false).AsBool())
            {ringRebindResult=RingRebindResult.NoncanonicalParent;return false;}
            TerrainGpuGrids.EnsureCpuSurface(node);
            parents.Add(node);
            sources[node.GetMeta("tile").AsVector3I().ToString()] = CaveSurfaceRenderer.ParentSource(node);
        }
        if(ringCutBatch is not null)
        {
            bool obsolete=ringCutPrevious!=current||ringCutColumns is null||
                !ringCutColumns.RecursiveEqual(_surface_columns)||ringCutSources is null;
            bool matches=!obsolete&&_renderer.matches(new D{["sources"]=ringCutSources!},nodes,_surface_columns);
            // A separate speculative publication must not cancel the active
            // worker merely by being inspected while its cut is still running.
            if(!obsolete&&!matches&&!ringCutBatch.IsCompleted)
            {ringRebindResult=RingRebindResult.Waiting;return false;}
            if(obsolete||!matches)
            {ringCutBatch.Dispose();ringCutBatch=null;ringCutSources=null;ringCutColumns=null;ringCutPrevious=null;}
        }
        if(ringCutBatch is null)
        {
            var inputs=new List<CaveGroundCutBatch.Input>();
            foreach(var raw in parents)
            {
                var node=raw.As<MeshInstance3D>();var tile=node.GetMeta("tile").AsVector3I();
                if(tile.Z>1||node.GetNodeOrNull<CollisionShape3D>("NearTerrainCollision/Heightfield") is not {} shape||shape.Shape is null)continue;
                using var inherited=current.baseline(node);
                if(inherited.Count>0&&inherited["transform"].AsTransform3D()==node.GlobalTransform)continue;
                var collision=node.Mesh.GetMeta("collision_data",new D()).AsGodotDictionary();
                var faces=Get(collision,"ground_faces",Array.Empty<Vector3>()).AsVector3Array();
                if(faces.Length>0)inputs.Add(new(tile,node.GlobalPosition,faces));
            }
            if(inputs.Count>0)
            {
                if(host is ChunkTerrain owner&&!owner.HasCaveCutWorkerSlot())
                {ringCutAwaitingSlot=true;ringRebindResult=RingRebindResult.Waiting;return false;}
                ringCutAwaitingSlot=false;
                var columns=_surface_columns.Keys.Select(key=>key.AsVector2I()).ToHashSet();
                ringCutSources=sources;ringCutColumns=_surface_columns.Duplicate();ringCutPrevious=current;
                ringCutBatch=new CaveGroundCutBatch(inputs.ToArray(),columns);
                if(OS.GetCmdlineUserArgs().Contains("trace-scheduling"))GD.Print($"CAVE_BACKGROUND_CUT started parents={inputs.Count}");
                ringRebindResult=RingRebindResult.Waiting;return false;
            }
        }
        var preparedGround=new Dictionary<Vector3I,CaveSurfaceCut.GroundCut>();
        if(ringCutBatch is not null)
        {
            if(!ringCutBatch.IsCompleted){ringRebindResult=RingRebindResult.Waiting;return false;}
            try{foreach(var output in ringCutBatch.Result())preparedGround[output.Tile]=output.Cut;}
            catch(Exception error){last_error="Background cave collision cut failed: "+error;ringCutBatch.Dispose();ringCutBatch=null;return false;}
            ringCutBatch.Dispose();ringCutBatch=null;ringCutSources=null;ringCutColumns=null;ringCutPrevious=null;
            if(OS.GetCmdlineUserArgs().Contains("trace-scheduling"))GD.Print($"CAVE_BACKGROUND_CUT ready parents={preparedGround.Count}");
        }
        var next = new CaveSurfaceTransaction
        {
            ParentCut = parentCut,
            CollisionPreparation = parentCollision,
            PreparedManagedGround = preparedGround,
            collision_enabled = current.collision_enabled,
            common_vertex_projection = current.common_vertex_projection
        };
        ringRebindResult=RingRebindResult.PreparationRejected;
        bool prepared=next.prepare(parents,current.patches,_surface_columns,new Vector2(_protected_point.X,_protected_point.Z),current);
        next.PreparedManagedGround=null;
        if (!prepared)
        {next.Abandon();return false;}
        ringRebind = next;
        ringRebindSources = sources;
        ringRebindPublication=(host as ChunkTerrain)?.RingPublicationGeneration??-1;
        bool ready=next.ready_to_commit();ringRebindResult=ready?RingRebindResult.Ready:RingRebindResult.Waiting;
        return ready;
    }
    public void partition_committed()
    {
        // Only hidden replacement/rebind validation needs the entire active
        // parent array. Ordinary disjoint publications reapply affected records.
        using var parents=ringRebind is not null||_surface_prepared is not null?active_parent_nodes():null;
        if (ringRebind != null)
        {
            if (ringRebind.previous==_surface_transaction &&
                _renderer.matches(new D{["sources"]=ringRebindSources!},parents!,ringRebind.columns) &&
                ringRebind.commit())
            {
                var superseded=_surface_transaction;
                _surface_transaction = ringRebind;
                _surface_snapshot["sources"] = ringRebindSources!;
                clear_surface_staging();
                ReleaseSupersededCut(superseded);
            }
            else ringRebind.Abandon();
            ringRebind=null;ringRebindSources=null;ringRebindPublication=-1;
        }
        if(_close_surface_on_partition){close_surface();_close_surface_on_partition=false;_rebuild_nodes=new();_rebuild_columns=new();}
        if(_surface_prepared!=null)
        {
            var request=_surface_staging["request"].AsGodotDictionary();
            bool current=_surface_prepared.previous==_surface_transaction &&
                _renderer.matches(request["snapshot"].AsGodotDictionary(),parents!,request["columns"].AsGodotDictionary());
            // A disjoint solid-ground publication may run while an entrance
            // prepared against older parents is still hidden. Object validity
            // alone does not prove those parents belong to the active cut.
            if(!current&&_surface_transaction==null&&!Teleport)
            {
                clear_surface_staging();_rebuild_nodes=new();_rebuild_columns=new();
                surface_status="solid terrain published; rebinding hidden entrance";
            }
            else if(current&&_surface_prepared.ready_to_commit()&&
                OceanReady(request["columns"].AsGodotDictionary()))
            {
                if(_surface_prepared.commit())
                {
                    adopt_surface(_surface_prepared,request["snapshot"].AsGodotDictionary(),_surface_staging["data"].AsGodotDictionary());
                    _surface_prepared=null;_surface_staging=new();
                }
                else clear_surface_staging();
                _rebuild_nodes=new();_rebuild_columns=new();
            }
        }
        if(_surface_transaction is {} activeCut)
        {
            if(host is ChunkTerrain terrain)activeCut.ApplyActiveParents(terrain._active_chunks);
            else
            {
                using var fallback=active_parent_nodes();
                foreach(var value in fallback)activeCut.apply_node(value.As<MeshInstance3D>());
            }
        }
    }
    private static void ReleaseSupersededCut(CaveSurfaceTransaction? transaction)
    {
        // A committed successor has already inherited its own record refs.
        // Do not mutate those shared values or release a running native ticket.
        if(transaction is {committed:false})transaction.Abandon();
    }
    public void apply_parent(MeshInstance3D node)=>_surface_transaction?.apply_node(node);
    public void release_parent(MeshInstance3D node)=>_surface_transaction?.release_node(node);
    public void clear_surface_staging()
    {stagedBorderPreparation?.Clear();stagedBorderPreparation=null;stagedSurfacePublication?.Dispose();stagedSurfacePublication=null;stagedSurfaceData=null;stagedCellUpload?.Dispose();stagedCellUpload=null;if(_surface_prepared is {committed:false} prepared)prepared.Abandon();foreach(var value in Get(_surface_staging,"nodes",new A()).AsGodotArray()){var node=value.As<Node>();if(Valid(node))node!.QueueFree();}_surface_staging=new();_surface_prepared=null;}
    public double surface_distance(Vector3 point)
    {double distance=double.PositiveInfinity;var p=new Vector2(point.X,point.Z);foreach(var value in _surface_columns.Keys){var origin=(Vector2)value.AsVector2I()*64;distance=Math.Min(distance,p.DistanceTo(p.Clamp(origin,origin+Vector2.One*64)));}return distance;}
    public void close_surface()
    {
        CancelRingRebind();
        var retired=_surface_transaction;retired?.reset();foreach(var key in _surface_owned.Keys){var node=_cells.ContainsKey(key)?_cells[key].As<Node>():null;if(Valid(node))node!.QueueFree();_cells.Remove(key);}
        _surface_transaction=null;retired?.Abandon();_surface_owned.Clear();_surface_columns.Clear();_surface_snapshot=new();_last_plan=Vector3.Inf;_frontiers_dirty=true;refresh_frontiers();
    }
    private D RetainedSurfaceColumns(Vector3 point)=>
        RetainedSurfaceColumns(point,_surface_columns,_surface_transaction?.committed==true);

    internal D RetainedSurfaceColumns(Vector3 point,D publishedColumns,bool committed)
    {
        var retained=new D();
        if(!committed)return retained;
        if(!CanRetireSurface)
        {
            // During a regional handoff the new bundle cannot describe an
            // old mouth. Preserve it while either actor is near its actual
            // published columns, but do not append a remote old cut to every
            // new entrance until the entire discovery halo completes.
            foreach(var raw in publishedColumns.Keys)
            {
                var center=((Vector2)raw.AsVector2I()+Vector2.One*.5f)*64;
                bool nearFocus=point.IsFinite()&&center.DistanceSquaredTo(new Vector2(point.X,point.Z))<=512f*512f;
                bool nearProtected=_protected_point.IsFinite()&&center.DistanceSquaredTo(new Vector2(_protected_point.X,_protected_point.Z))<=192f*192f;
                if(nearFocus||nearProtected)return publishedColumns.Duplicate();
            }
            return retained;
        }
        foreach(var raw in Get(_bundle,"entrances",new A()).AsGodotArray())
        {
            var mouth=raw.AsGodotDictionary();
            if(!SurfaceStreamingPolicy.RetainPublishedMouth(mouth["point"].AsVector3(),point,_protected_point))continue;
            var held=MouthColumns(mouth);
            // A locally published mouth can be a subset of its eventual
            // footprint. Preserve the portions that already exist without
            // inventing ownership of columns which have not committed yet.
            foreach(var key in held.Keys)
                if(publishedColumns.ContainsKey(key))retained[key]=true;
        }
        return retained;
    }

    private bool PreservesRetainedSurface(D proposed)
    {
        if(Teleport||_surface_transaction?.committed!=true)return true;
        return RetainedSurfaceColumns(_surface_interest).Keys.All(key=>proposed.ContainsKey(key));
    }

    public D nearby_columns(Vector3 point)=>
        ColumnsForInterest(point,_surface_columns,_surface_transaction?.committed==true,true,false);

    // The hidden worker request can start before rim support exists. It is
    // not a publication/admission proof and cannot bypass UploadInitialEntrance.
    internal D PreparationColumns(Vector3 point)=>
        ColumnsForInterest(point,_surface_columns,_surface_transaction?.committed==true,true,true);

    // Plan against an expected predecessor without changing any published
    // state or current terrain-rim demand. The result is only a cache request;
    // ordinary admission and exact source-mask checks still gate its use.
    internal D AnticipatedEntranceColumns(Vector3 point,D expectedColumns)=>
        ColumnsForInterest(point,expectedColumns,true,false,true);

    private D ColumnsForInterest(Vector3 point,D publishedColumns,bool committed,bool updateRim,bool prepareHidden)
    {
        var columns=new D();
        D? pendingRim=null;
        var origin = new Vector2(point.X,point.Z);
        bool teleport = Teleport;
        float leadSquared = flightLead.LengthSquared();
        float Score(D entrance)
        {
            var mouth = entrance["point"].AsVector3();
            var offset = new Vector2(mouth.X,mouth.Z)-origin;
            if (teleport || leadSquared<1) return offset.LengthSquared();
            float ahead = Mathf.Clamp(offset.Dot(flightLead)/leadSquared,0,1);
            return (offset-flightLead*ahead).LengthSquared() + offset.LengthSquared()*.015f;
        }
        var nearby=Get(_bundle,"entrances",new A()).AsGodotArray().Select(v=>{
            var data=v.AsGodotDictionary();return (Data:data,Distance:Score(data));
        }).ToList();
        nearby.Sort((a,b)=>
        {
            int order=a.Distance.CompareTo(b.Distance);if(order!=0)return order;
            var first=a.Data["point"].AsVector3();var second=b.Data["point"].AsVector3();
            order=first.X.CompareTo(second.X);if(order!=0)return order;
            order=first.Z.CompareTo(second.Z);return order!=0?order:first.Y.CompareTo(second.Y);
        });
        // Retain before spending the remaining bounded budget on new mouths.
        if(committed&&!teleport)
            foreach(var key in RetainedSurfaceColumns(point,publishedColumns,committed).Keys)columns[key]=true;
        bool admittedNewMouth=false;
        foreach (var item in nearby)
        {
            if (!entrance_needed(item.Data,point)) continue;
            var mouthColumns = MouthColumns(item.Data);
            if (mouthColumns.Count is 0 or >64) continue;
            var proposed=columns.Duplicate();
            foreach(var key in mouthColumns.Keys)proposed[key]=true;
            if(proposed.Count>64)continue;
            if(admittedNewMouth)
            {
                if(mouthColumns.Keys.All(columns.ContainsKey)||mouthColumns.Keys.All(publishedColumns.ContainsKey))continue;
                // While this mouth's hidden cells upload, prepare the first
                // actually missing rim. Already-covered mouths need no work
                // and must not hide a later required owner until they commit.
                // Only one missing rim is requested, and its columns never
                // enter the current visual/collision publication transaction.
                if(!teleport&&host is ChunkTerrain {nested_rings:true,authority_only:false} nextTerrain)
                {
                    if(nextTerrain.HasCaveRimCoverage(proposed))continue;
                    pendingRim??=proposed;
                }
                break;
            }
            // Discovery and prefetch can see mouths beyond currently drawn
            // terrain. Keep the published cut while waiting for rim support
            // for another mouth, without preventing ordinary terrain builds.
            if(!teleport && host is ChunkTerrain {nested_rings:true,authority_only:false} terrain &&
                (committed || new Vector2(item.Data["point"].AsVector3().X-origin.X,item.Data["point"].AsVector3().Z-origin.Y).LengthSquared()>128*128) &&
                !mouthColumns.Keys.All(key=>publishedColumns.ContainsKey(key)) &&
                !terrain.HasCaveRimCoverage(proposed))
            {
                // Start extracting the hidden portal while the fine terrain
                // rim streams. Publication still waits for that exact rim in
                // UploadInitialEntrance; delaying extraction until the rim is
                // already resident caused fast movers to reach an empty mouth.
                pendingRim??=proposed;
                if(!prepareHidden)break;
            }
            // A still-admitted published mouth may be outside the narrower
            // retention envelope. Re-adding it to this proposal is not new
            // work and must not prevent admission of the next unopened mouth.
            bool addsMouth=mouthColumns.Keys.Any(key=>!publishedColumns.ContainsKey(key));
            columns=proposed;
            // Prepare one new complete mouth at a time. Already published
            // mouths remain retained; the next poll admits the next missing
            // mouth instead of coupling unrelated new portals into one gate.
            if(addsMouth)admittedNewMouth=true;
        }
        if(updateRim)
        {
            // Ordinary rim admission accepts any visible terrain so an
            // entrance need not wait for distant detail. While approaching,
            // also keep a bounded fine-rim interest alive after publication;
            // otherwise a coarse owner immediately clears the interest before
            // the ready flight tiles can replace it.
            if(pendingRim is null&&!teleport&&flightLead.LengthSquared()>1&&columns.Count>0&&
                host is ChunkTerrain {nested_rings:true,authority_only:false} fineTerrain&&
                !fineTerrain.HasNearbyFineCaveRim(columns,point))pendingRim=columns;
            // Forecast extraction starts before the mouth enters ordinary
            // admission range. Ask terrain for its surrounding support at
            // the same time, otherwise the finished portal waits for a late
            // rim request after the player reaches the entrance.
            if(pendingRim is null && parallelEntrance is {} forecast &&
                Get(forecast.request,"provisional",false).AsBool())
                pendingRim=forecast.request["columns"].AsGodotDictionary();
            if(pendingRim is null){if(PendingRimColumns.Count>0)PendingRimColumns=new();}
            else if(!PendingRimColumns.RecursiveEqual(pendingRim))PendingRimColumns=pendingRim.Duplicate();
        }
        return columns;
    }
    private D? attemptedColumns;
    private bool attemptedCacheOnly;
    private D? generatedSurface;
    private bool previewPending;
    private sealed record DeferredEntrancePreview(D Columns,D SourceColumns,bool Append,long Generation,
        long BundleId,Vector2I Scope,string Signature);
    private DeferredEntrancePreview? deferredEntrancePreview;
    private long entranceCapacityDeferrals;

    private bool DeferredEntranceMatches(DeferredEntrancePreview deferred)
    {
        if(stopped||host is not ChunkTerrain {nested_rings:true,authority_only:false}||Teleport||
            _bundle.ContainsKey("local_only")||deferred.Generation!=_generation||
            !_bundle.TryGetValue(CaveCompiledFields.BundleId,out var stamp)||stamp.AsInt64()!=deferred.BundleId||
            !_bundle.TryGetValue("cell",out var scope)||scope.AsVector2I()!=deferred.Scope||
            Get(_bundle,"baked_signature","").AsString()!=deferred.Signature)return false;
        bool append=_surface_transaction?.committed==true&&_surface_columns.Keys.All(deferred.Columns.ContainsKey);
        if(append!=deferred.Append||deferred.SourceColumns.Count!=deferred.Columns.Count-(append?_surface_columns.Count:0))return false;
        return deferred.Columns.Keys.All(key=>deferred.SourceColumns.ContainsKey(key)==(!append||!_surface_columns.ContainsKey(key)));
    }
    private D? CurrentDeferredEntranceColumns()
    {
        if(deferredEntrancePreview is not {} deferred)return null;
        if(!DeferredEntranceMatches(deferred)||!deferred.Columns.RecursiveEqual(_detail_columns))
        {deferredEntrancePreview=null;return null;}
        return deferred.Columns;
    }
    private void DeferEntranceForCapacity(D request,bool append,bool allowBuild)
    {
        // This is preparation intent, not proof that a cached payload is valid.
        // The worker still validates its exact halo and may build canonical
        // cells instead. A rejected build takes the existing live-parent
        // fallback, which clears this marker and forces a terrain replan.
        var columns=request["columns"].AsGodotDictionary();
        var source=request["source_columns"].AsGodotDictionary();
        string signature=request["signature"].AsString();
        if(!allowBuild||signature.Length==0||request["mouths"].AsGodotArray().Count==0||
            columns.Count is 0 or >64||source.Count==0||!source.Keys.All(columns.ContainsKey)||
            !_bundle.TryGetValue(CaveCompiledFields.BundleId,out var stamp))
        {deferredEntrancePreview=null;return;}
        var next=new DeferredEntrancePreview(columns,source,append,_generation,stamp.AsInt64(),
            request["scope"].AsVector2I(),signature);
        if(!DeferredEntranceMatches(next)){deferredEntrancePreview=null;return;}
        if(deferredEntrancePreview is {} prior&&DeferredEntranceMatches(prior)&&
            prior.Columns.RecursiveEqual(columns)&&prior.SourceColumns.RecursiveEqual(source))return;
        deferredEntrancePreview=next;entranceCapacityDeferrals++;
    }
    private bool prefetchPending;
    // Forecast discovery is incremental and keeps its worker-owned cursor
    // between short jobs. This lets it reuse regional products as nearby
    // discovery jobs finish instead of rebuilding the same halo serially.
    private CaveWorkload? parkedForecastWorker;
    private Vector2I? parkedForecastWaitingRegion;
    private Vector2I? forecastRegion;
    private D? forecastSurface;
    internal bool AdoptCompletedForecast(Vector2I cell)
    {
        if(forecastSurface is null||!Get(forecastSurface,"valid",false).AsBool()||
            !forecastSurface.TryGetValue("map",out var raw)||raw.VariantType!=Variant.Type.Dictionary)return false;
        var map=raw.AsGodotDictionary();
        if(!map.TryGetValue("cell",out var region)||region.AsVector2I()!=cell||
            map.ContainsKey("local_only")||!map.ContainsKey("regions")||!map.ContainsKey("connections")||
            !map.ContainsKey("entrances")||!map.ContainsKey("cells"))return false;
        _bundle=map;_discovery_pending=false;checkingStartupMap=false;_surface_poll_usec=0;
        discoveryCache.Add(cell,map,Get(forecastSurface,"map_bytes",0L).AsInt64());
        return true;
    }
    // A flight can cross a region boundary before normal discovery finishes.
    // Build the projected landing area's entrance while the current region streams.
    private void PreloadAcrossBoundary(Vector3 point)
    {
        var lead=flightLead.Normalized()*Math.Clamp(flightLead.Length(),1152f,1400f);
        var ahead=new Vector3(point.X+lead.X,point.Y,point.Z+lead.Y);
        var region=Region(ahead);
        var start=new Vector2(point.X,point.Z);
        if(region==Region(point))return;
        StartProvisionalEntrancePreview(region,point,flightLead.Normalized());
        if(parkedForecastWorker is not null)
        {
            if(forecastRegion==region||forecastRegion==Region(point))
            {
                if(parkedForecastWaitingRegion is {} waiting&&(localDiscoveryOwners.Contains(waiting)||_jobs.Values.Any(value=>
                    {
                        var job=value.AsGodotDictionary();
                        return job["kind"].AsString()=="discovery-region"&&job["region"].AsVector2I()==waiting||
                            job["kind"].AsString()=="discovery"&&_region==waiting;
                    })))return;
                parkedForecastWaitingRegion=null;
                if(!prefetchPending&&job_count()<auxiliaryWorkerLimit)
                {
                    // The dispatched task exclusively owns this mutable
                    // worker until collection parks it again. Leaving it in
                    // the parked slot lets subsequent frames dispatch the
                    // same incremental cursor concurrently.
                    var resumed=parkedForecastWorker;parkedForecastWorker=null;
                    DispatchForecastStep(resumed,forecastRegion!.Value,start,lead);
                }
                return;
            }
            parkedForecastWorker.CancelDiscovery();_idle.Add(parkedForecastWorker);parkedForecastWorker=null;parkedForecastWaitingRegion=null;
            forecastRegion=null;
        }
        // Keep one bounded lane for the region immediately ahead even while
        // ordinary terrain owns all currently advertised slots. Its product
        // is needed to start portal extraction before a fast mover reaches
        // the boundary; the worker pool still enforces the global thread cap.
        int workerLimit=(int)host!.Get("worker_count").AsInt64();
        int forecastSlots=Math.Max((int)Math.Min(int.MaxValue,auxiliaryWorkerLimit),workerLimit>2?workerLimit-1:0);
        if(!NeedsForecastWorker(point)||job_count()>=forecastSlots)return;
        var work=AcquireStreamingWorker(forecastSlots);
        if(work==null)return;
        // Adjacent 3x3 halos overlap substantially. A forecast previously
        // rebuilt those immutable regions even when current discovery had
        // already completed them, wasting its limited head start.
        ImportCachedRegions(work,region);
        forecastRegion=region;prefetchPending=true;
        if(OS.GetCmdlineUserArgs().Contains("trace"))GD.Print($"CAVE_FORECAST_START from={_region} target={region} lead={lead.Length():F0}m jobs={job_count()} terrain_demanded={NeedsWorker}");
        // The forecast cursor covers a full halo, but its center region owns
        // the entrance the player is approaching. Build that immutable product
        // immediately on a separate cave worker so local entrance mapping does
        // not wait behind eight unrelated regional products.
        if(job_count()<Math.Max(1,host!.Get("worker_count").AsInt64()-1)&&
            !localDiscoveryOwners.Contains(region)&&discoveryRegionsStarted.Add(region))
        {
            // The forecast worker above is leased but not dispatched yet.
            // Reserve its lane while admitting a second preparation task.
            var regionalWork=AcquireStreamingWorker(Math.Max(1,host.Get("worker_count").AsInt64()-1)-1);
            if(regionalWork is not null)
            {
                D? cachedRegion=regionReuseEnabled&&regionProductCache.TryGet(region,out var retained)?retained:null;
                var regionalResult=new A();
                StartJob(new D{["kind"]="discovery-region",["generation"]=_generation,["work"]=regionalWork,
                    ["result"]=regionalResult,["region"]=region},()=>
                {
                    var value=cachedRegion??regionalWork.network.region(region);
                    var localMap=regionalWork.BuildProvisionalMap(region,value);
                    var product=new D{["region"]=region,["value"]=value};
                    if(!localMap.ContainsKey("error"))product["local_map"]=localMap;
                    return product;
                });
            }
            else discoveryRegionsStarted.Remove(region);
        }
        DispatchForecastStep(work,region,start,lead);
    }
    private void StartProvisionalEntrancePreview(Vector2I region,Vector3 point,Vector2 heading)
    {
        if(parallelEntranceDisabled||
            HasLocalEntranceWork&&_detail_columns.Count>0&&EntranceInStreamingRange(point,128)||
            !provisionalRegionMaps.TryGetValue(region,out var map)||!Get(map,"partial_region",false).AsBool()||
            !map.ContainsKey("authoritative_local")||
            !map.TryGetValue(CaveCompiledFields.BundleId,out var bundleStamp))return;
        long bundleId=bundleStamp.AsInt64();
        if(provisionalEntranceBuilds.Contains(bundleId))return;
        D? selected=null;float best=float.PositiveInfinity;
        foreach(var raw in Get(map,"entrances",new A()).AsGodotArray())
        {
            var mouth=raw.AsGodotDictionary();var position=mouth["point"].AsVector3();
            // A plan view alone is not enough at cliffs and mountain ranges:
            // an entrance several hundred metres above or below the player's
            // reachable approach is not the imminent entrance.
            if(Math.Abs(position.Y-point.Y)>320f)continue;
            var offset=new Vector2(position.X-point.X,position.Z-point.Z);float along=offset.Dot(heading);
            if(along<0||along>1800)continue;
            float across=(offset-heading*along).LengthSquared();if(across>88*88)continue;
            var mouthColumns=Get(mouth,"columns",new D()).AsGodotDictionary();
            if(mouthColumns.Count is 0 or >64)continue;
            // Select the furthest accessible mouth along the current flight
            // corridor, not merely the closest mouth. The nearest entrance
            // may be a side cave whose portal occupies the only predictive
            // lane while the player outruns the main passage farther ahead.
            // Keep cross-track error dominant enough to reject off-route
            // mouths inside the broad corridor.
            float score=across*3f-along*20f;
            if(score<best){best=score;selected=mouth;}
        }
        if(selected is null)return;
        // When the full forecast and this mouth's saved payload already exist,
        // let normal cache validation run after region adoption. A speculative
        // extraction would otherwise occupy the only entrance batch slot for
        // seconds. Uncached mouths still begin provisional work immediately.
        if(forecastSurface is {} completed && Get(completed,"valid",false).AsBool() &&
            completed.TryGetValue("map",out var forecastMapValue) &&
            forecastMapValue.VariantType==Variant.Type.Dictionary)
        {
            var forecastMap=forecastMapValue.AsGodotDictionary();
            if(PreferBakedForecast(forecastMap,region,
                ResourceLoader.Exists(CaveWorkload.EntrancePath(selected["point"].AsVector3()))))return;
        }
        // A predictive batch is disposable until publication. If it belongs
        // to the region we're leaving, it must not occupy the only entrance
        // lane while the player is about to cross the boundary. Keep any
        // already published surface intact; cancel only its hidden extraction
        // and let normal admission request it again if it remains relevant.
        if(parallelEntrance is not null)
        {
            var oldBundle=parallelEntrance.request.TryGetValue("bundle",out var oldValue)?oldValue.AsGodotDictionary():new D();
            if(Get(oldBundle,"cell",Vector2I.Zero).AsVector2I()==region)return;
            foreach(var pair in jobCancellation)
                if(_jobs.TryGetValue(pair.Key,out var raw)&&raw.AsGodotDictionary()["kind"].AsString()=="entrance-part"&&
                    Get(raw.AsGodotDictionary(),"batch_id",-1L).AsInt64()==parallelEntrance.id)
                    pair.Value.Cancel();
            parallelEntrance=null;previewPending=false;attemptedColumns=null;generatedSurface=null;
        }
        if(previewPending)return;
        var columns=selected["columns"].AsGodotDictionary().Duplicate();
        var batchRequest=new D{["columns"]=columns,["bundle"]=map,["focus"]=selected["point"],
            ["bundle_id"]=bundleId,["provisional"]=true};
        var batch=new SurfaceBatch();
        if(!batch.configure(++parallelEntranceSerial,_generation,batchRequest))return;
        // The regional map is already complete. Extract the four canonical
        // portal slices now, but hold their result hidden until that exact
        // bundle becomes active after the boundary crossing.
        provisionalEntranceBuilds.Add(bundleId);parallelEntrance=batch;previewPending=true;
        surface_status="preparing forecast entrance columns";
        if(OS.GetCmdlineUserArgs().Contains("trace"))
        {
            var selectedOffset=new Vector2(selected["point"].AsVector3().X-point.X,selected["point"].AsVector3().Z-point.Z);
            GD.Print($"CAVE_PROVISIONAL_ENTRANCE_START region={region} mouth={selected["point"]} lead={selectedOffset.Dot(heading):F0}m cross={Math.Sqrt(Math.Max(0,selectedOffset.LengthSquared()-Math.Pow(selectedOffset.Dot(heading),2))):F0}m columns={columns.Count}");
        }
    }
    internal static bool PreferBakedForecast(D map,Vector2I region,bool entranceExists)=>
        entranceExists && Get(map,"cell",new Vector2I(int.MinValue,int.MinValue)).AsVector2I()==region &&
        Get(map,"baked_signature","").AsString().Length>0;
    private void DispatchForecastStep(CaveWorkload work,Vector2I region,Vector2 start,Vector2 lead)
    {
        ImportCachedRegions(work,region);
        var inFlight=new HashSet<Vector2I>(localDiscoveryOwners);
        foreach(var value in _jobs.Values)
        {
            var job=value.AsGodotDictionary();
            if(job["kind"].AsString()=="discovery-region")inFlight.Add(job["region"].AsVector2I());
            else if(job["kind"].AsString()=="discovery")inFlight.Add(_region);
        }
        if(parkedDiscoveryWorker is not null&&discovery_progress.TryGetValue("awaiting_region",out var waiting))
            inFlight.Add(waiting.AsVector2I());
        var result=new A();
        StartJob(new D{["kind"]="prefetch",["work"]=work,["result"]=result,["generation"]=_generation},()=>{
            var map=work.ReadStartupMap(region) ?? work.DiscoverStep(region,16,25,inFlight);
            if(Get(map,"discovery_pending",false).AsBool())return map;
            if(map.ContainsKey("error")||map.ContainsKey("local_only"))
            return new D{["valid"]=false};
            D? best=null;float nearest=float.PositiveInfinity;
            foreach(var raw in map["entrances"].AsGodotArray()){
                var mouth=raw.AsGodotDictionary();var position=mouth["point"].AsVector3();
                var offset=new Vector2(position.X,position.Z)-start;
                float progress=Mathf.Clamp(offset.Dot(lead)/lead.LengthSquared(),0,1);
                float distance=(offset-lead*progress).LengthSquared()+offset.LengthSquared()*.015f;
                if(distance>=nearest || CaveWorkload.FootprintColumns(mouth,map["regions"].AsGodotArray()).Count is 0 or >64)continue;
                best=mouth;nearest=distance;
            }
            var data=new D{{"valid",true}};
            if(best!=null && !map.ContainsKey("baked_signature")){
                var columns=CaveWorkload.FootprintColumns(best,map["regions"].AsGodotArray());
                data=work.BuildEntranceSurface(map,columns);data["columns"]=columns;
            }
            data["map"]=map;
            // Estimate off the main thread, once, so adoption can retain the
            // complete graph under the existing bounded discovery cache.
            data["map_bytes"]=TerrainPayloadMemory.Estimate(map);
            return data;
        });
        prefetchPending=true;
    }

    internal bool InitialEntranceVisible(Vector2I column) =>
        _surface_snapshot.ContainsKey("initial") && _surface_columns.ContainsKey(column) &&
        _surface_transaction?.committed==true;

    private long cachedEntranceHits;
    private double cachedEntranceReadMilliseconds,cachedEntranceWorstReadMilliseconds;
    private readonly Dictionary<string,long> cachedEntranceMisses=new();
    internal D EntranceCacheProfile
    {
        get
        {
            var reasons=new D();foreach(var pair in cachedEntranceMisses)reasons[pair.Key]=pair.Value;
            var deferred=CurrentDeferredEntranceColumns();
            return new D{["hits"]=cachedEntranceHits,["misses"]=reasons,["pending"]=previewPending,
                ["waiting_for_capacity"]=deferred is not null,["waiting_columns"]=deferred?.Count??0,
                ["capacity_deferrals"]=entranceCapacityDeferrals,
                ["read_ms"]=cachedEntranceReadMilliseconds,["worst_read_ms"]=cachedEntranceWorstReadMilliseconds};
        }
    }
    internal D EntranceDiagnostics=>new()
    {
        ["regional_cache"]=new D{["regions"]=regionProductCache.Count,["bytes"]=regionProductCache.ResidentBytes,["hits"]=regionProductCache.Hits},
        ["status"]=surface_status,["jobs"]=JobDiagnostics(),["worker_limit"]=auxiliaryWorkerLimit,
        ["ready_interior_cells"]=_ready.Count,["entrance_lane_demand"]=EntranceLaneDemand,
        ["parallel_pending_parts"]=parallelEntrance is {} batch?batch.groups.Count-batch.cursor:0,
        ["cache"]=EntranceCacheProfile,["native"]=ParentCollisionProfile,
        ["partition_readiness"]=PartitionReadinessDiagnostics,
        ["published_columns"]=new A(_surface_columns.Keys),["detail_columns"]=new A(_detail_columns.Keys),
        ["preview_columns"]=attemptedColumns is null?new A():new A(attemptedColumns.Keys),
        ["waiting_preview_columns"]=CurrentDeferredEntranceColumns() is {} deferred?new A(deferred.Keys):new A(),
        ["upload"]=initialUpload is not {} upload?new D():new D
        {
            ["mouth"]=upload.Mouth,["cursor"]=upload.Cursor,["cells"]=upload.Cells.Count,
            ["attached"]=upload.Nodes.Count,["pending_cell"]=upload.PendingNode is not null,
                    ["staging_mesh_parts"]=upload.Publication is not null,["pending_native_cells"]=upload.PendingNodes.Count,
                    ["surface_parts_uploaded"]=upload.Publication?.UploadedSurfaceParts??0,
                    ["surface_parts_total"]=upload.Publication?.TotalSurfaceParts??0,
                    ["collision_parts_uploaded"]=upload.Publication?.UploadedCollisionParts??0,
                    ["collision_parts_total"]=upload.Publication?.TotalCollisionParts??0,
                    ["material_templates"]=upload.Publication?.MaterialTemplateCount??0,
            ["pending_cell_ready"]=upload.PendingNode?.Ready??false,
            ["parent_transaction"]=upload.Transaction is not null
        }
    };
    internal D EntranceCacheRequest(D columns,D sourceColumns)
    {
        var mouths=new A();
        foreach(var value in Get(_bundle,"entrances",new A()).AsGodotArray())
        {
            var mouth=value.AsGodotDictionary();var footprint=MouthColumns(mouth);
            // An appended mouth may overlap an existing opening. Reuse only
            // its missing columns while retaining the already published cells;
            // exact footprint equality would regenerate the complete union.
            if(sourceColumns.Count==0||!sourceColumns.Keys.All(footprint.ContainsKey)||
                !footprint.Keys.All(columns.ContainsKey))continue;
            mouths.Add(new D{["point"]=mouth["point"],["columns"]=mouth["columns"].AsGodotDictionary().Duplicate()});
        }
        return new D{["signature"]=Get(_bundle,"baked_signature",""),["scope"]=Get(_bundle,"cell",Vector2I.Zero),
            ["columns"]=columns.Duplicate(),["source_columns"]=sourceColumns.Duplicate(),["mouths"]=mouths,["focus"]=_surface_interest};
    }
    private void RecordEntranceCache(D result)
    {
        double duration=Get(result,"cache_read_ms",0.0).AsDouble();
        cachedEntranceReadMilliseconds+=duration;cachedEntranceWorstReadMilliseconds=Math.Max(cachedEntranceWorstReadMilliseconds,duration);
        if(Get(result,"cache_hit",false).AsBool()){cachedEntranceHits++;return;}
        string reason=Get(result,"cache_miss",Get(result,"reason","unknown")).AsString();
        cachedEntranceMisses[reason]=cachedEntranceMisses.GetValueOrDefault(reason)+1;
    }
    // Direct synchronous entry is used by numerical cache checks. Live reads
    // always run through the existing bounded entrance-preview worker below.
    internal bool TryCachedEntrance(D columns,D sourceColumns,out A cells,out Vector3 point,out D materialColumns)
    {
        var result=CaveWorkload.ReadEntranceCache(EntranceCacheRequest(columns,sourceColumns));
        bool valid=result["valid"].AsBool();result["cache_hit"]=valid;RecordEntranceCache(result);
        cells=Get(result,"cells",new A()).AsGodotArray();
        point=Get(result,"mouth",_surface_interest).AsVector3();
        materialColumns=Get(result,"material_columns",sourceColumns).AsGodotDictionary();return valid;
    }
    internal static bool PreparedEntranceMatches(D result,D columns,D sourceColumns,bool append)
    {
        if(!result["columns"].AsGodotDictionary().RecursiveEqual(columns))return false;
        return result["append"].AsBool()==append&&result["source_columns"].AsGodotDictionary().RecursiveEqual(sourceColumns);
    }

    private void PrepareEntrance(D columns,D sourceColumns,bool append,bool allowBuild,bool retainNativeLane=false)
    {
        attemptedColumns=columns.Duplicate();attemptedCacheOnly=!allowBuild;
        var request=EntranceCacheRequest(columns,sourceColumns);
        if(!allowBuild&&(request["signature"].AsString().Length==0||request["mouths"].AsGodotArray().Count==0))
        {deferredEntrancePreview=null;return;}
        // Future cache work may overlap the current hidden upload, but cannot
        // take the lane needed to prepare that upload's next native cell.
        int nativeSlots=retainNativeLane&&parentCollision.Running==0?1:0;
        if(job_count()+nativeSlots>=auxiliaryWorkerLimit)
        {DeferEntranceForCapacity(request,append,allowBuild);attemptedColumns=null;return;}
        deferredEntrancePreview=null;
        if(allowBuild&&!parallelEntranceDisabled&&columns.Count>1&&request["signature"].AsString().Length==0)
        {
            var batch=new SurfaceBatch();
            var batchRequest=new D{["columns"]=columns.Duplicate(),["source_columns"]=sourceColumns.Duplicate(),
                ["append"]=append,["bundle"]=_bundle,["focus"]=_surface_interest,["max_parts"]=8};
            if(batch.configure(++parallelEntranceSerial,_generation,batchRequest))
            {parallelEntrance=batch;previewPending=true;surface_status="preparing canonical entrance columns";return;}
        }
        var work=AcquireStreamingWorker(auxiliaryWorkerLimit-nativeSlots);
        if(work==null)return;
        var map=_bundle;var result=new A();
        StartJob(new D{["kind"]="entrance-preview",["generation"]=_generation,["work"]=work,["result"]=result,
            ["columns"]=columns.Duplicate(),["bundle_id"]=Get(map,CaveCompiledFields.BundleId,-1L),["allow_build"]=allowBuild},
            ()=>work.PrepareEntranceSurface(map,request,append,allowBuild));
        previewPending=true;
    }

    private void PrepareNextEntrance(EntranceUpload upload)
    {
        if(previewPending||generatedSurface!=null||Teleport||
            job_count()+(parentCollision.Running==0?1:0)>=auxiliaryWorkerLimit)return;
        var columns=AnticipatedEntranceColumns(_surface_interest,upload.Columns);
        if(columns.RecursiveEqual(upload.Columns)||!upload.Columns.Keys.All(columns.ContainsKey)||
            attemptedColumns?.RecursiveEqual(columns)==true)return;
        var sourceColumns=columns.Duplicate();
        foreach(var key in upload.Columns.Keys)sourceColumns.Remove(key);
        if(sourceColumns.Count==0)return;
        // The successor now extracts only its new columns. Begin that bounded
        // work while the current cut uploads, reserving the native lane needed
        // to finish and publish the current entrance first.
        PrepareEntrance(columns,sourceColumns,append:true,allowBuild:true,retainNativeLane:true);
    }

    internal bool CanDispatchInterior(int availableWorkers,Vector3I key,Vector3 focus)
    {
        if(availableWorkers<=0)return false;
        if(availableWorkers==1&&initialUpload is {Cells.Count:>0}&&
            !TraversalCell(key,focus)&&!TraversalCell(key,_protected_point))return false;
        return availableWorkers>1||TraversalCell(key,focus)||TraversalCell(key,_protected_point)||
            !NeedsFollowingEntrancePreview();
    }

    internal int InteriorDispatchIndex(int availableWorkers,Vector3 focus)
    {
        if(availableWorkers<=0||_pending.Count==0)return -1;
        if(CanDispatchInterior(availableWorkers,_pending[0].AsVector3I(),focus))return 0;
        // Queue order follows the camera. A separate protected actor can need
        // a later cell even when the ordinary head must leave the preview lane
        // available; search only the existing bounded pending queue.
        for(int index=1;index<_pending.Count;index++)
        {
            var key=_pending[index].AsVector3I();
            if(TraversalCell(key,focus)||TraversalCell(key,_protected_point))return index;
        }
        return -1;
    }

    internal int TraversalDispatchIndex(Vector3 focus,Vector3 protectedPoint)
    {
        for(int index=0;index<_pending.Count;index++)
        {
            var key=_pending[index].AsVector3I();
            if(TraversalCell(key,focus)||TraversalCell(key,protectedPoint))return index;
        }
        return -1;
    }

    private static bool TraversalCell(Vector3I key,Vector3 point)
    {
        // Keep both the interest point and the protected actor's current
        // capsule boundary supplied. This is the same two-metre per-axis
        // margin used by TraversalEnvelope, including diagonal neighbours.
        if(!point.IsFinite())return false;
        var low=(Vector3)key*64-Vector3.One*2;
        var high=(Vector3)key*64+Vector3.One*66;
        return point.X>=low.X&&point.Y>=low.Y&&point.Z>=low.Z&&
            point.X<=high.X&&point.Y<=high.Y&&point.Z<=high.Z;
    }
    internal static bool CanPreemptForEntrance(Vector3I key,Vector3 point,Vector3 protectedPoint)
        =>!TraversalCell(key,point)&&!TraversalCell(key,protectedPoint);

    internal bool NeedsFollowingEntrancePreview()
    {
        if(stopped||previewPending||initialUpload is not {} upload||generatedSurface is not {} ready||
            host is not ChunkTerrain {authority_only:false} terrain||auxiliaryWorkerLimit<3||
            terrain.upload_budget_ms<=0||Teleport||_bundle.ContainsKey("local_only")||
            !_bundle.TryGetValue(CaveCompiledFields.BundleId,out var stamp)||
            Get(ready,"bundle_id",-1L).AsInt64()!=stamp.AsInt64()||
            !Get(ready,"valid",false).AsBool()||!Get(ready,"cache_hit",false).AsBool())return false;
        var next=ready["columns"].AsGodotDictionary();
        if(next.Count<=upload.Columns.Count||next.Count>64||!upload.Columns.Keys.All(next.ContainsKey))return false;
        // A completed preview still owns the one existing result slot. Check
        // that it remains the exact next eligible cut before reserving the lane
        // that will read its successor when this upload commits.
        if(!AnticipatedEntranceColumns(_surface_interest,upload.Columns).RecursiveEqual(next))return false;
        var source=next.Duplicate();foreach(var key in upload.Columns.Keys)source.Remove(key);
        if(!PreparedEntranceMatches(ready,next,source,append:true))return false;
        var following=AnticipatedEntranceColumns(_surface_interest,next);
        if(following.Count<=next.Count||following.Count>64||!next.Keys.All(following.ContainsKey))return false;
        if(!terrain.HasCaveRimCoverage(following))return false;
        var addition=following.Duplicate();foreach(var key in next.Keys)addition.Remove(key);
        var request=EntranceCacheRequest(following,addition);
        // This reads only current immutable metadata. A blocked rim, a final
        // mouth, a stale cut, or no exact cache candidate releases the lane.
        // An actual running preview is already counted in job_count above.
        return request["signature"].AsString().Length>0&&request["mouths"].AsGodotArray().Count>0;
    }

    private void ShowInitialEntrance(D columns,bool allowBuild=true)
    {
        if(deferredEntrancePreview is {} deferred&&!deferred.Columns.RecursiveEqual(columns))deferredEntrancePreview=null;
        if(initialUpload!=null || _bundle.ContainsKey("local_only") ||
           host is not ChunkTerrain terrain || terrain.authority_only || Teleport ||
           columns.RecursiveEqual(_surface_columns) || !PreservesRetainedSurface(columns))return;
        var sourceColumns=columns;
        bool append=_surface_transaction?.committed==true &&
            _surface_columns.Keys.All(key=>columns.ContainsKey(key));
        if(append)
        {
            sourceColumns=columns.Duplicate();
            foreach(var key in _surface_columns.Keys)sourceColumns.Remove(key);
        }
        bool requireRim=terrain.nested_rings;
        var cells=new A();
        var point=_surface_interest;var materialColumns=sourceColumns;
        if(forecastSurface?.TryGetValue("columns",out var forecastColumns)==true &&
            forecastSurface["map"].AsGodotDictionary()["cell"].AsVector2I()==_bundle["cell"].AsVector2I()&&
            sourceColumns.RecursiveEqual(forecastColumns.AsGodotDictionary())){
            cells=forecastSurface["cells"].AsGodotArray();
            materialColumns=sourceColumns;
            forecastSurface=null;
        }
        if(generatedSurface!=null && columns.RecursiveEqual(generatedSurface["columns"].AsGodotDictionary())){
            if(Get(generatedSurface,"bundle_id",-1L).AsInt64()==Get(_bundle,CaveCompiledFields.BundleId,-1L).AsInt64()&&
                PreparedEntranceMatches(generatedSurface,columns,sourceColumns,append))
            {
                cells=generatedSurface["cells"].AsGodotArray();
                sourceColumns=generatedSurface["source_columns"].AsGodotDictionary();
                materialColumns=generatedSurface["material_columns"].AsGodotDictionary();
                point=generatedSurface["mouth"].AsVector3();append=generatedSurface["append"].AsBool();
            }
            else attemptedColumns=null;
            generatedSurface=null;
        }
        if(cells.Count==0 && (previewPending || attemptedColumns?.RecursiveEqual(columns)==true&&(!attemptedCacheOnly||!allowBuild)))return;
        if(cells.Count==0){
            PrepareEntrance(columns,sourceColumns,append,allowBuild);
            return;
        }
        // A completed forecast can race the ordinary preview request. Once
        // its exact cells are selected for upload, the duplicate hidden batch
        // has no publication purpose and otherwise occupies every cave lane
        // while this entrance waits for collision preparation.
        if(parallelEntrance is {} duplicate)
        {
            // Only one hidden entrance can upload at a time. Even a different
            // speculative mouth must yield its extraction lanes to the
            // selected upload's collision and terrain dependencies.
            foreach(var pair in jobCancellation)
                if(_jobs.TryGetValue(pair.Key,out var raw)&&raw.AsGodotDictionary()["kind"].AsString()=="entrance-part"&&
                    Get(raw.AsGodotDictionary(),"batch_id",-1L).AsInt64()==duplicate.id)
                    pair.Value.Cancel();
            parallelEntrance=null;previewPending=false;
        }
        attemptedColumns=columns.Duplicate();attemptedCacheOnly=!allowBuild;
        var sources=new D();
        var material=(ShaderMaterial)terrain._terrain_material.Duplicate();
        material.SetShaderParameter("chunk_size_metres",64.0);
        foreach(var raw in materialColumns.Keys)
        {
            var column=raw.AsVector2I();
            sources[column.ToString()]=new D {["origin"]=new Vector3(column.X*64,0,column.Y*64),["material"]=material};
        }
        // The worker/cache product can be shared with another immutable
        // reader. Own the outer array so materialized cells can be retired
        // independently without mutating the cached geometry.
        initialUpload=new EntranceUpload(columns,sourceColumns,sources,cells.Duplicate(),point,append){RequireRim=requireRim};
        surface_status="preparing hidden entrance mesh and collision";
        // These cells will be installed by the portal transaction. Do not
        // dispatch ordinary underground meshes for the same space meanwhile.
        for(int index=_pending.Count-1;index>=0;index--)
            if(initialUpload.CellKeys.Contains(_pending[index].AsVector3I()))_pending.RemoveAt(index);
        if(OS.GetCmdlineUserArgs().Contains("trace"))GD.Print($"Queued entrance {point} at camera {_surface_interest}, cells={cells.Count}, time_ms={Time.GetTicksMsec()}");
        if(!terrain.IsInsideTree())UploadInitialEntrance(useFrameBudget:false);
        else if(host.Get("upload_budget_ms").AsDouble()>0)
        {
            // Enqueue the first native cell before this tick fills spare lanes
            // with interior meshes. Deferring it until the next frame can
            // leave a complete entrance waiting for every new mesh job.
            UploadInitialEntrance();
        }
        if(initialUpload is {} uploading&&host.Get("upload_budget_ms").AsDouble()>0)
            PrepareNextEntrance(uploading);
    }

    private sealed record EntranceUpload(D Columns,D NewColumns,D Sources,A Cells,Vector3 Mouth,bool Append)
    {
        public HashSet<Vector3I> CellKeys {get;}=new(Cells.Select(value=>value.AsGodotDictionary()["key"].AsVector3I()));
        // The downward boundary is most visible when looking into an
        // entrance. Request its adjoining interior first, but only for
        // actual open-air frontier faces and never for cells in this upload.
        public HashSet<Vector3I> PriorityNeighbors {get;}=EntranceInteriorPriority(Cells,Mouth);
        public int Cursor { get; set; }
        public CaveSurfaceRenderer.Publication? Publication {get;set;}
        public Vector3I PublishingCell {get;set;}
        public A Nodes { get; } = new();
        public CaveSurfaceTransaction? Transaction {get;set;}
        public readonly Queue<CaveCellUpload> PendingNodes=new();
        public CaveCellUpload? PendingNode=>PendingNodes.TryPeek(out var pending)?pending:null;
        public bool RequireRim {get;init;}
        public D? Snapshot {get;set;}
        public CaveGroundCutBatch? GroundBatch {get;set;}
        public CaveSurfaceTransaction? GroundPrevious {get;set;}
        public bool GroundPrewarmAttempted {get;set;}
        public A? Products {get;set;}
        public CaveBorderPreparation Borders {get;}=new();
    }
    internal static HashSet<Vector3I> EntranceInteriorPriority(A cells,Vector3 focus)
    {
        var occupied=new HashSet<Vector3I>(cells.Select(value=>value.AsGodotDictionary()["key"].AsVector3I()));
        var result=new HashSet<Vector3I>();
        foreach(var value in cells)
        {
            var data=value.AsGodotDictionary();var key=data["key"].AsVector3I();
            var frontiers=Get(data,"frontiers",new D()).AsGodotDictionary();
            if(!frontiers.ContainsKey(2))continue;
            var low=new Vector2(key.X*64,key.Z*64);
            var position=new Vector2(focus.X,focus.Z);
            if(position.DistanceSquaredTo(position.Clamp(low,low+Vector2.One*64))>96*96)continue;
            var neighbor=key+Vector3I.Down;if(!occupied.Contains(neighbor))result.Add(neighbor);
        }
        return result;
    }
    private EntranceUpload? initialUpload;

    private void CancelInitialUpload()
    {
        deferredEntrancePreview=null;
        if(initialUpload is null)return;
        initialUpload.Borders.Clear();
        initialUpload.Publication?.Dispose();initialUpload.Publication=null;
        initialUpload.GroundBatch?.Dispose();initialUpload.GroundBatch=null;
        while(initialUpload.PendingNodes.TryDequeue(out var pending))pending.Dispose();
        initialUpload.Transaction?.Abandon();
        foreach(var item in initialUpload.Nodes)item.As<Node>().QueueFree();
        initialUpload=null;
    }

    // Capture the identical touching parent set for both early numerical work
    // and the final transaction. Never expose a cut until every live parent,
    // detached cell, native collider and ocean exclusion is validated.
    private (A Parents,D Sources) CaptureEntranceParents(EntranceUpload upload,A liveParents)
    {
        var parents=new A();
        var liveSources=new D();
        var columnBounds=CaveSurfaceRenderer.ColumnBounds(upload.Columns);
        foreach(var item in liveParents)
        {
            var parent=item.As<MeshInstance3D>();
            if(!_renderer.Touches(parent,columnBounds))continue;
            TerrainGpuGrids.EnsureCpuSurface(parent);
            parents.Add(parent);
            liveSources[parent.GetMeta("tile").AsVector3I().ToString()]=CaveSurfaceRenderer.ParentSource(parent);
        }
        return (parents,liveSources);
    }

    // Return true if a ground cut is required (started or capacity-blocked).
    private bool StartEntranceGroundCut(EntranceUpload upload,A parents,D liveSources)
    {
        var inputs=new List<CaveGroundCutBatch.Input>();
        foreach(var value in parents)
        {
            var node=value.As<MeshInstance3D>();var tile=node.GetMeta("tile").AsVector3I();
            if(tile.Z>1||node.GetNodeOrNull<CollisionShape3D>("NearTerrainCollision/Heightfield") is not {} shape||shape.Shape is null)continue;
            using var inherited=_surface_transaction?.baseline(node)??new D();
            // An inherited collider can be reused only for the same mask.
            // Appending a mouth changes the cut even if its parent has not moved.
            if(inherited.Count>0&&_surface_transaction!.columns.RecursiveEqual(upload.Columns)&&
                inherited["transform"].AsTransform3D()==node.GlobalTransform)continue;
            var data=node.Mesh.GetMeta("collision_data",new D()).AsGodotDictionary();
            var faces=Get(data,"ground_faces",Array.Empty<Vector3>()).AsVector3Array();
            if(faces.Length>0)inputs.Add(new(tile,node.GlobalPosition,faces));
        }
        if(inputs.Count==0)return false;
        if(host is ChunkTerrain owner&&!owner.HasCaveCutWorkerSlot())return true;
        upload.Snapshot=new D{["sources"]=liveSources,["initial"]=true};
        upload.GroundPrevious=_surface_transaction;
        upload.GroundBatch=new CaveGroundCutBatch(inputs.ToArray(),upload.Columns.Keys.Select(key=>key.AsVector2I()).ToHashSet());
        return true;
    }

    internal static bool CanOverlapEntranceGroundCut(long allowance,int jobs,int nativeRunning)
        =>allowance-jobs>(nativeRunning==0?1:0);

    private void PrewarmEntranceGroundCut(EntranceUpload upload)
    {
        // The old path serialized all cell collision preparation before even
        // starting the independent managed ground cut. Overlap only when a
        // real shared slot is free, leaving the next native cell its own lane.
        if(upload.GroundPrewarmAttempted||upload.GroundBatch is not null||upload.Transaction is not null||
            upload.PendingNodes.Count==0||!CanOverlapEntranceGroundCut(auxiliaryWorkerLimit,job_count(),parentCollision.Running)||
            host is not ChunkTerrain terrain||!terrain.HasCaveCutWorkerSlot()||
            upload.RequireRim&&!terrain.HasCaveRimCoverage(upload.Columns))return;
        upload.GroundPrewarmAttempted=true;
        var (parents,sources)=CaptureEntranceParents(upload,active_parent_nodes());
        StartEntranceGroundCut(upload,parents,sources);
    }

    private void UploadInitialEntrance(bool useFrameBudget=true)
    {
        if(initialUpload is not {} upload)return;
        if(!PreservesRetainedSurface(upload.Columns))
        {CancelInitialUpload();attemptedColumns=null;return;}
        using var publication=publicationBudget.Begin(EntrancePublicationBudgetMilliseconds,!useFrameBudget);
        if(!publication.Available)return;
        ulong deadline=publication.Deadline;
        surface_status="preparing hidden entrance mesh and collision";
        PrewarmEntranceGroundCut(upload);
        const int maxPendingCells=3;
        while(upload.Publication is not null||upload.PendingNodes.Count>0||upload.Cursor<upload.Cells.Count)
        {
            if(upload.PendingNode is {} pending)
            {
                if(pending.Failed){last_error="Entrance cell collision preparation failed: "+pending.Error;CancelInitialUpload();return;}
                if(pending.Ready)
                {
                    pipelineDiagnostics.Record("entrance_collision_queue_and_preparation",pending.QueueAndPreparationMilliseconds);
                    ulong attachStart=Time.GetTicksUsec();upload.Nodes.Add(pending.Attach(this));
                    pipelineDiagnostics.Record("entrance_collision_attach",(Time.GetTicksUsec()-attachStart)/1000.0);
                    upload.PendingNodes.Dequeue();pending.Dispose();
                    if(Time.GetTicksUsec()>=deadline)return;
                    continue;
                }
            }
            if(upload.Publication is null)
            {
                if(upload.Cursor>=upload.Cells.Count||upload.PendingNodes.Count>=maxPendingCells)return;
                var data=upload.Cells[upload.Cursor++].AsGodotDictionary();var key=data["key"].AsVector3I();
                ulong materialStarted=Time.GetTicksUsec();
                var interior=material_for(key,Get(data,"biome_ids",new A()).AsGodotArray());
                pipelineDiagnostics.Record("entrance_interior_material",(Time.GetTicksUsec()-materialStarted)/1000.0,key);
                if(interior is null){last_error="Entrance material was unavailable";CancelInitialUpload();return;}
                try
                {
                    upload.PublishingCell=key;
                    upload.Publication=_renderer.BeginPublication(data,upload.Sources,interior,interior.GetMeta("cave_style",0).AsInt32(),
                        HostFlag("terrain_shadows"),Flag("specialize_insect_palette"));
                }
                catch(Exception error){last_error="Entrance publication failed: "+error;CancelInitialUpload();return;}
                if(Time.GetTicksUsec()>=deadline)return;
            }
            try
            {
                string operation=upload.Publication.NextOperation;ulong stepBegan=Time.GetTicksUsec();upload.Publication.Step();
                pipelineDiagnostics.Record(operation,(Time.GetTicksUsec()-stepBegan)/1000.0,upload.PublishingCell);
                if(upload.Publication.Complete)
                {
                    var result=upload.Publication.TakeResult();upload.Publication.Dispose();upload.Publication=null;
                    // The transaction needs cell identity, not copies of
                    // geometry already owned by native render/physics RIDs.
                    upload.Cells[upload.Cursor-1]=new D{["key"]=upload.PublishingCell,["valid"]=true};
                    if(result["node"].AsGodotObject() is MeshInstance3D node)
                    {
                        upload.PendingNodes.Enqueue(new CaveCellUpload(node,parentCollision));
                        if(host is ChunkTerrain borderTerrain&&borderTerrain.CanPrewarmCaveBorders)
                            upload.Borders.Prepare(node,upload.Columns,Get(result,"border_arrays",new D()).AsGodotDictionary());
                    }
                }
            }
            catch(Exception error){last_error="Entrance publication failed: "+error;CancelInitialUpload();return;}
            if(Time.GetTicksUsec()>=deadline)return;
        }

        // All nodes above remain hidden, with collision disabled. They may be
        // built before the surrounding terrain, but the actual cut and its
        // collision cannot be prepared or committed until that rim exists.
        if(upload.RequireRim&&host is ChunkTerrain rimTerrain&&!rimTerrain.HasCaveRimCoverage(upload.Columns))
        {surface_status="awaiting terrain rim for prepared entrance";return;}

        // Recheck after the multi-frame upload: the camera may have moved
        // and the previous surrounding preview may no longer be displayed.
        if(_surface_transaction?.committed==true && host is ChunkTerrain {nested_rings:true} terrain &&
            !terrain.HasCaveRimCoverage(upload.Columns))
        {
            CancelInitialUpload();
            attemptedColumns=null;
            return;
        }

        var liveParents=active_parent_nodes();
        if(upload.GroundBatch is not null && (upload.GroundPrevious!=_surface_transaction||upload.Snapshot is null||
            !_renderer.matches(upload.Snapshot,liveParents,upload.Columns)))
        {upload.GroundBatch.Dispose();upload.GroundBatch=null;upload.Snapshot=null;upload.GroundPrevious=null;}
        if(upload.Transaction is not null &&
            (upload.Transaction.previous!=_surface_transaction ||
             !_renderer.matches(upload.Snapshot!,liveParents,upload.Columns)))
        {
            // The entrance meshes remain hidden and reusable. Only the stale
            // parent cut is discarded while its immutable native query finishes.
            upload.Transaction.Abandon();upload.Transaction=null;
        }
        if(upload.Transaction is null)
        {
            var patches=new A(upload.Nodes);
            var products=new A(upload.Cells);
            if(upload.Append)
            {
                if(_surface_transaction?.committed!=true ||
                    !_surface_columns.Keys.All(key=>upload.Columns.ContainsKey(key) && !upload.NewColumns.ContainsKey(key)) ||
                    _surface_columns.Count+upload.NewColumns.Count!=upload.Columns.Count)
                {
                    CancelInitialUpload();attemptedColumns=null;return;
                }
                foreach(var patch in _surface_transaction.patches)patches.Add(patch);
                foreach(var key in _surface_owned.Keys)products.Add(new D{["key"]=key});
            }
            var (parents,liveSources)=CaptureEntranceParents(upload,liveParents);
            if(upload.GroundBatch is null&&StartEntranceGroundCut(upload,parents,liveSources))return;
            var preparedGround=new Dictionary<Vector3I,CaveSurfaceCut.GroundCut>();
            if(upload.GroundBatch is not null)
            {
                if(!upload.GroundBatch.IsCompleted)return;
                try{foreach(var output in upload.GroundBatch.Result())preparedGround[output.Tile]=output.Cut;}
                catch(Exception error){last_error="Background entrance collision cut failed: "+error;CancelInitialUpload();return;}
                upload.GroundBatch.Dispose();upload.GroundBatch=null;upload.GroundPrevious=null;
            }
            var pending=new CaveSurfaceTransaction
            {
                ParentCut=parentCut,CollisionPreparation=parentCollision,
                PreparedManagedGround=preparedGround,
                collision_enabled=HostFlag("terrain_collision_enabled"),
                common_vertex_projection=Flag("common_vertex_projection")
            };
            bool prepared=pending.prepare(parents,patches,upload.Columns,new Vector2(upload.Mouth.X,upload.Mouth.Z),_surface_transaction);
            pending.PreparedManagedGround=null;
            if(!prepared)
            {pending.Abandon();CancelInitialUpload();return;}
            upload.Transaction=pending;upload.Snapshot=new D{["sources"]=liveSources,["initial"]=true};upload.Products=products;
        }
        var transaction=upload.Transaction;
        if(!transaction.ready_to_commit()){surface_status="awaiting entrance parent collision";return;}
        bool tracePublication=OS.GetCmdlineUserArgs().Contains("trace");
        ulong phase=Time.GetTicksUsec();
        void MarkPublication(string name)
        {
            ulong now=Time.GetTicksUsec();double ms=(now-phase)/1000.0;
            pipelineDiagnostics.Record("entrance_"+name,ms);
            if(tracePublication&&ms>12)GD.Print($"Entrance publication {name} took {ms:F1} ms");
            phase=now;
        }
        if(host is ChunkTerrain oceanOwner&&!oceanOwner.PrepareCaveOceanMask(upload.Columns))
        {MarkPublication("ocean_mask_wait");surface_status="preparing entrance ocean exclusions";return;}
        MarkPublication("ocean_mask");
        if(!transaction.commit())
        {
            CancelInitialUpload();
            return;
        }
        MarkPublication("atomic_commit");
        initialUpload=null;
        clear_surface_staging();
        _surface_batch=null;
        _surface_build_pending=false;
        _surface_request=new();
        _rebuild_nodes=new();
        _rebuild_columns=new();
        MarkPublication("staging_cleanup");
        adopt_surface(transaction,upload.Snapshot!,new D{["cells"]=upload.Products!,["columns"]=upload.Columns});
        MarkPublication("cell_ownership_and_frontiers");
        if(host is ChunkTerrain borderOwner)upload.Borders.TransferTo(borderOwner,transaction);
        else upload.Borders.Clear();
        MarkPublication("border_transfer");
        if(OS.GetCmdlineUserArgs().Contains("trace"))GD.Print($"Published entrance {upload.Mouth} at camera {_surface_interest}, time_ms={Time.GetTicksMsec()}");
    }

    private long lastFlightEntranceCheck;
    public void service_surface(Vector3 point)
    {
        _surface_interest=point;
        if(_bundle.ContainsKey("local_only")||
            _bundle.ContainsKey("partial_region")&&!_bundle.ContainsKey("authoritative_local"))return;
        long now=(long)Time.GetTicksUsec();
        // An underground camera can be moving toward the surface exit of its
        // current cave. Do not suppress the only directional terrain-mouth
        // prewarm in that case; the previous above-ground gate was the reason
        // such exits waited until the player crossed the opening.
        if(!Teleport && _bundle.Count>0 && flightLead.LengthSquared()>100*100 &&
            now-lastFlightEntranceCheck>=100000)
        {
            lastFlightEntranceCheck=now;
            var heading=flightLead.Normalized();
            D? next=null;
            float best=float.PositiveInfinity;
            // Prefer the already completed forecast for this exact active
            // bundle. Choosing another nearby mouth first starts a second
            // extraction and delays the ready entrance's upload.
            if(generatedSurface is {} ready &&
                Get(ready,"bundle_id",-1L).AsInt64()==Get(_bundle,CaveCompiledFields.BundleId,-2L).AsInt64())
            {
                var preparedMouth=Get(ready,"mouth",point).AsVector3();
                var preparedOffset=new Vector2(preparedMouth.X-point.X,preparedMouth.Z-point.Z);
                float along=preparedOffset.Dot(heading);
                if(along>=0&&along<=1800&&(preparedOffset-heading*along).LengthSquared()<=88*88)
                {next=ready["columns"].AsGodotDictionary();best=float.NegativeInfinity;}
            }
            foreach(var raw in _bundle["entrances"].AsGodotArray())
            {
                var entry=raw.AsGodotDictionary();
                var mouth=entry["point"].AsVector3();
                // Do not spend the forward lane on a mouth far above or
                // below the player just because it overlaps in plan view.
                // Match the accessibility filter used for regional forecasts.
                if(Math.Abs(mouth.Y-point.Y)>320f)continue;
                var offset=new Vector2(mouth.X-point.X,mouth.Z-point.Z);
                float along=offset.Dot(heading);
                // Entrance membership normally uses a compact radial range.
                // A fast directional flight needs more lead than that radius:
                // building and committing the cut can take several seconds.
                // The forward corridor and lateral bound keep this prewarm
                // specific to the mouth the player is actually approaching.
                // A portal mesh may need several seconds even when its
                // canonical regional map is already resident. At 105 m/s a
                // 700 m horizon expires while its four extraction slices are
                // still running, so start the hidden transaction farther
                // down the actual flight corridor. The lateral bound and
                // nearest-mouth score keep this from warming unrelated caves.
                if(along<0 || along>1800)continue;
                float across=(offset-heading*along).LengthSquared();
                if(across>88*88)continue;
                var columns=MouthColumns(entry);
                if(columns.Count==0 || columns.Keys.All(key=>_surface_columns.ContainsKey(key)))continue;
                float score=across+along*along*.035f;
                if(score>=best)continue;
                next=columns;
                best=score;
            }
            if(next!=null)
            {
                var incoming=next.Duplicate();
                // The regular poll retains mouths that are still ahead. Keep
                // those same cuts when appending a preview so the two paths
                // cannot replace each other's entrances on alternating polls.
                var retained = nearby_columns(point);
                foreach (var key in _surface_columns.Keys)
                    if (retained.ContainsKey(key)) incoming[key] = true;
                if(OS.GetCmdlineUserArgs().Contains("trace")&&
                    (attemptedColumns is null||!attemptedColumns.RecursiveEqual(incoming)))
                    GD.Print($"CAVE_FORWARD_PREWARM position={point} distance={Math.Sqrt(Math.Max(0,best)):F0}m underground={wasUnderground} region={_region} partial={_bundle.ContainsKey("partial_region")} columns={incoming.Count}");
                if(incoming.Count<=64)ShowInitialEntrance(incoming,allowBuild:true);
            }
        }
        bool committedInitialUpload=false;
        if(initialUpload!=null)
        {
            if(Teleport)CancelInitialUpload();
            else
            {
                if(host!.Get("upload_budget_ms").AsDouble()<=0)return;
                var previous=_surface_transaction;
                UploadInitialEntrance();
                if(initialUpload is {} uploading){PrepareNextEntrance(uploading);return;}
                if(ReferenceEquals(previous,_surface_transaction)||_surface_transaction?.committed!=true)return;
                // The completed native transaction has just released its
                // existing lane. Admit one next mouth before interior mesh
                // dispatch refills that lane, without another polling delay.
                committedInitialUpload=true;
            }
        }
        if(_surface_staging.Count>0)
        {
            using var publication=publicationBudget.Begin(PublicationBudgetMilliseconds);
            if(!publication.Available)return;
            ulong deadline=publication.Deadline;
            var request=_surface_staging["request"].AsGodotDictionary();var snapshot=request["snapshot"].AsGodotDictionary();var columns=request["columns"].AsGodotDictionary();var desired=_rebuild_nodes.Count>0?_rebuild_nodes:active_parent_nodes();
            if(!PreservesRetainedSurface(columns))
            {clear_surface_staging();attemptedColumns=null;_rebuild_nodes=new();_rebuild_columns=new();return;}
            if(!_renderer.matches(snapshot,desired,columns)){clear_surface_staging();surface_status="surface parents changed; retaining old entrance";return;}
            if(stagedCellUpload is {} pending)
            {
                if(pending.Failed){last_error="Entrance cell collision preparation failed: "+pending.Error;clear_surface_staging();return;}
                if(!pending.Ready||host!.Get("upload_budget_ms").AsDouble()<=0)return;
                _surface_staging["nodes"].AsGodotArray().Add(pending.Attach(this));pending.Dispose();stagedCellUpload=null;
            }
            var remaining=_surface_staging["remaining"].AsGodotArray();
            if(stagedSurfacePublication is not null||remaining.Count>0)
            {
                try
                {
                    if(stagedSurfacePublication is null)
                    {
                        stagedSurfaceData=remaining[0].AsGodotDictionary();remaining.RemoveAt(0);
                        var interior=material_for(stagedSurfaceData["key"].AsVector3I(),Get(stagedSurfaceData,"biome_ids",new A()).AsGodotArray());
                        if(interior is null){clear_surface_staging();surface_status="Cave biome material rejected";return;}
                        stagedSurfacePublication=_renderer.BeginPublication(stagedSurfaceData,snapshot["sources"].AsGodotDictionary(),interior,
                            interior.GetMeta("cave_style",0).AsInt32(),HostFlag("terrain_shadows"),Flag("specialize_insect_palette"));
                    }
                    while(!stagedSurfacePublication.Complete&&Time.GetTicksUsec()<deadline)
                    {
                        string operation=stagedSurfacePublication.NextOperation;ulong stepBegan=Time.GetTicksUsec();stagedSurfacePublication.Step();
                        pipelineDiagnostics.Record(operation,(Time.GetTicksUsec()-stepBegan)/1000.0,stagedSurfaceData!["key"].AsVector3I());
                    }
                    if(!stagedSurfacePublication.Complete)return;
                    var built=stagedSurfacePublication.TakeResult();stagedSurfacePublication.Dispose();stagedSurfacePublication=null;
                    if(built["node"].AsGodotObject() is MeshInstance3D node)
                    {
                        stagedCellUpload=new CaveCellUpload(node,parentCollision);
                        if(host is ChunkTerrain borderTerrain&&borderTerrain.CanPrewarmCaveBorders)
                            (stagedBorderPreparation??=new()).Prepare(node,columns,Get(built,"border_arrays",new D()).AsGodotDictionary());
                        if(stagedCellUpload.Ready){_surface_staging["nodes"].AsGodotArray().Add(stagedCellUpload.Attach(this));stagedCellUpload.Dispose();stagedCellUpload=null;}
                    }
                    _renderer.release_uploaded_data(stagedSurfaceData!);stagedSurfaceData=null;
                }
                catch(Exception error){last_error=surface_status="Entrance staging failed: "+error;clear_surface_staging();}
                return;
            }
            if(_surface_prepared==null)
            {
                var transaction=new CaveSurfaceTransaction{ParentCut=parentCut,CollisionPreparation=parentCollision,collision_enabled=HostFlag("terrain_collision_enabled"),common_vertex_projection=Flag("common_vertex_projection")};var nodes=new A();
                foreach(var value in snapshot["sources"].AsGodotDictionary().Values)nodes.Add(value.AsGodotDictionary()["node"]);
                if(!transaction.prepare(nodes,_surface_staging["nodes"].AsGodotArray(),columns,new Vector2(point.X,point.Z),_surface_transaction,_surface_staging["data"].AsGodotDictionary()["ground"].AsGodotDictionary())){transaction.Abandon();clear_surface_staging();surface_status="surface commit preparation rejected";return;}
                _surface_prepared=transaction;
            }
            if(_rebuild_nodes.Count==0&&!Teleport&&_surface_prepared.ready_to_commit())
            {
                if(host is ChunkTerrain oceanOwner&&!oceanOwner.PrepareCaveOceanMask(columns))
                {surface_status="preparing entrance ocean exclusions";return;}
                if(_surface_prepared.commit())
                {
                    adopt_surface(_surface_prepared,snapshot,_surface_staging["data"].AsGodotDictionary());
                    _surface_prepared=null;_surface_staging=new();
                }
                else clear_surface_staging();
            }return;
        }
        if (_detail_columns.Count>0 && _bundle.Count>0) ShowInitialEntrance(_detail_columns);
        if(_bundle.Count==0||_surface_build_pending||_surface_request.Count>0||
            !committedInitialUpload&&_surface_poll_usec>0&&now-_surface_poll_usec<250000)return;
        _surface_poll_usec=now;var wantedColumns=PreparationColumns(point);if(_rebuild_nodes.Count>0)wantedColumns=_rebuild_columns.Duplicate();
        if(wantedColumns.Count==0)
        {
            if(_surface_transaction!=null&&_rebuild_nodes.Count==0)
            {
                if(Teleport||!CanRetireSurface){surface_status="active retained entrance";return;}
                if(surface_distance(_protected_point)<=96||RetainedSurfaceColumns(point).Count>0){surface_status="active retained entrance";return;}close_surface();
            }
            attemptedColumns=null;reserve_detail(new D());surface_status=PendingRimColumns.Count>0?"awaiting terrain rim for nearby entrance":"no nearby admitted entrance";return;
        }
        ShowInitialEntrance(wantedColumns);
        reserve_detail(wantedColumns);
        // Canonical previews already contain both the opening and its collision.
        // Only extract from the live parents when that path cannot build the cut.
        if(initialUpload!=null||previewPending)return;
        // A full worker pool defers the canonical preview; it is not a failed
        // preview. Do not start a redundant parent-dependent extraction while
        // that preferred job is merely waiting for a free lane.
        if(host is ChunkTerrain { nested_rings:true,authority_only:false }&&!Teleport&&
            (attemptedColumns is null||!attemptedColumns.RecursiveEqual(wantedColumns)))return;
        var parents=_rebuild_nodes.Count>0?_rebuild_nodes:active_parent_nodes();
        if(_surface_transaction!=null&&wantedColumns.RecursiveEqual(_surface_columns)&&_renderer.matches(_surface_snapshot,parents,wantedColumns)){surface_status="active";_rebuild_nodes=new();return;}
        var capture=_renderer.capture(parents,wantedColumns);if(!capture["valid"].AsBool()){surface_status=capture["reason"].AsString();return;}
        _surface_request=new D{["bundle"]=_bundle,["snapshot"]=capture,["columns"]=wantedColumns};surface_status="building complete hidden entrance";
    }
    private bool OceanReady(D columns)=>host is not ChunkTerrain terrain||terrain.PrepareCaveOceanMask(columns);

    public void adopt_surface(CaveSurfaceTransaction transaction,D snapshot,D data)
    {

        var retained=new D();foreach(var value in transaction.patches){var node=value.As<MeshInstance3D>();retained[node.GetMeta("cave_cell")]=node;}
        foreach(var key in _surface_owned.Keys){var old=_cells.ContainsKey(key)?_cells[key].As<Node>():null;if(Valid(old)&&!retained.Values.Contains(ObjectValue(old))){if(old is MeshInstance3D mesh){mesh.Visible=false;var body=mesh.GetNodeOrNull<StaticBody3D>("CaveCollision");if(body!=null)body.CollisionLayer=0;}old!.QueueFree();}if(!retained.ContainsKey(key))_cells.Remove(key);}
        _surface_owned.Clear();
        foreach(var value in data["cells"].AsGodotArray())
        {
            var result=value.AsGodotDictionary();var key=result["key"].AsVector3I();var node=retained.ContainsKey(key)?retained[key].As<MeshInstance3D>():null;var old=_cells.ContainsKey(key)?_cells[key].As<MeshInstance3D>():null;
            if(Valid(old)&&old!=node){old!.Visible=false;old.GetNode<StaticBody3D>("CaveCollision").CollisionLayer=0;old.QueueFree();}_cells[key]=ObjectValue(node);_surface_owned[key]=true;
        }
        var superseded=_surface_transaction;
        _surface_transaction=transaction;
        if(!ReferenceEquals(superseded,transaction))ReleaseSupersededCut(superseded);
        _surface_columns=data["columns"].AsGodotDictionary().Duplicate();_surface_snapshot=snapshot;_last_plan=Vector3.Inf;surface_status="active";_frontiers_dirty=true;refresh_frontiers();
        if(transaction.committed&&ReferenceEquals(transaction,_surface_prepared)&&stagedBorderPreparation is {} borders)
        {
            stagedBorderPreparation=null;
            if(host is ChunkTerrain terrain)borders.TransferTo(terrain,transaction);
            else borders.Clear();
        }
    }
    public A surface_materials()
    {
        var result=new A();if(_surface_transaction==null)return result;foreach(var value in _surface_transaction.materials())result.Add(value);
        foreach(var value in _surface_transaction.patches){var node=value.As<MeshInstance3D>();if(Valid(node))for(int i=0;i<node.Mesh.GetSurfaceCount();i++)result.Add(node.Mesh.SurfaceGetMaterial(i));}return result;
    }
    private Vector3 locationRequested=Vector3.Inf,locationResultPoint=Vector3.Inf;
    private long locationResultGeneration=-1;
    private bool locationPending;
    private string locationName="";
    public string CaveNameAt(Vector3 point)
    {
        if(_bundle.Count==0||!_bundle.ContainsKey("regions")||Registry is null)return "";
        if(locationResultGeneration==_generation&&locationResultPoint.DistanceSquaredTo(point)<=16)
            return locationName;
        locationRequested=point;
        return locationResultGeneration==_generation&&locationResultPoint.DistanceSquaredTo(point)<=64?locationName:"";
    }
    private void ScheduleLocationQuery(long allowance)
    {
        if(locationPending||!locationRequested.IsFinite()||_bundle.Count==0||job_count()>=allowance||
            _discovery_pending||PreparingEntrance||_pending.Count>0||_idle.Count==0)return;
        var point=locationRequested;locationRequested=Vector3.Inf;
        var bundle=_bundle;var work=AcquireStreamingWorker(allowance);if(work is null)return;
        var result=new A();long generation=_generation;
        StartJob(new D{["kind"]="location",["generation"]=generation,["work"]=work,["result"]=result,["point"]=point},
            ()=>new D{["name"]=work.location_name(bundle,point)});
        locationPending=true;
    }
    public D debug_graph()
    {
        var report=CaveGraphDiagnostics.Build(Get(_bundle,"regions",new A()).AsGodotArray(),Get(_bundle,"connections",new A()).AsGodotArray());
        report["format_version"]=2;report["algorithm_revision"]=CaveTraversalPlan.AlgorithmRevision;
        report["world_seed"]=host?.Get("world_seed")??default;
        report["player_position"]=_surface_interest;report["velocity"]=motion.Velocity;
        report["backend"]=caveCompute?.GetDiagnostics()??new D{["actual_backend"]="cpu",["fallback_reason"]="headless or authority"};
        report["pipeline"]=pipelineDiagnostics.Snapshot();report["mesh_cache"]=meshCache.Diagnostics();
        report["discovery_cache"]=new D{["bytes"]=discoveryCache.ResidentBytes,["hits"]=discoveryCache.Hits,["misses"]=discoveryCache.Misses,
            ["regional_bytes"]=regionProductCache.ResidentBytes,["local_bytes"]=localMapCache.ResidentBytes,["compiled_entries"]=compiledFields.Count,
            ["compiled_hits"]=compiledFields.Hits,["compiled_builds"]=compiledFields.Compiles};
        var settingsReport=new D();
        if(configuration is not null)
            foreach(string setting in new[]{"enabled","maximum_depth_metres","minimum_world_y","use_absolute_world_floor","regional_activity",
                "main_route_width_metres","main_route_height_metres","maximum_route_grade","formation_density","visible_radius_metres",
                "preload_radius_metres","resident_cell_limit","pending_job_limit","cave_generation_backend","cave_gpu_in_flight",
                "cave_gpu_queue_limit","cave_upload_budget_ms","cave_upload_triangles_per_step"})settingsReport[setting]=configuration.Get(setting);
        report["cave_settings"]=settingsReport;
        if(host is ChunkTerrain terrain)report["terrain_settings"]=new D{["generation_backend"]=terrain.ring_settings.generation_backend,
            ["gpu_render_grids"]=terrain.ring_settings.gpu_render_grids,["worker_count"]=terrain.worker_count,
            ["upload_budget_ms"]=terrain.upload_budget_ms};
        var geometry=new A();
        foreach(var value in _cells)
        {
            var node=value.Value.As<MeshInstance3D>();if(!Valid(node))continue;
            int vertices=0,indices=0;if(node!.Mesh is ArrayMesh mesh)for(int i=0;i<mesh.GetSurfaceCount();i++)
            {vertices+=mesh.SurfaceGetArrayLen(i);indices+=mesh.SurfaceGetArrayIndexLen(i);}
            geometry.Add(new D{["cell"]=value.Key,["vertices"]=vertices,["triangles"]=(indices>0?indices:vertices)/3,
                ["surfaces"]=node.Mesh?.GetSurfaceCount()??0,["entrance_owned"]=_surface_owned.ContainsKey(value.Key),["visible"]=node.Visible});
        }
        report["geometry"]=geometry;report["terrain_cave_owned_columns"]=_surface_columns;
        var frontierFaces=new A();
        foreach(var pair in _cells)
        {
            var node=pair.Value.As<Node>();
            if(!Valid(node))continue;
            var root=node!.GetNodeOrNull<Node3D>("CaveFrontiers");if(root==null)continue;
            foreach(var child in root.GetChildren())
            {
                var body=child.GetNodeOrNull<StaticBody3D>("FrontierCollision");
                if(body!=null&&body.CollisionLayer!=0)frontierFaces.Add(new D{["cell"]=pair.Key,["face"]=child.GetMeta("face")});
            }
        }
        report["streaming"]=new D{["region"]=_region,["discovery_pending"]=_discovery_pending,["discovery_progress"]=discovery_progress.Duplicate(true),
            ["resident_cells"]=new A(_cells.Keys),["wanted_cells"]=new A(_wanted.Keys),["pending_cells"]=_pending.Duplicate(),["all_bundle_cells"]=Get(_bundle,"cells",new A()),
            ["active_collision_frontiers"]=frontierFaces,["surface_status"]=surface_status,["last_error"]=last_error,
            ["entrance_cache"]=EntranceCacheProfile,
            ["worker_preparation"]=new D{["pending"]=workerPreparation.HasPending,
                ["running"]=workerPreparation.RunningCount,["failed"]=workerPreparationFailed,["last"]=workerPreparation.LastProfile},
            ["partition_readiness"]=PartitionReadinessDiagnostics,
            ["underground_state"]=UndergroundState,["cancelled_jobs"]=CancelledJobs,["worker_limit"]=auxiliaryWorkerLimit,
            ["jobs"]=JobDiagnostics(),["native_collision"]=new D{["completed_shapes"]=parentCollision.Completed,
                ["worker_ms"]=parentCollision.NativeMilliseconds,["active"]=parentCollision.NativeActive}};
        var priorities=new A();
        if(_surface_interest.IsFinite())foreach(var value in _pending)
        {
            var key=value.AsVector3I();var rank=RankCell(key,_surface_interest);
            priorities.Add(new D{["cell"]=key,["tier"]=rank.Tier,["distance_score"]=rank.Distance});
        }
        report["generation_priorities"]=priorities;
        if(host is ChunkTerrain boundary)report["boundary_ownership"]=new D{["overlap"]=boundary.HasCavePreviewOverlap,
            ["uncovered_segments"]=boundary.UncoveredCaveBorderSegments,["rim"]=boundary.CaveRimDiagnostics(_surface_columns)};
        return report;
    }
    public bool debug_export_graph()
    {
        using var file=Godot.FileAccess.Open("user://cave_debug_graph.json",Godot.FileAccess.ModeFlags.Write);
        if(file==null)return false;
        file.StoreString(Json.Stringify(debug_graph(),"  "));return true;
    }
    private A JobDiagnostics()
    {
        var result=new A();ulong now=Time.GetTicksUsec();
        foreach(var pair in _jobs)
        {
            var job=pair.Value.AsGodotDictionary();var work=job["work"].As<CaveWorkload>();
            result.Add(new D{["kind"]=job["kind"],["generation"]=job["generation"],
                ["elapsed_ms"]=(now-Get(job,"started_usec",now).AsUInt64())/1000.0,
                ["stage"]=job["kind"].AsString() switch
                {
                    "entrance-preview"=>work.EntranceOperation,
                    "authoritative-local"=>work.LocalOperation+"; "+work.network.GenerationStage,
                    _=>work.network.GenerationStage
                },
                ["task_completed"]=TaskComplete(pair.Key.AsInt64()),["key"]=Get(job,"key"),
                ["priority_tier"]=job.ContainsKey("key")&&_surface_interest.IsFinite()?RankCell(job["key"].AsVector3I(),_surface_interest).Tier:-1});
        }
        return result;
    }
    public string debug_text()=>$"Shared caves: {_cells.Count}/{_wanted.Count} cells, {_jobs.Count} jobs; entrance {surface_status}\n{_biome_debug}";
}

