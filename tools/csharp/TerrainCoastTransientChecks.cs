using Godot;
using PredatorIsle.Terrain;
using System;
using System.Linq;
using System.Threading.Tasks;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

internal static class TerrainCoastTransientChecks
{
    internal static D Run(Action<bool,string> require)
    {
        using var resources=new TerrainBenchmarkResources();
        var saved=resources.Retain(GD.Load<Resource>("res://config/world/terrain_settings.tres"));
        var records=new A();int positive=0;
        Span<double> channels=stackalloc double[21];
        foreach(long seed in new[]{73921L,-17L,913L})
        foreach(string mode in new[]{"saved","rock","sand"})
        {
            var settings=resources.Retain(saved.DuplicateDeep(Resource.DeepDuplicateMode.All));
            if(mode!="saved")
            {
                settings.Set("rocky_coast_enabled",mode=="rock");settings.Set("beaches_enabled",mode=="sand");
                settings.Get("rocky_coast").As<Resource>().Set("coverage",1.0);
            }
            TerrainMeshBuilder Builder()
            {
                var value=new TerrainMeshBuilder{settings=settings,world_seed=seed};
                value._configure_noise();return value;
            }
            using var builder=Builder();using var second=Builder();
            var sampler=builder._coast!;
            var points=Enumerable.Range(0,128).Select(i=>i<32?
                new Vector2((i-16)*8,(16-i)*-128):
                new Vector2((i%16-8)*713.25f+6.125f,(i/16-4)*617.5f+69.375f)).ToArray();
            var expected=new double[points.Length];
            for(int i=0;i<points.Length;i++)
            {
                var p=points[i];double hint=builder._native_islands.mask(p.X,p.Y,true,builder._coast_limit)*
                    Math.Max(settings.Get("island_size").AsDouble()*.5,8);
                double publicHeight=sampler.sample(p.X,p.Y,37,hint,true);
                var published=sampler.state;var retained=published.ToArray();
                double transient=sampler.SampleTransient(p.X,p.Y,37,hint,channels);
                require(transient==publicHeight&&channels.SequenceEqual(published),
                    $"Transient coast changed exact height/channels:seed{seed},mode{mode},point{p}.");
                sampler.SampleTransient(p.X+11.25,p.Y-7.5,37,0,channels);
                require(ReferenceEquals(sampler.state,published)&&published.AsSpan().SequenceEqual(retained),
                    "Transient coastal controls mutated or replaced a published snapshot.");
                require(sampler.sample(p.X,p.Y,37,hint,false)==publicHeight&&
                    ReferenceEquals(sampler.state,published)&&published.AsSpan().SequenceEqual(retained),
                    "The public unpublished coast query changed geometry or its previous snapshot.");
                expected[i]=builder._native_height.height(p.X,p.Y,true);
                double water=builder._native_height.last_water;
                positive+=builder._native_height.last_coast.X>0?1:0;
                require(builder._native_height.height(p.X,p.Y,false)==expected[i]&&
                    builder._native_height.water_surface_height(p.X,p.Y)==water,
                    "Stack coastal evaluation changed canonical terrain or coastal water height.");
            }
            double[] Probe(TerrainMeshBuilder worker,bool reverse)
            {
                var result=new double[points.Length];
                for(int step=0;step<result.Length;step++)
                {int i=reverse?result.Length-1-step:step;result[i]=worker._native_height.height(points[i].X,points[i].Y,false);}
                return result;
            }
            var concurrent=Task.WhenAll(Task.Run(()=>Probe(builder,false)),Task.Run(()=>Probe(second,true))).GetAwaiter().GetResult();
            foreach(var result in concurrent)require(result.AsSpan().SequenceEqual(expected),
                "Transient coast buffers crossed worker boundaries or depended on discovery order.");
            const int repetitions=2048;
            sampler.sample(87.25,61.5,37,0,true);sampler.SampleTransient(87.25,61.5,37,0,channels);
            long before=GC.GetAllocatedBytesForCurrentThread();double checksum=0;
            for(int i=0;i<repetitions;i++)checksum+=sampler.sample(87.25,61.5,37,0,true);
            long publishedBytes=GC.GetAllocatedBytesForCurrentThread()-before;
            before=GC.GetAllocatedBytesForCurrentThread();
            for(int i=0;i<repetitions;i++)checksum-=sampler.SampleTransient(87.25,61.5,37,0,channels);
            long transientBytes=GC.GetAllocatedBytesForCurrentThread()-before;
            require(publishedBytes>=repetitions*192&&transientBytes<publishedBytes/20&&Math.Abs(checksum)<.001,
                "Height-only coast evaluation retained per-sample state-array allocation or changed its values.");
            records.Add(new D{["seed"]=seed,["configuration"]=mode,["points"]=points.Length,
                ["warm_repetitions"]=repetitions,["published_state_bytes"]=publishedBytes,["transient_state_bytes"]=transientBytes});
        }
        require(positive>0,"Transient coast terrain fixtures never exercised positive coastal influence.");
        TerrainSamplingChecks.Run(require);
        return new D{["records"]=records,["actual_influenced_terrain_points"]=positive,
            ["scope"]="Three seeds with saved, rock and sand settings. Exact channel/height/water parity, retained public snapshots, concurrent reverse-order workers and warmed allocations. Independent preserved GDScript coast parity is covered by coast-only."};
    }
}
