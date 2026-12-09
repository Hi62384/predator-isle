using System;

namespace PredatorIsle.Rendering;

public enum SkyWeather
{
    ClearBlue, Sunny, BrightBlue, HighCirrus, PartlyCloudy, Cloudy, Overcast
}

// Data-only weather timeline. Independent of the renderer and frame rate so
// the same seed and elapsed time give the same weather sequence.
internal readonly record struct SkyWeatherSample(
    float Coverage, float Haze, float CloudDensity, float Brightness,
    float SunMultiplier, float AmbientMultiplier)
{
    internal static SkyWeatherSample Preset(SkyWeather kind) => kind switch
    {
        SkyWeather.ClearBlue    => new(0.00f, 0.08f, 0.20f, 0.94f, 1.04f, 0.96f),
        SkyWeather.Sunny        => new(0.32f, 0.20f, 0.78f, 1.00f, 1.00f, 1.00f),
        SkyWeather.BrightBlue   => new(0.18f, 0.25f, 0.60f, 1.13f, 1.09f, 1.04f),
        SkyWeather.HighCirrus   => new(0.38f, 0.18f, 0.23f, 0.98f, 0.94f, 0.98f),
        SkyWeather.PartlyCloudy => new(0.57f, 0.29f, 0.88f, 0.94f, 0.77f, 0.95f),
        SkyWeather.Cloudy       => new(0.76f, 0.38f, 0.94f, 0.84f, 0.54f, 0.89f),
        SkyWeather.Overcast     => new(0.97f, 0.52f, 1.00f, 0.73f, 0.33f, 0.82f),
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    internal static SkyWeatherSample Lerp(SkyWeatherSample a, SkyWeatherSample b, float t)
    {
        static float Mix(float x, float y, float blend) => x + (y - x) * blend;
        return new(Mix(a.Coverage,b.Coverage,t), Mix(a.Haze,b.Haze,t),
            Mix(a.CloudDensity,b.CloudDensity,t), Mix(a.Brightness,b.Brightness,t),
            Mix(a.SunMultiplier,b.SunMultiplier,t), Mix(a.AmbientMultiplier,b.AmbientMultiplier,t));
    }
}

internal sealed class SkyWeatherCycle
{
    private readonly Random random;
    private readonly SkyWeather[] bag = Enum.GetValues<SkyWeather>();
    private int cursor;
    private double elapsed, duration;
    internal SkyWeather Current { get; private set; }
    internal SkyWeather Target { get; private set; }
    internal bool IsTransitioning { get; private set; }
    internal double RemainingSeconds => duration - elapsed;
    internal SkyWeatherSample Sample
    {
        get
        {
            if (!IsTransitioning) return SkyWeatherSample.Preset(Current);
            float t = (float)Math.Clamp(elapsed / duration, 0.0, 1.0);
            return SkyWeatherSample.Lerp(SkyWeatherSample.Preset(Current),
                SkyWeatherSample.Preset(Target), t * t * (3f - 2f * t));
        }
    }

    internal SkyWeatherCycle(int seed, SkyWeather? initial = null)
    {
        random = seed == 0 ? new Random() : new Random(seed);
        Shuffle();
        Current = initial ?? bag[cursor++];
        if (initial.HasValue)
        {
            int index = Array.IndexOf(bag, Current);
            if (index < 0) throw new ArgumentOutOfRangeException(nameof(initial));
            (bag[0], bag[index]) = (bag[index], bag[0]);
            cursor = 1;
        }
        Target = Current;
        duration = random.Next(90, 211);
    }

    private void Shuffle()
    {
        for (int i = bag.Length - 1; i > 0; --i)
        {
            int j = random.Next(i + 1);
            (bag[i], bag[j]) = (bag[j], bag[i]);
        }
        cursor = 0;
    }

    private SkyWeather Next()
    {
        if (cursor == bag.Length)
        {
            Shuffle();
            if (bag[0] == Current) (bag[0], bag[1]) = (bag[1], bag[0]);
        }
        return bag[cursor++];
    }

    internal void Advance(double seconds)
    {
        if (!double.IsFinite(seconds) || seconds <= 0) return;
        while (seconds >= duration - elapsed)
        {
            seconds -= duration - elapsed;
            elapsed = 0;
            if (IsTransitioning)
            {
                Current = Target;
                IsTransitioning = false;
                duration = random.Next(90, 211);
            }
            else
            {
                Target = Next();
                IsTransitioning = true;
                duration = random.Next(30, 51);
            }
        }
        elapsed += seconds;
    }
}
