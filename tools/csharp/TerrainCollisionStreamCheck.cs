using Godot;
using PredatorIsle.Terrain;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using A = Godot.Collections.Array;
using D = Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

/// <summary>
/// Exercises the real numerical stream and native publication with saved world
/// terrain, including return-trip caching, source invalidation and cancellation.
/// Headless timing is deliberately reported separately from graphical game FPS.
/// </summary>
public partial class TerrainCollisionStreamCheck : Node3D
{
    private int checks;
    private readonly A records = new();
    private readonly A builderRecords = new();
    private void Require(bool condition, string message)
    {
        checks++;
        if (!condition) throw new InvalidOperationException(message);
    }

    public override async void _Ready()
    {
        try
        {
            using var resources = new TerrainBenchmarkResources();
            var saved = resources.Retain(GD.Load<Resource>("res://config/world/terrain_settings.tres"));
            var settings=resources.Retain(saved.DuplicateDeep(Resource.DeepDuplicateMode.All));
            TerrainMeshBuilder Builder()
            {
                long begin=Stopwatch.GetTimestamp();
                var builder = new TerrainMeshBuilder();
                double construction=Elapsed(begin);
                begin=Stopwatch.GetTimestamp();
                builder.settings=settings;
                double duplication=Elapsed(begin);
                builder.world_seed=73921;builder.water_level=0;
                begin=Stopwatch.GetTimestamp();
                builder._configure_noise();
                builderRecords.Add(new D{["ordinal"]=builderRecords.Count,["construction_ms"]=construction,
                    ["settings_duplication_ms"]=duplication,["configuration_ms"]=Elapsed(begin)});
                return builder;
            }

            using var stream = new TerrainRingStream(new TerrainRingTopology())
            {
                GenerateShapeRefinement = false, MaximumWorkers = 4,
                AllowLocalPublication = false, ConcurrentPublication = true,
                CacheBudgetBytes = 256L * 1024 * 1024
            };
            var initial = Plan(0);
            var first = await Publish(stream, initial, 1, "initial", Builder);
            await Publish(stream, Plan(3), 1, "move", Builder);
            long hits = stream.CacheHits;
            long evaluations = stream.CanonicalEvaluations;
            long nativeBuilds = stream.Profile.GetValueOrDefault("physics_native_builds").AsInt64();
            var returned = await Publish(stream, initial, 1, "return", Builder);
            Require(stream.CacheHits >= hits + initial.Patches.Length, "The return trip lost resident terrain cache entries.");
            Require(stream.CanonicalEvaluations == evaluations, "The cached return trip resampled canonical terrain.");
            Require(stream.Profile.GetValueOrDefault("physics_native_builds").AsInt64() == nativeBuilds,
                "The cached return trip rebuilt native acceleration data.");
            for (int i = 0; i < first.Length; i++)
                Require(first[i].GroundRevision == returned[i].GroundRevision &&
                    ReferenceEquals(first[i].PreparedGroundShape, returned[i].PreparedGroundShape),
                    "A return trip changed the resident immutable collision product.");
            var changed = await Publish(stream, initial, 2, "source-change", Builder);
            for (int i = 0; i < first.Length; i++)
                Require(first[i].GroundRevision != changed[i].GroundRevision &&
                    !ReferenceEquals(first[i].PreparedGroundShape, changed[i].PreparedGroundShape),
                    "A new source revision retained stale collision.");
            Require(stream.ResidentCacheBytes <= stream.CacheBudgetBytes,
                "Terrain stream exceeded its own bounded cache estimate.");
            foreach(var position in new[]{new Vector2(2031,-299),new Vector2(-2033,301),new Vector2(-.1f,1999)})
            foreach(var velocity in new[]{new Vector2(0,-105),new Vector2(105,0),new Vector2(-75,75)})
            {
                stream.FollowCamera(position,true,velocity);
                var cell=(Vector2I)(position/32).Floor();
                Require(stream.NextBuild(out var selected)&&selected.Patch.Key.Z==0&&
                    Math.Max(Math.Abs(selected.Patch.Key.X-cell.X),Math.Abs(selected.Patch.Key.Y-cell.Y))<=1,
                    "A future flight lead tile displaced missing exact collision already under the player.");
            }
            stream.FollowCamera(Vector2.Zero,false);

            using var cancelled = new TerrainRingStream(new TerrainRingTopology())
            {
                GenerateShapeRefinement = false, MaximumWorkers = 1,
                AllowLocalPublication = false, CacheBudgetBytes = 16L * 1024 * 1024
            };
            cancelled.Request(Plan(7) with { Patches = new[] { Plan(7).Patches[0] } }, 16, 1);
            var wait = Stopwatch.StartNew();
            bool nativeStage = false;
            while (wait.Elapsed.TotalSeconds < 90)
            {
                cancelled.Tick(1, Builder);
                Require(cancelled.LastError.Length == 0, cancelled.LastError);
                nativeStage = cancelled.Profile.GetValueOrDefault("physics_native_active").AsInt32()>0;
                if (nativeStage || !TerrainPhysicsPreparation.IsSupported && cancelled.RunningJobs > 0) break;
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }
            Require(!TerrainPhysicsPreparation.IsSupported || nativeStage,
                "Cancellation fixture never reached native collision preparation.");
            var cleanup = Stopwatch.StartNew();
            cancelled.Dispose();
            Require(cleanup.Elapsed.TotalSeconds < 5 && cancelled.RunningJobs == 0 && cancelled.LastError.Length == 0,
                "Disposing an active collision stream stalled, leaked a worker or reported an error.");
            await TerrainWorkerSettingsChecks.Run(Require);
            var measurements = new D
            {
                ["records"] = records,
                ["builder_creation_records"] = builderRecords,
                ["physics_engine"] = ProjectSettings.GetSetting("physics/3d/physics_engine", "DEFAULT"),
                ["separate_physics_thread"] = ProjectSettings.GetSetting("physics/3d/run_on_separate_thread", false),
                ["native_preparation_supported"] = TerrainPhysicsPreparation.IsSupported,
                ["shutdown_during_native_ms"] = cleanup.Elapsed.TotalMilliseconds,
                ["scope"] = "Saved-world seed 73921, sequential three-tile 160 m batches, exact terrain collision. Tick, attach, end-to-end latency, throughput, process memory and managed memory are separate. This is not rendered-game or 105 m/s flight performance."
            };
            MigrationEvidence.Write("collision-stream", checks, true, measurements);
            GD.Print($"Collision stream checks passed: {checks}; batches={records.Count}.");
            GetTree().Quit();
        }
        catch (Exception error)
        {
            MigrationEvidence.Write("collision-stream", checks, false, new D { ["records"] = records,
                ["builder_creation_records"] = builderRecords }, error.ToString());
            GD.PushError(error.ToString());
            GetTree().Quit(1);
        }
    }

