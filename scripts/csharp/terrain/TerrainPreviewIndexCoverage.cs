using System;

namespace PredatorIsle.Terrain;

/// <summary>
/// Remove a preview triangle only if every closed base-cell envelope it can
/// intersect is hidden. Keep boundary triangles for the shader's exact mask,
/// including one-cell ties at lattice knots. Never change the raw numerical
/// lattice, collision, water, or material data.
/// </summary>
internal static class TerrainPreviewIndexCoverage
{
    // Null means the complete original index buffer remains necessary.
    internal static int[]? Clip(TerrainRingTopology.Grid grid,int span,ReadOnlySpan<bool> owns)
    {
        if(span<1||span>25||owns.Length!=span*span)throw new ArgumentException("Invalid preview ownership mask.");
        int width=span+1;
        Span<int> prefix=stackalloc int[width*width];prefix.Clear();
        for(int z=0;z<span;z++)for(int x=0;x<span;x++)
        {
            int i=(z+1)*width+x+1;
            prefix[i]=(owns[z*span+x]?1:0)+prefix[i-1]+prefix[i-width]-prefix[i-width-1];
        }
        if(prefix[^1]==span*span)return null;
        var axis=grid.Axis.Span;var indices=grid.Indices.Span;int row=axis.Length,d=grid.Denominator;
        var retained=new int[indices.Length];int count=0;
        for(int i=0;i<indices.Length;i+=3)
        {
            int a=indices[i],b=indices[i+1],c=indices[i+2];
            int x0=Math.Min(axis[a%row],Math.Min(axis[b%row],axis[c%row]));
            int x1=Math.Max(axis[a%row],Math.Max(axis[b%row],axis[c%row]));
            int z0=Math.Min(axis[a/row],Math.Min(axis[b/row],axis[c/row]));
            int z1=Math.Max(axis[a/row],Math.Max(axis[b/row],axis[c/row]));
            int minX=Math.Max(0,(x0*span-1)/d),maxX=Math.Min(span-1,x1*span/d);
            int minZ=Math.Max(0,(z0*span-1)/d),maxZ=Math.Min(span-1,z1*span/d);
            // The closed envelope can include cells touched only at a vertex
            // or edge. That conservatism prevents dropping a visible pixel
            // through GPU float rounding at a world-cell boundary.
            int covered=prefix[(maxZ+1)*width+maxX+1]-prefix[minZ*width+maxX+1]-
                prefix[(maxZ+1)*width+minX]+prefix[minZ*width+minX];
            if(covered==0)continue;
            retained[count++]=a;retained[count++]=b;retained[count++]=c;
        }
        if(count==indices.Length)return null;
        Array.Resize(ref retained,count);return retained;
    }

    // Different world cells cannot occupy the same wrapped texture texel.
    // Actual spatial overlap (e.g. a 160 m preview inside an 800 m preview)
    // is intentional and has a single world-cell identity.
    internal static bool Aliases(int ax,int az,int aSpan,int bx,int bz,int bSpan,int period)
    {
        bool Overlap(long a,int aw,long b,int bw)=>a<b+bw&&b<a+aw;
        int Mod(int value)=>((value%period)+period)%period;
        bool Wrapped(int a,int aw,int b,int bw)
        {
            int x=Mod(a),y=Mod(b);
            return Overlap(x,aw,y,bw)||Overlap(x,aw,y-period,bw)||Overlap(x,aw,y+period,bw);
        }
        bool same=Overlap(ax,aSpan,bx,bSpan)&&Overlap(az,aSpan,bz,bSpan);
        return !same&&Wrapped(ax,aSpan,bx,bSpan)&&Wrapped(az,aSpan,bz,bSpan);
    }
}
