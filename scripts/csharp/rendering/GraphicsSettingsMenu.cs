using Godot;
using System;
using WorldEnvironmentResource = Godot.Environment;

namespace PredatorIsle.Rendering;

/// <summary>ESC overlay: gameplay input is suspended, terrain streaming stays alive.
/// Draft changes are staged to avoid reallocating render targets on every slider tick.</summary>
public partial class GraphicsSettingsMenu : CanvasLayer
{
    private GraphicsOptions applied, draft;
    private string renderer = "";
    private bool syncing, persist, built;
    private WorldEnvironmentResource environment = null!;
    private DirectionalLight3D sun = null!;
    private HSlider preset = null!, renderScale = null!;
    private Label presetLabel = null!, scaleLabel = null!, status = null!, clockLabel = null!;
    private OptionButton aa = null!, shadows = null!, sky = null!, fps = null!, windowMode = null!;
    private CheckButton fog = null!, bloom = null!, occlusion = null!, vsync = null!;
    private Button apply = null!, resume = null!;
    private WorldWeather? weather;
    private HSlider? timeSlider;
    private bool timeDragging;
    private CheckButton? freezeTime;
    private OptionButton? cycleSpeed;
    private static readonly float[] CycleSpeeds = { .25f, .5f, 1f, 2f, 5f, 10f, 60f };

    public override void _Process(double delta)
    {
        if (Visible && built && weather is not null) SyncWorldTime();
    }

    private void SyncWorldTime()
    {
        if (weather is null || timeSlider is null) return;
        int minutes = (int)(weather.Hour * 60) % 1440;
        clockLabel.Text = $"WORLD TIME  {minutes / 60:00}:{minutes % 60:00}";
        if (!timeDragging) timeSlider.SetValueNoSignal(weather.Hour);
        freezeTime?.SetPressedNoSignal(weather.TimeFrozen);
        cycleSpeed?.Select(Array.IndexOf(CycleSpeeds, weather.DayCycleSpeed));
    }

    private void SetHour(double hour)
    {
        weather?.SetWorldTime(hour, !timeDragging);
        SyncWorldTime();
    }

    internal bool IsOpen => Visible;
    internal GraphicsOptions Draft => draft;
    internal GraphicsOptions Applied => applied;

    public override void _Ready()
    {
        Layer = 100;
        Visible = false;
        environment = GetNode<WorldEnvironment>("../WorldEnvironment").Environment
            ?? throw new InvalidOperationException("Graphics settings require the world environment.");
        sun = GetNode<DirectionalLight3D>("../Sun");
        weather = GetNodeOrNull<WorldWeather>("../Weather");
        renderer = RenderingServer.GetCurrentRenderingMethod();
        persist = GetViewport() == GetTree().Root && DisplayServer.GetName() != "headless";
        bool saved = persist && FileAccess.FileExists(GraphicsSettingsStore.Path);
        applied = saved ? GraphicsSettingsStore.Load() : GraphicsOptions.Default;
        if (persist && !saved) applied = applied with
        {
            WindowMode = GraphicsOptions.ReadWindowMode(),
            VSync = DisplayServer.WindowGetVsyncMode() != DisplayServer.VSyncMode.Disabled,
            FrameLimit = Array.IndexOf(GraphicsOptions.FrameLimits, Engine.MaxFps) >= 0 ? Engine.MaxFps : 0
        };
        draft = applied;
        if (DisplayServer.GetName() != "headless")
        {
            applied.ApplyGraphics(GetViewport(), environment, sun, renderer);
            if (saved) applied.ApplyDisplay();
        }
        // The menu is not a startup dependency. Create controls on the first
        // ESC, after terrain has had a chance to publish its first chunks.
    }

    // FreeCamera owns ESC dispatch so inventory and settings cannot open together.
    public override void _UnhandledInput(InputEvent input)
    {
        // Anything the menu controls did not use must not reach the game.
        if (IsOpen) GetViewport().SetInputAsHandled();
    }

    internal void Open()
    {
        if (IsOpen) return;
        if (!built)
        {
            Build();
            built = true;
        }
        draft = applied;
        if (persist) draft = draft with { WindowMode = GraphicsOptions.ReadWindowMode() };
        Visible = true;
        Input.MouseMode = Input.MouseModeEnum.Visible;
        Sync();
        SyncWorldTime();
        resume.GrabFocus();
    }

