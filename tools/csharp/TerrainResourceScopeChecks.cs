using Godot;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using PredatorIsle.Terrain;
using PredatorIsle.Caves;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

/// <summary>Exercises the real C# settings bridge through GC while immutable numeric readers run.</summary>
internal static class TerrainResourceScopeChecks
{
    private sealed record Sample(Resource Resource,string Prefix,Dictionary<string,double> Values);

    internal static async Task<D> Run(Action<bool,string> require)
    {
        int collectionResources=CheckCollectionsAndFailure(require);
        using var resources=new TerrainResourceScope();
        var saved=resources.Retain(GD.Load<TerrainConfiguration>("res://config/world/terrain_settings.tres"));
        var savedNumbers=ReadNumbers(saved);
        var savedForest=ReadNumbers(saved.forest);
        var source=resources.Retain((TerrainConfiguration)saved.DuplicateDeep(Resource.DeepDuplicateMode.All));
        var clone=resources.Retain((TerrainConfiguration)source.DuplicateDeep(Resource.DeepDuplicateMode.All));
        try
        {
            require(source.GetInstanceId()!=clone.GetInstanceId()&&source.GetInstanceId()!=saved.GetInstanceId()&&
                source.forest.GetInstanceId()!=clone.forest.GetInstanceId()&&source.forest.GetInstanceId()!=saved.forest.GetInstanceId(),
                "Deep settings snapshots share a mutable root or biome child with their source");
            source.grass_hill_height=231.375;source.grass_fractal_octaves=7;
            source.forest.Set("ruggedness",.765625);
            clone.grass_hill_height=57.0625;clone.grass_fractal_octaves=3;
            clone.forest.Set("ruggedness",.140625);
            var samples=new[]
            {
                new Sample(source,"",ReadNumbers(source)),new Sample(source,"grass_",ReadNumbers(source,"grass_")),
                new Sample(clone,"",ReadNumbers(clone)),new Sample(clone,"grass_",ReadNumbers(clone,"grass_")),
                new Sample(source.forest,"",ReadNumbers(source.forest)),new Sample(clone.forest,"",ReadNumbers(clone.forest)),
                new Sample(source.jungle,"",ReadNumbers(source.jungle)),new Sample(clone.jungle,"",ReadNumbers(clone.jungle))
            };
            require(samples.All(sample=>sample.Values.Count>0),"A settings snapshot fixture contains no numeric properties");
            int retained=resources.Count;resources.Retain(source);resources.Retain(clone);resources.Retain(saved);
            require(retained>8&&resources.Count==retained,"Retaining an existing configuration graph grew its bounded owner");
            foreach(var resource in new Resource[]{saved,source,clone,source.forest,clone.forest,source.jungle,clone.jungle})
                require(resource.GetReferenceCount()>=2,"A live settings wrapper has no extra native reference: "+resource.GetType().Name);

            const int waves=4,readers=4,iterations=8;
            int comparisons=0,captures=0;int gcBefore=GC.CollectionCount(2);
            for(int wave=0;wave<waves;wave++)
            {
                ForceGc();
                foreach(var sample in samples){comparisons+=Verify(sample,require);captures++;}
                using var start=new ManualResetEventSlim();
                var tasks=Enumerable.Range(0,readers).Select(_=>Task.Factory.StartNew(()=>
                {
                    start.Wait();int count=0;
                    for(int iteration=0;iteration<iterations;iteration++)
                        foreach(var sample in samples)count+=Verify(sample);
                    return count;
                },CancellationToken.None,TaskCreationOptions.LongRunning,TaskScheduler.Default)).ToArray();
                start.Set();
                // This is deliberately concurrent with native getter calls;
                // a managed reference alone did not protect the old bridge.
                ForceGc();
                var results=await Task.WhenAll(tasks);
                foreach(int count in results)require(count>0,"A concurrent settings reader did not execute");
                comparisons+=results.Sum();captures+=readers*iterations*samples.Length;
                require(resources.Count==retained,"GC or a numeric reader changed the retained settings graph");
            }
            require(source.grass_hill_height==231.375&&clone.grass_hill_height==57.0625&&
                source.forest.Get("ruggedness").AsDouble()==.765625&&clone.forest.Get("ruggedness").AsDouble()==.140625,
                "Concurrent numeric capture aliased or changed an independent source/clone value");
            comparisons+=Verify(new Sample(saved,"",savedNumbers),require);
            comparisons+=Verify(new Sample(saved.forest,"",savedForest),require);
            long before=source.GetReferenceCount();
            for(int i=0;i<12;i++)
            {
                using var current=new TerrainResourceScope();current.Retain(source);
                require(current.Count>1&&source.GetReferenceCount()>=before+1,"A replacement scope did not retain its current source graph");
                current.Dispose();current.Dispose();
                require(current.Count==0&&GodotObject.IsInstanceValid(source),"Scope release retained stale ownership or disposed borrowed settings");
            }
            ForceGc();
            require(source.GetReferenceCount()==before,"Repeated scope replacement leaked native settings references");
            var owners=CheckActualOwners(source,clone,require);
            var fieldRetention=CaveFieldRetentionChecks.Run(require);
            resources.Dispose();
            require(resources.Count==0&&GodotObject.IsInstanceValid(source)&&GodotObject.IsInstanceValid(clone),
                "Final scope release disposed still-owned source/clone resources");
            comparisons+=Verify(samples[0],require);comparisons+=Verify(samples[2],require);
            bool rejected=false;
            try{resources.Retain(source);}catch(ObjectDisposedException){rejected=true;}
            require(rejected,"A disposed settings owner accepted more resources");
            return new D{["production_graph_resources"]=retained,["collection_graph_resources"]=collectionResources,
                ["numeric_comparisons"]=comparisons,["numeric_captures"]=captures,["gc_waves"]=waves,
                ["forced_gen2_collections"]=GC.CollectionCount(2)-gcBefore,["concurrent_readers"]=readers,
                ["replacement_scopes"]=12,["invalid_numeric_getter_rejected"]=true,["borrowed_resources_preserved"]=true,
                ["actual_owner_disposal"]=owners,["cave_field_retention"]=fieldRetention,
                ["source_hill_height"]=source.grass_hill_height,["clone_hill_height"]=clone.grass_hill_height};
        }
        finally
        {
            // Consumers have joined before native retention is released; only
            // the two private roots created by this fixture are then disposed.
            resources.Dispose();source.Dispose();clone.Dispose();
        }
    }

