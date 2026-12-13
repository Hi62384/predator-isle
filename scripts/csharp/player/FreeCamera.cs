using Godot;
using System.Text;
using PredatorIsle.Rendering;

namespace PredatorIsle.Player;

public partial class FreeCamera : Camera3D
{
    [Export(PropertyHint.Range, "1,500,1")] public double move_speed { get; set; } = 35;
    [Export(PropertyHint.Range, "1,10,0.1")] public double sprint_multiplier { get; set; } = 3;
    [Export(PropertyHint.Range, "0.01,1,0.01")] public double mouse_sensitivity { get; set; } = .12;
    [Export] public Node? terrain { get; set; }
    [Export] public Label? debug_label { get; set; }
    [Export] public bool debug_overlay_visible { get; set; }
    [Export] public bool start_in_player_mode { get; set; }
    public bool Flying { get; private set; } = true;
    internal bool AwaitingGround => initialGroundPending || collisionPending;
    private GroundPlayer? groundPlayer;
    private PlayerInventoryHud? inventory;
    private WorldResourcePiles? resourcePiles;
    private InventoryDropRequest? queuedResourceDrop;
    private bool resourcePickupRequested;
    private double resourceTargetDelay;
    private GraphicsSettingsMenu? settingsMenu;
    private bool SettingsOpen => settingsMenu?.IsOpen == true;
    internal bool ModalOpen => InventoryOpen || SettingsOpen;
    internal bool InventoryOpen => inventory?.IsOpen == true;
    private Input.MouseModeEnum mouseModeBeforeInventory;
    // Headless DisplayServer cannot capture a native cursor. Preserve the requested
    // mode there so keyboard and modal tests execute the same state machine.
    // A real display always reads the actual OS mouse state.
    private Input.MouseModeEnum requestedMouseMode = Input.MouseModeEnum.Visible;
    private Input.MouseModeEnum GameplayMouseMode
    {
        get => DisplayServer.GetName() == "headless" ? requestedMouseMode : Input.MouseMode;
        set { requestedMouseMode = value; Input.MouseMode = value; }
    }
    private Label? modeLabel;
    private bool initialGroundPending, collisionPending, toggleRequested, showMovementHud;
    private Vector3 lastEye;
    private double spawnProbeDelay;
    private double blockedNotice;
    private Label? frameRateLabel;
    private Label? positionLabel;
    private Label? speedLabel,biomeLabel;
    private double speedDisplayRemaining;
    private double _pitch = -25;
    private double _debugRefresh;
    private PhysicsRayQueryParameters3D? distanceQuery;
    private Label? distanceLabel;
    private PlayerScaleMarker _marker = null!;
    private int _extensionIndex = -1;
    private static readonly string[] Extensions = { "quarry", "wise_mountains", "volcanic", "spore_forest", "radiation_wasteland", "crystal_wastes", "insect_colony", "alien_infected" };

    public override void _Ready()
    {
        settingsMenu = GetNodeOrNull<GraphicsSettingsMenu>("../SettingsMenu");
        distanceLabel = GetNodeOrNull<Label>("../Interface/RayDistance");
        biomeLabel=GetNodeOrNull<Label>("../Interface/Biome");
        positionLabel = GetNodeOrNull<Label>("../Interface/WorldPosition");
        frameRateLabel=GetNodeOrNull<Label>("../Interface/FrameRate");
        speedLabel=GetNodeOrNull<Label>("../Interface/FlightSpeed");
        modeLabel=GetNodeOrNull<Label>("../Interface/MovementMode");
        CreateInputActions(); _set_debug_overlay_visible(debug_overlay_visible);
        GameplayMouseMode = Input.MouseModeEnum.Captured;
        foreach (string name in new[] { "_badlands_feature_active", "badlands_preview", "start_in_badlands", "_tropical_feature_active", "tropical_preview", "start_in_tropical", "_coast_feature_active", "start_in_coast", "_mountain_feature_active", "start_in_mountain", "_jungle_feature_active", "_forest_feature_active", "_savanna_feature_active", "_swamp_feature_active", "start_in_swamp", "start_in_jungle", "start_in_forest", "start_in_savanna" })
            if (Flag(name)) { _pitch = RotationDegrees.X; break; }
        if (start_in_player_mode) _pitch = 0;
        RotationDegrees = new((float)_pitch, RotationDegrees.Y, RotationDegrees.Z); Far = 50000;
        if (start_in_player_mode)
        {
            Flying = false;
            showMovementHud = true;
            initialGroundPending = true;
            EnsureGroundPlayer().SetActive(true);
            lastEye = GlobalPosition;
            Near = .05f;
            UpdateMovementHud();
            inventory = new PlayerInventoryHud { Name = "PlayerInventory" };
            AddChild(inventory);
            inventory.CloseRequested += () => SetInventoryOpen(false);
            resourcePiles = new WorldResourcePiles { Name = "WorldResourcePiles", TopLevel = true };
            AddChild(resourcePiles);
            resourcePiles.GlobalTransform = Transform3D.Identity;
            inventory.DropRequested += request => queuedResourceDrop = request;
            AddChild(new FirstPersonHands { Name = "FirstPersonHands" });
        }
        _marker = new PlayerScaleMarker { Name = "PlayerScaleReference", Visible = false };
        GetParent().CallDeferred(Node.MethodName.AddChild, _marker);
    }

