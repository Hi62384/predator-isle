using Godot;
using PredatorIsle.Terrain;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using A = Godot.Collections.Array;
using D = Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

/// <summary>Exact triangle/native-physics regression and separate preparation/attach timings.</summary>
public partial class CollisionPreparationCheck : Node3D
{
    private int checks;
    private void Require(bool value, string message)
    {
        checks++;
        if (!value) throw new InvalidOperationException(message);
    }

    public override async void _Ready()
    {
        var records = new A();
        try
        {
            if(OS.GetCmdlineUserArgs().Contains("shape-metadata-lifetime-only"))
            {
                var result=ShapeMetadataLifetimeChecks.Run(this,Require);
                bool passed=result["observation_without_collection"].AsBool()&&result["shape_references_balanced"].AsBool();
                string error=passed?"":"Shape metadata retained private native references, or automatic collection made an observation inconclusive.";
                GD.Print("SHAPE_METADATA_OBSERVATIONS "+Json.Stringify(result));
                MigrationEvidence.Write("shape-metadata-lifetime",checks+1,passed,result,error);
                GD.Print($"Shape metadata lifetime passed={passed}, checks={checks+1}.");
                GetTree().Quit(passed?0:1);return;
            }
            if(OS.GetCmdlineUserArgs().Contains("cliff-startup-fallback-only"))
            {
                using var result=new D();
                bool passed=false;string error="";int reportedChecks=checks;
                try
                {
                    CliffStartupFallbackChecks.Run(Require,result);
                    passed=result["saved_builtin_initial_fallback_deferred"].AsBool()&&
                        result["saved_builtin_fallback_cache_absent_after_setup"].AsBool();
                    error=passed?"":"Saved built-in startup loaded/bound the superseded fallback cliff array.";
                    reportedChecks=checks+1;
                }
                catch(Exception failure)
                {
                    // The native guard still rejects every engine error. Keep a
                    // false semantic plus completed/partial evidence for this mode.
                    error=failure.ToString();reportedChecks=checks;
                    result["mode_exception"]=error;
                    GD.PushError(error);
                }
                GD.Print("CLIFF_STARTUP_FALLBACK_OBSERVATIONS "+Json.Stringify(result));
                Console.Out.Flush();
                MigrationEvidence.Write("cliff-startup-fallback",reportedChecks,passed,result,error);
                GD.Print($"Cliff startup fallback passed={passed}, checks={reportedChecks}.");
                GetTree().Quit(passed?0:1);return;
            }
            if(OS.GetCmdlineUserArgs().Contains("cliff-refresh-lifetime-only"))
            {
                var result=CliffRefreshLifetimeChecks.Run(Require);
                bool passed=result["observation_without_collection"].AsBool()&&result["texture_references_unchanged"].AsBool()&&
                    result["native_collection_wrappers_retained"].AsInt64()==0;
                string error=passed?"":"Cliff refresh retained private native views/references, or collection made the observation inconclusive.";
                MigrationEvidence.Write("cliff-refresh-lifetime",checks+1,passed,result,error);
                GD.Print($"Cliff refresh lifetime passed={passed}, checks={checks+1}, retained={result["native_collection_wrappers_retained"]}.");
                GetTree().Quit(passed?0:1);return;
            }
            if(OS.GetCmdlineUserArgs().Contains("payload-native-lifetime-only"))
            {
                var result=TerrainPayloadLifetimeChecks.Run(Require);
                bool passed=result["native_wrappers_retained"].AsInt64()<=0;
                MigrationEvidence.Write("payload-native-lifetime",checks+1,passed,result,
                    passed?"":"Cache size reads retained native wrappers for finalization.");
                GD.Print($"Payload native lifetime passed={passed}, checks={checks+1}, retained={result["native_wrappers_retained"]}.");
                GetTree().Quit(passed?0:1);return;
            }
            if(OS.GetCmdlineUserArgs().Contains("parent-clipping-only"))
            {
                var allocation=await TerrainParentClippingChecks.Run(this,Require);
                MigrationEvidence.Write("parent-clipping",checks,true,allocation);
                GD.Print($"Typed parent clipping checks passed: {checks}.");GetTree().Quit();return;
            }
            if(OS.GetCmdlineUserArgs().Contains("thread-cpu-only"))
            {
                var result=TerrainThreadCpuChecks.Run(Require);
                MigrationEvidence.Write("thread-cpu",checks,true,new D
                {
                    ["clock"]=result.Source,["available"]=result.Available,
                    ["busy_cpu_ms"]=result.BusyCpuMilliseconds,["busy_elapsed_ms"]=result.BusyElapsedMilliseconds,
                    ["sleeping_cpu_ms"]=result.SleepingCpuMilliseconds,["sleeping_elapsed_ms"]=result.SleepingElapsedMilliseconds,
                    ["independent_worker_cpu_ms"]=result.WorkerCpuMilliseconds,
                    ["scope"]="OS calling-thread CPU clock: monotonic reads, real CPU work, and sleeping main thread while an independent worker consumes CPU. Windows is unverified when this check runs on Linux."
                });
                GD.Print($"Thread CPU clock checks passed: {checks}.");GetTree().Quit();return;
            }
            if(OS.GetCmdlineUserArgs().Contains("flight-scheduling-only"))
            {
                TerrainFlightSchedulingChecks.Run(Require);
                MigrationEvidence.Write("flight-scheduling",checks,true);
                GD.Print($"Flight scheduling checks passed: {checks}.");GetTree().Quit();return;
            }
            if(OS.GetCmdlineUserArgs().Contains("coast-transient-only"))
            {
                var allocation=TerrainCoastTransientChecks.Run(Require);
                MigrationEvidence.Write("coast-transient",checks,true,allocation);
                GD.Print($"Transient coastal checks passed: {checks}.");GetTree().Quit();return;
            }
            if(OS.GetCmdlineUserArgs().Contains("cave-border-fit-only"))
            {
                var allocation=CaveBorderFitChecks.Run(this,Require);
                MigrationEvidence.Write("cave-border-fit",checks,true,allocation);
                GD.Print($"Cave border classification/fitting checks passed: {checks}.");GetTree().Quit();return;
            }
            if(OS.GetCmdlineUserArgs().Contains("transition-allocation-only"))
            {
                var allocation=TerrainTransitionAllocationChecks.Run(Require);
                MigrationEvidence.Write("transition-allocation",checks,true,allocation);
                GD.Print($"Transition allocation checks passed: {checks}.");GetTree().Quit();return;
            }
            if(OS.GetCmdlineUserArgs().Contains("gc-events-only"))
            {
                using var events=new TerrainGcEvents(OS.GetCmdlineUserArgs().Contains("gc-allocation-events"));
                var retained=new byte[16][];
                for(int i=0;i<retained.Length;i++)retained[i]=new byte[1024*1024];
                GC.Collect();GC.WaitForPendingFinalizers();
                for(int i=0;i<10;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                var captured=events.Snapshot();
                Require(captured["events_observed"].AsInt32()>0&&captured["decode_errors"].AsInt64()==0,
                    "Native runtime GC events were absent or decoded incorrectly.");
                MigrationEvidence.Write("gc-events",checks,true,captured);
                GC.KeepAlive(retained);
                GD.Print("Native GC event diagnostic passed.");GetTree().Quit();return;
            }
            var memoryAccounting=TerrainPayloadMemoryChecks.Run(Require);
            var collisionAllocation=TerrainRingGroundChecks.CheckAllocationAndParity(Require);
            long memoryBeforeService=System.Diagnostics.Process.GetCurrentProcess().WorkingSet64;
            using var preparation = new TerrainPhysicsPreparation();
            long memoryWithService=System.Diagnostics.Process.GetCurrentProcess().WorkingSet64;
            // JIT/native initialization is deliberately excluded from the repeated cases.
            using (var shape = TerrainCollision.CreateRingGroundShape(Faces(8)))
            {
                TerrainPhysicsPreparation.InitializeShape(shape);
                await Prepare(preparation, shape);
                MeasureAttach(shape, out _);
            }
            using(var shape=TerrainCollision.CreateRingGroundShape(Faces(32)))
            {
                TerrainPhysicsPreparation.InitializeShape(shape);
                await Prepare(preparation,shape);
                var preview=new MeshInstance3D();AddChild(preview);
                TerrainCollision.SetFlightGround(preview,shape,true);
                bool Hit()
                {
                    using var query=PhysicsRayQueryParameters3D.Create(new Vector3(12,1000,12),new Vector3(12,-1000,12),1);
                    using var hit=GetWorld3D().DirectSpaceState.IntersectRay(query);return hit.Count>0;
                }
                Require(Hit(),"A ready terrain preview did not supply its exact physical ground outside committed coverage.");
                TerrainCollision.SetFlightGround(preview,shape,false);
                Require(!Hit(),"A preview retained overlapping collision after committed ground became available.");
                TerrainCollision.SetFlightGround(preview,shape,true);
                Require(Hit(),"A retained preview failed to restore physical support after a coverage change.");
                preview.Free();
            }
            foreach (int span in new[] { 32, 96, 160 })
            {
                var faces = Faces(span);
                for (int repeat = 0; repeat < 5; repeat++)
                    records.Add(await Measure(preparation, faces, $"synthetic-{span}", repeat));
            }
            using var resources = new TerrainBenchmarkResources();
            var settings = resources.Retain(GD.Load<Resource>("res://config/world/terrain_settings.tres"));
            foreach (var origin in new[] { new Vector2I(0, 2), new Vector2I(-11, 5), new Vector2I(23, -17) })
            {
                using var builder = new TerrainMeshBuilder
                {
                    settings = resources.Retain(settings.DuplicateDeep(Resource.DeepDuplicateMode.All)),
                    world_seed = TerrainGenerationPerformanceChecks.Seed,
                    water_level = 0
                };
                builder._configure_noise();
                var patch = new TerrainRingLayout.Patch(new Vector3I(origin.X, origin.Y, 1), 160,
                    TerrainRingLayout.Mask.None);
                Vector3[]? producedFaces=null;
                var data = new TerrainRingMeshGeometry(new TerrainRingTopology()).Build(builder, patch, 16,
                    captureGroundFaces:produced=>producedFaces=produced);
                var faces = data.Collision["ground_faces"].AsVector3Array();
                Require(faces.Length > 0, "Actual terrain fixture has no authoritative collision faces.");
                Require(producedFaces is not null&&producedFaces.AsSpan().SequenceEqual(faces),
                    "Direct collision handoff changed the stored authoritative ordered triangles.");
                CaveSurfaceCutChecks.CheckGroundFaces(Require,faces,new Vector3((float)patch.OriginX,0,(float)patch.OriginZ));
                for (int repeat = 0; repeat < 3; repeat++)
                    records.Add(await Measure(preparation, faces, $"terrain-{origin.X}-{origin.Y}", repeat));
            }
            foreach(var group in records.Select(v=>v.AsGodotDictionary()).GroupBy(v=>v["fixture"].AsString()))
            {
                double Median(string key)
                {
                    var values=group.Select(v=>v[key].AsDouble()).OrderBy(v=>v).ToArray();
                    return values[values.Length/2];
                }
                Require(Median("prepared_attach_ms")<Median("cold_attach_ms")*.25,
                    $"Native collision preparation failed to remove the attach bottleneck for {group.Key}.");
            }
            TerrainRingGroundChecks.CheckRemaskRetention(Require);
            await TerrainFlightPhysicsChecks.Run(this,preparation,Require);
            await CaveParentCollisionChecks.Run(this,Require);
            bool workerShutdownRejected=await Task.Run(()=>
            {
                try{preparation.Dispose();return false;}
                catch(InvalidOperationException){return true;}
            });
            Require(workerShutdownRejected,"Collision preparation allowed worker-thread physics-server disposal.");
            using (var shape = TerrainCollision.CreateRingGroundShape(Faces(8)))
            using (var cancellation = new CancellationTokenSource())
            {
                cancellation.Cancel();
                long before = preparation.Completed;
                bool cancelled = false;
                try { preparation.Prepare(shape, cancellation.Token); }
                catch (OperationCanceledException) { cancelled = true; }
                Require(cancelled && preparation.Completed == before, "Cancelled work compiled a collision shape.");
            }
            using (var disposed=new TerrainPhysicsPreparation())
            using (var shape=TerrainCollision.CreateRingGroundShape(Faces(160)))
            {
                TerrainPhysicsPreparation.InitializeShape(shape);
                var pending=Task.Run(()=>disposed.Prepare(shape));
                Require(SpinWait.SpinUntil(()=>disposed.IsPreparing,5000),
                    "Collision cleanup fixture never entered the private native query.");
                // Shutdown can join a private native query directly: it never
                // waits for the main thread to flush a physics-server command.
                disposed.Dispose();
                Require(pending.Wait(5000)&&disposed.Completed==1,
                    "Collision cleanup deadlocked or freed the private space before native preparation finished.");
                bool rejected=false;
                try{disposed.Prepare(shape);}catch(ObjectDisposedException){rejected=true;}
                Require(rejected,"Disposed collision preparation accepted more work.");
            }
            var measurements = new D
            {
                ["records"] = records,
                ["physics_engine"] = ProjectSettings.GetSetting("physics/3d/physics_engine", "DEFAULT"),
                ["native_preparations"] = preparation.Completed,
                ["native_preparation_ms"] = preparation.Milliseconds,
                ["process_working_set_before_service"] = memoryBeforeService,
                ["process_working_set_with_service"] = memoryWithService,
                ["payload_memory_accounting"]=memoryAccounting,
                ["collision_array_allocation"]=collisionAllocation,
                ["scope"] = "Cold versus prepared exact native collision on synthetic and saved-world terrain. Face assignment, worker build, polling/publication latency, attach, and memory are separate. No rendering or 105 m/s flight FPS claim."
            };
            MigrationEvidence.Write("collision-preparation", checks, true, measurements);
            GD.Print($"Collision preparation checks passed: {checks}. Records: {records.Count}.");
            GetTree().Quit();
        }
        catch (Exception error)
        {
            MigrationEvidence.Write("collision-preparation", checks, false, new D { ["records"] = records }, error.ToString());
            GD.PushError(error.ToString());
            GetTree().Quit(1);
        }
    }

    private async Task<D> Measure(TerrainPhysicsPreparation preparation, Vector3[] faces, string fixture, int repeat)
    {
        var start = Stopwatch.StartNew();
        using var cold = TerrainCollision.CreateRingGroundShape(faces);
        double coldAssign = start.Elapsed.TotalMilliseconds;
        double coldAttach = MeasureAttach(cold, out var coldHits);
        start.Restart();
        using var warm = TerrainCollision.CreateRingGroundShape(faces);
        TerrainPhysicsPreparation.InitializeShape(warm);
        double mainAssign = start.Elapsed.TotalMilliseconds;
        var memoryBefore = OS.GetStaticMemoryUsage();
        double before = preparation.Milliseconds;
        var frames = await Prepare(preparation, warm);
        double native = preparation.Milliseconds - before;
        double latency = start.Elapsed.TotalMilliseconds;
        var memoryAfter = OS.GetStaticMemoryUsage();
        double preparedAttach = MeasureAttach(warm, out var preparedHits);
        Require(warm.GetFaces().AsSpan().SequenceEqual(faces), "Preparation changed exact source triangles.");
        Require(coldHits.Length == preparedHits.Length, "Prepared collision changed ray count.");
        for (int i = 0; i < coldHits.Length; i++)
            Require((float.IsNaN(coldHits[i]) && float.IsNaN(preparedHits[i])) ||
                Math.Abs(coldHits[i] - preparedHits[i]) < .00001f, "Prepared collision changed a physics ray hit.");
        GD.Print($"Collision {fixture} #{repeat}: triangles={faces.Length / 3}, cold_attach={coldAttach:F3}ms, prepare={native:F3}ms, warm_attach={preparedAttach:F3}ms, publication={latency:F3}ms");
        return new D
        {
            ["fixture"] = fixture, ["repeat"] = repeat, ["triangles"] = faces.Length / 3,
            ["cold_main_assignment_ms"] = coldAssign, ["cold_attach_ms"] = coldAttach,
            ["prepared_main_assignment_ms"] = mainAssign, ["worker_native_build_ms"] = native,
            ["prepared_attach_ms"] = preparedAttach, ["ready_latency_ms"] = latency,
            ["waiting_frame_ms"] = frames.ToArray(), ["static_memory_before"] = memoryBefore,
            ["static_memory_after"] = memoryAfter
        };
    }

    private async Task<List<double>> Prepare(TerrainPhysicsPreparation preparation, Shape3D shape)
    {
        var task = Task.Run(() => preparation.Prepare(shape));
        var frames = new List<double>();
        long last = Stopwatch.GetTimestamp();
        while (!task.IsCompleted)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            long now = Stopwatch.GetTimestamp();
            frames.Add((now - last) * 1000.0 / Stopwatch.Frequency);
            last = now;
        }
        task.GetAwaiter().GetResult();
        return frames;
    }

