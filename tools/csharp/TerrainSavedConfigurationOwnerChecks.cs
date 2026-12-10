using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using PredatorIsle.Terrain;
using PredatorIsle.Rendering;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

internal static class TerrainSavedConfigurationOwnerChecks
{
    internal static D Run(Action<bool,string> require)
    {
        int immediateCases=VerifyImmediateOwnership(require);
        using var owner=new TerrainSavedConfigurationOwner();
        using var nativeOwner=new A{owner};
        var roots=new Dictionary<string,Resource>(StringComparer.Ordinal);
        foreach(string path in TerrainSavedConfiguration.Paths)roots.Add(path,owner.Acquire(path));
        int slots=owner.SlotCount,references=owner.RetainedReferences;
        var resources=owner.RetainedResources;
        var graph=resources.ToDictionary(value=>value.GetInstanceId());
        require(slots==24&&references>=resources.Length&&owner.GetReferenceCount()>=2,
            "The fixed-source owner did not cover its finite catalog while retained by a native owner");
        var textures=resources.Where(value=>value is Texture2D or TextureLayered).Select(value=>value.GetInstanceId()).Order().ToArray();
        require(textures.Length==6&&!resources.Any(value=>value is Image),
            "Fixed saved ownership omitted textures or materialized nonpersistent CPU Image views");
        byte[] before=Snapshot(roots,graph);
        for(int cycle=0;cycle<4;cycle++)
        {
            using(var terrain=new ChunkTerrain())
            {
                require(terrain.settings.GetInstanceId()==roots[CaveSavedConfigurationChecks.RootPaths[0]].GetInstanceId()&&
                    terrain.cave_settings.GetInstanceId()==roots[CaveSavedConfigurationChecks.RootPaths[1]].GetInstanceId(),
                    "A real terrain constructor changed the saved source identity");
                require(terrain.ring_settings.GetInstanceId()==roots["res://config/world/terrain_rings.tres"].GetInstanceId()&&
                    terrain.ring_settings.base_patch_metres==32&&terrain.ring_settings.outer_rings==3,
                    "The deferred ring preset lost its saved identity or terrain hierarchy");
                terrain.Free();
            }
            GC.Collect();GC.WaitForPendingFinalizers();GC.Collect();
            require(owner.SlotCount==slots&&owner.RetainedReferences==references&&
                owner.RetainedResources.Select(value=>value.GetInstanceId()).Order().SequenceEqual(graph.Keys.Order()),
                "Sequential owners grew or replaced fixed saved ownership");
            foreach(var resource in resources)require(resource.GetReferenceCount()>=2,
                "A fixed saved C# resource lost native ownership across an owner-free interval");
            require(before.AsSpan().SequenceEqual(Snapshot(roots,graph)),
                "Fixed source ownership changed exact saved numeric/storage/packed bytes");
        }
        var saved=(TerrainConfiguration)roots[CaveSavedConfigurationChecks.RootPaths[0]];
        require(saved.jungle.GetInstanceId()==roots["res://config/biomes/jungle_settings.tres"].GetInstanceId()&&
            saved.jungle is PredatorIsle.Biomes.JungleSettings,
            "The reload-safe jungle resource lost its saved identity or runtime script type");
        using(var properties=(A)saved.GetPropertyList())
        {
            var jungle=properties.Select(value=>value.AsGodotDictionary()).Single(p=>p["name"].AsString()=="jungle");
            require(jungle["hint"].AsInt32()==(int)PropertyHint.ResourceType&&jungle["hint_string"].AsString().Contains("JungleSettings"),
                "The reload-safe jungle setting lost its Inspector resource restriction");
        }
        using(var clone=(TerrainConfiguration)saved.DuplicateDeep(Resource.DeepDuplicateMode.All))
        using(var cloneScope=new TerrainResourceScope())
        {
            cloneScope.Retain(clone);clone.grass_hill_height+=9.125;
            using(var overridden=new ChunkTerrain{settings=clone})
            {
                using var alternateRings=new TerrainRingSettings{render_distance_metres=12000};
                overridden.ring_settings=alternateRings;
                require(ReferenceEquals(overridden.settings,clone)&&!ReferenceEquals(clone,saved)&&
                    clone.forest.GetInstanceId()!=saved.forest.GetInstanceId()&&
                    ReferenceEquals(overridden.ring_settings,alternateRings),
                    "The saved facade replaced an exported override or changed deep cloning");
                overridden.Free();
            }
            bool rejected=false;try{owner.Refresh(CaveSavedConfigurationChecks.RootPaths[0],clone);}
            catch(InvalidOperationException){rejected=true;}
            require(rejected&&owner.SlotCount==slots&&owner.RetainedReferences==references&&
                before.AsSpan().SequenceEqual(Snapshot(roots,graph)),
                "A private clone entered fixed saved ownership or modified its source");
            bool unknown=false;try{owner.Acquire("res://config/world/not_a_fixed_source.tres");}
            catch(ArgumentOutOfRangeException){unknown=true;}
            TerrainSavedConfiguration.RefreshIfFixed("res://config/world/not_a_fixed_source.tres",clone);
            require(unknown&&owner.SlotCount==slots,"A dynamic path created a persistent saved slot");
        }
        var childRefresh=VerifySameRootChildRefresh(owner,roots,require);
        int replacements=0;
        foreach(string path in new[]{CaveSavedConfigurationChecks.RootPaths[2],CaveSavedConfigurationChecks.RootPaths[3]})
        {
            var previous=owner.SlotIdentity(path);var oldRoot=owner.Acquire(path);
            byte[] fileBefore=File.ReadAllBytes(ProjectSettings.GlobalizePath(path));
            byte[] uniformsBefore=GD.VarToBytes(oldRoot.Call("uniforms"));
            var updated=ResourceLoader.Load<Resource>(path,"",ResourceLoader.CacheMode.Replace);
            require(updated is not null,"The fixed saved replacement fixture failed to reload its existing asset");
            owner.Refresh(path,updated!);TerrainSavedConfiguration.RefreshIfFixed(path,updated!);
            require(!ReferenceEquals(previous,owner.SlotIdentity(path))&&
                TerrainSavedConfigurationOwner.RetainedBySlot(previous)==0&&!TerrainSavedConfigurationOwner.SlotHasRoot(previous),
                "Fixed-slot replacement retained the old graph or skipped a same-instance refresh");
            require(owner.SlotCount==slots&&GodotObject.IsInstanceValid(oldRoot)&&
                uniformsBefore.AsSpan().SequenceEqual(GD.VarToBytes(updated!.Call("uniforms")))&&
                fileBefore.AsSpan().SequenceEqual(File.ReadAllBytes(ProjectSettings.GlobalizePath(path))),
                "Fixed replacement changed material values/assets or disposed a borrowed root");
            replacements++;
        }
        var retained=owner.RetainedResources;
        require(!retained.Any(value=>value is Image)&&
            retained.Where(value=>value is Texture2D or TextureLayered).Select(value=>value.GetInstanceId()).Order().SequenceEqual(textures),
            "Fixed replacement retained image readback views or changed saved texture identities");
        owner.Dispose();
        require(owner.ReleaseCount==1&&owner.SlotCount==0&&owner.RetainedReferences==0&&owner.RetainedResources.Length==0,
            "Explicit tracked-owner disposal retained its private containers while a native Array still owns it");
        owner.Dispose(); // Same owner boundary used by a later ALC callback.
        require(owner.ReleaseCount==1&&retained.All(GodotObject.IsInstanceValid),
            "Repeated tracked-owner disposal touched borrowed resources or repeated native-container disposal");
        bool stopped=false;try{owner.Acquire(CaveSavedConfigurationChecks.RootPaths[0]);}
        catch(ObjectDisposedException){stopped=true;}
        require(stopped,"A terminal saved owner admitted a new acquisition");
        using(var hotReloadOrder=new TerrainSavedConfigurationOwner())
        {
            var borrowed=hotReloadOrder.Acquire(CaveSavedConfigurationChecks.RootPaths[0]);
            hotReloadOrder.Dispose(); // Models script-instance removal first.
            hotReloadOrder.Dispose(); // Models later ALC/global owner disposal.
            require(hotReloadOrder.ReleaseCount==1&&hotReloadOrder.RetainedReferences==0&&GodotObject.IsInstanceValid(borrowed),
                "Hot-reload-style repeated owner release changed a borrowed source or repeated native cleanup");
        }
        return new D{["fixed_slots"]=slots,["retained_references_before_replace"]=references,
            ["unique_retained_resources_before_replace"]=resources.Length,["fixed_texture_resources"]=textures.Length,
            ["retained_image_views"]=0,["immediate_exact_ownership_cases"]=immediateCases,
            ["owner_free_gc_intervals"]=4,["replace_paths_exercised"]=replacements,
            ["same_root_child_refresh"]=childRefresh,
            ["exact_storage_bytes_preserved"]=true,["native_owner_during_dispose"]=true,
            ["borrowed_resources_valid_after_release"]=true,["repeated_owner_dispose_safe"]=true,
            ["scope"]="Actual fixed default constructors, native/managed source retention and exact storage bytes; unchanged clone/override behavior; both Replace paths; tracked-owner cleanup while native-retained. Owner-level unload ordering simulated; not actual collectible-editor reload or proof of the separate exit139 cause."};
    }

