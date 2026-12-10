using Godot;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using PredatorIsle.Rendering;

namespace PredatorIsle.Checks;

public partial class SkyWeatherChecks : Node
{
    private int checks;

    public override async void _Ready()
    {
        try
        {
            CheckSchedule();
            if(DisplayServer.GetName()=="headless")CheckHeadlessWeather();
            if (Array.IndexOf(OS.GetCmdlineUserArgs(), "schedule-only") < 0)
                await CheckRenderedSky();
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

    private void CheckHeadlessWeather()
    {
        var world=new Node3D();
        var environment=new Godot.Environment();
        var worldEnvironment=new WorldEnvironment{Name="WorldEnvironment",Environment=environment};
        var sun=new DirectionalLight3D{Name="Sun"};
        var weather=new WorldWeather{Name="Weather",weather_seed=17};
        world.AddChild(worldEnvironment);world.AddChild(sun);world.AddChild(weather);
        AddChild(world);
        try
        {
            Require(environment.Sky is null&&weather.RadianceWrites==0,
                "Headless weather allocated visual sky resources");
            var start=weather.CurrentSample;
            for(int i=0;i<300;i++)weather._Process(1);
            Require(environment.Sky is null&&weather.RadianceWrites==0,
                "Headless weather updates allocated render resources");
            Require(weather.CurrentSample!=start,"Headless weather stopped advancing its deterministic cycle");
        }
        finally{world.Free();}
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
        var environment = world.GetNode<WorldEnvironment>("WorldEnvironment").Environment;
        var sun = world.GetNode<DirectionalLight3D>("Sun");
        var camera = new Camera3D { Current = true, Fov = 75, RotationDegrees = new Vector3(48, 0, 0) };
        world.AddChild(camera);
        viewport.AddChild(world);
        weather.SetProcess(false);
        try
        {
            Require(environment.Sky.SkyMaterial is ShaderMaterial, "Main scene does not use the atmospheric shader.");
            var skyMaterial = (ShaderMaterial)environment.Sky.SkyMaterial;
            Require((int)environment.Sky.RadianceSize == 1 && (int)environment.Sky.ProcessMode == 2,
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
            var volume = skyMaterial.GetShaderParameter("cloud_volume").AsGodotObject() as Texture3D;
            Require(volume != null, "Continuous cloud density volume is not assigned.");
            bool volumeReady = false;
            for (int i = 0; i < 240; i++)
            {
                var slices = volume!.GetData();
                if (slices != null && slices.Count == 64)
                {
                    volumeReady = slices[0] != null && !slices[0].IsEmpty() &&
                        slices[0].GetWidth() == 64 && slices[0].GetHeight() == 64;
                    foreach (var slice in slices) slice?.Dispose();
                    if (volumeReady) break;
                }
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }
            Require(volumeReady, "64-cubed cloud volume did not become ready.");

            string directory = $"res://data/sky-validation/{renderer}";
            Require(DirAccess.MakeDirRecursiveAbsolute(directory) == Error.Ok, "Could not create sky evidence directory.");
            weather.Preview(SkyWeather.ClearBlue);
            float clearSun = sun.LightEnergy;
            using var clear = await Capture(viewport, directory + "/ClearBlue.png");
            var clearStats = Measure(clear);
            Require(clearStats.Blue - clearStats.Red > 0.08, "Clear sky is not blue or was not drawn.");
            Require(clearStats.WhiteFraction < 0.02, "Clear sky washed out to white.");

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
                GD.Print($"Sky {kind}: mean RGB {stats.Red:F3} {stats.Green:F3} {stats.Blue:F3}, difference {difference:F3}, near-white fraction {stats.WhiteFraction:P2}");
                Require(stats.WhiteFraction < 0.02, $"{kind} washed out to white.");
                if (kind is SkyWeather.PartlyCloudy or SkyWeather.Cloudy or SkyWeather.Overcast)
                    Require(difference > 0.015, $"{kind} looks identical to clear sky.");
                if (kind == SkyWeather.Overcast)
                {
                    Require(stats.Blue - stats.Red < clearStats.Blue - clearStats.Red, "Overcast is not less saturated than clear sky.");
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
            Require(center.R + center.G + center.B > nearby.R + nearby.G + nearby.B + 0.12f,
                "The solar disk is missing or points away from the directional light.");
            Require(extendedDisk.R + extendedDisk.G + extendedDisk.B > nearby.R + nearby.G + nearby.B + 0.12f,
                "The solar disk shrank back to a pinprick.");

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
            Require(shaftDifference > 0.001, "Cloud-shadow scattering has no measurable rendered effect.");
            skyMaterial.SetShaderParameter("sky_cloud_shafts", true);

            // Reproduce the reported flight screenshot framing. Wide views
            // expose the near-horizon bands missed by the old overhead fixture.
            camera.Position = new Vector3(0, 498, 0);
            camera.LookAt(camera.GlobalPosition + solarDirection.Lerp(horizonDirection, .70f).Normalized(), Vector3.Up);
            foreach (var kind in new[] { SkyWeather.Sunny, SkyWeather.PartlyCloudy, SkyWeather.Cloudy })
            {
                weather.Preview(kind);
                skyMaterial.SetShaderParameter("sky_cloud_shafts", true);
                using var horizon = await Capture(viewport, directory + "/FlightHorizon-" + kind + ".png");
                skyMaterial.SetShaderParameter("sky_cloud_shafts", false);
                using var without = await Capture(viewport, directory + "/FlightHorizonNoShafts-" + kind + ".png");
                var band = HorizonArtifacts(camera, horizon, without);
                GD.Print($"Flight horizon {kind}: samples {band.Count}, curtain {band.Curtain:F5}, stripe y {band.Vertical:F5}, x {band.Horizontal:F5}");
                Require(band.Count > 100, "Flight horizon fixture missed the low-angle sky.");
                Require(band.Curtain < .002, "Cloud shafts produce a visible near-horizon curtain.");
                Require(band.Vertical < .018 || band.Vertical < band.Horizontal * 3.8,
                    "High-frequency horizontal cloud-layer striping returned.");
            }
            skyMaterial.SetShaderParameter("sky_cloud_shafts", true);
            camera.LookAt(camera.GlobalPosition + new Vector3(-horizonDirection.X, .31f, -horizonDirection.Z), Vector3.Up);
            using var away = await Capture(viewport, directory + "/FlightHorizonAway.png");
            var awayBand = HorizonArtifacts(camera, away, away);
            Require(awayBand.Count > 100 &&
                (awayBand.Vertical < .018 || awayBand.Vertical < awayBand.Horizontal * 3.8),
                "Cloud striping is visible away from the sun.");
        }
        finally
        {
            viewport.QueueFree();
        }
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

    private static (int Count, double Curtain, double Vertical, double Horizontal)
        HorizonArtifacts(Camera3D camera, Image with, Image without)
    {
        int count = 0, stripeCount = 0;
        double curtain = 0, vertical = 0, horizontal = 0;
        const int step = 2;
        static double Luma(Color c) => c.R * .2126 + c.G * .7152 + c.B * .0722;
        for (int y = 4; y < with.GetHeight() - 4; y += 3)
        for (int x = 4; x < with.GetWidth() - 4; x += 3)
        {
            float elevation = camera.ProjectRayNormal(new Vector2(x, y)).Y;
            double c = Luma(with.GetPixel(x, y));
            if (elevation > .025f && elevation < .11f)
            {
                curtain += Math.Abs(c - Luma(without.GetPixel(x, y)));
                count++;
            }
            if (elevation < .065f || elevation > .32f) continue;
            // Second differences isolate repeated fine edges instead of
            // mistaking the natural broad horizon gradient for striping.
            vertical += Math.Abs(Luma(with.GetPixel(x, y-step)) - 2*c + Luma(with.GetPixel(x, y+step)));
            horizontal += Math.Abs(Luma(with.GetPixel(x-step, y)) - 2*c + Luma(with.GetPixel(x+step, y)));
            stripeCount++;
        }
        return (count, curtain / Math.Max(count, 1), vertical / Math.Max(stripeCount, 1),
            horizontal / Math.Max(stripeCount, 1));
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
