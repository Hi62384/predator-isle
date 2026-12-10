using Godot;
using System;
using WorldEnvironmentResource = Godot.Environment;

namespace PredatorIsle.Rendering;

/// <summary>One weather and celestial owner in the playable world, not per chunk.</summary>
public partial class WorldWeather : Node
{
    [Export] public ShaderMaterial? atmosphere_material { get; set; }
    [Export] public bool automatic_weather { get; set; } = true;
    [Export] public SkyWeather fixed_weather { get; set; } = SkyWeather.Sunny;
    [Export] public int weather_seed { get; set; }
    [Export(PropertyHint.Range, "0.1,20,0.1")] public float weather_time_scale { get; set; } = 1f;
    [Export] public bool automatic_day_night { get; set; } = true;
    [Export(PropertyHint.Range, "0,24,0.1")] public float start_hour { get; set; } = 14f;
    [Export(PropertyHint.Range, "60,7200,60")] public float day_length_seconds { get; set; } = (float)DayNightClock.DefaultDaySeconds;

    private static readonly StringName VisualWeather = new("predator_sky_weather");
    private static readonly StringName Drift = new("predator_sky_drift");
    private static readonly StringName VisualSun = new("predator_sky_sun");
    private static readonly StringName MeteorHead = new("predator_meteor_head");
    private static readonly StringName MeteorTail = new("predator_meteor_tail");
    private static readonly StringName RadianceWeather = new("radiance_weather");
    private static readonly StringName SunDirection = new("sun_direction");
    private const double LightingInterval = 0.125;
    private const double RadianceInterval = 12.0;
    private SkyWeatherCycle cycle = null!;
    private DayNightClock clock = null!;
    private MeteorTimeline meteors = null!;
    private ShaderMaterial? material;
    private WorldEnvironmentResource environment = null!;
    private DirectionalLight3D sun = null!;
    private float baseSun, baseAmbient;
    private Color baseSunColor, baseFogColor;
    private SkyWeatherSample? visualSample, lightSample, radianceSample;
    private Vector3 visualDirection, lightDirection, radianceDirection;
    private double lightElapsed, radianceElapsed, windX, windY;
    private bool wasTransitioning, meteorVisible;

    internal int RadianceWrites { get; private set; }
    internal SkyWeatherSample CurrentSample => visualSample ?? cycle.Sample;
    internal double Hour => clock.Hour;
    internal bool HasRenderSky => material is not null && environment.Sky != null;

    public override void _Ready()
    {
        environment = GetNode<WorldEnvironment>("../WorldEnvironment").Environment
            ?? throw new InvalidOperationException("World weather requires an environment.");
        sun = GetNode<DirectionalLight3D>("../Sun");
        baseSun = sun.LightEnergy;
        baseAmbient = environment.AmbientLightEnergy;
        baseSunColor = sun.LightColor;
        baseFogColor = environment.FogLightColor;
        clock = new DayNightClock(start_hour);
        meteors = new MeteorTimeline(weather_seed);
        cycle = new SkyWeatherCycle(weather_seed, automatic_weather ? null : fixed_weather);
        // Keep main's GLES3 dirty-sky lifetime protection. The authored
        // material is shared, but its per-world uniform values are not.
        if (DisplayServer.GetName() != "headless")
        {
            var source = atmosphere_material ?? GD.Load<ShaderMaterial>("res://config/world/atmospheric_sky_material.tres")
                ?? throw new InvalidOperationException("World weather requires the atmospheric sky material.");
            material = (ShaderMaterial)source.Duplicate();
            var sky = new Sky();
            GetTree().Root.GetNode<RuntimeShutdownBarrier>("RuntimeShutdownBarrier").RetainPendingSky(sky);
            sky.Set("radiance_size", 1);
            sky.Set("process_mode", 2);
            sky.SkyMaterial = material;
            environment.Sky = sky;
            RenderingServer.GlobalShaderParameterSet(Drift, Vector2.Zero);
            PublishView();
            RenderingServer.GlobalShaderParameterSet(MeteorHead, Vector4.Zero);
            RenderingServer.GlobalShaderParameterSet(MeteorTail, Vector4.Zero);
        }
        ApplyVisual(cycle.Sample);
        ApplyLighting(cycle.Sample);
        ApplyRadiance(cycle.Sample);
    }

    public override void _Process(double delta)
    {
        if (!double.IsFinite(delta) || delta <= 0) return;
        if (automatic_weather) cycle.Advance(delta * Math.Clamp(weather_time_scale, 0.1f, 20f));
        if (automatic_day_night) clock.Advance(delta, Math.Clamp(day_length_seconds, 60f, 7200f));
        var sample = automatic_weather ? cycle.Sample : SkyWeatherSample.Preset(fixed_weather);
        ApplyVisual(sample);
        if (material is not null)
        {
            // Wrap whole texture periods. Headless weather advances the same
            // clocks and light state without loading render-only resources.
            windX = (windX + delta * 0.00115) % 1.0;
            windY = (windY + delta * 0.00047) % 1.0;
            RenderingServer.GlobalShaderParameterSet(Drift, new Vector2((float)windX, (float)windY));
            PublishView();
            meteors.Advance(delta);
            ApplyMeteor(meteors.Sample);
        }
        lightElapsed += delta;
        radianceElapsed += delta;
        bool finished = wasTransitioning && !cycle.IsTransitioning;
        if (lightElapsed >= LightingInterval || finished)
        {
            lightElapsed = 0;
            ApplyLighting(sample);
        }
        if (radianceElapsed >= RadianceInterval || finished)
        {
            radianceElapsed = 0;
            ApplyRadiance(sample);
        }
        wasTransitioning = cycle.IsTransitioning;
    }

