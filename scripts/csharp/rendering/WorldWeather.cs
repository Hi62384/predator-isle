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
    private static readonly StringName VisualMoon = new("predator_sky_moon");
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
    private MeshInstance3D? depthCloudQuad;
    private bool depthCloudsVisible;
    internal bool DepthCloudsVisible => depthCloudsVisible;
    private WorldEnvironmentResource environment = null!;
    private DirectionalLight3D sun = null!;
    private float baseSun, baseAmbient, baseFogDensity;
    private Vector3 viewPosition;
    private float lightAltitude = float.NaN;
    private Color baseFogColor;
    private CloudOpticalField? cloudField;
    private float cloudImmersion, lightLocalDensity;
    private SkyWeatherSample? visualSample, lightSample, radianceSample;
    private Vector3 visualDirection, visualMoonDirection, lightDirection, lightMoonDirection, radianceDirection;
    private double lightElapsed, radianceElapsed, windX, windY;
    private bool wasTransitioning, meteorVisible;

    internal int RadianceWrites { get; private set; }
    internal SkyWeatherSample CurrentSample => visualSample ?? cycle.Sample;
    internal double Hour => clock.Hour;
    internal float DayCycleSpeed { get; private set; } = 1f;
    internal bool TimeFrozen { get; private set; }

    internal void SetDayCycle(bool frozen, float speed)
    {
        TimeFrozen = frozen;
        DayCycleSpeed = float.IsFinite(speed) ? Math.Clamp(speed, .25f, 60f) : 1f;
    }

    // Unlike PreviewTime, the in-game control leaves weather processing alive.
    internal void SetWorldTime(double hour, bool refreshRadiance = true)
    {
        if (!double.IsFinite(hour)) return;
        clock.SetHour(hour);
        lightElapsed = radianceElapsed = 0;
        var sample = automatic_weather ? cycle.Sample : SkyWeatherSample.Preset(fixed_weather);
        PublishView();
        ApplyVisual(sample);
        ApplyLighting(sample);
        if (refreshRadiance) ApplyRadiance(sample);
        ApplyMeteor(default);
    }
    internal bool HasRenderSky => material is not null && environment.Sky != null;
    internal float CloudImmersion => cloudImmersion;
    internal CloudOpticalField? OpticalField => cloudField;
    internal Vector2 WindOffset => new((float)windX,(float)windY);

    public override void _Ready()
    {
        environment = GetNode<WorldEnvironment>("../WorldEnvironment").Environment
            ?? throw new InvalidOperationException("World weather requires an environment.");
        sun = GetNode<DirectionalLight3D>("../Sun");
        baseSun = sun.LightEnergy;
        baseAmbient = environment.AmbientLightEnergy;
        baseFogColor = environment.FogLightColor;
        baseFogDensity = environment.FogDensity;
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
            var atlas = source.GetShaderParameter("cloud_volume_atlas").AsGodotObject() as Texture2D
                ?? throw new InvalidOperationException("World weather requires the baked cloud density atlas.");
            using (var filteredVolume = CloudVolumeTexture.Create(atlas))
                material.SetShaderParameter("cloud_volume_filtered", filteredVolume);
            // One CPU copy of the baked data, no per-frame GPU readbacks.
            cloudField = CloudOpticalField.FromMaterial(source);
            var sky = new Sky();
            GetTree().Root.GetNode<RuntimeShutdownBarrier>("RuntimeShutdownBarrier").RetainPendingSky(sky);
            sky.Set("radiance_size", 1);
            sky.Set("process_mode", 2);
            sky.SkyMaterial = material;
            environment.Sky = sky;
            RenderingServer.GlobalShaderParameterSet(Drift, Vector2.Zero);
            PublishView();
            RenderingServer.GlobalShaderParameterSet("predator_cloud_shadows_enabled", true);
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
        if (automatic_day_night && !TimeFrozen) clock.Advance(delta * DayCycleSpeed, Math.Clamp(day_length_seconds, 60f, 7200f));
        var sample = automatic_weather ? cycle.Sample : SkyWeatherSample.Preset(fixed_weather);
        ApplyVisual(sample);
        if (material is not null)
        {
            // Wrap whole texture periods. Headless weather advances the same
            // clocks and light state without loading render-only resources.
            windX = (windX + delta * 0.00022) % 1.0;
            windY = (windY + delta * 0.00009) % 1.0;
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
        viewPosition = camera?.GlobalPosition ?? Vector3.Zero;
        RenderingServer.GlobalShaderParameterSet("predator_sky_camera", viewPosition);
        // Activate before entering the cloud deck, with hysteresis so a
        // hovering aircraft does not rebuild/toggle the pass every frame.
        float altitude=CloudOpticalField.AltitudeKm(viewPosition);
        SetDepthCloudsVisible(camera is not null && altitude > (depthCloudsVisible ? .78f : .90f));
    }

    internal void SetDepthCloudsVisible(bool visible)
    {
        if(material is null||depthCloudsVisible==visible)return;
        if(visible&&depthCloudQuad is null)
        {
            var shader=GD.Load<Shader>("res://shaders/cloud_scene_composite.gdshader")
                ?? throw new InvalidOperationException("Missing depth-aware cloud shader.");
            using var cloudMaterial=new ShaderMaterial { Shader=shader,RenderPriority=120 };
            // Share the existing imported noise/volume/LUT resources. This
            // pass does not allocate a second cloud volume or read it back.
            foreach(string parameter in new[]{"cloud_volume_filtered","cloud_weather_map","cloud_jitter_map",
                "cloud_noise","atmosphere_transmittance","atmosphere_rayleigh","atmosphere_mie","cloud_volume_atlas"})
                cloudMaterial.SetShaderParameter(parameter,material.GetShaderParameter(parameter));
            using var mesh=new QuadMesh { Size=new Vector2(2,2) };
            depthCloudQuad=new MeshInstance3D {
                Name="DepthAwareClouds",Mesh=mesh,MaterialOverride=cloudMaterial,
                CastShadow=GeometryInstance3D.ShadowCastingSetting.Off,
                GIMode=GeometryInstance3D.GIModeEnum.Disabled,
                ExtraCullMargin=100000f,IgnoreOcclusionCulling=true
            };
            AddChild(depthCloudQuad);
        }
        if(depthCloudQuad is not null)depthCloudQuad.Visible=visible;
        depthCloudsVisible=visible;
        material.SetShaderParameter("sky_depth_clouds",visible);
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
        var moonDirection=clock.MoonDirection;
        if(visualMoonDirection!=moonDirection)
        {
            if(material is not null)RenderingServer.GlobalShaderParameterSet(VisualMoon,moonDirection);
            visualMoonDirection=moonDirection;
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
        float altitude = Math.Max(CloudOpticalField.AltitudeKm(viewPosition), 0f);
        float localDensity = cloudField?.DensityAt(viewPosition, WindOffset, sample) ?? 0f;
        float immersion = DayNightClock.Smooth(.015f,.36f,localDensity);
        var moonDirection=clock.MoonDirection;
        if (lightSample == sample && lightDirection == direction && lightMoonDirection==moonDirection &&
            Math.Abs(lightAltitude-altitude)<.10f && Math.Abs(lightLocalDensity-localDensity)<.004f) return;
        cloudImmersion = immersion;
        lightLocalDensity = localDensity;
        float elevation = direction.Y;
        float day = DayNightClock.Smooth(-.16f, .20f, elevation);
        float direct = DayNightClock.Smooth(0, .23f, elevation);
        float moon = DayNightClock.Smooth(.02f,.30f,moonDirection.Y)*clock.MoonIllumination
            *(1-DayNightClock.Smooth(-.10f,.0f,elevation));
        // One shadow-casting directional light. Switch to the moon only when
        // solar energy has reached zero, rather than render two shadow maps.
        sun.LookAt(sun.GlobalPosition - (elevation >= 0 ? direction : moonDirection), Vector3.Up);
        var transmission = AtmosphereLightModel.Transmission(altitude, elevation);
        float solarEnergy = Math.Clamp((transmission.X + transmission.Y + transmission.Z) / 2.65f, .04f, 1.05f);
        sun.LightEnergy = baseSun * sample.SunMultiplier * (direct * solarEnergy + .085f * moon);
        float peak = Math.Max(.0001f, Math.Max(transmission.X, Math.Max(transmission.Y, transmission.Z)));
        var solarTint = new Color(transmission.X / peak, transmission.Y / peak, transmission.Z / peak);
        sun.LightColor = elevation >= 0
            ? solarTint.Lerp(new Color(.89f, .93f, 1f), sample.Coverage * .35f)
            : new Color(.58f, .70f, .95f);
        environment.AmbientLightEnergy = baseAmbient * sample.AmbientMultiplier * (.42f + .58f * day);
        var physicalHorizon = AtmosphereLightModel.HorizonTint(altitude, elevation);
        var daytimeFog = baseFogColor.Lerp(physicalHorizon, .72f).Lerp(new Color(.57f, .63f, .69f), sample.Haze * .52f);
        environment.FogDensity = baseFogDensity * Math.Clamp((1f + sample.Haze * .45f) * MathF.Exp(-altitude / 7.5f), .12f, 1.35f)
            + localDensity * .0038f;
        float twilight = (1 - DayNightClock.Smooth(.02f, .28f, elevation)) *
            DayNightClock.Smooth(-.22f, -.02f, elevation);
        daytimeFog = daytimeFog.Lerp(new Color(.70f, .40f, .27f), twilight * .46f);
        daytimeFog = new Color(daytimeFog.R * sample.Brightness, daytimeFog.G * sample.Brightness,
            daytimeFog.B * sample.Brightness, 1);
        var ambientMist = new Color(.023f, .035f, .075f).Lerp(daytimeFog, day);
        var cloudMist = new Color(.075f,.10f,.16f).Lerp(new Color(.61f,.68f,.74f), day);
        environment.FogLightColor = ambientMist.Lerp(cloudMist, cloudImmersion);
        lightSample = sample;
        lightDirection = direction;
        lightMoonDirection=moonDirection;
        lightAltitude = altitude;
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
        if (material is not null) RenderingServer.GlobalShaderParameterSet("predator_cloud_shadows_enabled", false);
        if (GodotObject.IsInstanceValid(environment)) environment.Sky = null;
        depthCloudQuad=null;
        depthCloudsVisible=false;
        material = null;
        cloudField = null;
        environment = null!;
        sun = null!;
    }

    // Item Studio runs the same atmospheric controller in its own preview world.
    // Explicitly freeze the preview; its orbit camera still publishes view position.
    public void SetStudioPreviewHour(float hour) => PreviewTime(hour);
    public void RefreshStudioPreviewCamera() => PublishView();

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

    internal void PreviewLunarAge(double days)
    {
        clock.SetLunarAge(days);
        ApplyVisual(CurrentSample);
        ApplyLighting(CurrentSample);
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
