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
    private static double Fade(double t)=>t*t*(3-2*t);
    private static double Lerp(double a,double b,double t)=>a+(b-a)*t;
}
