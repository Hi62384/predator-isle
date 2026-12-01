using Godot;
using System;

namespace PredatorIsle.Terrain;

/// <summary>Canonical material slope travels with drainage in the existing
/// float32 UV2 lane. Decode before interpolation, including cave parent lookup.
/// Nonnegative legacy drainage and the mountain-specific positive 24-bit
/// encoding remain readable. No material atlas or extra height probes.</summary>
internal static class TerrainMaterialShape
{
    private const int Maximum=4095,Base=4096;
    internal static float Encode(double drainage,double normalY)
    {
        if(!double.IsFinite(drainage)||!double.IsFinite(normalY))throw new ArgumentOutOfRangeException(nameof(drainage));
        int a=(int)Math.Round(Math.Clamp(drainage,0,1)*Maximum,MidpointRounding.AwayFromZero);
        int b=(int)Math.Round(Math.Clamp(normalY,0,1)*Maximum,MidpointRounding.AwayFromZero);
        return -1f-(a+b*Base);
    }
    internal static (float Drainage,float NormalY) Decode(float value)
    {
        if(value>=0)return(value,-1);
        int packed=(int)(-value-1);
        return((packed%Base)/(float)Maximum,(packed/Base)/(float)Maximum);
    }
    internal static (float NormalY,double Curvature) At(TerrainRingMeshGeometry.Sample[] source,
        TerrainDistantNormals.Stencil[] stencils,int x,int z)
    {
        int row=stencils.Length;var sx=stencils[x];var sz=stencils[z];
        var dx=sx.Evaluate(source[z*row+sx.A].Height,source[z*row+sx.B].Height,source[z*row+sx.C].Height);
        var dz=sz.Evaluate(source[sz.A*row+x].Height,source[sz.B*row+x].Height,source[sz.C*row+x].Height);
        return(new Vector3((float)-dx.Slope,1,(float)-dz.Slope).Normalized().Y,dx.Second+dz.Second);
    }
}