    // These checks run before the existing forced-GC intervals. Garbage
    // collection must not be required to balance a holder's native references.
    private static int VerifyImmediateOwnership(Action<bool,string> require)
    {
        var holderType=typeof(TerrainSavedConfigurationOwner).GetNestedType("HeldGraph",BindingFlags.NonPublic)
            ??throw new InvalidOperationException("Missing actual saved graph holder");
        var constructor=holderType.GetConstructor(BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public,
            null,new[]{typeof(Resource)},null)
            ??throw new InvalidOperationException("Missing actual saved graph constructor");
        IDisposable CreateSaved(Resource root)=>(IDisposable)constructor.Invoke(new object[]{root});
        IDisposable CreateScope(Resource root)
        {
            var scope=new TerrainResourceScope();
            try{scope.Retain(root);return scope;}
            catch{scope.Dispose();throw;}
        }

        using(var leaf=new Resource())
        {
            CheckImmediateGraph(new[]{leaf},CreateSaved,"saved leaf",require);
            CheckImmediateGraph(new[]{leaf},CreateScope,"scope leaf",require);
        }

        using var root=new TerrainResourceScopeFixture();
        using var direct=new Resource();
        using var arrayOnly=new Resource();
        using var dictionaryOnly=new Resource();
        using var outerArray=root.nested_array;
        using var outerDictionary=root.nested_dictionary;
        using var innerDictionary=new D();
        using var innerArray=new A();
        root.direct=direct;
        // Exercise recursive dictionary-in-array, array-in-dictionary and
        // shared resources without leaving any owning fixture Variants live.
        using(Variant key="direct")using(Variant value=direct)innerDictionary[key]=value;
        using(Variant key="array_child")using(Variant value=arrayOnly)innerDictionary[key]=value;
        using(Variant value=innerDictionary)outerArray.Add(value);
        using(Variant value=dictionaryOnly)innerArray.Add(value);
        using(Variant value=arrayOnly)innerArray.Add(value);
        using(Variant key="dictionary_child")using(Variant value=innerArray)outerDictionary[key]=value;
        try
        {
            var graph=new Resource[]{root,direct,arrayOnly,dictionaryOnly};
            // Repeat to expose accumulation or incorrect deduplication.
            for(int cycle=0;cycle<3;cycle++)
            {
                CheckImmediateGraph(graph,CreateSaved,"saved nested graph",require);
                CheckImmediateGraph(graph,CreateScope,"scope nested graph",require);
                require(root.NumericGetterReads==0,"Saved ownership traversed unrelated scalar properties");
            }
        }
        finally
        {
            root.direct=null;
            outerArray.Clear();outerDictionary.Clear();
            innerDictionary.Clear();innerArray.Clear();
        }
        return 8;
    }