    private bool Flag(string name) => terrain != null && terrain.Get(name).AsBool();
    private int DebugView => terrain?.Get("terrain_debug_view").AsInt32() ?? 0;
    private void SetDebug(int mode) => terrain?.Call("set_debug_view", mode);
    private void CycleRange(int low, int high) => SetDebug(DebugView >= low && DebugView < high ? DebugView + 1 : low);

    public void _set_debug_overlay_visible(bool value)
    {
        debug_overlay_visible = value;
        foreach (var overlay in GetTree().GetNodesInGroup("terrain_debug_overlay"))
            if (overlay is CanvasLayer layer) layer.Visible = value;
        if (!IsInstanceValid(debug_label)) return;
        debug_label!.MouseFilter = Control.MouseFilterEnum.Ignore;
        if (debug_label.GetParent() is Control panel) { panel.MouseFilter = Control.MouseFilterEnum.Ignore; panel.Visible = value; }
    }

    private void SetInventoryOpen(bool open)
    {
        if (inventory is null || inventory.IsOpen == open) return;
        if (open)
        {
            mouseModeBeforeInventory = GameplayMouseMode;
            toggleRequested = false;
            inventory.SetOpen(true);
            GameplayMouseMode = Input.MouseModeEnum.Visible;
        }
        else
        {
            inventory.SetOpen(false);
            GameplayMouseMode = mouseModeBeforeInventory;
        }
    }

    public override void _Input(InputEvent input)
    {
        // Own both modal shortcuts in one place. ESC dismisses inventory first,
        // then toggles settings when the game is unobstructed.
        if (settingsMenu != null && input.IsAction("freecam_release_mouse"))
        {
            if (input.IsPressed() && !input.IsEcho())
            {
                if (InventoryOpen) SetInventoryOpen(false);
                else if (SettingsOpen) settingsMenu.Close();
                else
                {
                    toggleRequested = false;
                    settingsMenu.Open();
                }
            }
            GetViewport().SetInputAsHandled();
            return;
        }
        if (SettingsOpen)
        {
            // Tab and numbers can navigate controls, but never open inventory
            // or change a quick slot through this overlay.
            return;
        }
        if (inventory is not null)
        {
            // Intercept modal shortcuts before the GUI (Tab would otherwise
            // traverse focus) and before any debug, flight or blob shortcuts.
            if (input.IsAction("inventory_toggle"))
            {
                if (input.IsPressed() && !input.IsEcho()) SetInventoryOpen(!InventoryOpen);
                GetViewport().SetInputAsHandled();
                return;
            }
            if (InventoryOpen && input.IsAction("freecam_release_mouse"))
            {
                if (input.IsPressed() && !input.IsEcho()) SetInventoryOpen(false);
                GetViewport().SetInputAsHandled();
                return;
            }
            // Let the search field and numeric amount editor receive ordinary keys.
            if (InventoryOpen && inventory.IsEditingText && input is InputEventKey) return;
            if (input is InputEventKey)
            {
                for (int i = 0; i < PlayerInventoryHud.QuickSlotCount; i++)
                {
                    if (!input.IsAction("hotbar_slot_" + (i + 1))) continue;
                    if (input.IsPressed() && !input.IsEcho()) inventory.SelectQuickSlot(i);
                    GetViewport().SetInputAsHandled();
                    return;
                }
                if (InventoryOpen)
                {
                    GetViewport().SetInputAsHandled();
                    return;
                }
            }
            // Mouse clicks must reach the inventory GUI, not capture the mouse
            // or rotate the camera; its full-screen overlay handles outside clicks.
            if (InventoryOpen) return;
        }
        if (input is InputEventMouseMotion motion && GameplayMouseMode == Input.MouseModeEnum.Captured)
        {
            _pitch = System.Math.Clamp(_pitch - motion.Relative.Y * mouse_sensitivity, -89, 89);
            RotationDegrees = new((float)_pitch, RotationDegrees.Y - (float)(motion.Relative.X * mouse_sensitivity), RotationDegrees.Z);
            GetViewport().SetInputAsHandled();
        }
        else if (input.IsActionPressed("freecam_release_mouse")) { GameplayMouseMode = Input.MouseModeEnum.Visible; GetViewport().SetInputAsHandled(); }
        else if (input.IsActionPressed("toggle_debug_overlay") && !input.IsEcho()) { _set_debug_overlay_visible(!debug_overlay_visible); GetViewport().SetInputAsHandled(); }
    }

