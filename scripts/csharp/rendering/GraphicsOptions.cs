using Godot;
using System;
using WorldEnvironmentResource = Godot.Environment;

namespace PredatorIsle.Rendering;

/// <summary>Requested graphics quality, independent of hardware capabilities and UI.</summary>
internal readonly record struct GraphicsOptions(float RenderScale, int Aa, int Shadows, int Sky,
    bool Fog, bool Bloom, bool Occlusion, int FrameLimit, bool VSync, int WindowMode)
{
    internal static readonly string[] PresetNames = { "Performance", "Balanced", "High", "Ultra" };
    internal static readonly int[] FrameLimits = { 0, 30, 60, 90, 120, 144, 165, 240 };
    internal static GraphicsOptions Default => Preset(1);
    internal static GraphicsOptions Preset(int index) => Math.Clamp(index, 0, 3) switch
    {
        0 => new(.65f, 0, 1, 0, true, false, false, 0, true, 1),
        1 => new(.80f, 1, 2, 1, true, false, false, 0, true, 1),
        2 => new(1f, 2, 2, 2, true, true, false, 0, true, 1),
        _ => new(1f, 3, 3, 3, true, true, true, 0, true, 1)
    };

    internal GraphicsOptions WithPreset(int index) => Preset(index) with
    {
        FrameLimit = FrameLimit, VSync = VSync, WindowMode = WindowMode
    };

    internal int PresetIndex
    {
        get
        {
            for (int i = 0; i < PresetNames.Length; i++)
                if (this == WithPreset(i)) return i;
            return -1;
        }
    }

    internal GraphicsOptions Normalize() => this with
    {
        RenderScale = float.IsFinite(RenderScale) ? Math.Clamp(RenderScale, .5f, 1f) : .8f,
        Aa = Math.Clamp(Aa, 0, 3),
        Shadows = Math.Clamp(Shadows, 0, 3),
        Sky = Math.Clamp(Sky, 0, 3),
        FrameLimit = Array.IndexOf(FrameLimits, FrameLimit) < 0 ? 0 : FrameLimit,
        WindowMode = Math.Clamp(WindowMode, 0, 2)
    };

    // FXAA is not supported on Compatibility. Do not silently substitute
    // costly multisampling in Balanced; MSAA remains an explicit choice.
    internal int EffectiveAa(string renderer) => Aa == 1 && renderer == "gl_compatibility" ? 0 : Aa;
    internal bool EffectiveOcclusion(string renderer) => Occlusion && renderer == "forward_plus";

    internal void ApplyGraphics(Viewport viewport, WorldEnvironmentResource environment, DirectionalLight3D sun,
        string renderer)
    {
        var options = Normalize();
        if (!Mathf.IsEqualApprox(viewport.Scaling3DScale, options.RenderScale))
            viewport.Scaling3DScale = options.RenderScale;
        int aa = options.EffectiveAa(renderer);
        var msaa = (Viewport.Msaa)(aa >= 2 ? aa - 1 : 0);
        if (viewport.Msaa3D != msaa) viewport.Msaa3D = msaa;
        // Set the documented property to keep the enum independent of generated binding names.
        int screenAa = aa == 1 ? 1 : 0;
        if (viewport.Get("screen_space_aa").AsInt32() != screenAa)
            viewport.Set("screen_space_aa", screenAa);
        sun.ShadowEnabled = options.Shadows > 0;
        sun.DirectionalShadowMaxDistance = options.Shadows switch { 1 => 180f, 3 => 850f, _ => 500f };
        // Low uses two cascades; the two higher tiers retain the four-cascade baseline.
        sun.Set("directional_shadow_mode", options.Shadows <= 1 ? 1 : 2);
        // Blend overlapping cascades rather than showing the rectangular split.
        sun.Set("directional_shadow_blend_splits", options.Shadows >= 2);
        environment.FogEnabled = options.Fog;
        environment.GlowEnabled = options.Bloom;
        environment.GlowIntensity = renderer == "mobile" ? .65f : .24f;
        environment.SsaoEnabled = options.EffectiveOcclusion(renderer);
        RenderingServer.GlobalShaderParameterSet("predator_sky_quality", (float)options.Sky);
    }

    internal static int ReadWindowMode() => DisplayServer.WindowGetMode() switch
    {
        DisplayServer.WindowMode.Fullscreen or DisplayServer.WindowMode.ExclusiveFullscreen => 2,
        DisplayServer.WindowMode.Maximized => 1,
        _ => 0
    };

    internal void ApplyDisplay()
    {
        var options = Normalize();
        Engine.MaxFps = options.FrameLimit;
        if (DisplayServer.GetName() == "headless") return;
        var sync = options.VSync ? DisplayServer.VSyncMode.Enabled : DisplayServer.VSyncMode.Disabled;
        if (DisplayServer.WindowGetVsyncMode() != sync) DisplayServer.WindowSetVsyncMode(sync);
        if (ReadWindowMode() != options.WindowMode)
            DisplayServer.WindowSetMode(options.WindowMode switch
            {
                2 => DisplayServer.WindowMode.Fullscreen,
                1 => DisplayServer.WindowMode.Maximized,
                _ => DisplayServer.WindowMode.Windowed
            });
    }
}

internal static class GraphicsSettingsStore
{
    internal const string Path = "user://graphics.cfg";
    private const string Section = "graphics";

    internal static GraphicsOptions Load(string path = Path)
    {
        var d = GraphicsOptions.Default;
        if (!FileAccess.FileExists(path)) return d;
        using var config = new ConfigFile();
        if (config.Load(path) != Error.Ok) return d;
        float Number(string key, float fallback)
        {
            var v = config.GetValue(Section, key, fallback);
            return v.VariantType is Variant.Type.Float or Variant.Type.Int ? (float)v.AsDouble() : fallback;
        }
        int Integer(string key, int fallback)
        {
            var v = config.GetValue(Section, key, fallback);
            if (v.VariantType != Variant.Type.Int) return fallback;
            long value = v.AsInt64();
            return value is >= int.MinValue and <= int.MaxValue ? (int)value : fallback;
        }
        bool Flag(string key, bool fallback)
        {
            var v = config.GetValue(Section, key, fallback);
            return v.VariantType == Variant.Type.Bool ? v.AsBool() : fallback;
        }
        return new GraphicsOptions(Number("render_scale", d.RenderScale), Integer("aa", d.Aa),
            Integer("shadows", d.Shadows), Integer("sky", d.Sky), Flag("fog", d.Fog),
            Flag("bloom", d.Bloom), Flag("occlusion", d.Occlusion), Integer("frame_limit", d.FrameLimit),
            Flag("vsync", d.VSync), Integer("window_mode", d.WindowMode)).Normalize();
    }

    internal static Error Save(GraphicsOptions options, string path = Path)
    {
        var o = options.Normalize();
        using var config = new ConfigFile();
        config.SetValue(Section, "render_scale", o.RenderScale);
        config.SetValue(Section, "aa", o.Aa);
        config.SetValue(Section, "shadows", o.Shadows);
        config.SetValue(Section, "sky", o.Sky);
        config.SetValue(Section, "fog", o.Fog);
        config.SetValue(Section, "bloom", o.Bloom);
        config.SetValue(Section, "occlusion", o.Occlusion);
        config.SetValue(Section, "frame_limit", o.FrameLimit);
        config.SetValue(Section, "vsync", o.VSync);
        config.SetValue(Section, "window_mode", o.WindowMode);
        return config.Save(path);
    }
}
