using Godot;
using System;
using WorldEnvironmentResource = Godot.Environment;

namespace PredatorIsle.Rendering;

/// <summary>One weather and celestial owner in the playable world, not per chunk.</summary>
public partial class WorldWeather : Node
{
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
    private ShaderMaterial material = null!;
    private Sky? ownedSky;
    private bool graphical;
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
    internal bool HasRenderSky => graphical && environment.Sky != null;

    public override void _Ready()
    {
        environment = GetNode<WorldEnvironment>("../WorldEnvironment").Environment
            ?? throw new InvalidOperationException("World weather requires an environment.");
        sun = GetNode<DirectionalLight3D>("../Sun");
        graphical = DisplayServer.GetName() != "headless";
        baseSun = sun.LightEnergy;
        baseAmbient = environment.AmbientLightEnergy;
        baseSunColor = sun.LightColor;
        baseFogColor = environment.FogLightColor;
        clock = new DayNightClock(start_hour);
        meteors = new MeteorTimeline(weather_seed);
        cycle = new SkyWeatherCycle(weather_seed, automatic_weather ? null : fixed_weather);
        // Never allocate a sky just to inspect/instantiate a scene or on a
        // headless server. GLES3 queues dirty sky RIDs at resource creation;
        // freeing an unused local-to-scene duplicate before its first render
        // can leave orphaned raw and filtered radiance textures in that queue.
        // A live graphical world owns exactly one sky. No eager template RID.
        if (!graphical) return;
        if (environment.Sky is null)
        {
            ownedSky = ResourceLoader.Load<Sky>("res://config/world/atmospheric_sky.tres", "", ResourceLoader.CacheMode.Ignore);
            environment.Sky = ownedSky;
        }
        material = environment.Sky.SkyMaterial as ShaderMaterial
            ?? throw new InvalidOperationException("World weather requires the atmospheric sky material.");
        RenderingServer.GlobalShaderParameterSet(Drift, Vector2.Zero);
        RenderingServer.GlobalShaderParameterSet(MeteorHead, Vector4.Zero);
        RenderingServer.GlobalShaderParameterSet(MeteorTail, Vector4.Zero);
        ApplyVisual(cycle.Sample);
        ApplyLighting(cycle.Sample);
        ApplyRadiance(cycle.Sample);
    }

    public override void _Process(double delta)
    {
        if (!double.IsFinite(delta) || delta <= 0) return;
        if (automatic_weather) cycle.Advance(delta * Math.Clamp(weather_time_scale, 0.1f, 20f));
        if (automatic_day_night) clock.Advance(delta, Math.Clamp(day_length_seconds, 60f, 7200f));
        // The authoritative time/weather state is still advanced headlessly,
        // without GPU uniform traffic, noise generation or shadow updates.
        if (!graphical) return;
        // Wrap only whole texture periods; all wind multipliers are integers.
        windX = (windX + delta * 0.00115) % 1.0;
        windY = (windY + delta * 0.00047) % 1.0;
        RenderingServer.GlobalShaderParameterSet(Drift, new Vector2((float)windX, (float)windY));
        meteors.Advance(delta);
        var sample = automatic_weather ? cycle.Sample : SkyWeatherSample.Preset(fixed_weather);
        ApplyVisual(sample);
        ApplyMeteor(meteors.Sample);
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

    private static Vector4 ShaderValues(SkyWeatherSample sample) =>
        new(sample.Coverage, sample.Haze, sample.CloudDensity, sample.Brightness);

    private void ApplyVisual(SkyWeatherSample sample)
    {
        if (visualSample != sample)
        {
            RenderingServer.GlobalShaderParameterSet(VisualWeather, ShaderValues(sample));
            visualSample = sample;
        }
        var direction = clock.SunDirection;
        if (visualDirection != direction)
        {
            RenderingServer.GlobalShaderParameterSet(VisualSun, direction);
            visualDirection = direction;
        }
    }

    private void ApplyMeteor(MeteorSample sample)
    {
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
        if (radianceSample == sample && radianceDirection == direction) return;
        if (radianceSample != sample) material.SetShaderParameter(RadianceWeather, ShaderValues(sample));
        if (radianceDirection != direction) material.SetShaderParameter(SunDirection, direction);
        radianceSample = sample;
        radianceDirection = direction;
        RadianceWrites++;
    }

    public override void _ExitTree()
    {
        if (ownedSky is null) return;
        // Drop the environment's native ownership before the managed handle.
        environment.Sky = null!;
        material.Dispose();
        ownedSky.Dispose();
        ownedSky = null;
    }

    // Deterministic preview for the graphical regression fixture.
    internal void Preview(SkyWeather kind)
    {
        SetProcess(false);
        lightElapsed = radianceElapsed = 0;
        var sample = SkyWeatherSample.Preset(kind);
        ApplyVisual(sample);
        ApplyLighting(sample);
        ApplyRadiance(sample);
    }

    internal void PreviewTime(double hour)
    {
        SetProcess(false);
        lightElapsed = radianceElapsed = 0;
        clock.SetHour(hour);
        var sample = CurrentSample;
        ApplyVisual(sample);
        ApplyLighting(sample);
        ApplyRadiance(sample);
        ApplyMeteor(default);
    }
}
