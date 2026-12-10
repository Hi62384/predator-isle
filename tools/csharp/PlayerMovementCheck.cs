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
        bool renderedHands = Array.IndexOf(OS.GetCmdlineUserArgs(), "player-hands-visual") >= 0;
        string report = renderedHands ? "player-hands-visual" : savedWorld ? "player-world-startup" : "player-movement";
        try
        {
            await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
            D measurements = renderedHands ? await CheckRenderedHands(tree) :
                savedWorld ? await CheckSavedWorld(tree) : await CheckMovement(tree);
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
        await CheckInventory(tree, camera);
        await CheckHands(tree, camera);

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
        await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        Require(!camera.GetNode<FirstPersonHands>("FirstPersonHands").Visible, "Flight inspection still displays hands.");
        int slotBeforeFlightWheel = camera.GetNode<PlayerInventoryHud>("PlayerInventory").SelectedQuickSlot;
        camera._UnhandledInput(wheelUp);
        Require(Math.Abs(camera.move_speed - 42) < .001, "Flight wheel-up multiplier changed.");
        Require(camera.GetNode<PlayerInventoryHud>("PlayerInventory").SelectedQuickSlot == slotBeforeFlightWheel,
            "Flight wheel changed the quick slot instead of only flight speed.");
        camera._Input(KeyPress(Key.Tab));
        Vector3 flightPosition = camera.GlobalPosition;
        Input.ActionPress("freecam_forward");
        Input.ActionPress("freecam_up");
        try
        {
            camera._UnhandledInput(wheelUp);
            camera._PhysicsProcess(Tick);
            Require(camera.GlobalPosition.DistanceTo(flightPosition) < .001f,
                "Flight moved while inventory was open.");
            Require(Math.Abs(camera.move_speed - 42) < .001, "Inventory scroll changed flight speed.");
        }
        finally
        {
            Input.ActionRelease("freecam_forward");
            Input.ActionRelease("freecam_up");
            camera._Input(KeyPress(Key.Escape));
        }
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
        await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        Require(camera.GetNode<FirstPersonHands>("FirstPersonHands").Visible, "Landing did not restore the hands.");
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

    private async Task<D> CheckRenderedHands(SceneTree tree)
    {
        // Exercise the actual player camera and shader with a real renderer.
        // A contrasting wall intentionally intersects the physical viewmodel
        // depth, so a screenshot proves that the custom depth range works.
        AddChild(new WorldEnvironment
        {
            Environment = new Godot.Environment
            {
                BackgroundMode = Godot.Environment.BGMode.Color,
                BackgroundColor = new Color(.07f, .12f, .21f),
                AmbientLightSource = Godot.Environment.AmbientSource.Color,
                AmbientLightColor = Colors.White,
                AmbientLightEnergy = .65f
            }
        });
        AddChild(new DirectionalLight3D
        {
            RotationDegrees = new Vector3(-45, -25, 0), LightEnergy = 1.1f
        });
        AddBox("Ground", new Vector3(0, -.5f, 0), new Vector3(80, 1, 80));
        var camera = new FreeCamera
        {
            Name = "FreeCamera", Position = new Vector3(0, 4, 0),
            Current = true, start_in_player_mode = true
        };
        AddChild(camera);
        var timeout = Stopwatch.StartNew();
        while (camera.AwaitingGround || !camera.GetNode<GroundPlayer>("PlayerBody").IsOnFloor())
        {
            if (timeout.Elapsed.TotalSeconds > 20) throw new TimeoutException("Rendered hand fixture did not spawn.");
            await ToSignal(tree, SceneTree.SignalName.PhysicsFrame);
        }
        camera.SetPhysicsProcess(false);
        var hands = camera.GetNode<FirstPersonHands>("FirstPersonHands");
        hands.SetProcess(false);
        hands.Show();
        var directory = "res://data/first-person-hands";
        Require(DirAccess.MakeDirRecursiveAbsolute(ProjectSettings.GlobalizePath(directory)) == Error.Ok,
            "Could not create visual evidence directory.");

        async Task<Vector2I> Capture(string file)
        {
            for (int i = 0; i < 4; i++)
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            using var image = GetViewport().GetTexture().GetImage();
            Require(image is not null && !image.IsEmpty(), "Rendered hand image is empty.");
            Require(image!.SavePng($"{directory}/{file}.png") == Error.Ok, "Could not save hand screenshot.");
            int width = image.GetWidth(), height = image.GetHeight(), left = 0, right = 0;
            for (int y = height * 38 / 100; y < height * 92 / 100; y += 2)
            for (int x = width / 16; x < width * 15 / 16; x += 2)
            {
                Color pixel = image.GetPixel(x, y);
                if (pixel.R < .19f || pixel.R < pixel.G * 1.12f || pixel.G < pixel.B * 1.08f) continue;
                if (x < width / 2) left++; else right++;
            }
            int minimum = width * height / 2500;
            Require(left > minimum && right > minimum, $"Both warm-toned hands must render in {file}: {left}, {right}.");
            return new Vector2I(left, right);
        }

        Vector2I open = await Capture("idle-open");
        var wall = new MeshInstance3D
        {
            Name = "NearWall", Position = new Vector3(0, 0, -.30f),
            Mesh = new BoxMesh { Size = new Vector3(4, 4, .025f) },
            MaterialOverride = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                AlbedoColor = new Color(.08f, .23f, .43f)
            }
        };
        camera.AddChild(wall);
        Vector2I blocked = await Capture("idle-near-wall");
        Require(blocked.X >= open.X * .90f && blocked.Y >= open.Y * .90f,
            "Nearby world geometry clipped the first-person hand meshes.");
        wall.Hide();
        for (int i = 0; i < 60; i++) hands.AdvancePose(Tick, 0);
        await Capture("idle-breath");
        return new D
        {
            ["open_skin_pixels"] = open, ["near_wall_skin_pixels"] = blocked,
            ["rendered_both_hands"] = true, ["near_wall_occlusion_checked"] = true
        };
    }

    private async Task CheckHands(SceneTree tree, FreeCamera camera)
    {
        var hands = camera.GetNode<FirstPersonHands>("FirstPersonHands");
        var right = hands.GetNode<MeshInstance3D>("RightHand");
        var left = hands.GetNode<MeshInstance3D>("LeftHand");
        var mesh = right.Mesh as ArrayMesh ?? throw new InvalidOperationException("Hand mesh missing.");
        var other = left.Mesh as ArrayMesh ?? throw new InvalidOperationException("Left hand mesh missing.");
        var arrays = mesh.SurfaceGetArrays(0);
        var mirrored = other.SurfaceGetArrays(0);
        var v = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        var n = arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
        var col = arrays[(int)Mesh.ArrayType.Color].AsColorArray();
        var ix = arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
        var lv = mirrored[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        var li = mirrored[(int)Mesh.ArrayType.Index].AsInt32Array();
        Require(v.Length > 2000 && v.Length < 25000 && ix.Length / 3 < 45000,
            "Hand mesh density is outside the bounded viewmodel budget.");
        Require(v.Length == n.Length && v.Length == col.Length && v.Length == lv.Length &&
            ix.Length == li.Length && ix.Length % 3 == 0, "Hand mesh array dimensions disagree.");
        int nails = 0;
        for (int i = 0; i < v.Length; i++)
        {
            if (!v[i].IsFinite() || !n[i].IsFinite() || Math.Abs(n[i].Length() - 1) > .015f ||
                !lv[i].IsEqualApprox(new Vector3(-v[i].X, v[i].Y, v[i].Z)))
                throw new InvalidOperationException("Non-finite, non-unit, or incorrectly mirrored hand vertex.");
            if (col[i].A > .5f) nails++;
        }
        Require(nails > 20, "Fingernail surface detail missing.");
        var edges = new System.Collections.Generic.Dictionary<(int, int), (int Count, int Orientation)>();
        var parent = new int[v.Length];
        for (int i = 0; i < parent.Length; i++) parent[i] = i;
        int Root(int i)
        {
            while (parent[i] != i)
            {
                parent[i] = parent[parent[i]];
                i = parent[i];
            }
            return i;
        }
        void AddEdge(int a, int b)
        {
            var key = a < b ? (a, b) : (b, a);
            edges.TryGetValue(key, out var info);
            edges[key] = (info.Count + 1, info.Orientation + (a < b ? 1 : -1));
            parent[Root(a)] = Root(b);
        }
        for (int i = 0; i < ix.Length; i += 3)
        {
            int a = ix[i], b = ix[i + 1], c = ix[i + 2];
            if ((uint)a >= v.Length || (uint)b >= v.Length || (uint)c >= v.Length ||
                a == b || b == c || c == a || li[i] != a || li[i + 1] != c || li[i + 2] != b)
                throw new InvalidOperationException("Invalid or incorrectly mirrored hand triangle.");
            AddEdge(a, b); AddEdge(b, c); AddEdge(c, a);
        }
        foreach (var edge in edges.Values)
            if (edge.Count != 2 || edge.Orientation != 0)
                throw new InvalidOperationException("Hand surface has an open, non-manifold, or inconsistently wound edge.");
        int root = Root(0);
        for (int i = 1; i < parent.Length; i++)
            if (Root(i) != root) throw new InvalidOperationException("Hand anatomy is disconnected.");
        Require(mesh.GetAabb().Size.Z > .43f && mesh.GetAabb().Size.Z < .56f &&
            mesh.GetAabb().Size.X > .10f && mesh.GetAabb().Size.X < .18f,
            "Hand/forearm dimensions are not human scale.");
        Require(right.CastShadow == GeometryInstance3D.ShadowCastingSetting.Off &&
            left.CastShadow == GeometryInstance3D.ShadowCastingSetting.Off,
            "Cosmetic viewmodel casts unwanted world shadows.");
        await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        Require(hands.Visible && hands.GetParent() == camera, "Grounded character does not display camera-local hands.");
        var beforeRight = right.Transform;
        var beforeLeft = left.Transform;
        for (int i = 0; i < 30; i++) hands.AdvancePose(Tick, 0);
        Require(!right.Transform.IsEqualApprox(beforeRight) && !left.Transform.IsEqualApprox(beforeLeft),
            "Idle breathing did not animate both wrists.");
        Require(right.Position.DistanceTo(beforeRight.Origin) < .04f &&
            left.Position.DistanceTo(beforeLeft.Origin) < .04f &&
            right.Mesh == mesh && left.Mesh == other, "Idle animation jumps or replaces geometry.");
        camera._Input(KeyPress(Key.Tab));
        await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        Require(!hands.Visible, "Hands are visible over the inventory.");
        camera._Input(KeyPress(Key.Escape));
        await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        Require(hands.Visible, "Closing inventory did not restore the hands.");
        GD.Print($"Hand geometry: {v.Length} vertices, {ix.Length / 3} triangles per hand, {nails} nail vertices.");
    }

    private static InputEventKey KeyPress(Key key, bool echo = false) =>
        new() { PhysicalKeycode = key, Pressed = true, Echo = echo };

    private async Task CheckInventory(SceneTree tree, FreeCamera camera)
    {
        var hud = camera.GetNode<PlayerInventoryHud>("PlayerInventory");
        var root = hud.GetNode<Control>("InventoryRoot");
        var overlay = root.GetNode<Control>("InventoryOverlay");
        var panel = root.FindChild("InventoryPanel", true, false) as Control
            ?? throw new InvalidOperationException("Inventory panel missing.");
        var hotbar = root.FindChild("Hotbar", true, false) as Control
            ?? throw new InvalidOperationException("Quick access row missing.");
        Require(!hud.IsOpen && !overlay.Visible && hotbar.IsVisibleInTree(), "HUD initial visibility is wrong.");
        Require(hotbar.GetChildCount() == 9, "Nine quick slots are required.");
        Require(root.FindChildren("Backpack*", "Button", true, false).Count == 30, "Backpack should have 30 slots.");
        Require(root.FindChildren("Equipment*", "Button", true, false).Count == 6, "Equipment slots missing.");
        Require(root.FindChildren("ARMOR", "ProgressBar", true, false).Count == 1, "Armor bar missing.");
        camera._Input(KeyPress(Key.Key9));
        Require(hud.SelectedQuickSlot == 8, "Number key 9 did not select the last slot.");
        camera._UnhandledInput(new InputEventMouseButton { ButtonIndex = MouseButton.WheelDown, Pressed = true });
        Require(hud.SelectedQuickSlot == 0, "Walking wheel-down did not wrap the hotbar.");
        camera._UnhandledInput(new InputEventMouseButton { ButtonIndex = MouseButton.WheelUp, Pressed = true });
        Require(hud.SelectedQuickSlot == 8, "Walking wheel-up did not wrap the hotbar.");

        camera._Input(KeyPress(Key.Tab));
        Require(camera.InventoryOpen && overlay.Visible, "Tab did not open the inventory.");
        camera._Input(KeyPress(Key.Tab, true));
        Require(camera.InventoryOpen, "Holding Tab repeatedly toggled the inventory.");
        await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        // The modal and quick slots should fit the authored logical viewport.
        Require(panel.GetGlobalRect().Size.X > 0 && panel.GetGlobalRect().Size.Y > 0,
            "Inventory panel was not laid out.");
        Require(!panel.GetGlobalRect().Intersects(hotbar.GetGlobalRect()), "Inventory overlaps the hotbar.");
        Require(root.FindChild("CharacterPreview", true, false) is TextureRect, "Equipment character preview missing.");
        Require(root.FindChild("ItemInspectorPanel", true, false) is PanelContainer, "Item inspector missing.");
        Require(root.FindChild("BackpackGrid", true, false) is GridContainer { Columns: 6 }, "Backpack grid must have six columns.");
        Require(root.FindChild("BackpackCapacity", true, false) is ProgressBar { MaxValue: 30, Value: 0 }, "Empty backpack count is incorrect.");
        camera._Input(KeyPress(Key.F));
        camera._UnhandledInput(KeyPress(Key.F));
        var previousRotation = camera.Rotation;
        camera._Input(new InputEventMouseMotion { Relative = new Vector2(120, 60) });
        Require(camera.Rotation.IsEqualApprox(previousRotation), "Mouse movement rotated the camera in inventory.");
        Input.ActionPress("freecam_forward");
        Input.ActionPress("player_jump");
        Vector3 before = camera.GlobalPosition;
        try { camera._PhysicsProcess(Tick); }
        finally
        {
            Input.ActionRelease("freecam_forward");
            Input.ActionRelease("player_jump");
        }
        Require(!camera.Flying && camera.GlobalPosition.DistanceTo(before) < .12f,
            "Inventory keyboard controls moved the grounded player or enabled flight.");
        camera._Input(KeyPress(Key.Key3));
        Require(hud.SelectedQuickSlot == 2, "Number selection failed inside inventory.");
        var slot = hotbar.GetNode<Button>("QuickSlot5");
        slot.EmitSignal(BaseButton.SignalName.Pressed);
        Require(hud.SelectedQuickSlot == 4 && slot.ButtonPressed, "Inventory click did not select quick slot 5.");
        var storage = root.FindChild("Backpack1", true, false) as Button
            ?? throw new InvalidOperationException("Backpack slot missing.");
        storage.EmitSignal(BaseButton.SignalName.Pressed);
        Require(storage.ButtonPressed && hud.SelectedQuickSlot == 4, "Storage inspection changed equipped quick slot.");
        Require(root.FindChild("SelectionTitle", true, false) is Label { Text: "Backpack slot 1" }, "Inspector did not follow selected slot.");
        Require(root.FindChild("ActionEquip", true, false) is Button { Disabled: true }, "Empty item can be equipped.");
        camera._Input(KeyPress(Key.Escape));
        Require(!camera.InventoryOpen && !overlay.Visible && hotbar.IsVisibleInTree(),
            "Escape failed to close only the inventory.");
        Require(!storage.ButtonPressed && slot.ButtonPressed, "Slot state was not restored on closing.");
        camera._Input(KeyPress(Key.Tab));
        var close = root.FindChild("CloseInventory", true, false) as Button
            ?? throw new InvalidOperationException("Inventory close button missing.");
        close.EmitSignal(BaseButton.SignalName.Pressed);
        Require(!camera.InventoryOpen, "Close button did not close inventory.");
        camera._Input(KeyPress(Key.Tab));
        camera._Input(KeyPress(Key.Tab));
        Require(!camera.InventoryOpen && hud.SelectedQuickSlot == 4, "Tab close lost the active quick slot.");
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
        Require(camera.GetNodeOrNull<FirstPersonHands>("FirstPersonHands") is not null,
            "Actual F5 startup is missing first-person hands.");
        Require(camera.GetNodeOrNull<PlayerInventoryHud>("PlayerInventory") is { IsOpen: false },
            "Actual F5 startup is missing the inventory HUD.");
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
