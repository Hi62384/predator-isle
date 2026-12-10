using Godot;
using System;

namespace PredatorIsle.Rendering;

/// <summary>A cyclic solar clock independent of the weather scheduler and frame rate.</summary>
internal sealed class DayNightClock
{
    internal const double DefaultDaySeconds = 1200;
    internal double Hour { get; private set; }
    private double lunarOffset;
    internal Vector3 MoonDirection => Orbit((Hour - 6) * Math.PI / 12 + Math.PI - lunarOffset);
    internal float MoonIllumination => Math.Clamp((1-SunDirection.Dot(MoonDirection))*.5f,0f,1f);
    internal void SetLunarAge(double days)
    {
        if(double.IsFinite(days))lunarOffset=((days%29.53+29.53)%29.53)/29.53*Math.Tau;
    }
    internal DayNightClock(double hour) => SetHour(hour);

    internal void SetHour(double hour)
    {
        if (double.IsFinite(hour)) Hour = (hour % 24 + 24) % 24;
    }

    internal void Advance(double seconds, double daySeconds)
    {
        if (!double.IsFinite(seconds) || seconds <= 0 || !double.IsFinite(daySeconds) || daySeconds <= 0) return;
        SetHour(Hour + (seconds % daySeconds) / daySeconds * 24);
        lunarOffset=(lunarOffset+((seconds/daySeconds)%29.53)/29.53*Math.Tau)%Math.Tau;
    }

    // Sunrise is east (+X), sunset west (-X); a tilted orbit avoids a
    // singular light basis at noon and gives long morning/evening shadows.
    internal Vector3 SunDirection => Orbit((Hour - 6) * Math.PI / 12);
    private static Vector3 Orbit(double angle)
    {
        float s=(float)Math.Sin(angle);
        return new Vector3((float)Math.Cos(angle),.88f*s,.475f*s).Normalized();
    }

    internal static float Smooth(float a, float b, float x)
    {
        float t = Math.Clamp((x - a) / (b - a), 0, 1);
        return t * t * (3 - 2 * t);
    }
}

internal readonly record struct MeteorSample(Vector3 Head, Vector3 Tangent, float Strength, float Tail);

/// <summary>Occasional independent meteors; no per-pixel time/noise animation.</summary>
internal sealed class MeteorTimeline
{
    private readonly Random random;
    private double remaining, duration;
    private bool active;
    private Vector3 start, tangent;

    internal MeteorTimeline(int seed)
    {
        random = seed == 0 ? new Random() : new Random(seed ^ 0x6199);
        remaining = Gap();
    }

    private double Gap() => 8 + random.NextDouble() * 18;
    internal void Advance(double seconds)
    {
        if (!double.IsFinite(seconds) || seconds <= 0) return;
        // Bound work after a long suspension; normal frame partitions are exact.
        seconds = Math.Min(seconds, 3600);
        while (seconds >= remaining)
        {
            seconds -= remaining;
            if (active)
            {
                active = false;
                remaining = Gap();
            }
            else
            {
                active = true;
                remaining = duration = .75 + random.NextDouble() * .65;
                float az = (float)(random.NextDouble() * Math.Tau);
                float elevation = Mathf.DegToRad(25 + (float)random.NextDouble() * 42);
                start = new Vector3(Mathf.Cos(az) * Mathf.Cos(elevation),
                    Mathf.Sin(elevation), Mathf.Sin(az) * Mathf.Cos(elevation));
                var down = (-Vector3.Up + start * start.Y).Normalized();
                var cross = start.Cross(down).Normalized();
                tangent = (down + cross * ((float)random.NextDouble() * 2 - 1) * .9f).Normalized();
            }
        }
        remaining -= seconds;
    }

    internal MeteorSample Sample
    {
        get
        {
            if (!active) return default;
            float t = (float)(1 - remaining / duration);
            float angle = t * .22f;
            return new(start * Mathf.Cos(angle) + tangent * Mathf.Sin(angle),
                tangent * Mathf.Cos(angle) - start * Mathf.Sin(angle),
                Mathf.Sin(t * Mathf.Pi), .025f + .105f * t);
        }
    }
}
