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
            var shutdownBarrier=tree.Root.GetNodeOrNull<PredatorIsle.RuntimeShutdownBarrier>("RuntimeShutdownBarrier");
            Require(shutdownBarrier is not null&&shutdownBarrier.DrainCount==0,
                "The production shutdown barrier is absent or already ran during initialization.");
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
            D generatedStop = new();
            double baselineNodes = Performance.GetMonitor(Performance.Monitor.ObjectNodeCount);
            double baselineOrphans = Performance.GetMonitor(Performance.Monitor.ObjectOrphanNodeCount);
            int cycleCount = 6;
            foreach (string argument in OS.GetCmdlineUserArgs())
                if (argument.StartsWith("restart-cycles=", StringComparison.Ordinal))
                    cycleCount = Math.Clamp(int.Parse(argument["restart-cycles=".Length..]), 6, 24);
            for (int i = 0; i < cycleCount; i++)
            {
                Node? world = worldScene.Instantiate();
                var terrain = world.GetNode<ChunkTerrain>("Terrain");
                AddChild(world);
                var cave = terrain._cave_streamer;
                Require(cave is not null, "Saved world did not start its configured cave streamer.");
                int primed=terrain.startup_timings["primed_cpu_jobs"].AsInt32();
                int cavePrimed=terrain.startup_timings["primed_cave_jobs"].AsInt32();
                Require(cavePrimed>=0&&cavePrimed<=1&&
                    terrain.ActiveTerrainJobs+cave!.job_count()<=terrain.worker_count,
                    "Concurrent startup cave probe exceeded the shared worker capacity.");
                Require(primed>=0&&primed<=Math.Min(2,Math.Max(0,terrain.worker_count-1)),
                    "Startup CPU overlap exceeded the shared worker budget.");
                if(DisplayServer.GetName()=="headless"&&terrain.nested_rings&&!terrain.authority_only&&terrain.worker_count>1)
                {
                    int completed=terrain.startup_timings["cpu_primed_completed_jobs"].AsInt32();
                    int running=terrain.startup_timings["cpu_primed_running_jobs"].AsInt32();
                    int cancelled=terrain.startup_timings["cpu_primed_cancelled_jobs"].AsInt32();
                    Require(primed>0&&completed>=0&&running>=0&&cancelled==0&&
                        completed+running==primed&&terrain.ActiveTerrainJobs>=running&&
                        terrain._active_chunks.Count==0&&terrain._staged.Count==0,
                        "CPU startup lost, duplicated or prematurely published a canonical primed job: "+
                        Json.Stringify(terrain.startup_timings));
                    // A stitch may now be running independently of the two
                    // original numerical jobs. It also consumes a real slot.
                    Require(terrain.ActiveTerrainJobs+cave!.job_count()<=terrain.worker_count,
                        "Startup stitch/native preparation exceeded shared worker capacity.");
                }
                var timer = Stopwatch.StartNew();
                int active = 0, caveActive = 0;
                do
                {
                    await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
                    active = terrain.ActiveTerrainJobs;
                    caveActive = cave!.job_count();
                    sawTerrainJob |= active > 0;
                    sawCaveJob |= caveActive > 0;
                    Require(terrain.last_error.Length == 0 && cave.last_error.Length == 0,
                        "Worker failed before restart: " + terrain.last_error + cave.last_error);
                } while (timer.Elapsed.TotalSeconds < (i % 2 == 0 ? .12 : .6));
                // Keep the lifetime probe from retaining hundreds of diagnostic
                // dictionaries per cycle or allocating them on every frame.
                // The full streaming snapshot has its own diagnostic tests.
                var before = new D();
                using (var progress = terrain.get_ring_progress())
                    foreach (string key in new[] { "requested", "ready", "pending", "jobs", "active", "staged",
                        "cache_bytes", "ground_cell_cache_bytes", "local_publications", "publication_wait" })
                        before[key] = progress.GetValueOrDefault(key);
                using var terminal = i == 0 ? TerrainStoppedGeneratedReferencesChecks.Capture(terrain, Require) : null;
                timer.Restart();
                world.Free();
                double stopMs = timer.Elapsed.TotalMilliseconds;
                world = null;
                Require(GodotObject.IsInstanceValid(shutdownBarrier)&&shutdownBarrier!.IsInsideTree()&&shutdownBarrier.DrainCount==0,
                    "A normal world restart ran or removed the process-only shutdown barrier.");
                Require(!GodotObject.IsInstanceValid(terrain) && !GodotObject.IsInstanceValid(cave),
                    "Freed world retained a live terrain or cave node.");
                Require(stopMs < 5000, "Stopping active terrain/cave jobs exceeded five seconds.");
                Require(TerrainStartupDiagnostics.LastStage == "terrain shutdown completed",
                    "World shutdown failed to complete its recorded resource release order.");
                if (terminal is not null)
                {
                    generatedStop = terminal.AssertReleased(Require);
                    terminal.Dispose();
                }
                await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
                // Collection is a test-only pressure probe, never a runtime policy.
                GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
                await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
                Require(Performance.GetMonitor(Performance.Monitor.ObjectNodeCount) == baselineNodes &&
                    Performance.GetMonitor(Performance.Monitor.ObjectOrphanNodeCount) == baselineOrphans,
                    "Active-world restart leaked a scene node or detached upload node.");
                using var process = Process.GetCurrentProcess();
                cycles.Add(new D
                {
                    ["cycle"] = i, ["terrain_jobs_at_stop"] = active,
                    ["cave_jobs_at_stop"] = caveActive, ["stop_ms"] = stopMs,
                    ["managed_bytes_after_collection"] = GC.GetTotalMemory(false),
                    ["working_set_after_collection"] = process.WorkingSet64,
                    ["native_objects_after_collection"] = Performance.GetMonitor(Performance.Monitor.ObjectCount),
                    ["native_resources_after_collection"] = Performance.GetMonitor(Performance.Monitor.ObjectResourceCount),
                    ["nodes_after_collection"] = Performance.GetMonitor(Performance.Monitor.ObjectNodeCount),
                    ["orphan_nodes_after_collection"] = Performance.GetMonitor(Performance.Monitor.ObjectOrphanNodeCount),
                    ["ring_progress_before_stop"] = before
                });
            }
            Require(sawTerrainJob && sawCaveJob, "Restart workload never interrupted both terrain and cave work.");
            string journalPath = TerrainStartupDiagnostics.JournalPath;
            Require(File.Exists(journalPath), "No persistent startup diagnostic journal was produced.");
            // The process intentionally retains the journal's write handle.
            // Windows requires this reader to share that existing write access;
            // File.ReadAllText only shares Read and rejects the active writer.
            using (var input = new FileStream(journalPath, FileMode.Open,
                System.IO.FileAccess.Read, FileShare.ReadWrite))
            using (var reader = new StreamReader(input))
            {
                string journal = reader.ReadToEnd();
                Require(journal.Contains("terrain shutdown completed", StringComparison.Ordinal) &&
                    journal.Contains("startup interrupted", StringComparison.Ordinal),
                    "Startup journal omitted interruption or completed shutdown milestones.");
                // Exercise the production writer while the reader stays open.
                // Keep the last lifecycle stage intact and verify its flushed
                // append neither loses earlier milestones nor closes the writer.
                const string marker = "restart journal shared-reader append";
                string lastStage = TerrainStartupDiagnostics.LastStage;
                TerrainStartupDiagnostics.Mark(lastStage, marker);
                reader.DiscardBufferedData();
                input.Seek(0, SeekOrigin.Begin);
                string appended = reader.ReadToEnd();
                Require(appended.StartsWith(journal, StringComparison.Ordinal) &&
                    appended.Contains(marker, StringComparison.Ordinal) &&
                    TerrainStartupDiagnostics.LastStage == lastStage,
                    "Reading the live journal blocked its writer or changed existing milestones.");
            }
            MigrationEvidence.Write("terrain-restart", checks, true, new D
            {
                ["cycles"] = cycles, ["startup_interruptions"] = 4,
                ["shader_interruptions"] = shaderInterruptions,
                ["generated_stop_holders"] = generatedStop,
                ["journal_read_with_live_writer"] = true,
                ["journal_append_with_reader_open"] = true,
                ["renderer"] = RenderingServer.GetCurrentRenderingMethod(),
                ["scope"] = "Actual saved world restarted with terrain/cave workers active; interrupted startup and shader warm-up. Standalone process lifecycle evidence, not embedded editor F5 certification."
            });
            GD.Print($"Terrain restart checks passed: {checks}; {cycleCount} active-world restarts; {shaderInterruptions} shader interruptions.");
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
