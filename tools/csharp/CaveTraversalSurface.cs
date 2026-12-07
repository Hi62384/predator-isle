using Godot;
using System;
using System.Collections.Generic;
using PredatorIsle.Caves;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

/// <summary>Production scalar composition for complete traversal checks.
/// Interior checks retain cave-only geometry elsewhere; walking into daylight
/// uses the same one-metre canonical terrain band, two-metre interior and
/// portal fillet as an entry job.
/// No route/node label changes a sampled sign or suppresses a collision test.</summary>
internal sealed class CaveTraversalSurface:IDisposable
{
    private readonly CaveSurfaceContext surface=new();
    internal PortalCaveField Field {get;}
    internal int SurfaceColumns {get;}
    internal CaveTraversalSurface(CaveField original,IEnumerable<D> routes,Action<bool,string> require)
    {
        surface.ConfigureCanonicalGrid(original.height);
        Field=new PortalCaveField{maximum_depth=original.maximum_depth,minimum_roof=original.minimum_roof,
            opening_rock_cover=0,include_surface_air=true,RoundEntrance=true,CanonicalBoundary=true,
            continuous_route_floors=original.continuous_route_floors,
            top_height=Callable.From<double,double,double>(surface.grid_height)};
        Field.AdoptGeometry(original.ShareGeometry(),original.height);
        using var columns=new D();
        foreach(var route in routes)
        {
            var points=route["points"].AsVector3Array();
            float margin=(float)route["half_width"].AsDouble()+4;
            double near=route["headroom"].AsDouble()+16;
            for(int i=1;i<points.Length;i++)
            {
                int steps=Math.Max(1,(int)Math.Ceiling(points[i-1].DistanceTo(points[i])/16));
                for(int step=0;step<=steps;step++)
                {
                    var p=points[i-1].Lerp(points[i],(float)step/steps);
                    double ground=original.ground_height(p);
                    require(double.IsFinite(ground),"Traversal surface has a non-finite terrain height");
                    if(ground-p.Y>near)continue;
                    int minX=(int)Math.Floor((p.X-margin)/64),maxX=(int)Math.Floor((p.X+margin)/64);
                    int minZ=(int)Math.Floor((p.Z-margin)/64),maxZ=(int)Math.Floor((p.Z+margin)/64);
                    for(int z=minZ;z<=maxZ;z++)for(int x=minX;x<=maxX;x++)columns[new Vector2I(x,z)]=true;
                }
            }
        }
        require(Field.measure_surface(columns),"Traversal surface columns exceed valid canonical terrain bounds");
        SurfaceColumns=columns.Count;
    }
    // An entrance job extracts its measured surface columns from one cell
    // below the minimum surface through the maximum surface. Ordinary deep
    // jobs explicitly clear canonical/daylight mode and use 6m opening cover.
    // Keep the oracle on those same production paths instead of forcing the
    // portal extractor (and its crossing refinement) through the entire cave.
    internal static T WithCellMode<T>(CaveField field,Vector3I key,Func<T> build)
    {
        if(field is not PortalCaveField {CanonicalBoundary:true,include_surface_air:true} portal)return build();
        if(IsCanonicalCell(field,key))return build();
        double cover=portal.opening_rock_cover;var top=portal.top_height;
        try
        {
            portal.CanonicalBoundary=false;portal.include_surface_air=false;portal.opening_rock_cover=6;portal.top_height=default;
            return build();
        }
        finally{portal.CanonicalBoundary=true;portal.include_surface_air=true;portal.opening_rock_cover=cover;portal.top_height=top;}
    }
    internal static bool IsCanonicalCell(CaveField field,Vector3I key)
    {
        if(field is not PortalCaveField {CanonicalBoundary:true,include_surface_air:true} portal)return false;
        var column=new Vector2I(key.X,key.Z);
        if(portal.HasSurfaceColumn(column)&&portal.surface_limits.TryGetValue(column,out var raw))
        {
            var limits=raw.AsVector2();
            return key.Y>=Math.Floor(limits.X/64d)-1&&key.Y<=Math.Floor(limits.Y/64d);
        }
        return false;
    }
    internal static A BuildCollisionCell(CaveField field,CaveMesher mesher,Vector3I key)
        =>WithCellMode(field,key,()=>mesher.build(field,key,2));
    public void Dispose(){Field.Dispose();surface.Dispose();}
}
