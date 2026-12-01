using Godot;
using PredatorIsle.Rendering;
using PredatorIsle.Terrain;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

/// <summary>Actual material startup, fallback behavior and native array-layer equality.</summary>
internal static class CliffStartupFallbackChecks
{
    private const string FallbackPath="res://materials/cliff_ambient_normals.tres";
    private const string Parameter="cliff_ambient_normals";
    private static readonly MethodInfo Setup=typeof(ChunkTerrain).GetMethod("SetupMaterials",BindingFlags.Instance|BindingFlags.NonPublic)
        ??throw new InvalidOperationException("Actual terrain material setup is unavailable.");

    internal static D Run(Action<bool,string> require,D result)
    {
        // The caller owns this result even when an assertion or cleanup throws.
        // Only scalar values/arrays enter the report; no borrowed Resource is retained.
        using var cases=new A();
        using var referenceObservations=new A();
        bool cachedBefore=ResourceLoader.HasCached(FallbackPath);
        bool deferred=false,cacheAbsentAfterSetup=false;
        long[] referencesBefore=Array.Empty<long>(),referencesAfter=Array.Empty<long>();
        int[] gcBefore=Array.Empty<int>();
        Texture2D[] borrowed=Array.Empty<Texture2D>();
        CliffNormalSettings? savedOwner=null;
        CliffNormalLayer[] savedLayers=Array.Empty<CliffNormalLayer>();
        int layerComparisons=0;
        string[] canonicalLayers=Array.Empty<string>();
        Exception? primary=null;
        result["cases"]=cases;
        result["reference_observations"]=referenceObservations;
        result["functional_cases_passed"]=false;
        result["fixture_body_completed"]=false;
        result["owner_disposal_completed"]=false;
        result["borrowed_texture_references_balanced"]=false;
        result["renderer"]=RenderingServer.GetCurrentRenderingMethod();
        result["adapter"]=RenderingServer.GetVideoAdapterName();
        using(var compression=ProjectSettings.GetSetting("rendering/textures/vram_compression/compress_with_gpu"))
            result["compression_with_gpu"]=compression;
        result["scope"]="Actual detached ChunkTerrain.SetupMaterials and public refresh with saved world/ring/cliff resources. Four LOD materials; exact native layer bytes and cliff uniforms versus the unchanged builder. The first setup's cache/binding observation is captured before cases that intentionally load the fallback. Baseline is expected to fail only that optimization gate; all behavior assertions still execute. The handled invalid-collection exception proves initial fallback restoration and later prior-state preservation; no native error is suppressed. A native-null build's existing GD.PushError remains a failure path and is not deliberately induced here. No forced GC, memory threshold, timing acceptance, whole-game rendering or prior crash-cause claim. Counts and GC counters are observational at the listed case boundaries; collection does not excuse a count mismatch. Saved source root/layers stay managed-live through the unchanged terminal checks. Completed and partial observations are caller-owned and emitted on failure; body and cleanup exceptions remain distinct. Phase/report work adds diagnostic allocations and is not a performance measurement.";

        void Update()
        {
            result["fallback_cached_before"]=cachedBefore;
            result["saved_builtin_initial_fallback_deferred"]=deferred;
            result["saved_builtin_fallback_cache_absent_after_setup"]=cacheAbsentAfterSetup;
            result["native_layer_comparisons"]=layerComparisons;
            result["canonical_layer_sha256"]=canonicalLayers;
            result["borrowed_texture_references_before"]=referencesBefore;
            result["borrowed_texture_references_after"]=referencesAfter;
            result["gc_collection_counts_before"]=gcBefore;
        }
        void Observe(string phase)
        {
            Update();
            using var item=ReferenceObservation(phase,borrowed);
            referenceObservations.Add(item);
            GD.Print("CLIFF_STARTUP_FALLBACK_PHASE "+Json.Stringify(item));
            Console.Out.Flush();
        }
        Update();
        try
        {
            require(!cachedBefore,"The isolated startup fixture requires a process with no cached fallback cliff array.");
            using(var owner=new Owner())
            {
                try
                {
                    var terrain=owner.Terrain;
                    var saved=terrain.cliff_normal_settings as CliffNormalSettings
                        ??throw new InvalidOperationException("Saved terrain did not provide built-in cliff settings.");
                    savedOwner=saved;savedLayers=saved.layers.ToArray();
                    require(saved.GetType()==typeof(CliffNormalSettings)&&saved.layers.Count==6,
                        "The control must use the exact saved six-layer built-in configuration.");
                    borrowed=saved.layers.Select(layer=>layer.normal_texture
                        ??throw new InvalidOperationException("Saved cliff layer has no texture.")).ToArray();
                    referencesBefore=References(borrowed);
                    gcBefore=Collections();
                    result["saved_root_id"]=saved.GetInstanceId().ToString();
                    result["saved_layer_ids"]=savedLayers.Select(layer=>layer.GetInstanceId().ToString()).ToArray();
                    result["borrowed_texture_ids"]=borrowed.Select(texture=>texture.GetInstanceId().ToString()).ToArray();
                    Observe("before_saved_startup");
        
                    owner.Start(saved);
                    cacheAbsentAfterSetup=!ResourceLoader.HasCached(FallbackPath);
                    deferred=owner.Materials().All(material=>Texture(material)?.ResourcePath!=FallbackPath);
                    // Record the optimization observation without aborting the baseline.
                    // The mode hook makes it decisive after all behavior checks finish.
                    using(var item=new D{["case"]="saved_builtin",["initial_fallback_deferred"]=deferred,
                        ["fallback_cache_absent_after_setup"]=cacheAbsentAfterSetup,["lod_materials"]=terrain._lod_materials.Count})
                        cases.Add(item);
                    terrain._refresh_cliff_settings(true);owner.Remember();
                    var actual=terrain._cliff_array??throw new InvalidOperationException("Configured cliff build returned no array.");
                    require(actual.GetLayers()==6,"Saved startup did not construct its configured six-layer array.");
                    VerifyBindings(owner,actual,require);
                    using(var expected=saved.build_texture_array()
                        ??throw new InvalidOperationException("Unchanged canonical builder returned no comparison array."))
                        canonicalLayers=CompareLayers(actual,expected,require,ref layerComparisons);
                    using(var expected=saved.uniforms())VerifyUniforms(owner,expected,require);
                    using(var expected=saved.texture_signature())
                        require(expected.RecursiveEqual(terrain._cliff_texture_cache),"Startup changed the published texture signature.");
                    var signature=terrain._cliff_texture_cache;var uniforms=terrain._cliff_uniform_cache;
                    terrain._refresh_cliff_settings();owner.Remember();
                    require(ReferenceEquals(actual,terrain._cliff_array)&&ReferenceEquals(signature,terrain._cliff_texture_cache)&&
                        ReferenceEquals(uniforms,terrain._cliff_uniform_cache),"An unchanged refresh rebuilt or republished cliff data.");
                    Observe("saved_builtin_completed");
        
                    owner.Start(null);
                    var fallback=RequireFallback(owner,require);
                    terrain._refresh_cliff_settings(true);owner.Remember();
                    VerifyBindings(owner,fallback,require);
                    require(terrain._cliff_array is null,"Absent configuration unexpectedly created a configured array.");
                    AddCase(cases,"absent_configuration",true);Observe("absent_configuration_completed");
        
                    var custom=owner.Own(new CliffRefreshFixture{State=State(owner,borrowed[0])});
                    VerifyCustom(owner,custom,custom.State,require);AddCase(cases,"custom_resource",true);Observe("custom_resource_completed");
                    var derived=owner.Own(new CliffRefreshDerivedFixture{State=State(owner,borrowed[0])});
                    owner.Own((A)derived.layers);
                    VerifyCustom(owner,derived,derived.State,require);AddCase(cases,"derived_builtin_resource",true);Observe("derived_builtin_resource_completed");
        
                    // A direct built-in call throws before any Godot error is emitted.
                    // The exception remains observable; the fixture handles only this
                    // intentionally invalid required collection, without filtering logs.
                    var invalid=owner.Own(new CliffNormalSettings());
                    owner.Own((A)invalid.layers);invalid.layers=null!;
                    owner.Start(invalid);
                    signature=terrain._cliff_texture_cache;uniforms=terrain._cliff_uniform_cache;
                    bool threw=false;
                    try{terrain._refresh_cliff_settings(true);}
                    catch(NullReferenceException){threw=true;}
                    owner.Remember();
                    require(threw,"Invalid built-in configuration no longer propagated its original managed failure.");
                    RequireFallback(owner,require);
                    require(terrain._cliff_array is null&&ReferenceEquals(signature,terrain._cliff_texture_cache)&&
                        ReferenceEquals(uniforms,terrain._cliff_uniform_cache),"Failed initial refresh published partial configured state.");
                    AddCase(cases,"failed_builtin_restores_fallback",true);Observe("failed_builtin_restores_fallback_completed");
        
                    invalid.layers=saved.layers; // Borrow the unchanged source collection.
                    terrain._refresh_cliff_settings(true);owner.Remember();
                    var recovered=terrain._cliff_array??throw new InvalidOperationException("Corrected configuration did not recover.");
                    VerifyBindings(owner,recovered,require);
                    using(var expected=saved.build_texture_array()
                        ??throw new InvalidOperationException("Canonical recovery builder failed."))
                        CompareLayers(recovered,expected,require,ref layerComparisons);
                    using(var expected=invalid.uniforms())VerifyUniforms(owner,expected,require);
                    signature=terrain._cliff_texture_cache;uniforms=terrain._cliff_uniform_cache;
                    invalid.layers=null!;
                    threw=false;
                    try{terrain._refresh_cliff_settings(true);}
                    catch(NullReferenceException){threw=true;}
                    owner.Remember();
                    require(threw&&ReferenceEquals(recovered,terrain._cliff_array)&&
                        ReferenceEquals(signature,terrain._cliff_texture_cache)&&ReferenceEquals(uniforms,terrain._cliff_uniform_cache),
                        "A later failed refresh replaced the valid prior configured state.");
                    VerifyBindings(owner,recovered,require);
                    AddCase(cases,"recovery_and_later_failure_preserve_prior",true);Observe("recovery_and_later_failure_preserve_prior_completed");
        
                    // A changed source between setup and first refresh cannot leave the
                    // deferred initial slot empty when its new configuration is absent.
                    owner.Start(saved);terrain.cliff_normal_settings=null;
                    terrain._refresh_cliff_settings(true);owner.Remember();
                    RequireFallback(owner,require);AddCase(cases,"source_removed_after_setup",true);Observe("source_removed_after_setup_completed");
        
                    Observe("before_empty_builtin_compression");
                    var empty=owner.Own(new CliffNormalSettings());owner.Own((A)empty.layers);
                    owner.Start(empty);terrain._refresh_cliff_settings(true);owner.Remember();
                    var neutral=terrain._cliff_array??throw new InvalidOperationException("Empty built-in settings lost their neutral array.");
                    require(neutral.GetLayers()==1,"Empty built-in settings changed the original neutral-layer count.");
                    VerifyBindings(owner,neutral,require);
                    using(var expected=empty.build_texture_array()
                        ??throw new InvalidOperationException("Canonical neutral builder failed."))
                        CompareLayers(neutral,expected,require,ref layerComparisons);
                    using(var expected=empty.uniforms())VerifyUniforms(owner,expected,require);
                    AddCase(cases,"empty_builtin_neutral_array",true);Observe("empty_builtin_neutral_array_completed");
                    result["fixture_body_completed"]=true;
                    Observe("before_owner_dispose");
                }
                catch(Exception error)
                {
                    // The using block can subsequently throw during disposal.
                    // Keep the body exception before that cleanup begins.
                    result["fixture_body_exception"]=error.ToString();
                    Update();throw;
                }
            }
            result["owner_disposal_completed"]=true;
            referencesAfter=References(borrowed);
            result["borrowed_texture_references_balanced"]=referencesBefore.AsSpan().SequenceEqual(referencesAfter);
            Observe("after_owner_dispose");
            require(referencesBefore.AsSpan().SequenceEqual(referencesAfter),
                "The fixture's completed startup/cleanup changed native reference counts on borrowed saved textures.");
            require(borrowed.All(GodotObject.IsInstanceValid),"A saved source texture was disposed.");
            result["functional_cases_passed"]=true;
            return result;
        }
        catch(Exception error)
        {
            primary=error;result["fixture_exception"]=error.ToString();Update();throw;
        }
        finally
        {
            try
            {
                // Capture even when a body, disposal or terminal assertion fails.
                // Invalid wrappers are explicit; they are never queried for native counts.
                using var final=ReferenceObservation("fixture_exit",borrowed);
                referenceObservations.Add(final);
                result["saved_root_valid_at_exit"]=savedOwner is not null&&GodotObject.IsInstanceValid(savedOwner);
                result["saved_layer_valid_at_exit"]=savedLayers.Select(layer=>GodotObject.IsInstanceValid(layer)?1:0).ToArray();
                result["gc_collection_counts_at_exit"]=Collections();
                Update();
            }
            catch(Exception observationError)
            {
                result["exit_observation_exception"]=observationError.ToString();
                if(primary is null)throw;
            }
            finally
            {
                GC.KeepAlive(savedOwner);GC.KeepAlive(savedLayers);GC.KeepAlive(borrowed);
            }
        }
    }

