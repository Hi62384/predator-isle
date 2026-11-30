using Godot;
using System;

namespace PredatorIsle.Caves;

/// <summary>Continuous world material, shared by transport and geometry.
/// Positive retained distance is resistant rock; negative is soluble or
/// fractured material. No hydraulic axis, route or region enters this field.</summary>
internal static class CaveStratigraphy
{
    internal const float Interval = 64;
    // Unit value-noise has coordinate partials bounded by three. The folded
    // height gradient is <=1.058; lateral thickness adds <=.300, so 1.4 is a
    // conservative bound. The fracture scalar gradient is <=.966; 1.05 also
    // covers float arithmetic at the supported world coordinates. Max/min
    // preserve those Lipschitz bounds without changing any zero surface.
    internal const float BedGradientBound = 1.4f;
    internal const float FractureGradientBound = 1.05f;
    internal const float MinimumDistance = -32;
    internal static uint FoldSeed(long seed) => (uint)((ulong)seed ^ ((ulong)seed >> 24) ^ ((ulong)seed >> 48)) & 0xffffffu;

    internal readonly record struct Material(float Coordinate, Vector3 Normal, float RetainedDistance,
        float Cementation, float Fracture, Vector3 FractureNormal, float BedDistance, float FractureDistance);
    private readonly record struct NoiseSample(float Value, Vector3 Gradient);

    private static float Hash(int x, int y, int z, uint seed)
    {
        uint h = unchecked((uint)x * 0x8da6b343u ^ (uint)y * 0xd8163841u ^ (uint)z * 0xcb1ab31fu ^ seed);
        h ^= h >> 16; h = unchecked(h * 0x7feb352du);
        h ^= h >> 15; h = unchecked(h * 0x846ca68bu); h ^= h >> 16;
        return (h & 0xffffffu) * (1f / 16777215f) * 2f - 1f;
    }
    private static float Mix(float a,float b,float t) => a+(b-a)*t;
    private static float Noise(Vector3 p,uint seed)
    {
        int x=(int)MathF.Floor(p.X),y=(int)MathF.Floor(p.Y),z=(int)MathF.Floor(p.Z);
        var t=p-new Vector3(x,y,z);t*=t*(Vector3.One*3-t*2);
        return Mix(Mix(Mix(Hash(x,y,z,seed),Hash(x+1,y,z,seed),t.X),
                Mix(Hash(x,y+1,z,seed),Hash(x+1,y+1,z,seed),t.X),t.Y),
            Mix(Mix(Hash(x,y,z+1,seed),Hash(x+1,y,z+1,seed),t.X),
                Mix(Hash(x,y+1,z+1,seed),Hash(x+1,y+1,z+1,seed),t.X),t.Y),t.Z);
    }
    private static NoiseSample Sample(Vector3 p,uint seed)
    {
        int x=(int)MathF.Floor(p.X),y=(int)MathF.Floor(p.Y),z=(int)MathF.Floor(p.Z);
        var r=p-new Vector3(x,y,z);var d=r*(Vector3.One-r)*6;
        var t=r;t*=t*(Vector3.One*3-t*2);
        float a=Hash(x,y,z,seed),b=Hash(x+1,y,z,seed),c=Hash(x,y+1,z,seed),e=Hash(x,y,z+1,seed),
            f=Hash(x+1,y,z+1,seed),g=Hash(x,y+1,z+1,seed),h=Hash(x+1,y+1,z+1,seed),v=Hash(x+1,y+1,z,seed);
        float ab=Mix(a,b,t.X),cv=Mix(c,v,t.X),ef=Mix(e,f,t.X),gh=Mix(g,h,t.X);
        return new(Mix(Mix(ab,cv,t.Y),Mix(ef,gh,t.Y),t.Z),new Vector3(
            Mix(Mix(b-a,v-c,t.Y),Mix(f-e,h-g,t.Y),t.Z)*d.X,
            Mix(cv-ab,gh-ef,t.Z)*d.Y,(Mix(ef,gh,t.Y)-Mix(ab,cv,t.Y))*d.Z));
    }
    private static float Smooth(float low,float high,float value)
    { float t=Math.Clamp((value-low)/(high-low),0,1);return t*t*(3-2*t); }

    internal static Material At(Vector3 p,uint seed)
    {
        var broad=Sample(new Vector3(p.X/690,0,p.Z/690),seed^51683u);
        var fold=Sample(new Vector3(p.X/173,0,p.Z/173),seed^43717u);
        float coordinate=p.Y+36*broad.Value+5*fold.Value;
        var gradient=Vector3.Up+new Vector3(broad.Gradient.X,0,broad.Gradient.Z)*(36f/690)+
            new Vector3(fold.Gradient.X,0,fold.Gradient.Z)*(5f/173);
        float composition=Noise(new Vector3(p.X/247,coordinate/379,p.Z/247),seed^18773u);
        var fault=Sample(new Vector3(p.X/151,p.Y/617,p.Z/173),seed^59441u);
        float bed=Bed(coordinate,composition,seed),fractureRock=Math.Abs(fault.Value)*36-3.5f;
        var fractureGradient=fault.Gradient/new Vector3(151,617,173);
        if(fractureGradient.LengthSquared()<1e-14f)fractureGradient=Vector3.Right;
        float cement=Smooth(-4,4,bed)*Smooth(-2,6,fractureRock);
        return new(coordinate,gradient.Normalized(),Math.Max(MinimumDistance,
            Math.Min(bed/BedGradientBound,fractureRock/FractureGradientBound)),cement,
            1-Smooth(0,.23f,Math.Abs(fault.Value)),fractureGradient.Normalized(),
            bed/BedGradientBound,fractureRock/FractureGradientBound);
    }

    internal static float RetainedDistance(Vector3 p,uint seed)
    {
        float coordinate=p.Y+36*Noise(new Vector3(p.X/690,0,p.Z/690),seed^51683u)+
            5*Noise(new Vector3(p.X/173,0,p.Z/173),seed^43717u);
        float composition=Noise(new Vector3(p.X/247,coordinate/379,p.Z/247),seed^18773u);
        float fault=Noise(new Vector3(p.X/151,p.Y/617,p.Z/173),seed^59441u);
        return Math.Max(MinimumDistance,Math.Min(Bed(coordinate,composition,seed)/BedGradientBound,
            (Math.Abs(fault)*36-3.5f)/FractureGradientBound));
    }

    private static float Bed(float coordinate,float composition,uint seed)
    {
        int layer=(int)MathF.Floor(coordinate/Interval);
        float retained=MinimumDistance*BedGradientBound;
        // Random material deposition changes both centres and thickness.
        // A non-neighbouring interval is at least 80 m away; its maximum
        // half-thickness is 25 m, so it cannot reach the -32 m scalar band.
        // Restricting the search therefore cannot create a tile boundary.
        for(int k=layer-1;k<=layer+1;k++)
        {
            float position=(Hash(k,19,7,seed^21613u)+1)*.5f;
            float mineral=(Hash(k,31,11,seed^27179u)+1)*.5f;
            float center=(k+.25f+.5f*position)*Interval;
            float thickness=3+8*mineral+14*composition;
            retained=Math.Max(retained,thickness-Math.Abs(coordinate-center));
        }
        return retained;
    }
}