    private static D CheckActualOwners(Resource source,Resource replacement,Action<bool,string> require)
    {
        static TerrainResourceScope Scope(object owner,string name)=>
            (TerrainResourceScope)(owner.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic)?.GetValue(owner)
                ??throw new InvalidOperationException("Missing configured resource owner: "+name));

        using var builder=new TerrainMeshBuilder{settings=source};builder._configure_noise();
        var builderScope=Scope(builder,"settingsResources");
        using(var held=new A{builder})
        {
            require(builderScope.Count>0&&builder.GetReferenceCount()>=2,
                "Terrain builder disposal fixture is not held by a native collection");
            builder.Dispose();builder.Dispose();
            require(builderScope.Count==0&&GodotObject.IsInstanceValid(source),
                "Explicit terrain builder Dispose waited for native Predelete or disposed its borrowed settings");
            held.Clear();GC.KeepAlive(builder);
        }

        using var inputs=new TerrainResourceScope();
        var caves=inputs.Retain(GD.Load<Resource>("res://config/caves/cave_settings.tres"));
        using var workload=new CaveWorkload();
        require(workload.configure(source,caves,73921,0),"Cave owner disposal fixture rejected production configuration");
        var caveScope=Scope(workload,"configuredResources");
        var caveBuilderScope=Scope(workload.builder,"settingsResources");
        var owned=new List<GodotObject>{workload.builder,workload.network,workload.field,workload.configuration,
            workload._insect_guard,workload._colony,workload._biomes};
        if(workload._magma_heat is not null)owned.Add(workload._magma_heat);
        foreach(string field in new[]{"Basins","Features","Regions","SurfaceBiomes","Frontiers","mesher","context","SurfaceCut","Collision"})
            owned.Add((GodotObject)typeof(CaveWorkload).GetField(field,BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(workload)!);
        using(var held=new A{workload})
        {
            require(workload.GetReferenceCount()>=2&&owned.All(GodotObject.IsInstanceValid),
                "Cave disposal fixture lost a configured consumer before explicit disposal");
            workload.Dispose();workload.Dispose();
            require(caveScope.Count==0&&caveBuilderScope.Count==0&&owned.All(item=>!GodotObject.IsInstanceValid(item)),
                "Cave worker Dispose retained its settings scopes or owned consumers while a native collection held the worker");
            require(GodotObject.IsInstanceValid(source)&&GodotObject.IsInstanceValid(caves),
                "Cave worker disposal released borrowed source settings");
            held.Clear();GC.KeepAlive(workload);
        }

        // Live cave workers borrow the same finalized terrain snapshot as
        // ring workers. Each retains it independently; disposing one consumer
        // must not invalidate the other's sampler or the terrain owner.
        long beforeShared=source.GetReferenceCount();
        var sharedNumbers=new Sample(source,"",ReadNumbers(source));
        using(var first=new CaveWorkload{ShareImmutableTerrainSettings=true})
        using(var second=new CaveWorkload{ShareImmutableTerrainSettings=true})
        {
            require(first.configure(source,caves,73921,0)&&second.configure(source,caves,73921,0),
                "Shared immutable cave terrain configuration failed");
            var one=(TerrainMeshBuilder)first.builder;var two=(TerrainMeshBuilder)second.builder;
            require(one.settings.GetInstanceId()==source.GetInstanceId()&&two.settings.GetInstanceId()==source.GetInstanceId()&&
                one.GetInstanceId()!=two.GetInstanceId(),"Shared cave workers copied the terrain snapshot or aliased their samplers");
            var points=new[]{new Vector2(-151.25f,204.5f),new Vector2(2681.75f,573.25f),new Vector2(4096.5f,-8192.25f)};
            var expected=points.Select(p=>one._sample_normal_height(p.X,p.Y)).ToArray();
            first.Dispose();ForceGc();
            for(int index=0;index<points.Length;index++)
                require(two._sample_normal_height(points[index].X,points[index].Y)==expected[index],
                    "Disposing a shared cave worker changed another worker's exact terrain samples");
            Verify(sharedNumbers,require);
        }
        ForceGc();
        require(source.GetReferenceCount()==beforeShared&&GodotObject.IsInstanceValid(source),
            "Shared cave worker teardown leaked or destroyed the terrain snapshot");

        var firstSnapshot=inputs.Retain(source.DuplicateDeep(Resource.DeepDuplicateMode.All));
        var nextSnapshot=inputs.Retain(replacement.DuplicateDeep(Resource.DeepDuplicateMode.All));
        var terrain=new ChunkTerrain{settings=source,_settings_snapshot=firstSnapshot,nested_rings=false};
        try
        {
            terrain._configure_noise();
            var firstScope=Scope(terrain,"configurationResources");
            var firstSampler=terrain._sampler;var firstSamplerScope=Scope(firstSampler,"settingsResources");
            terrain.settings=replacement;terrain._settings_snapshot=nextSnapshot;terrain._configure_noise();
            var currentScope=Scope(terrain,"configurationResources");
            var currentSampler=terrain._sampler;var currentSamplerScope=Scope(currentSampler,"settingsResources");
            require(!terrain.IsInsideTree()&&!ReferenceEquals(firstScope,currentScope)&&firstScope.Count==0&&
                firstSamplerScope.Count==0&&!GodotObject.IsInstanceValid(firstSampler)&&currentScope.Count>0,
                "Detached terrain reconfiguration accumulated a previous source graph or retained its old sampler");
            terrain.Free();
            require(currentScope.Count==0&&currentSamplerScope.Count==0&&!GodotObject.IsInstanceValid(currentSampler),
                "Freeing configured terrain before tree entry leaked the live configuration or sampler settings owner");
            require(GodotObject.IsInstanceValid(firstSnapshot)&&GodotObject.IsInstanceValid(nextSnapshot)&&
                GodotObject.IsInstanceValid(source)&&GodotObject.IsInstanceValid(replacement),
                "Detached terrain cleanup disposed borrowed configuration resources");
            GC.KeepAlive(terrain);GC.KeepAlive(currentSampler);
        }
        finally
        {
            if(GodotObject.IsInstanceValid(terrain))terrain.Free();
            inputs.Dispose();firstSnapshot.Dispose();nextSnapshot.Dispose();
        }
        return new D{["native_collection_holds_disposed_workers"]=true,["cave_owned_objects_released"]=owned.Count,["shared_terrain_snapshot_owners"]=2,
            ["detached_reconfiguration_releases_previous_graph"]=true,["detached_terrain_free_releases_sampler"]=true};
    }