    private static int[] Collections()=>new[]{GC.CollectionCount(0),GC.CollectionCount(1),GC.CollectionCount(2)};
    private static D ReferenceObservation(string phase,Texture2D[] textures)
    {
        var valid=textures.Select(GodotObject.IsInstanceValid).ToArray();
        var counts=textures.Select((texture,index)=>valid[index]?(long)texture.GetReferenceCount():-1L).ToArray();
        return new D{["phase"]=phase,["texture_native_reference_counts"]=counts,
            ["texture_valid"]=valid.Select(value=>value?1:0).ToArray(),["gc_collection_counts"]=Collections(),
            ["invalid_reference_count_sentinel"]=-1};
    }

    private static void AddCase(A cases,string name,bool passed)
    {using var value=new D{["case"]=name,["passed"]=passed};cases.Add(value);}

    private static CliffRefreshProbeState State(Owner owner,Texture2D borrowed)
    {
        var signature=owner.Own(new A());using(var value=Variant.From(borrowed))signature.Add(value);
        return new CliffRefreshProbeState{Signature=signature,
            Uniforms=owner.Own(new D{["macro_detail_strength"]=.375,["cliff_normal_debug"]=2}),
            Built=owner.Own(SmallTexture())};
    }
    private static void VerifyCustom(Owner owner,Resource source,CliffRefreshProbeState state,Action<bool,string> require)
    {
        owner.Start(source);RequireFallback(owner,require);
        require(state.UniformCalls==0&&state.SignatureCalls==0&&state.BuildCalls==0,
            "Setup invoked custom methods before its established refresh point.");
        owner.Terrain._refresh_cliff_settings(true);owner.Remember();
        require(state.UniformCalls==1&&state.SignatureCalls==1&&state.BuildCalls==1,
            "Custom or subclass dispatch bypassed its actual Godot methods.");
        VerifyBindings(owner,state.Built!,require);VerifyUniforms(owner,state.Uniforms,require);
        require(state.Signature.Count==1&&state.Uniforms.Count==2&&
            state.Signature.RecursiveEqual(owner.Terrain._cliff_texture_cache)&&state.Uniforms.RecursiveEqual(owner.Terrain._cliff_uniform_cache),
            "Refresh changed or disposed cached custom return containers.");
    }
    private static Texture2DArray SmallTexture()
    {
        using var image=Image.CreateEmpty(2,2,false,Image.Format.Rgba8);image.Fill(new Color(.5f,.5f,1));
        var typed=new Godot.Collections.Array<Image>();using A images=(A)typed;typed.Add(image);
        var result=new Texture2DArray();
        if(result.CreateFromImages(typed)==Error.Ok)return result;
        result.Dispose();throw new InvalidOperationException("Fixture comparison texture creation failed.");
    }
    private static Texture2DArray? Texture(ShaderMaterial material)
    {
        using var value=material.GetShaderParameter(Parameter);
        return value.VariantType==Variant.Type.Object?value.AsGodotObject() as Texture2DArray:null;
    }
    private static Texture2DArray RequireFallback(Owner owner,Action<bool,string> require)
    {
        var fallback=Texture(owner.Terrain._terrain_material)
            ??throw new InvalidOperationException("Required fallback texture is missing.");
        require(fallback.ResourcePath==FallbackPath&&fallback.GetLayers()==9,
            "Fallback identity or its original nine-layer layout changed.");
        VerifyBindings(owner,fallback,require);return fallback;
    }
    private static void VerifyBindings(Owner owner,Texture2DArray expected,Action<bool,string> require)
    {
        require(GodotObject.IsInstanceValid(expected),"Expected texture array was disposed.");
        foreach(var material in owner.Materials())
            require(Texture(material)==expected,"An LOD material did not retain the same expected cliff array.");
    }
    private static void VerifyUniforms(Owner owner,D expected,Action<bool,string> require)
    {
        foreach(var pair in expected)
        {
            using var key=pair.Key;using var value=pair.Value;using var name=key.AsStringName();
            byte[] bytes=GD.VarToBytes(value);
            foreach(var material in owner.Materials())
            {
                using var actual=material.GetShaderParameter(name);
                require(bytes.AsSpan().SequenceEqual(GD.VarToBytes(actual)),"Cliff uniform changed: "+name);
            }
        }
    }
    private static string[] CompareLayers(Texture2DArray actual,Texture2DArray expected,Action<bool,string> require,ref int comparisons)
    {
        require(actual.GetLayers()==expected.GetLayers()&&actual.GetWidth()==expected.GetWidth()&&actual.GetHeight()==expected.GetHeight(),
            "Configured texture array dimensions differ from the unchanged builder.");
        var hashes=new string[actual.GetLayers()];
        for(int i=0;i<hashes.Length;i++)
        {
            using var left=actual.GetLayerData(i)??throw new InvalidOperationException("Actual native layer readback is unavailable.");
            using var right=expected.GetLayerData(i)??throw new InvalidOperationException("Canonical native layer readback is unavailable.");
            byte[] leftBytes=left.GetData(),rightBytes=right.GetData();
            require(!left.IsEmpty()&&left.GetSize()==right.GetSize()&&left.GetFormat()==right.GetFormat()&&
                left.HasMipmaps()==right.HasMipmaps()&&leftBytes.AsSpan().SequenceEqual(rightBytes),
                "Native cliff layer bytes/format/mips differ at layer "+i);
            hashes[i]=Convert.ToHexString(SHA256.HashData(leftBytes)).ToLowerInvariant();comparisons++;
        }
        return hashes;
    }
    private static long[] References(IEnumerable<Texture2D> textures)=>textures.Select(texture=>(long)texture.GetReferenceCount()).ToArray();

