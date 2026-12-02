using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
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
    public long discovery_worker_resumes {get;private set;}
    public D discovery_progress{get;set;}=new();
    private readonly CaveDiscoveryCache discoveryCache=new();
    private readonly CaveCompiledFields compiledFields=new();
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
    public bool _frontiers_dirty {get;set;}
    public string _biome_debug {get;set;}="";
    public A _biome_runtime_controllers {get;set;}=new();
    private TerrainBiomeNoiseGpu? caveGpu;
    private readonly CaveSurfaceRenderer _renderer=new();
    private readonly CaveSurfaceCut parentCut=new();
    private readonly CaveParentCollisionPreparation parentCollision=new();
    internal CaveParentCollisionPreparation ParentCollisionPreparation=>parentCollision;
    private CaveCellUpload? cellUpload,stagedCellUpload;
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
        stopped=false;discoveryCache.Clear();compiledFields.Clear();host=terrain_node;
        ResetPartitionReadiness();
        interestBundleId=-1;confirmedUnderground=false;groundSamplePosition=Vector2.Inf;lastInterestFrame=ulong.MaxValue;
        configuration=host.Get("cave_settings").As<Resource>().DuplicateDeep(Resource.DeepDuplicateMode.All);
        if(Flag("enabled") && terrain_node is not ChunkTerrain { authority_only:true })
        {
            _palette.PrepareStandard();
            defaultMaterialTemplate ??= new ShaderMaterial { Shader=GD.Load<Shader>("res://shaders/default_cave_rock.gdshader") };
        }
        // Automatic mode samples full cave mesh latency; explicit GPU mode
        // still exercises the backend on a software graphics device for tests.
        var args=OS.GetCmdlineUserArgs();partitionReadinessTrace=args.Contains("trace");bool forced=args.Contains("terrain-cave-gpu=on");
        if(caveGpu is null&&terrain_node is ChunkTerrain terrain&&!terrain.authority_only&&
           DisplayServer.GetName()!="headless"&&!args.Contains("terrain-cave-gpu=off")&&
           (forced||ChunkTerrain.UseGpuGeneration(terrain.ring_settings.generation_backend,false,DisplayServer.GetName(),RenderingServer.GetVideoAdapterName())))
        {
            caveGpu=new TerrainBiomeNoiseGpu{Name="CaveLatticeGeneration",ShaderPath=CaveGpuLattice.ShaderPath,TopologyShaderPath=CaveGpuLattice.TopologyShaderPath,RequestTimeoutSeconds=8,
                AdaptivePolicy=!forced&&terrain.ring_settings.generation_backend==2?new TerrainGpuAdaptivePolicy():null,
                FrameGate=forced?null:terrain.NumericalFrameGate};
            AddChild(caveGpu);
        }
        configure_biome_runtime();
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
    private void StartJob(D job,Func<D> execute)
    {
        if(stopped)throw new InvalidOperationException("Cannot dispatch to a stopped cave stream");
        if(job["kind"].AsString()=="entrance-preview")deferredEntrancePreview=null;
        var cancellation=new CancellationTokenSource();
        var result=job["result"].AsGodotArray();var work=job["work"].As<CaveWorkload>();
        job["started_usec"]=Time.GetTicksUsec();
        // Current entrance work already owns one shared worker slot. Give that
        // admitted publication dependency precedence over queued interior jobs;
        // discovery, meshes and speculative preloads retain normal priority.
        long task=WorkerThreadPool.AddTask(Callable.From(()=>
        {
            using var scope=CaveJobCancellation.Enter(cancellation.Token);
            try
            {
                CaveJobCancellation.Checkpoint();
                var data=execute();CaveJobCancellation.Checkpoint();result.Add(data);
            }
            catch(OperationCanceledException)
            {work.CancelDiscovery();result.Add(new D{["cancelled"]=true});}
            catch(Exception error)
            {work.CancelDiscovery();result.Add(new D{["valid"]=false,["error"]=error.ToString()});}
        }),highPriority:job["kind"].AsString()=="entrance-preview");
        _jobs[task]=job;jobCancellation[task]=cancellation;
    }
    private void CancelObsoleteJobs()
    {
        deferredEntrancePreview=null;
        foreach(var pair in jobCancellation)
            if(_jobs.TryGetValue(pair.Key,out var value)&&value.AsGodotDictionary()["kind"].AsString()!="prefetch")
                pair.Value.Cancel();
    }
    private void CancelSpeculativeJobs()
    {
        foreach(var pair in jobCancellation)
            if(_jobs.TryGetValue(pair.Key,out var value)&&value.AsGodotDictionary()["kind"].AsString()=="prefetch")
                pair.Value.Cancel();
    }
    public int job_count()=>_jobs.Count+parentCollision.Running;
    internal D ParentCollisionProfile=>new()
    {
        ["running"]=parentCollision.Running,["pending"]=parentCollision.HasPending,
        ["native_active"]=parentCollision.NativeActive,["completed_shapes"]=parentCollision.Completed,
        ["native_ms"]=parentCollision.NativeMilliseconds,
        ["pending_cell_uploads"]=(cellUpload is null?0:1)+(stagedCellUpload is null?0:1)+(initialUpload?.PendingNode is null?0:1)
    };
    public CaveWorkload? worker()
    {
        if(stopped)return null;
        if(_idle.Count>0){var value=_idle[^1].As<CaveWorkload>();_idle.RemoveAt(_idle.Count-1);return value;}
        var work=new CaveWorkload{GpuLattice=caveGpu,PublishLocalEntrances=true,IndexLiveMeshes=true,CompiledFields=compiledFields};if(!work.configure(host!.Get("_settings_snapshot").As<Resource>(),configuration!,host.Get("world_seed").AsInt64(),host.Get("water_level").AsDouble())){work.Dispose();return null;}return work;
    }
    public int dispatch_allowance(long terrain_free_slots,long cave_jobs,bool terrain_waiting)=>dispatch_allowance(terrain_free_slots,cave_jobs,terrain_waiting,4);
    public int dispatch_allowance(long terrain_free_slots,long cave_jobs,bool terrain_waiting,long total_workers)
    {long free=Math.Max(0,terrain_free_slots-cave_jobs),reserved=total_workers>1?1:0;return checked((int)(terrain_waiting?Math.Min(free,Math.Max(0,reserved-cave_jobs)):free));}
    private Vector2 groundSamplePosition=Vector2.Inf;
    private double sampledGround;
    private CaveField? interestField;
    private long interestBundleId=-1;
    private bool interestPending;
    private bool NeedsInterestCompilation=>!_bundle.ContainsKey("local_only")&&
        _bundle.TryGetValue(CaveCompiledFields.BundleId,out var stamp)&&stamp.AsInt64()!=interestBundleId;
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
        if(!stamped||interestField is null||interestBundleId<0||stamp.AsInt64()!=interestBundleId)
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
        =>underground_interest(point)&&sampledGround-point.Y>48&&!ApproachingEntrance(point,128);
    private bool ApproachingEntrance(Vector3 point,double radius=96)
    {
        // With no published cut no entrance can satisfy the existing overlap
        // prerequisite. Read live dictionaries on every call: callers may
        // replace or edit the current bundle/cut without changing its size.
        if(_surface_columns.Count==0||!_bundle.TryGetValue("entrances",out var rawEntrances))return false;
        var entrances=rawEntrances.AsGodotArray();
        var horizontal=new Vector2(point.X,point.Z);
        for(int i=0,count=entrances.Count;i<count;i++)
        {
            var entrance=entrances[i].AsGodotDictionary();
            var mouth=entrance["point"].AsVector3();
            if(Math.Abs(point.Y-mouth.Y)>radius)continue;
            var columns=entrance["columns"].AsGodotDictionary();
            bool published=false;
            // Overlap is symmetric. Probe the live published mask for each
            // mouth column instead of scanning every retained published column.
            foreach(var entry in columns)
                if(_surface_columns.ContainsKey(entry.Key)){published=true;break;}
            if(!published)continue;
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
    internal bool NeedsWorker=>parentCollision.HasPending||AwaitingLocalMap||_discovery_pending||NeedsInterestCompilation||_surface_request.Count>0||
        _surface_batch?.pending()==true||wasUnderground&&_pending.Count>0||
        _detail_columns.Count>0&&initialUpload is null&&!previewPending&&
        (attemptedColumns is null||attemptedCacheOnly||!attemptedColumns.RecursiveEqual(_detail_columns));
    private long auxiliaryWorkerLimit=long.MaxValue;
    public void tick(Vector3 point,Vector3 protected_point,long terrain_free_slots,bool terrain_waiting)
    {
        if(stopped)return;
        bool surfaceDemand=terrain_waiting&&!DeepUndergroundInterest(point);
        auxiliaryWorkerLimit=surfaceDemand?Math.Min(Math.Max(0,terrain_free_slots),host!.Get("worker_count").AsInt64()>1?1:0):Math.Max(0,terrain_free_slots);
        var focus = new Vector2(point.X,point.Z);
        ulong now = Time.GetTicksUsec();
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
        _protected_point=protected_point;collect();Mark("collect");var cell=Region(point);
        foreach(var controller in _biome_runtime_controllers)controller.AsGodotObject().Call("update",this,protected_point);
        if(cell!=_region)
        {
            CancelObsoleteJobs();
            // The old discovery cursor is idle between steps. Old in-flight
            // jobs are NOT parked and remain owned by their thread-pool tasks.
            if(parkedDiscoveryWorker is not null)
            {parkedDiscoveryWorker.CancelDiscovery();_idle.Add(parkedDiscoveryWorker);parkedDiscoveryWorker=null;}
            clear_surface_staging();_surface_request=new();_surface_batch=null;_surface_build_pending=false;_rebuild_nodes=new();_rebuild_columns=new();
            CancelRingRebind();_close_surface_on_partition=false;
            CancelInitialUpload();
            CancelCellUpload();
            PendingRimColumns=new();
            attemptedColumns=null;generatedSurface=null;reserve_detail(new D());
            _region=cell;_generation++;ResetPartitionReadiness();_wanted.Clear();_pending.Clear();_ready.Clear();_last_plan=Vector3.Inf;_discovery_pending=!discoveryCache.TryGet(cell,out var cached);_bundle=cached;
            if(_bundle.Count==0 && forecastSurface!=null)
            {
                var forecastMap=forecastSurface["map"].AsGodotDictionary();
                if(forecastMap["cell"].AsVector2I()==cell)_bundle=forecastMap;
            }
            discovery_progress=new D{["cached"]=!_discovery_pending};
        }
        if(surfaceDemand||NeedsWorker)CancelSpeculativeJobs();else PreloadAcrossBoundary(point);
        Mark("region and preload");
        bool underground=underground_interest(point);
        bool caveInterest=underground||ApproachingEntrance(point);
        if(underground!=wasUnderground)
        {
            _last_plan=Vector3.Inf;wasUnderground=underground;
            if(!underground){_wanted.Clear();_pending.Clear();_ready.Clear();}
        }
        if(!underground&&now-lastInteriorTrim>=250000)
        {
            lastInteriorTrim=now;TrimInterior(point,protected_point);
        }
        if(caveInterest&&_bundle.Count>0&&!_bundle.ContainsKey("local_only"))
        {
            if(!_last_plan.IsFinite()||_last_plan.DistanceTo(point)>=16)plan(point,protected_point);
            else if(_pending.Count==0)refill_pending();
            ReprioritizePending(point);
        }
        if(host!.HasMethod("_commit_partition"))service_surface(point);
        Mark("plan and surface");
        if(_surface_batch==null&&_surface_request.Count>0)
        {
            _surface_serial++;var batch=new SurfaceBatch();if(batch.configure(_surface_serial,_generation,_surface_request)){_surface_batch=batch;_surface_build_pending=true;}else surface_status="Invalid bounded surface batch";_surface_request=new();
        }
        int allowance=dispatch_allowance(terrain_free_slots,job_count(),surfaceDemand,host!.Get("worker_count").AsInt64());
        if(parentCollision.Dispatch(allowance))allowance--;
        if(allowance>0&&!interestPending&&NeedsInterestCompilation)
        {
            var work=worker();
            if(work!=null)
            {
                var map=_bundle;
                StartJob(new D{["kind"]="membership",["generation"]=_generation,["work"]=work,["result"]=new A()},
                    ()=>work.PrepareMembership(map)?new D{["valid"]=true}:new D{["error"]="Canonical cave membership compilation rejected"});
                interestPending=true;allowance--;
            }
        }
        while(allowance>0&&_ready.Count<8)
        {
            bool portalPending = _surface_batch?.pending() == true;
            bool waitingForMouth = PreparingEntrance && _detail_columns.Count > 0 && _surface_transaction == null;
            bool discoverNow = _discovery_pending && !portalPending && !waitingForMouth;
            if (!discoverNow && !portalPending && !(caveInterest && _pending.Count > 0 && _bundle.Count > 0)) break;
            int pendingIndex=0;
            if(!discoverNow&&!portalPending)
            {pendingIndex=InteriorDispatchIndex(allowance,point);if(pendingIndex<0)break;}
            var resuming=discoverNow&&parkedDiscoveryWorker is not null;
            var work=resuming?parkedDiscoveryWorker:worker();
            if(resuming){parkedDiscoveryWorker=null;discovery_worker_resumes++;}
            if(work==null){last_error="Invalid cave worker configuration";return;}
            var result=new A();long generation=_generation;var job=new D{["work"]=work,["result"]=result,["generation"]=generation,["kind"]=discoverNow?"discovery":"mesh"};Func<D> execute;
            if(discoverNow)
            {
                _discovery_pending=false;var region=_region;
                // Amortize thread-pool dispatch overhead while keeping individual
                // steps small enough to release old interests promptly.
                execute=()=>work.discover_step(region,16,25);
            }
            else if(_surface_batch!=null&&_surface_batch.pending())
            {
                var part=_surface_batch.take();job["kind"]="portal";job["batch_id"]=part["batch_id"];job["part"]=part["part"];
                var bundle=_surface_batch.request["bundle"].AsGodotDictionary();var columns=_surface_batch.request["columns"].AsGodotDictionary();var parents=_surface_batch.request["snapshot"].AsGodotDictionary()["records"].AsGodotArray();var owned=part["columns"].AsGodotDictionary();bool ground=part["part"].AsInt32()==0;
                execute=()=>work.portal(bundle,columns,parents,owned,ground);
            }
            else if(caveInterest&&_pending.Count>0&&_bundle.Count>0)
            {
                var key=_pending[pendingIndex].AsVector3I();_pending.RemoveAt(pendingIndex);var bundle=_bundle;job["key"]=key;_inflight[key]=generation;
                execute=()=>work.use_bundle(bundle)?work.build_cell(key):new D{["key"]=key,["arrays"]=new A(),["valid"]=false};
            }
            else{_idle.Add(work);break;}
            StartJob(job,execute);allowance--;
        }
        ScheduleLocationQuery(auxiliaryWorkerLimit);
        Mark("dispatch");
    }
    public void collect()
    {
        parentCollision.Collect();
        if(parentCollision.LastError.Length>0)last_error=parentCollision.LastError;
        bool trace=OS.GetCmdlineUserArgs().Contains("trace");
        ulong collectStart=Time.GetTicksUsec();
        foreach(var taskValue in _jobs.Keys.ToArray())
        {
            long task=taskValue.AsInt64();if(!WorkerThreadPool.IsTaskCompleted(task))continue;WorkerThreadPool.WaitForTaskCompletion(task);
            var job=_jobs[task].AsGodotDictionary();_jobs.Remove(task);
            if(jobCancellation.Remove(task,out var cancellation))cancellation.Dispose();
            string kind=job["kind"].AsString();long generation=job["generation"].AsInt64();
            if(kind=="membership")interestPending=false;
            var work=job["work"].As<CaveWorkload>();
            if(kind=="mesh"&&Get(_inflight,job["key"].AsVector3I(),-1).AsInt64()==generation)_inflight.Remove(job["key"]);
            var results=job["result"].AsGodotArray();
            if(results.Count>0&&Get(results[0].AsGodotDictionary(),"cancelled",false).AsBool())
            {
                CancelledJobs++;_idle.Add(work);
                if(kind=="prefetch"){prefetchPending=false;forecastRegion=null;}
                if(kind=="location")locationPending=false;
                if(kind=="entrance-preview"){previewPending=false;deferredEntrancePreview=null;}
                if(kind=="discovery"&&generation==_generation)_discovery_pending=true;
                continue;
            }
            if(results.Count>0&&results[0].AsGodotDictionary().ContainsKey("error"))
            {
                last_error=results[0].AsGodotDictionary()["error"].AsString();
                if(kind=="prefetch"){prefetchPending=false;forecastRegion=null;}
                if(kind=="location")locationPending=false;
                if(kind=="entrance-preview"){previewPending=false;deferredEntrancePreview=null;}
                if(kind=="portal"){_surface_batch=null;_surface_build_pending=false;}
                _idle.Add(work);continue;
            }
            if(kind=="prefetch"){
                prefetchPending=false;
                if(results.Count>0 && Get(results[0].AsGodotDictionary(),"valid",false).AsBool()){
                    forecastSurface=results[0].AsGodotDictionary();
                    if(_bundle.Count==0 && forecastRegion==_region){deferredEntrancePreview=null;_bundle=forecastSurface["map"].AsGodotDictionary();}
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
            if(kind=="membership"){_idle.Add(work);continue;}
            if(kind=="entrance-preview"){previewPending=false;deferredEntrancePreview=null;}
            if(generation!=_generation||results.Count==0){_idle.Add(work);continue;}
            var data=results[0].AsGodotDictionary();
            if(kind=="entrance-preview")
            {
                _idle.Add(work);
                long currentBundle=Get(_bundle,CaveCompiledFields.BundleId,-1L).AsInt64();
                if(Get(job,"bundle_id",-1L).AsInt64()!=currentBundle){attemptedColumns=null;continue;}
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
                if (data.TryGetValue("local_bundle",out var local)) { deferredEntrancePreview=null;_bundle = local.AsGodotDictionary(); data.Remove("local_bundle"); }
                parkedDiscoveryWorker=work;discovery_progress=data;_discovery_pending=true;continue;
            }
            _idle.Add(work);
            if(kind=="discovery")
            {if(data.ContainsKey("error")){last_error=data["error"].AsString();continue;}discovery_progress=new D{["complete"]=true};
                // The completed discovery owns its own cache provenance.
                // Never copy a previous provisional or neighbouring scope.
                deferredEntrancePreview=null;_bundle=data;discoveryCache.Add(_region,data,work.DiscoveryBytes);_last_plan=Vector3.Inf;_biome_debug=_regions.description(Get(data,"cave_biome_regions",new D()).AsGodotDictionary());}
            else if(kind=="portal")
            {
                if(_surface_batch==null||job["batch_id"].AsInt64()!=_surface_batch.id)continue;
                _surface_batch.accept(job["batch_id"].AsInt64(),generation,job["part"].AsInt32(),data);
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
            else _ready.Add(data);
        }
        if(trace && Time.GetTicksUsec()-collectStart>12000)
            GD.Print($"Cave completed jobs took {(Time.GetTicksUsec()-collectStart)/1000.0:F1} ms");
        ulong begin=Time.GetTicksUsec();
        if(host!.Get("upload_budget_ms").AsDouble()>0)CompleteCellUpload();
        while(cellUpload==null&&_ready.Count>0&&host!.Get("upload_budget_ms").AsDouble()>0)
        {
            var data=_ready[0].AsGodotDictionary();_ready.RemoveAt(0);var key=data["key"].AsVector3I();if(!_wanted.ContainsKey(key)||_cells.ContainsKey(key))continue;
            if(!data["valid"].AsBool()){last_error="Cave worker field compilation rejected";continue;}
            var arrays=data["arrays"].AsGodotArray();var features=Get(data,"features",new A()).AsGodotArray();var frontiers=Get(data,"frontiers",new D()).AsGodotDictionary();
            if(arrays.Count==0&&features.Count==0&&frontiers.Count==0)
            {
                _cells[key]=default(Variant);_frontiers_dirty=true;
                if(Time.GetTicksUsec()-begin>=host!.Get("upload_budget_ms").AsDouble()*1000)break;
                continue;
            }
            ulong materialStart=Time.GetTicksUsec();
            var interior=material_for(key,Get(data,"biome_ids",new A()).AsGodotArray());if(interior==null){last_error="Cave biome material rejected";continue;}
            if(trace && Time.GetTicksUsec()-materialStart>12000)GD.Print($"Cave material preparation took {(Time.GetTicksUsec()-materialStart)/1000.0:F1} ms");
            MeshInstance3D? node=null;
            if(arrays.Count>0)
            {
                ulong partStart=Time.GetTicksUsec();
                var mesh=new ArrayMesh();mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,arrays);mesh.SurfaceSetMaterial(0,interior);
                if(trace && Time.GetTicksUsec()-partStart>12000)GD.Print($"Cave mesh construction took {(Time.GetTicksUsec()-partStart)/1000.0:F1} ms");
                partStart=Time.GetTicksUsec();
                node=new MeshInstance3D{Mesh=mesh,Position=(Vector3)key*64,CastShadow=HostFlag("terrain_shadows")?GeometryInstance3D.ShadowCastingSetting.DoubleSided:GeometryInstance3D.ShadowCastingSetting.Off};
                var body=new StaticBody3D{Name="CaveCollision",CollisionMask=0,CollisionLayer=HostFlag("terrain_collision_enabled")?1u:0};
                var faces=data.TryGetValue("collision_faces",out var collisionFaces)?collisionFaces.AsVector3Array():arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                if(faces.Length>0)body.AddChild(new CollisionShape3D{Shape=new ConcavePolygonShape3D{BackfaceCollision=true,Data=faces}});
                node.AddChild(body);
                if(trace && Time.GetTicksUsec()-partStart>12000)GD.Print($"Cave collision construction took {(Time.GetTicksUsec()-partStart)/1000.0:F1} ms");
                _water.attach(node,Get(data,"water",new D()).AsGodotDictionary(),Flag("common_vertex_projection"));
            }
            else if(frontiers.Count>0||features.Count>0)
            {node=new MeshInstance3D{Position=(Vector3)key*64};node.AddChild(new StaticBody3D{Name="CaveCollision",CollisionLayer=features.Count>0&&HostFlag("terrain_collision_enabled")?1u:0,CollisionMask=0});}
            if(node!=null)
            {
                if(!_features.attach(node,features,Registry,Flag("common_vertex_projection"),HostFlag("terrain_shadows"))){node.Free();last_error="Cave biome feature material rejected";continue;}
                _frontiers.attach(node,frontiers,interior,HostFlag("terrain_shadows"));
                cellUpload=new CaveCellUpload(node,parentCollision);cellUploadKey=key;cellUploadGeneration=_generation;
                CompleteCellUpload();
            }
            else{_cells[key]=default(Variant);_frontiers_dirty=true;}
            if(Time.GetTicksUsec()-begin>=host!.Get("upload_budget_ms").AsDouble()*1000)break;
        }
        if(trace && Time.GetTicksUsec()-begin>12000)
            GD.Print($"Cave mesh uploads took {(Time.GetTicksUsec()-begin)/1000.0:F1} ms");
        begin=Time.GetTicksUsec();refresh_frontiers();
        if(trace && Time.GetTicksUsec()-begin>12000)
            GD.Print($"Cave frontier refresh took {(Time.GetTicksUsec()-begin)/1000.0:F1} ms");
    }
    private void CancelCellUpload(){cellUpload?.Dispose();cellUpload=null;}
    private void CompleteCellUpload()
    {
        if(cellUpload is null)return;
        if(cellUploadGeneration!=_generation||!_wanted.ContainsKey(cellUploadKey)||_cells.ContainsKey(cellUploadKey))
        {CancelCellUpload();return;}
        if(cellUpload.Failed)
        {last_error="Cave cell collision preparation failed: "+cellUpload.Error;CancelCellUpload();return;}
        if(!cellUpload.Ready)return;
        _cells[cellUploadKey]=cellUpload.Attach(this);cellUpload.Dispose();cellUpload=null;_frontiers_dirty=true;
    }
    private static Variant Get(D data,Vector3I key,Variant fallback)=>data.ContainsKey(key)?data[key]:fallback;
    public void refresh_frontiers(){if(!_frontiers_dirty)return;_frontiers.Synchronize(_cells,HostFlag("terrain_collision_enabled"),host is not ChunkTerrain {authority_only:true}&&DisplayServer.GetName()!="headless");_frontiers_dirty=false;}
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
            _cells.Remove(key);_frontiers_dirty=true;
        }
        refresh_frontiers();
    }
    private D? indexedBundle;
    private readonly Dictionary<Vector3I,int> cellOrdinals=new();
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
        var first=(Vector3I)((point-Vector3.One*(float)radius)/64).Floor()-Vector3I.One;
        var last=(Vector3I)((point+Vector3.One*(float)radius)/64).Floor();
        for(int z=first.Z;z<=last.Z;z++)for(int y=first.Y;y<=last.Y;y++)for(int x=first.X;x<=last.X;x++)
        {
            var key=new Vector3I(x,y,z);
            if(!cellOrdinals.TryGetValue(key,out int ordinal))continue;
            var origin=(Vector3)key*64;
            double distance=point.DistanceTo(point.Clamp(origin,origin+Vector3.One*64));
            if(distance<=radius)ranked.Add((key,distance,ordinal));
        }
        ranked.Sort((a,b)=>a.Distance!=b.Distance?a.Distance.CompareTo(b.Distance):a.Ordinal.CompareTo(b.Ordinal));_wanted.Clear();foreach(var record in ranked.Take((int)Number("resident_cell_limit")))_wanted[record.Key]=true;
        _pending.Clear();refill_pending();
        foreach(var value in _cells.Keys.ToArray())
        {
            var key=value.AsVector3I();if(_wanted.ContainsKey(key)||_surface_owned.ContainsKey(key))continue;var origin=(Vector3)key*64;if(protected_point.DistanceTo(protected_point.Clamp(origin,origin+Vector3.One*64))<=96)continue;
            var node=_cells[key].As<MeshInstance3D>();if(Valid(node)){node!.Visible=false;node.GetNode<StaticBody3D>("CaveCollision").CollisionLayer=0;node.QueueFree();}_cells.Remove(key);_frontiers_dirty=true;
        }
        refresh_frontiers();
    }
    private void ReprioritizePending(Vector3 point)
    {
        if(_pending.Count<2)return;
        double Distance(Vector3I key)
        {var low=(Vector3)key*64;return point.DistanceSquaredTo(point.Clamp(low,low+Vector3.One*64));}
        var ordered=_pending.Select(value=>value.AsVector3I()).Distinct()
            .OrderBy(Distance).ThenBy(key=>key.X).ThenBy(key=>key.Y).ThenBy(key=>key.Z).ToArray();
        _pending.Clear();foreach(var key in ordered)_pending.Add(key);
    }
    public void refill_pending()
    {
        var queued=new HashSet<Vector3I>(_pending.Select(value=>value.AsVector3I()));
        var completed=new HashSet<Vector3I>();foreach(var value in _ready)completed.Add(value.AsGodotDictionary()["key"].AsVector3I());
        if(cellUpload!=null)completed.Add(cellUploadKey);
        foreach(var value in _wanted.Keys){if(_pending.Count>=Number("pending_job_limit"))break;var key=value.AsVector3I();if(!_cells.ContainsKey(key)&&!_inflight.ContainsKey(key)&&!completed.Contains(key)&&queued.Add(key))_pending.Add(key);}
    }
    public bool position_ready()=>position_ready(Vector3.Inf);
    public bool position_ready(Vector3 point)
    {
        if(point.IsFinite())
        {
            if(!underground_interest(point))
            {
                if(host is not ChunkTerrain terrain||configuration is null||!Flag("enabled"))return true;
                bool known=_region==Region(point)&&!_discovery_pending&&!_bundle.ContainsKey("local_only")&&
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
        if(_bundle.Count==0||_bundle.ContainsKey("local_only")||_discovery_pending)return false;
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
    {if(configuration==null||!Flag("retain_deep_surface_cut")||_bundle.Count==0||!point.IsFinite()||!Valid(host)||!DeepUndergroundInterest(point))return false;return _surfacePolicy.can_defer(point,sampledGround,true,false)&&nearby_columns(point).Count==0;}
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
        // Cancellation drops transient holders before the native queue joins.
        // Keep their outer transactions until that join, then release only
        // owned references without restoring obsolete shared patches.
        var transactions=new HashSet<CaveSurfaceTransaction>();
        void Retain(CaveSurfaceTransaction? transaction){if(transaction is not null)transactions.Add(transaction);}
        Retain(_surface_transaction);Retain(_surface_prepared);Retain(ringRebind);Retain(initialUpload?.Transaction);
        ResetPartitionReadiness();
        mouthReservations.Clear();reservationBundle=null;
        foreach(var cancellation in jobCancellation.Values)cancellation.Cancel();
        CancelCellUpload();stagedCellUpload?.Dispose();stagedCellUpload=null;
        CancelInitialUpload();
        CancelRingRebind();
        _surface_prepared?.CancelPreparation();
        parentCollision.Dispose();
        if(caveGpu is not null&&GodotObject.IsInstanceValid(caveGpu))caveGpu.Shutdown();
        discoveryCache.Clear();
        foreach(var controller in _biome_runtime_controllers)controller.AsGodotObject().Call("release");_biome_runtime_controllers.Clear();foreach(var task in _jobs.Keys)WorkerThreadPool.WaitForTaskCompletion(task.AsInt64());
        locationRequested=Vector3.Inf;locationResultPoint=Vector3.Inf;locationPending=false;locationName="";
        indexedBundle=null;cellOrdinals.Clear();
        if(parkedDiscoveryWorker is not null){_idle.Add(parkedDiscoveryWorker);parkedDiscoveryWorker=null;}
        var workers=new HashSet<CaveWorkload>();
        foreach(var value in _idle)workers.Add(value.As<CaveWorkload>());
        foreach(var value in _jobs.Values)workers.Add(value.AsGodotDictionary()["work"].As<CaveWorkload>());
        foreach(var work in workers){work.CancelDiscovery();work.Dispose();}
        foreach(var cancellation in jobCancellation.Values)cancellation.Dispose();jobCancellation.Clear();
        interestField?.Dispose();interestField=null;interestBundleId=-1;interestPending=false;PendingRimColumns=new();
        compiledFields.Clear();
        _jobs.Clear();_ready.Clear();_idle.Clear();_surface_batch=null;_surface_request=new();_surface_build_pending=false;_surface_transaction?.reset();clear_surface_staging();_frontiers.Synchronize(_cells,false,false);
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
        caveGpu=null;configuration=null;host=null;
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
    {if(key.Z!=0)return false;float span=(float)host!.Get("chunk_size").AsDouble();var bounds=new Rect2(new Vector2(key.X,key.Y)*span,Vector2.One*span);foreach(var keyValue in _detail_columns.Keys)if(bounds.Intersects(new Rect2((Vector2)keyValue.AsVector2I()*64,Vector2.One*64)))return true;return false;}
    public void reserve_detail(D columns)
    {if(deferredEntrancePreview is {} deferred&&!deferred.Columns.RecursiveEqual(columns))deferredEntrancePreview=null;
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
    private ulong partitionDecisionUsec,partitionReasonUsec,partitionBlockedUsec,partitionTraceUsec;
    private void ResetPartitionReadiness()
    {
        partitionReadinessReason=stopped?PartitionReadinessReason.Stopped:PartitionReadinessReason.Unobserved;
        ringRebindResult=RingRebindResult.Unobserved;
        partitionReadinessObserved=false;partitionReadinessReady=false;partitionProposedParents=0;
        partitionReadinessChecks=0;partitionReadinessFailures=0;ringRebindCancellations=0;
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
                    ["pending_cell_ready"]=upload.PendingNode?.Ready??false,
                    ["parent_transaction"]=upload.Transaction is not null
                },
                ["ring_rebind_result"]=ringRebindResult.ToString(),["ring_rebind_cancellations"]=ringRebindCancellations,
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

    public bool partition_ready(A nodes)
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
        if(!Teleport)
        {
            var affected=_detail_columns.Duplicate();
            foreach(var key in _surface_columns.Keys)affected[key]=true;
            if(_renderer.SameParents(active_parent_nodes(),nodes,affected))return RecordPartitionReadiness(true,PartitionReadinessReason.UnchangedParents,nodes.Count);
        }
        // A prepared replacement may predate current entrance interests.
        if(_surface_prepared is not null&&!PreservesRetainedSurface(_surface_prepared.columns))
        {
            clear_surface_staging();attemptedColumns=null;_rebuild_nodes=new();_rebuild_columns=new();
        }
        if(ringRebind is not null)
        {
            if(Teleport||ringRebind.previous!=_surface_transaction||
                !ringRebind.columns.RecursiveEqual(_surface_columns)||
                !_renderer.matches(new D{["sources"]=ringRebindSources!},nodes,_surface_columns))CancelRingRebind();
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
                return RecordPartitionReadiness(_surface_prepared!=null&&_surface_prepared.ready_to_commit()&&_surface_staging["request"].AsGodotDictionary()["columns"].AsGodotDictionary().RecursiveEqual(destination)&&_renderer.matches(_surface_staging["request"].AsGodotDictionary()["snapshot"].AsGodotDictionary(),nodes,destination),PartitionReadinessReason.TeleportPreparedCut,nodes.Count);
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
                    return RecordPartitionReadiness(true,PartitionReadinessReason.DetailPreparedCut,nodes.Count);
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
                return RecordPartitionReadiness(true,PartitionReadinessReason.PreparedParentSnapshot,nodes.Count);
        }
        if (host is ChunkTerrain { nested_rings: true, authority_only: false })
        {
            if(RebindRingParents(nodes))return RecordPartitionReadiness(true,PartitionReadinessReason.RingRebindPrepared,nodes.Count);
            if(ringRebind is not null)return RecordPartitionReadiness(false,PartitionReadinessReason.RingRebindWaiting,nodes.Count);
        }
        _rebuild_nodes=nodes;_rebuild_columns=_surface_columns.Duplicate();
        if(_surface_prepared==null||!_surface_prepared.ready_to_commit())return RecordPartitionReadiness(false,PartitionReadinessReason.FallbackPreparation,nodes.Count);
        var request=_surface_staging["request"].AsGodotDictionary();return RecordPartitionReadiness(_renderer.matches(request["snapshot"].AsGodotDictionary(),nodes,request["columns"].AsGodotDictionary()),PartitionReadinessReason.FallbackParentSnapshot,nodes.Count);
    }
    // The ring portal is carved on a canonical grid. Changing the LOD around
    // an existing cut only needs new parent masks and clipped parent colliders.
    private CaveSurfaceTransaction? ringRebind;
    private D? ringRebindSources;
    private long ringRebindPublication=-1;
    internal bool HasPublicationNativeDependency
    {
        get
        {
            if(stopped||host is not ChunkTerrain terrain||Teleport||parentCollision.Running>0||
                ringRebind is not {prepared:true,committed:false} next||
                next.NativePreparation is not {Complete:false,Cancelled:false}||
                _surface_transaction is not {committed:true} current||next.previous!=current||
                ringRebindPublication!=terrain.RingPublicationGeneration||
                !next.columns.RecursiveEqual(_surface_columns))return false;
            return next.InputsCurrent();
        }
    }
    internal bool DispatchPublicationNative(int availableWorkers)
    {
        if(availableWorkers<=0||stopped)return false;
        // A completed task still owns its ticket until collection. Recheck
        // after joining so an already-ready dependency cannot admit unrelated
        // queued work through this narrowly scoped reservation.
        parentCollision.Collect();
        if(!HasPublicationNativeDependency)return false;
        // Preserve the bounded FIFO, including earlier protected cell uploads.
        return parentCollision.Dispatch(1);
    }
    private void CancelRingRebind()
    {if(ringRebind is not null){ringRebindCancellations++;ringRebind.Abandon();}ringRebind=null;ringRebindSources=null;ringRebindPublication=-1;}
    private bool RebindRingParents(A nodes)
    {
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
            sources[node.GetMeta("tile").AsVector3I().ToString()] = new D
            {
                ["node"] = node, ["origin"] = node.GlobalPosition, ["mesh"] = node.Mesh
            };
        }
        var next = new CaveSurfaceTransaction
        {
            ParentCut = parentCut,
            CollisionPreparation = parentCollision,
            collision_enabled = current.collision_enabled,
            common_vertex_projection = current.common_vertex_projection
        };
        ringRebindResult=RingRebindResult.PreparationRejected;
        if (!next.prepare(parents, current.patches, _surface_columns, new Vector2(_protected_point.X,_protected_point.Z), current))
        {next.Abandon();return false;}
        ringRebind = next;
        ringRebindSources = sources;
        ringRebindPublication=(host as ChunkTerrain)?.RingPublicationGeneration??-1;
        bool ready=next.ready_to_commit();ringRebindResult=ready?RingRebindResult.Ready:RingRebindResult.Waiting;
        return ready;
    }
    public void partition_committed()
    {
        var parents=active_parent_nodes();
        if (ringRebind != null)
        {
            if (ringRebind.previous==_surface_transaction &&
                _renderer.matches(new D{["sources"]=ringRebindSources!},parents,ringRebind.columns) &&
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
                _renderer.matches(request["snapshot"].AsGodotDictionary(),parents,request["columns"].AsGodotDictionary());
            // A disjoint solid-ground publication may run while an entrance
            // prepared against older parents is still hidden. Object validity
            // alone does not prove those parents belong to the active cut.
            if(!current&&_surface_transaction==null&&!Teleport)
            {
                clear_surface_staging();_rebuild_nodes=new();_rebuild_columns=new();
                surface_status="solid terrain published; rebinding hidden entrance";
            }
            else if(current&&_surface_prepared.ready_to_commit())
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
        if(_surface_transaction!=null)foreach(var value in parents)_surface_transaction.apply_node(value.As<MeshInstance3D>());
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
    {stagedBorderPreparation?.Clear();stagedBorderPreparation=null;stagedCellUpload?.Dispose();stagedCellUpload=null;if(_surface_prepared is {committed:false} prepared)prepared.Abandon();foreach(var value in Get(_surface_staging,"nodes",new A()).AsGodotArray()){var node=value.As<Node>();if(Valid(node))node!.QueueFree();}_surface_staging=new();_surface_prepared=null;}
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

    private D RetainedSurfaceColumns(Vector3 point,D publishedColumns,bool committed)
    {
        var retained=new D();
        if(!committed)return retained;
        if(!CanRetireSurface)return publishedColumns.Duplicate();
        foreach(var raw in Get(_bundle,"entrances",new A()).AsGodotArray())
        {
            var mouth=raw.AsGodotDictionary();
            if(!SurfaceStreamingPolicy.RetainPublishedMouth(mouth["point"].AsVector3(),point,_protected_point))continue;
            var held=MouthColumns(mouth);
            if(held.Count==0||!held.Keys.All(key=>publishedColumns.ContainsKey(key)))continue;
            foreach(var key in held.Keys)retained[key]=true;
        }
        return retained;
    }

    private bool PreservesRetainedSurface(D proposed)
    {
        if(Teleport||_surface_transaction?.committed!=true)return true;
        return RetainedSurfaceColumns(_surface_interest).Keys.All(key=>proposed.ContainsKey(key));
    }

    public D nearby_columns(Vector3 point)=>
        ColumnsForInterest(point,_surface_columns,_surface_transaction?.committed==true,true);

    // Plan against an expected predecessor without changing any published
    // state or current terrain-rim demand. The result is only a cache request;
    // ordinary admission and exact source-mask checks still gate its use.
    internal D AnticipatedEntranceColumns(Vector3 point,D expectedColumns)=>
        ColumnsForInterest(point,expectedColumns,true,false);

    private D ColumnsForInterest(Vector3 point,D publishedColumns,bool committed,bool updateRim)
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
                // Expose the nearest blocked mouth's ground dependency before
                // admitting its cut. Deep exploration may defer unrelated
                // surface work, but must still build this required terrain rim.
                pendingRim??=proposed;continue;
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
    private Vector2I? forecastRegion;
    private D? forecastSurface;
    // A flight can cross a region boundary before normal discovery finishes.
    // Build the projected landing area's entrance while the current region streams.
    private void PreloadAcrossBoundary(Vector3 point)
    {
        if(job_count()>=auxiliaryWorkerLimit||prefetchPending || flightLead.LengthSquared()<128*128 || underground_interest(point))return;
        var lead=flightLead.Normalized()*Math.Clamp(flightLead.Length(),448f,560f);
        var ahead=new Vector3(point.X+lead.X,point.Y,point.Z+lead.Y);
        var region=Region(ahead);
        var start=new Vector2(point.X,point.Z);
        if(region==Region(point) || forecastRegion==region)return;
        var work=worker();
        if(work==null)return;
        forecastRegion=region;prefetchPending=true;
        var result=new A();
        StartJob(new D{["kind"]="prefetch",["work"]=work,["result"]=result,["generation"]=_generation},()=>{
            var map=work.ReadStartupMap(region) ?? work.discover(region);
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
            return data;
        });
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
        ["status"]=surface_status,["jobs"]=JobDiagnostics(),["worker_limit"]=auxiliaryWorkerLimit,
        ["cache"]=EntranceCacheProfile,["native"]=ParentCollisionProfile,
        ["partition_readiness"]=PartitionReadinessDiagnostics,
        ["published_columns"]=new A(_surface_columns.Keys),["detail_columns"]=new A(_detail_columns.Keys),
        ["preview_columns"]=attemptedColumns is null?new A():new A(attemptedColumns.Keys),
        ["waiting_preview_columns"]=CurrentDeferredEntranceColumns() is {} deferred?new A(deferred.Keys):new A(),
        ["upload"]=initialUpload is not {} upload?new D():new D
        {
            ["mouth"]=upload.Mouth,["cursor"]=upload.Cursor,["cells"]=upload.Cells.Count,
            ["attached"]=upload.Nodes.Count,["pending_cell"]=upload.PendingNode is not null,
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
        return !Get(result,"cache_hit",false).AsBool()||
            result["append"].AsBool()==append&&result["source_columns"].AsGodotDictionary().RecursiveEqual(sourceColumns);
    }

    private void PrepareEntrance(D columns,D sourceColumns,bool append,bool allowBuild,bool retainNativeLane=false)
    {
        attemptedColumns=columns.Duplicate();attemptedCacheOnly=!allowBuild;
        var request=EntranceCacheRequest(columns,sourceColumns);
        if(!allowBuild&&(request["signature"].AsString().Length==0||request["mouths"].AsGodotArray().Count==0))
        {deferredEntrancePreview=null;return;}
        // Future cache work may overlap the current hidden upload, but cannot
        // take the lane needed to prepare that upload's next native cell.
        int nativeSlots=Math.Max(parentCollision.Running,retainNativeLane?1:0);
        if(_jobs.Count+nativeSlots>=auxiliaryWorkerLimit)
        {DeferEntranceForCapacity(request,append,allowBuild);attemptedColumns=null;return;}
        deferredEntrancePreview=null;
        var work=worker();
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
            _jobs.Count+Math.Max(parentCollision.Running,1)>=auxiliaryWorkerLimit)return;
        var columns=AnticipatedEntranceColumns(_surface_interest,upload.Columns);
        if(columns.RecursiveEqual(upload.Columns)||!upload.Columns.Keys.All(columns.ContainsKey)||
            attemptedColumns?.RecursiveEqual(columns)==true)return;
        var sourceColumns=columns.Duplicate();
        foreach(var key in upload.Columns.Keys)sourceColumns.Remove(key);
        if(sourceColumns.Count==0)return;
        // This is the same single preview slot used by ordinary admission.
        // A miss cannot start speculative extraction, and consumption still
        // requires the exact expected predecessor to have really committed.
        PrepareEntrance(columns,sourceColumns,append:true,allowBuild:false,retainNativeLane:true);
    }

    internal bool CanDispatchInterior(int availableWorkers,Vector3I key,Vector3 focus)
    {
        if(availableWorkers<=0)return false;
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
        // Near the initial spawn, terrain and its first cut may publish
        // together. Subsequent/preloaded cuts must never appear as isolated
        // islands before the existing terrain can support their full rim.
        if((_surface_transaction?.committed==true || !allowBuild) &&
            terrain.nested_rings && !terrain.HasCaveRimCoverage(columns))return;
        var cells=new A();
        var sourceColumns=columns;
        bool append=_surface_transaction?.committed==true &&
            _surface_columns.Keys.All(key=>columns.ContainsKey(key));
        if(append)
        {
            sourceColumns=columns.Duplicate();
            foreach(var key in _surface_columns.Keys)sourceColumns.Remove(key);
        }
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
        attemptedColumns=columns.Duplicate();attemptedCacheOnly=!allowBuild;
        var sources=new D();
        var material=(ShaderMaterial)terrain._terrain_material.Duplicate();
        material.SetShaderParameter("chunk_size_metres",64.0);
        foreach(var raw in materialColumns.Keys)
        {
            var column=raw.AsVector2I();
            sources[column.ToString()]=new D {["origin"]=new Vector3(column.X*64,0,column.Y*64),["material"]=material};
        }
        initialUpload=new EntranceUpload(columns,sourceColumns,sources,cells,point,append);
        if(OS.GetCmdlineUserArgs().Contains("trace"))GD.Print($"Queued entrance {point} at camera {_surface_interest}, cells={cells.Count}, time_ms={Time.GetTicksMsec()}");
        if(terrain._active_chunks.Count==0)UploadInitialEntrance(useFrameBudget:false);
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
        public int Cursor { get; set; }
        public A Nodes { get; } = new();
        public CaveSurfaceTransaction? Transaction {get;set;}
        public CaveCellUpload? PendingNode {get;set;}
        public D? Snapshot {get;set;}
        public A? Products {get;set;}
        public CaveBorderPreparation Borders {get;}=new();
    }
    private EntranceUpload? initialUpload;

    private void CancelInitialUpload()
    {
        deferredEntrancePreview=null;
        if(initialUpload is null)return;
        initialUpload.Borders.Clear();
        initialUpload.PendingNode?.Dispose();
        initialUpload.Transaction?.Abandon();
        foreach(var item in initialUpload.Nodes)item.As<Node>().QueueFree();
        initialUpload=null;
    }

    private void UploadInitialEntrance(bool useFrameBudget=true)
    {
        if(initialUpload is not {} upload)return;
        if(!PreservesRetainedSurface(upload.Columns))
        {CancelInitialUpload();attemptedColumns=null;return;}
        ulong began=Time.GetTicksUsec();
        while(upload.PendingNode!=null||upload.Cursor<upload.Cells.Count)
        {
            if(upload.PendingNode is {} pending)
            {
                if(pending.Failed){last_error="Entrance cell collision preparation failed: "+pending.Error;CancelInitialUpload();return;}
                if(!pending.Ready)return;
                upload.Nodes.Add(pending.Attach(this));pending.Dispose();upload.PendingNode=null;
                if(useFrameBudget&&Time.GetTicksUsec()-began>=Math.Max(2.0,host!.Get("upload_budget_ms").AsDouble())*1000)return;
                continue;
            }
            var data=upload.Cells[upload.Cursor++].AsGodotDictionary();
            var key=data["key"].AsVector3I();
            var interior=material_for(key,Get(data,"biome_ids",new A()).AsGodotArray());
            if(interior==null){CancelInitialUpload();return;}
            var result=_renderer.node(data,upload.Sources,interior,interior.GetMeta("cave_style",0).AsInt32(),
                HostFlag("terrain_shadows"),Flag("specialize_insect_palette"));
            if(!result["valid"].AsBool()){CancelInitialUpload();return;}
            if(result["node"].AsGodotObject() is MeshInstance3D node)
            {
                upload.PendingNode=new CaveCellUpload(node,parentCollision);
                // The cell is still hidden and owns the same upload budget.
                // Prepare compact native-normal classifications before the
                // atomic visible commit, without retaining its decoded arrays.
                if(host is ChunkTerrain borderTerrain&&borderTerrain.CanPrewarmCaveBorders)
                    upload.Borders.Prepare(node,upload.Columns);
            }
            if(useFrameBudget && Time.GetTicksUsec()-began>=Math.Max(2.0,host!.Get("upload_budget_ms").AsDouble())*1000)return;
        }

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
            var parents=new A();
            var liveSources=new D();
            var columnBounds = CaveSurfaceRenderer.ColumnBounds(upload.Columns);
            foreach(var item in liveParents)
            {
                var parent=item.As<MeshInstance3D>();
                if(!_renderer.Touches(parent,columnBounds))continue;
                TerrainGpuGrids.EnsureCpuSurface(parent);
                parents.Add(parent);
                liveSources[parent.GetMeta("tile").AsVector3I().ToString()]=new D
                {
                    ["node"]=parent,["origin"]=parent.GlobalPosition,["mesh"]=parent.Mesh
                };
            }
            var pending=new CaveSurfaceTransaction
            {
                ParentCut=parentCut,CollisionPreparation=parentCollision,
                collision_enabled=HostFlag("terrain_collision_enabled"),
                common_vertex_projection=Flag("common_vertex_projection")
            };
            if(!pending.prepare(parents,patches,upload.Columns,new Vector2(upload.Mouth.X,upload.Mouth.Z),_surface_transaction))
            {pending.Abandon();CancelInitialUpload();return;}
            upload.Transaction=pending;upload.Snapshot=new D{["sources"]=liveSources,["initial"]=true};upload.Products=products;
        }
        var transaction=upload.Transaction;
        if(!transaction.ready_to_commit())return;
        if(!transaction.commit())
        {
            CancelInitialUpload();
            return;
        }
        initialUpload=null;
        clear_surface_staging();
        _surface_batch=null;
        _surface_build_pending=false;
        _surface_request=new();
        _rebuild_nodes=new();
        _rebuild_columns=new();
        adopt_surface(transaction,upload.Snapshot!,new D{["cells"]=upload.Products!,["columns"]=upload.Columns});
        if(host is ChunkTerrain borderOwner)upload.Borders.TransferTo(borderOwner,transaction);
        else upload.Borders.Clear();
        if(OS.GetCmdlineUserArgs().Contains("trace"))GD.Print($"Published entrance {upload.Mouth} at camera {_surface_interest}, time_ms={Time.GetTicksMsec()}");
    }

    private long lastFlightEntranceCheck;
    public void service_surface(Vector3 point)
    {
        _surface_interest=point;
        if(_bundle.ContainsKey("local_only"))return;
        long now=(long)Time.GetTicksUsec();
        if(!wasUnderground && !Teleport && _bundle.Count>0 && flightLead.LengthSquared()>100*100 &&
            now-lastFlightEntranceCheck>=100000)
        {
            lastFlightEntranceCheck=now;
            var heading=flightLead.Normalized();
            D? next=null;
            float best=float.PositiveInfinity;
            foreach(var raw in _bundle["entrances"].AsGodotArray())
            {
                var entry=raw.AsGodotDictionary();
                var mouth=entry["point"].AsVector3();
                var offset=new Vector2(mouth.X-point.X,mouth.Z-point.Z);
                float along=offset.Dot(heading);
                if(along<0 || along>420 || !entrance_needed(entry,point))continue;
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
                if(incoming.Count<=64)ShowInitialEntrance(incoming,allowBuild:false);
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
            if(remaining.Count>0)
            {
                if(host!.Get("upload_budget_ms").AsDouble()<=0)return;
                var data=remaining[0].AsGodotDictionary();remaining.RemoveAt(0);var interior=material_for(data["key"].AsVector3I(),Get(data,"biome_ids",new A()).AsGodotArray());
                if(interior==null){clear_surface_staging();surface_status="Cave biome material rejected";return;}
                int style=interior.GetMeta("cave_style",0).AsInt32();var built=_renderer.node(data,snapshot["sources"].AsGodotDictionary(),interior,style,HostFlag("terrain_shadows"),Flag("specialize_insect_palette"));
                if(!built["valid"].AsBool()){clear_surface_staging();last_error=surface_status=built["reason"].AsString();return;}
                var node=built["node"].As<MeshInstance3D>();
                if(node!=null)
                {
                    stagedCellUpload=new CaveCellUpload(node,parentCollision);
                    if(host is ChunkTerrain borderTerrain&&borderTerrain.CanPrewarmCaveBorders)
                        (stagedBorderPreparation??=new()).Prepare(node,columns);
                    if(stagedCellUpload.Ready){_surface_staging["nodes"].AsGodotArray().Add(stagedCellUpload.Attach(this));stagedCellUpload.Dispose();stagedCellUpload=null;}
                }
                _renderer.release_uploaded_data(data);return;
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
            !committedInitialUpload&&now-_surface_poll_usec<250000)return;
        _surface_poll_usec=now;var wantedColumns=nearby_columns(point);if(_rebuild_nodes.Count>0)wantedColumns=_rebuild_columns.Duplicate();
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
        var bundle=_bundle;var work=worker();if(work is null)return;
        var result=new A();long generation=_generation;
        StartJob(new D{["kind"]="location",["generation"]=generation,["work"]=work,["result"]=result,["point"]=point},
            ()=>new D{["name"]=work.location_name(bundle,point)});
        locationPending=true;
    }
    public D debug_graph()
    {
        if(!OS.IsDebugBuild())return new();
        var report=CaveGraphDiagnostics.Build(Get(_bundle,"regions",new A()).AsGodotArray(),Get(_bundle,"connections",new A()).AsGodotArray());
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
            ["partition_readiness"]=PartitionReadinessDiagnostics,
            ["underground_state"]=UndergroundState,["cancelled_jobs"]=CancelledJobs,["worker_limit"]=auxiliaryWorkerLimit,
            ["jobs"]=JobDiagnostics()};
        return report;
    }
    public bool debug_export_graph()
    {
        if(!OS.IsDebugBuild())return false;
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
                ["stage"]=job["kind"].AsString()=="entrance-preview"?work.EntranceOperation:work.network.GenerationStage,
                ["task_completed"]=WorkerThreadPool.IsTaskCompleted(pair.Key.AsInt64()),["key"]=Get(job,"key")});
        }
        return result;
    }
    public string debug_text()=>$"Shared caves: {_cells.Count}/{_wanted.Count} cells, {_jobs.Count} jobs; entrance {surface_status}\n{_biome_debug}";
}