    private static int CheckCollectionsAndFailure(Action<bool,string> require)
    {
        using var root=new TerrainResourceScopeFixture();
        using var direct=new Resource();using var arrayOnly=new Resource();using var dictionaryOnly=new Resource();
        root.direct=direct;
        root.nested_array.Add(new D{["array_child"]=new A{arrayOnly,direct}});
        root.nested_dictionary["dictionary_child"]=new A{dictionaryOnly,arrayOnly};
        var graph=new Resource[]{root,direct,arrayOnly,dictionaryOnly};
        var before=graph.Select(resource=>resource.GetReferenceCount()).ToArray();
        using var scope=new TerrainResourceScope();scope.Retain(root);scope.Retain(root);
        require(scope.Count==4,"Direct, nested-array and nested-dictionary resources were not retained exactly once");
        for(int i=0;i<graph.Length;i++)require(graph[i].GetReferenceCount()>=before[i]+1,
            "A recursively retained settings resource lacks its native ownership reference");
        ForceGc();
        var snapshot=new TerrainParameterSnapshot();snapshot.Capture(root,"grass_");
        require(snapshot["probe_number"]==3.125,"A valid dynamically declared numeric getter changed under GC");
        root.ReturnNonnumeric=true;
        require(root.Get("grass_probe_number").VariantType==Variant.Type.String,
            "Malformed numeric fixture did not expose its declared-float/actual-string mismatch");
        InvalidOperationException? failure=null;
        try{snapshot.Capture(root,"grass_");}catch(InvalidOperationException error){failure=error;}
        require(failure is not null&&failure.Message.Contains("grass_probe_number",StringComparison.Ordinal)&&
            failure.Message.Contains("String",StringComparison.Ordinal)&&
            failure.Message.Contains(root.GetInstanceId().ToString(CultureInfo.InvariantCulture),StringComparison.Ordinal),
            "An invalid numeric getter silently became zero or lacked property/type/instance diagnostics");
        root.ReturnNonnumeric=false;
        scope.Dispose();scope.Dispose();ForceGc();
        require(scope.Count==0,"Disposed recursive settings ownership still contains its previous graph");
        for(int i=0;i<graph.Length;i++)require(GodotObject.IsInstanceValid(graph[i])&&graph[i].GetReferenceCount()==before[i],
            "Scope release disposed a borrowed resource or failed to balance its native reference");
        snapshot.Capture(root,"grass_");require(snapshot["probe_number"]==3.125,"Released borrowed settings can no longer be read");
        root.direct=null;root.nested_array.Clear();root.nested_dictionary.Clear();
        return graph.Length;
    }

