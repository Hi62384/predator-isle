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
        require(!full.ContainsKey("error"),"Full discovery failed while checking persistent entrance promotion");
        foreach(var raw in map["entrances"].AsGodotArray())
        {
            var mouth=raw.AsGodotDictionary();var point=mouth["point"].AsVector3();
            var columns=mouth["columns"].AsGodotDictionary();
            require(columns.Count is >0 and <=64,"Generated startup entrance has no bounded exposed surface: "+point);
            string path=CaveWorkload.EntrancePath(point);
            var fresh=work.BuildEntranceSurface(map,columns);
            var cached=ResourceLoader.Exists(path)?GD.Load<Resource>(path):null;
            bool current=cached is not null&&cached.GetMeta("signature","").AsString()==signature;
            // Extension/local-water surfaces use the existing streamed portal
            // pipeline. They must never accidentally reuse a standard bake.
            if(!fresh.TryGetValue("valid",out var valid)||!valid.AsBool())
            {
                require(!current,"Unsupported static entrance reused a current standard-surface bake: "+path);
                fallback++;rows.Add(new D{["mouth"]=point,["mode"]="streamed extension/local-water surface"});continue;
            }
            require(current,"Startup entrance bake missing or stale: "+path);
            require(cached!.GetMeta("columns").AsGodotDictionary().RecursiveEqual(columns),"Baked entrance surface mask changed: "+path);
            var cells=fresh["cells"].AsGodotArray();
            require(GD.VarToBytes(cached.GetMeta("cells")).AsSpan().SequenceEqual(GD.VarToBytes(cells)),
                "Baked entrance mesh, material payload, frontier or collision differs from fresh generation: "+path);
            var promoted=work.BuildEntranceSurface(full,columns);
            require(promoted.TryGetValue("valid",out var promotedValid)&&promotedValid.AsBool(),
                "Baked entrance became unsupported when full neighbouring geology was discovered: "+path);
            require(GD.VarToBytes(cells).AsSpan().SequenceEqual(GD.VarToBytes(promoted["cells"])),
                "Startup entrance geometry, collision or materials changed after neighbouring regions were discovered: "+path);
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
