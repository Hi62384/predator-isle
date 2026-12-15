using Godot;
using System;
using System.Diagnostics;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using PredatorIsle.Caves;
using PredatorIsle.Terrain;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

internal static class CaveStreamingRepairChecks
{
    internal static D Run(Node owner,Action<bool,string> require,bool productionGoldens=true)
    {
        var baseline=CaveCanonicalBaselines.Select(CaveCanonicalBaselines.CurrentPlatform());
        var baselineSelector=CaveCanonicalBaselines.CheckSelector(require);
        using var savedSources=CaveSavedConfigurationChecks.RetainIfRequested();
        bool lifetimeCollections=Array.IndexOf(OS.GetCmdlineUserArgs(),"cave-lifetime-phases")>=0;
        bool lifetimePhases=lifetimeCollections||Array.IndexOf(OS.GetCmdlineUserArgs(),"cave-lifetime-markers")>=0;
        void StartPhase(string name)
        {
            if(!lifetimePhases)return;
            Console.WriteLine("CAVE_LIFETIME_PHASE "+name+" START");Console.Out.Flush();
        }
        void FinishPhase(string name)
        {
            if(!lifetimePhases)return;
            Console.WriteLine("CAVE_LIFETIME_PHASE "+name+" DONE");Console.Out.Flush();
            if(!lifetimeCollections)return;
            Console.WriteLine("CAVE_LIFETIME_PHASE "+name+" GC_START");Console.Out.Flush();
            GC.Collect(GC.MaxGeneration,GCCollectionMode.Forced,true,true);GC.WaitForPendingFinalizers();
            GC.Collect(GC.MaxGeneration,GCCollectionMode.Forced,true,true);
            Console.WriteLine("CAVE_LIFETIME_PHASE "+name+" GC_DONE");Console.Out.Flush();
        }
        StartPhase("initial-networks");
        using var ground=new CaveDiscoveryFixture();
        CaveNetwork Network()
        {
            var graph=new CaveNetwork{activity=1};
            graph.configure(new Callable(ground,"_get_height"),new Callable(ground,"water"),17);
            return graph;
        }
        var cell=new Vector2I(-1,1);
        using var reference=Network();using var sliced=Network();
        var expected=reference.region(cell);
        require(expected["valid"].AsBool(),"Sliced discovery fixture did not generate active geology");
        int slices=0;double longest=0;D actual;
        var elapsed=Stopwatch.StartNew();
        while(true)
        {
            var clock=Stopwatch.StartNew();bool complete=sliced.TryRegion(cell,2,out actual);
            longest=Math.Max(longest,clock.Elapsed.TotalMilliseconds);slices++;
            if(complete)break;
            require(!sliced._regions.ContainsKey(cell),"Incomplete regional stages entered the canonical region cache");
            require(slices<100000,"Resumable regional discovery failed to make progress");
        }
        double slicedMilliseconds=elapsed.Elapsed.TotalMilliseconds;
        byte[] syntheticBytes=GD.VarToBytes(actual);
        require(baseline.Synthetic.MatchesHash(Convert.ToHexString(SHA256.HashData(syntheticBytes)),syntheticBytes.Length),
            "The active synthetic region changed from independently executed baseline e6cee692 on "+baseline.Identity);
        require(slices>4&&sliced.RegionalSlices>0,"Discovery still executes an entire active region as one operation");
        require(GD.VarToBytes(expected).SequenceEqual(GD.VarToBytes(actual)),
            "Resumable formation/navigation changed deterministic geological output: "+MigrationComparison.FirstDifference(expected,actual));
        using(var interrupted=Network())
        {
            double width=interrupted.half_width,room=interrupted.headroom;
            require(!interrupted.TryRegion(cell,.000001,out _),"Cancellation fixture did not park an unfinished region");
            using var cancellation=new CancellationTokenSource();cancellation.Cancel();bool cancelled=false;
            using(CaveJobCancellation.Enter(cancellation.Token))
                try{interrupted.TryRegion(cell,2,out _);}catch(OperationCanceledException){cancelled=true;}
            interrupted.CancelPendingRegion();
            require(cancelled&&!interrupted._regions.ContainsKey(cell)&&interrupted.half_width==width&&interrupted.headroom==room,
                "Cancelled regional discovery retained incomplete output or mutated route settings");
            require(GD.VarToBytes(expected).SequenceEqual(GD.VarToBytes(interrupted.region(cell))),
                "Restarting cancelled discovery changed the canonical cave layout");
        }
        FinishPhase("initial-networks");
        StartPhase("underground-membership");VerifyUnderground(require);FinishPhase("underground-membership");
        StartPhase("independent-publication");var publication=VerifyIndependentPublication(owner,require);FinishPhase("independent-publication");
        StartPhase("overlapping-cache");VerifyOverlappingCachedMouth(require);FinishPhase("overlapping-cache");
        StartPhase("entrance-interest");CaveEntranceInterestChecks.Run(require);FinishPhase("entrance-interest");
        StartPhase("entrance-admission");var admission=CaveEntranceAdmissionChecks.Run(owner,require);FinishPhase("entrance-admission");
        StartPhase("parent-readiness");var parentReadiness=CaveParentReadinessChecks.Run(owner,require);FinishPhase("parent-readiness");
        StartPhase("opening-reservation");var reservation=CaveOpeningReservationChecks.Run(require);FinishPhase("opening-reservation");
        StartPhase("worker-reservation");
        TerrainSchedulingRepairChecks.CheckPublicationNativeAllocation(require);
        using(var stream=new CaveStreamer{configuration=GD.Load<Resource>("res://config/caves/cave_settings.tres")})
        {
            require(stream.dispatch_allowance(4,0,true,4)==1&&stream.dispatch_allowance(4,1,true,4)==0,
                "Cave discovery can monopolize workers while urgent terrain is waiting");
            require(stream.dispatch_allowance(1,0,true,1)==0,
                "A single-worker surface deficit can be blocked by speculative cave work");
            stream._wanted[Vector3I.Zero]=true;stream.refill_pending();stream.refill_pending();
            require(stream._pending.Count==1,"Repeated refill queued the same cave cell twice");
            // A nonempty speculative tail must not prevent a newly eligible
            // visible cell from returning to the bounded dispatch queue.
            stream._wanted.Clear();stream._pending.Clear();
            var regained=new Vector3I(1,0,0);
            stream._wanted[regained]=true;
            for(int i=0;i<12;i++){var tail=new Vector3I(10+i,0,0);stream._wanted[tail]=true;stream._pending.Add(tail);}
            stream.refill_pending();
            require(stream._pending.Count==12&&stream._pending[0].AsVector3I()==regained,
                "A stale full pending tail displaced newly eligible visible work.");
            var preparedRim=new D{[new Vector2I(4,0)]=true};
            var forecastRim=new D{[Vector2I.Zero]=true};
            require(ReferenceEquals(CaveStreamer.SelectForegroundRimColumns(preparedRim,forecastRim,true,false),preparedRim)&&
                ReferenceEquals(CaveStreamer.SelectForegroundRimColumns(preparedRim,forecastRim,false,false),preparedRim)&&
                ReferenceEquals(CaveStreamer.SelectForegroundRimColumns(null,forecastRim,false,true),forecastRim)&&
                CaveStreamer.SelectForegroundRimColumns(null,forecastRim,true,true)==null&&
                CaveStreamer.SelectForegroundRimColumns(null,forecastRim,false,false)==null,
                "An active prepared rim was confused with speculative or already published entrance demand.");
            var eye=new Vector3(32,32,32);
            var visible=new Vector3I(2,0,0);var distant=new Vector3I(4,0,0);
            stream._pending.Clear();stream._pending.Add(distant);stream._pending.Add(visible);
            require(stream.VisibleDispatchIndex(eye,160)==1&&CaveStreamer.VisibleCell(visible,eye,160)&&
                !CaveStreamer.VisibleCell(distant,eye,160),"Visible interior selection incorrectly followed an unrelated entrance queue.");
            require(!CaveStreamer.CanPreemptForEntrance(visible,eye,eye,true,160)&&
                CaveStreamer.CanPreemptForEntrance(distant,eye,eye,true,160)&&
                CaveStreamer.CanPreemptForEntrance(visible,eye,eye,false,160),
                "Entrance preemption did not distinguish underground visible work from distant or surface speculation.");
            require(CaveStreamer.PreferVisibleInterior(true,1,false,2,true)&&
                CaveStreamer.PreferVisibleInterior(true,1,false,1,false)&&
                CaveStreamer.PreferVisibleInterior(true,1,true,2,false)&&
                !CaveStreamer.PreferVisibleInterior(true,1,false,1,true)&&
                !CaveStreamer.PreferVisibleInterior(true,1,true,2,true)&&
                !CaveStreamer.PreferVisibleInterior(false,1,false,2,false)&&
                !CaveStreamer.PreferVisibleInterior(true,-1,false,2,false),
                "Visible work must progress without starving a runnable entrance or inventing cave membership.");
            stream.Free();
        }
        FinishPhase("worker-reservation");
        var production=productionGoldens?VerifyBaselineLayouts(baseline,require):new A();
        return new D{["regional_slices"]=slices,["maximum_slice_ms"]=longest,
            ["sliced_region_elapsed_ms"]=slicedMilliseconds,["production_baseline_layouts"]=production,
            ["production_baseline_layouts_executed"]=productionGoldens,
            ["canonical_baseline"]=baseline.Evidence(),["canonical_baseline_selector_checks"]=baselineSelector,
            ["saved_configuration_anchor"]=savedSources?.Evidence??new D{["enabled"]=false},
            ["entrance_preview_admission"]=admission,
            ["independent_publication"]=publication,
            ["parent_readiness"]=parentReadiness,
            ["opening_reservations"]=reservation,
            ["canonical_region_sha256"]=Convert.ToHexString(SHA256.HashData(GD.VarToBytes(actual))),
            ["scope"]="Exact complete geological payload parity for synchronous/resumable/cancelled execution; canonical underground membership, separate mouth admission, pending deduplication and terrain worker reservation. Slice duration is measured, not a hard realtime promise."};
    }

