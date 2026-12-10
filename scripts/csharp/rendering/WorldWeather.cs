using Godot;
using System;
using WorldEnvironmentResource = Godot.Environment;

namespace PredatorIsle.Rendering;

/// <summary>One lightweight weather owner in the playable world, not per chunk.</summary>
public partial class WorldWeather : Node
{
    [Export] public ShaderMaterial? atmosphere_material { get; set; }
    [Export] public bool automatic_weather { get; set; } = true;
    [Export] public SkyWeather fixed_weather { get; set; } = SkyWeather.Sunny;
    [Export] public int weather_seed { get; set; }
    [Export(PropertyHint.Range, "0.1,20,0.1")] public float weather_time_scale { get; set; } = 1f;

    private static readonly StringName VisualWeather = new("predator_sky_weather");
    private static readonly StringName Drift = new("predator_sky_drift");
    private static readonly StringName RadianceWeather = new("radiance_weather");
    private static readonly StringName SunDirection = new("sun_direction");
    private const double LightingInterval = 0.125;
    private const double RadianceInterval = 12.0;
    private SkyWeatherCycle cycle = null!;
    private ShaderMaterial? material;
    private WorldEnvironmentResource environment = null!;
    private DirectionalLight3D sun = null!;
    private float baseSun, baseAmbient;
    private Color baseSunColor, baseFogColor;
    private SkyWeatherSample? visualSample, lightSample, radianceSample;
    private double lightElapsed, radianceElapsed, windX, windY;
    private bool wasTransitioning;

    internal int RadianceWrites { get; private set; }
    internal SkyWeatherSample CurrentSample => visualSample ?? cycle.Sample;

    public override void _Ready()
    {
        environment = GetNode<WorldEnvironment>("../WorldEnvironment").Environment
            ?? throw new InvalidOperationException("World weather requires an environment.");
        sun = GetNode<DirectionalLight3D>("../Sun");
        // The sky is exclusively visual. A headless world still runs the
        // same weather cycle and lighting state, but does not load a 512px
        // cloud-noise resource or schedule a sky render with no display.
        if(DisplayServer.GetName()!="headless")
        {
            var source = atmosphere_material ?? GD.Load<ShaderMaterial>("res://config/world/atmospheric_sky_material.tres")
                ?? throw new InvalidOperationException("World weather requires the atmospheric sky material.");
            // A local-to-scene Sky template produces an unused, dirty native Sky
            // RID while PackedScene duplicates it. Godot 4.6.1 GLES3 frees such a
            // RID without removing it from its dirty-sky list. Keep the authored
            // material (and shared noise texture), but create the sole native
            // Sky only when the actual weather node enters a live world.
            material = (ShaderMaterial)source.Duplicate();
            var sky = new Sky();
            GetTree().Root.GetNode<RuntimeShutdownBarrier>("RuntimeShutdownBarrier").RetainPendingSky(sky);
            sky.Set("radiance_size", 1); // 64 pixels, unchanged reflection budget.
            sky.Set("process_mode", 2); // Incremental, not per-frame cubemap filtering.
            sky.SkyMaterial = material;
            environment.Sky = sky;
            // Directional lights emit along -Z; the disk is opposite.
            material.SetShaderParameter(SunDirection, sun.GlobalTransform.Basis.Z.Normalized());
        }

        baseSun = sun.LightEnergy;
        baseAmbient = environment.AmbientLightEnergy;
        baseSunColor = sun.LightColor;
        baseFogColor = environment.FogLightColor;
        cycle = new SkyWeatherCycle(weather_seed, automatic_weather ? null : fixed_weather);
        if(material is not null)RenderingServer.GlobalShaderParameterSet(Drift, Vector2.Zero);
        ApplyVisual(cycle.Sample);
        ApplyLighting(cycle.Sample);
        ApplyRadiance(cycle.Sample);
    }

    public override void _ExitTree()
    {
        // The environment is local to this scene. Drop our own aliases; never
        // dispose its authored material or shared cloud texture. A not-yet-
        // rendered Sky remains owned by the process barrier until safe.
        if (GodotObject.IsInstanceValid(environment)) environment.Sky = null;
        material = null;
        environment = null!;
        sun = null!;
    }

    public override void _Process(double delta)
    {
        if (!double.IsFinite(delta) || delta <= 0) return;
        // Wrap only whole texture periods; all wind multipliers in the shader
        // are integers so crossing the wrap point cannot jump the clouds.
        windX = (windX + delta * 0.00115) % 1.0;
        windY = (windY + delta * 0.00047) % 1.0;
        if(material is not null)RenderingServer.GlobalShaderParameterSet(Drift, new Vector2((float)windX, (float)windY));
        if (!automatic_weather) return;

        cycle.Advance(delta * Math.Clamp(weather_time_scale, 0.1f, 20f));
        var sample = cycle.Sample;
        ApplyVisual(sample);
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
        if (visualSample == sample) return;
        if(material is not null)RenderingServer.GlobalShaderParameterSet(VisualWeather, ShaderValues(sample));
        visualSample = sample;
    }

    private void ApplyLighting(SkyWeatherSample sample)
    {
        if (lightSample == sample) return;
        sun.LightEnergy = baseSun * sample.SunMultiplier;
        sun.LightColor = baseSunColor.Lerp(new Color(0.89f, 0.93f, 1f), sample.Coverage * 0.55f);
        environment.AmbientLightEnergy = baseAmbient * sample.AmbientMultiplier;
        // Preserve production fog density and shadow settings; only tint the
        // distant haze toward the clouded horizon as the weather changes.
        var fog = baseFogColor.Lerp(new Color(0.57f, 0.63f, 0.69f), sample.Haze);
        environment.FogLightColor = new Color(fog.R * sample.Brightness,
            fog.G * sample.Brightness, fog.B * sample.Brightness, fog.A);
        lightSample = sample;
    }

    private void ApplyRadiance(SkyWeatherSample sample)
    {
        if (material is null || radianceSample == sample) return;
        material.SetShaderParameter(RadianceWeather, ShaderValues(sample));
        radianceSample = sample;
        RadianceWrites++;
    }

    // Internal deterministic preview for the graphical regression fixture.
    internal void Preview(SkyWeather kind)
    {
        SetProcess(false);
        var sample = SkyWeatherSample.Preset(kind);
        ApplyVisual(sample);
        ApplyLighting(sample);
        ApplyRadiance(sample);
    }
}
