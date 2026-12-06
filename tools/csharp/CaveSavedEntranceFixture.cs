using Godot;
using System;
using System.Linq;
using PredatorIsle.Caves;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

/// <summary>
/// Selects a real, current home-region bake by explicit coverage/collision
/// requirements. Regression fixtures must survive intentional layout versions
/// without silently accepting a stale entrance at an obsolete coordinate.
/// </summary>
internal sealed class CaveSavedEntranceFixture:IDisposable
{
    internal readonly D Map,Mouth;
    internal readonly Resource Bake;
    internal readonly A Cells;
    internal readonly string Path;
    private CaveSavedEntranceFixture(D map,D mouth,Resource bake,A cells,string path)
    {Map=map;Mouth=mouth;Bake=bake;Cells=cells;Path=path;}

    internal static CaveSavedEntranceFixture Load(int minimumColumns=2,int minimumTriangles=0)
    {
        using var work=new CaveWorkload();
        if(!work.configure(GD.Load<Resource>("res://config/world/terrain_settings.tres"),
            GD.Load<Resource>("res://config/caves/cave_settings.tres"),73921,0))
            throw new InvalidOperationException("Saved entrance fixture configuration failed");
        string signature=work.MapSignature();
        for(int z=-1;z<=1;z++)for(int x=-1;x<=1;x++)
        {
            var scope=new Vector2I(x,z);var map=work.ReadStartupMap(scope);
            if(map is null)continue;
            foreach(var raw in map["entrances"].AsGodotArray())
            {
                var mouth=raw.AsGodotDictionary();
                if(mouth["region"].AsVector2I()!=scope||
                    CaveWorkload.FootprintColumns(mouth,map["regions"].AsGodotArray()).Count<minimumColumns)continue;
                string path=CaveWorkload.EntrancePath(mouth["point"].AsVector3());
                if(!ResourceLoader.Exists(path))continue;
                var bake=ResourceLoader.Load<Resource>(path,"",ResourceLoader.CacheMode.Ignore);
                if(bake.GetMeta("signature","").AsString()!=signature||!CaveWorkload.HasCurrentEntranceGeometry(bake)||
                    !bake.HasMeta("scope")||bake.GetMeta("scope").AsVector2I()!=scope||
                    bake.GetMeta("mouth",Vector3.Inf).AsVector3()!=mouth["point"].AsVector3())
                {bake.Dispose();continue;}
                var cells=CaveWorkload.ReadEntranceCells(bake);
                if(cells is null||cells.Count==0||!cells.Any(cell=>
                    cell.AsGodotDictionary()["collision_faces"].AsVector3Array().Length>=minimumTriangles*3))
                {cells?.Dispose();bake.Dispose();continue;}
                return new(map,mouth,bake,cells,path);
            }
            map.Dispose();
        }
        throw new InvalidOperationException($"No current owned startup entrance meets the regression fixture's {minimumColumns}-column/{minimumTriangles}-triangle requirement. Regenerate and verify all startup bakes.");
    }
    public void Dispose(){Cells.Dispose();Bake.Dispose();Map.Dispose();}
}