    private static A VerifyBaselineLayouts(CaveCanonicalBaselines.Cohort baseline,Action<bool,string> require)
    {
        // Select only this runtime's independently executed original-e6
        // complete payloads, including entrances, geology and decorations.
        using var work=new CaveWorkload();
        require(work.configure(GD.Load<Resource>("res://config/world/terrain_settings.tres"),
            GD.Load<Resource>("res://config/caves/cave_settings.tres"),73921,0),"Production layout parity configuration failed");
        // Preserve the independently measured original geometry baseline on
        // its original generator. The new production layout has a separate
        // exact cold/sliced/discovery-order and actual field regression below.
        work.network.WalkableTunnelNetworks=false;
        var rows=new A();
        foreach(var expected in baseline.Production)
        {
            var cell=expected.Region;
            var timer=Stopwatch.StartNew();
            GD.Print($"CAVE_LAYOUT_PARITY starting production seed73921 region{cell}");
            var region=work.network.region(cell);byte[] bytes=GD.VarToBytes(region);
            string actual=Convert.ToHexString(SHA256.HashData(bytes));
            require(region["valid"].AsBool()&&expected.MatchesHash(actual,bytes.Length),
                "Production cave layout changed from e6cee692 on "+baseline.Identity+" at "+cell+
                ": "+actual+" ("+bytes.Length+" bytes), expected "+expected.Sha256+" ("+expected.Bytes+" bytes)");
            rows.Add(new D{["seed"]=73921,["region"]=cell,["sha256"]=actual,["payload_bytes"]=bytes.Length,
                ["expected_sha256"]=expected.Sha256,["expected_payload_bytes"]=expected.Bytes});
            GD.Print($"CAVE_LAYOUT_PARITY matched region{cell}, elapsed_ms={timer.Elapsed.TotalMilliseconds:0.0}, sha256={actual}");
        }
        using var current=new CaveWorkload();
        using var independent=new CaveWorkload();
        var terrain=GD.Load<Resource>("res://config/world/terrain_settings.tres");
        var caves=GD.Load<Resource>("res://config/caves/cave_settings.tres");
        require(current.configure(terrain,caves,73921,0)&&independent.configure(terrain,caves,73921,0),
            "Walking layout parity workers failed configuration");
        foreach(var expected in baseline.Production)
        {
            var cell=expected.Region;var generated=current.network.region(cell);
            independent.network.region(cell+Vector2I.Right);
            D sliced;while(!independent.network.TryRegion(cell,2,out sliced)){}
            require(GD.VarToBytes(generated).AsSpan().SequenceEqual(GD.VarToBytes(sliced)),
                "New production walking layout changed with discovery order or time slicing at "+cell);
            if(generated["valid"].AsBool())
                require(generated["tunnel_first"].AsBool()&&generated["entrances"].AsGodotArray().Count>0,
                    "Production cave lacks its walking exit at "+cell);
            rows.Add(new D{["seed"]=73921,["region"]=cell,["layout"]="tunnel-first",
                ["sha256"]=Convert.ToHexString(SHA256.HashData(GD.VarToBytes(generated)))});
        }
        return rows;
    }