    internal void PublishView()
    {
        if (material is null) return;
        var camera = GetViewport().GetCamera3D();
        RenderingServer.GlobalShaderParameterSet("predator_sky_camera", camera?.GlobalPosition ?? Vector3.Zero);
    }

    private static Vector4 ShaderValues(SkyWeatherSample sample) =>
        new(sample.Coverage, sample.Haze, sample.CloudDensity, sample.Brightness);

    private void ApplyVisual(SkyWeatherSample sample)
    {
        if (visualSample != sample)
        {
            if (material is not null) RenderingServer.GlobalShaderParameterSet(VisualWeather, ShaderValues(sample));
            visualSample = sample;
        }
        var direction = clock.SunDirection;
        if (visualDirection != direction)
        {
            if (material is not null) RenderingServer.GlobalShaderParameterSet(VisualSun, direction);
            visualDirection = direction;
        }
    }

    private void ApplyMeteor(MeteorSample sample)
    {
        if (material is null) return;
        bool visible = visualDirection.Y < -.06f && sample.Strength > 0;
        if (visible || meteorVisible)
        {
            var h = sample.Head;
            var t = sample.Tangent;
            RenderingServer.GlobalShaderParameterSet(MeteorHead, new Vector4(h.X, h.Y, h.Z, visible ? sample.Strength : 0));
            RenderingServer.GlobalShaderParameterSet(MeteorTail, new Vector4(t.X, t.Y, t.Z, sample.Tail));
        }
        meteorVisible = visible;
    }

    private void ApplyLighting(SkyWeatherSample sample)
    {
        var direction = clock.SunDirection;
        if (lightSample == sample && lightDirection == direction) return;
        float elevation = direction.Y;
        float day = DayNightClock.Smooth(-.16f, .20f, elevation);
        float direct = DayNightClock.Smooth(0, .23f, elevation);
        float moon = DayNightClock.Smooth(.02f, .30f, -elevation);
        // One shadow-casting directional light. Switch to the moon only when
        // solar energy has reached zero, rather than render two shadow maps.
        sun.LookAt(sun.GlobalPosition - (elevation >= 0 ? direction : -direction), Vector3.Up);
        sun.LightEnergy = baseSun * sample.SunMultiplier * (direct + .085f * moon);
        var golden = new Color(1f, .58f, .32f).Lerp(baseSunColor, DayNightClock.Smooth(0, .45f, elevation));
        sun.LightColor = elevation >= 0
            ? golden.Lerp(new Color(.89f, .93f, 1f), sample.Coverage * .55f)
            : new Color(.58f, .70f, .95f);
        environment.AmbientLightEnergy = baseAmbient * sample.AmbientMultiplier * (.42f + .58f * day);
        var daytimeFog = baseFogColor.Lerp(new Color(.57f, .63f, .69f), sample.Haze);
        float twilight = (1 - DayNightClock.Smooth(.02f, .28f, elevation)) *
            DayNightClock.Smooth(-.22f, -.02f, elevation);
        daytimeFog = daytimeFog.Lerp(new Color(.70f, .40f, .27f), twilight * .46f);
        daytimeFog = new Color(daytimeFog.R * sample.Brightness, daytimeFog.G * sample.Brightness,
            daytimeFog.B * sample.Brightness, 1);
        environment.FogLightColor = new Color(.023f, .035f, .075f).Lerp(daytimeFog, day);
        lightSample = sample;
        lightDirection = direction;
    }

    private void ApplyRadiance(SkyWeatherSample sample)
    {
        var direction = clock.SunDirection;
        if (material is null || (radianceSample == sample && radianceDirection == direction)) return;
        if (radianceSample != sample) material.SetShaderParameter(RadianceWeather, ShaderValues(sample));
        if (radianceDirection != direction) material.SetShaderParameter(SunDirection, direction);
        radianceSample = sample;
        radianceDirection = direction;
        RadianceWrites++;
    }

    public override void _ExitTree()
    {
        // Main's process barrier owns any Sky still pending its first
        // renderer update; never destroy a queued GLES3 sky prematurely.
        if (GodotObject.IsInstanceValid(environment)) environment.Sky = null;
        material = null;
        environment = null!;
        sun = null!;
    }

    // Deterministic preview for the graphical regression fixture.
    internal void Preview(SkyWeather kind)
    {
        SetProcess(false);
        PublishView();
        lightElapsed = radianceElapsed = 0;
        var sample = SkyWeatherSample.Preset(kind);
        ApplyVisual(sample);
        ApplyLighting(sample);
        ApplyRadiance(sample);
    }

    internal void PreviewTime(double hour)
    {
        SetProcess(false);
        PublishView();
        lightElapsed = radianceElapsed = 0;
        clock.SetHour(hour);
        var sample = CurrentSample;
        ApplyVisual(sample);
        ApplyLighting(sample);
        ApplyRadiance(sample);
        ApplyMeteor(default);
    }
}
