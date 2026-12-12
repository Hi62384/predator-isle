using Godot;
using System;

namespace PredatorIsle.Caves;

/// <summary>
/// A natural closed-passage scalar, distinct from the old circular/squared
/// sweep. The support strip continues to own the grade and a minimum clearance
/// envelope. Rock at each world position controls independent wall, ceiling,
/// corner and peripheral-floor limits. No per-segment phase or station rings.
/// Keep the CPU interval proof, bin bounds and GPU shader in sync.
/// </summary>
internal static class CavePassageProfile
{
    internal const int Style=15;
    internal const float MaximumWidthExpansion=2.8f,MaximumHeightExpansion=2.4f;
    internal const float MaximumFloorRelief=.5f;
    internal static bool Applies(int kind,int style)=>kind==6&&style==Style;

    internal readonly record struct Noise(float Wall,float Roof,float Detail,float Joint);
    internal static Noise At(Vector3 p,uint seed)
    {
        float N(Vector3 q,uint salt)=>Math.Clamp(.5f+.5f*CaveGeologicalSurface.Noise(q,seed^salt),0,1);
        // Different correlation lengths on each axis give bedding, broken
        // side ledges and nonperiodic height changes. Opposite walls sample
        // different points in the same field, not mirrored radial noise.
        return new(N(p/new Vector3(17,4,23),91831u),
            N(p/new Vector3(19,11,13),71029u),
            N(p/3.4f,43177u),N(p/new Vector3(7,2.8f,9),52973u));
    }

    // The exact finite support remains separate. These are air/rock
    // boundaries only. A widened side shelf is free to have a rough floor
    // outside the guaranteed walking strip, without changing its collision.
    internal static double Distance(double radius,double y,Vector2 size,Noise n)
    {
        double widthScale=Math.Clamp(size.X/3.15,.35,1),heightScale=Math.Clamp(size.Y/3.8,.50,1);
        double side=radius-size.X-(.35+1.9*n.Wall*n.Wall+.55*n.Detail)*widthScale;
        double roof=y-size.Y-(.4+1.6*n.Roof*n.Roof+.4*n.Detail)*heightScale;
        double bevel=.45+.65*n.Joint;
        double h=Math.Max(bevel-Math.Abs(side-roof),0);
        double surface=Math.Max(side,roof)+h*h/(4*bevel);
        double t=Math.Clamp((radius-size.X)/1.25,0,1);
        double floor=MaximumFloorRelief*n.Detail*t*t*(3-2*t);
        return Math.Max(floor-y,surface);
    }

    // Every term above is bounded. This interval is deliberately
    // conservative, including a wider float margin than the legacy arch.
    // In particular, roof and wall noise cannot change a certified sign.
    internal static void Bounds(double radius,double y,Vector2 size,out double low,out double high)
    {
        low=Math.Max(-y,Math.Max(radius-size.X-MaximumWidthExpansion,y-size.Y-MaximumHeightExpansion))-.002;
        double widthScale=Math.Clamp(size.X/3.15,.35,1),heightScale=Math.Clamp(size.Y/3.8,.50,1);
        high=Math.Max(MaximumFloorRelief-y,Math.Max(radius-size.X-.35*widthScale,y-size.Y-.4*heightScale)+.275)+.002;
    }
}
