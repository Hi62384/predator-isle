using Godot;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using PredatorIsle.Caves;
using PredatorIsle.Terrain;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

internal static class CaveWorkerPreparationChecks
{
    internal static async Task<D> Run(Node host,Action<bool,string> require)
    {
        using var inputs=new TerrainResourceScope();
        var terrain=inputs.Retain(GD.Load<Resource>("res://config/world/terrain_settings.tres").DuplicateDeep(Resource.DeepDuplicateMode.All));
        var caves=inputs.Retain(GD.Load<Resource>("res://config/caves/cave_settings.tres").DuplicateDeep(Resource.DeepDuplicateMode.All));
        var request=new CaveWorkerPreparation.Request(terrain,caves,73921,0,CaptureDiagnostics:true);
        using var preparation=new CaveWorkerPreparation();
        long started=Stopwatch.GetTimestamp();
        require(preparation.TryStart(request),"Initial worker preparation was not admitted");
        double admissionMs=Stopwatch.GetElapsedTime(started).TotalMilliseconds;
        require(preparation.HasPending&&preparation.RunningCount is 0 or 1,"Preparation did not retain one bounded task");
        for(int i=0;i<32;i++)require(!preparation.TryStart(request),"Duplicate demand admitted another worker preparation");
        int frames=0;
        while(preparation.RunningCount>0)
        {await host.ToSignal(host.GetTree(),SceneTree.SignalName.ProcessFrame);frames++;}
        require(preparation.HasPending&&preparation.RunningCount==0,"A completed worker consumed a CPU lane or lost its owner");
        require(preparation.TryTake(out var prepared,out string failure)&&prepared is not null&&failure.Length==0,
            "Worker preparation failed: "+failure);
        using var asynchronous=prepared!;
        require(!preparation.HasPending&&!preparation.TryTake(out _,out _),"A prepared worker was collected more than once");
        using var synchronous=CaveWorkerPreparation.Create(request)
            ??throw new InvalidOperationException("Explicit synchronous worker path rejected valid inputs");
        require(!ReferenceEquals(asynchronous.configuration,caves)&&!ReferenceEquals(synchronous.configuration,caves)&&
            !ReferenceEquals(asynchronous.configuration,synchronous.configuration),"Preparation shared a mutable cave settings copy");
        var actualBuilder=(TerrainMeshBuilder)asynchronous.builder;var expectedBuilder=(TerrainMeshBuilder)synchronous.builder;
        require(ReferenceEquals(actualBuilder.settings,terrain)&&ReferenceEquals(expectedBuilder.settings,terrain),
            "Preparation stopped using the retained immutable terrain snapshot");
        string signature=synchronous.MapSignature();require(signature==asynchronous.MapSignature(),"Preparation changed the cave world signature");
        var points=Enumerable.Range(0,97).Select(i=>new Vector2((i-48)*217.375f,((i*31)%97-48)*193.625f)).ToArray();
        var heights=points.Select(p=>expectedBuilder._sample_normal_height(p.X,p.Y)).ToArray();
        ForceGc();
        for(int i=0;i<points.Length;i++)require(heights[i]==actualBuilder._sample_normal_height(points[i].X,points[i].Y),
            "Background preparation changed an exact terrain height");

        // Use one actual finite production plan for both worker lifetimes. The
        // setup comparison includes final indexed surface/collision products.
        var focus=new Vector3I(16,-1,9);
        var bundle=await Task.Run(()=>synchronous.BuildAuthoritativeLocalMap(focus,0));
        require(!bundle.ContainsKey("error")&&synchronous.use_bundle(bundle)&&asynchronous.use_bundle(bundle),
            "Prepared production workers rejected the same authoritative field");
        D expected=await Task.Run(()=>synchronous.build_cell(focus));
        D actual=await Task.Run(()=>asynchronous.build_cell(focus));
        require(expected["valid"].AsBool()&&actual["valid"].AsBool()&&expected["arrays"].AsGodotArray().Count>0,
            "Preparation parity fixture produced no valid cave surface");
        byte[] expectedBytes=GD.VarToBytes(expected),actualBytes=GD.VarToBytes(actual);
        require(expectedBytes.AsSpan().SequenceEqual(actualBytes),"Background preparation changed the complete cell product bytes");
        synchronous.Dispose();ForceGc();
        for(int i=0;i<points.Length;i++)require(heights[i]==actualBuilder._sample_normal_height(points[i].X,points[i].Y),
            "Disposing the synchronous sibling invalidated prepared worker terrain settings");
        require(signature==asynchronous.MapSignature()&&GodotObject.IsInstanceValid(caves),
            "Sibling disposal changed shared input identity or disposed borrowed cave settings");

        var completedProfile=preparation.LastProfile.Duplicate();
        asynchronous.Dispose();ForceGc();
        long terrainReferences=terrain.GetReferenceCount(),caveReferences=caves.GetReferenceCount();
        int cancelledPhases=CheckPhaseCancellation(terrain,caves,require);
        for(int iteration=0;iteration<4;iteration++)
        {
            require(preparation.TryStart(request),"Cancelled preparation could not be restarted");
            preparation.CancelAndJoin();
            require(!preparation.HasPending&&preparation.RunningCount==0&&!preparation.TryTake(out _,out _),
                "Shutdown retained or published an unclaimed cancelled worker");
        }
        require(preparation.TryStart(request),"Completed disposal fixture could not start");
        while(preparation.RunningCount>0)await host.ToSignal(host.GetTree(),SceneTree.SignalName.ProcessFrame);
        require(preparation.HasPending,"Completed disposal fixture lost its pending owner");
        preparation.CancelAndJoin();
        require(!preparation.HasPending&&preparation.RunningCount==0,"Joining a completed setup leaked its owned worker");

        using(var invalid=inputs.Retain(caves.DuplicateDeep(Resource.DeepDuplicateMode.All)))
        {
            invalid.Set("main_route_width_metres",0);
            var rejected=request with{CaveSettings=invalid};
            require(CaveWorkerPreparation.Create(rejected) is null,"Synchronous setup accepted invalid settings");
            require(preparation.TryStart(rejected),"Invalid-settings setup was not exercised");
            while(preparation.RunningCount>0)await host.ToSignal(host.GetTree(),SceneTree.SignalName.ProcessFrame);
            require(preparation.TryTake(out var rejectedWork,out string rejectedReason)&&rejectedWork is null&&rejectedReason.Length>0,
                "Configuration rejection published or hid a failed worker");
        }
        ForceGc();
        require(terrain.GetReferenceCount()==terrainReferences&&caves.GetReferenceCount()==caveReferences,
            "Preparation cancellation, completion, or rejection leaked native input references");
        require(GodotObject.IsInstanceValid(terrain)&&GodotObject.IsInstanceValid(caves),"Preparation teardown disposed borrowed snapshots");
        preparation.Dispose();bool disposedRejected=false;
        try{preparation.TryStart(request);}catch(ObjectDisposedException){disposedRejected=true;}
        require(disposedRejected,"Disposed preparation admitted more work");
        var integration=await CheckStreamingIntegration(host,terrain,caves,require);
        return new D{["initial_admission_ms"]=admissionMs,["process_frames_during_preparation"]=frames,
            ["prepared_worker"]=completedProfile,["duplicate_demands_rejected"]=32,["exact_terrain_samples"]=points.Length,
            ["cell"]=focus,["complete_cell_bytes"]=actualBytes.Length,
            ["complete_cell_sha256"]=Convert.ToHexString(SHA256.HashData(actualBytes)).ToLowerInvariant(),
            ["cancelled_configuration_phases"]=cancelledPhases,["cancel_and_join_repetitions"]=4,
            ["input_native_reference_counts_restored"]=true,["completed_unclaimed_worker_disposed"]=true,
            ["invalid_configuration_rejected"]=true,["stream_integration"]=integration,
            ["scope"]="One bounded preparation; explicit synchronous setup versus background setup; exact retained-terrain samples and complete production cell bytes; cancellation at every configuration phase, immediate/finished joins, duplicate admission, native-collision admission and resource ownership."};
    }