    private static void CheckImmediateGraph(Resource[] graph,Func<Resource,IDisposable> create,
        string label,Action<bool,string> require)
    {
        static int[] Collections()=>new[]{GC.CollectionCount(0),GC.CollectionCount(1),GC.CollectionCount(2)};
        static long[] Counts(Resource[] resources)=>resources.Select(resource=>(long)resource.GetReferenceCount()).ToArray();
        var gcBefore=Collections();
        var before=Counts(graph);
        long[] retained;
        int count;
        int[] gcRetained;
        var holder=create(graph[0]);
        try
        {
            count=holder is TerrainResourceScope scope?scope.Count:TerrainSavedConfigurationOwner.RetainedBySlot(holder);
            retained=Counts(graph);
            gcRetained=Collections();
        }
        finally{holder.Dispose();}
        var after=Counts(graph);
        var gcAfter=Collections();
        string counts=$"{label}: {string.Join(",",before)} -> {string.Join(",",retained)} -> {string.Join(",",after)}";
        require(gcBefore.SequenceEqual(gcRetained)&&gcBefore.SequenceEqual(gcAfter),
            "Immediate ownership fixture collected during its measurement: "+counts);
        require(count==graph.Length&&retained.SequenceEqual(before.Select(value=>value+1)),
            "A holder must retain exactly one native reference per unique resource: "+counts);
        require(after.SequenceEqual(before)&&graph.All(GodotObject.IsInstanceValid),
            "Holder disposal must immediately balance every native reference: "+counts);
        holder.Dispose();
        require(Counts(graph).SequenceEqual(before),"Repeated holder disposal changed a borrowed resource: "+counts);
    }

