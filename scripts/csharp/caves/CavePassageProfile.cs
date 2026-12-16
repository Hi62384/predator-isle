using Godot;
using System;

namespace PredatorIsle.Caves;

/// <summary>
/// A bounded, world-space geological aperture. The visible section is not
/// the old rounded rectangle: it has independently weathered flanks,
/// tapered shoulders, asymmetric sloping ceilings and peripheral rock beds.
/// Finite grade-safe supports remain independent of this air envelope.
/// Style 16 is reserved for non-support natural chamber/erosion primitives.
/// </summary>
internal static class CavePassageProfile
{
    internal const int Style=15,RockStyle=16;
    internal const float MaximumWidthExpansion=2.8f,MaximumHeightExpansion=2.4f;
    internal const float MaximumFloorRelief=.55f;
    internal const float VolumeNoiseBound=.36f;
    internal static bool Applies(int kind,int style)=>kind==6&&style==Style;
    internal static bool RockArch(int kind,int style)=>kind is 0 or 2&&style==RockStyle;
    internal static bool RockVolume(int kind,int style)=>kind==4&&style==RockStyle;
    internal static bool Aperture(int kind,int style)=>Applies(kind,style)||RockArch(kind,style);

    internal readonly record struct Noise(float Wall,float Roof,float Detail,float Joint);
    internal static Noise At(Vector3 p,uint seed)
    {
        float N(Vector3 q,uint salt)=>Math.Clamp(.5f+.5f*CaveGeologicalSurface.Noise(q,seed^salt),0,1);
        // Strong irregular bedding at 4–30m scales; broken rock at 2–5m.
        // These independent world fields are shared by intersecting reaches.
        // The geology does not restart at every graph station.
        return new(N(p/new Vector3(13,3.8f,19),91831u),
            N(p/new Vector3(15,6,11),71029u),
            N(p/2.8f,43177u),N(p/new Vector3(4.7f,2.4f,7.2f),52973u));
    }
    private static double Smooth(double t)
    {t=Math.Clamp(t,0,1);return t*t*(3-2*t);}
    private static double Taper(double y,double height)
    {
        double v=Math.Clamp(y/height,0,1.6);
        return .86+.14*Smooth(v/.35)-.30*Smooth((v-.48)/.67);
    }
    private static double WidthScale(Vector2 size,bool room)=>Math.Clamp(size.X/3.15,.35,room?1.5:1);
    private static double HeightScale(Vector2 size,bool room)=>Math.Clamp(size.Y/3.8,.50,room?1.5:1);
    private static double FloorLimit(Vector2 size,bool room)=>room?Math.Clamp(size.Y*.12,.55,2.6):MaximumFloorRelief;
    private static double FloorMask(double radius,Vector2 size,bool room)
    {
        // A rough sloping shelf begins outside the protected player lanes.
        // Large chambers have more independent floor relief than connectors.
        double core=room?Math.Max(1.2,size.X*.22):Math.Max(.95,size.X*.86);
        double shoulders=Smooth((radius-core)/Math.Max(1.3,size.X*.38));
        // The previous protected centerline was perfectly flat at every
        // station. Preserve at least 0.6 m clear above the walking route,
        // but retain bounded sub-step geological relief across its floor.
        // This changes the scalar geometry (and thus its collision), not
        // a surface-only bump or material normal.
        return room?shoulders:.24+.76*shoulders;
    }

    internal static double Distance(double radius,double y,Vector2 size,Noise n,bool room=false)
    {
        double baseWidth=size.X*Taper(y,size.Y);
        // Independently oriented joints break up the broad wall relief
        // within the same conservative 2.8m displacement envelope.
        double width=baseWidth+(.10+1.65*n.Wall*n.Wall+.60*n.Detail+.45*n.Joint*n.Joint)*WidthScale(size,room);
        double side=radius-width;
        double radial=Math.Min(1,radius/Math.Max(.1,width));
        // Real roof slope, not a flat cap with a tiny corner bevel.
        // Low roof edges and irregular peaked/scalloped centers change the
        // cross section along and around the entire passage.
        double drop=size.Y*(.26+.40*n.Joint)*radial*radial;
        double roof=y-size.Y-(.20+1.25*n.Roof*n.Roof+.45*n.Detail+.40*n.Joint*n.Joint)*HeightScale(size,room)+drop;
        double bevel=.18+.50*n.Joint;
        double blend=Math.Max(bevel-Math.Abs(side-roof),0);
        double surface=Math.Max(side,roof)+blend*blend/(4*bevel);
        double floor=FloorLimit(size,room)*n.Detail*FloorMask(radius,size,room);
        return Math.Max(floor-y,surface);
    }

    internal static void Bounds(double radius,double y,Vector2 size,out double low,out double high,bool room=false)
    {
        double widthScale=WidthScale(size,room),heightScale=HeightScale(size,room);
        double baseWidth=size.X*Taper(y,size.Y);
        double narrow=baseWidth+.10*widthScale,wide=baseWidth+MaximumWidthExpansion*widthScale;
        double near=Math.Min(1,radius/Math.Max(.1,wide)),far=Math.Min(1,radius/Math.Max(.1,narrow));
        low=Math.Max(-y,Math.Max(radius-wide,y-size.Y-MaximumHeightExpansion*heightScale+
            size.Y*.26*near*near))-.002;
        high=Math.Max(FloorLimit(size,room)*FloorMask(radius,size,room)-y,
            Math.Max(radius-narrow,y-size.Y-.20*heightScale+size.Y*.66*far*far)+.17)+.002;
    }

    // Local volumetric distortion is proportional to the smaller aperture.
    // Unlike the older large global warp it cannot move a chamber away from
    // its guaranteed connecting floor. The signed, multi-scale field creates
    // concave cuts and projecting ribs rather than merely inflating a sphere.
    internal static double VolumeOffset(Vector2 size,Noise n)
        =>Math.Min(size.X,size.Y)*(.32*(n.Wall-.5)+.18*(n.Roof-.5)+
            .12*(n.Detail-.5)+.10*(n.Joint-.5));
}
