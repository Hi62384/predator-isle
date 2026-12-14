using Godot;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using PredatorIsle.Rendering;
using PredatorIsle.Player;

namespace PredatorIsle.Checks;

public partial class SkyWeatherChecks : Node
{
    private int checks;
    private readonly List<string> visualFailures = new();

    public override async void _Ready()
    {
        try
        {
            if (Array.IndexOf(OS.GetCmdlineUserArgs(), "cloud-quadrature-diagnostic") >= 0)
            {
                await CheckCloudQuadrature();
                if(visualFailures.Count!=0)
                    throw new InvalidOperationException("Cloud quadrature appearance failures: "+string.Join(" | ",visualFailures));
                GD.Print("Cloud quadrature diagnostics completed.");
                GetTree().CallDeferred(SceneTree.MethodName.Quit, 0);
                return;
            }
            CheckSchedule();
            CheckCelestialClock();
            CheckGraphicsProfiles();
            CheckAtmosphereOptics();
            CheckCloudVolumeFiltering();
            CheckBandingDetector();
            if (DisplayServer.GetName() == "headless") await CheckHeadlessWorldClock();
            if (Array.IndexOf(OS.GetCmdlineUserArgs(), "schedule-only") < 0)
            {
                await CheckRenderedSky();
                await CheckSettingsMenu();
            }
            if (visualFailures.Count != 0)
                throw new InvalidOperationException("Visual regression failures ("+visualFailures.Count+"): "+string.Join(" | ",visualFailures));
            GD.Print($"Atmospheric sky checks passed: {checks}");
            GetTree().CallDeferred(SceneTree.MethodName.Quit, 0);
        }
        catch (Exception error)
        {
            GD.PushError(error.ToString());
            GetTree().CallDeferred(SceneTree.MethodName.Quit, 1);
        }
    }

    private void Require(bool condition, string message)
    {
        checks++;
        if (!condition) throw new InvalidOperationException(message);
    }

    // Report every appearance failure in a single CI run, without weakening
    // any tolerance. Missing resources and render setup still fail immediately.
    private void RequireVisual(bool condition,string message)
    {
        checks++;
        if(condition)return;
        visualFailures.Add(message);
        GD.Print("VISUAL REGRESSION: "+message);
    }

    private void CheckSchedule()
    {
        var kinds = Enum.GetValues<SkyWeather>();
        var cycle = new SkyWeatherCycle(17, SkyWeather.ClearBlue);
        var visited = new HashSet<SkyWeather>();
        for (int i = 0; i < kinds.Length; i++)
        {
            Require(visited.Add(cycle.Current), "A preset repeated before the shuffle bag was exhausted.");
            var start = SkyWeatherSample.Preset(cycle.Current);
            Require(cycle.Sample == start && !cycle.IsTransitioning, "Hold changed its weather.");
            Require(cycle.RemainingSeconds is >= 90 and <= 210, "Hold duration outside range.");
            cycle.Advance(cycle.RemainingSeconds);
            Require(cycle.IsTransitioning && cycle.Sample == start, "Transition jumps at its start.");
            Require(cycle.Target != cycle.Current, "Immediate weather repetition.");
            Require(cycle.RemainingSeconds is >= 30 and <= 50, "Transition duration outside range.");
            var end = SkyWeatherSample.Preset(cycle.Target);
            cycle.Advance(cycle.RemainingSeconds * 0.5);
            Require(cycle.Sample == SkyWeatherSample.Lerp(start, end, 0.5f),
                "Transition midpoint does not blend all weather parameters.");
            cycle.Advance(cycle.RemainingSeconds);
            Require(!cycle.IsTransitioning && cycle.Sample == end, "Transition jumps at its end.");
        }
        Require(visited.Count == kinds.Length, "The cycle omitted a weather preset.");
        var coarse = new SkyWeatherCycle(9382);
        var fine = new SkyWeatherCycle(9382);
        coarse.Advance(25000);
        for (int i = 0; i < 25000; i++) fine.Advance(1);
        Require(coarse.Current == fine.Current && coarse.Target == fine.Target
            && coarse.IsTransitioning == fine.IsTransitioning && coarse.Sample == fine.Sample
            && coarse.RemainingSeconds == fine.RemainingSeconds, "Weather depends on frame partition.");
        var before = coarse.Sample;
        coarse.Advance(double.NaN);
        coarse.Advance(-1);
        Require(coarse.Sample == before, "Invalid clock input changed weather.");
        foreach (var kind in kinds)
        {
            var p = SkyWeatherSample.Preset(kind);
            Require(p.Coverage is >= 0 and <= 1 && p.Haze is >= 0 and <= 1
                && p.CloudDensity is >= 0 and <= 1 && p.Brightness is > 0 and < 1.2f
                && p.SunMultiplier > 0 && p.AmbientMultiplier > 0, "Invalid weather preset.");
        }
        Require(SkyWeatherSample.Preset(SkyWeather.Overcast).SunMultiplier <
            SkyWeatherSample.Preset(SkyWeather.ClearBlue).SunMultiplier, "Overcast does not reduce direct sunlight.");
    }

    private void CheckCelestialClock()
    {
        var clock = new DayNightClock(6);
        Require(clock.SunDirection.X > .999f && Math.Abs(clock.SunDirection.Y) < .0001f, "Sunrise is not east.");
        clock.Advance(300, 1200);
        Require(clock.SunDirection.Y > .85f, "Noon sun is not above the horizon.");
        clock.Advance(300, 1200);
        Require(clock.SunDirection.X < -.999f, "Sunset is not west.");
        clock.Advance(300, 1200);
        Require(clock.SunDirection.Y < -.85f && clock.Hour == 0, "Midnight did not wrap.");
        var coarse = new DayNightClock(23.9);
        var fine = new DayNightClock(23.9);
        coarse.Advance(5123, 1200);
        for (int i = 0; i < 5123; i++) fine.Advance(1, 1200);
        Require(coarse.SunDirection.DistanceTo(fine.SunDirection) < .0001f, "Solar clock depends on frame rate.");
        coarse.Advance(double.NaN, 1200);
        coarse.Advance(1, 0);
        Require(double.IsFinite(coarse.Hour), "Invalid time poisoned the solar clock.");
        var lunarClock=new DayNightClock(0);
        Require(lunarClock.MoonIllumination>.999f && lunarClock.MoonDirection.Y>.8f,"Initial full moon is misaligned.");
        lunarClock.SetLunarAge(29.53/4);
        Require(Math.Abs(lunarClock.MoonIllumination-.5f)<.0001f,"Quarter phase is incorrect.");
        lunarClock.SetLunarAge(29.53/2);
        Require(lunarClock.MoonIllumination<.001f,"New moon is incorrect.");
        lunarClock.SetLunarAge(0);
        lunarClock.Advance(29.53*1200,1200);
        Require(lunarClock.MoonIllumination>.999f,"Lunar cycle did not wrap.");
        var meteor = new MeteorTimeline(84);
        int seen = 0;
        bool previous = false;
        for (int i = 0; i < 6000; i++)
        {
            meteor.Advance(.02);
            var m = meteor.Sample;
            bool visible = m.Strength > 0;
            if (visible && !previous) seen++;
            if (visible)
                Require(m.Head.Y > 0 && Math.Abs(m.Head.Length() - 1) < .001f &&
                    Math.Abs(m.Head.Dot(m.Tangent)) < .001f && m.Tail > 0 && m.Strength <= 1,
                    "Invalid meteor trajectory.");
            previous = visible;
        }
        Require(seen is >= 3 and <= 15, "Meteors are missing or excessively frequent.");
    }

    private void CheckAtmosphereOptics()
    {
        var zenith = AtmosphereLightModel.Transmission(0, 1);
        var horizon = AtmosphereLightModel.Transmission(0, .025f);
        var high = AtmosphereLightModel.Transmission(8, .65f);
        var low = AtmosphereLightModel.Transmission(0, .65f);
        Require(zenith.X > zenith.Y && zenith.Y > zenith.Z && zenith.Z > 0,
            "Atmospheric extinction lost its wavelength dependence.");
        Require(horizon.X < zenith.X && horizon.Z < horizon.X,
            "Low sun did not traverse a longer, warmer atmospheric path.");
        Require(high.X > low.X && high.Z > low.Z, "Altitude did not reduce atmospheric extinction.");
        Require(AtmosphereLightModel.Transmission(0, -.3f) == Vector3.Zero,
            "Sunlight passed through the planet.");
        var haze = AtmosphereLightModel.HorizonTint(0, .75f);
        Require(float.IsFinite(haze.R) && haze.B > haze.R, "Aerial perspective lost blue atmospheric scattering.");
    }