    public override void _Notification(int what)
    {
        if (what == NotificationApplicationFocusOut && GameplayMouseMode == Input.MouseModeEnum.Captured) GameplayMouseMode = Input.MouseModeEnum.Visible;
    }

    public override void _UnhandledInput(InputEvent input)
    {
        if (ModalOpen)
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        if (input is InputEventMouseButton mouse)
        {
            if (mouse.ButtonIndex == MouseButton.Left && mouse.Pressed) GameplayMouseMode = Input.MouseModeEnum.Captured;
            else if (Flying && mouse.Pressed && mouse.ButtonIndex == MouseButton.WheelUp) SetFlightSpeed(move_speed * 1.2);
            else if (Flying && mouse.Pressed && mouse.ButtonIndex == MouseButton.WheelDown) SetFlightSpeed(move_speed / 1.2);
            else if (!Flying && mouse.Pressed && inventory is not null &&
                mouse.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown)
            {
                inventory.CycleQuickSlot(mouse.ButtonIndex == MouseButton.WheelUp ? -1 : 1);
                GetViewport().SetInputAsHandled();
            }
        }
        else if (!Flying && inventory is not null && input.IsActionPressed("freecam_up") && !input.IsEcho())
        {
            if (GameplayMouseMode == Input.MouseModeEnum.Captured) resourcePickupRequested = true;
            GetViewport().SetInputAsHandled();
        }
        else if (input.IsActionPressed("toggle_player_flight") && !input.IsEcho())
        {
            toggleRequested = !toggleRequested;
            GetViewport().SetInputAsHandled();
        }
        else if (input.IsActionPressed("toggle_fullscreen")) ToggleFullscreen();
        else if (input.IsActionPressed("measure_distance"))
        {
            var center = GetViewport().GetVisibleRect().GetCenter();
            distanceQuery?.Dispose();
            distanceQuery = PhysicsRayQueryParameters3D.Create(GlobalPosition, GlobalPosition + ProjectRayNormal(center) * Far, 1);
        }
        else if (input.IsActionPressed("scale_toggle")) { if (_marker.Visible) _marker.Hide(); else if (terrain != null) _marker.place(this, terrain); }
        else if (input.IsActionPressed("scale_place") && terrain != null) _marker.place(this, terrain);
        else if (input.IsActionPressed("terrain_debug_shaded") && terrain != null) SetDebug(0);
        else if (input is InputEventKey key && key.Pressed && terrain != null)
        {
            if (key.PhysicalKeycode == Key.F10 && key.ShiftPressed && key.CtrlPressed) CycleRange(149, 153);
            else if (key.PhysicalKeycode == Key.F10 && key.ShiftPressed)
            {
                for (int attempt = 0; attempt < 8; attempt++)
                {
                    _extensionIndex = (_extensionIndex + 1) % 8;
                    if (terrain.Call("jump_to_extension", Extensions[_extensionIndex]).AsBool()) break;
                }
            }
            else if (key.PhysicalKeycode == Key.F12 && key.CtrlPressed) CycleRange(119, 130);
            else if (key.PhysicalKeycode == Key.F12) terrain.Call("jump_to_beach");
            else if (key.PhysicalKeycode == Key.F1 && key.CtrlPressed) CycleRange(99, 118);
            else if (key.PhysicalKeycode == Key.F1) terrain.Call("jump_to_coast");
            else if (key.PhysicalKeycode == Key.F2 && key.CtrlPressed) CycleRange(81, 98);
            else if (key.PhysicalKeycode == Key.F2) terrain.Call("jump_to_mountain");
            else if (key.PhysicalKeycode == Key.F3 && key.CtrlPressed) CycleRange(61, 80);
            else if (key.PhysicalKeycode == Key.F3) terrain.Call("jump_to_swamp");
            else if (key.PhysicalKeycode == Key.F4) terrain.Call("jump_to_savanna");
            else if (key.PhysicalKeycode == Key.F10 && key.CtrlPressed) CycleRange(47, 60);
            else if (key.PhysicalKeycode == Key.F6) CycleRange(28, 35);
            else if (key.PhysicalKeycode == Key.F8 && key.CtrlPressed) CycleRange(131, 140);
            else if (key.PhysicalKeycode == Key.F8 && key.ShiftPressed) terrain.Call("jump_to_tropical");
            else if (key.PhysicalKeycode == Key.F8) terrain.Call("jump_to_jungle");
            else if (key.PhysicalKeycode == Key.F9 && key.CtrlPressed) CycleRange(141, 148);
            else if (key.PhysicalKeycode == Key.F9 && key.ShiftPressed) terrain.Call("jump_to_badlands");
            else if (key.PhysicalKeycode == Key.F9) terrain.Call("jump_to_forest");
            else if (key.PhysicalKeycode == Key.F10) CycleRange(36, 46);
            else if (input.IsActionPressed("terrain_debug")) terrain.Call("cycle_debug_view");
        }
        else if (input.IsActionPressed("terrain_debug") && terrain != null) terrain.Call("cycle_debug_view");
    }

