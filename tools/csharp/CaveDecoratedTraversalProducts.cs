using Godot;
using System;
using System.Collections.Generic;
using PredatorIsle.Caves;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

/// <summary>The actual production decoration collision products for route
/// acceptance. Rock triangles are extracted independently by the ray cache;
/// these are the same formation vertices and biome collision faces attached
/// by CaveWorkload and CaveFeatureRenderer, without a visual-only substitute.</summary>
internal sealed class CaveDecoratedTraversalProducts:IDisposable
{
    private readonly CaveField field;
    private readonly A regions;
    private readonly Resource registry;
    private readonly long seed;
    private readonly double density;
    private readonly Action<bool,string> require;
    private readonly CaveFormations formations=new();
    private readonly CaveBiomeFeatures features=new();
    private readonly CaveSeepageBasins basins=new();
    private readonly HashSet<Vector3I> observed=new();
    private readonly D kinds=new();
    private int decoratedCells;
    private long formationTriangles,biomeTriangles;

    internal CaveDecoratedTraversalProducts(CaveField field,A regions,long seed,Resource configuration,Action<bool,string> require)
    {
        this.field=field;this.regions=regions;this.seed=seed;this.require=require;
        density=configuration.Get("formation_density").AsDouble();
        registry=configuration.Get("biome_regions").As<Resource>();
    }

    internal Vector3[] Build(Vector3I key)=>CaveTraversalSurface.WithCellMode(field,key,()=>BuildProduct(key));
    private Vector3[] BuildProduct(Vector3I key)
    {
        var vertices=new List<Vector3>();
        var owner=new Vector2I((int)Math.Floor(key.X/24d),(int)Math.Floor(key.Z/24d));
        int style=0;
        foreach(var value in regions)
        {
            var region=value.AsGodotDictionary();
            if(region["id"].AsVector2I()==owner){style=region.TryGetValue("geology",out var g)?g.AsInt32():0;break;}
        }
        using var detail=formations.build(field,key,seed,style,density);
        var arrays=detail["arrays"].AsGodotArray();
        if(arrays.Count>0)vertices.AddRange(arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array());
        int rockCount=vertices.Count;
        using var water=basins.water_cell(regions,field,key);
        using var product=features.build(field,key,seed,regions,registry,water);
        require(product["valid"].AsBool(),"Actual biome decoration collision product rejected at "+key);
        bool first=observed.Add(key);
        foreach(var value in product["batches"].AsGodotArray())
        {
            var batch=value.AsGodotDictionary();
            var faces=batch.TryGetValue("collision_faces",out var collision)?collision.AsVector3Array():
                batch["arrays"].AsGodotArray()[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            vertices.AddRange(faces);
            if(first&&faces.Length>0)
            {
                string kind=batch["biome_id"].AsString()+":"+batch["kind"].AsString();
                kinds[kind]=(kinds.TryGetValue(kind,out var total)?total.AsInt64():0)+faces.Length/3;
            }
        }
        require(vertices.Count%3==0,"Decoration collision product is not a triangle list at "+key);
        // Ray queries include every adjacent owner. Verify that this finite
        // influence bound covers the actual generated products, including
        // large crystals and formations extending outside their owner cell.
        bool bounded=true;
        foreach(var p in vertices)
            if(!p.IsFinite()||p.X< -64||p.X>128||p.Y< -64||p.Y>128||p.Z< -64||p.Z>128){bounded=false;break;}
        require(bounded,"Decoration collision geometry exceeds the tested adjacent-owner reach at "+key);
        if(first)
        {
            if(vertices.Count>0)decoratedCells++;
            formationTriangles+=rockCount/3;biomeTriangles+=(vertices.Count-rockCount)/3;
        }
        return vertices.ToArray();
    }

    internal D Measurements()=>new(){["unique_owner_cells"]=observed.Count,["nonempty_owner_cells"]=decoratedCells,
        ["geological_collision_triangles"]=formationTriangles,["biome_collision_triangles"]=biomeTriangles,["biome_kinds"]=kinds.Duplicate(),
        ["formation_density"]=density,["adjacent_owner_reach_m"]=64,
        ["scope"]="Production formation vertices and specialized biome collision faces, including geometry crossing chunk ownership boundaries; decorative liquid surfaces without physical collision remain excluded by their production collision contract."};

    public void Dispose(){formations.Dispose();features.Dispose();basins.Dispose();kinds.Dispose();}
}
