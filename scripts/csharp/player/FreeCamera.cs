using Godot;
using System.Text;

namespace PredatorIsle.Player;

public partial class FreeCamera : Camera3D
{
    [Export(PropertyHint.Range, "1,500,1")] public double move_speed { get; set; } = 35;
    [Export(PropertyHint.Range, "1,10,0.1")] public double sprint_multiplier { get; set; } = 3;
    [Export(PropertyHint.Range, "0.01,1,0.01")] public double mouse_sensitivity { get; set; } = .12;
    [Export] public Node? terrain { get; set; }
    [Export] public Label? debug_label { get; set; }
    [Export] public bool debug_overlay_visible { get; set; }
    [Export] public bool start_walking { get; set; } = true;
    private Label? frameRateLabel;
    private Label? positionLabel;
    private Label? speedLabel,biomeLabel;
    private double speedDisplayRemaining;
    private CaveWalkingController? walkingBody;
    private bool toggleWalkingPending;
    private bool initialWalkingPending=true;
    private double walkingRetry;
    public bool IsWalking=>walkingBody?.Active==true;
    private double _pitch = -25;
    private double _debugRefresh;
    private PhysicsRayQueryParameters3D? distanceQuery;
    private Label? distanceLabel;
    private PlayerScaleMarker _marker = null!;
    private int _extensionIndex = -1;
    private static readonly string[] Extensions = { "quarry", "wise_mountains", "volcanic", "spore_forest", "radiation_wasteland", "crystal_wastes", "insect_colony", "alien_infected" };