    private void SetFlightSpeed(double value)
    {
        move_speed = System.Math.Clamp(value, 1, 500);
        if (speedLabel is null) return;
        speedDisplayRemaining = 1.5;
        speedLabel.Show();
    }

    private GroundPlayer EnsureGroundPlayer()
    {
        if (groundPlayer is not null) return groundPlayer;
        // Top-level keeps the capsule upright and independent of camera pitch.
        // Keeping FreeCamera itself preserves the terrain's streaming target,
        // viewport camera, diagnostic paths, and external teleport interface.
        groundPlayer = new GroundPlayer { Name = "PlayerBody", TopLevel = true };
        AddChild(groundPlayer);
        groundPlayer.PlaceEye(GlobalPosition);
        return groundPlayer;
    }

    private void UpdateMovementHud()
    {
        if (modeLabel is null || !showMovementHud) return;
        modeLabel.Show();
        string text = Flying
            ? (blockedNotice > 0 ? "FLY  |  Move clear of terrain before landing  |  F retry" : "FLY  |  F player  •  Q/E descend/ascend  •  Wheel speed")
            : AwaitingGround
                ? "PLAYER  |  Waiting for terrain collision…  •  F fly"
                : "PLAYER  |  WASD move  •  Shift run  •  Space jump  •  F fly";
        if (inventory is not null) text += Flying ? "  •  Tab inventory" : "  •  E pick up  •  Tab inventory";
        if (settingsMenu != null) text += "  •  Esc settings";
        // Keep the existing movement hint clear of the bottom-center hotbar.
        if (inventory is not null)
        {
            modeLabel.OffsetTop = -138;
            modeLabel.OffsetBottom = -110;
        }
        if (modeLabel.Text != text) modeLabel.Text = text;
    }

