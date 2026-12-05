using Godot;
using System;
using System.Linq;
using PredatorIsle.Caves;
using PredatorIsle.Terrain;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

internal static class CavePersistentDataChecks
{
    internal static D VerifyEntrances(CaveWorkload work,D map,string signature,Action<bool,string> require)
    {
        int baked=0,fallback=0,triangles=0;
        var rows=new A();
        var full=work.discover(map["cell"].AsVector2I());
        require(!full.ContainsKey("error")&&!map.ContainsKey("local_only"),"Full discovery failed while checking persistent entrance promotion");
        require(CaveWorkload.StartupMapBytes(full).AsSpan().SequenceEqual(CaveWorkload.StartupMapBytes(map)),
            "Repeated canonical discovery changed graph or neighbour biome context");
        foreach(var raw in map["entrances"].AsGodotArray())
        {
            var mouth=raw.AsGodotDictionary();var point=mouth["point"].AsVector3();
            // Foreign mouths are verified by their own region's cache, not
            // by reusing an asset from a different discovery halo.
            if(mouth["region"].AsVector2I()!=map["cell"].AsVector2I())continue;
            var columns=mouth["columns"].AsGodotDictionary();
            require(columns.Count is >0 and <=64,"Generated startup entrance has no bounded exposed surface: "+point);
            string path=CaveWorkload.EntrancePath(point);
            var fresh=work.BuildEntranceSurface(map,columns);
            using var cached=ResourceLoader.Exists(path)?ResourceLoader.Load<Resource>(path,"",ResourceLoader.CacheMode.Ignore):null;
            bool current=cached is not null&&cached.GetMeta("signature","").AsString()==signature;
            // Extension/local-water surfaces use the existing streamed portal
            // pipeline. They must never accidentally reuse a standard bake.
            if(!fresh.TryGetValue("valid",out var valid)||!valid.AsBool())
            {
                require(!current,"Unsupported static entrance reused a current standard-surface bake: "+path);
                fallback++;rows.Add(new D{["mouth"]=point,["mode"]="streamed extension/local-water surface"});continue;
            }
            require(current,"Startup entrance bake missing or stale: "+path);
            require(cached!.GetMeta("geometry_revision",0).AsInt32()==CaveWorkload.EntranceGeometryRevision,
                "Startup entrance bake has an outdated geometry revision: "+path);
            require(cached!.GetMeta("columns").AsGodotDictionary().RecursiveEqual(columns)&&
                cached.HasMeta("scope")&&cached.GetMeta("scope").AsVector2I()==map["cell"].AsVector2I()&&
                cached.HasMeta("mouth")&&cached.GetMeta("mouth").AsVector3()==point,
                "Baked entrance surface mask or canonical ownership changed: "+path);
            var cells=fresh["cells"].AsGodotArray();
            var stored=CaveWorkload.ReadEntranceCells(cached);
            require(stored is not null,"Baked entrance payload is malformed or corrupted: "+path);
            var request=new D{["signature"]=signature,["scope"]=map["cell"],["source_columns"]=columns,
                ["mouths"]=new A{new D{["point"]=point,["columns"]=columns}}};
            var runtime=CaveWorkload.ReadEntranceCache(request);
            require(runtime["valid"].AsBool(),"Runtime rejected its regenerated entrance cache: "+path+" "+runtime);
            byte[] freshBytes=GD.VarToBytes(cells);
            var rawStored=CaveWorkload.ReadStoredEntranceCells(cached);
            require(rawStored is not null&&cached.GetMeta("cells_bytes").AsByteArray().AsSpan().SequenceEqual(GD.VarToBytes(rawStored)),
                "Entrance binary codec changed its own stored payload: "+path);
            bool freshMatch=freshBytes.AsSpan().SequenceEqual(GD.VarToBytes(stored!));
            require(freshMatch,"Baked entrance mesh, material payload, frontier or collision differs from fresh generation: "+path+
                (freshMatch?"":"; first difference: "+FirstDifference(stored!,cells,"cells")));
            var promoted=work.BuildEntranceSurface(full,columns);
            require(promoted.TryGetValue("valid",out var promotedValid)&&promotedValid.AsBool(),
                "Baked entrance became unsupported when full neighbouring geology was discovered: "+path);
            var promotedCells=promoted["cells"].AsGodotArray();
            bool promotionMatch=freshBytes.AsSpan().SequenceEqual(GD.VarToBytes(promotedCells));
            require(promotionMatch,"Startup entrance geometry, collision or materials changed after neighbouring regions were discovered: "+path+
                (promotionMatch?"":"; first difference: "+FirstDifference(cells,promotedCells,"cells")));
            int localTriangles=0;
            foreach(var item in cells)
            {
                var cell=item.AsGodotDictionary();var faces=cell["collision_faces"].AsVector3Array();
                require(faces.Length%3==0&&faces.All(p=>p.IsFinite()),"Baked entrance has invalid collision triangles: "+path);
                localTriangles+=faces.Length/3;
                foreach(var group in cell["groups"].AsGodotDictionary().Values)
                {
                    var arrays=group.AsGodotDictionary()["arrays"].AsGodotArray();
                    if(arrays.Count==0)continue;
                    require(arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array().All(p=>p.IsFinite()),"Baked entrance has non-finite mesh vertices");
                    require(arrays[(int)Mesh.ArrayType.Normal].AsVector3Array().All(p=>p.IsFinite()),"Baked entrance has non-finite mesh normals");
                }
            }
            require(localTriangles>0,"Baked entrance has no matching collision: "+path);
            triangles+=localTriangles;baked++;
            rows.Add(new D{["mouth"]=point,["mode"]="baked",["path"]=path,["cells"]=cells.Count,["triangles"]=localTriangles,
                ["full_discovery_payload_identical"]=true});
        }
        return new D{["baked_entrances"]=baked,["streamed_fallbacks"]=fallback,["collision_triangles"]=triangles,["entrances"]=rows};
    }