    private double MeasureAttach(ConcavePolygonShape3D shape, out float[] hits)
    {
        var body = new StaticBody3D { CollisionLayer = 1, CollisionMask = 0 };
        var node = new CollisionShape3D();
        body.AddChild(node);
        AddChild(body);
        long begin = Stopwatch.GetTimestamp();
        node.Shape = shape;
        double ms = (Stopwatch.GetTimestamp() - begin) * 1000.0 / Stopwatch.Frequency;
        hits = new float[9];
        var state = GetWorld3D().DirectSpaceState;
        int cursor = 0;
        foreach (float z in new[] { 3.3f, 12.7f, 29.1f })
        foreach (float x in new[] { 2.6f, 15.3f, 26.9f })
        {
            using var query = PhysicsRayQueryParameters3D.Create(new Vector3(x, 10000, z), new Vector3(x, -10000, z), 1);
            using var hit = state.IntersectRay(query);
            hits[cursor++] = hit.Count == 0 ? float.NaN : hit["position"].AsVector3().Y;
        }
        Require(hits.Any(float.IsFinite), "Collision preparation fixture produced no physical ray hits.");
        body.Free();
        return ms;
    }

    private static Vector3[] Faces(int span)
    {
        var faces = new Vector3[span * span * 6];
        Vector3 P(int x, int z) => new(x, (float)(7 * Math.Sin(x * .09) + 3 * Math.Cos(z * .14) + x * .03), z);
        int i = 0;
        for (int z = 0; z < span; z++)
        for (int x = 0; x < span; x++)
        {
            var a = P(x, z); var b = P(x + 1, z); var c = P(x, z + 1); var d = P(x + 1, z + 1);
            faces[i++] = a; faces[i++] = b; faces[i++] = c;
            faces[i++] = b; faces[i++] = d; faces[i++] = c;
        }
        return faces;
    }
}
