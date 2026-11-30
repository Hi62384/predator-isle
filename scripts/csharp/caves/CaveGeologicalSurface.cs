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
    internal static Vector3 Warp(Vector3 point, uint seed)
    {
        var broad = point / 97f;
        float middle = Noise(point / 29f, seed ^ 47963u), fine = Noise(point / 6.3f, seed ^ 17389u);
        return point + new Vector3(
            Noise(broad, seed ^ 9721u) * 13 + middle * 3f + fine * .6f,
            Noise(broad, seed ^ 31337u) * 13 + middle * 2.7f - fine * .65f,
            Noise(broad, seed ^ 58153u) * 13 - middle * 3f + fine * .6f);
    }
}
