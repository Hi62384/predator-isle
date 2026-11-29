using Godot;
using System;

namespace PredatorIsle.Terrain;

/// <summary>Derivatives of the actual distant visual surface. Fifth-boundary knots
/// make the grid nonuniform; use quadratic divided differences instead of
/// assuming constant spacing. Near terrain retains canonical one-metre probes.</summary>
internal static class TerrainDistantNormals
{
    internal readonly record struct Stencil(int A,int B,int C,double InverseLeft,double InverseRight,double SecondScale,double SlopeOffset)
    {
        internal (double Slope,double Second) Evaluate(double a,double b,double c)
        {
            double left=(b-a)*InverseLeft;
            double right=(c-b)*InverseRight;
            double second=(right-left)*SecondScale;
            return(left+second*SlopeOffset,second);
        }
    }
    internal static Stencil[] Create(ReadOnlySpan<int> axis,double scale)
    {
        if(axis.Length<2||!double.IsFinite(scale)||scale<=0)throw new ArgumentException("Invalid distant lattice.");
        var result=new Stencil[axis.Length];
        if(axis.Length==2)
        {
            double inverse=1/((axis[1]-axis[0])*scale);
            Array.Fill(result,new Stencil(0,1,1,inverse,0,0,0));
            return result;
        }
        for(int i=0;i<axis.Length;i++)
        {
            int a=Math.Clamp(i-1,0,axis.Length-3),b=a+1,c=a+2;
            double left=(axis[b]-axis[a])*scale,right=(axis[c]-axis[b])*scale;
            result[i]=new Stencil(a,b,c,1/left,1/right,2/(left+right),
                (axis[i]-axis[a])*scale-left*.5);
        }
        return result;
    }
    internal static (Vector3 Normal,double Curvature) At(Vector3[] vertices,Stencil[] stencils,int x,int z,double footprint)
    {
        int row=stencils.Length;
        var sx=stencils[x];var sz=stencils[z];
        var dx=sx.Evaluate(vertices[z*row+sx.A].Y,vertices[z*row+sx.B].Y,vertices[z*row+sx.C].Y);
        var dz=sz.Evaluate(vertices[sz.A*row+x].Y,vertices[sz.B*row+x].Y,vertices[sz.C*row+x].Y);
        return(new Vector3((float)-dx.Slope,1,(float)-dz.Slope).Normalized(),
            footprint*(dx.Second+dz.Second));
    }
}