    internal void ToggleFlight()
    {
        showMovementHud = true;
        blockedNotice = 0;
        var body = EnsureGroundPlayer();
        if (!Flying)
        {
            Flying = true;
            initialGroundPending = collisionPending = false;
            body.SetActive(false);
        }
        else
        {
            // Don't enable collision while the player capsule intersects a wall.
            if (!body.ClearAtEye(GlobalPosition))
            {
                blockedNotice = 2;
                UpdateMovementHud();
                return;
            }
            Flying = false;
            initialGroundPending = false;
            collisionPending = terrain is PredatorIsle.Terrain.ChunkTerrain;
            body.SetActive(true);
            body.PlaceEye(GlobalPosition);
            lastEye = GlobalPosition;
            speedDisplayRemaining = 0;
            speedLabel?.Hide();
            Near = .05f;
        }
        UpdateMovementHud();
    }

    internal void MoveGrounded(Vector2 axes, bool running, bool jump, double delta)
    {
        var body = EnsureGroundPlayer();
        var world = terrain as PredatorIsle.Terrain.ChunkTerrain;
        // A streamed biome teleport commits by assigning the camera position.
        // Rebase the physical body to that exact position and reset velocity.
        if (lastEye.DistanceSquaredTo(GlobalPosition) > .0001f)
        {
            body.PlaceEye(GlobalPosition);
            lastEye = GlobalPosition;
            if (!initialGroundPending) collisionPending = world is not null;
        }
        if (world?._teleport_pending == true) return;
        if (initialGroundPending)
        {
            spawnProbeDelay -= delta;
            if (spawnProbeDelay > 0) return;
            spawnProbeDelay = .15;
            if (world is not null && !world.HasPlayerCollisionCoverage(GlobalPosition)) return;
            var eye = GlobalPosition;
            // A nearby slope or a newly opened cave mouth may invalidate the
            // sampled location. Probe a small neighborhood of real colliders.
            bool found = body.TryPlaceOnGround(eye);
            for (int i = 0; !found && i < 8; i++)
            {
                float angle = i * Mathf.Tau / 8;
                found = body.TryPlaceOnGround(eye + new Vector3(Mathf.Cos(angle) * 4, 0, Mathf.Sin(angle) * 4));
            }
            if (!found) return;
            initialGroundPending = false;
            GlobalPosition = lastEye = body.Eye;
        }
        if (collisionPending)
        {
            if (world is not null && !world.HasPlayerCollisionCoverage(GlobalPosition)) return;
            if (!body.ClearAtEye(GlobalPosition))
            {
                // A collider may have arrived after a fast flight. Return to
                // noclip instead of allowing a physics penetration to eject us.
                Flying = true;
                collisionPending = false;
                body.SetActive(false);
                blockedNotice = 2;
                return;
            }
            collisionPending = false;
        }
        body.Step(GroundPlayer.HorizontalDirection(GlobalBasis, axes), running, jump, delta);
        GlobalPosition = lastEye = body.Eye;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (toggleRequested)
        {
            toggleRequested = false;
            if (!ModalOpen) ToggleFlight();
        }
        blockedNotice = System.Math.Max(0, blockedNotice - delta);
        var axes = ModalOpen ? Vector2.Zero : Input.GetVector("freecam_left", "freecam_right", "freecam_forward", "freecam_back");
        var direction = Basis * new Vector3(axes.X, 0, axes.Y) +
            Vector3.Up * (ModalOpen ? 0f : Input.GetAxis("freecam_down", "freecam_up"));
        if (direction.LengthSquared() > 0) direction = direction.Normalized();
        double speed = move_speed * (Input.IsActionPressed("freecam_sprint") ? sprint_multiplier : 1);
        if (speedLabel is not null && speedDisplayRemaining > 0)
        {
            speedLabel.Text = $"Flight speed  {speed:0.#} m/s";
            speedDisplayRemaining -= delta;
            if (speedDisplayRemaining <= 0) speedLabel.Hide();
        }
        if (Flying) GlobalPosition += direction * (float)(speed * delta);
        else
        {
            bool controls = !ModalOpen && GameplayMouseMode == Input.MouseModeEnum.Captured;
            bool running = controls && Input.IsActionPressed("freecam_sprint");
            MoveGrounded(controls ? axes : Vector2.Zero, running,
                controls && Input.IsActionJustPressed("player_jump"), delta);
            speed = running ? GroundPlayer.RunSpeed : GroundPlayer.WalkSpeed;
        }
        UpdateResourceInteraction(delta);
        UpdateMovementHud();
        if (distanceQuery is not null)
        {
            var hit = GetWorld3D().DirectSpaceState.IntersectRay(distanceQuery);
            if (distanceLabel is not null)
            {
                distanceLabel.Text = hit.Count == 0 ? "No collision in range" : $"Distance  {distanceQuery.From.DistanceTo(hit["position"].AsVector3()):0.00} m";
                distanceLabel.Show();
            }
            distanceQuery.Dispose();
            distanceQuery = null;
        }
        _debugRefresh -= delta;
        if (_debugRefresh > 0) return;
        _debugRefresh = .2;
        if (terrain is PredatorIsle.Terrain.ChunkTerrain world)
        {
            string cave = world.GetCaveName(GlobalPosition);
            if (biomeLabel is not null) biomeLabel.Text = cave.Length > 0 ? cave : world.get_biome_name_at(GlobalPosition);
        }
        else if(biomeLabel is not null && terrain is not null)biomeLabel.Text=terrain.Call("get_location_biome",GlobalPosition).AsString();
        if (positionLabel is not null)
        {
            var p = GlobalPosition.Round();
            positionLabel.Text = $"X {p.X:0}   Y {p.Y:0}   Z {p.Z:0}";
        }
        if(frameRateLabel is not null)frameRateLabel.Text=$"{Engine.GetFramesPerSecond():0} FPS";
        if (!Flying) Near = .05f;
        else if (terrain != null) Near = (float)System.Math.Clamp((GlobalPosition.Y - terrain.Call("get_height_at", GlobalPosition).AsDouble()) * .01, .1, 10);
        if (debug_label != null && debug_label.IsVisibleInTree()) UpdateDebugLabel(speed);
    }