    private static void VerifyOverlappingCachedMouth(Action<bool,string> require)
    {
        // Select an actual current, verified, multi-column startup mouth.
        // The former fixed coordinates belong to the retired cave layout.
        D? selectedMap=null,selectedMouth=null;
        using(var fixture=new CaveWorkload())
        {
            require(fixture.configure(GD.Load<Resource>("res://config/world/terrain_settings.tres"),
                GD.Load<Resource>("res://config/caves/cave_settings.tres"),73921,0),"Startup cache fixture configuration failed");
            for(int z=-1;z<=1&&selectedMap is null;z++)for(int x=-1;x<=1&&selectedMap is null;x++)
            {
                var scope=new Vector2I(x,z);var candidate=fixture.ReadStartupMap(scope);
                if(candidate is null)continue;
                foreach(var raw in candidate["entrances"].AsGodotArray())
                {
                    var entry=raw.AsGodotDictionary();
                    if(entry["region"].AsVector2I()!=scope||
                        CaveWorkload.FootprintColumns(entry,candidate["regions"].AsGodotArray()).Count<2)continue;
                    string path=CaveWorkload.EntrancePath(entry["point"].AsVector3());
                    if(!ResourceLoader.Exists(path))continue;
                    using var asset=ResourceLoader.Load<Resource>(path,"",ResourceLoader.CacheMode.Ignore);
                    if(asset is null||!CaveWorkload.HasCurrentEntranceGeometry(asset)||
                        asset.GetMeta("signature","").AsString()!=fixture.MapSignature())continue;
                    selectedMap=candidate;selectedMouth=entry;break;
                }
            }
        }
        require(selectedMap is not null&&selectedMouth is not null,"No current multi-column production entrance bake; regenerate startup caves");
        var map=selectedMap!;var mouth=selectedMouth!;
        using var bake=ResourceLoader.Load<Resource>(CaveWorkload.EntrancePath(mouth["point"].AsVector3()),"",ResourceLoader.CacheMode.Ignore);
        var original=CaveWorkload.ReadEntranceCells(bake)!;
        using var host=new ChunkTerrain{nested_rings=false};
        using var stream=new CaveStreamer{host=host,configuration=GD.Load<Resource>("res://config/caves/cave_settings.tres")};
        try
        {
            stream._bundle=map.Duplicate();stream._bundle["entrances"]=new A{mouth};
            var full=CaveWorkload.FootprintColumns(mouth,map["regions"].AsGodotArray());
            var addition=full.Duplicate();var overlap=addition.Keys.First();addition.Remove(overlap);
            var requested=full.Duplicate();requested[new Vector2I(1000,1000)]=true;
            require(addition.Count>0,"The overlapping production bake fixture has no new columns");
            require(stream.TryCachedEntrance(requested,addition,out var cells,out var point,out var materials),
                "An overlapping published mouth forced regeneration instead of reusing its exact remaining baked cells");
            require(point==mouth["point"].AsVector3()&&materials.RecursiveEqual(bake.GetMeta("columns").AsGodotDictionary()),
                "Overlapping entrance reuse lost the canonical mouth or shared-edge material sources");
            require(addition.Keys.All(column=>cells.Any(value=>
                new Vector2I(value.AsGodotDictionary()["key"].AsVector3I().X,value.AsGodotDictionary()["key"].AsVector3I().Z)==column.AsVector2I())),
                "An overlapping cached upload omitted a requested surface column");
            foreach(var value in cells)
            {
                var key=value.AsGodotDictionary()["key"].AsVector3I();
                require(addition.ContainsKey(new Vector2I(key.X,key.Z))&&
                    GD.VarToBytes(value).AsSpan().SequenceEqual(GD.VarToBytes(original.Single(candidate=>candidate.AsGodotDictionary()["key"].AsVector3I()==key))),
                    "An appended cached cell duplicated existing geometry or changed its material/collision payload");
            }
            var request=stream.EntranceCacheRequest(requested,addition);byte[] requestBytes=GD.VarToBytes(request);
            using var preparation=new CaveWorkload();
            var prepared=preparation.PrepareEntranceSurface(map,request,true,false);
            using(var configured=new CaveWorkload())
            {
                require(configured.configure(host.settings,host.cave_settings,host.world_seed,host.water_level),
                    "Cached entrance water-mask worker failed configuration");
                var withOcean=configured.PrepareEntranceSurface(map,request,true,false);
                var ocean=withOcean["ocean_ground_columns"].AsGodotDictionary();
                require(withOcean["cache_hit"].AsBool()&&withOcean["owned_columns"].AsGodotDictionary().RecursiveEqual(addition)&&
                    ocean.Count==addition.Count,"Cached entrance omitted or sampled foreign water-mask columns");
                foreach(var pair in ocean)
                {
                    var column=pair.Key.AsVector2I();
                    var expected=new float[64];
                    for(int z=0;z<8;z++)for(int x=0;x<8;x++)
                        expected[x+z*8]=(float)((TerrainMeshBuilder)configured.builder)._get_height(
                            column.X*64.0+x*8+4,column.Y*64.0+z*8+4,false);
                    require(addition.ContainsKey(pair.Key)&&expected.AsSpan().SequenceEqual(pair.Value.AsFloat32Array()),
                        "Cached entrance water mask differs from canonical worker terrain");
                }
            }
            require(prepared["cache_hit"].AsBool()&&CaveStreamer.PreparedEntranceMatches(prepared,requested,addition,true),
                "A verified worker cache result failed to retain the requested append partition");
            var changedAddition=addition.Duplicate();changedAddition.Remove(changedAddition.Keys.First());
            require(!CaveStreamer.PreparedEntranceMatches(prepared,requested,changedAddition,true)&&
                !CaveStreamer.PreparedEntranceMatches(prepared,requested,addition,false),
                "A completed subset upload survived a different published cut in the same region");

            // The next cache read may run while this one-column predecessor is
            // still hidden. Planning against it must not publish it or alter
            // the current mask/rim, and the decoded result is unusable until
            // exactly that predecessor has actually committed.
            var expectedCut=new D{[overlap]=true};
            var futureFocus=mouth["point"].AsVector3()+Vector3.Right*64;
            stream._bundle["entrances"]=new A{new D{["point"]=futureFocus,["columns"]=expectedCut},mouth};
            stream._detail_columns=expectedCut.Duplicate();
            var actualCut=stream._surface_columns;var actualRim=stream.PendingRimColumns;
            byte[] mapBefore=GD.VarToBytes(stream._bundle),cutBefore=GD.VarToBytes(expectedCut);
            var futureColumns=stream.AnticipatedEntranceColumns(futureFocus,expectedCut);
            require(futureColumns.RecursiveEqual(full)&&futureColumns.Count<=64&&stream._surface_transaction==null&&
                ReferenceEquals(actualCut,stream._surface_columns)&&actualCut.Count==0&&
                ReferenceEquals(actualRim,stream.PendingRimColumns)&&stream._detail_columns.RecursiveEqual(expectedCut)&&
                mapBefore.AsSpan().SequenceEqual(GD.VarToBytes(stream._bundle))&&cutBefore.AsSpan().SequenceEqual(GD.VarToBytes(expectedCut)),
                "Anticipated cache planning changed the published cut, current terrain demand or canonical map");
            var futureRequest=stream.EntranceCacheRequest(futureColumns,addition);
            byte[] futureRequestBytes=GD.VarToBytes(futureRequest);
            var futurePrepared=preparation.PrepareEntranceSurface(map,futureRequest,true,false);
            require(futurePrepared["cache_hit"].AsBool()&&
                !CaveStreamer.PreparedEntranceMatches(futurePrepared,futureColumns,futureColumns,false)&&
                !CaveStreamer.PreparedEntranceMatches(futurePrepared,futureColumns,futureColumns,true),
                "A future decoded mouth became usable before its expected predecessor committed");
            using(var predecessor=new CaveSurfaceTransaction{committed=true})
            {
                stream._surface_transaction=predecessor;stream._surface_columns=expectedCut;
                var remaining=futureColumns.Duplicate();foreach(var column in stream._surface_columns.Keys)remaining.Remove(column);
                require(CaveStreamer.PreparedEntranceMatches(futurePrepared,futureColumns,remaining,true)&&
                    GD.VarToBytes(futurePrepared["cells"]).AsSpan().SequenceEqual(GD.VarToBytes(prepared["cells"])),
                    "Committing the exact predecessor did not preserve the future mouth's original cached payload");
                remaining.Remove(remaining.Keys.First());
                require(!CaveStreamer.PreparedEntranceMatches(futurePrepared,futureColumns,remaining,true),
                    "A different intervening cut consumed a stale anticipated cache subset");
                stream._surface_transaction=null;stream._surface_columns=actualCut;
            }
            using(var cancellation=new CancellationTokenSource())
            using(var loaded=new ManualResetEventSlim())
            using(var release=new ManualResetEventSlim())
            {
                bool workerThread=false;
                var active=Task.Run(()=>
                {
                    using var scope=CaveJobCancellation.Enter(cancellation.Token);
                    return CaveWorkload.ReadEntranceCache(futureRequest,()=>
                    {workerThread=OS.GetThreadCallerId()!=OS.GetMainThreadId();loaded.Set();release.Wait();});
                });
                try
                {
                    require(loaded.Wait(TimeSpan.FromSeconds(10)),"Background entrance cache read failed to reach its owned loaded resource");
                    cancellation.Cancel();release.Set();bool cancelled=false;
                    try{active.GetAwaiter().GetResult();}catch(OperationCanceledException){cancelled=true;}
                    require(workerThread&&cancelled,"An active worker cache read ignored cancellation after acquiring its native resource");
                }
                finally
                {
                    cancellation.Cancel();release.Set();
                    try{active.GetAwaiter().GetResult();}catch(OperationCanceledException){}
                }
            }
            var reused=CaveWorkload.ReadEntranceCache(futureRequest);
            require(reused["valid"].AsBool()&&GD.VarToBytes(reused["cells"]).AsSpan().SequenceEqual(GD.VarToBytes(prepared["cells"]))&&
                requestBytes.AsSpan().SequenceEqual(GD.VarToBytes(request))&&futureRequestBytes.AsSpan().SequenceEqual(GD.VarToBytes(futureRequest)),
                "Cancelling an active bake read corrupted later cache reuse or its immutable request");
            stream._bundle["entrances"]=new A{mouth};
            require(!stream.TryCachedEntrance(addition,addition,out _,out _,out _),
                "A partial mouth without its overlapping published columns was accepted as a complete cut");
            stream._bundle["cell"]=map["cell"].AsVector2I()+Vector2I.Right;
            require(!stream.TryCachedEntrance(requested,addition,out _,out _,out _),
                "A bake from another canonical discovery halo was reused despite differing regional geometry");
            stream._bundle["cell"]=map["cell"];stream._bundle["baked_signature"]="stale";
            require(!stream.TryCachedEntrance(requested,addition,out _,out _,out _),
                "Overlapping entrance reuse accepted a stale world configuration signature");
        }
        finally {stream._surface_transaction=null;stream.Free();host.Free();}
    }