    private static int CheckPhaseCancellation(Resource terrain,Resource caves,Action<bool,string> require)
    {
        string[] phases={"validation","retain_sources","copy_cave_configuration","terrain_builder_constructor",
            "terrain_noise_configuration","network_and_access","biomes_and_heat","field_constructor"};
        foreach(string phase in phases)
        {
            using var cancellation=new CancellationTokenSource();
            using var work=new CaveWorkload{ShareImmutableTerrainSettings=true};
            var owned=new List<GodotObject>();
            work.ConfigurationPhase=current=>
            {
                if(current!=phase)return;
                foreach(var value in new GodotObject?[]{work.builder,work.network,work.field,work.configuration,
                    work._insect_guard,work._colony,work._biomes,work._magma_heat})
                    if(value is not null&&GodotObject.IsInstanceValid(value))owned.Add(value);
                cancellation.Cancel();
            };
            bool cancelled=false;
            try{using var scope=CaveJobCancellation.Enter(cancellation.Token);work.configure(terrain,caves,73921,0);}
            catch(OperationCanceledException){cancelled=true;}
            require(cancelled,"Configuration did not observe cancellation after "+phase);
            var scopeField=typeof(CaveWorkload).GetField("configuredResources",BindingFlags.Instance|BindingFlags.NonPublic)!;
            var resources=scopeField.GetValue(work) as TerrainResourceScope;
            work.Dispose();
            require(resources is null||resources.Count==0,"Cancelled configuration retained its input graph after "+phase);
            require(owned.All(item=>!GodotObject.IsInstanceValid(item)),"Cancelled configuration leaked owned helpers after "+phase);
            require(GodotObject.IsInstanceValid(terrain)&&GodotObject.IsInstanceValid(caves),"Cancelled configuration disposed inputs after "+phase);
        }
        return phases.Length;
    }

