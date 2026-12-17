using Godot;
using System;
using System.Diagnostics;
using System.Threading.Tasks;
using PredatorIsle.Player;
using PredatorIsle.Terrain;
using PredatorIsle.Rendering;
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
        bool worldVisual = Array.IndexOf(OS.GetCmdlineUserArgs(), "player-world-visual") >= 0;
        bool savedWorld = worldVisual || Array.IndexOf(OS.GetCmdlineUserArgs(), "player-world-startup") >= 0;
        bool renderedHands = Array.IndexOf(OS.GetCmdlineUserArgs(), "player-hands-visual") >= 0;
        string report = worldVisual ? "player-world-visual" : renderedHands ? "player-hands-visual" : savedWorld ? "player-world-startup" : "player-movement";
        try
        {
            await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
            D measurements = renderedHands ? await CheckRenderedHands(tree) :
                savedWorld ? await CheckSavedWorld(tree,worldVisual) : await CheckMovement(tree);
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
        CheckSpaceInventoryModel();
        CheckResourceArt();
        OceanSpectrumChecks.Run(Require);
        await CheckInventory(tree, camera);
        await CheckResourceWorld(tree, camera);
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
        // Red health bars otherwise count as skin when measuring a low pose.
        var hud = camera.GetNode<PlayerInventoryHud>("PlayerInventory");
        var hotbar = hud.GetNode<Control>("InventoryRoot").FindChild("Hotbar", true, false) as Control
            ?? throw new InvalidOperationException("Missing hotbar for framing validation.");
        Rect2 hotbarBounds = hotbar.GetGlobalRect();
        hud.Hide();
        var directory = "res://data/first-person-hands";
        Require(DirAccess.MakeDirRecursiveAbsolute(ProjectSettings.GlobalizePath(directory)) == Error.Ok,
            "Could not create visual evidence directory.");

        async Task<Vector2I> Capture(string file, bool expectHands = true)
        {
            for (int i = 0; i < 4; i++)
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            using var image = GetViewport().GetTexture().GetImage();
            Require(image is not null && !image.IsEmpty(), "Rendered hand image is empty.");
            Require(image!.SavePng($"{directory}/{file}.png") == Error.Ok, "Could not save hand screenshot.");
            int width = image.GetWidth(), height = image.GetHeight(), left = 0, right = 0;
            int leftTop = height, rightTop = height, centralPixels = 0, hotbarPixels = 0;
            Vector2 viewportSize = GetViewport().GetVisibleRect().Size;
            for (int y = height * 30 / 100; y < height * 99 / 100; y += 2)
            for (int x = width / 16; x < width * 15 / 16; x += 2)
            {
                Color pixel = image.GetPixel(x, y);
                if (pixel.R < .19f || pixel.R < pixel.G * 1.12f || pixel.G < pixel.B * 1.08f) continue;
                if (x < width / 2) { left++; leftTop = Math.Min(leftTop, y); }
                else { right++; rightTop = Math.Min(rightTop, y); }
                if (x > width * 46 / 100 && x < width * 54 / 100) centralPixels++;
                if (hotbarBounds.HasPoint(new Vector2(x * viewportSize.X / width, y * viewportSize.Y / height))) hotbarPixels++;
            }
            if(!expectHands)
            {
                Require(hands.Stowed && !hands.GetNode<Node3D>("LeftHand").Visible &&
                    !hands.GetNode<Node3D>("RightHand").Visible,
                    "Locomotion did not stow both hand meshes in "+file);
                Require(left+right==0,$"Skin remains in the rendered moving view {file}: {left}/{right}.");
                return Vector2I.Zero;
            }
            int minimum = width * height / 2500;
            Require(left > minimum && right > minimum, $"Both warm-toned hands must render in {file}: {left}, {right}.");
            float minimumTop = file.StartsWith("idle", StringComparison.Ordinal) ? .70f : .66f;
            Require(leftTop > height * minimumTop && leftTop < height * .95f &&
                rightTop > height * minimumTop && rightTop < height * .95f,
                $"Hands must remain in the lower view during {file}: top={leftTop}/{rightTop}, height={height}.");
            Require(centralPixels < (left + right) * .03f,
                "The hands obscure the centre of the first-person view.");
            Require(hotbarPixels < (left + right) * .025f, $"Hands overlap hotbar in {file}: {hotbarPixels} skin pixels.");
            GD.Print($"Hand framing {file}: top = {leftTop}/{rightTop} of {height}, skin pixels = {left}/{right}.");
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
        for (int i = 0; i < 60; i++) hands.AdvancePose(Tick, GroundPlayer.WalkSpeed);
        await Capture("walking", false);
        for (int i = 0; i < 60; i++) hands.AdvancePose(Tick, GroundPlayer.RunSpeed);
        await Capture("sprinting", false);
        for (int i = 0; i < 60; i++) hands.AdvancePose(Tick, .35f);
        await Capture("slow-walking", false);
        for (int i = 0; i < 60; i++) hands.AdvancePose(Tick, 0);
        await Capture("idle-restored");
        hud.Show();
        for (int i = 0; i < 4; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        using (var hudImage = GetViewport().GetTexture().GetImage())
            Require(hudImage is not null && hudImage.SavePng($"{directory}/hands-with-hud.png") == Error.Ok, "Could not capture actual hand/HUD framing.");
        return new D
        {
            ["open_skin_pixels"] = open, ["near_wall_skin_pixels"] = blocked,
            ["rendered_both_hands"] = true, ["near_wall_occlusion_checked"] = true,
            ["walking_sprinting_and_slow_walking_hidden"] = true, ["idle_restored"] = true
        };
    }

    private static T FindHandPart<T>(Node root) where T : Node
    {
        if (root is T match) return match;
        foreach (Node child in root.GetChildren())
        {
            try { return FindHandPart<T>(child); }
            catch (InvalidOperationException) { }
        }
        throw new InvalidOperationException("Missing " + typeof(T).Name + " in authored hand.");
    }

    private async Task CheckHands(SceneTree tree, FreeCamera camera)
    {
        var hands = camera.GetNode<FirstPersonHands>("FirstPersonHands");
        var right = hands.GetNode<Node3D>("RightHand");
        var left = hands.GetNode<Node3D>("LeftHand");
        var meshes = new MeshInstance3D[] { FindHandPart<MeshInstance3D>(left), FindHandPart<MeshInstance3D>(right) };
        var rigs = new Skeleton3D[] { FindHandPart<Skeleton3D>(left), FindHandPart<Skeleton3D>(right) };
        var beforeBones = new Quaternion[2, 15];
        var fingerIds = new int[2, 15];
        for (int h = 0; h < 2; h++)
        {
            var surface = meshes[h];
            var rig = rigs[h];
            var mesh = surface.Mesh as ArrayMesh ?? throw new InvalidOperationException("Imported arm mesh missing.");
            Require(surface.Skin is not null && rig.GetBoneCount() >= 22 && rig.GetBoneCount() <= 32,
                "Hand is not using a complete imported skeleton and skin.");
            int fingerCount = 0;
            for (int i = 0; i < rig.GetBoneCount(); i++)
            {
                if (!rig.GetBoneName(i).StartsWith("finger", StringComparison.OrdinalIgnoreCase)) continue;
                if (fingerCount >= 15) throw new InvalidOperationException("Duplicate finger joint.");
                fingerIds[h, fingerCount] = i;
                beforeBones[h, fingerCount++] = rig.GetBonePoseRotation(i);
            }
            Require(fingerCount == 15, "All fifteen articulated finger joints must exist on each arm.");
            var arrays = mesh.SurfaceGetArrays(0);
            var v = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            var n = arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
            var uv = arrays[(int)Mesh.ArrayType.TexUV].AsVector2Array();
            var ix = arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
            var weights = arrays[(int)Mesh.ArrayType.Weights].AsFloat32Array();
            Require(v.Length > 5000 && v.Length < 20000 && ix.Length / 3 > 12000 &&
                ix.Length / 3 < 25000 && n.Length == v.Length && uv.Length == v.Length,
                "The imported detailed human arm mesh/UVs are missing or exceed the viewmodel budget.");
            Require(weights.Length == v.Length * 4 || weights.Length == v.Length * 8, "Arm is missing skin weights.");
            int stride = weights.Length / v.Length;
            for (int i = 0; i < v.Length; i++)
            {
                float sum = 0;
                for (int k = 0; k < stride; k++) sum += weights[i * stride + k];
                if (!v[i].IsFinite() || !n[i].IsFinite() || !uv[i].IsFinite() ||
                    Math.Abs(sum - 1) > .015f || uv[i].X < 0 || uv[i].X > 1 ||
                    uv[i].Y < 0 || uv[i].Y > 1)
                    throw new InvalidOperationException("Invalid imported vertex, UV, or skin weights.");
            }
            var size = mesh.GetAabb().Size;
            Require(size.Z > .45f && size.Z < .65f && size.X > .10f && size.X < .28f && size.Y < .18f,
                "Arm contains unrelated geometry or incorrect scale.");
            // UV seams duplicate vertices. Weld positions only for the
            // connectivity check; a proximal cut is expected off-camera.
            var positions = new System.Collections.Generic.Dictionary<Vector3I, int>();
            var roots = new int[v.Length];
            int Root(int i)
            {
                while (roots[i] != i) { roots[i] = roots[roots[i]]; i = roots[i]; }
                return i;
            }
            for (int i = 0; i < v.Length; i++)
            {
                roots[i] = i;
                Vector3 p = v[i] * 100000f;
                var key = new Vector3I(Mathf.RoundToInt(p.X), Mathf.RoundToInt(p.Y), Mathf.RoundToInt(p.Z));
                if (positions.TryGetValue(key, out int previous)) roots[i] = previous;
                else positions[key] = i;
            }
            for (int i = 0; i < ix.Length; i += 3)
            {
                int a = ix[i], b = ix[i + 1], c = ix[i + 2];
                if ((uint)a >= v.Length || (uint)b >= v.Length || (uint)c >= v.Length)
                    throw new InvalidOperationException("Invalid arm mesh index.");
                roots[Root(a)] = Root(b); roots[Root(b)] = Root(c);
            }
            int root = Root(0);
            for (int i = 1; i < roots.Length; i++)
                if (Root(i) != root) throw new InvalidOperationException("Disconnected imported body geometry.");
            var material = surface.MaterialOverride as ShaderMaterial
                ?? throw new InvalidOperationException("Missing realistic skin shader.");
            var texture = material.GetShaderParameter("skin_albedo").AsGodotObject() as Texture2D;
            Require(texture is not null && texture.GetWidth() >= 400 && texture.GetHeight() >= 1000,
                "Original arm skin texture is missing or was replaced with a flat color.");
            var anatomicalNormal = material.GetShaderParameter("skin_anatomical_normal").AsGodotObject() as Texture2D;
            var poreNormal = material.GetShaderParameter("skin_micro_normal").AsGodotObject() as Texture2D;
            Require(anatomicalNormal is not null && anatomicalNormal.GetWidth() == 1024 &&
                anatomicalNormal.GetHeight() == 1600 && poreNormal is not null && poreNormal.GetWidth() == 256,
                "Dedicated anatomical and pore normal maps were not bound to the skin.");
            var anatomy = material.GetShaderParameter("skin_detail").AsGodotObject() as Texture2D;
            Require(anatomy is not null && anatomy.GetWidth()==1024 && anatomy.GetHeight()==1600,
                "Anatomical vein, knuckle and nail masks were not bound.");
            var epiNormal=material.GetShaderParameter("skin_epidermis_normal").AsGodotObject() as Texture2D;
            var epiChannels=material.GetShaderParameter("skin_epidermis_channels").AsGodotObject() as Texture2D;
            Require(epiNormal is not null&&epiNormal.GetWidth()==512&&epiChannels is not null&&epiChannels.GetWidth()==512,
                "Correlated skin epidermal detail maps were not bound.");
            Require(surface.CastShadow == GeometryInstance3D.ShadowCastingSetting.Off,
                "First person surface casts unwanted world shadows.");
            GD.Print($"Authored arm {h}: {v.Length} vertices, {ix.Length / 3} triangles, {rig.GetBoneCount()} bones, " +
                $"{texture!.GetWidth()}x{texture.GetHeight()} skin atlas.");
        }
        await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        Require(hands.Visible && hands.GetParent() == camera, "Grounded character does not display camera-local hands.");
        var beforeRight = right.Transform;
        var beforeLeft = left.Transform;
        var meshRight = meshes[1].Mesh;
        var meshLeft = meshes[0].Mesh;
        for (int i = 0; i < 30; i++) hands.AdvancePose(Tick, 0);
        Require(!right.Transform.IsEqualApprox(beforeRight) && !left.Transform.IsEqualApprox(beforeLeft),
            "Idle breathing did not animate both wrists.");
        for (int h = 0; h < 2; h++)
        {
            int articulated = 0;
            for (int i = 0; i < 15; i++)
                if (!rigs[h].GetBonePoseRotation(fingerIds[h, i]).IsEqualApprox(beforeBones[h, i])) articulated++;
            Require(articulated >= 10, "Idle animation does not articulate the fingers independently.");
        }
        Require(right.Position.DistanceTo(beforeRight.Origin) < .04f &&
            left.Position.DistanceTo(beforeLeft.Origin) < .04f &&
            meshes[1].Mesh == meshRight && meshes[0].Mesh == meshLeft,
            "Idle animation jumps or recreates the imported assets.");
        hands.SetProcess(false);
        try
        {
            float initialY=left.Position.Y, initialX=left.Position.X;
            hands.AdvancePose(Tick, GroundPlayer.WalkSpeed);
            Require(left.Visible && left.Position.Y<initialY && left.Position.Y>initialY-.15f,
                "Movement hand transition teleported or failed to start.");
            for(int i=0;i<30;i++)hands.AdvancePose(Tick,GroundPlayer.WalkSpeed);
            Require(hands.Stowed && !left.Visible && !right.Visible && left.Position.Y<initialY-.65f,
                "Walking did not move the hands below view.");
            for(int i=0;i<30;i++)hands.AdvancePose(Tick,GroundPlayer.RunSpeed);
            Require(hands.Stowed && !left.Visible && !right.Visible,"Sprint raised the hands.");
            for(int i=0;i<60;i++)hands.AdvancePose(Tick,.12f);
            Require(hands.Stowed,"Speed hysteresis did not prevent a flickering return.");
            hands.AdvancePose(Tick,0);
            Require(!hands.Stowed && left.Visible && left.Position.Y<initialY-.65f,
                "Idle return jumped to the raised pose.");
            for(int i=0;i<60;i++)hands.AdvancePose(Tick,0);
            Require(left.Visible && right.Visible && Math.Abs(left.Position.Y-initialY)<.025f &&
                Math.Abs(left.Position.X-initialX)<.02f,"Original wide idle framing was not restored.");
        }
        finally{hands.SetProcess(true);}
        camera._Input(KeyPress(Key.Tab));
        await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        Require(!hands.Visible, "Hands are visible over the inventory.");
        camera._Input(KeyPress(Key.Escape));
        await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        Require(hands.Visible, "Closing inventory did not restore the hands.");
    }

    private void CheckResourceArt()
    {
        foreach(var definition in InventoryResources.All)
        {
            using var mesh=ResourcePileMeshes.Build(definition.Kind);
            Require(mesh.GetSurfaceCount() is >=1 and <=2,"Resource art has an unbounded material count.");
            int triangles=0;
            for(int surface=0;surface<mesh.GetSurfaceCount();surface++)
            {
                using var arrays=mesh.SurfaceGetArrays(surface);
                var vertices=arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                var normals=arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
                var uv=arrays[(int)Mesh.ArrayType.TexUV].AsVector2Array();
                var indices=arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
                Require(vertices.Length==normals.Length&&vertices.Length==uv.Length&&indices.Length%3==0,
                    "Resource mesh lost normal, UV or index data: "+definition.Kind);
                foreach(var p in vertices)Require(p.IsFinite(),"Nonfinite resource vertex.");
                foreach(var n in normals)Require(n.IsFinite()&&n.LengthSquared()>.8f,"Invalid resource normal.");
                triangles+=indices.Length/3;
                var material=mesh.SurfaceGetMaterial(surface) as StandardMaterial3D;
                Require(material is {AlbedoTexture:not null,NormalTexture:not null,RoughnessTexture:not null,NormalEnabled:true},
                    "Resource is missing textured PBR channels: "+definition.Kind);
            }
            Require(triangles>=100&&triangles<=ResourcePileMeshes.MaximumTriangles,
                $"Resource mesh exceeds the bounded detail budget: {definition.Kind} {triangles}");
            var aabb=mesh.GetAabb();
            Require(aabb.Position.Y>=-.02f&&aabb.Size.X>.12f&&aabb.Size.Length()<1.3f,
                "Resource dimensions no longer fit the drop/pickup envelope: "+definition.Kind);
        }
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
        Require(root.FindChildren("Backpack*", "Button", true, false).Count == SpaceInventory.Columns * SpaceInventory.MinimumRows, "Initial backpack rows are wrong.");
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
        Require(root.FindChild("CharacterPreview", true, false) is null, "Removed equipment mannequin returned.");
        Require(root.FindChildren("Navigation*", "Button", true, false).Count == 2, "Inventory must only show Inventory and Crafting tabs.");
        Require(root.FindChildren("Category*", "Button", true, false).Count == 0, "Removed category filters returned.");
        Require(root.FindChild("ItemSearch", true, false) is LineEdit, "Item search missing.");
        Require(root.FindChild("ItemInspectorPanel", true, false) is PanelContainer, "Item inspector missing.");
        Require(root.FindChild("BackpackGrid", true, false) is GridContainer { Columns: 6 }, "Backpack grid must have six columns.");
        Require(root.FindChild("BackpackCapacity", true, false) is ProgressBar { MaxValue: 1000, Value: 680 }, "Space capacity meter is incorrect.");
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
        var storage = root.FindChild("Backpack8", true, false) as Button
            ?? throw new InvalidOperationException("Backpack slot missing.");
        storage.EmitSignal(BaseButton.SignalName.Pressed);
        Require(storage.ButtonPressed && hud.SelectedQuickSlot == 4, "Storage inspection changed equipped quick slot.");
        Require(root.FindChild("SelectionTitle", true, false) is Label { Text: "Backpack slot 8" }, "Inspector did not follow selected slot.");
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

    private void CheckSpaceInventoryModel()
    {
        var inv = new SpaceInventory();
        var a = InventoryAddress.Backpack(0);
        var b = InventoryAddress.Backpack(1);
        var bottom = InventoryAddress.Backpack(inv.BackpackSlots - 1);
        Require(inv.Capacity == 1000 && inv.UsedSpace == 0, "Default space capacity is incorrect.");
        Require(inv.Add(ResourceKind.Wood, 1300) == 1000 && inv.FreeSpace == 0, "Capacity was treated as a slot limit or overfilled.");
        Require(inv.Add(ResourceKind.Stone, 1) == 0 && inv.Count(ResourceKind.Wood) == 1000, "Full inventory accepted an item.");
        Require(inv.Split(a, 20) && inv.At(b).Quantity == 20, "Split failed.");
        Require(inv.Move(b, bottom, 20) && inv.BackpackSlots == 30, "Occupying last row did not append two rows.");
        Require(inv.At(bottom).Quantity == 20 && inv.UsedSpace == 1000, "Grid expansion moved a stack or changed used space.");
        Require(inv.Move(bottom, b, 20) && inv.BackpackSlots == 18, "Three empty bottom rows did not trim.");
        Require(inv.Move(b, InventoryAddress.Hotbar(0), 20) && inv.Count(ResourceKind.Wood) == 1000,
            "Hotbar move duplicated or removed resources.");
        Require(inv.RemoveResource(ResourceKind.Wood, 50) && inv.FreeSpace == 50, "Aggregate removal did not release space.");
        Require(inv.Add(ResourceKind.Stone, 40) == 25 && inv.UsedSpace == 1000, "Mixed size partial capacity failed.");
        Require(inv.Move(InventoryAddress.Hotbar(0), b, 20) && inv.At(b).Kind == ResourceKind.Wood &&
            inv.At(InventoryAddress.Hotbar(0)).Kind == ResourceKind.Stone, "Different-resource swap failed.");
        Require(!inv.Move(b, InventoryAddress.Hotbar(0), 1) && inv.UsedSpace == 1000,
            "Partial swap incorrectly overwritten a stack.");
        Require(inv.Move(b, a, 20) && inv.At(b).IsEmpty && inv.Count(ResourceKind.Wood) == 950,
            "Same-resource merge failed.");
        Require(!inv.RemoveResource(ResourceKind.Stone, 26) && inv.Count(ResourceKind.Stone) == 25,
            "Over-removal changed inventory.");
        Require(inv.Remove(InventoryAddress.Hotbar(0), ResourceKind.Stone, 25) && inv.FreeSpace == 50,
            "Hotbar removal was not accounted for.");
        var seed = SpaceInventory.WithTestResources();
        foreach (var definition in InventoryResources.All)
            Require(seed.Count(definition.Kind) > 0, "Missing test resource " + definition.Name);
        Require(seed.UsedSpace == 680, "Starter quantities are not accounted for.");
    }

    private async Task CheckResourceWorld(SceneTree tree, FreeCamera camera)
    {
        var hud = camera.GetNode<PlayerInventoryHud>("PlayerInventory");
        var piles = camera.GetNode<WorldResourcePiles>("WorldResourcePiles");
        var inv = hud.Inventory;
        var originalRotation = camera.Rotation;
        await WaitTicks(tree, 1);
        Require(piles.FindDropPosition(camera.GlobalPosition, camera.GlobalBasis, out var dropPosition),
            "Ground drop position could not be found on the test floor.");
        int wood = inv.Count(ResourceKind.Wood);
        camera._Input(KeyPress(Key.Tab));
        var first = (Button)hud.FindChild("Backpack1", true, false)!;
        first.EmitSignal(BaseButton.SignalName.Pressed);
        var drop = (Button)hud.FindChild("ActionDrop", true, false)!;
        Require(!drop.Disabled, "Drop button did not enable for a real resource.");
        drop.EmitSignal(BaseButton.SignalName.Pressed);
        await WaitTicks(tree, 1);
        camera._PhysicsProcess(Tick);
        Require(piles.PileCount == 1 && inv.Count(ResourceKind.Wood) == wood - 1,
            "UI drop did not transfer one wood into the world.");
        camera._Input(KeyPress(Key.Tab));
        camera.LookAt(dropPosition + Vector3.Up*.17f, Vector3.Up);
        var target = piles.Target(camera.GlobalPosition, -camera.GlobalBasis.Z);
        Require(target is { Kind: ResourceKind.Wood, Quantity: 1 }, "Dropped wood was not targetable.");
        // Opening the inventory or releasing the cursor must prevent the
        // same physical key from collecting through an inactive game view.
        camera._Input(KeyPress(Key.Tab));
        camera._UnhandledInput(KeyPress(Key.E));
        await WaitTicks(tree, 1);
        camera._PhysicsProcess(Tick);
        Require(piles.PileCount == 1 && inv.Count(ResourceKind.Wood) == wood - 1, "Modal input collected a resource.");
        camera._Input(KeyPress(Key.Tab));
        camera._Input(KeyPress(Key.Escape));
        camera._UnhandledInput(KeyPress(Key.E));
        await WaitTicks(tree, 1);
        camera._PhysicsProcess(Tick);
        Require(piles.PileCount == 1 && inv.Count(ResourceKind.Wood) == wood - 1, "Released mouse allowed pickup.");
        camera._UnhandledInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true });
        camera._UnhandledInput(KeyPress(Key.E, true));
        await WaitTicks(tree, 1);
        camera._PhysicsProcess(Tick);
        Require(piles.PileCount == 1 && inv.Count(ResourceKind.Wood) == wood - 1, "Echo input collected a resource.");
        camera._UnhandledInput(KeyPress(Key.E));
        await WaitTicks(tree, 1);
        camera._PhysicsProcess(Tick);
        Require(piles.PileCount == 0 && inv.Count(ResourceKind.Wood) == wood, "E pickup did not restore the dropped resource.");
        camera.Rotation = originalRotation;

        int stone = inv.Count(ResourceKind.Stone);
        for (int i = 0; i < 50; i++)
            Require(piles.TryDrop(inv, new InventoryDropRequest(null, ResourceKind.Stone, 1, inv.Revision),
                dropPosition + new Vector3((i % 5)*.025f, 0, (i / 5)*.015f)), "Repeated stone drop failed.");
        Require(piles.PileCount == 1 && inv.Count(ResourceKind.Stone) == stone - 50,
            "Fifty nearby individual drops did not merge into one pile.");
        target = piles.Target(camera.GlobalPosition, (dropPosition + Vector3.Up*.25f - camera.GlobalPosition).Normalized());
        Require(target is { Kind: ResourceKind.Stone, Quantity: 50 }, "Merged pile lost quantity.");
        var smallPack = new SpaceInventory(5);
        Require(piles.Pickup(smallPack, target!) == 2 && smallPack.UsedSpace == 4 && target!.Quantity == 48,
            "Pickup into a nearly full inventory lost excess units.");
        Require(piles.Pickup(smallPack, target!) == 0 && target!.Quantity == 48, "Full pack consumed a world pile.");
        Require(piles.Pickup(inv, target!) == 48 && piles.PileCount == 0 && inv.Count(ResourceKind.Stone) == stone - 2,
            "Remainder of the pile could not be picked up.");
        Require(piles.Pickup(inv, target!) == 0, "Removed pile could be picked up twice.");
        Require(inv.Add(ResourceKind.Stone, 2) == 2, "Could not restore the fixture inventory.");
        var stale = new InventoryDropRequest(null, ResourceKind.Wood, 1, inv.Revision - 1);
        Require(!piles.TryDrop(inv, stale, dropPosition) && inv.Count(ResourceKind.Wood) == wood,
            "Stale drag/drop request changed inventory.");
        foreach (var definition in InventoryResources.All)
        {
            var request = new InventoryDropRequest(null, definition.Kind, 1, inv.Revision);
            Require(piles.TryDrop(inv, request, dropPosition), "No ground model for " + definition.Name);
        }
        Require(piles.PileCount == 7, "Distinct resource types were incorrectly merged.");
        for (int i = 0; i < 7; i++)
        {
            var pile = piles.Target(camera.GlobalPosition, (dropPosition + Vector3.Up*.17f - camera.GlobalPosition).Normalized());
            Require(pile is not null && piles.Pickup(inv, pile) == 1, "Could not recover a resource model.");
        }
        Require(piles.PileCount == 0 && inv.UsedSpace == 680, "Resource roundtrip did not conserve used space.");

        // A hostile drop pattern at widely separated coordinates still cannot
        // create an unbounded number of nodes. Rejection must preserve items.
        var stress = new WorldResourcePiles { Name = "PileLimitFixture" };
        AddChild(stress);
        var large = new SpaceInventory();
        large.Add(ResourceKind.Wood, WorldResourcePiles.MaximumPiles + 2);
        for (int i = 0; i < WorldResourcePiles.MaximumPiles; i++)
            Require(stress.TryDrop(large, new InventoryDropRequest(null, ResourceKind.Wood, 1, large.Revision),
                new Vector3(100 + i*3f, 0, 100)), "World pile limit rejected an available slot.");
        Require(stress.PileCount == WorldResourcePiles.MaximumPiles && large.Count(ResourceKind.Wood) == 2,
            "World pile limit fixture did not conserve quantities.");
        Require(!stress.TryDrop(large, new InventoryDropRequest(null, ResourceKind.Wood, 1, large.Revision),
            new Vector3(-100, 0, 100)) && large.Count(ResourceKind.Wood) == 2,
            "World pile cap lost a resource.");
        Require(stress.TryDrop(large, new InventoryDropRequest(null, ResourceKind.Wood, 1, large.Revision),
            new Vector3(100, 0, 100)) && stress.PileCount == WorldResourcePiles.MaximumPiles &&
            large.Count(ResourceKind.Wood) == 1, "Existing piles cannot merge at the world cap.");
        stress.QueueFree();
        await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
    }

    private async Task<D> CheckSavedWorld(SceneTree tree,bool worldVisual=false)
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
        D? visualEvidence=null;
        if(worldVisual)visualEvidence=await CaptureSavedWorldVisuals(tree,scene,terrain,camera);
        scene.Free();
        await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        var evidence=new D { ["spawn_seconds"] = seconds, ["spawn_position"] = position,
            ["actual_project_launch"] = true, ["physical_ground_confirmed"] = true };
        if(visualEvidence is not null)evidence["visual"]=visualEvidence;
        return evidence;
    }

    // Launch the normal startup scene, use its actual published terrain,
    // water, weather, player, HUD and graphics profile. No replacement
    // plane or standalone sky viewport stands in for gameplay evidence.
    private async Task<D> CaptureSavedWorldVisuals(SceneTree tree,Node scene,ChunkTerrain terrain,FreeCamera camera)
    {
        Require(DisplayServer.GetName()!="headless","Actual gameplay capture needs a renderer.");
        string renderer=RenderingServer.GetCurrentRenderingMethod();
        string? requested=System.Environment.GetEnvironmentVariable("PREDATOR_ISLE_TEST_RENDER_METHOD");
        Require(requested is null||requested==renderer,"Gameplay capture fell back to another renderer.");
        string directory="res://data/gameplay-visual/"+renderer;
        Require(DirAccess.MakeDirRecursiveAbsolute(ProjectSettings.GlobalizePath(directory))==Error.Ok,
            "Cannot create actual-world screenshot directory.");
        var weather=scene.GetNode<WorldWeather>("Weather");
        var hands=camera.GetNode<FirstPersonHands>("FirstPersonHands");
        var body=camera.GetNode<GroundPlayer>("PlayerBody");
        weather.PreviewTime(14);weather.Preview(SkyWeather.PartlyCloudy);
        camera.SetPhysicsProcess(false);
        var viewport=GetViewport();
        var rid=viewport.GetViewportRid();
        var records=new Godot.Collections.Array<D>();
        async Task Draw()
        {
            await ToSignal(tree,SceneTree.SignalName.ProcessFrame);
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
        }
        async Task Capture(string label,bool profile=false)
        {
            weather.PublishView();
            for(int i=0;i<4;i++)await Draw();
            using var image=viewport.GetTexture().GetImage();
            Require(image is not null&&!image.IsEmpty()&&image.GetWidth()>=320&&image.GetHeight()>=180,
                "Actual-world render was empty: "+label);
            string file=directory+"/"+label+".png";
            Require(image!.SavePng(file)==Error.Ok,"Could not save actual-world render: "+label);
            var receipt=new D{["file"]=file,["position"]=camera.GlobalPosition,["forward"]=-camera.GlobalBasis.Z,
                ["width"]=image.GetWidth(),["height"]=image.GetHeight(),["render_scale"]=viewport.Scaling3DScale,
                ["terrain_chunks"]=terrain.get_loaded_chunk_count(),["terrain_revision"]=terrain.committed_revision,
                ["depth_clouds"]=weather.DepthCloudsVisible,["fft_frames"]=terrain.DynamicOceanPublishedFrames,
                ["fft_last_solve_ms"]=terrain.DynamicOceanLastSolveMilliseconds};
            Require(terrain.get_loaded_chunk_count()>0&&terrain.last_error.Length==0,
                "Gameplay evidence lacks published terrain: "+label);
            if(profile)
            {
                RenderingServer.ViewportSetMeasureRenderTime(rid,true);
                try
                {
                    for(int i=0;i<6;i++)await Draw();
                    var cpu=new Godot.Collections.Array<double>();
                    var gpu=new Godot.Collections.Array<double>();
                    var frameIntervals=new Godot.Collections.Array<double>();
                    ulong previous=Time.GetTicksUsec();
                    for(int i=0;i<6;i++)
                    {
                        await Draw();
                        ulong now=Time.GetTicksUsec();
                        frameIntervals.Add((now-previous)/1000.0);
                        previous=now;
                        cpu.Add(RenderingServer.ViewportGetMeasuredRenderTimeCpu(rid));
                        gpu.Add(RenderingServer.ViewportGetMeasuredRenderTimeGpu(rid));
                    }
                    receipt["cpu_ms"]=cpu;receipt["gpu_ms"]=gpu;receipt["frame_intervals_ms"]=frameIntervals;
                }
                finally{RenderingServer.ViewportSetMeasureRenderTime(rid,false);}
            }
            records.Add(receipt);
            GD.Print("ACTUAL_WORLD_VISUAL "+label+" "+camera.GlobalPosition+
                " chunks="+terrain.get_loaded_chunk_count()+" fft="+terrain.DynamicOceanPublishedFrames);
        }
        var deadline=Stopwatch.StartNew();
        while(terrain.DynamicOceanPublishedFrames<3)
        {
            if(deadline.Elapsed.TotalSeconds>30)throw new TimeoutException("Live FFT failed to publish interpolated snapshots.");
            await Draw();
        }
        // Real grounded spawn and actual current idle framing.
        for(int i=0;i<20;i++){await WaitTicks(tree,1);camera.MoveGrounded(Vector2.Zero,false,false,Tick);}
        Require(body.IsOnFloor()&&!hands.Stowed&&hands.IsVisibleInTree(),"Live idle hands are not restored.");
        await Capture("01-player-spawn",true);

        // The original feedback included the beach near (-95,-3). Choose
        // an actual water-facing direction from the saved world's height
        // sampler; keep the screenshot's real collision/streaming path.
        camera.ToggleFlight();
        Require(camera.Flying,"Live camera could not enter flight.");
        Vector3 coast=new(-88,11,11);
        float coastGround=(float)terrain._get_height(coast.X,coast.Z);
        coast.Y=Math.Max((float)terrain.water_level+11,coastGround+4);
        async Task TeleportAndRequire(Vector3 destination,double seconds,string label)
        {
            terrain.request_teleport(destination);
            deadline.Restart();
            while(terrain._teleport_pending||camera.GlobalPosition.DistanceTo(destination)>.5f)
            {
                if(deadline.Elapsed.TotalSeconds>seconds)
                {
                    using var progress=terrain.get_ring_progress();
                    string wait=progress.ContainsKey("publication_wait")?progress["publication_wait"].ToString():"unknown";
                    if(progress.ContainsKey("upload_total"))wait+=$" upload={progress["upload_index"]}/{progress["upload_total"]}";
                    throw new TimeoutException($"{label}: destination={destination}, camera={camera.GlobalPosition}, pending={terrain._teleport_pending}, wait={wait}; {terrain.get_partition_debug()}");
                }
                if(terrain.last_error.Length>0)throw new InvalidOperationException(terrain.last_error);
                await Draw();
            }
        }
        await TeleportAndRequire(coast,90,"Reported coast did not stream in the actual world");
        // Reusing the same horizontal cut must not require a new upload.
        await TeleportAndRequire(coast+Vector3.Up*2,15,"Same-cut altitude teleport stalled");
        await TeleportAndRequire(coast,15,"Same-cut return teleport stalled");
        Vector3 seaDirection=Vector3.Forward;
        double lowest=double.PositiveInfinity;
        for(int i=0;i<16;i++)
        {
            float angle=i*Mathf.Tau/16;
            var direction=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
            double height=terrain._get_height(coast.X+direction.X*75,coast.Z+direction.Z*75);
            if(height<lowest){lowest=height;seaDirection=direction;}
        }
        camera.LookAt(coast+seaDirection*60+Vector3.Down*8,Vector3.Up);
        await Capture("02-reported-coast",true);
        if(Array.IndexOf(OS.GetCmdlineUserArgs(),"shore-wave-route")>=0)
        {
            camera.GlobalPosition = coast + seaDirection*9 + Vector3.Up*16;
            camera.LookAt(camera.GlobalPosition + seaDirection*.35f + Vector3.Down,Vector3.Up);
            for(int step=0;step<=48;step++)
            {
                await Draw();
                if(step%12==0)await Capture($"shore-wave-{step:D2}");
            }
            camera.GlobalPosition=coast;
        }
        if(Array.IndexOf(OS.GetCmdlineUserArgs(),"visual-overhaul-route")>=0 ||
           Array.IndexOf(OS.GetCmdlineUserArgs(),"ocean-repair-route")>=0)
        {
            Vector3 along=seaDirection.Cross(Vector3.Up);
            for(int step=1;step<=16;step++)
            {
                camera.GlobalPosition=coast+along*(step*.32f)+seaDirection*(step*.22f);
                camera.LookAt(camera.GlobalPosition+seaDirection.Rotated(Vector3.Up,step*.018f)*55+Vector3.Down*10);
                await Draw();
                if(step%4==0)await Capture($"water-coast-move-{step:D2}");
            }
        }
        // Keep XZ fixed while changing altitude. This tests the actual
        // water material/grid switches and cloud foreground pass.
        foreach(var height in new[]{84f,316f,2809f})
        {
            camera.GlobalPosition=new Vector3(coast.X,height,coast.Z);
            camera.LookAt(camera.GlobalPosition+seaDirection*100+Vector3.Down*Math.Max(50,height*.90f),Vector3.Up);
            terrain._update_water_position();
            weather.PublishView();
            if(height==2809f)Require(weather.DepthCloudsVisible,"Actual flight camera did not activate foreground clouds.");
            await Capture(height==2809f?"05-above-clouds":height==316f?"04-aerial-ocean":"03-aerial-coast",height==2809f);
        }
        if (Array.IndexOf(OS.GetCmdlineUserArgs(), "visual-overhaul-route") >= 0)
        {
            // Present each move through the actual camera and terrain update path.
            var viewpoints = new (string Label, Vector3 Position)[]
            {
                ("terrain-report", new(-3193,339,934)),
                ("coast-cloud-low", new(-2956,1402,698)),
                ("coast-cloud-high", new(-2956,1969,698)),
                ("inland-cloud-low", new(-4220,718,-1064)),
                ("inland-cloud-high", new(-4220,1093,-1064))
            };
            foreach (var (label, position) in viewpoints)
            {
                await TeleportAndRequire(position, 90, label);
                var direction = label == "terrain-report" ? new Vector3(0,-.75f,-1) : new Vector3(-1,-.14f,0);
                camera.LookAt(position + direction, Vector3.Up);
                await Capture(label + "-start", true);
                if(label=="terrain-report" && terrain.GetNodeOrNull<Node3D>("InfiniteWater") is {} water)
                {
                    water.Hide();
                    try { await Capture("terrain-report-without-ocean"); }
                    finally { water.Show(); }
                }
                for (int step = 1; step <= 16; step++)
                {
                    camera.GlobalPosition = position + new Vector3(step * .65f, step * .45f, 0);
                    camera.LookAt(camera.GlobalPosition + direction.Rotated(Vector3.Up, step * .025f), Vector3.Up);
                    await Draw();
                    if (step % 4 == 0) await Capture($"{label}-move-{step:D2}");
                }
            }
        }
        if (Array.IndexOf(OS.GetCmdlineUserArgs(), "ocean-visibility-route") >= 0)
        {
            var eye = new Vector3(-11215,885,5440);
            await TeleportAndRequire(eye,90,"Ocean visibility location");
            var ocean = terrain.GetNode<MeshInstance3D>("InfiniteWater");
            var bounds = ocean.CustomAabb;
            for (int step = 0; step <= 48; step++)
            {
                var direction = new Vector3(0,-.32f,-1).Rotated(Vector3.Up,Mathf.Tau*step/48);
                camera.LookAt(eye+direction,Vector3.Up);
                terrain._update_water_position();
                Require(bounds.HasPoint(eye + direction * 2800 - ocean.GlobalPosition),
                    "Ocean bounds miss visible sea at heading step "+step);
                if (step == 0)
                {
                    try
                    {
                        ocean.CustomAabb = default;
                        await Capture("ocean-original-bounds");
                    }
                    finally { ocean.CustomAabb = bounds; }
                }
                await Draw();
                if (step % 6 == 0) await Capture($"ocean-turn-{step:D2}");
            }
            foreach (var coastEye in new[]{new Vector3(-11473,401,6276),new Vector3(-11441,185,6714),new Vector3(-2615,8,-2645)})
            {
                await TeleportAndRequire(coastEye,90,"Ocean terrain intersection");
                for (int step=0; step<24; step++)
                {
                    camera.GlobalPosition = coastEye + Vector3.Right * step;
                    camera.LookAt(camera.GlobalPosition + new Vector3(0,coastEye.Y<10?-.15f:-1,-1).Rotated(Vector3.Up,Mathf.Tau*step/24),Vector3.Up);
                    terrain._update_water_position();
                    await Draw();
                    if (step%6==0) await Capture($"ocean-land-{coastEye.Y}-{step:D2}");
                }
            }
        }
        if (Array.IndexOf(OS.GetCmdlineUserArgs(), "fft-beach-route") >= 0)
        {
            var beach=new Vector3(-1328,11,-724);
            await TeleportAndRequire(beach,90,"FFT beach");
            var outward=Vector3.Forward;
            double bottom=double.PositiveInfinity;
            for(int i=0;i<24;i++)
            {
                var d=Vector3.Forward.Rotated(Vector3.Up,i*Mathf.Tau/24);
                double h=terrain._get_height(beach.X+50*d.X,beach.Z+50*d.Z);
                if(h<bottom){bottom=h;outward=d;}
            }
            camera.LookAt(beach+outward*26+Vector3.Down*8,Vector3.Up);
            await Capture("fft-beach");
            camera.GlobalPosition=beach+outward*10+Vector3.Up*24;
            camera.LookAt(camera.GlobalPosition+outward*.18f+Vector3.Down,Vector3.Up);
            for(int i=0;i<=36;i++)
            {
                await Draw();
                if(i%9==0)await Capture($"fft-beach-{i:D2}");
            }
            camera.GlobalPosition=beach+outward*550+Vector3.Up*690;
            camera.LookAt(camera.GlobalPosition+outward*.6f+Vector3.Down,Vector3.Up);
            await Capture("fft-altitude");
        }
        if (Array.IndexOf(OS.GetCmdlineUserArgs(), "ocean-sun-route") >= 0)
        {
            var eye=new Vector3(-256,226,-3151);
            await TeleportAndRequire(eye,90,"Ocean solar reflection");
            foreach(int hour in new[]{14,17})
            {
                weather.PreviewTime(hour);
                await Draw();
                var sun=weather.GetNode<DirectionalLight3D>("../Sun").GlobalBasis.Z;
                for(int step=0;step<16;step++)
                {
                    camera.GlobalPosition=eye+Vector3.Right*step;
                    camera.LookAt(camera.GlobalPosition+new Vector3(sun.X,-Math.Max(.22f,sun.Y),sun.Z),Vector3.Up);
                    await Draw();
                    if(step%8==0)await Capture($"ocean-sun-{hour}-{step}");
                }
            }
            weather.PreviewTime(14);
        }
        if (Array.IndexOf(OS.GetCmdlineUserArgs(), "ocean-stream-route") >= 0)
        {
            var start = new Vector3(-1774,21,-8301);
            await TeleportAndRequire(start,90,"Fast ocean flight");
            var revision=terrain.committed_revision;
            for(int step=0;step<96;step++)
            {
                camera.GlobalPosition=start+new Vector3(step*4,0,-step*7);
                camera.LookAt(camera.GlobalPosition+new Vector3(.4f,-.45f,-1),Vector3.Up);
                await Draw();
                if(step%8==0)await Capture($"ocean-stream-{step:D2}");
            }
            // Local patches publish while moving. The full revision catches up
            // only once the last requested ring has finished streaming.
            deadline.Restart();
            while(terrain.committed_revision==revision && deadline.Elapsed.TotalSeconds<60)await Draw();
            Require(terrain.committed_revision!=revision,"Terrain did not finish streaming after fast ocean flight.");
            await Capture("ocean-stream-settled");
        }
        if (Array.IndexOf(OS.GetCmdlineUserArgs(), "ocean-repair-route") >= 0)
        {
            var reports = new Vector3[] { new(-940,163,-1878), new(-2615,80,-2645),
                new(-1101,280,-1846), new(-329,57,-1448), new(-418,48,-264), new(-2,31,-243) };
            for (int index = 0; index < reports.Length; index++)
            {
                var reportPosition = reports[index];
                await TeleportAndRequire(reportPosition, 90, $"Ocean report {index + 1}");
                for (int step = 0; step < 32; step++)
                {
                    camera.GlobalPosition = reportPosition + new Vector3(step * .7f, -step * .6f, 0);
                    camera.LookAt(camera.GlobalPosition + new Vector3(-.3f,-.8f,-1).Rotated(Vector3.Up, step * .025f), Vector3.Up);
                    terrain._update_water_position();
                    await Draw();
                    if (step % 8 == 0) await Capture($"ocean-report-{index + 1}-step-{step:D2}");
                }
                if (index == 1)
                {
                    camera.GlobalPosition = new Vector3(reportPosition.X, (float)terrain.water_level + 10, reportPosition.Z);
                    camera.LookAt(camera.GlobalPosition + new Vector3(.086f,-.174f,.981f), Vector3.Up);
                    terrain._update_water_position();
                    await Capture("ocean-demo-angle",true);
                }
            }
        }
        Require(terrain.DynamicOceanPublishedFrames>=3,"Live spectral publication stopped.");
        using var process=Process.GetCurrentProcess();
        return new D{["renderer"]=renderer,["adapter"]=RenderingServer.GetVideoAdapterName(),
            ["frames"]=records,["actual_saved_world"]=true,
            ["peak_working_set_mib"]=process.PeakWorkingSet64/(1024.0*1024),
            ["scope"]="Saved-world viewport timings and presentation intervals during the recorded route."};
    }
}