    private void CheckCloudVolumeFiltering()
    {
        // Three independent voxel-scale stripe fields must converge to the
        // same mean. A 2D-only filter would leave Z bands untouched.
        for (int axis = 0; axis < 3; axis++)
        {
            const int size = 8;
            byte[] volume = new byte[size * size * size * 4];
            for (int z = 0; z < size; z++)
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                int coordinate = axis == 0 ? x : axis == 1 ? y : z;
                int index = ((z * size + y) * size + x) * 4;
                for (int c = 0; c < 3; c++) volume[index + c] = (byte)((coordinate & 1) * 254);
                volume[index + 3] = 255;
            }
            for (int extent = size; extent > 1; extent /= 2)
            {
                volume = CloudVolumeTexture.Downsample(volume, extent);
                for (int i = 0; i < volume.Length; i += 4)
                    Require(volume[i] == 127 && volume[i + 1] == 127 && volume[i + 2] == 127 && volume[i + 3] == 255,
                        "Cloud footprint filtering retained voxel bands on axis " + axis);
            }
        }
    }

    private void CheckBandingDetector()
    {
        const int width = 256, height = 192;
        double[] Field(Func<int, int, double> sample)
        {
            var pixels = new double[width * height];
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++) pixels[y * width + x] = sample(x, y);
            return pixels;
        }
        foreach (bool curved in new[] { false, true })
        {
            var bands = Field((x, y) => .35 + .055 * Math.Sin(2 * Math.PI
                * (y + .35 * x + (curved ? .0007 * x * x : 0)) / 16));
            var result = SkyBandingMetrics.Measure(bands, width, height);
            GD.Print($"Banding detector {(curved ? "curved" : "slanted")} control: " +
                $"coherence {result.Coherence:F4}, candidates {result.Candidates}");
            Require(result.Candidates > 0 && result.Coherence > SkyBandingMetrics.MaximumCoherence,
                "Cloud banding detector missed repeated " + (curved ? "curved" : "slanted") + " slices.");
        }
        foreach (bool cloud in new[] { false, true })
        {
            var smooth = Field((x, y) => .35 + (cloud
                ? .28 * Math.Exp(-((x - 120.0) * (x - 120) / 1800 + (y - 80.0) * (y - 80) / 900))
                : .16 * Math.Tanh((y - 96) * .024)));
            var result = SkyBandingMetrics.Measure(smooth, width, height);
            GD.Print($"Banding detector {(cloud ? "isolated cloud" : "smooth horizon")} control: " +
                $"coherence {result.Coherence:F4}, candidates {result.Candidates}");
            Require(result.Coherence < SkyBandingMetrics.MaximumCoherence,
                "Cloud banding detector confused a broad " + (cloud ? "cloud edge" : "horizon") + " with repeated slices.");
        }
        // Native-resolution ridges can disappear in the broad detector's
        // 480px resampling. Calibrate the separate fine band against sharp,
        // curved silhouettes, not only easy smooth Gaussian negatives.
        double maximumFineNegative = 0;
        foreach (double angle in new[] { 0.0, .4, .8, 1.2, 1.6 })
        {
            var fineBands = Field((x, y) =>
            {
                double cx=x-width*.5,cy=y-height*.5;
                double u=cx*Math.Sin(angle)+cy*Math.Cos(angle),v=cx*Math.Cos(angle)-cy*Math.Sin(angle);
                return .45+.035*Math.Sin(2*Math.PI*(u+.001*v*v)/6);
            });
            var fine = SkyBandingMetrics.MeasureFine(fineBands,width,height);
            Require(fine.Coherence>SkyBandingMetrics.MaximumFineCoherence,
                "Fine cloud band detector missed curved native-resolution ridges.");
            foreach(double softness in new[]{.55,1.2,3.0})
            {
                var edge = Field((x,y) =>
                {
                    double cx=x-width*.5,cy=y-height*.5;
                    double u=cx*Math.Sin(angle)+cy*Math.Cos(angle),v=cx*Math.Cos(angle)-cy*Math.Sin(angle);
                    return .22+.275*(1+Math.Tanh((u-.003*v*v)/softness));
                });
                var negative=SkyBandingMetrics.MeasureFine(edge,width,height);
                maximumFineNegative=Math.Max(maximumFineNegative,negative.Coherence);
                Require(negative.Coherence<SkyBandingMetrics.MaximumFineCoherence,
                    "Fine cloud band detector confused a sharp curved silhouette with ridges.");
            }
        }
        var ellipse=Field((x,y) =>
        {
            double cx=x-width*.5,cy=y-height*.5;
            return .22+.275*(1+Math.Tanh((1-Math.Sqrt(cx*cx/(108*108)+cy*cy/(75*75)))*75/.55));
        });
        var ellipseResult=SkyBandingMetrics.MeasureFine(ellipse,width,height);
        maximumFineNegative=Math.Max(maximumFineNegative,ellipseResult.Coherence);
        Require(ellipseResult.Coherence<SkyBandingMetrics.MaximumFineCoherence,
            "Fine cloud band detector confused an isolated sharp billow with ridges.");
        var random=new Random(491);
        var grain=Field((x,y) => .45+.028*Math.Sqrt(-2*Math.Log(Math.Max(random.NextDouble(),1e-12)))
            *Math.Cos(2*Math.PI*random.NextDouble()));
        var grainResult=SkyBandingMetrics.MeasureFine(grain,width,height);
        maximumFineNegative=Math.Max(maximumFineNegative,grainResult.Coherence);
        Require(grainResult.Coherence<SkyBandingMetrics.MaximumFineCoherence,
            "Fine cloud band detector confused nonperiodic grain with repeated ridges.");
        GD.Print($"Fine cloud band detector hard-negative maximum: {maximumFineNegative:F5}");
    }

    private void CheckGraphicsProfiles()
    {
        var d = GraphicsOptions.Default;
        Require(d.PresetIndex == 1 && d.RenderScale == .8f && !d.Bloom, "Default rendering budget changed.");
        for (int i = 0; i < 4; i++)
        {
            var p = (d with { FrameLimit = 120, VSync = false, WindowMode = 2 }).WithPreset(i);
            Require(p.PresetIndex == i && p.FrameLimit == 120 && !p.VSync && p.WindowMode == 2,
                "Quality preset reset unrelated display preferences.");
        }
        Require(d.EffectiveAa("gl_compatibility") == 0 && d.EffectiveAa("mobile") == 1,
            "Renderer AA fallback is incorrect.");
        var ultra = GraphicsOptions.Preset(3);
        Require(ultra.EffectiveOcclusion("forward_plus") && !ultra.EffectiveOcclusion("mobile"),
            "Unsupported occlusion was enabled.");
        var invalid = (d with { RenderScale = float.NaN, Aa = 80, Sky = -3, FrameLimit = 23 }).Normalize();
        Require(invalid.RenderScale == .8f && invalid.Aa == 3 && invalid.Sky == 0 && invalid.FrameLimit == 0,
            "Malformed graphics settings were not normalized.");
        string path = $"user://graphics-regression-{Guid.NewGuid():N}.cfg";
        var custom = ultra with { RenderScale = .75f, WindowMode = 0, FrameLimit = 144, VSync = false, Fog = false };
        try
        {
            Require(GraphicsSettingsStore.Load(path) == d, "Missing settings did not return defaults.");
            Require(GraphicsSettingsStore.Save(custom, path) == Error.Ok, "Graphics settings could not be saved.");
            Require(GraphicsSettingsStore.Load(path) == custom && custom.PresetIndex == -1,
                "Custom graphics options failed to round-trip.");
            using var malformed = new ConfigFile();
            malformed.SetValue("graphics", "render_scale", "wrong type");
            malformed.SetValue("graphics", "aa", 900);
            Require(malformed.Save(path) == Error.Ok, "Could not create corrupt-value fixture.");
            var loaded = GraphicsSettingsStore.Load(path);
            Require(loaded.RenderScale == .8f && loaded.Aa == 3, "Wrong-typed persisted settings were not repaired.");
        }
        finally { if (FileAccess.FileExists(path)) DirAccess.RemoveAbsolute(path); }
    }

    private async Task CheckHeadlessWorldClock()
    {
        var world = GD.Load<PackedScene>("res://scenes/main.tscn").Instantiate<Node3D>();
        foreach (var child in world.GetChildren())
        {
            string name = child.Name.ToString();
            if (name is "WorldEnvironment" or "Sun" or "Weather") continue;
            world.RemoveChild(child);
            child.Free();
        }
        var weather = world.GetNode<WorldWeather>("Weather");
        var env = world.GetNode<WorldEnvironment>("WorldEnvironment").Environment;
        AddChild(world);
        try
        {
            weather.SetProcess(false);
            Require(env.Sky == null && !weather.HasRenderSky, "Headless world allocated a render-only sky.");
            double hour = weather.Hour;
            var startingWeather = weather.CurrentSample;
            weather._Process(60);
            Require(Math.Abs(weather.Hour - hour - 1.2) < .001, "Headless day/night clock stopped advancing.");
            for(int i=0;i<300;i++)weather._Process(1);
            Require(weather.CurrentSample!=startingWeather,"Headless weather stopped advancing its deterministic cycle");
            weather.SetWorldTime(12);
            weather.SetDayCycle(true, 5f);
            Require(Math.Abs(weather.Hour-12)<.001, "Manual time did not update the clock.");
            weather._Process(60);
            Require(Math.Abs(weather.Hour-12)<.001, "Frozen solar clock moved.");
            weather.SetDayCycle(false, 10f);
            weather._Process(2);
            Require(Math.Abs(weather.Hour-12.4)<.001, "Solar rate is not independent of real time.");
            weather.SetWorldTime(23.9);
            weather._Process(2);
            Require(Math.Abs(weather.Hour-.3)<.001, "Manual time/rate failed to wrap midnight.");
            Require(env.Sky is null&&weather.RadianceWrites==0,"Headless weather updates allocated render resources");
        }
        finally
        {
            world.QueueFree();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }

    private async Task CheckSettingsMenu()
    {
        var world = GD.Load<PackedScene>("res://scenes/main.tscn").Instantiate<Node3D>();
        var camera = world.GetNode<FreeCamera>("FreeCamera");
        camera.terrain = null;
        camera.debug_label = null;
        camera.start_in_player_mode = true;
        foreach (string name in new[] { "Terrain", "BlobWorkshop" })
        {
            var child = world.GetNode(name);
            world.RemoveChild(child);
            child.Free();
        }
        var viewport = new SubViewport { Size = new Vector2I(1280, 720), OwnWorld3D = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always };
        AddChild(viewport);
        viewport.AddChild(world);
        camera.SetPhysicsProcess(false);
        var menu = world.GetNode<GraphicsSettingsMenu>("SettingsMenu");
        var environment = world.GetNode<WorldEnvironment>("WorldEnvironment").Environment!;
        var sun = world.GetNode<DirectionalLight3D>("Sun");
        try
        {
            Require(!menu.IsOpen && menu.Applied.PresetIndex == 1, "Menu did not start hidden on Balanced.");
            Require(menu.GetChildCount() == 0, "Hidden settings allocated UI during startup.");
            if (RenderingServer.GetCurrentRenderingMethod() == "gl_compatibility")
                Require((int)viewport.Msaa3D == 0, "Balanced silently enabled expensive Compatibility multisampling.");
            camera._Input(new InputEventKey { PhysicalKeycode = Key.Tab, Pressed = true });
            Require(camera.InventoryOpen && !menu.IsOpen, "Tab did not open inventory independently.");
            camera._Input(new InputEventKey { PhysicalKeycode = Key.Escape, Pressed = true });
            Require(!camera.InventoryOpen && !menu.IsOpen, "ESC opened settings before dismissing inventory.");
            camera.ToggleFlight();
            Require(camera.Flying, "Fixture failed to enable flight.");
            Require(camera.GetNodeOrNull<FirstPersonHands>("FirstPersonHands") is not null,
                "Merged graphics settings removed first-person hands.");
            camera._Input(new InputEventKey { PhysicalKeycode = Key.Escape, Pressed = true });
            Require(menu.IsOpen && Input.MouseMode == Input.MouseModeEnum.Visible, "ESC did not open menu and release mouse.");
            var inventory = camera.GetNode<PlayerInventoryHud>("PlayerInventory");
            int selected = inventory.SelectedQuickSlot;
            camera._Input(new InputEventKey { PhysicalKeycode = Key.Tab, Pressed = true });
            camera._Input(new InputEventKey { PhysicalKeycode = Key.Key4, Pressed = true });
            Require(menu.IsOpen && !camera.InventoryOpen && inventory.SelectedQuickSlot == selected,
                "Settings leaked Tab or number shortcuts to inventory.");
            double originalSpeed = camera.move_speed;
            var position = camera.GlobalPosition;
            camera._UnhandledInput(new InputEventMouseButton { ButtonIndex = MouseButton.WheelUp, Pressed = true });
            camera._UnhandledInput(new InputEventKey { PhysicalKeycode = Key.F, Pressed = true });
            camera._PhysicsProcess(1);
            Require(camera.move_speed == originalSpeed && camera.Flying && camera.GlobalPosition == position,
                "Menu leaked input to the flight camera.");
            var time = (HSlider)menu.FindChild("WorldTime", true, false);
            var freeze = (CheckButton)menu.FindChild("FreezeWorldTime", true, false);
            var rate = (OptionButton)menu.FindChild("DayCycleSpeed", true, false);
            var weather = world.GetNode<WorldWeather>("Weather");
            time.Value = 12;
            Require(Math.Abs(weather.Hour-12)<.02, "Time slider did not seek immediately.");
            freeze.ButtonPressed = true;
            Require(weather.TimeFrozen, "Freeze control did not stop the solar clock.");
            rate.Select(4);
            rate.EmitSignal(OptionButton.SignalName.ItemSelected, 4L);
            Require(weather.DayCycleSpeed == 5f, "Rate selection did not reach the live clock.");
            freeze.ButtonPressed = false;
            Require(!weather.TimeFrozen, "Unfreeze control did not resume the clock.");
            var quality = (HSlider)menu.FindChild("GraphicsPreset", true, false);
            quality.Value = 0;
            Require(menu.Draft.PresetIndex == 0 && menu.Applied.PresetIndex == 1,
                "Preset did not stage changes before apply.");
            menu.ApplyDraft();
            Require(menu.Applied.PresetIndex == 0 && Mathf.IsEqualApprox(viewport.Scaling3DScale, .65f) &&
                Mathf.IsEqualApprox(sun.DirectionalShadowMaxDistance, 180f) && !environment.GlowEnabled,
                "Performance preset did not update render settings.");
            quality.Value = 2;
            var scale = (HSlider)menu.FindChild("RenderScale", true, false);
            scale.Value = 90;
            Require(menu.Draft.PresetIndex == -1, "Manual adjustment did not identify Custom settings.");
            menu.ApplyDraft();
            Require(environment.GlowEnabled && Mathf.IsEqualApprox(viewport.Scaling3DScale, .9f),
                "Custom render settings were not applied.");
            string renderer = RenderingServer.GetCurrentRenderingMethod();
            string directory = $"res://data/sky-validation/{renderer}";
            using var menuImage = await Capture(viewport, directory + "/GraphicsMenu.png");
            camera._Input(new InputEventKey { PhysicalKeycode = Key.Escape, Pressed = true });
            Require(!menu.IsOpen && Input.MouseMode == Input.MouseModeEnum.Captured, "ESC did not resume mouse capture.");
            camera._UnhandledInput(new InputEventMouseButton { ButtonIndex = MouseButton.WheelUp, Pressed = true });
            Require(camera.move_speed > originalSpeed, "Flight scroll did not resume after closing settings.");
        }
        finally
        {
            // Flush queued node deletion and physics-server synchronization
            // before the fixture exits. A real player's capsule was created.
            viewport.QueueFree();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            Input.MouseMode = Input.MouseModeEnum.Visible;
        }
    }

    private async Task CheckRenderedSky()
    {
        string renderer = RenderingServer.GetCurrentRenderingMethod();
        string? requested = System.Environment.GetEnvironmentVariable("PREDATOR_SKY_RENDERER");
        Require(DisplayServer.GetName() != "headless", "Sky render requires a graphics device.");
        Require(requested == null || requested == renderer, $"Renderer fallback: {requested} -> {renderer}.");
        GD.Print($"Sky renderer: {renderer}, {RenderingServer.GetVideoAdapterName()}");

        // Load the exact production scene and retain its real environment,
        // directional light and weather script, without starting the terrain.
        var packed = GD.Load<PackedScene>("res://scenes/main.tscn");
        Node3D SkyWorld()
        {
            var instance = packed.Instantiate<Node3D>();
            foreach (var child in instance.GetChildren())
            {
                string name = child.Name.ToString();
                if (name is "WorldEnvironment" or "Sun" or "Weather") continue;
                instance.RemoveChild(child);
                child.Free();
            }
            return instance;
        }
        var viewport = new SubViewport
        {
            Size = new Vector2I(480, 270),
            OwnWorld3D = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always
        };
        AddChild(viewport);
        // Exercise the two production ownership paths that led to the
        // paired GLES3 sky leaks in general and high-altitude CI. An unused
        // packed world must not allocate a native sky. A live world retired
        // before the renderer's first update must retain its native RID
        // until a real completed draw, then release the temporary reference.
        var barrier = GetTree().Root.GetNode<RuntimeShutdownBarrier>("RuntimeShutdownBarrier");
        Require(barrier.PendingSkyCount == 0, "Unexpected initial pending sky ownership.");
        for (int i = 0; i < 3; i++)
        {
            var detached = SkyWorld();
            Require(detached.GetNode<WorldEnvironment>("WorldEnvironment").Environment.Sky == null,
                "Detached scene still constructs an unused native sky.");
            detached.Free();
            var interrupted = SkyWorld();
            viewport.AddChild(interrupted);
            Require(interrupted.GetNode<WorldEnvironment>("WorldEnvironment").Environment.Sky != null,
                "Runtime weather did not install a sky.");
            if (renderer == "gl_compatibility")
                Require(barrier.PendingSkyCount == i+1, "Unflushed GLES3 sky lost its native hold.");
            interrupted.Free();
        }
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        Require(barrier.PendingSkyCount == 0, "Completed rendering retained cancelled sky initialization.");
        var world = SkyWorld();
        var weather = world.GetNode<WorldWeather>("Weather");
        weather.weather_seed = 23;
        weather.automatic_day_night = false;
        var environment = world.GetNode<WorldEnvironment>("WorldEnvironment").Environment;
        var sun = world.GetNode<DirectionalLight3D>("Sun");
        var camera = new Camera3D { Current = true, Fov = 75, RotationDegrees = new Vector3(48, 0, 0) };
        world.AddChild(camera);
        Require(environment.Sky == null, "Unentered production scene allocated a sky resource.");
        viewport.AddChild(world);
        weather.SetProcess(false);
        try
        {
            var renderSky = environment.Sky
                ?? throw new InvalidOperationException("Entering the graphical world did not initialize its sky.");
            var skyMaterial = renderSky.SkyMaterial as ShaderMaterial
                ?? throw new InvalidOperationException("Main scene does not use the atmospheric shader.");
            Require(weather.HasRenderSky, "World weather does not own an active graphical sky.");
            Require((int)renderSky.RadianceSize == 1 && (int)renderSky.ProcessMode == 2,
                "Sky radiance budget changed from 64px incremental.");
            Require(weather.RadianceWrites == 1, "Initial reflection was not published exactly once.");
            for (int i = 0; i < 120; i++) weather._Process(0.25);
            Require(weather.RadianceWrites == 1, "Steady cloud movement refreshed the material's reflection uniform.");
            var noise = skyMaterial.GetShaderParameter("cloud_noise").AsGodotObject() as Texture2D;
            Require(noise != null, "Cloud noise texture missing.");
            // NoiseTexture2D creates its small tile once, asynchronously.
            bool ready = false;
            for (int i = 0; i < 180; i++)
            {
                using var noiseImage = noise!.GetImage();
                if (noiseImage != null && !noiseImage.IsEmpty() && noiseImage.GetWidth() == 512)
                {
                    ready = true;
                    break;
                }
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }
            Require(ready, "Cloud noise texture did not become ready.");
            foreach (var (parameter,w,h) in new[] {
                ("atmosphere_transmittance",128,48), ("atmosphere_rayleigh",48,576),
                ("atmosphere_mie",48,576), ("cloud_volume_atlas",272,136),
                ("cloud_weather_map",256,256), ("cloud_jitter_map",64,64), ("moon_surface_map",256,256) })
            {
                var texture=skyMaterial.GetShaderParameter(parameter).AsGodotObject() as Texture2D;
                Require(texture != null && texture.GetWidth()==w && texture.GetHeight()==h,
                    "Missing or incorrectly imported sky data: "+parameter);
            }
            var densityVolume=skyMaterial.GetShaderParameter("cloud_volume_filtered").AsGodotObject() as Texture3D;
            Require(densityVolume is not null && densityVolume.GetWidth()==32 && densityVolume.GetHeight()==32 &&
                densityVolume.GetDepth()==32 && densityVolume.HasMipmaps(),
                "Cloud renderer does not own its filtered 3D density field.");
            // Validate the actual native upload, including Z slices at every
            // mip. Godot's RD and GLES3 backends both require the complete
            // mip slice array; setting the flag alone does not generate it.
            var uploadedSlices=densityVolume!.GetData();
            try
            {
                Require(uploadedSlices.Count==63,"The cloud GPU upload omitted 3D mip slices.");
                int sliceIndex=0;
                for(int extent=32;extent>=1;extent/=2)
                for(int z=0;z<extent;z++)
                {
                    var slice=uploadedSlices[sliceIndex++];
                    Require(slice.GetWidth()==extent && slice.GetHeight()==extent && !slice.IsEmpty(),
                        "Cloud GPU mip dimensions do not match their density footprint.");
                }
                var coarse=uploadedSlices[62].GetPixel(0,0);
                Require(coarse.R>.60f && coarse.R<.76f && coarse.G>.43f && coarse.G<.58f,
                    "Cloud GPU mip chain lost the mean density field.");
            }
            finally { foreach(var slice in uploadedSlices) slice.Dispose(); }
            RenderingServer.GlobalShaderParameterSet("predator_sky_quality",1f);

            string directory = $"res://data/sky-validation/{renderer}";
            Require(DirAccess.MakeDirRecursiveAbsolute(directory) == Error.Ok, "Could not create sky evidence directory.");
            weather.Preview(SkyWeather.ClearBlue);
            float clearSun = sun.LightEnergy;
            using var clear = await Capture(viewport, directory + "/ClearBlue.png");
            var clearStats = Measure(clear);
            RequireVisual(clearStats.Blue - clearStats.Red > 0.08, "Clear sky is not blue or was not drawn.");
            RequireVisual(clearStats.WhiteFraction < 0.02, "Clear sky washed out to white.");

            foreach (var kind in Enum.GetValues<SkyWeather>())
            {
                if (kind == SkyWeather.ClearBlue) continue;
                weather.Preview(kind);
                int writes = weather.RadianceWrites;
                weather.Preview(kind);
                Require(weather.RadianceWrites == writes, "An unchanged preset invalidated radiance.");
                using var image = await Capture(viewport, directory + "/" + kind + ".png");
                var stats = Measure(image);
                double difference = Difference(clear, image);
                GD.Print($"Sky {kind}: mean RGB {stats.Red:F3} {stats.Green:F3} {stats.Blue:F3}, difference {difference:F3}");
                RequireVisual(stats.WhiteFraction < 0.02, $"{kind} washed out to white.");
                if (kind is SkyWeather.PartlyCloudy or SkyWeather.Cloudy or SkyWeather.Overcast)
                    RequireVisual(difference > 0.015, $"{kind} looks identical to clear sky.");
                if (kind == SkyWeather.Overcast)
                {
                    RequireVisual(stats.Blue - stats.Red < clearStats.Blue - clearStats.Red, "Overcast is not less saturated than clear sky.");
                    Require(sun.LightEnergy < clearSun * 0.5f, "Overcast did not dim terrain sunlight.");
                }
            }

            // Check the disk is in the same direction that illuminates terrain.
            weather.Preview(SkyWeather.ClearBlue);
            camera.Fov = 35;
            camera.LookAt(camera.GlobalPosition + sun.GlobalTransform.Basis.Z, Vector3.Up);
            using var solar = await Capture(viewport, directory + "/Sun.png");
            int cx = solar.GetWidth() / 2, cy = solar.GetHeight() / 2;
            var center = solar.GetPixel(cx, cy);
            var nearby = solar.GetPixel(cx + 24, cy);
            var extendedDisk = solar.GetPixel(cx + 4, cy);
            RequireVisual(center.R + center.G + center.B > nearby.R + nearby.G + nearby.B + 0.12f,
                "The solar disk is missing or points away from the directional light.");
            RequireVisual(extendedDisk.R + extendedDisk.G + extendedDisk.B > nearby.R + nearby.G + nearby.B + 0.12f,
                "The solar disk shrank back to a pinprick.");

            // The clear disk must stay visible, but the same angular core
            // must disappear in an actually opaque cloud (not just globally
            // dimmed sun light). Use the native sky alpha and a core A/B.
            weather.Preview(SkyWeather.Overcast);
            // Rank actual integrated cloud-density paths, not a fixed camera
            // coordinate whose solar ray may pass through a hole. Verify the
            // selected candidate with rendered opacity on each backend.
            var solarField=weather.OpticalField ?? throw new InvalidOperationException("CPU cloud field missing.");
            var solarSample=SkyWeatherSample.Preset(SkyWeather.Overcast);
            Vector3 coveredDirection=sun.GlobalTransform.Basis.Z.Normalized();
            var candidates=new List<(Vector3 Position,float Depth)>();
            for(int z=-8;z<=8;z++)for(int x=-8;x<=8;x++)
            {
                var pos=new Vector3(x*750,32,z*750);
                float optical=0;
                for(int k=0;k<64;k++)
                {
                    float distance=(k+.5f)*150f;
                    optical+=solarField.DensityAt(pos+coveredDirection*distance,weather.WindOffset,solarSample)*.675f;
                }
                candidates.Add((pos,optical));
            }
            candidates.Sort((a,b)=>b.Depth.CompareTo(a.Depth));
            skyMaterial.SetShaderParameter("sky_debug_cloud_alpha",true);
            float bestOpacity=-1;Vector3 bestPosition=candidates[0].Position;
            for(int i=0;i<Math.Min(12,candidates.Count);i++)
            {
                camera.Position=candidates[i].Position;
                weather.PublishView();
                camera.LookAt(camera.GlobalPosition+coveredDirection,Vector3.Up);
                using var candidate=await Capture(viewport,directory+$"/CoveredSunCandidate-{i:00}.png");
                int ax=candidate.GetWidth()/2,ay=candidate.GetHeight()/2;
                float opacity=1f;
                for(int y=-3;y<=3;y++)for(int x=-3;x<=3;x++)
                    opacity=Math.Min(opacity,candidate.GetPixel(ax+x,ay+y).R);
                if(opacity>bestOpacity){bestOpacity=opacity;bestPosition=camera.Position;}
                if(opacity>.82f)break;
            }
            camera.Position=bestPosition;
            weather.PublishView();
            camera.LookAt(camera.GlobalPosition+coveredDirection,Vector3.Up);
            using(var alpha=await Capture(viewport,directory+"/CoveredSun-OpticalAlpha.png"))
            {
                GD.Print($"Covered solar minimum center opacity: {bestOpacity:F4}");
                RequireVisual(bestOpacity>.78f,"Solar occlusion fixture did not encounter a dense cloud.");
            }
            skyMaterial.SetShaderParameter("sky_debug_cloud_alpha",false);
            using var coveredSun=await Capture(viewport,directory+"/CoveredSun.png");
            skyMaterial.SetShaderParameter("sky_direct_sun",false);
            using var coveredNoCore=await Capture(viewport,directory+"/CoveredSun-NoCore.png");
            skyMaterial.SetShaderParameter("sky_direct_sun",true);
            float coreDelta=0;
            for(int y=cy-4;y<=cy+4;y++)for(int x=cx-4;x<=cx+4;x++)
            {
                Color a=coveredSun.GetPixel(x,y),b=coveredNoCore.GetPixel(x,y);
                coreDelta=Math.Max(coreDelta,Math.Max(Math.Abs(a.R-b.R),Math.Max(Math.Abs(a.G-b.G),Math.Abs(a.B-b.B))));
            }
            RequireVisual(coreDelta<.025f,"The direct HDR solar core leaked through an opaque cloud.");
            camera.Position=new Vector3(18,38,86);
            weather.PublishView();

            // Capture the real cloud model at the approved reference framing,
            // then disable only atmospheric shafts to measure their contribution.
            weather.Preview(SkyWeather.PartlyCloudy);
            viewport.Size = new Vector2I(960, 540);
            camera.Fov = 75;
            Vector3 solarDirection = sun.GlobalTransform.Basis.Z.Normalized();
            Vector3 horizonDirection = new Vector3(solarDirection.X, 0, solarDirection.Z).Normalized();
            camera.LookAt(camera.GlobalPosition + solarDirection.Lerp(horizonDirection, .40f).Normalized(), Vector3.Up);
            skyMaterial.SetShaderParameter("sky_cloud_shafts", true);
            using var shafts = await Capture(viewport, directory + "/ReferenceDaylight.png");
            skyMaterial.SetShaderParameter("sky_cloud_shafts", false);
            using var noShafts = await Capture(viewport, directory + "/ReferenceWithoutShafts.png");
            double shaftDifference = Difference(shafts, noShafts);
            GD.Print($"Cloud-shadow scattering difference: {shaftDifference:F4}");
            RequireVisual(shaftDifference > 0.001, "Cloud-shadow scattering has no measurable rendered effect.");
            skyMaterial.SetShaderParameter("sky_cloud_shafts", true);

            // Confirm real local solar occlusion, independently of the sky
            // image. Both clear gaps and cloudy columns must exist nearby.
            var opticalField=weather.OpticalField ?? throw new InvalidOperationException("CPU cloud field missing.");
            var partial=SkyWeatherSample.Preset(SkyWeather.PartlyCloudy);
            float minTransmission=1f,maxTransmission=0f;
            for(int z=-8;z<=8;z++)for(int x=-8;x<=8;x++)
            {
                float v=opticalField.ProjectedTransmission(new Vector3(x*250,32,z*250),
                    solarDirection,weather.WindOffset,partial);
                minTransmission=Math.Min(minTransmission,v);
                maxTransmission=Math.Max(maxTransmission,v);
            }
            GD.Print($"Reference cloud shadow transmission range: {minTransmission:F3}..{maxTransmission:F3}");
            RequireVisual(maxTransmission-minTransmission>.25f,
                "Partly cloudy weather lacks nearby illuminated/shadowed regions.");
            camera.Position=new Vector3(1254,32,828);
            weather.PublishView();
            using var groundShafts=await Capture(viewport,directory+"/GroundReferenceShafts.png");
            skyMaterial.SetShaderParameter("sky_cloud_shafts",false);
            using var groundNoShafts=await Capture(viewport,directory+"/GroundReferenceNoShafts.png");
            double groundDifference=Difference(groundShafts,groundNoShafts);
            GD.Print($"Ground reference cloud-shadow scattering difference: {groundDifference:F4}");
            RequireVisual(groundDifference>.001,"Ground reference cloud shafts have no measurable effect.");
            skyMaterial.SetShaderParameter("sky_cloud_shafts",true);

            // Native Mobile's two-bit alpha buffer used to quantize cloud
            // boundaries into four opaque contour levels. Compare the
            // actual packed low-res alpha to the same full-res ray budget.
            if(renderer=="mobile")
            {
                skyMaterial.SetShaderParameter("sky_debug_cloud_alpha",true);
                using var packedAlpha=await Capture(viewport,directory+"/MobileCloudAlphaPacked.png");
                skyMaterial.SetShaderParameter("sky_debug_full_cloud_resolution",true);
                using var directAlpha=await Capture(viewport,directory+"/MobileCloudAlphaDirect.png");
                skyMaterial.SetShaderParameter("sky_debug_full_cloud_resolution",false);
                skyMaterial.SetShaderParameter("sky_debug_cloud_alpha",false);
                double opacityDifference=Difference(packedAlpha,directAlpha);
                GD.Print($"Mobile cloud opacity reconstruction difference: {opacityDifference:F5}");
                RequireVisual(opacityDifference<.035,"Mobile reduced-resolution cloud opacity has visible quantization or reconstruction errors.");
            }
            // Ground-level, nearly zenith view: the old single-column
            // approximation was especially visible as flat plastic sheets.
            camera.Position=new Vector3(-27,19,39);
            weather.PublishView();
            camera.LookAt(camera.GlobalPosition+new Vector3(.15f,.96f,.24f),Vector3.Up);
            weather.Preview(SkyWeather.Cloudy);
            using var zenithCloud=await Capture(viewport,directory+"/GroundZenith-Cloudy.png");
            weather.Preview(SkyWeather.ClearBlue);
            using var zenithClear=await Capture(viewport,directory+"/GroundZenith-Clear.png");
            RequireVisual(Difference(zenithCloud,zenithClear)>.012,"Ground zenith clouds vanished.");
            // Exact reported viewing altitude and low-angle framing, plus
            // ground and above-cloud views. The previous tests missed this.
            camera.Position=new Vector3(1254,498,828);
            camera.LookAt(camera.GlobalPosition+solarDirection.Lerp(horizonDirection,.70f).Normalized(),Vector3.Up);
            weather.PublishView();
            foreach(var kind in new[]{SkyWeather.Sunny,SkyWeather.PartlyCloudy,SkyWeather.Cloudy})
            {
                weather.Preview(kind);
                using var frame=await Capture(viewport,directory+"/FlightHorizon-"+kind+".png");
                skyMaterial.SetShaderParameter("sky_cloud_shafts",false);
                using var noRays=await Capture(viewport,directory+"/FlightHorizonNoShafts-"+kind+".png");
                skyMaterial.SetShaderParameter("sky_cloud_shafts",true);
                var metrics=HorizonArtifacts(camera,frame,noRays);
                GD.Print($"Flight horizon {kind}: samples {metrics.Count}, curtain {metrics.Curtain:F5}, stripe y {metrics.Vertical:F5}, x {metrics.Horizontal:F5}");
                Require(metrics.Count>100,"Flight horizon fixture missed the near-horizontal sky.");
                RequireVisual(metrics.Curtain<.002,"Cloud shafts returned as a horizon curtain.");
                RequireVisual(metrics.Vertical<.018 || metrics.Vertical<metrics.Horizontal*3.8,
                    "High-frequency horizontal cloud striping returned.");
            }
            camera.LookAt(camera.GlobalPosition+new Vector3(-horizonDirection.X,.31f,-horizonDirection.Z),Vector3.Up);
            using(var away=await Capture(viewport,directory+"/FlightHorizonAway.png"))
            {
                var metrics=HorizonArtifacts(camera,away,away);
                GD.Print($"Flight horizon away: samples {metrics.Count}, stripe y {metrics.Vertical:F5}, x {metrics.Horizontal:F5}");
                RequireVisual(metrics.Count>100 && (metrics.Vertical<.018 || metrics.Vertical<metrics.Horizontal*3.8),
                    "Cloud striping is visible away from the sun.");
            }
            if(renderer=="gl_compatibility")
            {
                weather.Preview(SkyWeather.Sunny);
                camera.LookAt(camera.GlobalPosition+solarDirection.Lerp(horizonDirection,.70f).Normalized(),Vector3.Up);
                foreach(int quality in new[]{0,2,3})
                {
                    RenderingServer.GlobalShaderParameterSet("predator_sky_quality",(float)quality);
                    using var tier=await Capture(viewport,directory+"/FlightHorizonQuality-"+quality+".png");
                    var metrics=HorizonArtifacts(camera,tier,tier);
                    GD.Print($"Compatibility flight quality {quality}: stripe y {metrics.Vertical:F5}, x {metrics.Horizontal:F5}");
                    RequireVisual(metrics.Count>100 && (metrics.Vertical<.018 || metrics.Vertical<metrics.Horizontal*3.8),
                        "Cloud striping is visible in Compatibility quality "+quality);
                }
                RenderingServer.GlobalShaderParameterSet("predator_sky_quality",1f);
            }
            // Keep low-angle, wide-FOV coverage, and also match the report's
            // default 75-degree FOV / approximately 36-degree upward pitch.
            // Its sliced lobes were well above the horizon. Distant cloud
            // rows naturally foreshorten, so y/x curvature is diagnostic;
            // repeated mid-sky slices are checked with a calibrated metric.
            camera.Position=new Vector3(18,38,86);
            camera.Fov=95;
            weather.PublishView();
            weather.Preview(SkyWeather.PartlyCloudy);
            foreach(var (yaw,pitch) in new[]{(0f,.22f),(90f,.22f),(180f,.22f),(270f,.22f)})
            {
                float angle=Mathf.DegToRad(yaw);
                camera.LookAt(camera.GlobalPosition+new Vector3(MathF.Sin(angle),pitch,-MathF.Cos(angle)),Vector3.Up);
                using var edge=await Capture(viewport,directory+$"/ReportedCloudEdges-{yaw:F0}.png");
                var metrics=HorizonArtifacts(camera,edge,edge);
                GD.Print($"Reported ground direction {yaw:F0}: samples {metrics.Count}, "+
                    $"stripe y {metrics.Vertical:F5}, x {metrics.Horizontal:F5}, "+
                    $"ratio {metrics.Vertical/Math.Max(metrics.Horizontal,0.000001):F3}");
                Require(metrics.Count>100,"Reported ground fixture missed the low sky.");
                CheckCloudBanding(camera,edge,"wide ground direction "+yaw);
                if(yaw==0)await MeasureRenderCost(viewport,directory,"ReportedCloudEdges");
            }
            camera.Fov=75;
            foreach(float yaw in new[]{0f,90f,180f,270f})
            {
                float angle=Mathf.DegToRad(yaw),pitch=Mathf.DegToRad(36);
                camera.LookAt(camera.GlobalPosition+new Vector3(MathF.Sin(angle)*MathF.Cos(pitch),
                    MathF.Sin(pitch),-MathF.Cos(angle)*MathF.Cos(pitch)),Vector3.Up);
                using var upward=await Capture(viewport,directory+$"/ReportedUpwardCloudEdges-{yaw:F0}.png");
                CheckCloudBanding(camera,upward,"reported upward direction "+yaw);
            }
            viewport.Size=new Vector2I(640,360);
            foreach(var (height,pitch) in new[]{(32f,.5f),(1700f,.25f),(5200f,-.42f)})
            {
                camera.Position=new Vector3(1254,height,828);
                camera.LookAt(camera.GlobalPosition+new Vector3(horizonDirection.X,pitch,horizonDirection.Z),Vector3.Up);
                weather.PublishView();
                weather.Preview(SkyWeather.ClearBlue);
                using var open=await Capture(viewport,directory+$"/Altitude-{height:F0}-Clear.png");
                weather.Preview(SkyWeather.Overcast);
                using var thick=await Capture(viewport,directory+$"/Altitude-{height:F0}-Cloud.png");
                RequireVisual(Difference(open,thick)>.012,"Cloud volume vanished at altitude "+height);
                if(height>1000)CheckCloudBanding(camera,thick,"flight altitude "+height,true);
            }
            // Exact reported flight location: an opaque world surface must
            // receive foreground clouds, unlike the old sky-only rendering.
            camera.Position=new Vector3(-472,2809,-221);
            camera.LookAt(camera.GlobalPosition+new Vector3(.18f,-.95f,.24f),Vector3.Up);
            viewport.Size=new Vector2I(480,270);
            weather.Preview(SkyWeather.Overcast);
            Require(weather.DepthCloudsVisible,"Flight did not enable depth-aware cloud rendering.");
            using(var groundMesh=new PlaneMesh{Size=new Vector2(18000,18000)})
            using(var groundMaterial=new StandardMaterial3D{AlbedoColor=new Color(.09f,.16f,.19f),ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded})
            {
                var ground=new MeshInstance3D{Mesh=groundMesh,MaterialOverride=groundMaterial,Position=new Vector3(-472,0,-221)};
                world.AddChild(ground);
                try
                {
                    weather.SetDepthCloudsVisible(false);
                    using var bare=await Capture(viewport,directory+"/AboveCloudTerrain-Bare.png");
                    weather.SetDepthCloudsVisible(true);
                    using var covered=await Capture(viewport,directory+"/AboveCloudTerrain.png");
                    RequireVisual(Difference(bare,covered)>.015,"Clouds did not composite in front of opaque terrain.");
                    await MeasureRenderCost(viewport,directory,"AboveCloudTerrain");
                    ground.Position=new Vector3(-472,2801,-221);
                    weather.SetDepthCloudsVisible(false);
                    using var nearBare=await Capture(viewport,directory+"/CloudNearOccluder-Bare.png");
                    weather.SetDepthCloudsVisible(true);
                    using var nearCloud=await Capture(viewport,directory+"/CloudNearOccluder.png");
                    RequireVisual(Difference(nearBare,nearCloud)<.015,"Cloud layer obscures geometry closer than the cloud volume.");
                }
                finally { ground.QueueFree(); }
            }
            // Find a dense point in the actual baked volume, then exercise
            // the world fog on entering and leaving it.
            var field=weather.OpticalField ?? throw new InvalidOperationException("CPU cloud field missing.");
            var overcast=SkyWeatherSample.Preset(SkyWeather.Overcast);
            Vector3 densePoint=Vector3.Zero;
            float denseValue=0;
            for(int z=0;z<20;z++)for(int x=0;x<20;x++)
            {
                var point=new Vector3(x*1700,1700,z*1700);
                float d=field.DensityAt(point,weather.WindOffset,overcast);
                if(d>denseValue){denseValue=d;densePoint=point;}
            }
            RequireVisual(denseValue>.20f,"No dense interior exists in the baked overcast volume.");
            camera.Position=densePoint;
            weather.Preview(SkyWeather.Overcast);
            RequireVisual(weather.CloudImmersion>.25f && environment.FogDensity>.00035f,
                "Entering real cloud density did not increase local world fog.");
            camera.Position=new Vector3(1254,32,828);
            camera.LookAt(camera.GlobalPosition+solarDirection.Lerp(horizonDirection,.4f).Normalized(),Vector3.Up);
            weather.PublishView();
            weather.Preview(SkyWeather.PartlyCloudy);
            RequireVisual(weather.CloudImmersion==0 && environment.FogDensity<.0002f,
                "Leaving the cloud did not restore ordinary atmospheric fog.");
            RenderingServer.GlobalShaderParameterSet("predator_sky_drift",new Vector2(.99999f,.99999f));
            using var beforeWrap=await Capture(viewport,directory+"/WindBeforeWrap.png");
            RenderingServer.GlobalShaderParameterSet("predator_sky_drift",new Vector2(.00001f,.00001f));
            using var afterWrap=await Capture(viewport,directory+"/WindAfterWrap.png");
            RequireVisual(Difference(beforeWrap,afterWrap)<.006,"Cloud wind wraps with a visible discontinuity.");
            RenderingServer.GlobalShaderParameterSet("predator_sky_drift",new Vector2(.03f,.012f));
            using var advected=await Capture(viewport,directory+"/WindAdvected.png");
            RequireVisual(Difference(afterWrap,advected)>.004,"Cloud weather does not advect through world space.");
            foreach(int quality in new[]{0,1,2,3})
            {
                RenderingServer.GlobalShaderParameterSet("predator_sky_quality",(float)quality);
                using var profile=await Capture(viewport,directory+"/SkyQuality-"+quality+".png");
                RequireVisual(Measure(profile).WhiteFraction<.02,"Quality profile washed out the cloud radiance.");
            }
            RenderingServer.GlobalShaderParameterSet("predator_sky_quality",1f);
            RenderingServer.GlobalShaderParameterSet("predator_sky_drift",Vector2.Zero);
            camera.Position=Vector3.Zero;
            weather.PublishView();
            viewport.Size = new Vector2I(480, 270);
            weather.Preview(SkyWeather.ClearBlue);
            weather.PreviewTime(0);
            Require(sun.LightEnergy < clearSun * .15f && sun.GlobalTransform.Basis.Z.Y > 0,
                "Midnight did not replace sunlight with weak overhead moonlight.");
            camera.Fov = 75;
            camera.RotationDegrees = new Vector3(48, 0, 0);
            using var night = await Capture(viewport, directory + "/Midnight.png");
            var nightStats = Measure(night);
            GD.Print($"Sky Midnight: mean RGB {nightStats.Red:F4} {nightStats.Green:F4} {nightStats.Blue:F4}");
            RequireVisual(nightStats.Red + nightStats.Green + nightStats.Blue <
                (clearStats.Red + clearStats.Green + clearStats.Blue) * .72,
                "Night sky is not substantially darker than daytime.");
            RequireVisual(nightStats.Blue > .015 && nightStats.Blue - nightStats.Red > .005,
                "Night sky is crushed to black or has no cool atmospheric tint.");
            weather.Preview(SkyWeather.PartlyCloudy);
            camera.Position=new Vector3(-9837,8,6328);
            weather.PublishView();
            camera.LookAt(camera.GlobalPosition+new Vector3(.70f,.35f,-.71f),Vector3.Up);
            viewport.Size=new Vector2I(960,540);
            using(var nativeNight=await Capture(viewport,directory+"/ReportedNightClouds.png"))
            {
                await MeasureRenderCost(viewport,directory,"ReportedNightClouds");
                skyMaterial.SetShaderParameter("sky_debug_full_cloud_resolution",true);
                using var directNight=await Capture(viewport,directory+"/ReportedNightCloudsDirect.png");
                skyMaterial.SetShaderParameter("sky_debug_full_cloud_resolution",false);
                double nightError=Difference(nativeNight,directNight);
                GD.Print($"Night cloud native/full-resolution error: {nightError:F5}");
                RequireVisual(nightError<.014,
                    "Night cloud luminance/chroma loses precision in the native subpass.");
            }
            viewport.Size=new Vector2I(480,270);
            weather.Preview(SkyWeather.ClearBlue);
            camera.Position=Vector3.Zero;
            weather.PublishView();
            camera.Fov = 35;
            camera.LookAt(camera.GlobalPosition + sun.GlobalTransform.Basis.Z, Vector3.Up);
            using var lunar = await Capture(viewport, directory + "/Moon.png");
            var moonCenter = lunar.GetPixel(lunar.GetWidth()/2, lunar.GetHeight()/2);
            var moonNearby = lunar.GetPixel(lunar.GetWidth()/2 + 24, lunar.GetHeight()/2);
            RequireVisual(moonCenter.R + moonCenter.G + moonCenter.B >
                moonNearby.R + moonNearby.G + moonNearby.B + .12f,
                "The moon disk is missing or not aligned with moonlight.");
            camera.Fov=8;
            using var lunarDetail=await Capture(viewport,directory+"/MoonSurface.png");
            double minimumMoon=10,maximumMoon=0;
            int lx=lunarDetail.GetWidth()/2,ly=lunarDetail.GetHeight()/2;
            for(int yy=-8;yy<=8;yy++)for(int xx=-8;xx<=8;xx++)
            {
                var pixel=lunarDetail.GetPixel(lx+xx,ly+yy);
                double l=(pixel.R+pixel.G+pixel.B)/3;
                minimumMoon=Math.Min(minimumMoon,l);
                maximumMoon=Math.Max(maximumMoon,l);
            }
            RequireVisual(maximumMoon-minimumMoon>.035,"Lunar surface lost its visible relief/contrast.");
            weather.PreviewTime(18.4);
            camera.Fov=20;
            camera.LookAt(camera.GlobalPosition+sun.GlobalTransform.Basis.Z,Vector3.Up);
            using(var risingMoon=await Capture(viewport,directory+"/RisingMoonSilver.png"))
            {
                var rising=risingMoon.GetPixel(risingMoon.GetWidth()/2,risingMoon.GetHeight()/2);
                RequireVisual(rising.R<rising.B*1.22f+.015f,
                    "The rising moon is tinted like the orange solar disc.");
            }
            weather.PreviewTime(0);
            weather.PreviewLunarAge(29.53/4);
            weather.PreviewTime(3);
            camera.LookAt(camera.GlobalPosition+sun.GlobalTransform.Basis.Z,Vector3.Up);
            using var halfMoon=await Capture(viewport,directory+"/MoonQuarter.png");
            weather.PreviewLunarAge(0);
            weather.PreviewTime(6);
            camera.Fov = 75;
            camera.LookAt(camera.GlobalPosition + new Vector3(1, .12f, 0), Vector3.Up);
            using var dawn = await Capture(viewport, directory + "/Dawn.png");
            weather.PreviewTime(18);
            camera.LookAt(camera.GlobalPosition + new Vector3(-1, .12f, 0), Vector3.Up);
            using var dusk = await Capture(viewport, directory + "/Dusk.png");
            RequireVisual(Difference(night, dawn) > .03 && Difference(night, dusk) > .03, "Twilight did not change the sky.");
            weather.PreviewTime(14);
            Require(sun.LightEnergy > clearSun * .9f, "Daylight did not return after midnight.");
            weather.automatic_day_night = true;
            int previousWrites = weather.RadianceWrites;
            for (int i = 0; i < 40; i++) weather._Process(.25);
            Require(weather.RadianceWrites == previousWrites, "Solar motion rebuilt radiance before its budget interval.");
        }
        finally
        {
            viewport.QueueFree();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }

    private async Task MeasureRenderCost(SubViewport viewport,string directory,string label)
    {
        var rid=viewport.GetViewportRid();
        RenderingServer.ViewportSetMeasureRenderTime(rid,true);
        double[] cpu=new double[6],gpu=new double[6];
        try
        {
            // Native timestamp results are delayed by several frames. Three
            // frames still returned zeros or the previous shader's timings
            // on GLES3; drain that queue before collecting the six samples.
            for(int i=0;i<8;i++)
            {
                await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            }
            for(int i=0;i<cpu.Length;i++)
            {
                await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                cpu[i]=RenderingServer.ViewportGetMeasuredRenderTimeCpu(rid);
                gpu[i]=RenderingServer.ViewportGetMeasuredRenderTimeGpu(rid);
            }
        }
        finally { RenderingServer.ViewportSetMeasureRenderTime(rid,false); }
        var sortedCpu=(double[])cpu.Clone();var sortedGpu=(double[])gpu.Clone();
        Array.Sort(sortedCpu);Array.Sort(sortedGpu);
        double cpuMedian=(sortedCpu[2]+sortedCpu[3])*.5,gpuMedian=(sortedGpu[2]+sortedGpu[3])*.5;
        GD.Print($"Sky render cost {label} ({viewport.Size.X}x{viewport.Size.Y}, six frames): "+
            $"CPU median/max {cpuMedian:F3}/{sortedCpu[^1]:F3} ms; GPU median/max {gpuMedian:F3}/{sortedGpu[^1]:F3} ms.");
        var evidence=new
        {
            view=label,renderer=RenderingServer.GetCurrentRenderingMethod(),adapter=RenderingServer.GetVideoAdapterName(),
            width=viewport.Size.X,height=viewport.Size.Y,sky_quality=1,sample_frames=6,
            cpu_ms=cpu,gpu_ms=gpu,cpu_median_ms=cpuMedian,cpu_max_ms=sortedCpu[^1],
            gpu_median_ms=gpuMedian,gpu_max_ms=sortedGpu[^1],
            cpu_timestamp_available=sortedCpu[^1]>0,gpu_timestamp_available=sortedGpu[^1]>0,
            scope="Isolated production sky viewport; software CI measurements are not a hardware FPS guarantee."
        };
        await System.IO.File.WriteAllTextAsync(ProjectSettings.GlobalizePath(directory+"/Timing-"+label+".json"),
            System.Text.Json.JsonSerializer.Serialize(evidence,new System.Text.Json.JsonSerializerOptions{WriteIndented=true}));
    }

    private async Task<Image> Capture(SubViewport viewport, string path)
    {
        for (int i = 0; i < 4; i++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        }
        var image = viewport.GetTexture().GetImage();
        Require(image != null && !image.IsEmpty() && image.GetWidth() == viewport.Size.X,
            "Sky frame was not rendered.");
        Require(image!.SavePng(path) == Error.Ok, "Could not save sky render evidence.");
        return image;
    }

    private static (double Red, double Green, double Blue, double WhiteFraction) Measure(Image image)
    {
        double red = 0, green = 0, blue = 0;
        int count = 0, white = 0;
        for (int y = 0; y < image.GetHeight(); y += 4)
        for (int x = 0; x < image.GetWidth(); x += 4)
        {
            var c = image.GetPixel(x, y);
            red += c.R;
            green += c.G;
            blue += c.B;
            if (c.R > .94f && c.G > .94f && c.B > .94f) white++;
            count++;
        }
        return (red / count, green / count, blue / count, (double)white / count);
    }

    private static (int Count,double Curtain,double Vertical,double Horizontal)
        HorizonArtifacts(Camera3D camera,Image with,Image without)
    {
        int count=0,stripes=0;
        double curtain=0,vertical=0,horizontal=0;
        static double Luma(Color c)=>.2126*c.R+.7152*c.G+.0722*c.B;
        for(int y=4;y<with.GetHeight()-4;y+=3)
        for(int x=4;x<with.GetWidth()-4;x+=3)
        {
            float elevation=camera.ProjectRayNormal(new Vector2(x,y)).Y;
            double c=Luma(with.GetPixel(x,y));
            if(elevation>.025f && elevation<.11f){curtain+=Math.Abs(c-Luma(without.GetPixel(x,y)));count++;}
            if(elevation<.065f || elevation>.32f)continue;
            vertical+=Math.Abs(Luma(with.GetPixel(x,y-2))-2*c+Luma(with.GetPixel(x,y+2)));
            horizontal+=Math.Abs(Luma(with.GetPixel(x-2,y))-2*c+Luma(with.GetPixel(x+2,y)));
            stripes++;
        }
        return(count,curtain/Math.Max(count,1),vertical/Math.Max(stripes,1),horizontal/Math.Max(stripes,1));
    }

    private void CheckCloudBanding(Camera3D camera,Image image,string label,bool flight=false)
    {
        const int width=480;
        int height=(int)Math.Round((double)image.GetHeight()*width/image.GetWidth());
        using var reduced=(Image)image.Duplicate();
        reduced.Resize(width,height,Image.Interpolation.Lanczos);
        var luminance=new double[width*height];
        for(int y=0;y<height;y++)for(int x=0;x<width;x++)
        {
            var pixel=reduced.GetPixel(x,y);
            luminance[y*width+x]=.2126*pixel.R+.7152*pixel.G+.0722*pixel.B;
        }
        float scale=(float)image.GetWidth()/width;
        var metrics=SkyBandingMetrics.Measure(luminance,width,height,(x,y)=>
        {
            float elevation=camera.ProjectRayNormal(new Vector2(x*scale,y*scale)).Y;
            return flight?Math.Abs(elevation)>.08f&&Math.Abs(elevation)<.85f:elevation>.25f&&elevation<.85f;
        });
        GD.Print($"Cloud slice coherence {label}: {metrics.Coherence:F5}, "+
            $"candidates {metrics.Candidates}, examined tiles {metrics.Tiles}");
        Require(metrics.Tiles>10,"Cloud slice fixture missed the reported mid-sky view: "+label);
        RequireVisual(metrics.Coherence<SkyBandingMetrics.MaximumCoherence,
            "Coherent repeated cloud slices returned in "+label);

        int nativeWidth=image.GetWidth(),nativeHeight=image.GetHeight();
        var nativeLuminance=new double[nativeWidth*nativeHeight];
        for(int y=0;y<nativeHeight;y++)for(int x=0;x<nativeWidth;x++)
        {
            var pixel=image.GetPixel(x,y);
            nativeLuminance[y*nativeWidth+x]=.2126*pixel.R+.7152*pixel.G+.0722*pixel.B;
        }
        var fine=SkyBandingMetrics.MeasureFine(nativeLuminance,nativeWidth,nativeHeight,(x,y)=>
        {
            float elevation=camera.ProjectRayNormal(new Vector2(x,y)).Y;
            return flight?Math.Abs(elevation)>.08f&&Math.Abs(elevation)<.85f:elevation>.10f&&elevation<.85f;
        });
        GD.Print($"Fine cloud ridge coherence {label}: {fine.Coherence:F5}, "+
            $"candidates {fine.Candidates}, examined tiles {fine.Tiles}");
        Require(fine.Tiles>10,"Fine cloud ridge fixture missed the cloud view: "+label);
        RequireVisual(fine.Coherence<SkyBandingMetrics.MaximumFineCoherence,
            "Fine repeated cloud integration ridges returned in "+label);
    }

    private static double Difference(Image a, Image b)
    {
        double sum = 0;
        int count = 0;
        for (int y = 0; y < a.GetHeight(); y += 4)
        for (int x = 0; x < a.GetWidth(); x += 4)
        {
            var c = a.GetPixel(x, y);
            var d = b.GetPixel(x, y);
            sum += (Math.Abs(c.R-d.R) + Math.Abs(c.G-d.G) + Math.Abs(c.B-d.B)) / 3.0;
            count++;
        }
        return sum / count;
    }
}