    private static D VerifyIndependentPublication(Node owner,Action<bool,string> require)
    {
        using var host=new ChunkTerrain{nested_rings=true};
        using var stream=new CaveStreamer{host=host,configuration=GD.Load<Resource>("res://config/caves/cave_settings.tres")};
        using var mesh=new ArrayMesh();using var arrays=new A();arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex]=new[]{Vector3.Zero,Vector3.Right*64,Vector3.Back*64,new Vector3(64,0,64)};
        arrays[(int)Mesh.ArrayType.Index]=new[]{0,1,2,1,3,2};
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,arrays);
        using var shader=new Shader{Code="shader_type spatial;\nvarying vec3 forest_local_position;\nvoid vertex() {forest_local_position=VERTEX;}\nvoid fragment() {ALBEDO=vec3(.5);}"};
        using var material=new ShaderMaterial{Shader=shader};mesh.SurfaceSetMaterial(0,material);
        var oldParent=new MeshInstance3D{Mesh=mesh};var distant=new MeshInstance3D{Mesh=mesh,Position=Vector3.Right*256};
        var replacement=new MeshInstance3D{Mesh=mesh};
        oldParent.SetMeta("tile",Vector3I.Zero);replacement.SetMeta("tile",Vector3I.Zero);distant.SetMeta("tile",new Vector3I(4,0,0));
        owner.AddChild(oldParent);owner.AddChild(distant);owner.AddChild(replacement);
        MeshInstance3D Patch()
        {
            var patch=new MeshInstance3D{Mesh=mesh,Visible=false};patch.SetMeta("cave_cell",Vector3I.Zero);
            patch.AddChild(new StaticBody3D{Name="CaveCollision",CollisionLayer=0,CollisionMask=0});
            owner.AddChild(patch);return patch;
        }
        D Snapshot(MeshInstance3D parent)=>new(){["sources"]=new D{[Vector3I.Zero.ToString()]=new D{
            ["node"]=parent,["mesh"]=mesh,["origin"]=parent.GlobalPosition}}};
        var hidden=Patch();var openedPatch=Patch();
        using var stale=new CaveSurfaceTransaction();using var opened=new CaveSurfaceTransaction();
        try
        {
            var unobserved=stream.PartitionReadinessDiagnostics;
            require(!unobserved["observed"].AsBool()&&!unobserved["blocked"].AsBool()&&
                unobserved["reason"].AsString()=="Unobserved"&&unobserved["checks"].AsInt64()==0,
                "A new cave stream invented a partition-readiness decision");
            host._active_chunks[Vector3I.Zero]=oldParent;
            var duplicateKey=new Vector3I(9,9,0);host._active_chunks[duplicateKey]=oldParent;
            using var parentSnapshot=stream.active_parent_nodes();
            require(parentSnapshot.Count==2&&parentSnapshot.All(value=>value.AsGodotObject()==oldParent),
                "Active-parent snapshot changed duplicate-value semantics");
            host._active_chunks[Vector3I.Zero]=replacement;host._active_chunks.Remove(duplicateKey);
            using var nextParentSnapshot=stream.active_parent_nodes();
            require(parentSnapshot.Count==2&&parentSnapshot.All(value=>value.AsGodotObject()==oldParent)&&
                nextParentSnapshot.Count==1&&nextParentSnapshot[0].AsGodotObject()==replacement,
                "A later terrain ownership mutation changed an earlier parent snapshot");
            parentSnapshot.Clear();
            require(host._active_chunks.Count==1&&host._active_chunks[Vector3I.Zero].AsGodotObject()==replacement&&
                nextParentSnapshot.Count==1&&GodotObject.IsInstanceValid(oldParent),
                "Clearing a parent snapshot changed live ownership, another snapshot or borrowed nodes");
            host._active_chunks[Vector3I.Zero]=oldParent;
            stream._bundle=new D{["entrances"]=new A()};stream._detail_columns[Vector2I.Zero]=true;
            require(stream.partition_ready(new A{oldParent,distant}),
                "Unchanged mouth parents made an unrelated ready chunk wait for an entrance");
            require(stream.partition_ready(new A{replacement,distant}),
                "Unopened cave preparation held back complete solid terrain");
            stream._bundle["entrances"]=new A{
                new D{["point"]=new Vector3(32,0,32),["columns"]=new D{[Vector2I.Zero]=true}},
                new D{["point"]=new Vector3(300,0,0),["columns"]=new D{[new Vector2I(4,0)]=true}},
                new D{["point"]=new Vector3(500,0,0),["columns"]=new D{[new Vector2I(7,0)]=true}}};
            var firstMouth=stream.nearby_columns(Vector3.Zero);
            require(firstMouth.Count==1&&firstMouth.ContainsKey(Vector2I.Zero)&&
                stream.PendingRimColumns.ContainsKey(new Vector2I(4,0))&&
                !stream.PendingRimColumns.ContainsKey(new Vector2I(7,0)),
                "Rim preparation did not look ahead exactly one mouth independently of the current cut");
            var aheadRim=stream.PendingRimColumns;stream.nearby_columns(Vector3.Zero);
            require(ReferenceEquals(aheadRim,stream.PendingRimColumns),"An unchanged one-mouth rim forecast invalidated terrain priorities");
            byte[] rimBefore=GD.VarToBytes(aheadRim);
            stream.AnticipatedEntranceColumns(Vector3.Zero,firstMouth);
            require(ReferenceEquals(aheadRim,stream.PendingRimColumns)&&rimBefore.AsSpan().SequenceEqual(GD.VarToBytes(aheadRim))&&
                stream._surface_columns.Count==0&&stream._surface_transaction==null,
                "A future cache plan changed the real nonempty rim demand or pretended its predecessor was published");
            stream._bundle["entrances"]=new A{new D{["point"]=new Vector3(300,0,0),
                ["columns"]=new D{[new Vector2I(4,0)]=true}}};
            require(stream.nearby_columns(Vector3.Zero).Count==0&&stream.PendingRimColumns.ContainsKey(new Vector2I(4,0)),
                "A hidden nearby exit neither retained its rim gate nor exposed the required ground dependency");
            var hiddenPreparation=stream.PreparationColumns(Vector3.Zero);
            require(hiddenPreparation.Count==1&&hiddenPreparation.ContainsKey(new Vector2I(4,0))&&
                stream._surface_transaction==null&&stream._surface_columns.Count==0&&
                !host.HasCaveRimCoverage(hiddenPreparation),
                "Preparing a hidden exit must not claim a published cut or bypass its missing rim");
            var pendingRim=stream.PendingRimColumns;stream.nearby_columns(Vector3.Zero);
            require(ReferenceEquals(pendingRim,stream.PendingRimColumns),"An unchanged rim dependency invalidated cached terrain priorities");
            stream.nearby_columns(new Vector3(5000,0,0));
            require(stream.PendingRimColumns.Count==0,"Leaving an exit interest retained irrelevant surface work");
            stream._bundle["entrances"]=new A();
            var columns=new D{[Vector2I.Zero]=true};
            require(stale.prepare(new A{oldParent},new A{hidden},columns,Vector2.Zero)&&stale.ready_to_commit(),
                "Stale-parent fixture could not prepare a hidden entrance");
            int writes=stale.StateWrites;
            var preparedObservation=stale.ReadinessDiagnostics;
            require(preparedObservation["prepared"].AsBool()&&preparedObservation["ready"].AsBool()&&
                preparedObservation["inputs_current"].AsBool()&&!preparedObservation["committed"].AsBool()&&
                stale.StateWrites==writes&&!hidden.Visible&&oldParent.GetSurfaceOverrideMaterial(0)==null,
                "Observing a prepared cave transaction changed visual/physics state");
            var originalPosition=oldParent.Position;oldParent.Position+=Vector3.Right;
            var changedObservation=stale.ReadinessDiagnostics;
            require(!changedObservation["inputs_current"].AsBool()&&!changedObservation["ready"].AsBool()&&
                stale.StateWrites==writes&&!stale.committed,
                "Readiness observation missed a changed parent or advanced the transaction");
            oldParent.Position=originalPosition;
            require(stale.ReadinessDiagnostics["inputs_current"].AsBool()&&stale.ready_to_commit(),
                "Readiness observation cached a stale parent transform");
            stream._surface_prepared=stale;
            stream._surface_staging=new D{["request"]=new D{["snapshot"]=Snapshot(oldParent),["columns"]=columns},
                ["nodes"]=new A{hidden},["data"]=new D{["columns"]=columns,["cells"]=new A{new D{["key"]=Vector3I.Zero}}}};
            host._active_chunks[Vector3I.Zero]=replacement;
            stream.partition_committed();
            require(!stale.committed&&stream._surface_transaction==null&&stream._surface_prepared==null&&
                !hidden.Visible&&hidden.GetNode<StaticBody3D>("CaveCollision").CollisionLayer==0&&
                oldParent.GetSurfaceOverrideMaterial(0)==null&&replacement.GetSurfaceOverrideMaterial(0)==null,
                "An independent terrain publication committed an entrance against retired parents");
            host._active_chunks[Vector3I.Zero]=oldParent;
            require(opened.prepare(new A{oldParent},new A{openedPatch},columns,Vector2.Zero)&&opened.commit(),
                "Open-mouth fixture could not publish its initial cut");
            stream._surface_transaction=opened;stream._surface_snapshot=Snapshot(oldParent);stream._surface_columns=columns;
            require(!stream.partition_ready(new A{replacement,distant}),
                "A published opening changed parents without an atomic replacement portal");
            var blocked=stream.PartitionReadinessDiagnostics;
            require(blocked["observed"].AsBool()&&blocked["blocked"].AsBool()&&!blocked["ready"].AsBool()&&
                blocked["reason"].AsString()=="FallbackPreparation"&&blocked["ring_rebind_result"].AsString()=="NoncanonicalParent"&&
                blocked["rebuild_parents"].AsInt32()==2&&blocked["published_columns"].AsGodotArray().Count==1&&
                blocked["detail_columns"].AsGodotArray().Count==1,
                "Partition readiness did not identify the actual fallback wait and current cut");
            long checks=blocked["checks"].AsInt64(),serial=stream._surface_serial;
            var requestBefore=GD.VarToBytes(stream._surface_request);
            var repeated=stream.PartitionReadinessDiagnostics;
            require(repeated["checks"].AsInt64()==checks&&stream._surface_serial==serial&&stream.job_count()==0&&
                requestBefore.AsSpan().SequenceEqual(GD.VarToBytes(stream._surface_request))&&
                !stream.ParentCollisionPreparation.HasPending&&stream._surface_prepared==null,
                "Reading partition diagnostics dispatched, collected or rebuilt work");
            require(opened.committed&&openedPatch.Visible&&openedPatch.GetNode<StaticBody3D>("CaveCollision").CollisionLayer==1,
                "Waiting for replacement terrain disabled the existing cave lining or collision");
            require(stream.partition_ready(new A{oldParent,distant}),"Restored parent ownership did not clear the readiness wait");
            var ready=stream.PartitionReadinessDiagnostics;
            require(ready["ready"].AsBool()&&!ready["blocked"].AsBool()&&ready["blocked_ms"].AsDouble()==0&&
                ready["reason"].AsString()=="UnchangedParents"&&ready["checks"].AsInt64()==checks+1,
                "A successful readiness decision retained an earlier blocked reason or duration");
            stream.shutdown();stream.shutdown();
            var stoppedObservation=stream.PartitionReadinessDiagnostics;
            require(stoppedObservation["stopped"].AsBool()&&!stoppedObservation["observed"].AsBool()&&
                !stoppedObservation["blocked"].AsBool()&&stoppedObservation["reason"].AsString()=="Stopped"&&
                stoppedObservation["checks"].AsInt64()==0&&stoppedObservation["blocked_ms"].AsDouble()==0,
                "Stopped cave stream retained a previous publication wait");
            return new D{["solid_ground_publication"]=true,["stale_parent_rejected"]=true,
                ["active_parent_snapshot_independent"]=true,["duplicate_parent_values_preserved"]=true,
                ["readiness_observation_is_read_only"]=true,["parent_transform_observed_fresh"]=true,
                ["blocked_ready_shutdown_reason_reset"]=true,["trace_required_for_logging"]=true};
        }
        finally
        {opened.reset();stream._surface_transaction=null;host._active_chunks.Clear();hidden.Free();openedPatch.Free();oldParent.Free();distant.Free();replacement.Free();stream.Free();host.Free();}
    }

    private static void VerifyUnderground(Action<bool,string> require)
    {
        using var settings=GD.Load<Resource>("res://config/world/terrain_settings.tres").DuplicateDeep(Resource.DeepDuplicateMode.All);
        using var caves=GD.Load<Resource>("res://config/caves/cave_settings.tres").DuplicateDeep(Resource.DeepDuplicateMode.All);
        using var sampler=new TerrainMeshBuilder{settings=settings,world_seed=73921,water_level=0};sampler._configure_noise();
        using var host=new ChunkTerrain{_settings_snapshot=settings,_sampler=sampler,world_seed=73921,water_level=0};
        using var stream=new CaveStreamer{host=host,configuration=caves};
        try
        {
            float ground=(float)sampler._sample_normal_height(20,20);
            var inside=new Vector3(20,ground-70,20);
            require(!stream.underground_interest(inside),"Terrain height alone was treated as evidence of a cave");
            require(!stream.position_ready(inside),"An unknown buried actor was declared ready before its canonical cave field existed");
            require(stream.position_ready(new Vector3(20,ground+2,20)),"Unknown cave discovery blocked an ordinary surface actor");
            using var work=stream.worker()!;require(work is not null,"Could not create production cave membership worker");
            var field=(CaveField)work!.field;field.clear();
            require(field.append_feature(new Vector3(0,ground-75,20),new Vector3(60,ground-75,20),new Vector2(12,20),0),
                "Membership fixture cave was not admitted");
            var bundle=work.CompiledFields!.Stamp(new D{["cell"]=Vector2I.Zero,["regions"]=new A(),["connections"]=new A(),["entrances"]=new A()});
            require(work.CompiledFields.Use(bundle[CaveCompiledFields.BundleId].AsInt64(),field,field.height,()=>true),
                "Could not share canonical membership field");
            stream._bundle=bundle;stream._region=Vector2I.Zero;
            require(stream.underground_interest(inside)&&stream.DeepUndergroundInterest(inside),
                "Actual deep cave membership was not recognized");
            require(!stream.underground_interest(new Vector3(20,ground-.2f,20)),
                "A surface camera briefly below terrain entered underground mode");
            var outside=new Vector3(130,ground-70,20);
            require(!stream.underground_interest(outside),
                "Underground state persisted through rock outside the canonical cave field");
            require(stream.position_ready(outside),"Confirmed space outside the complete cave field waited for unrelated cells");
            stream._bundle=new D();
            require(!stream.position_ready(outside),"A stale previous bundle certified readiness while new cave membership was unknown");
            require(!stream.underground_interest(inside)&&!stream.DeepUndergroundInterest(inside),
                "A previous regional field suspended surface work after current discovery became unknown");
            stream._bundle=bundle;
            require(stream.underground_interest(inside),"A valid return to the cave lost its immutable field");
            var mouth=new D{["point"]=inside+Vector3.Up*20,["columns"]=new D{[Vector2I.Zero]=true}};
            stream._bundle["entrances"]=new A{mouth};stream._surface_columns[Vector2I.Zero]=true;
            require(!stream.DeepUndergroundInterest(inside),"Surface streaming was deferred while approaching a published exit");
            require(!stream.DeferFinePreview(new Vector3I(100,100,0)),"Unrelated surface tiles depend on cave discovery");
            stream._bundle=work.CompiledFields.Stamp(new D{["cell"]=Vector2I.Zero,["regions"]=new A(),
                ["connections"]=new A(),["entrances"]=new A()});
            require(!stream.underground_interest(inside)&&!stream.position_ready(inside)&&stream.NeedsWorker,
                "A cached bundle without resident compiled geometry neither waited nor requested a bounded membership worker");
            require(work.PrepareMembership(stream._bundle),"A cached bundle could not prepare canonical membership");
            work.CompiledFields.Clear();
            using var restored=new CaveField();
            long stamp=stream._bundle[CaveCompiledFields.BundleId].AsInt64();
            require(!work.CompiledFields.TryAdopt(stamp,restored,field.height),"The shared geometry cache was not evicted by the revisit fixture");
            require(work.PrepareMembership(stream._bundle)&&work.CompiledFields.TryAdopt(stamp,restored,field.height),
                "A worker retaining the same bundle failed to restore its evicted shared membership geometry");
        }
        finally {stream.shutdown();stream.Free();host.Free();}
    }
}
