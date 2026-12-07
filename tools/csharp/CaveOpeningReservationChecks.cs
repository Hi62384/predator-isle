using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using PredatorIsle.Caves;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

internal static class CaveOpeningReservationChecks
{
    internal static D Run(Action<bool,string> require)
    {
        using var work=new CaveWorkload();using var ground=new CaveDiscoveryFixture();
        var fixtures=new[]{
            new[]{Volume(new(8,170,8),new(128,190,120),12,12),Volume(new(128,190,120),new(264,208,248),18,16)},
            new[]{Volume(new(-420,170,-365),new(-280,192,-245),14,9),Volume(new(-280,192,-245),new(-156,208,-112),20,14)},
            new[]{Volume(new(62,184,62),new(68,195,65),59.28f,6),Volume(new(68,195,65),new(74,210,69),76,7.2f)}
        };
        int affectedSamples=0;
        var rows=new A();
        for(int index=0;index<fixtures.Length;index++)
        {
            var volumes=fixtures[index];var bounds=volumes[0].Bounds.Merge(volumes[1].Bounds).Grow(CaveGeologicalSurface.AxisBound+4);
            var opening=new D{["point"]=new Vector3(volumes[1].B.X,200,volumes[1].B.Z),["bounds"]=bounds,
                ["natural_surface_opening"]=true};
            var mouth=opening.Duplicate();mouth["region"]=new Vector2I(index,0);
            var canonical=work.exposed_columns(mouth);mouth["columns"]=canonical;
            var region=new D{["id"]=new Vector2I(index,0),["natural_surface_openings"]=new A{opening},
                ["geological_volumes"]=new A(volumes.Select(v=>(Variant)new D{["a"]=v.A,["b"]=v.B,
                    ["radius"]=v.Radius,["height"]=v.Height,["kind"]=7}))};
            var regions=new A{region};byte[] before=GD.VarToBytes(new A{mouth,region});
            var reserved=CaveWorkload.FootprintColumns(mouth,regions);
            require(CaveOpeningFootprint.TryVolumes(mouth,regions,out var associated)&&
                associated.Select(v=>(v.A,v.B,v.Radius,v.Height)).SequenceEqual(volumes.Select(v=>(v.A,v.B,v.Radius,v.Height))),
                "Surface reservation guessed the wrong canonical opening sweeps.");
            var influence=CaveOpeningFootprint.Columns(associated);
            require(reserved.Keys.All(canonical.ContainsKey)&&
                canonical.Keys.Where(influence.ContainsKey).ToHashSet().SetEquals(reserved.Keys),
                "Runtime reservation expanded the canonical opening or removed an authorized column inside its influence envelope.");
            require(before.AsSpan().SequenceEqual(GD.VarToBytes(new A{mouth,region})),
                "Runtime reservation rewrote canonical cave metadata or cache identity.");
            if(index<2)require(reserved.Count<canonical.Count,
                "A narrow diagonal opening still reserved its entire bounding rectangle.");
            require(CaveWorkload.FootprintColumns(mouth,new A()).RecursiveEqual(canonical),
                "Unknown or legacy natural-opening geometry lost its conservative rectangle fallback.");
            foreach(bool stratified in new[]{false,true})foreach(long seed in new[]{17L,73921L})
            {
                using var field=new PortalCaveField{height=new Callable(ground,"_get_height"),include_surface_air=false,
                    opening_rock_cover=0,maximum_depth=-8000,GeologicalSeed=CaveGeologicalSurface.FoldSeed(seed),
                    StratigraphyEnabled=stratified};
                foreach(var volume in volumes)require(field.append_feature(volume.A,volume.B,new(volume.Radius,volume.Height),7,8),
                    "Reservation fixture exceeded the actual canonical field's spatial bounds.");
                for(float z=bounds.Position.Z-32;z<=bounds.End.Z+32;z+=8)
                for(float x=bounds.Position.X-32;x<=bounds.End.X+32;x+=8)
                foreach(float y in new[]{176f,188f,198f,200f})
                {
                    if(field.sample(new(x,y,z))>=PortalCaveField.EntranceFillet)continue;
                    affectedSamples++;
                    foreach(float dx in new[]{-4f,0,4f})foreach(float dz in new[]{-4f,0,4f})
                    {
                        var column=new Vector2I(Mathf.FloorToInt((x+dx)/64),Mathf.FloorToInt((z+dz)/64));
                        // Full-field containment remains an independent proof.
                        // The runtime mask additionally preserves every affected
                        // column within the existing canonical portal domain.
                        require(influence.ContainsKey(column),
                            "A warped/filleted natural opening or its mesh support escaped the complete influence envelope.");
                        if(canonical.ContainsKey(column))require(reserved.ContainsKey(column),
                            "Runtime optimization removed existing canonical opening geometry or mesh support.");
                    }
                }
            }
            rows.Add(new D{["fixture"]=index,["canonical_columns"]=canonical.Count,["reserved_columns"]=reserved.Count,
                ["complete_influence_columns"]=influence.Count});
            if(index==0)CheckCachedCells(canonical,reserved,require);
        }
        require(affectedSamples>1000,"Opening containment checks sampled too little actual canonical air.");
        // The closest points can lie on the interior of both segments; corner
        // distance alone would miss a long sweep crossing a column completely.
        require(CaveOpeningFootprint.SegmentRectangleDistanceSquared(-100,32,200,32,0,0,64,64)==0&&
            CaveOpeningFootprint.SegmentRectangleDistanceSquared(-100,-100,200,200,0,0,64,64)==0&&
            CaveOpeningFootprint.SegmentRectangleDistanceSquared(-10,0,-10,64,0,0,64,64)==100&&
            CaveOpeningFootprint.SegmentRectangleDistanceSquared(-3,-4,-3,-4,0,0,64,64)==25,
            "Surface reservation lost segment crossings, parallel edges or degenerate caps.");
        var production=SavedProduction(require);
        return new D{["fixtures"]=rows,["affected_canonical_field_samples"]=affectedSamples,["saved_production"]=production,
            ["scope"]="Complete influence-envelope containment across both warp modes and seeds; runtime reservations only shrink the existing canonical portal domain, preserving every authorized affected column, canonical map bytes and retained baked-cell payloads."};
    }

