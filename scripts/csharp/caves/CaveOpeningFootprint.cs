using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Caves;

/// <summary>Runtime surface reservations derived from immutable geological
/// primitives. Canonical maps and baked entrance payloads keep their identities.</summary>
internal static class CaveOpeningFootprint
{
    private const double MeshSupport=4;
    private const double WallAmplitude=.12;
    // The natural nearest-two union can subtract .5 m. The portal union may
    // affect terrain wherever the cave scalar is below its full 2 m width,
    // not just its maximum .5 m vertical displacement.
    private const double ScalarBand=PortalCaveField.EntranceFillet+
        CaveFieldEvaluation.NaturalFilletBound+WallAmplitude;

    internal static D Columns(D mouth,A regions)
    {
        var canonical=mouth.TryGetValue("columns",out var held)?held.AsGodotDictionary():BoundsColumns(mouth);
        if(!mouth.TryGetValue("natural_surface_opening",out var natural)||!natural.AsBool()||
            !TryVolumes(mouth,regions,out var volumes))return canonical;
        var influence=Columns(volumes);
        if(influence.Count==0)return canonical;
        // The serialized columns define the existing portal cut. Optimize
        // within that domain: remove only columns proved outside the complete
        // influence envelope. Expanding the cut to the envelope's theoretical
        // outer bound would change existing openings and discard valid bakes.
        var result=new D();
        foreach(var column in canonical.Keys)if(influence.ContainsKey(column))result[column]=true;
        return result.Count>0&&result.Count<canonical.Count?result:canonical;
    }

    internal static bool TryVolumes(D mouth,A regions,out CaveErosionPlan.Volume[] volumes)
    {
        volumes=Array.Empty<CaveErosionPlan.Volume>();
        if(!mouth.TryGetValue("region",out var id)||!mouth.ContainsKey("bounds")||!mouth.ContainsKey("point"))return false;
        foreach(var raw in regions)
        {
            var region=raw.AsGodotDictionary();
            if(!region.TryGetValue("id",out var regionId)||regionId.AsVector2I()!=id.AsVector2I()||
                !region.TryGetValue("natural_surface_openings",out var openingsValue)||
                !region.TryGetValue("geological_volumes",out var allVolumes))continue;
            var openings=openingsValue.AsGodotArray();int selected=-1;
            for(int i=0;i<openings.Count;i++)
            {
                var opening=openings[i].AsGodotDictionary();
                if(!opening.TryGetValue("point",out var point)||point.AsVector3()!=mouth["point"].AsVector3()||
                    !opening.TryGetValue("bounds",out var bounds)||bounds.AsAabb()!=mouth["bounds"].AsAabb())continue;
                if(selected>=0)return false;
                selected=i;
            }
            if(selected<0)return false;
            var sweeps=allVolumes.AsGodotArray().Select(value=>value.AsGodotDictionary())
                .Where(value=>value.TryGetValue("kind",out var kind)&&kind.AsInt32()==7).ToArray();
            // Current geological serialization appends the same two sweeps
            // per opening in the same order. Verify that relationship instead
            // of guessing a nearby primitive or adding cache-format metadata.
            if(sweeps.Length!=openings.Count*2||
                !Read(sweeps[selected*2],out var first)||!Read(sweeps[selected*2+1],out var second)||
                first.B!=second.A||first.Bounds.Merge(second.Bounds).Grow(CaveGeologicalSurface.AxisBound+4)!=mouth["bounds"].AsAabb())return false;
            volumes=new[]{first,second};return true;
        }
        return false;
    }

    private static bool Read(D value,out CaveErosionPlan.Volume volume)
    {
        volume=default;
        if(!value.ContainsKey("a")||!value.ContainsKey("b")||!value.ContainsKey("radius")||!value.ContainsKey("height")||
            value.ContainsKey("section_bed")||value.ContainsKey("section_aperture"))return false;
        var a=value["a"].AsVector3();var b=value["b"].AsVector3();
        float radius=(float)value["radius"].AsDouble(),height=(float)value["height"].AsDouble();
        if(!a.IsFinite()||!b.IsFinite()||!float.IsFinite(radius)||!float.IsFinite(height)||radius<=0||height<=0||
            !CaveField.FitsSpatialIndex(a,b,new(radius,height),7,8))return false;
        volume=new(a,b,radius,height,default,0);return true;
    }

