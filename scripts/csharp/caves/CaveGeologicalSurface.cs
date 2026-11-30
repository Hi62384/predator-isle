using Godot;
using System;

namespace PredatorIsle.Caves;

/// <summary>World-space, seeded, bounded deformation shared by all dissolved
/// volumes and resistant remnants. It never depends on a route, chunk, biome
/// or discovery order. The GPU kernel uses the same uint hash and float mixes.</summary>
internal static class CaveGeologicalSurface
{
    internal const float AxisBound = 17f;
    internal const float DistanceBound = 29.5f;
    internal const float MaximumBasalThickness = 18f;
    internal static uint FoldSeed(long seed) => (uint)((ulong)seed ^ ((ulong)seed >> 24) ^ ((ulong)seed >> 48)) & 0xffffffu;

    private static float Hash(int x, int y, int z, uint seed)
    {
        uint h = unchecked((uint)x * 0x8da6b343u ^ (uint)y * 0xd8163841u ^ (uint)z * 0xcb1ab31fu ^ seed);
        h ^= h >> 16; h = unchecked(h * 0x7feb352du);
        h ^= h >> 15; h = unchecked(h * 0x846ca68bu); h ^= h >> 16;
        return (h & 0xffffffu) * (1f / 16777215f) * 2f - 1f;
    }
    private static float Mix(float a, float b, float t) => a + (b - a) * t;
    internal static float Noise(Vector3 p, uint seed)
    {
        int x = (int)MathF.Floor(p.X), y = (int)MathF.Floor(p.Y), z = (int)MathF.Floor(p.Z);
        var t = p - new Vector3(x, y, z);
        t *= t * (Vector3.One * 3 - t * 2);
        return Mix(Mix(Mix(Hash(x,y,z,seed), Hash(x+1,y,z,seed), t.X),
                       Mix(Hash(x,y+1,z,seed), Hash(x+1,y+1,z,seed), t.X), t.Y),
                   Mix(Mix(Hash(x,y,z+1,seed), Hash(x+1,y,z+1,seed), t.X),
                       Mix(Hash(x,y+1,z+1,seed), Hash(x+1,y+1,z+1,seed), t.X), t.Y), t.Z);
    }
    internal static Vector3 Warp(Vector3 point, uint seed, bool stratified = false)
    {
        if (stratified)
        {
            // Allocate the same bounded five noise evaluations to shorter,
            // anisotropic strata and stronger joint-scale relief. Independent
            // axes change the passage silhouette instead of moving the whole
            // surface as one nearly rigid blob. Maximum displacement on any
            // axis is 16.6m, inside the existing 17m spatial proof.
            float joint = Noise(point / 23f, seed ^ 47963u);
            float weathering = Noise(point / 8.5f, seed ^ 17389u);
            return point + new Vector3(
                Noise(point / new Vector3(73,109,61), seed ^ 9721u) * 9f + joint * 5.2f + weathering * 2.4f,
                Noise(point / new Vector3(97,57,113), seed ^ 31337u) * 9f + joint * 4.8f - weathering * 2.6f,
                Noise(point / new Vector3(59,89,101), seed ^ 58153u) * 9f - joint * 5.2f + weathering * 2.4f);
        }
        var broad = point / 97f;
        float middle = Noise(point / 29f, seed ^ 47963u), fine = Noise(point / 6.3f, seed ^ 17389u);
        return point + new Vector3(
            Noise(broad, seed ^ 9721u) * 13 + middle * 3f + fine * .6f,
            Noise(broad, seed ^ 31337u) * 13 + middle * 2.7f - fine * .65f,
            Noise(broad, seed ^ 58153u) * 13 - middle * 3f + fine * .6f);
    }

    /// <summary>Impermeable residual bed above the world's absolute limit.
    /// Formation-scale resistance competes with local historical dissolution;
    /// fully eroded windows meet the limit, while surviving material forms an
    /// uneven floor. This only retains rock; it cannot expand a cave's bounds.
    /// Identical world coordinates are used by every region and GPU chunk.</summary>
    internal static float BasalThickness(Vector3 point,float lowerBed,uint seed)
    {
        var bed=new Vector3(point.X,lowerBed,point.Z);
        float resistance=.55f+.45f*Noise(bed/180f,seed^62011u);
        float dissolution=.35f+.35f*Noise(bed/45f,seed^29879u);
        float remaining=Math.Max(0,resistance-dissolution);
        // C1 positive part avoids a crease where dissolution reaches the
        // impermeable base. The maximum difference is one, hence <=18m.
        const float transition=.12f;
        float retained=remaining<transition?remaining*remaining/(2*transition):remaining-transition*.5f;
        return MaximumBasalThickness*retained;
    }

    internal static double BasalDistance(Vector3 point,double lowerBed,uint seed)
    {
        if(lowerBed>=0||point.Y>=lowerBed+MaximumBasalThickness)return double.NegativeInfinity;
        if(point.Y<=lowerBed-CaveField.Far)return lowerBed-point.Y;
        return lowerBed+BasalThickness(point,(float)lowerBed,seed)-point.Y;
    }
}
