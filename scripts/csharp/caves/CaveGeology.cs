using Godot;
using System;

namespace PredatorIsle.Caves;

/// <summary>Deterministic coherent world-space geology. No periodic room IDs,
/// mutable RNG, or dense lattice allocation. The same spatial sample is
/// independent of the worker, discovery order and region ownership.</summary>
internal static class CaveGeology
{
    internal static double Hash(long x,long y,long z,long seed)
    {
        ulong h=unchecked((ulong)x*0x9e3779b185ebca87UL^(ulong)y*0xc2b2ae3d27d4eb4fUL^(ulong)z*0x165667b19e3779f9UL^(ulong)seed);
        h^=h>>30;h=unchecked(h*0xbf58476d1ce4e5b9UL);
        h^=h>>27;h=unchecked(h*0x94d049bb133111ebUL);h^=h>>31;
        return (h>>11)*(1.0/9007199254740992.0);
    }
    internal static double Sample(Vector3 point,long seed,double scale)
    {
        double x=point.X/scale,y=point.Y/scale,z=point.Z/scale;
        long ix=(long)Math.Floor(x),iy=(long)Math.Floor(y),iz=(long)Math.Floor(z);
        double u=Fade(x-ix),v=Fade(y-iy),w=Fade(z-iz);
        return Lerp(Lerp(Lerp(Hash(ix,iy,iz,seed),Hash(ix+1,iy,iz,seed),u),Lerp(Hash(ix,iy+1,iz,seed),Hash(ix+1,iy+1,iz,seed),u),v),
            Lerp(Lerp(Hash(ix,iy,iz+1,seed),Hash(ix+1,iy,iz+1,seed),u),Lerp(Hash(ix,iy+1,iz+1,seed),Hash(ix+1,iy+1,iz+1,seed),u),v),w);
    }
    internal readonly record struct Rock(double Solubility,double Discharge,double Fracture,
        double Bedding,Vector3 Grain)
    {
        internal double Dissolution => Solubility*(.35+.65*Discharge);
    }

    internal static Rock At(Vector3 position,long seed)
    {
        // Regional lithology and local fracture corridors evolve independently.
        // Warping these coordinates avoids axis-aligned cell walls in the growth field.
        var warped=position+new Vector3(
            (float)(Sample(position,seed+11,220)-.5),
            (float)(Sample(position,seed+23,185)-.5),
            (float)(Sample(position,seed+37,250)-.5))*78;
        double lithology=Sample(warped,seed+71,310);
        double soluble=.7*lithology+.3*Sample(warped,seed+72,83);
        double flow=Sample(new Vector3(warped.X,warped.Y*2.3f,warped.Z),seed+83,168);
        double fracture=1-Math.Abs(2*Sample(warped,seed+103,79)-1);
        double bedding=Sample(new Vector3(warped.X*.38f,warped.Y*2.8f,warped.Z*.38f),seed+127,119);
        double bearing=Sample(warped,seed+151,280)*Math.Tau;
        float dip=(float)((Sample(warped,seed+173,150)-.5)*.94);
        return new Rock(soluble,flow,fracture,bedding,
            new Vector3((float)Math.Cos(bearing),dip,(float)Math.Sin(bearing)).Normalized());
    }

    private static double Fade(double t)=>t*t*(3-2*t);
    private static double Lerp(double a,double b,double t)=>a+(b-a)*t;
}