    internal void Close()
    {
        if (!IsOpen) return;
        ApplyDraft();
        Visible = false;
        Input.MouseMode = Input.MouseModeEnum.Captured;
    }

    internal void ApplyDraft()
    {
        draft = draft.Normalize();
        if (draft != applied)
        {
            draft.ApplyGraphics(GetViewport(), environment, sun, renderer);
            if (persist) draft.ApplyDisplay();
            applied = draft;
            if (persist && GraphicsSettingsStore.Save(applied) != Error.Ok)
            {
                Sync();
                status.Text = "Applied for this session; settings could not be saved.";
                return;
            }
        }
        Sync();
        status.Text = "Settings applied.";
    }

    private void Change(GraphicsOptions value)
    {
        if (syncing) return;
        draft = value.Normalize();
        Sync();
    }

    private void Sync()
    {
        syncing = true;
        int index = draft.PresetIndex;
        if (index >= 0) preset.SetValueNoSignal(index);
        presetLabel.Text = index < 0 ? "CUSTOM" : GraphicsOptions.PresetNames[index].ToUpperInvariant();
        renderScale.SetValueNoSignal(draft.RenderScale * 100);
        scaleLabel.Text = $"{Mathf.RoundToInt(draft.RenderScale * 100)}%";
        aa.Select(draft.Aa);
        shadows.Select(draft.Shadows);
        sky.Select(draft.Sky);
        fps.Select(Array.IndexOf(GraphicsOptions.FrameLimits, draft.FrameLimit));
        windowMode.Select(draft.WindowMode);
        fog.SetPressedNoSignal(draft.Fog);
        bloom.SetPressedNoSignal(draft.Bloom);
        occlusion.SetPressedNoSignal(draft.Occlusion);
        vsync.SetPressedNoSignal(draft.VSync);
        apply.Disabled = draft == applied;
        status.Text = draft == applied ? "Saved settings are active." : "Apply or Resume to use your changes.";
        syncing = false;
    }

