using Godot;
using System;
using System.Collections.Generic;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Caves;

/// <summary>Version and finite influence contract for the traversable cave
/// foundation. Local and regional compilation retain exactly the same complete
/// features; a local query never substitutes temporary geological shapes.</summary>
internal static class CaveTraversalPlan
{
    internal const int AlgorithmRevision=3;
    internal const float RegionMetres=1536;
    internal const float RegionalInfluenceMetres=256;
    internal const float ConnectionBandMetres=320;

    internal static Vector2I[] LocalAffectedRegions(Vector3I cell,float halo=4)
    {
        if(!float.IsFinite(halo)||halo<0||halo>128)throw new ArgumentOutOfRangeException(nameof(halo));
        double lowX=(double)cell.X*64-halo-ConnectionBandMetres;
        double lowZ=(double)cell.Z*64-halo-ConnectionBandMetres;
        double highX=((double)cell.X+1)*64+halo+ConnectionBandMetres;
        double highZ=((double)cell.Z+1)*64+halo+ConnectionBandMetres;
        int firstX=(int)Math.Floor(lowX/RegionMetres),firstZ=(int)Math.Floor(lowZ/RegionMetres);
        int lastX=(int)Math.Floor(highX/RegionMetres),lastZ=(int)Math.Floor(highZ/RegionMetres);
        var result=new List<Vector2I>(9);
        for(int x=firstX;x<=lastX;x++)for(int z=firstZ;z<=lastZ;z++)result.Add(new Vector2I(x,z));
        return result.ToArray();
    }

    internal static bool FitsOwner(CaveField field,int first,Vector2I owner)
    {
        double lowX=(double)owner.X*RegionMetres-RegionalInfluenceMetres;
        double highX=((double)owner.X+1)*RegionMetres+RegionalInfluenceMetres;
        double lowZ=(double)owner.Y*RegionMetres-RegionalInfluenceMetres;
        double highZ=((double)owner.Y+1)*RegionMetres+RegionalInfluenceMetres;
        for(int feature=first;feature<field.Begins.Count;feature++)
        {
            var a=field.Begins[feature];var b=field.Ends[feature];var size=field.Dimensions[feature];
            double radius=size.X+CaveField.IndexPadding(size,field.Kinds[feature],field.Styles[feature]);
            if(Math.Min(a.X,b.X)-radius<lowX||Math.Max(a.X,b.X)+radius>highX||
                Math.Min(a.Z,b.Z)-radius<lowZ||Math.Max(a.Z,b.Z)+radius>highZ)return false;
        }
        return true;
    }

    internal static bool FitsConnection(Vector2I first,Vector2I second,Vector3[] points,float radius)
    {
        if(Math.Abs((long)first.X-second.X)+Math.Abs((long)first.Y-second.Y)!=1||radius<0||radius>=ConnectionBandMetres)return false;
        bool xBoundary=first.X!=second.X;
        double boundary=(xBoundary?Math.Max(first.X,second.X):Math.Max(first.Y,second.Y))*RegionMetres;
        double alongLow=(xBoundary?first.Y:first.X)*RegionMetres-ConnectionBandMetres;
        double alongHigh=alongLow+RegionMetres+2*ConnectionBandMetres;
        foreach(var p in points)
        {
            double along=xBoundary?p.Z:p.X;
            if(Math.Abs((xBoundary?p.X:p.Z)-boundary)+radius>ConnectionBandMetres||
                along-radius<alongLow||along+radius>alongHigh)return false;
        }
        return true;
    }

    internal static bool FitsMetadata(D region)
    {
        var owner=region["id"].AsVector2I();
        double lowX=(double)owner.X*RegionMetres-RegionalInfluenceMetres;
        double highX=((double)owner.X+1)*RegionMetres+RegionalInfluenceMetres;
        double lowZ=(double)owner.Y*RegionMetres-RegionalInfluenceMetres;
        double highZ=((double)owner.Y+1)*RegionMetres+RegionalInfluenceMetres;
        // Thermal fields affect ice and material state, so their finite reach
        // is part of authoritative geometry ownership too.
        foreach(var raw in CaveField.Arr(region,"cave_thermal_sources"))
        {
            var source=raw.AsGodotDictionary();var p=source["point"].AsVector3();
            double radius=CaveField.Num(source,"radius");
            if(p.X-radius<lowX||p.X+radius>highX||p.Z-radius<lowZ||p.Z+radius>highZ)return false;
        }
        return true;
    }

    /// <summary>Filters complete records using conservative bounds. It retains
    /// all nodes/biome metadata because distance-based biome attribution must
    /// not change with the queried chunk. Geometric rooms are bounded by their
    /// own footprints separately by the native compiler.</summary>
    internal static D Slice(D region,Aabb cellBounds)
    {
        if(!CaveField.Flag(region,"traversability_first"))throw new ArgumentException("Local slicing requires the traversable cave revision",nameof(region));
        var result=region.Duplicate();var selected=new A();
        foreach(var raw in CaveField.Arr(region,"edges"))
        {
            var edge=raw.AsGodotDictionary();var points=edge["points"].AsVector3Array();
            float width=(float)Math.Max(CaveField.Num(edge,"half_width"),CaveField.Num(edge,"admission_half_width"));
            float room=(float)Math.Max(CaveField.Num(edge,"headroom"),CaveField.Num(edge,"admission_headroom"));
            // Includes the complete signed scalar band, support underside and
            // endpoint extrapolation used by the production spatial index.
            float pad=24+Math.Max(width,room);
            bool intersects=false;
            for(int i=1;i<points.Length&&!intersects;i++)
            {
                var low=points[i-1].Min(points[i])-Vector3.One*pad;
                var high=points[i-1].Max(points[i])+new Vector3(pad,room+pad,pad);
                intersects=new Aabb(low,high-low).Intersects(cellBounds);
            }
            if(intersects)selected.Add(edge);
        }
        result["edges"]=selected;result["local_compilation_bounds"]=cellBounds;
        return result;
    }
}