    // GUI requests are processed on the physics tick so ground and sight queries
    // use the same authoritative collision state as movement.
    private void UpdateResourceInteraction(double delta)
    {
        if (inventory is null || resourcePiles is null) return;
        if (queuedResourceDrop is { } request)
        {
            queuedResourceDrop = null;
            if (Flying || AwaitingGround || groundPlayer?.IsOnFloor() != true)
                inventory.CompleteDrop(false, "Stand on solid ground before dropping a resource.");
            else if (!resourcePiles.FindDropPosition(GlobalPosition, GlobalBasis, out var position, request.Kind))
                inventory.CompleteDrop(false, "No clear ground in front of you. Nothing was removed.");
            else if (resourcePiles.TryDrop(inventory.Inventory, request, position))
                inventory.CompleteDrop(true, $"Dropped {request.Quantity:N0} × {InventoryResources.Get(request.Kind).Name}.");
            else inventory.CompleteDrop(false, "Drop unavailable (pile limit or changed stack). Nothing was removed.");
        }
        if (ModalOpen || Flying || AwaitingGround || GameplayMouseMode != Input.MouseModeEnum.Captured)
        {
            resourcePickupRequested = false;
            resourceTargetDelay = 0;
            inventory.SetPickupHint("");
            return;
        }
        resourceTargetDelay -= delta;
        if (!resourcePickupRequested && resourceTargetDelay > 0) return;
        resourceTargetDelay = .12;
        var pile = resourcePiles.Target(GlobalPosition, -GlobalBasis.Z.Normalized());
        if (resourcePickupRequested)
        {
            resourcePickupRequested = false;
            if (pile is not null)
            {
                int picked = resourcePiles.Pickup(inventory.Inventory, pile);
                if (picked > 0 && pile.Quantity == 0)
                {
                    inventory.SetPickupHint($"Picked up {picked:N0} × {InventoryResources.Get(pile.Kind).Name}");
                    resourceTargetDelay = 1.1;
                    return;
                }
            }
        }
        if (pile is null) inventory.SetPickupHint("");
        else
        {
            int fits = inventory.Inventory.CanAdd(pile.Kind, pile.Quantity);
            string name = InventoryResources.Get(pile.Kind).Name;
            inventory.SetPickupHint(fits == 0 ? $"Pack full  ·  {name} ×{pile.Quantity:N0}" :
                fits < pile.Quantity ? $"E  Pick up {fits:N0} / {pile.Quantity:N0} {name}" :
                $"E  Pick up  {name} ×{pile.Quantity:N0}");
        }
    }

