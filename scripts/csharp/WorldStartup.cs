using Godot;
using System;
using System.Linq;
using System.Threading;
using PredatorIsle.Player;
using PredatorIsle.Rendering;
using PredatorIsle.Terrain;

namespace PredatorIsle;

public partial class WorldStartup : Control
{
    private readonly CancellationTokenSource lifetime = new();
    private bool handedOff;
    // Diagnostic worlds still use the existing free-flight camera by default.
    [Export] public bool start_in_player_mode { get; set; } = true;

    public override async void _Ready()
    {
        var cancellation = lifetime.Token;
        try
        {
            TerrainStartupDiagnostics.Mark("startup scene entered");
            var tree = GetTree();
            await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
            cancellation.ThrowIfCancellationRequested();
            ulong started = Time.GetTicksUsec();
            TerrainWorkerScripts.Prepare();
            TerrainStartupDiagnostics.Mark("worker scripts registered");
            bool authority=OS.HasFeature("dedicated_server")||OS.GetCmdlineUserArgs().Contains("terrain-server");
            if(!authority)
            {
                GetNode<Label>("Title").Text = "PREDATOR ISLE\nPreparing terrain shaders (first launch may take longer)...";
                await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
                cancellation.ThrowIfCancellationRequested();
                TerrainStartupDiagnostics.Mark("shader preparation starting");
                await TerrainShaderPreparation.Prepare(tree, TerrainSavedConfiguration.Load<Resource>("res://config/world/terrain_settings.tres"), cancellation);
                cancellation.ThrowIfCancellationRequested();
                GD.Print($"Startup: terrain shaders ready in {(Time.GetTicksUsec() - started) / 1000000.0:F2}s; loading world");
                TerrainStartupDiagnostics.Mark("shader preparation completed");
                GetNode<Label>("Title").Text = "PREDATOR ISLE\nLoading your world...";
                await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
                cancellation.ThrowIfCancellationRequested();
            }
            TerrainStartupDiagnostics.Mark("world scene loading", authority ? "authority" : "client");
            handedOff = true;
            Error result;
            if (authority) result = tree.ChangeSceneToFile("res://scenes/terrain_server.tscn");
            else
            {
                var world = GD.Load<PackedScene>("res://scenes/main.tscn").Instantiate();
                world.GetNode<FreeCamera>("FreeCamera").start_in_player_mode = start_in_player_mode;
                result = tree.ChangeSceneToNode(world);
                if (result != Error.Ok) world.Free();
            }
            if (result != Error.Ok) throw new InvalidOperationException($"Could not open main world: {result}");
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
        catch (Exception error)
        {
            GD.PushError(error.ToString());
            if (!cancellation.IsCancellationRequested && GodotObject.IsInstanceValid(this) && IsInsideTree())
            {
                TerrainStartupDiagnostics.Mark("startup failed", error.Message);
                GetNode<Label>("Title").Text = "PREDATOR ISLE\nWorld loading failed. See the error log.";
            }
        }
    }

    public override void _ExitTree()
    {
        lifetime.Cancel();
        lifetime.Dispose();
        if (!handedOff) TerrainStartupDiagnostics.Mark("startup interrupted");
    }
}
