using Godot;
using System;

namespace PredatorIsle.Animals;

/// <summary>Low-frequency rest-space coat masks. Colors follow skinning, are
/// continuous across duplicated UV-seam vertices and never displace geometry.</summary>
public static class AnimalRegionalCoat
{
    private static float Smooth(float lo,float hi,float value)
    {
        float t=Math.Clamp((value-lo)/(hi-lo),0,1);return t*t*(3-2*t);
    }
    public static float Shade(AnimalMorph morph,AnimalRegionPattern pattern,Vector3 point)
    {
        var box=morph.Bounds;var center=box.GetCenter();var extent=box.Size;
        float y=Math.Clamp((point.Y-box.Position.Y)/Math.Max(extent.Y,.00001f),0,1);
        float s=(morph.LongZ?point.X-center.X:point.Z-center.Z)/Math.Max((morph.LongZ?extent.X:extent.Z)*.5f,.00001f);
        float a=(morph.LongZ?point.Z-center.Z:point.X-center.X)/Math.Max((morph.LongZ?extent.Z:extent.X)*.5f,.00001f);
        float axial=1-Smooth(.50f,.94f,Math.Abs(a));
        float upper=Smooth(.45f,.78f,y);
        float torso=1-Smooth(.55f,1,Math.Abs(s));
        float strength=pattern switch
        {
            AnimalRegionPattern.Saddle=>.23f*axial*upper,
            AnimalRegionPattern.DarkLegs=>.20f*(1-Smooth(.20f,.45f,y))*Smooth(.16f,.42f,Math.Abs(s)),
            AnimalRegionPattern.DorsalStripe=>.27f*axial*upper*(1-Smooth(.12f,.34f,Math.Abs(s))),
            AnimalRegionPattern.CrossBands=>.24f*upper*axial*torso*
                Smooth(.1f,.75f,MathF.Cos(a*3.5f*MathF.PI)),
            _=>0
        };
        return 1-Math.Clamp(strength,0,.30f);
    }
}