    private static void ForceGc(){GC.Collect();GC.WaitForPendingFinalizers();GC.Collect();}

    private static async Task<D> CheckStreamingIntegration(Node scene,Resource terrain,Resource caves,Action<bool,string> require)
    {
        var host=new ChunkTerrain{_settings_snapshot=terrain,settings=terrain,cave_settings=caves,
            world_seed=73921,water_level=0,nested_rings=false,authority_only=true,worker_count=2};
        var stream=new CaveStreamer{host=host,configuration=caves};
        var prepare=(CaveWorkerPreparation)typeof(CaveStreamer).GetField("workerPreparation",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(stream)!;
        var native=(CaveParentCollisionPreparation)typeof(CaveStreamer).GetField("parentCollision",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(stream)!;
        try
        {
            require(stream.AcquireStreamingWorker(0) is null&&!prepare.HasPending&&stream.job_count()==0&&stream._idle.Count==0,
                "Zero shared allowance admitted a preparation or an idle worker");
            require(stream.AcquireStreamingWorker(1) is null&&prepare.HasPending&&stream._idle.Count==0,
                "Cold live acquisition configured synchronously or counted pending setup as idle");
            require(stream.job_count()==prepare.RunningCount,"Worker setup was not charged to the shared cave job count");
            require(stream.AcquireStreamingWorker(0) is null,"A pending setup bypassed zero shared allowance");
            while(prepare.RunningCount>0)await scene.ToSignal(scene.GetTree(),SceneTree.SignalName.ProcessFrame);
            stream.collect();require(!prepare.HasPending&&stream.job_count()==0&&stream._idle.Count==1,
                "Collection did not transfer one finished setup to idle without retaining its reservation");
            require(stream.AcquireStreamingWorker(0) is null&&stream._idle.Count==1,"Zero allowance consumed a prepared idle worker");
            using var first=stream.AcquireStreamingWorker(1);
            require(first is not null&&stream._idle.Count==0&&!prepare.HasPending,"Ready live worker was not acquired without another setup");
            // The caller leases this worker before dispatch, so its next
            // acquisition uses the remaining absolute allowance (zero here).
            require(stream.AcquireStreamingWorker(0) is null&&!prepare.HasPending,"A leased forecast worker did not reserve its only lane");

            using var shape=new ConcavePolygonShape3D{Data=new[]{Vector3.Zero,Vector3.Right*8,Vector3.Back*8}};
            var ticket=native.Enqueue(new[]{shape});
            require(TerrainPhysicsPreparation.IsSupported&&!ticket.Complete&&native.HasPending&&native.Running==0,
                "Collider admission fixture did not queue actual native work");
            require(stream.AcquireStreamingWorker(1) is null&&!prepare.HasPending,
                "Worker setup took the last lane ahead of a queued native collider");
            require(native.Dispatch(1)&&stream.job_count()==1,"Native collider could not claim the available shared lane");
            require(stream.AcquireStreamingWorker(1) is null&&!prepare.HasPending,"Worker preparation oversubscribed an active native lane");
            while(!ticket.Complete)
            {await scene.ToSignal(scene.GetTree(),SceneTree.SignalName.ProcessFrame);stream.collect();}
            require(ticket.Ready&&stream.job_count()==0,"Native collider did not finish after worker setup yielded its lane");

            require(stream.AcquireStreamingWorker(1) is null&&prepare.HasPending,"Preparation did not resume after native publication dependency");
            stream.shutdown();
            require(!prepare.HasPending&&stream.job_count()==0&&stream._idle.Count==0,
                "Stream shutdown retained a preparation, finished worker, or shared reservation");
            require(stream.AcquireStreamingWorker(1) is null&&stream.worker() is null,"Stopped stream admitted synchronous or asynchronous work");
            require(GodotObject.IsInstanceValid(terrain)&&GodotObject.IsInstanceValid(caves),"Stream shutdown disposed borrowed input snapshots");
            return new D{["zero_and_single_slot_limits"]=true,["pending_is_not_idle"]=true,
                ["completed_setup_collected"]=true,["leased_worker_reservation"]=true,
                ["native_collider_precedes_new_preparation"]=true,["active_native_lane_counted"]=true,
                ["shutdown_joins_preparation"]=true,["native_collision_shapes"]=1};
        }
        finally{stream.shutdown();stream.Free();host.Free();}
    }
}
