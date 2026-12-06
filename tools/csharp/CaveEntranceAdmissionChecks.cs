using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using PredatorIsle.Caves;
using PredatorIsle.Terrain;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

/// <summary>Admission across one hidden upload and the one completed cache slot.</summary>
internal static class CaveEntranceAdmissionChecks
{
    internal static D Run(Node owner,Action<bool,string> require)
    {
        var forecastRegion=new Vector2I(-1,2);
        var bakedForecast=new D{["cell"]=forecastRegion,["baked_signature"]="verified-on-read"};
        require(CaveStreamer.PreferBakedForecast(bakedForecast,forecastRegion,true) &&
            !CaveStreamer.PreferBakedForecast(bakedForecast,forecastRegion,false) &&
            !CaveStreamer.PreferBakedForecast(bakedForecast,forecastRegion+Vector2I.Right,true) &&
            !CaveStreamer.PreferBakedForecast(new D{["cell"]=forecastRegion},forecastRegion,true),
            "Forecast cache preference suppressed an uncached, unsigned or unrelated entrance");
        require(CaveStreamer.DeepDiscoveryCandidate(new Vector3(0,-500,0),0,true)&&
            !CaveStreamer.DeepDiscoveryCandidate(new Vector3(0,-100,0),0,true)&&
            !CaveStreamer.DeepDiscoveryCandidate(new Vector3(0,-500,0),0,false)&&
            !CaveStreamer.DeepDiscoveryCandidate(Vector3.Inf,0,true)&&
            !CaveStreamer.DeepDiscoveryCandidate(Vector3.Zero,double.NaN,true),
            "Deep discovery worker hints misclassified surface, completed, or non-finite positions");
        require(TerrainWorkerAllocation.CaveReservation(4,true,false,true,true,false,parallelDiscoveryDemand:true)==2&&
            TerrainWorkerAllocation.CaveReservation(4,true,true,true,true,false,parallelDiscoveryDemand:true)==2,
            "Deep discovery did not retain the existing bounded terrain/cave worker split");
        var deferredRefinement=VerifyDeferredCanonicalRefinement(owner,require);
        using var host=new ChunkTerrain{nested_rings=true,upload_budget_ms=1.5};
        using var stream=new CaveStreamer{host=host,
            configuration=GD.Load<Resource>("res://config/caves/cave_settings.tres")};
        using var arrays=new A();arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex]=new[]{Vector3.Zero,Vector3.Right*160,Vector3.Back*160,new Vector3(160,0,160)};
        var topology=new TerrainRingTopology().Get(1,false,TerrainRingLayout.Mask.None);
        arrays[(int)Mesh.ArrayType.Index]=topology.Indices.ToArray();
        const BindingFlags fields=BindingFlags.Instance|BindingFlags.NonPublic;
        var uploadField=typeof(CaveStreamer).GetField("initialUpload",fields)!;
        var readyField=typeof(CaveStreamer).GetField("generatedSurface",fields)!;
        var previewField=typeof(CaveStreamer).GetField("previewPending",fields)!;
        var capacityField=typeof(CaveStreamer).GetField("auxiliaryWorkerLimit",fields)!;
        var renderField=typeof(ChunkTerrain).GetField("committedRender",fields)!;
        var flightType=typeof(ChunkTerrain).GetNestedType("FlightTile",BindingFlags.NonPublic)!;
        var flights=(System.Collections.IDictionary)typeof(ChunkTerrain).GetField("flightNodes",fields)!.GetValue(host)!;
        var displayed=new List<MeshInstance3D>();
        var fineTopology=new TerrainRingTopology().Get(32,false,TerrainRingLayout.Mask.None);
        using var fineArrays=new A();fineArrays.Resize((int)Mesh.ArrayType.Max);
        fineArrays[(int)Mesh.ArrayType.Vertex]=Enumerable.Range(0,33*33).Select(i=>new Vector3(i%33,0,i/33)).ToArray();
        fineArrays[(int)Mesh.ArrayType.Index]=fineTopology.Indices.ToArray();
        using var fineMesh=new ArrayMesh();fineMesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,fineArrays);
        typeof(ChunkTerrain).GetField("ringLayout",fields)!.SetValue(host,new TerrainRingLayout(32,1,4000));
        void PublishThrough(int lastX)
        {
            var published=new Dictionary<Vector3I,TerrainRingMeshGeometry.Data>();
            for(int z=-1;z<=0;z++)for(int x=-1;x<=lastX;x++)
            {
                var patch=new TerrainRingLayout.Patch(new Vector3I(x,z,1),160,default);
                published[patch.Key]=new TerrainRingMeshGeometry.Data(patch,topology,arrays,
                    Array.Empty<byte>(),0,0,-1,Array.Empty<byte>(),0);
            }
            renderField.SetValue(host,published);
            flights.Clear();foreach(var node in displayed)node.Free();displayed.Clear();
            require(!host.HasCaveRimCoverage(Column(0)),"Coarse numerical terrain alone certified an attached one-metre cave rim");
            // The runtime now requires actual visible, unmorphed one-metre
            // surfaces. Preserve that gate in this scheduling fixture too.
            for(int z=-5;z<5;z++)for(int x=-5;x<(lastX+1)*5;x++)
            {
                var cell=new Vector2I(x,z);var patch=new TerrainRingLayout.Patch(new Vector3I(x,z,0),32,default);
                var data=new TerrainRingMeshGeometry.Data(patch,fineTopology,fineArrays,Array.Empty<byte>(),0,0,-1,Array.Empty<byte>(),0);
                var node=new MeshInstance3D{Mesh=fineMesh,Position=new Vector3(x*32,0,z*32)};owner.AddChild(node);displayed.Add(node);
                var tile=Activator.CreateInstance(flightType,node,data)!;
                flightType.GetProperty("CanonicalRim")!.SetValue(tile,true);flights.Add(cell,tile);
            }
        }
        D Column(int x)=>new(){[new Vector2I(x,0)]=true};
        D Mouth(float x,int column)=>new(){["point"]=new Vector3(x,25,32),["columns"]=Column(column)};
        var current=Column(0);var next=Column(0);next[new Vector2I(1,0)]=true;
        var mouths=new A{Mouth(32,0),Mouth(96,1),Mouth(300,4)};
        stream._bundle=new D{["entrances"]=mouths,["cell"]=Vector2I.Zero,
            ["baked_signature"]="admission-fixture",[CaveCompiledFields.BundleId]=7L};
        stream._surface_interest=Vector3.Zero;stream._protected_point=Vector3.Zero;
        stream._detail_columns=current.Duplicate();
        var ready=new D{["valid"]=true,["cache_hit"]=true,["append"]=true,
            ["columns"]=next,["source_columns"]=Column(1),["bundle_id"]=7L,["cells"]=new A()};
        var uploadType=typeof(CaveStreamer).GetNestedType("EntranceUpload",BindingFlags.NonPublic)!;
        var upload=Activator.CreateInstance(uploadType,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,
            binder:null,args:new object[]{current,current,new D(),new A(),new Vector3(32,25,32),false},culture:null)!;
        uploadField.SetValue(stream,upload);readyField.SetValue(stream,ready);capacityField.SetValue(stream,4L);
        var ordinary=new Vector3I(8,-4,8);
        try
        {
            // Seed a real pending-rim reference, then make its requested
            // published owners available without touching that demand object.
            PublishThrough(0);stream.nearby_columns(Vector3.Zero);
            var rim=stream.PendingRimColumns;require(rim.Count>0,"Admission fixture has no pending rim identity to preserve");
            PublishThrough(2);
            byte[] mapBefore=GD.VarToBytes(stream._bundle),cutBefore=GD.VarToBytes(stream._surface_columns),
                detailBefore=GD.VarToBytes(stream._detail_columns),readyBefore=GD.VarToBytes(ready);
            require(stream.NeedsFollowingEntrancePreview(),"A ready cached mouth lost the exact supported successor's next worker lane");
            int last=stream.dispatch_allowance(4,3,false,4);
            require(last==1&&!stream.CanDispatchInterior(last,ordinary,Vector3.Zero)&&
                stream.CanDispatchInterior(2,ordinary,Vector3.Zero),
                "Interior refill consumed the last required preview lane or reserved more than one of four workers");
            require(!stream.CanDispatchInterior(0,Vector3I.Zero,Vector3.Zero)&&
                stream.CanDispatchInterior(1,Vector3I.Zero,Vector3.Zero),
                "Preview priority exceeded the shared budget or blocked the current underfoot cave cell");
            require(CaveStreamer.CanPreemptForEntrance(ordinary,Vector3.Zero,Vector3.Zero)&&
                !CaveStreamer.CanPreemptForEntrance(Vector3I.Zero,Vector3.Zero,Vector3.Zero)&&
                !CaveStreamer.CanPreemptForEntrance(ordinary,Vector3.Zero,(Vector3)ordinary*64+Vector3.One),
                "Entrance native work preempted an actor's traversal cell or retained unrelated work");
            var stagedCells=new A{new D{["key"]=new Vector3I(2,0,2)}};
            var stagedUpload=Activator.CreateInstance(uploadType,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,
                binder:null,args:new object[]{current,current,new D(),stagedCells,new Vector3(32,25,32),false},culture:null)!;
            uploadField.SetValue(stream,stagedUpload);
            require(!stream.CanDispatchInterior(1,ordinary,Vector3.Zero)&&
                stream.CanDispatchInterior(2,ordinary,Vector3.Zero)&&
                stream.CanDispatchInterior(1,Vector3I.Zero,Vector3.Zero),
                "A staged entrance lost its final native lane or blocked protected traversal");
            uploadField.SetValue(stream,upload);

            stream._protected_point=Vector3.Inf;
            var corner=new Vector3(2,2,2);var diagonal=new Vector3I(-1,-1,-1);
            using(var envelope=new TraversalEnvelope())
            {
                var resident=new D{[Vector3I.Zero]=true};var wanted=new D{[Vector3I.Zero]=true,[diagonal]=true};
                require(!envelope.ready(corner,resident,wanted)&&stream.CanDispatchInterior(1,diagonal,corner),
                    "Preview priority blocked a diagonal cell required by the actual capsule traversal envelope");
            }
            stream._protected_point=new Vector3(640,64,640);
            require(stream.CanDispatchInterior(1,new Vector3I(9,0,9),Vector3.Zero),
                "Preview priority ignored the protected actor while following a different camera");
            var actorCell=new Vector3I(9,0,9);stream._pending.Add(ordinary);stream._pending.Add(actorCell);
            require(stream.InteriorDispatchIndex(1,Vector3.Zero)==1&&stream.InteriorDispatchIndex(0,Vector3.Zero)==-1&&
                stream._pending.Count==2&&stream._pending[0].AsVector3I()==ordinary&&stream._pending[1].AsVector3I()==actorCell,
                "An ordinary queue head blocked a later protected-actor cell, exceeded capacity or changed the queue before dispatch");
            require(stream.TraversalDispatchIndex(Vector3.Zero,stream._protected_point)==1&&
                stream.TraversalDispatchIndex(Vector3.Zero,Vector3.Zero)==-1,
                "Urgent underground dispatch did not select the protected actor's missing cell without selecting distant work");
            stream._pending.RemoveAt(1);
            require(stream.InteriorDispatchIndex(1,Vector3.Zero)==-1&&stream.InteriorDispatchIndex(2,Vector3.Zero)==0,
                "Interior selection consumed a reserved final lane or blocked additional free capacity");
            stream._pending.Clear();
            stream._protected_point=Vector3.Zero;

            previewField.SetValue(stream,true);
            require(stream.CanDispatchInterior(last,ordinary,Vector3.Zero)&&!stream.NeedsFollowingEntrancePreview(),
                "An active preview was charged twice in the shared worker allowance");
            previewField.SetValue(stream,false);
            capacityField.SetValue(stream,2L);
            require(stream.CanDispatchInterior(1,ordinary,Vector3.Zero),
                "A small worker budget lost its ordinary cave progress lane to future-cache reservation");
            capacityField.SetValue(stream,4L);

            PublishThrough(0);
            require(!stream.NeedsFollowingEntrancePreview()&&stream.CanDispatchInterior(last,ordinary,Vector3.Zero),
                "A missing future rim reserved a cave worker indefinitely");
            PublishThrough(2);
            stream._bundle["entrances"]=new A{mouths[0],mouths[1]};
            require(!stream.NeedsFollowingEntrancePreview(),"The last eligible mouth left a stale future-preview reservation");
            stream._bundle["entrances"]=mouths;
            ready["source_columns"]=Column(7);
            require(!stream.NeedsFollowingEntrancePreview(),"A changed append source retained stale cache admission priority");
            ready["source_columns"]=Column(1);ready["bundle_id"]=8L;
            require(!stream.NeedsFollowingEntrancePreview(),"A previous canonical bundle reserved a current worker lane");
            ready["bundle_id"]=7L;ready["append"]=false;
            require(!stream.NeedsFollowingEntrancePreview(),"A non-append result was treated as a completed next mouth");
            ready["append"]=true;ready["cache_hit"]=false;
            require(!stream.NeedsFollowingEntrancePreview(),"A numerical fallback acquired speculative cache-only priority");
            ready["cache_hit"]=true;
            stream._bundle["baked_signature"]="";
            require(!stream.NeedsFollowingEntrancePreview(),"Missing canonical cache provenance reserved a preview lane");
            stream._bundle["baked_signature"]="admission-fixture";
            var oversized=new D();for(int x=4;x<69;x++)oversized[new Vector2I(x,0)]=true;
            stream._bundle["entrances"]=new A{mouths[0],mouths[1],new D{["point"]=new Vector3(300,25,32),["columns"]=oversized}};
            require(!stream.NeedsFollowingEntrancePreview(),"A mouth beyond the unchanged64-column limit reserved a worker");
            stream._bundle["entrances"]=mouths;
            host.upload_budget_ms=0;
            require(!stream.NeedsFollowingEntrancePreview(),"Paused uploads retained a future-preview worker reservation");
            host.upload_budget_ms=1.5;host._teleport_pending=true;
            require(!stream.NeedsFollowingEntrancePreview(),"Teleport retirement retained an obsolete preview reservation");
            host._teleport_pending=false;host.authority_only=true;
            require(!stream.NeedsFollowingEntrancePreview(),"A physics authority worker was reserved for a visual cache preview");
            host.authority_only=false;uploadField.SetValue(stream,null);
            require(!stream.NeedsFollowingEntrancePreview(),"An abandoned upload retained its following-preview lane");
            uploadField.SetValue(stream,upload);readyField.SetValue(stream,null);
            require(!stream.NeedsFollowingEntrancePreview(),"A consumed or canceled result retained a cache handoff reservation");
            readyField.SetValue(stream,ready);
            require(stream.NeedsFollowingEntrancePreview()&&ReferenceEquals(rim,stream.PendingRimColumns)&&
                mapBefore.AsSpan().SequenceEqual(GD.VarToBytes(stream._bundle))&&
                cutBefore.AsSpan().SequenceEqual(GD.VarToBytes(stream._surface_columns))&&
                detailBefore.AsSpan().SequenceEqual(GD.VarToBytes(stream._detail_columns))&&
                readyBefore.AsSpan().SequenceEqual(GD.VarToBytes(ready))&&stream._surface_transaction is null,
                "Read-only preview reservation changed a cache payload, published cut, detail mask or terrain-rim demand");
            return new D{["shared_capacity"]=4,["reserved_preview_lanes"]=1,["minimum_capacity_for_reservation"]=3,
                ["current_and_protected_traversal_priority"]=true,["existing_native_lane_unchanged"]=true,
                ["protected_actor_bypasses_ordinary_queue_head"]=true,
                ["capacity_deferred_refinement"]=deferredRefinement,
                ["cache_buffers_added"]=0,["scope"]="Real next-mouth planner and rim coverage; exact source/bundle/append handoff, single-lane admission, final/blocked/invalid demand release and unchanged capsule-boundary priority."};
        }
        finally
        {
            previewField.SetValue(stream,false);uploadField.SetValue(stream,null);readyField.SetValue(stream,null);
            flights.Clear();foreach(var node in displayed)node.Free();
            stream.shutdown();stream.Free();host.Free();
        }
    }

    private static D VerifyDeferredCanonicalRefinement(Node owner,Action<bool,string> require)
    {
        // Fixed scheduling geometry, independent of the generator version.
        // This fixture never accepts a cached mesh: the actual joined worker
        // below deliberately rejects, proving the precise fallback replan.
        var expectedColumns=new[]{new Vector2I(-3,2),new Vector2I(-2,2),new Vector2I(-3,3),new Vector2I(-2,3)};
        var heldColumns=new D();foreach(var column in expectedColumns)heldColumns[column]=true;
        var mouth=new D{["point"]=new Vector3(-131,25,198),["region"]=new Vector2I(-1,0),["columns"]=heldColumns};
        var map=new D{["cell"]=Vector2I.Zero,["regions"]=new A(),["connections"]=new A(),["entrances"]=new A{mouth},
            ["baked_signature"]="fixed-deferred-admission-rectangle-v1",[CaveCompiledFields.BundleId]=41L};
        var columns=CaveWorkload.FootprintColumns(mouth,map["regions"].AsGodotArray());
        require(columns.Keys.Select(value=>value.AsVector2I()).ToHashSet().SetEquals(expectedColumns)&&
            map["cell"].AsVector2I()==Vector2I.Zero&&mouth["region"].AsVector2I()==new Vector2I(-1,0),
            "Deferred-preview fixture lost its fixed spawn and neighboring canonical rectangle");
        byte[] mapBefore=GD.VarToBytes(map),columnsBefore=GD.VarToBytes(columns);
        using var target=new Node3D{Name="DeferredEntranceSpawn",Position=new Vector3(0,45,70)};
        owner.AddChild(target);
        using var host=new ChunkTerrain{nested_rings=true,upload_budget_ms=1.5,target=target,chunk_size=32};
        using var stream=new CaveStreamer{host=host,configuration=GD.Load<Resource>("res://config/caves/cave_settings.tres"),
            _bundle=map,_generation=7,_surface_interest=target.Position,_protected_point=target.Position};
        using var rings=new TerrainRingStream(new TerrainRingTopology());
        host._cave_streamer=stream;
        const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
        typeof(ChunkTerrain).GetField("ringLayout",flags)!.SetValue(host,new TerrainRingLayout(32,3,host.ring_settings.render_distance_metres));
        typeof(ChunkTerrain).GetField("ringStream",flags)!.SetValue(host,rings);
        typeof(ChunkTerrain).GetField("ringSourceRevision",flags)!.SetValue(host,1L);
        typeof(CaveStreamer).GetField("interestBundleId",flags)!.SetValue(stream,41L);
        var capacity=typeof(CaveStreamer).GetField("auxiliaryWorkerLimit",flags)!;
        var attempted=typeof(CaveStreamer).GetField("attemptedColumns",flags)!;
        var preview=typeof(CaveStreamer).GetField("previewPending",flags)!;
        var prepare=typeof(CaveStreamer).GetMethod("PrepareEntrance",flags)!;
        var start=typeof(CaveStreamer).GetMethod("StartJob",flags)!;
        var cancel=typeof(CaveStreamer).GetMethod("CancelInitialUpload",flags)!;
        void Prepare(D requested,D source,bool append=false,bool allowBuild=true)
            =>prepare.Invoke(stream,new object[]{requested,source,append,allowBuild,false});
        bool Waiting()=>stream.EntranceCacheProfile["waiting_for_capacity"].AsBool();
        void Hold()
        {
            capacity.SetValue(stream,0L);Prepare(columns,columns);stream.reserve_detail(columns);
        }
        try
        {
            var nearRimFixture=new D{[Vector2I.Zero]=true};
            require(!host.HasNearbyFineCaveRim(nearRimFixture,new Vector3(16,0,16)),
                "Missing nearby cave-rim detail was mistaken for fine terrain coverage");
            require(host.HasNearbyFineCaveRim(nearRimFixture,new Vector3(4096,0,4096)),
                "A distant cave rim requested fine terrain outside the bounded camera window");
            host._refresh_visible_chunks();var original=rings.Requested!;
            require(original.Patches.Length==300,"Saved-spawn base terrain plan changed before the entrance fixture");
            stream.nearby_columns(target.Position);var rim=stream.PendingRimColumns;
            var rimOrigin=expectedColumns[0]*2;
            var rimCell=ChunkTerrain.NearbyCaveRimCells(rim,32,rimOrigin,rimOrigin).First();
            var needsRim=typeof(ChunkTerrain).GetMethod("CaveRimNeedsFallback",flags)!;
            require((bool)needsRim.Invoke(host,new object[]{rimCell})!,
                "A hidden entrance did not retain its neighboring fine terrain before publication");
            require(!(bool)needsRim.Invoke(host,new object[]{rimOrigin})!,
                "An interior pending cave cell was misclassified as its own exposed terrain rim");
            Hold();
            require(Waiting()&&stream.EntranceCacheProfile["waiting_columns"].AsInt32()==4&&
                stream.job_count()==0&&stream.NeedsWorker&&stream._detail_columns.RecursiveEqual(columns)&&
                stream.needs_fine_surface(new Vector3I(-4,6,0))&&ReferenceEquals(rim,stream.PendingRimColumns),
                "Capacity deferral lost its exact detail/worker/rim demand or dispatched beyond the zero allowance");
            require(rings.Requested!.Patches.SequenceEqual(original.Patches)&&stream.detail_rectangles().Count==0&&
                stream._surface_transaction is null&&stream._surface_columns.Count==0,
                "An unstarted canonical preview refined the saved-spawn plan or published an unprepared opening");
            long deferrals=stream.EntranceCacheProfile["capacity_deferrals"].AsInt64();Hold();
            require(stream.EntranceCacheProfile["capacity_deferrals"].AsInt64()==deferrals,
                "The same waiting request was repeatedly counted as a new deferred entrance");

            string signature=map["baked_signature"].AsString();
            map["baked_signature"]="";Prepare(columns,columns);
            require(!Waiting()&&stream.detail_rectangles().Count==3,"An unsigned request suppressed required live-parent refinement");
            map["baked_signature"]=signature;
            Hold();Prepare(new D{[new Vector2I(20,20)]=true},new D{[new Vector2I(20,20)]=true});
            require(!Waiting(),"An unsupported new request retained another mouth's deferred columns");
            Hold();var incomplete=columns.Duplicate();incomplete.Remove(expectedColumns[0]);Prepare(columns,incomplete);
            require(!Waiting(),"A changed source mask reused a complete-cut deferral");
            Hold();Prepare(columns,columns,append:true);
            require(!Waiting(),"An append deferral was retained without its exact committed predecessor");
            Hold();Prepare(columns,columns,allowBuild:false);
            require(!Waiting(),"A cache-only forecast suppressed actual live-parent fallback while waiting");
            Hold();map[CaveCompiledFields.BundleId]=42L;
            require(!Waiting(),"A replaced canonical bundle retained stale deferred columns");map[CaveCompiledFields.BundleId]=41L;
            Hold();map["cell"]=Vector2I.Right;
            require(!Waiting(),"A changed canonical halo retained stale deferred columns");map["cell"]=Vector2I.Zero;
            Hold();map["baked_signature"]="changed";
            require(!Waiting(),"A changed canonical signature retained stale deferred columns");map["baked_signature"]=signature;
            Hold();stream._generation++;
            require(!Waiting(),"A canceled generation retained stale deferred columns");stream._generation--;
            Hold();stream.reserve_detail(new D());
            require(!Waiting(),"A retired detail request retained a waiting marker");
            Hold();host.authority_only=true;
            require(!Waiting()&&stream.detail_rectangles().Count==4,"Deferred visual work changed authoritative detail coverage");host.authority_only=false;
            Hold();host._teleport_pending=true;
            require(!Waiting()&&stream.detail_rectangles().Count==4,"Deferred visual work changed teleport detail coverage");host._teleport_pending=false;
            Hold();cancel.Invoke(stream,null);
            require(!Waiting(),"Canceling an unstarted entrance retained its deferred columns");

            // Exercise the actual joined completion/fallback path. The tiny
            // worker supplies a rejected canonical build, so the test does not
            // assume this foreign-halo mouth has a reusable cached payload.
            Hold();capacity.SetValue(stream,1L);attempted.SetValue(stream,columns.Duplicate());
            var work=new CaveWorkload();
            var job=new D{["kind"]="entrance-preview",["generation"]=stream._generation,["work"]=work,
                ["result"]=new A(),["columns"]=columns.Duplicate(),["bundle_id"]=41L,["allow_build"]=true};
            try{start.Invoke(stream,new object[]{job,(Func<D>)(()=>new D{["valid"]=false,["reason"]="fixture canonical-build rejection"})});}
            catch{work.Dispose();throw;}
            preview.SetValue(stream,true);
            require(!Waiting()&&stream.detail_rectangles().Count==0&&stream.job_count()==1,
                "Actual preview dispatch retained its waiting marker or exposed fine fallback before the result");
            long revision=host.partition_revision;
            foreach(var raw in stream._jobs.Keys.ToArray())
            {
                long taskId=raw.AsInt64();
                require(System.Threading.SpinWait.SpinUntil(()=>WorkerThreadPool.IsTaskCompleted(taskId),TimeSpan.FromSeconds(5)),
                    "Deferred-preview rejection fixture did not finish its bounded worker task");
            }
            stream.collect();
            var fallback=rings.Requested!;var changes=TerrainRingLayout.Compare(original,fallback);
            var expectedFine=new HashSet<Vector3I>();
            for(int z=4;z<=5;z++)for(int x=-6;x<=-3;x++)expectedFine.Add(new(x,z,0));
            for(int z=6;z<=7;z++)for(int x=-4;x<=-3;x++)expectedFine.Add(new(x,z,0));
            var addedFine=changes.Required.Where(patch=>!original.Patches.Any(prior=>prior.Key==patch.Key)).Select(patch=>patch.Key).ToHashSet();
            require(!Waiting()&&stream.detail_rectangles().Count==3&&fallback.Patches.Length==312&&
                addedFine.SetEquals(expectedFine)&&changes.Replaced.Length==4&&changes.Replaced.All(patch=>patch.Key.Z==1)&&
                host.partition_revision==revision+1&&stream._detail_columns.RecursiveEqual(columns)&&host.last_error.Length==0,
                "A genuine canonical rejection did not force the unchanged reservation's exact12-fine/4-parent fallback replan");
            require(mapBefore.AsSpan().SequenceEqual(GD.VarToBytes(map))&&columnsBefore.AsSpan().SequenceEqual(GD.VarToBytes(columns))&&
                ReferenceEquals(rim,stream.PendingRimColumns)&&stream._surface_transaction is null,
                "Waiting/fallback changed canonical mouth data, pending rim demand or published an opening");
            Hold();require(Waiting(),"Shutdown fixture did not retain its unstarted preparation intent");
            stream.shutdown();require(!Waiting()&&stream.job_count()==0,"Shutdown retained a deferred entrance or worker");
            return new D{["fixture_scope"]=Vector2I.Zero,["mouth_home_scope"]=new Vector2I(-1,0),
                ["mouth"]=mouth["point"],["base_tiles"]=300,["waiting_tiles"]=300,["failed_build_tiles"]=312,
                ["fallback_added_fine_tiles"]=12,["fallback_remasked_parents"]=4,["scope_validation_unchanged"]=true,
                ["scope"]="Fixed spawn/neighbor rectangle and signed preparation intent, independent of generated layout. Zero-capacity intent preserves demand without refinement; an actual joined rejected-build result forces the exact12-fine/4-parent fallback. No cached geometry acceptance is inferred."};
        }
        finally
        {
            stream.shutdown();host._cave_streamer=null;host.target=null;
            typeof(ChunkTerrain).GetField("ringStream",flags)!.SetValue(host,null);
            stream.Free();host.Free();target.Free();
        }
    }
}
