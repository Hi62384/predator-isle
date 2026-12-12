using Godot;
using PredatorIsle.Terrain;
using System;
using System.Linq;
using System.Threading.Tasks;
using A=Godot.Collections.Array;

namespace PredatorIsle.Checks;

/// <summary>Real waterfall mesh parity through collection and concurrent native workers.</summary>
internal static class TerrainFeatureLifetimeChecks
{
    internal static void Run(Action<bool,string> require)
    {
        using var resources=new TerrainBenchmarkResources();
        var saved=resources.Retain(GD.Load<Resource>("res://config/world/terrain_settings.tres"));
        var settings=resources.Retain(saved.DuplicateDeep(Resource.DeepDuplicateMode.All));
        foreach(string key in new[]{"grass","jungle","forest","savanna","swamp","mountain","tropical","badlands"}
            .Concat(TerrainBiomeCatalog.ExtensionKeys))settings.Set(key+"_coverage",key=="tropical"?100.0:0.0);
        settings.Set("water_enabled",true);settings.Set("beaches_enabled",false);settings.Set("rocky_coast_enabled",false);
        settings.Set("temperature_enabled",false);
        settings.Set("island_size",60000.0);settings.Set("island_position_jitter",0.0);
        settings.Set("island_size_variation",0.0);settings.Set("island_coast_irregularity",0.0);
        var tropical=settings.Get("tropical").As<Resource>();
        foreach(string key in new[]{"river_frequency","stream_frequency","waterfall_frequency"})tropical.Set(key,1.0);
        settings.Get("alien_infected").As<Resource>().Set("overlay_strength",0.0);
        using var reference=GD.Load<GDScript>("res://scripts/terrain_mesh_builder.gd").New().AsGodotObject();
        reference.Set("settings",settings);reference.Set("world_seed",73921L);reference.Set("water_level",0.0);
        reference.Call("_configure_noise");
        using var first=new TerrainMeshBuilder{settings=settings,world_seed=73921};first._configure_noise();
        using var second=new TerrainMeshBuilder{settings=settings,world_seed=73921};second._configure_noise();
        Rect2 bounds=default;
        // Find an admitted real cascade using the existing seeded descriptor
        // and canonical water/ground checks, instead of assuming the origin is
        // land or weakening this into an empty-mesh equality check.
        bool found=false;Vector2 cascadePosition=Vector2.Inf;
        for(int lane=-48;lane<=48&&!found;lane++)for(int segment=-100;segment<=100&&!found;segment++)
        {
            var sampler=first._tropical!;
            if(sampler.cascade_height(segment,lane,sampler.random(segment,lane,131))<=0)continue;
            var center=sampler.cascade_point(segment,lane,.5);
            bounds=new Rect2(center-Vector2.One*256,Vector2.One*512);
            using var probe=new TerrainFeatureMeshes{builder=first};
            using var admitted=probe.waterfalls(bounds);
            found=admitted.Count>0;
            if(found)cascadePosition=admitted[0].AsGodotDictionary()["position"].AsVector2();
        }
        require(found,"The waterfall lifetime fixture found no actual connected cascade across the bounded seeded search.");
        byte[] Build(GodotObject builder,out int count)
        {
            using var features=new TerrainFeatureMeshes{builder=builder};
            using var records=features.waterfalls(bounds);
            using var arrays=features.arrays();
            count=records.Count;
            using var payload=new A{records,arrays};
            return GD.VarToBytes(payload);
        }
        var expected=Build(reference,out int referenceCount);
        require(referenceCount>0,"The waterfall lifetime fixture emitted no actual connected cascades.");
        var original=Build(first,out int nativeCount);
        require(nativeCount==referenceCount&&original.AsSpan().SequenceEqual(expected),
            "Direct native waterfall settings changed canonical cascade records or emitted mesh arrays.");
        // Both native workers remain explicitly owned, while only the source
        // Resource graph is pinned. Collection must not lose configured settings
        // through a native property lookup on a worker-owned C# sampler.
        GC.Collect();GC.WaitForPendingFinalizers();GC.Collect();
        var work=Task.WhenAll(Task.Run(()=>Build(first,out _)),Task.Run(()=>Build(second,out _))).GetAwaiter().GetResult();
        foreach(var actual in work)require(actual.AsSpan().SequenceEqual(expected),
            "Waterfall mesh or source settings changed after collection/concurrent generation.");
        // Exercise the complete feature builder, not just its waterfall
        // helper: the high-altitude failure came from build's initial
        // chunk_size property read. Select a tile containing the known
        // admitted cascade so byte parity cannot pass with an empty payload.
        const double span=512;
        var coordinate=(Vector2I)(cascadePosition/(float)span).Floor();
        reference.Set("chunk_size",span);first.chunk_size=second.chunk_size=span;
        byte[] BuildFeatures(GodotObject builder)
        {
            using var features=new TerrainFeatureMeshes();
            using var payload=features.build(builder,coordinate);
            if(payload.Count==0||payload["waterfalls"].AsGodotArray().Count==0)
                throw new InvalidOperationException("Full feature lifetime fixture lost its admitted cascade.");
            return GD.VarToBytes(payload);
        }
        var fullReference=BuildFeatures(reference);
        var fullNative=BuildFeatures(first);
        require(fullNative.AsSpan().SequenceEqual(fullReference),
            "Typed feature reads changed full emitted records or mesh geometry.");
        GC.Collect();GC.WaitForPendingFinalizers();GC.Collect();
        var full=Task.WhenAll(Task.Run(()=>BuildFeatures(first)),Task.Run(()=>BuildFeatures(second))).GetAwaiter().GetResult();
        foreach(var actual in full)require(actual.AsSpan().SequenceEqual(fullReference),
            "Concurrent full feature generation changed canonical geometry after collection.");
        GC.KeepAlive(reference);GC.KeepAlive(first);GC.KeepAlive(second);
    }
}
