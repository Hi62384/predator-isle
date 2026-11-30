using Godot;
using PredatorIsle.Terrain;
using System;
using System.Threading.Tasks;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

internal static class TerrainParentClippingChecks
{
    internal static async Task<D> Run(Node3D owner,Action<bool,string> require)
    {
        var records=new A();
        using var resources=new TerrainBenchmarkResources();
        var settings=resources.Retain(GD.Load<Resource>("res://config/world/terrain_settings.tres"));
        foreach(var origin in new[]{new Vector2I(0,2),new Vector2I(-11,5),new Vector2I(23,-17)})
        {
            using var builder=new TerrainMeshBuilder
            {
                settings=resources.Retain(settings.DuplicateDeep(Resource.DeepDuplicateMode.All)),
                world_seed=TerrainGenerationPerformanceChecks.Seed,water_level=0
            };
            builder._configure_noise();
            var patch=new TerrainRingLayout.Patch(new Vector3I(origin.X,origin.Y,1),160,TerrainRingLayout.Mask.None);
            Vector3[]? faces=null;
            var data=new TerrainRingMeshGeometry(new TerrainRingTopology()).Build(builder,patch,16,
                captureGroundFaces:produced=>faces=produced);
            require(faces is {Length:>0},"Actual terrain fixture has no authoritative collision faces.");
            records.Add(CaveSurfaceCutChecks.CheckGroundFaces(require,faces!,
                new Vector3((float)patch.OriginX,0,(float)patch.OriginZ)));
            GC.KeepAlive(data);
        }
        // The live consumer must still preserve atomic publication, exact rays,
        // empty cuts, stale/cancelled transactions and shutdown during a query.
        await CaveParentCollisionChecks.Run(owner,require);
        return new D{["records"]=records,["seed"]=TerrainGenerationPerformanceChecks.Seed,
            ["scope"]="Exact typed versus native-adapter clipping of saved-world terrain at unchanged resolution; managed allocation and live transaction/cancellation/physics parity. No flight FPS claim."};
    }
}