    private sealed class Owner:IDisposable
    {
        internal ChunkTerrain Terrain{get;}=new();
        private readonly HashSet<IDisposable> containers=new(ReferenceEqualityComparer.Instance);
        private readonly Dictionary<ulong,Resource> resources=new();
        internal Owner()
        {
            // Use the saved material inputs, without starting numerical workers,
            // native collision preparation or terrain publication.
            Terrain.nested_rings=true;Terrain.maximum_lod=Terrain.ring_settings.outer_rings;
            Terrain.chunk_size=Terrain.ring_settings.base_patch_metres;
            Terrain._settings_snapshot=Terrain.settings;
            Remember();
        }
        internal T Own<T>(T value)where T:class,IDisposable
        {
            if(value is Resource resource)resources.TryAdd(resource.GetInstanceId(),resource);
            else containers.Add(value);
            return value;
        }
        internal void Start(Resource? source)
        {
            Remember();Terrain.cliff_normal_settings=source;Terrain._cliff_array=null;
            Terrain._cliff_texture_cache=Own(new A());Terrain._cliff_uniform_cache=Own(new D());
            try{Setup.Invoke(Terrain,null);}
            catch(TargetInvocationException error)when(error.InnerException is not null)
            {System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(error.InnerException).Throw();throw;}
            finally{Remember();}
            if(Terrain._lod_materials.Count!=4)throw new InvalidOperationException("Saved ring inputs must produce four material levels.");
        }
        internal ShaderMaterial[] Materials()
        {
            using A values=(A)Terrain._lod_materials.Values;
            var result=new ShaderMaterial[values.Count];
            for(int i=0;i<values.Count;i++){using var value=values[i];result[i]=value.As<ShaderMaterial>();}
            return result;
        }
        internal void Remember()
        {
            Own(Terrain._lod_materials);Own(Terrain._cliff_texture_cache);Own(Terrain._cliff_uniform_cache);
            Own(Terrain._ground_uniform_cache);Own((A)Terrain._extension_materials);Own((A)Terrain._feature_materials);
            foreach(var material in Materials())Own(material);
            if(Terrain._terrain_material is not null)Own(Terrain._terrain_material);
            if(Terrain._swamp_water_material is not null)Own(Terrain._swamp_water_material);
            foreach(var material in Terrain._extension_materials)Own(material);
            foreach(var material in Terrain._feature_materials)Own(material);
            if(Terrain._cliff_array is not null)Own(Terrain._cliff_array);
            foreach(string name in new[]{"flightMask","middleMask","flightTexture","middleTexture"})
                if(typeof(ChunkTerrain).GetField(name,BindingFlags.Instance|BindingFlags.NonPublic)?.GetValue(Terrain) is Resource resource)
                    Own(resource);
        }
        public void Dispose()
        {
            Remember();
            // All recorded generated resources were created solely by this
            // detached fixture. Shared shaders/banks and exported settings were
            // never enrolled. Keep aliases alive through the real terminal reset.
            Terrain.cliff_normal_settings=null;Terrain._ExitTree();Remember();Terrain.Free();
            foreach(var value in containers)value.Dispose();
            foreach(var value in resources.Values.Reverse())value.Dispose();
            containers.Clear();resources.Clear();
        }
    }
}