    private static D VerifySameRootChildRefresh(TerrainSavedConfigurationOwner owner,
        Dictionary<string,Resource> roots,Action<bool,string> require)
    {
        string path=CaveSavedConfigurationChecks.RootPaths[2];
        var root=(CliffNormalSettings)roots[path];var originalLayers=root.layers;
        require(originalLayers.Count>0&&originalLayers[0] is not null,
            "The saved cliff graph has no child for the same-root replacement fixture");
        var original=originalLayers[0];ulong originalId=original.GetInstanceId(),rootId=root.GetInstanceId();
        int slots=owner.SlotCount,references=owner.RetainedReferences;
        var baseline=owner.RetainedResources.ToDictionary(value=>value.GetInstanceId());
        byte[] before=Snapshot(roots,baseline),fileBefore=File.ReadAllBytes(ProjectSettings.GlobalizePath(path));
        byte[] uniformsBefore=GD.VarToBytes(root.uniforms());
        var created=new List<CliffNormalLayer>();var retiredSlots=new List<object>();
        const int cycles=8;
        try
        {
            for(int cycle=0;cycle<cycles;cycle++)
            {
                // Change only child identity. A shallow copy preserves the
                // six native texture identities and every material setting.
                var replacement=(CliffNormalLayer)original.Duplicate();created.Add(replacement);
                var previous=owner.SlotIdentity(path);retiredSlots.Add(previous);
                originalLayers[0]=replacement;
                owner.Refresh(path,root);TerrainSavedConfiguration.RefreshIfFixed(path,root);
                ulong currentId=replacement.GetInstanceId();
                var expected=baseline.Keys.Where(id=>id!=originalId).Append(currentId).Order();
                require(root.GetInstanceId()==rootId&&ReferenceEquals(root.layers,originalLayers)&&
                    replacement.normal_texture?.GetInstanceId()==original.normal_texture?.GetInstanceId()&&
                    uniformsBefore.AsSpan().SequenceEqual(GD.VarToBytes(root.uniforms())),
                    "Same-root child refresh altered the saved root, collection, texture or material values");
                require(owner.SlotCount==slots&&owner.RetainedReferences==references&&
                    owner.RetainedResources.Select(value=>value.GetInstanceId()).Order().SequenceEqual(expected),
                    "Repeated same-root refresh retained a retired child or grew the current saved graph");
                require(retiredSlots.All(slot=>TerrainSavedConfigurationOwner.RetainedBySlot(slot)==0&&
                    !TerrainSavedConfigurationOwner.SlotHasRoot(slot)),
                    "Same-root refresh left a previous graph holder live");
                require(created.All(GodotObject.IsInstanceValid)&&GodotObject.IsInstanceValid(original),
                    "Refreshing private holders disposed a still-owned borrowed child");
            }
        }
        finally
        {
            // The shared cached source is restored even after a failed check.
            // Retire private child references before disposing owned duplicates.
            originalLayers[0]=original;root.layers=originalLayers;
            owner.Refresh(path,root);TerrainSavedConfiguration.RefreshIfFixed(path,root);
            foreach(var replacement in created)replacement.Dispose();
        }
        require(owner.SlotCount==slots&&owner.RetainedReferences==references&&
            owner.RetainedResources.Select(value=>value.GetInstanceId()).Order().SequenceEqual(baseline.Keys.Order())&&
            before.AsSpan().SequenceEqual(Snapshot(roots,baseline))&&
            fileBefore.AsSpan().SequenceEqual(File.ReadAllBytes(ProjectSettings.GlobalizePath(path))),
            "Restoring the saved child did not restore exact graph identities, values, bounds and asset bytes");
        return new D{["cycles"]=cycles,["root_identity_unchanged"]=true,["current_child_only"]=true,
            ["retired_holders_empty"]=true,["fixed_slots_and_references_bounded"]=true,
            ["material_values_and_texture_ids_unchanged"]=true,["original_graph_and_asset_restored"]=true};
    }

    private static byte[] Snapshot(Dictionary<string,Resource> roots,Dictionary<ulong,Resource> graph)
    {
        // Reuse the pre-production structural control's independent storage
        // oracle, including full Image-view content instead of incidental IDs.
        return (byte[])typeof(CaveSavedConfigurationChecks).GetMethod("Snapshot",BindingFlags.Static|BindingFlags.NonPublic)!
            .Invoke(null,new object[]{roots,graph})!;
    }
}