    internal static string FirstDifference(Variant first,Variant second,string path)
    {
        var x=GD.VarToBytes(first);var y=GD.VarToBytes(second);
        if(x.AsSpan().SequenceEqual(y))return "";
        if(first.VariantType!=second.VariantType)return path+" type "+first.VariantType+" / "+second.VariantType;
        if(first.VariantType==Variant.Type.Dictionary)
        {
            var a=first.AsGodotDictionary();var b=second.AsGodotDictionary();
            if(a.Count!=b.Count)return path+" count "+a.Count+" / "+b.Count;
            var ak=a.Keys.ToArray();var bk=b.Keys.ToArray();
            for(int i=0;i<ak.Length;i++)
            {
                // Variant wrapper equality is not serialized value equality.
                // Preserve the original byte gate and diagnose key type, value
                // and insertion order before descending into matching values.
                if(ak[i].VariantType!=bk[i].VariantType||
                    !GD.VarToBytes(ak[i]).AsSpan().SequenceEqual(GD.VarToBytes(bk[i])))
                    return path+" key["+i+"] "+ak[i]+" ("+ak[i].VariantType+") / "+
                        bk[i]+" ("+bk[i].VariantType+")";
                string difference=FirstDifference(a[ak[i]],b[bk[i]],path+"."+ak[i]);
                if(difference.Length>0)return difference;
            }
        }
        else if(first.VariantType==Variant.Type.Array)
        {
            var a=first.AsGodotArray();var b=second.AsGodotArray();
            if(a.Count!=b.Count)return path+" length "+a.Count+" / "+b.Count;
            for(int i=0;i<a.Count;i++)
            {
                string difference=FirstDifference(a[i],b[i],path+"["+i+"]");
                if(difference.Length>0)return difference;
            }
        }
        int index=0;while(index<Math.Min(x.Length,y.Length)&&x[index]==y[index])index++;
        string values=index<Math.Min(x.Length,y.Length)?" values "+x[index]+" / "+y[index]:"";
        return path+" "+first.VariantType+" byte "+index+" lengths "+x.Length+" / "+y.Length+values;
    }

    internal static void VerifyInvalidation(Resource terrain,Resource caves,long seed,double water,Action<bool,string> require)
    {
        string original=TerrainWorldIdentity.CaveLayoutSignature(seed,water,terrain,caves);
        require(original==TerrainWorldIdentity.CaveLayoutSignature(seed,water,terrain,caves),"Cave bake signature is not deterministic");
        require(original!=TerrainWorldIdentity.CaveLayoutSignature(seed+1,water,terrain,caves),"Different world seed reused cave baked geometry");
        using var altered=caves.DuplicateDeep(Resource.DeepDuplicateMode.All);
        altered.Set("main_route_width_metres",altered.Get("main_route_width_metres").AsDouble()+1);
        require(original!=TerrainWorldIdentity.CaveLayoutSignature(seed,water,terrain,altered),"Traversal settings failed to invalidate cave baked geometry");
        require(original!=TerrainWorldIdentity.CaveLayoutSignature(seed,water+1,terrain,caves),"Water level failed to invalidate cave baked geometry");
    }
}
