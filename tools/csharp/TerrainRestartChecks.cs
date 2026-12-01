using Godot;
using PredatorIsle.Caves;
using PredatorIsle.Rendering;
using PredatorIsle.Terrain;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using D = Godot.Collections.Dictionary;
using A = Godot.Collections.Array;

namespace PredatorIsle.Checks;

/// <summary>Real scene cancellation/restart checks, separate from render-only lifecycle smoke tests.</summary>
public partial class TerrainRestartChecks : Node
{
    private int checks;
    private readonly A cycles = new();
    private void Require(bool value, string message)
    {
        checks++;
        if (!value) throw new InvalidOperationException(message);
    }

    public override async void _Ready()
    {
        var tree = GetTree();
        try
        {
            var startup = GD.Load<PackedScene>("res://scenes/world_startup.tscn");
            for (int i = 0; i < 4; i++)
            {
                // Free before the awaited frame resumes. Previously the async
                // continuation accessed the freed Control and could change the
                // scene after the caller had already cancelled its launch.
                var interrupted = startup.Instantiate<WorldStartup>();
                AddChild(interrupted);
                interrupted.Free();
                await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
                await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
                Require(ReferenceEquals(tree.CurrentScene, this), "Cancelled startup replaced the running scene.");
            }

            int shaderInterruptions = 0;
            if (DisplayServer.GetName() != "headless")
            {
                var settings = GD.Load<Resource>("res://config/world/terrain_settings.tres");
                for (int i = 0; i < 3; i++)
                {
                    int before = tree.Root.FindChildren("*", "SubViewport", true, false).Count;
                    using var cancellation = new CancellationTokenSource();
                    var preparing = TerrainShaderPreparation.Prepare(tree, settings, cancellation.Token);
                    cancellation.Cancel();
                    bool cancelled = false;
                    try { await preparing; }
                    catch (OperationCanceledException) { cancelled = true; }
                    Require(cancelled, "Interrupted shader preparation completed normally.");
                    Require(tree.Root.FindChildren("*", "SubViewport", true, false).Count == before,
                        "Interrupted shader preparation retained its temporary viewport.");
                    shaderInterruptions++;
                }
            }

            var worldScene = GD.Load<PackedScene>("res://scenes/main.tscn");
            bool sawTerrainJob = false, sawCaveJob = false;
            for (int i = 0; i < 6; i++)
            {
                Node? world = worldScene.Instantiate();
                var terrain = world.GetNode<ChunkTerrain>("Terrain");
                AddChild(world);
                var cave = terrain._cave_streamer;
                Require(cave is not null, "Saved world did not start its configured cave streamer.");
                var timer = Stopwatch.StartNew();
                int active = 0, caveActive = 0;
                do
                {
                    await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
                    active = terrain.get_ring_progress().GetValueOrDefault("jobs").AsInt32();
                    caveActive = cave!.job_count();
                    sawTerrainJob |= active > 0;
                    sawCaveJob |= caveActive > 0;
                    Require(terrain.last_error.Length == 0 && cave.last_error.Length == 0,
                        "Worker failed before restart: " + terrain.last_error + cave.last_error);
                } while (timer.Elapsed.TotalSeconds < (i % 2 == 0 ? .12 : .6));
                var before = terrain.get_ring_progress();
                timer.Restart();
                world.Free();
                double stopMs = timer.Elapsed.TotalMilliseconds;
                world = null;
                Require(stopMs < 5000, "Stopping active terrain/cave jobs exceeded five seconds.");
                Require(TerrainStartupDiagnostics.LastStage == "terrain shutdown completed",
                    "World shutdown failed to complete its recorded resource release order.");
                await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
                // Collection is a test-only pressure probe, never a runtime policy.
                GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
                await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
                using var process = Process.GetCurrentProcess();
                cycles.Add(new D
                {
                    ["cycle"] = i, ["terrain_jobs_at_stop"] = active,
                    ["cave_jobs_at_stop"] = caveActive, ["stop_ms"] = stopMs,
                    ["managed_bytes_after_collection"] = GC.GetTotalMemory(false),
                    ["working_set_after_collection"] = process.WorkingSet64,
                    ["ring_progress_before_stop"] = before
                });
            }
            Require(sawTerrainJob && sawCaveJob, "Restart workload never interrupted both terrain and cave work.");
            Require(File.Exists(TerrainStartupDiagnostics.JournalPath), "No persistent startup diagnostic journal was produced.");
            string journal = File.ReadAllText(TerrainStartupDiagnostics.JournalPath);
            Require(journal.Contains("terrain shutdown completed", StringComparison.Ordinal) &&
                journal.Contains("startup interrupted", StringComparison.Ordinal),
                "Startup journal omitted interruption or completed shutdown milestones.");
            MigrationEvidence.Write("terrain-restart", checks, true, new D
            {
                ["cycles"] = cycles, ["startup_interruptions"] = 4,
                ["shader_interruptions"] = shaderInterruptions,
                ["renderer"] = RenderingServer.GetCurrentRenderingMethod(),
                ["scope"] = "Actual saved world restarted with terrain/cave workers active; interrupted startup and shader warm-up. Linux process lifecycle evidence, not Windows embedded F5 certification."
            });
            GD.Print($"Terrain restart checks passed: {checks}; six active-world restarts; {shaderInterruptions} shader interruptions.");
            tree.Quit();
        }
        catch (Exception error)
        {
            MigrationEvidence.Write("terrain-restart", checks, false, new D { ["cycles"] = cycles }, error.ToString());
            GD.PushError(error.ToString());
            tree.Quit(1);
        }
    }
}