    private static Label Text(string text, int size, Color color)
    {
        var label = new Label { Text = text, MouseFilter = Control.MouseFilterEnum.Ignore };
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color);
        return label;
    }

    private static HBoxContainer Row(VBoxContainer rows, string title, string tip)
    {
        var row = new HBoxContainer { TooltipText = tip };
        row.AddThemeConstantOverride("separation", 14);
        var label = Text(title, 16, new Color(.83f, .89f, .88f));
        label.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        row.AddChild(label);
        rows.AddChild(row);
        return row;
    }

    private static OptionButton Choice(HBoxContainer row, string name, string[] values, Action<int> onChange)
    {
        var choice = new OptionButton { Name = name, CustomMinimumSize = new Vector2(220, 34) };
        foreach (string value in values) choice.AddItem(value);
        choice.ItemSelected += i => onChange((int)i);
        row.AddChild(choice);
        return choice;
    }

    private static CheckButton Toggle(HBoxContainer row, string name, Action<bool> onChange)
    {
        var button = new CheckButton { Name = name };
        button.Toggled += value => onChange(value);
        row.AddChild(button);
        return button;
    }

    private void Build()
    {
        var root = new Control { Name = "SettingsOverlay", MouseFilter = Control.MouseFilterEnum.Stop };
        AddChild(root);
        root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var dim = new ColorRect { Color = new Color(.012f, .022f, .030f, .68f), MouseFilter = Control.MouseFilterEnum.Ignore };
        root.AddChild(dim);
        dim.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        var panel = new PanelContainer { Name = "GraphicsPanel" };
        root.AddChild(panel);
        panel.AnchorLeft = .17f; panel.AnchorRight = .83f;
        panel.AnchorTop = .065f; panel.AnchorBottom = .935f;
        var surface = new StyleBoxFlat
        {
            BgColor = new Color(.035f, .055f, .065f, .98f),
            BorderColor = new Color(.23f, .41f, .39f),
            ContentMarginLeft = 24, ContentMarginRight = 24, ContentMarginTop = 20, ContentMarginBottom = 20,
            BorderWidthLeft = 1, BorderWidthRight = 1, BorderWidthTop = 1, BorderWidthBottom = 1,
            CornerRadiusTopLeft = 12, CornerRadiusTopRight = 12, CornerRadiusBottomLeft = 12, CornerRadiusBottomRight = 12
        };
        panel.AddThemeStyleboxOverride("panel", surface);
        var stack = new VBoxContainer();
        stack.AddThemeConstantOverride("separation", 10);
        panel.AddChild(stack);

        var header = new HBoxContainer();
        var title = Text("PREDATOR ISLE", 26, new Color(.92f, .96f, .94f));
        title.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        header.AddChild(title);
        clockLabel = Text("SETTINGS", 14, new Color(.56f, .76f, .71f));
        header.AddChild(clockLabel);
        stack.AddChild(header);
        var subtitle = Text("GRAPHICS  /  DISPLAY", 16, new Color(.54f, .79f, .72f));
        stack.AddChild(subtitle);
        stack.AddChild(new HSeparator());

        var presetHeader = new HBoxContainer();
        var presetTitle = Text("Graphics quality", 19, new Color(.9f, .94f, .93f));
        presetTitle.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        presetHeader.AddChild(presetTitle);
        presetLabel = Text("", 17, new Color(.62f, .87f, .77f));
        presetHeader.AddChild(presetLabel);
        stack.AddChild(presetHeader);
        preset = new HSlider { Name = "GraphicsPreset", MinValue = 0, MaxValue = 3, Step = 1,
            CustomMinimumSize = new Vector2(0, 25), TickCount = 4, TicksOnBorders = true,
            TooltipText = "Select a quality preset. Display and FPS preferences are preserved." };
        preset.ValueChanged += value => Change(draft.WithPreset((int)value));
        stack.AddChild(preset);
        var labels = new HBoxContainer();
        foreach (string name in GraphicsOptions.PresetNames)
        {
            var text = Text(name, 13, new Color(.65f, .73f, .74f));
            text.HorizontalAlignment = HorizontalAlignment.Center;
            text.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            labels.AddChild(text);
        }
        stack.AddChild(labels);

        var scroll = new ScrollContainer { Name = "GraphicsDetails", SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, CustomMinimumSize = new Vector2(0, 100) };
        stack.AddChild(scroll);
        var rows = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        rows.AddThemeConstantOverride("separation", 8);
        scroll.AddChild(rows);

        if (weather is not null)
        {
            var timeWeather = weather;
            rows.AddChild(Text("WORLD TIME", 16, new Color(.54f, .79f, .72f)));
            var timeRow = Row(rows, "Time of day", "Set the solar and lunar time immediately without restarting.");
            timeSlider = new HSlider { Name = "WorldTime", MinValue = 0, MaxValue = 23.99, Step = .01,
                CustomMinimumSize = new Vector2(220, 30) };
            timeRow.AddChild(timeSlider);
            timeSlider.DragStarted += () => timeDragging = true;
            timeSlider.DragEnded += _ => { timeDragging = false; weather?.SetWorldTime(timeSlider!.Value); };
            timeSlider.ValueChanged += SetHour;
            var timePresets = new HBoxContainer();
            foreach (var pair in new[] { ("Sunrise", 6d), ("Noon", 12d), ("Sunset", 18d), ("Midnight", 0d) })
            {
                var button = new Button { Text = pair.Item1, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
                button.Pressed += () => SetHour(pair.Item2);
                timePresets.AddChild(button);
            }
            rows.AddChild(timePresets);
            freezeTime = Toggle(Row(rows, "Freeze time of day", "Weather and ocean animation continue."),
                "FreezeWorldTime", value => timeWeather.SetDayCycle(value, timeWeather.DayCycleSpeed));
            cycleSpeed = Choice(Row(rows, "Day/night speed", "Adjust the day/night rate independently of weather."),
                "DayCycleSpeed", Array.ConvertAll(CycleSpeeds, value => $"{value:0.##}×"),
                i => timeWeather.SetDayCycle(timeWeather.TimeFrozen, CycleSpeeds[i]));
            var resetTime = new Button { Text = "Reset time controls" };
            resetTime.Pressed += () => { timeWeather.SetDayCycle(false, 1f); SetHour(timeWeather.start_hour); };
            rows.AddChild(resetTime);
            rows.AddChild(new HSeparator());
        }
        var scaleRow = Row(rows, "3D resolution", "Lower values reduce rendered pixels while keeping the interface sharp.");
        renderScale = new HSlider { Name = "RenderScale", MinValue = 50, MaxValue = 100, Step = 5,
            CustomMinimumSize = new Vector2(150, 30) };
        renderScale.ValueChanged += value => Change(draft with { RenderScale = (float)(value / 100) });
        scaleRow.AddChild(renderScale);
        scaleLabel = Text("", 15, new Color(.83f, .89f, .88f));
        scaleLabel.CustomMinimumSize = new Vector2(56, 0);
        scaleRow.AddChild(scaleLabel);
        aa = Choice(Row(rows, "Anti-aliasing", "FXAA is inexpensive; MSAA improves geometry edges at a higher cost."),
            "AntiAliasing", new[] { "Off", renderer == "gl_compatibility" ? "FXAA unavailable (Off)" : "FXAA", "2× MSAA", "4× MSAA" },
            i => Change(draft with { Aa = i }));
        shadows = Choice(Row(rows, "Sun & moon shadows", "Higher tiers extend shadow distance and improve cascade coverage."),
            "Shadows", new[] { "Off", "Low · 180 m", "Medium · 500 m", "High · 850 m" }, i => Change(draft with { Shadows = i }));
        sky = Choice(Row(rows, "Sky detail", "Controls cloud sampling and star detail without affecting the day/night clock."),
            "SkyDetail", new[] { "Economy", "Balanced", "High", "Ultra" }, i => Change(draft with { Sky = i }));
        fog = Toggle(Row(rows, "Atmospheric haze", "Distance fog blends terrain into the changing sky."),
            "AtmosphericFog", value => Change(draft with { Fog = value }));
        bloom = Toggle(Row(rows, "Highlight glow", "Subtle bloom for bright sunlight and luminous highlights; extra post-processing."),
            "Bloom", value => Change(draft with { Bloom = value }));
        occlusion = Toggle(Row(rows, renderer == "forward_plus" ? "Ambient occlusion" : "Ambient occlusion (Forward+)",
            "Optional contact shading, available here only on Forward+."), "AmbientOcclusion", value => Change(draft with { Occlusion = value }));
        occlusion.Disabled = renderer != "forward_plus";

        rows.AddChild(new HSeparator());
        fps = Choice(Row(rows, "Frame-rate limit", "Caps rendering to reduce GPU load and power usage."),
            "FrameLimit", Array.ConvertAll(GraphicsOptions.FrameLimits, n => n == 0 ? "Unlimited" : $"{n} FPS"),
            i => Change(draft with { FrameLimit = GraphicsOptions.FrameLimits[i] }));
        vsync = Toggle(Row(rows, "Vertical sync", "Synchronize presentation to the monitor refresh rate."),
            "VSync", value => Change(draft with { VSync = value }));
        windowMode = Choice(Row(rows, "Display mode", "Choose windowed, maximized, or borderless fullscreen."),
            "WindowMode", new[] { "Windowed", "Maximized", "Fullscreen" }, i => Change(draft with { WindowMode = i }));

        stack.AddChild(new HSeparator());
        status = Text("", 14, new Color(.66f, .78f, .76f));
        stack.AddChild(status);
        var actions = new HBoxContainer();
        actions.AddThemeConstantOverride("separation", 10);
        var reset = new Button { Text = "Reset graphics", CustomMinimumSize = new Vector2(140, 40) };
        reset.Pressed += () => Change(draft.WithPreset(1));
        actions.AddChild(reset);
        var spacer = new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore };
        actions.AddChild(spacer);
        apply = new Button { Name = "ApplyGraphics", Text = "Apply", CustomMinimumSize = new Vector2(104, 40) };
        apply.Pressed += ApplyDraft;
        actions.AddChild(apply);
        resume = new Button { Name = "ResumeGame", Text = "Resume  ·  ESC", CustomMinimumSize = new Vector2(150, 40) };
        resume.Pressed += Close;
        var accent = new StyleBoxFlat { BgColor = new Color(.13f, .35f, .29f),
            CornerRadiusTopLeft = 6, CornerRadiusTopRight = 6, CornerRadiusBottomLeft = 6, CornerRadiusBottomRight = 6 };
        resume.AddThemeStyleboxOverride("normal", accent);
        actions.AddChild(resume);
        stack.AddChild(actions);
    }
}
