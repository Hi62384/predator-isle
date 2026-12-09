using Godot;
using System;
using System.Diagnostics;
using System.Threading.Tasks;
using PredatorIsle.Player;
using PredatorIsle.Terrain;
using D = Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

public partial class PlayerMovementCheck : Node3D
{
    private int checks;
    private const double Tick = 1.0 / 60.0;

    private void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
        checks++;
    }

    public override async void _Ready()
    {
        var tree = GetTree();
        bool savedWorld = Array.IndexOf(OS.GetCmdlineUserArgs(), "player-world-startup") >= 0;
        string report = savedWorld ? "player-world-startup" : "player-movement";
        try
        {
            await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
            D measurements = savedWorld ? await CheckSavedWorld(tree) : await CheckMovement(tree);
            MigrationEvidence.Write(report, checks, true, measurements);
            GD.Print($"{report}: PASS ({checks} assertions)");
            tree.Quit();
        }
        catch (Exception error)
        {
            MigrationEvidence.Write(report, checks, false, error: error.ToString());
            GD.PushError(error.ToString());
            tree.Quit(1);
        }
    }

    private async Task WaitTicks(SceneTree tree, int count)
    {
        for (int i = 0; i < count; i++) await ToSignal(tree, SceneTree.SignalName.PhysicsFrame);
    }

    private void AddBox(string name, Vector3 center, Vector3 size)
    {
        var body = new StaticBody3D { Name = name, Position = center, CollisionLayer = 1, CollisionMask = 0 };
        body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size } });
        AddChild(body);
    }

    private async Task<D> CheckMovement(SceneTree tree)
    {
        var camera = new FreeCamera { Name = "FreeCamera", Position = new Vector3(0, 4, 0),
            Current = true, start_in_player_mode = true };
        AddChild(camera);
        var body = camera.GetNode<GroundPlayer>("PlayerBody");
        await WaitTicks(tree, 12);
        Require(!camera.Flying && camera.AwaitingGround, "Player did not wait for its initial collision.");
        Require(camera.GlobalPosition.DistanceTo(new Vector3(0, 4, 0)) < .001f,
            "Player fell before terrain collision was installed.");
        AddBox("Ground", new Vector3(0, -.5f, 0), new Vector3(80, 1, 80));
        AddBox("Wall", new Vector3(5, 2.5f, 0), new Vector3(1, 5, 40));
        await WaitTicks(tree, 45);
        Require(!camera.AwaitingGround && body.IsOnFloor(), "Player did not land on newly published ground.");
        Require(Math.Abs(camera.GlobalPosition.Y - GroundPlayer.EyeHeight) < .12f,
            "Spawn camera was not at player eye height.");
        Require(body.CollisionLayer == 2 && body.CollisionMask == 1, "Player collision filtering is wrong.");
        camera.SetPhysicsProcess(false);

        var pitched = new Basis(Vector3.Right, Mathf.DegToRad(70));
        var direction = GroundPlayer.HorizontalDirection(pitched, new Vector2(0, -1));
        Require(Math.Abs(direction.Y) < .001f && direction.Z < -.99f,
            "Walking followed camera pitch instead of the horizontal heading.");
        Require(GroundPlayer.HorizontalDirection(pitched, new Vector2(1, -1)).Length() <= 1.001f,
            "Diagonal movement exceeded the normal speed.");

        float before = camera.GlobalPosition.Z;
        for (int i = 0; i < 60; i++)
        {
            await WaitTicks(tree, 1);
            camera.MoveGrounded(new Vector2(0, -1), false, false, Tick);
        }
        float walk = before - camera.GlobalPosition.Z;
        Require(walk > 3.8f && walk <= GroundPlayer.WalkSpeed + .1f, "Walk distance or speed is incorrect.");
        before = camera.GlobalPosition.Z;
        for (int i = 0; i < 60; i++)
        {
            await WaitTicks(tree, 1);
            camera.MoveGrounded(new Vector2(0, -1), true, false, Tick);
        }
        float run = before - camera.GlobalPosition.Z;
        Require(run > walk + 2 && run <= GroundPlayer.RunSpeed + .1f, "Sprint speed is incorrect.");
        Require(camera.GlobalPosition.DistanceTo(body.Eye) < .001f, "Camera separated from the moving body.");

        float standing = camera.GlobalPosition.Y, peak = standing;
        for (int i = 0; i < 100; i++)
        {
            await WaitTicks(tree, 1);
            camera.MoveGrounded(Vector2.Zero, false, i == 0, Tick);
            peak = Math.Max(peak, camera.GlobalPosition.Y);
        }
        Require(peak > standing + .9f && peak < standing + 1.5f, "Jump did not produce the expected arc.");
        Require(body.IsOnFloor() && Math.Abs(camera.GlobalPosition.Y - standing) < .12f,
            "Player did not land after jumping.");

        for (int i = 0; i < 100; i++)
        {
            await WaitTicks(tree, 1);
            camera.MoveGrounded(new Vector2(1, 0), true, false, Tick);
        }
        Require(camera.GlobalPosition.X > 3.5f && camera.GlobalPosition.X < 4.3f,
            "Player did not stop at the physical wall.");

        var wheelUp = new InputEventMouseButton { Pressed = true, ButtonIndex = MouseButton.WheelUp };
        var wheelDown = new InputEventMouseButton { Pressed = true, ButtonIndex = MouseButton.WheelDown };
        camera._UnhandledInput(wheelUp);
        Require(Math.Abs(camera.move_speed - 35) < .001, "Walking changed the saved flight speed.");
        camera._UnhandledInput(new InputEventKey { PhysicalKeycode = Key.F, Pressed = true });
        await WaitTicks(tree, 1);
        camera._PhysicsProcess(Tick);
        Require(camera.Flying && body.CollisionLayer == 0 && body.CollisionMask == 0,
            "F did not enable collision-free flight.");
        camera._UnhandledInput(wheelUp);
        Require(Math.Abs(camera.move_speed - 42) < .001, "Flight wheel-up multiplier changed.");
        camera._UnhandledInput(wheelDown);
        Require(Math.Abs(camera.move_speed - 35) < .001, "Flight wheel-down multiplier changed.");
        camera._UnhandledInput(wheelUp);
        camera.GlobalPosition = new Vector3(5, GroundPlayer.EyeHeight, 0);
        await WaitTicks(tree, 1);
        camera.ToggleFlight();
        Require(camera.Flying, "Flight disabled while the capsule overlapped a solid wall.");
        camera.GlobalPosition = new Vector3(0, 6, 0);
        await WaitTicks(tree, 1);
        camera.ToggleFlight();
        Require(!camera.Flying && body.CollisionMask == 1, "Flight could not be disabled in clear air.");
        for (int i = 0; i < 120; i++)
        {
            await WaitTicks(tree, 1);
            camera.MoveGrounded(Vector2.Zero, false, false, Tick);
        }
        Require(body.IsOnFloor() && Math.Abs(camera.GlobalPosition.Y - standing) < .12f,
            "Disabling flight in clear air did not restore gravity and landing.");
        Require(Math.Abs(camera.move_speed - 42) < .001, "Changing movement mode reset the flight speed.");

        // External terrain teleports update the camera directly.
        camera.GlobalPosition = new Vector3(-8, 4, 0);
        await WaitTicks(tree, 1);
        camera.MoveGrounded(Vector2.Zero, false, false, Tick);
        Require(Math.Abs(body.GlobalPosition.X + 8) < .001f && camera.GlobalPosition.DistanceTo(body.Eye) < .001f,
            "External teleport left the player's physical body behind.");
        return new D { ["walk_m"] = walk, ["sprint_m"] = run, ["jump_height_m"] = peak - standing,
            ["flight_speed_preserved"] = camera.move_speed };
    }

    private async Task<D> CheckSavedWorld(SceneTree tree)
    {
        // Exercise the project's actual F5 entry point, not the fixture's
        // flight-mode override or an independently constructed terrain.
        Reparent(tree.Root);
        Require(tree.ChangeSceneToFile("res://scenes/world_startup.tscn") == Error.Ok, "Could not launch the saved startup scene.");
        var timeout = Stopwatch.StartNew();
        while (tree.CurrentScene?.SceneFilePath != "res://scenes/main.tscn")
        {
            if (timeout.Elapsed.TotalSeconds > 150) throw new TimeoutException("Saved world did not start.");
            await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        }
        var scene = tree.CurrentScene!;
        var terrain = scene.GetNode<ChunkTerrain>("Terrain");
        var camera = scene.GetNode<FreeCamera>("FreeCamera");
        Require(!camera.Flying && camera.start_in_player_mode, "Actual startup still entered fly mode.");
        var body = camera.GetNode<GroundPlayer>("PlayerBody");
        Vector3 initial = camera.GlobalPosition;
        while (camera.AwaitingGround || !body.IsOnFloor())
        {
            if (timeout.Elapsed.TotalSeconds > 150) throw new TimeoutException("No walkable physical spawn became ready.");
            if (terrain.last_error.Length > 0) throw new InvalidOperationException(terrain.last_error);
            if (camera.AwaitingGround && camera.GlobalPosition.DistanceTo(initial) > .01f)
                throw new InvalidOperationException("Startup moved the player before a collision spawn was available.");
            await ToSignal(tree, SceneTree.SignalName.PhysicsFrame);
        }
        Require(ReferenceEquals(terrain.target, camera), "Player stopped being the terrain streaming target.");
        Require(camera.GlobalPosition.DistanceTo(body.Eye) < .001f && body.CollisionMask == 1,
            "Saved world player body or camera is not correctly bound.");
        using var ray = PhysicsRayQueryParameters3D.Create(camera.GlobalPosition,
            camera.GlobalPosition - Vector3.Up * 2.5f, 1);
        var hit = camera.GetWorld3D().DirectSpaceState.IntersectRay(ray);
        Require(hit.Count > 0 && Math.Abs(camera.GlobalPosition.Y - hit["position"].AsVector3().Y - GroundPlayer.EyeHeight) < .35,
            "Saved world did not spawn at standing height over real collision.");
        Require(camera.GlobalPosition.Y > terrain.water_level, "Saved world spawned below ocean level.");
        var position = camera.GlobalPosition;
        double seconds = timeout.Elapsed.TotalSeconds;
        scene.Free();
        await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        return new D { ["spawn_seconds"] = seconds, ["spawn_position"] = position,
            ["actual_project_launch"] = true, ["physical_ground_confirmed"] = true };
    }
}