    private static CaveErosionPlan.Volume Volume(Vector3 a,Vector3 b,float radius,float height)=>new(a,b,radius,height,default,0);
    private static void CheckCachedCells(D canonical,D reserved,Action<bool,string> require)
    {
        require(reserved.Keys.All(canonical.ContainsKey),"Narrow cached-mouth fixture unexpectedly requires extra source columns.");
        var cells=new A();
        foreach(var raw in canonical.Keys)
        {
            var column=raw.AsVector2I();
            foreach(int y in new[]{1,2})cells.Add(new D{["key"]=new Vector3I(column.X,y,column.Y),
                ["groups"]=new D(),["collision_faces"]=new[]{new Vector3(column.X,y,column.Y)}});
        }
        byte[] original=GD.VarToBytes(cells);
        var retained=CaveOpeningFootprint.CachedCells(cells,canonical,reserved);
        require(retained is not null&&retained.Count==reserved.Count*2&&
            retained.All(value=>reserved.ContainsKey(new Vector2I(value.AsGodotDictionary()["key"].AsVector3I().X,
                value.AsGodotDictionary()["key"].AsVector3I().Z))),"Baked entrance filtering lost a retained vertical cell or kept an unrelated column.");
        require(original.AsSpan().SequenceEqual(GD.VarToBytes(cells)),"Filtering a cached mouth mutated its immutable payload.");
        foreach(var raw in retained!)
        {
            var key=raw.AsGodotDictionary()["key"].AsVector3I();
            var prior=cells.First(value=>value.AsGodotDictionary()["key"].AsVector3I()==key);
            require(GD.VarToBytes(prior).AsSpan().SequenceEqual(GD.VarToBytes(raw)),
                "Reusing a smaller entrance footprint changed retained mesh, material or collision bytes.");
        }
        var wider=reserved.Duplicate();wider[new Vector2I(10000,10000)]=true;
        require(CaveOpeningFootprint.CachedCells(cells,canonical,wider) is null,
            "A partial baked footprint falsely certified a larger runtime entrance.");
    }