    private void UpdateDebugLabel(double speed)
    {
        var p = GlobalPosition;
        string chunk = terrain?.Call("get_target_chunk").ToString() ?? "n/a";
        string biome = terrain?.Call("get_biome_name_at", p).AsString() ?? "n/a";
        int loaded = terrain?.Call("get_loaded_chunk_count").AsInt32() ?? 0;
        double temperature = terrain?.Call("get_temperature_at", p).AsDouble() ?? 0;
        string climate = terrain?.Call("get_climate_description", p).AsString() ?? "";
        var text = new StringBuilder();
        text.AppendLine($"PREDATOR ISLE  |  TERRAIN STREAMING TEST  |  FPS: {Engine.GetFramesPerSecond()}");
        text.AppendLine(Flying ? "FLY | F player   WASD move   Q/E down/up   Shift boost   Mouse look   Wheel speed   F11 fullscreen   Esc settings/release"
            : "PLAYER | F fly   WASD move   Shift run   Space jump   Mouse look   F11 fullscreen   Esc settings/release");
        text.AppendLine($"Position: ({p.X:F1}, {p.Y:F1}, {p.Z:F1})   Chunk: {chunk}   Biome below camera: {biome}   Loaded: {loaded}   Speed: {speed:F0}");
        text.Append($"{temperature:F1} C ({climate})   |   F7 scale on/off   P place   Reference: 1.80 m");
        if (terrain != null) text.Append($"\nF5: {terrain.Call("get_debug_view_name")}   Ctrl+F5 shaded   F2 Mountain / Ctrl+F2 views");
        text.Append("\nF3 Swamp / Ctrl+F3 views   F4 Savanna / Ctrl+F10 views   F8 Jungle   F9 Forest\nF1 Rocky Coast / Ctrl+F1 Coast views\nF12 Beaches / Ctrl+F12 Sand views\nShift+F8 Tropical / Ctrl+F8 Tropical views\nShift+F9 Badlands / Ctrl+F9 Badlands views");
        foreach (string family in new[] { "coast", "mountain", "swamp", "savanna", "forest", "jungle" })
            if (Flag(family + "_preview")) text.Append($"\n{family.ToUpperInvariant()} PREVIEW: {terrain!.Get(family + "_preview_feature")}");
        if (terrain != null) text.Append('\n').Append(terrain.Call("get_partition_debug"));
        debug_label!.Text = text.ToString();
    }

    private static void CreateInputActions()
    {
        foreach (var (name, key) in new (string, Key)[]
        {
            ("toggle_debug_overlay", Key.Quoteleft), ("freecam_forward", Key.W), ("freecam_back", Key.S),
            ("freecam_left", Key.A), ("freecam_right", Key.D), ("freecam_down", Key.Q), ("freecam_up", Key.E),
            ("freecam_sprint", Key.Shift), ("freecam_release_mouse", Key.Escape), ("toggle_fullscreen", Key.F11),
            ("toggle_player_flight", Key.F), ("player_jump", Key.Space), ("inventory_toggle", Key.Tab),
            ("measure_distance", Key.V), ("scale_toggle", Key.F7), ("scale_place", Key.P), ("terrain_debug", Key.F5)
        }) AddKey(name, new InputEventKey { PhysicalKeycode = key });
        for (int i = 0; i < PlayerInventoryHud.QuickSlotCount; i++)
            AddKey("hotbar_slot_" + (i + 1), new InputEventKey { PhysicalKeycode = (Key)((long)Key.Key1 + i) });
        AddKey("terrain_debug_shaded", new InputEventKey { PhysicalKeycode = Key.F5, CtrlPressed = true });
        AddKey("toggle_fullscreen", new InputEventKey { PhysicalKeycode = Key.Enter, AltPressed = true });
    }
    private static void AddKey(string name, InputEventKey key)
    {
        if (!InputMap.HasAction(name)) InputMap.AddAction(name);
        if (!InputMap.ActionHasEvent(name, key)) InputMap.ActionAddEvent(name, key);
    }
    private static void ToggleFullscreen()
    {
        var mode = DisplayServer.WindowGetMode();
        DisplayServer.WindowSetMode(mode is DisplayServer.WindowMode.Fullscreen or DisplayServer.WindowMode.ExclusiveFullscreen
            ? DisplayServer.WindowMode.Windowed : DisplayServer.WindowMode.ExclusiveFullscreen);
    }
}