    private static Dictionary<string,double> ReadNumbers(Resource resource,string prefix="")
    {
        var result=new Dictionary<string,double>();
        foreach(var property in resource.GetPropertyList())
        {
            if((Variant.Type)property["type"].AsInt32() is not (Variant.Type.Int or Variant.Type.Float))continue;
            string name=property["name"].AsString();if(!name.StartsWith(prefix,StringComparison.Ordinal))continue;
            using var value=resource.Get(name);
            if(value.VariantType is not (Variant.Type.Int or Variant.Type.Float))
                throw new InvalidOperationException("Expected numeric fixture setting "+name+", got "+value.VariantType);
            result.Add(name[prefix.Length..],value.AsDouble());
        }
        return result;
    }

    private static int Verify(Sample sample,Action<bool,string>? require=null)
    {
        var snapshot=new TerrainParameterSnapshot();snapshot.Capture(sample.Resource,sample.Prefix);
        foreach(var pair in sample.Values)
        {
            bool same=BitConverter.DoubleToInt64Bits(snapshot[pair.Key])==BitConverter.DoubleToInt64Bits(pair.Value);
            string message="Numeric settings changed across GC/concurrent capture: "+sample.Resource.GetType().Name+"."+pair.Key;
            if(require!=null)require(same,message);else if(!same)throw new InvalidOperationException(message);
        }
        return sample.Values.Count;
    }

    private static void ForceGc()
    {
        GC.Collect(GC.MaxGeneration,GCCollectionMode.Forced,true,true);
        GC.WaitForPendingFinalizers();
        GC.Collect(GC.MaxGeneration,GCCollectionMode.Forced,true,true);
    }
}
