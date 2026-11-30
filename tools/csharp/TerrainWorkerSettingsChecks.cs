using Godot;
using PredatorIsle.Terrain;
using System;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;

namespace PredatorIsle.Checks;

internal static class TerrainWorkerSettingsChecks
{
    internal static async Task Run(Action<bool,string> require)
    {
        using var resources=new TerrainBenchmarkResources();
        var saved=resources.Retain(GD.Load<Resource>("res://config/world/terrain_settings.tres"));
        string[] natural={"grass","jungle","forest","savanna","swamp","mountain","tropical","badlands"};
        var biomes=natural.Concat(TerrainBiomeCatalog.ExtensionKeys).ToArray();
        var points=Enumerable.Range(0,48).Select(i=>new Vector2(
            (i%8-4)*3271.25f+13.125f,(i/8-3)*2903.5f+70.375f)).ToArray();
        foreach(string biome in new[]{"saved","beach-only"}.Concat(biomes))
        {
            var snapshot=resources.Retain(saved.DuplicateDeep(Resource.DeepDuplicateMode.All));
            if(biome!="saved")
            {
                foreach(string key in biomes)snapshot.Set(key+"_coverage",
                    key==biome||biome=="beach-only"&&key=="grass"?100.0:0.0);
                snapshot.Set("temperature_enabled",false);
                snapshot.Get("alien_infected").As<Resource>().Set("overlay_strength",biome=="alien_infected"?1.0:0.0);
                if(biome=="beach-only")
                {snapshot.Set("rocky_coast_enabled",false);snapshot.Set("beaches_enabled",true);}
            }
            string before=TerrainWorldIdentity.Create(73921,0,snapshot,null)["sha256"].AsString();
            TerrainMeshBuilder Builder(Resource settings)
            {
                var result=new TerrainMeshBuilder{settings=settings,world_seed=73921,water_level=0};
                result._configure_noise();return result;
            }
            using var original=Builder(resources.Retain(snapshot.DuplicateDeep(Resource.DeepDuplicateMode.All)));
            using var first=Builder(snapshot);
            using var second=Builder(snapshot);
            double[] Sample(TerrainMeshBuilder builder,bool reverse)
            {
                var heights=new double[points.Length];
                for(int step=0;step<points.Length;step++)
                {
                    int i=reverse?points.Length-1-step:step;
                    heights[i]=builder._get_height(points[i].X,points[i].Y);
                }
                return heights;
            }
            var expected=Sample(original,false);
            require(expected.All(double.IsFinite),$"The {biome} settings fixture generated a non-finite canonical height.");
            var work=await Task.WhenAll(Task.Run(()=>Sample(first,false)),Task.Run(()=>Sample(second,true)));
            foreach(var actual in work)
                require(actual.AsSpan().SequenceEqual(expected),
                    $"Shared settings changed canonical {biome} heights across concurrent workers or discovery order.");
            if(biome is "saved" or "beach-only" or "alien_infected")
            {
                var patch=new TerrainRingLayout.Patch(new Vector3I(0,2,0),32,TerrainRingLayout.Mask.None);
                string Mesh(TerrainMeshBuilder builder)
                {
                    var data=new TerrainRingMeshGeometry(new TerrainRingTopology())
                        {GenerateShapeRefinement=false}.Build(builder,patch,16);
                    return Convert.ToHexString(SHA256.HashData(GD.VarToBytes(data.AuthoritativeGround)))+":"+
                        Convert.ToHexString(SHA256.HashData(GD.VarToBytes(data.Arrays)));
                }
                string baseline=Mesh(original);
                var meshes=await Task.WhenAll(Task.Run(()=>Mesh(first)),Task.Run(()=>Mesh(second)));
                foreach(string mesh in meshes)require(mesh==baseline,
                    $"Shared {biome} settings changed actual emitted terrain/collision geometry.");
            }
            string after=TerrainWorldIdentity.Create(73921,0,snapshot,null)["sha256"].AsString();
            require(before==after,$"Configuring or sampling {biome} mutated the shared settings snapshot.");
        }
        TerrainFeatureLifetimeChecks.Run(require);
    }
}