    private static A SavedProduction(Action<bool,string> require)
    {
        var rows=new A();var seen=new HashSet<(Vector2I,Vector3)>();int matched=0,walking=0;
        bool traversalOnly=true;
        for(int z=-1;z<=1;z++)for(int x=-1;x<=1;x++)
        {
            string path=CaveWorkload.StartupMapPath(new(x,z));
            if(!ResourceLoader.Exists(path))continue;
            using var resource=ResourceLoader.Load<Resource>(path,"",ResourceLoader.CacheMode.Ignore);
            var encoded=resource.GetMeta("map").AsByteArray();var map=GD.BytesToVar(encoded).AsGodotDictionary();
            var regions=map["regions"].AsGodotArray();
            foreach(var item in regions)
            {
                var region=item.AsGodotDictionary();
                if(region["valid"].AsBool()&&(!region.TryGetValue("traversability_first",out var traversal)||!traversal.AsBool()))
                    traversalOnly=false;
            }
            foreach(var raw in map["entrances"].AsGodotArray())
            {
                var mouth=raw.AsGodotDictionary();
                if(!seen.Add((mouth["region"].AsVector2I(),mouth["point"].AsVector3())))continue;
                if(!mouth.TryGetValue("natural_surface_opening",out var natural)||!natural.AsBool())
                {
                    // Traversability-first layouts use walk-in access edges,
                    // not the earlier geology-first surface-failure sweeps.
                    var owner=regions.Select(item=>item.AsGodotDictionary())
                        .FirstOrDefault(region=>region["id"].AsVector2I()==mouth["region"].AsVector2I());
                    require(owner is not null&&owner["valid"].AsBool()&&mouth.ContainsKey("access"),
                        "Saved walk-in mouth has no valid authoritative owner or access edge.");
                    var edge=mouth["access"].AsGodotDictionary();
                    require(edge["entrance"].AsBool()&&edge["points"].AsVector3Array().Length>1&&
                        edge["points"].AsVector3Array()[0]==mouth["point"].AsVector3()&&
                        owner!["edges"].AsGodotArray().Any(item=>item.AsGodotDictionary().RecursiveEqual(edge)),
                        "Saved walk-in mouth lost its exact canonical access edge.");
                    var walkColumns=mouth["columns"].AsGodotDictionary();
                    require(walkColumns.Count>0&&CaveWorkload.FootprintColumns(mouth,regions).RecursiveEqual(walkColumns),
                        "A saved walk-in entrance lost its canonical reserved columns.");
                    walking++;
                    rows.Add(new D{["mouth"]=mouth["point"],["canonical_columns"]=walkColumns.Count,
                        ["reserved_columns"]=walkColumns.Count,["walk_in_access"]=true});
                    continue;
                }
                var canonical=mouth["columns"].AsGodotDictionary();
                var reserved=CaveWorkload.FootprintColumns(mouth,regions);
                bool exact=CaveOpeningFootprint.TryVolumes(mouth,regions,out var volumes);if(exact)matched++;
                require(reserved.Count>0,"A saved natural entrance lost every surface reservation.");
                require(reserved.Keys.All(canonical.ContainsKey),
                    "Runtime optimization expanded a saved production entrance and invalidated its bake.");
                if(exact)
                {
                    var influence=CaveOpeningFootprint.Columns(volumes);
                    require(canonical.Keys.Where(influence.ContainsKey).ToHashSet().SetEquals(reserved.Keys),
                        "Production optimization removed a canonically authorized column inside the full influence envelope.");
                }
                rows.Add(new D{["mouth"]=mouth["point"],["canonical_columns"]=canonical.Count,
                    ["reserved_columns"]=reserved.Count,["exact_primitive_match"]=exact,
                    ["can_reuse_baked_columns"]=reserved.Keys.All(canonical.ContainsKey)});
            }
            require(encoded.AsSpan().SequenceEqual(GD.VarToBytes(map)),
                "Production footprint lookup changed a saved canonical startup map.");
        }
        // Preserve the natural-opening proof whenever the production cohort
        // contains such openings (and for the legacy geology-first layout).
        // Synthetic warped-opening fixtures above always exercise that path.
        if(!traversalOnly||seen.Count!=walking)
            require(matched>0,"Saved production maps did not exercise any exact natural-opening primitive association.");
        else
            require(walking>0,"Saved traversability-first maps did not exercise any canonical walk-in access.");
        return rows;
    }
}