    private async Task<TerrainRingMeshGeometry.Data[]> Publish(TerrainRingStream stream,
        TerrainRingLayout.Plan plan, long revision, string label, Func<TerrainMeshBuilder> builder)
    {
        long rssBefore = Process.GetCurrentProcess().WorkingSet64;
        long managedBefore = GC.GetTotalMemory(false);
        long completedBefore = stream.Profile["completed_jobs"].AsInt64();
        var clock = Stopwatch.StartNew();
        var tick = new List<double>();
        var frames = new List<double>();
        var attaches = new List<double>();
        long lastFrame = Stopwatch.GetTimestamp();
        int peakJobs = 0;
        stream.Request(plan, 16, revision);
        TerrainRingMeshGeometry.Data[] result = Array.Empty<TerrainRingMeshGeometry.Data>();
        while (!stream.IsCoverageComplete && clock.Elapsed.TotalSeconds < 120)
        {
            long start = Stopwatch.GetTimestamp();
            stream.Tick(4, builder);
            tick.Add(Elapsed(start));
            peakJobs = Math.Max(peakJobs, stream.RunningJobs);
            Require(stream.LastError.Length == 0, stream.LastError);
            Require(stream.RunningJobs <= 5, "Collision preparation bypassed the shared worker bound.");
            if (stream.TryPrepare(out long generation, out var cut) && cut is not null)
            {
                result = cut.Meshes.OrderBy(v => v.Patch.Key.X).ToArray();
                foreach (var data in result)
                {
                    var expected = data.Collision["ground_faces"].AsVector3Array();
                    Require(data.PreparedGroundShape is not null && expected.Length > 0 &&
                        data.PreparedGroundShape.GetFaces().AsSpan().SequenceEqual(expected),
                        "A published collision shape lost or changed authoritative triangles.");
                    var body = new StaticBody3D { CollisionLayer = 1, CollisionMask = 0 };
                    var collision = new CollisionShape3D();
                    body.AddChild(collision);
                    AddChild(body);
                    long attach = Stopwatch.GetTimestamp();
                    collision.Shape = data.PreparedGroundShape;
                    attaches.Add(Elapsed(attach));
                    body.Free();
                }
                int recorded=stream.Profile["recent_chunk_latencies"].AsGodotArray().Count;
                Require(stream.PendingPublication.Count>0,
                    "A ready but unpublished terrain cut omitted its individual dependency diagnostics.");
                Require(stream.Acknowledge(generation,recordVisibility:false), "The stream rejected its own current prepared cut.");
                Require(stream.Profile["recent_chunk_latencies"].AsGodotArray().Count==recorded,
                    "Terrain latency was recorded before the scene host activated its prepared cut.");
                stream.RecordPublishedVisibility();
            }
            if (stream.IsCoverageComplete) break;
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            long now = Stopwatch.GetTimestamp();
            frames.Add(Elapsed(lastFrame));
            lastFrame = now;
        }
        Require(stream.IsCoverageComplete && result.Length == plan.Patches.Length,
            "Terrain collision stream did not finish the actual requested coverage.");
        Require(stream.Profile.GetValueOrDefault("physics_preparation_spaces").AsInt32() <= stream.MaximumWorkers,
            "Native preparation spaces exceeded the existing worker allowance.");
        var latency=stream.Profile["recent_chunk_latencies"].AsGodotArray()
            .Select(value=>value.AsGodotDictionary()).Where(value=>value["generation"].AsInt64()==stream.Generation).ToArray();
        Require(latency.Length==plan.Patches.Length&&
            latency.Select(value=>value["key"].AsVector3I()).ToHashSet().SetEquals(plan.Patches.Select(p=>p.Key)),
            "Individual terrain publication latency omitted or duplicated a newly visible owner.");
        foreach(var value in latency)
        {
            Require(value["source_revision"].AsInt64()==revision&&value["generation_ms"].AsDouble()>=0&&
                value["ready_to_publication_ms"].AsDouble()>=0&&
                value["requested_to_publication_ms"].AsDouble()>=value["ready_to_publication_ms"].AsDouble(),
                "Chunk generation and visibility latency mixed request identities or produced invalid elapsed times.");
            Require(value["cache_hit"].AsBool()==(label=="return")&&
                (label!="return"||value["generation_ms"].AsDouble()==0),
                "Cached publication latency was reported as fresh numerical generation.");
        }
        Require(stream.PendingPublication.Count==0&&stream.Profile["recent_chunk_latencies"].AsGodotArray().Count<=256,
            "Completed terrain retained publication dependencies or unbounded diagnostic history.");
        long jobs = stream.Profile["completed_jobs"].AsInt64() - completedBefore;
        var record = new D
        {
            ["phase"] = label, ["elapsed_ms"] = clock.Elapsed.TotalMilliseconds,
            ["fresh_completed_jobs"] = jobs,
            ["completed_jobs_per_second"] = jobs / Math.Max(.0001, clock.Elapsed.TotalSeconds),
            ["peak_concurrent_jobs"] = peakJobs, ["tick_ms"] = tick.ToArray(),
            ["headless_frame_interval_ms"] = frames.ToArray(), ["live_attach_ms"] = attaches.ToArray(),
            ["process_working_set_before"] = rssBefore,
            ["process_working_set_after"] = Process.GetCurrentProcess().WorkingSet64,
            ["managed_heap_before"] = managedBefore, ["managed_heap_after"] = GC.GetTotalMemory(false),
            ["cache_estimated_bytes"] = stream.ResidentCacheBytes,
            ["profile_cumulative"] = stream.Profile
        };
        records.Add(record);
        GD.Print($"Collision stream {label}: {clock.Elapsed.TotalMilliseconds:F1} ms, jobs={jobs}, peak={peakJobs}, max_tick={tick.Max():F3} ms, max_attach={attaches.DefaultIfEmpty(0).Max():F3} ms.");
        return result;
    }

    private static double Elapsed(long begin) => (Stopwatch.GetTimestamp() - begin) * 1000.0 / Stopwatch.Frequency;

    private static TerrainRingLayout.Plan Plan(int x)
    {
        var patches = Enumerable.Range(x, 3).Select(column =>
            new TerrainRingLayout.Patch(new Vector3I(column, 0, 1), 160, TerrainRingLayout.Mask.None)).ToArray();
        return new TerrainRingLayout.Plan(patches, new Rect2(x * 160, 0, 480, 160),
            new Vector2(x * 160 + 16, 16), 32, 1);
    }
}