    internal static D Columns(ReadOnlySpan<CaveErosionPlan.Volume> volumes)
    {
        var selected=new HashSet<Vector2I>();
        foreach(var volume in volumes)
        {
            // A scalar offset on an anisotropic metric sweep grows its X/Z
            // projection by radius/min(radius,height). Warp is independently
            // bounded on each axis, so grow the rectangle rather than adding
            // an unnecessarily large circular warp radius. A two-sample halo
            // retains shared-edge normals and relaxed mesh support.
            double radius=volume.Radius*(1+ScalarBand/Math.Min(volume.Radius,volume.Height));
            double pad=CaveGeologicalSurface.AxisBound+MeshSupport+.01;
            int firstX=(int)Math.Floor((Math.Min(volume.A.X,volume.B.X)-radius-pad)/64);
            int lastX=(int)Math.Floor((Math.Max(volume.A.X,volume.B.X)+radius+pad)/64);
            int firstZ=(int)Math.Floor((Math.Min(volume.A.Z,volume.B.Z)-radius-pad)/64);
            int lastZ=(int)Math.Floor((Math.Max(volume.A.Z,volume.B.Z)+radius+pad)/64);
            if((long)(lastX-firstX+1)*(lastZ-firstZ+1)>4096)return new();
            for(int z=firstZ;z<=lastZ;z++)for(int x=firstX;x<=lastX;x++)
                if(SegmentRectangleDistanceSquared(volume.A.X,volume.A.Z,volume.B.X,volume.B.Z,
                    x*64.0-pad,z*64.0-pad,(x+1)*64.0+pad,(z+1)*64.0+pad)<=radius*radius)
                    selected.Add(new(x,z));
        }
        var result=new D();
        foreach(var column in selected.OrderBy(p=>p.Y).ThenBy(p=>p.X))result[column]=true;
        return result;
    }

    internal static double SegmentRectangleDistanceSquared(double ax,double az,double bx,double bz,
        double x0,double z0,double x1,double z1)
    {
        double dx=bx-ax,dz=bz-az,low=0,high=1;
        bool Slab(double origin,double direction,double minimum,double maximum)
        {
            if(direction==0)return origin>=minimum&&origin<=maximum;
            double a=(minimum-origin)/direction,b=(maximum-origin)/direction;
            if(a>b)(a,b)=(b,a);
            low=Math.Max(low,a);high=Math.Min(high,b);return low<=high;
        }
        if(Slab(ax,dx,x0,x1)&&Slab(az,dz,z0,z1))return 0;
        double PointRectangle(double x,double z)
        {double a=x-Math.Clamp(x,x0,x1),b=z-Math.Clamp(z,z0,z1);return a*a+b*b;}
        double Corner(double x,double z)
        {
            double length=dx*dx+dz*dz;
            double t=length==0?0:Math.Clamp(((x-ax)*dx+(z-az)*dz)/length,0,1);
            double a=x-ax-dx*t,b=z-az-dz*t;return a*a+b*b;
        }
        return Math.Min(Math.Min(PointRectangle(ax,az),PointRectangle(bx,bz)),
            Math.Min(Math.Min(Corner(x0,z0),Corner(x0,z1)),Math.Min(Corner(x1,z0),Corner(x1,z1))));
    }

    private static D BoundsColumns(D mouth)
    {
        var result=new D();if(!mouth.TryGetValue("bounds",out var raw))return result;
        var bounds=raw.AsAabb();
        int x0=Mathf.FloorToInt(bounds.Position.X/64),x1=Mathf.FloorToInt(bounds.End.X/64);
        int z0=Mathf.FloorToInt(bounds.Position.Z/64),z1=Mathf.FloorToInt(bounds.End.Z/64);
        for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++)result[new Vector2I(x,z)]=true;
        return result;
    }

    internal static A? CachedCells(A cells,D bakedColumns,D reservedColumns)
    {
        if(!reservedColumns.Keys.All(bakedColumns.ContainsKey))return null;
        if(reservedColumns.RecursiveEqual(bakedColumns))return cells;
        var result=new A();var found=new HashSet<Vector2I>();
        foreach(var raw in cells)
        {
            var cell=raw.AsGodotDictionary();var key=cell["key"].AsVector3I();var column=new Vector2I(key.X,key.Z);
            if(!reservedColumns.ContainsKey(column))continue;
            result.Add(raw);found.Add(column);
        }
        // An incomplete bake cannot become a proof of a complete mouth.
        return reservedColumns.Keys.All(key=>found.Contains(key.AsVector2I()))?result:null;
    }
}
