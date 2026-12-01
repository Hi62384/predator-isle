using Godot;
using System;
using System.Diagnostics;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using PredatorIsle.Caves;
using PredatorIsle.Terrain;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

internal static class CaveStreamingRepairChecks
{
    internal static D Run(Node owner,Action<bool,string> require)
    {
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
        VerifyUnderground(require);
        VerifyIndependentPublication(owner,require);
        CaveEntranceInterestChecks.Run(require);
        using(var stream=new CaveStreamer{configuration=GD.Load<Resource>("res://config/caves/cave_settings.tres")})
        {
            require(stream.dispatch_allowance(4,0,true,4)==1&&stream.dispatch_allowance(4,1,true,4)==0,
                "Cave discovery can monopolize workers while urgent terrain is waiting");
            require(stream.dispatch_allowance(1,0,true,1)==0,
                "A single-worker surface deficit can be blocked by speculative cave work");
            stream._wanted[Vector3I.Zero]=true;stream.refill_pending();stream.refill_pending();
            require(stream._pending.Count==1,"Repeated refill queued the same cave cell twice");
            stream.Free();
        }
        return new D{["regional_slices"]=slices,["maximum_slice_ms"]=longest,
            ["sliced_region_elapsed_ms"]=elapsed.Elapsed.TotalMilliseconds,
            ["canonical_region_sha256"]=Convert.ToHexString(SHA256.HashData(GD.VarToBytes(actual))),
            ["scope"]="Exact complete geological payload parity for synchronous/resumable/cancelled execution; canonical underground membership, separate mouth admission, pending deduplication and terrain worker reservation. Slice duration is measured, not a hard realtime promise."};
    }

    private static void VerifyIndependentPublication(Node owner,Action<bool,string> require)
    {
        using var host=new ChunkTerrain{nested_rings=true};
        using var stream=new CaveStreamer{host=host,configuration=GD.Load<Resource>("res://config/caves/cave_settings.tres")};
        using var mesh=new ArrayMesh();using var arrays=new A();arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex]=new[]{Vector3.Zero,Vector3.Right*64,Vector3.Back*64};
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,arrays);
        var oldParent=new MeshInstance3D{Mesh=mesh};var distant=new MeshInstance3D{Mesh=mesh,Position=Vector3.Right*256};
        var replacement=new MeshInstance3D{Mesh=mesh};
        owner.AddChild(oldParent);owner.AddChild(distant);owner.AddChild(replacement);
        try
        {
            host._active_chunks[Vector3I.Zero]=oldParent;
            stream._bundle=new D{["entrances"]=new A()};stream._detail_columns[Vector2I.Zero]=true;
            require(stream.partition_ready(new A{oldParent,distant}),
                "Unchanged mouth parents made an unrelated ready chunk wait for an entrance");
            require(!stream.partition_ready(new A{replacement,distant}),
                "A changed reserved mouth parent published before its replacement portal was ready");
        }
        finally
        {host._active_chunks.Clear();oldParent.Free();distant.Free();replacement.Free();stream.Free();host.Free();}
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
            using var work=stream.worker()!;require(work is not null,"Could not create production cave membership worker");
            var field=(CaveField)work!.field;field.clear();
            require(field.append_feature(new Vector3(0,ground-75,20),new Vector3(60,ground-75,20),new Vector2(12,20),0),
                "Membership fixture cave was not admitted");
            var bundle=work.CompiledFields!.Stamp(new D{["cell"]=Vector2I.Zero,["regions"]=new A(),["connections"]=new A(),["entrances"]=new A()});
            require(work.CompiledFields.Use(bundle[CaveCompiledFields.BundleId].AsInt64(),field,field.height,()=>true),
                "Could not share canonical membership field");
            stream._bundle=bundle;
            require(stream.underground_interest(inside)&&stream.DeepUndergroundInterest(inside),
                "Actual deep cave membership was not recognized");
            require(!stream.underground_interest(new Vector3(20,ground-.2f,20)),
                "A surface camera briefly below terrain entered underground mode");
            require(!stream.underground_interest(new Vector3(130,ground-70,20)),
                "Underground state persisted through rock outside the canonical cave field");
            require(stream.underground_interest(inside),"A valid return to the cave lost its immutable field");
            var mouth=new D{["point"]=inside+Vector3.Up*20,["columns"]=new D{[Vector2I.Zero]=true}};
            stream._bundle["entrances"]=new A{mouth};stream._surface_columns[Vector2I.Zero]=true;
            require(!stream.DeepUndergroundInterest(inside),"Surface streaming was deferred while approaching a published exit");
            require(!stream.DeferFinePreview(new Vector3I(100,100,0)),"Unrelated surface tiles depend on cave discovery");
        }
        finally {stream.shutdown();stream.Free();host.Free();}
    }
}