    public override void _Ready()
    {
        distanceLabel = GetNodeOrNull<Label>("../Interface/RayDistance");
        biomeLabel=GetNodeOrNull<Label>("../Interface/Biome");
        positionLabel = GetNodeOrNull<Label>("../Interface/WorldPosition");
        frameRateLabel=GetNodeOrNull<Label>("../Interface/FrameRate");
        speedLabel=GetNodeOrNull<Label>("../Interface/FlightSpeed");
        CreateInputActions(); _set_debug_overlay_visible(debug_overlay_visible);
        walkingBody=new CaveWalkingController{Name="WalkingPlayer"};AddChild(walkingBody);
        Input.MouseMode = Input.MouseModeEnum.Captured;
        foreach (string name in new[] { "_badlands_feature_active", "badlands_preview", "start_in_badlands", "_tropical_feature_active", "tropical_preview", "start_in_tropical", "_coast_feature_active", "start_in_coast", "_mountain_feature_active", "start_in_mountain", "_jungle_feature_active", "_forest_feature_active", "_savanna_feature_active", "_swamp_feature_active", "start_in_swamp", "start_in_jungle", "start_in_forest", "start_in_savanna" })
            if (Flag(name)) { _pitch = RotationDegrees.X; break; }
        RotationDegrees = new((float)_pitch, RotationDegrees.Y, RotationDegrees.Z); Far = 50000;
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

    public override void _Input(InputEvent input)
    {
        if (input is InputEventMouseMotion motion && Input.MouseMode == Input.MouseModeEnum.Captured)
        {
            _pitch = System.Math.Clamp(_pitch - motion.Relative.Y * mouse_sensitivity, -89, 89);
            RotationDegrees = new((float)_pitch, RotationDegrees.Y - (float)(motion.Relative.X * mouse_sensitivity), RotationDegrees.Z);
            GetViewport().SetInputAsHandled();
        }
        else if (input.IsActionPressed("freecam_release_mouse")) { Input.MouseMode = Input.MouseModeEnum.Visible; GetViewport().SetInputAsHandled(); }
        else if (input.IsActionPressed("toggle_debug_overlay") && !input.IsEcho()) { _set_debug_overlay_visible(!debug_overlay_visible); GetViewport().SetInputAsHandled(); }
    }

    public override void _Notification(int what)
    {
        if (what == NotificationApplicationFocusOut && Input.MouseMode == Input.MouseModeEnum.Captured) Input.MouseMode = Input.MouseModeEnum.Visible;
    }

    public override void _UnhandledInput(InputEvent input)
    {
        if (input is InputEventMouseButton mouse)
        {
            if (mouse.ButtonIndex == MouseButton.Left && mouse.Pressed) Input.MouseMode = Input.MouseModeEnum.Captured;
            else if (mouse.Pressed && mouse.ButtonIndex == MouseButton.WheelUp) SetFlightSpeed(move_speed * 1.2);
            else if (mouse.Pressed && mouse.ButtonIndex == MouseButton.WheelDown) SetFlightSpeed(move_speed / 1.2);
        }
        else if (input.IsActionPressed("toggle_fullscreen")) ToggleFullscreen();
        else if (input.IsActionPressed("toggle_walking")&&!input.IsEcho())toggleWalkingPending=true;
        else if (input.IsActionPressed("measure_distance"))
        {
            var center = GetViewport().GetVisibleRect().GetCenter();
            distanceQuery?.Dispose();
            distanceQuery = PhysicsRayQueryParameters3D.Create(GlobalPosition, GlobalPosition + ProjectRayNormal(center) * Far);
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

    public override void _PhysicsProcess(double delta)
    {
        if(walkingBody is not null&&walkingBody.Active&&GlobalPosition.DistanceSquaredTo(walkingBody.EyePosition)>16)
        {
            // A biome jump or external teleport moves the streaming target.
            // Release the old collision body and wait for the new local floor.
            walkingBody.Deactivate();initialWalkingPending=start_walking;walkingRetry=0;
        }
        if(initialWalkingPending&&walkingBody is not null)
        {
            // The game starts as an ordinary grounded player. Embedded flight
            // fixtures retain their explicitly controlled camera trajectories.
            if(!start_walking||GetTree().CurrentScene!=GetParent())initialWalkingPending=false;
            else
            {
                walkingRetry-=delta;
                if(walkingRetry<=0)
                {
                    walkingRetry=.25;
                    if(walkingBody.TryActivate(GlobalPosition,out _))
                    {GlobalPosition=walkingBody.EyePosition;initialWalkingPending=false;}
                }
            }
        }
        if(toggleWalkingPending&&walkingBody is not null)
        {
            initialWalkingPending=false;
            toggleWalkingPending=false;string message;
            if(walkingBody.Active){walkingBody.Deactivate();message="Flying  ·  G to walk";}
            else if(walkingBody.TryActivate(GlobalPosition,out string reason)){GlobalPosition=walkingBody.EyePosition;message="Walking  ·  G to fly";}
            else message=reason;
            if(speedLabel is not null){speedLabel.Text=message;speedLabel.Show();speedDisplayRemaining=2.5;}
        }
        var axes = Input.GetVector("freecam_left", "freecam_right", "freecam_forward", "freecam_back");
        var direction = Basis * new Vector3(axes.X, 0, axes.Y) + Vector3.Up * Input.GetAxis("freecam_down", "freecam_up");
        if (direction.LengthSquared() > 0) direction = direction.Normalized();
        bool sprint=Input.IsActionPressed("freecam_sprint");
        double speed=IsWalking?(sprint?PlayerTraversalProfile.SprintSpeed:PlayerTraversalProfile.WalkSpeed):move_speed*(sprint?sprint_multiplier:1);
        if (speedLabel is not null && speedDisplayRemaining > 0)
        {
            if(speedDisplayRemaining<1.5)speedLabel.Text=$"{(IsWalking?"Walking":"Flying")}  {speed:0.#} m/s  ·  G to switch";
            speedDisplayRemaining -= delta;
            if (speedDisplayRemaining <= 0) speedLabel.Hide();
        }
        if(IsWalking&&walkingBody is not null)
        {
            var forward=-GlobalBasis.Z;forward.Y=0;forward=forward.Normalized();
            var right=GlobalBasis.X;right.Y=0;right=right.Normalized();
            var desired=right*axes.X-forward*axes.Y;
            walkingBody.Walk(delta,desired,sprint,Input.IsActionJustPressed("walking_jump"));
            GlobalPosition=walkingBody.EyePosition;
        }
        else GlobalPosition += direction * (float)(speed * delta);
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
        if (terrain != null) Near = (float)System.Math.Clamp((GlobalPosition.Y - terrain.Call("get_height_at", GlobalPosition).AsDouble()) * .01, .1, 10);
        if (debug_label != null && debug_label.IsVisibleInTree()) UpdateDebugLabel(speed);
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
        text.AppendLine("WASD move   G walk/fly   Space jump   Q/E fly down/up   Shift sprint   Mouse look   Wheel flight speed   F11 fullscreen   Esc release");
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
            ("toggle_walking", Key.G), ("walking_jump", Key.Space),
            ("measure_distance", Key.V), ("scale_toggle", Key.F7), ("scale_place", Key.P), ("terrain_debug", Key.F5)
        }) AddKey(name, new InputEventKey { PhysicalKeycode = key });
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
