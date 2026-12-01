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
        const int MaximumDisposalRows=256,MaximumDisposalJsonBytes=64*1024;
        var disposalRowTexts=new List<string>();
        int disposalRows=0,disposalRowsOmitted=0,disposalJsonBytes=4;
        int disposalChangedCallbacks=0,disposalDecreasedCallbacks=0;
        bool disposalObservationsComplete=true,disposalPublished=false;
        int disposalErrors=0,disposalErrorOriginalBytes=0;
        long[] priorDisposalCounts=Array.Empty<long>();
        string firstOmittedDisposalRow="",lastDisposalRow="",firstDisposalError="",disposalErrorSha256="";
        string[] canonicalLayers=Array.Empty<string>();
        Exception? primary=null;
        result["cases"]=cases;
        result["reference_observations"]=referenceObservations;
        result["functional_cases_passed"]=false;
        result["fixture_body_completed"]=false;
        result["owner_disposal_completed"]=false;
        result["borrowed_texture_references_balanced"]=false;
        result["disposal_observations_complete"]=true;
        result["disposal_observation_rows"]=0;
        result["disposal_observation_row_limit"]=MaximumDisposalRows;
        result["disposal_json_encoded_byte_limit"]=MaximumDisposalJsonBytes;
        result["disposal_observation_scope"]="Every owner callback is counted. All retained numeric rows appear in disposal_observations_json; its encoded JSON string is capped at 64 KiB, independently of the unchanged report relay limit. A missing row, truncated direct scan or observation error fails completeness. Counts before/after a scan bracket scoped native views; -1 is an invalid-resource sentinel, not an accepted reference delta. Direct holder occurrences do not identify unique native payloads: different managed views can share one payload. Diagnostic allocations can change collection timing; later equality alone would not establish that an ownership cause was fixed.";
        result["disposal_phase_codes"]=new[]{
            "owner_before_exit_tree","owner_after_exit_tree","owner_after_terrain_free",
            "owner_before_container_dispose","owner_after_container_dispose",
            "owner_before_generated_resource_dispose","owner_after_generated_resource_dispose","owner_completed"};
        result["disposal_holder_kind_codes"]=new[]{"none","array","dictionary","other"};
        result["disposal_row_columns"]=new[]{
            "phase_code","ordinal","holder_kind","direct_element_count","elements_observed","scan_complete",
            "refs_before_0","refs_before_1","refs_before_2","refs_before_3","refs_before_4","refs_before_5",
            "refs_after_0","refs_after_1","refs_after_2","refs_after_3","refs_after_4","refs_after_5",
            "gc_before_0","gc_before_1","gc_before_2","gc_after_0","gc_after_1","gc_after_2",
            "direct_occurrences_0","direct_occurrences_1","direct_occurrences_2",
            "direct_occurrences_3","direct_occurrences_4","direct_occurrences_5"};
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
        void ObserveDisposal(string phase,IDisposable? holder,int ordinal,bool inspect)
        {
            disposalRows++;
            try
            {
                if(borrowed.Length!=6)throw new InvalidOperationException("Disposal rows require the actual six saved textures.");
                int phaseCode=phase switch
                {
                    "owner_before_exit_tree"=>0,"owner_after_exit_tree"=>1,"owner_after_terrain_free"=>2,
                    "owner_before_container_dispose"=>3,"owner_after_container_dispose"=>4,
                    "owner_before_generated_resource_dispose"=>5,"owner_after_generated_resource_dispose"=>6,
                    "owner_completed"=>7,_=>throw new InvalidOperationException("Unknown owner-disposal observation phase.")
                };
                long[] Counts()=>borrowed.Select(texture=>GodotObject.IsInstanceValid(texture)
                    ?(long)texture.GetReferenceCount():-1L).ToArray();
                var before=Counts();var gcBeforeScan=Collections();
                var membership=inspect&&holder is not null?DirectBorrowedMembership(holder,borrowed):
                    new[]{-1,0,1,0,0,0,0,0,0};
                var after=Counts();var gcAfterScan=Collections();
                bool changed=!before.AsSpan().SequenceEqual(after)||
                    (priorDisposalCounts.Length!=0&&!priorDisposalCounts.AsSpan().SequenceEqual(after));
                bool decreased=false;
                for(int i=0;i<after.Length;i++)
                    decreased|=after[i]<before[i]||(priorDisposalCounts.Length!=0&&after[i]<priorDisposalCounts[i]);
                if(changed)disposalChangedCallbacks++;
                if(decreased)disposalDecreasedCallbacks++;
                priorDisposalCounts=after;
                var row=new long[30];
                row[0]=phaseCode;row[1]=ordinal;
                row[2]=holder switch{null=>0,A=>1,D=>2,_=>3};
                row[3]=membership[0];row[4]=membership[1];row[5]=membership[2];
                for(int i=0;i<6;i++){row[6+i]=before[i];row[12+i]=after[i];row[24+i]=membership[3+i];}
                for(int i=0;i<3;i++){row[18+i]=gcBeforeScan[i];row[21+i]=gcAfterScan[i];}
                string text=System.Text.Json.JsonSerializer.Serialize(row);
                lastDisposalRow=text;
                // The serializer emits only ASCII digits, minus signs, commas and
                // brackets for long[]. Therefore the enclosing JSON string adds
                // exactly two quotes and no escape expansion. Four bytes includes
                // those quotes and the outer [] before the first numeric row.
                int extra=System.Text.Encoding.UTF8.GetByteCount(text)+(disposalRowTexts.Count==0?0:1);
                if(membership[2]!=1)disposalObservationsComplete=false;
                if(disposalRowTexts.Count>=MaximumDisposalRows||disposalJsonBytes+extra>MaximumDisposalJsonBytes)
                {
                    disposalObservationsComplete=false;disposalRowsOmitted++;
                    if(firstOmittedDisposalRow.Length==0)firstOmittedDisposalRow=text;
                }
                else{disposalRowTexts.Add(text);disposalJsonBytes+=extra;}
            }
            catch(Exception error)
            {
                disposalErrors++;disposalObservationsComplete=false;
                if(disposalErrors==1)
                {
                    string text=error.ToString();
                    var bytes=System.Text.Encoding.UTF8.GetBytes(text);
                    disposalErrorOriginalBytes=bytes.Length;
                    disposalErrorSha256=Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
                    firstDisposalError=text.Length<=1024?text:text[..1024];
                }
                // Keep the original cleanup moving. The terminal completeness
                // assertion fails even if the original reference equality passes.
            }
        }
        void PublishDisposalObservations()
        {
            if(disposalPublished)return;
            // Publish once after original cleanup; do not extend the original
            // pretty-printed reference_observations array with per-holder rows.
            string text="["+string.Join(",",disposalRowTexts)+"]";
            int encodedBytes=System.Text.Encoding.UTF8.GetByteCount(System.Text.Json.JsonSerializer.Serialize(text));
            bool boundExact=encodedBytes==disposalJsonBytes&&encodedBytes<=MaximumDisposalJsonBytes;
            if(!boundExact||disposalRowTexts.Count+disposalRowsOmitted!=disposalRows)disposalObservationsComplete=false;
            result["disposal_observations_complete"]=disposalObservationsComplete;
            result["disposal_observation_rows"]=disposalRows;
            result["disposal_observation_rows_retained"]=disposalRowTexts.Count;
            result["disposal_observation_rows_omitted"]=disposalRowsOmitted;
            result["disposal_reference_change_callbacks"]=disposalChangedCallbacks;
            result["disposal_reference_decrease_callbacks"]=disposalDecreasedCallbacks;
            result["disposal_json_encoded_bytes"]=encodedBytes;
            result["disposal_json_bound_exact"]=boundExact;
            result["disposal_observations_json"]=boundExact?text:"[]";
            result["disposal_first_omitted_row_json"]=firstOmittedDisposalRow;
            result["disposal_last_observed_row_json"]=lastDisposalRow;
            result["disposal_observation_error_count"]=disposalErrors;
            result["disposal_first_error_prefix"]=firstDisposalError;
            result["disposal_first_error_original_utf8_bytes"]=disposalErrorOriginalBytes;
            result["disposal_first_error_sha256"]=disposalErrorSha256;
            result["disposal_first_error_prefix_complete"]=System.Text.Encoding.UTF8.GetByteCount(firstDisposalError)==disposalErrorOriginalBytes;
            disposalPublished=true;
            GD.Print("CLIFF_STARTUP_FALLBACK_DISPOSAL "+(boundExact?text:"INCOMPLETE_JSON_BOUND"));
            Console.Out.Flush();
        }
        Update();
        try
        {
            require(!cachedBefore,"The isolated startup fixture requires a process with no cached fallback cliff array.");
            using(var probe=new D())
            {
                result["owned_saved_holder_probe"]=probe;
                ProbeOwnedSavedHolder(require,probe);
                GD.Print("CLIFF_STARTUP_FALLBACK_OWNED_HOLDER "+Json.Stringify(probe));
                Console.Out.Flush();
            }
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
                    owner.DisposalObservation=ObserveDisposal;
        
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
            PublishDisposalObservations();
            require(disposalObservationsComplete,"The bounded owner-disposal observations were incomplete.");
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
                PublishDisposalObservations();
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


    private static int[] DirectBorrowedMembership(IDisposable holder,Texture2D[] textures)
    {
        const int MaximumElements=128;
        // element count, observed elements, complete flag, then six direct counts.
        var result=new int[3+textures.Length];
        int count=holder switch{A arrayValue=>arrayValue.Count,D dictionaryValue=>dictionaryValue.Count,_=>0};
        result[0]=count;result[2]=count<=MaximumElements?1:0;
        void Inspect(Variant value)
        {
            if(value.VariantType!=Variant.Type.Object)return;
            var resource=value.AsGodotObject();
            if(resource is not Texture2D||!GodotObject.IsInstanceValid(resource))return;
            ulong identity=resource.GetInstanceId();
            for(int i=0;i<textures.Length;i++)
                if(GodotObject.IsInstanceValid(textures[i])&&textures[i].GetInstanceId()==identity)result[3+i]++;
        }
        if(holder is A array)
        {
            for(int i=0;i<Math.Min(array.Count,MaximumElements);i++)
            {using var value=array[i];Inspect(value);result[1]++;}
        }
        else if(holder is D dictionary)
        {
            using A keys=(A)dictionary.Keys;
            for(int i=0;i<Math.Min(keys.Count,MaximumElements);i++)
            {using var key=keys[i];using var value=dictionary[key];Inspect(value);result[1]++;}
        }
        return result;
    }

    private static void ProbeOwnedSavedHolder(Action<bool,string> require,D result)
    {
        // Exercise the actual private native-leaf path on one fixture-owned
        // base Resource. No saved graph, global slot or borrowed texture enters it.
        const BindingFlags flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
        var type=typeof(TerrainSavedConfigurationOwner).GetNestedType("HeldGraph",BindingFlags.NonPublic)
            ??throw new InvalidOperationException("Pinned saved-holder type is missing.");
        var constructor=type.GetConstructor(flags,null,new[]{typeof(Resource)},null)
            ??throw new InvalidOperationException("Pinned saved-holder constructor is missing.");
        var nativeField=type.GetField("native",flags)??throw new InvalidOperationException("Pinned native holder is missing.");
        var managedField=type.GetField("managed",flags)??throw new InvalidOperationException("Pinned managed holder is missing.");
        var seenField=type.GetField("seen",flags)??throw new InvalidOperationException("Pinned saved-holder IDs are missing.");
        var disposedField=type.GetField("disposed",flags)??throw new InvalidOperationException("Pinned saved-holder state is missing.");
        var rootProperty=type.GetProperty("Root",flags)??throw new InvalidOperationException("Pinned saved-holder root is missing.");
        var countProperty=type.GetProperty("Count",flags)??throw new InvalidOperationException("Pinned saved-holder count is missing.");
        result["source_blob"]="934f9f14d8a3c8be6af80552319fe802b7d2c3b4";
        result["fixture_resource_type"]=typeof(Resource).FullName!;
        result["saved_or_global_graph_mutated"]=false;
        result["forced_gc"]=false;
        result["complete"]=false;
        result["scope"]="Immediate actual private HeldGraph constructor/disposal on an owned native-leaf Resource. Positive residual reference count is evidence, not an accepted adjustment to the unchanged saved-texture equality assertion. No native Array query occurs after its owner disposes it.";
        using var root=new Resource();
        IDisposable? graph=null;
        bool graphDisposed=false;
        try
        {
            long before=root.GetReferenceCount();var gcBefore=Collections();
            result["references_before"]=before;result["gc_before"]=gcBefore;
            graph=constructor.Invoke(new object[]{root}) as IDisposable
                ??throw new InvalidOperationException("Pinned saved-holder is not disposable.");
            long retained=root.GetReferenceCount();var gcRetained=Collections();
            result["references_after_retain"]=retained;result["gc_after_retain"]=gcRetained;
            var native=nativeField.GetValue(graph) as A
                ??throw new InvalidOperationException("Pinned native holder has changed type.");
            var managed=managedField.GetValue(graph) as List<Resource>
                ??throw new InvalidOperationException("Pinned managed holder has changed type.");
            var seen=seenField.GetValue(graph) as HashSet<ulong>
                ??throw new InvalidOperationException("Pinned saved-holder IDs have changed type.");
            bool nativeMatches;
            require(native.Count==1,"Fresh native-leaf holder retained more than its one owned Resource.");
            using(var value=native[0])nativeMatches=value.AsGodotObject()==root;
            require(nativeMatches&&ReferenceEquals(rootProperty.GetValue(graph),root)&&
                managed.Count==1&&ReferenceEquals(managed[0],root)&&seen.SetEquals(new[]{root.GetInstanceId()})&&
                (int)countProperty.GetValue(graph)! == 1&&!(bool)disposedField.GetValue(graph)!,
                "Fresh private saved holder did not retain exactly its owned native-leaf Resource.");
            result["retained_native_payload_matches_root"]=nativeMatches;
            result["retained_managed_count"]=managed.Count;result["retained_seen_count"]=seen.Count;
            graph.Dispose();graphDisposed=true;
            long released=root.GetReferenceCount();var gcReleased=Collections();
            result["references_after_dispose"]=released;result["gc_after_dispose"]=gcReleased;
            bool cleared=rootProperty.GetValue(graph) is null&&managed.Count==0&&seen.Count==0&&
                (int)countProperty.GetValue(graph)! == 0&&(bool)disposedField.GetValue(graph)!;
            require(cleared&&GodotObject.IsInstanceValid(root),"Private saved-holder disposal retained its owner fields or disposed its owned-but-borrowed-to-holder Resource.");
            result["root_null_and_owned_members_empty"]=cleared;
            result["native_wrapper_identity_unchanged"]=ReferenceEquals(native,nativeField.GetValue(graph));
            result["native_wrapper_not_queried_after_dispose"]=true;
            result["retain_reference_delta"]=retained-before;
            result["post_dispose_reference_delta"]=released-before;
            bool noNewCollection=gcBefore.AsSpan().SequenceEqual(gcRetained)&&gcBefore.AsSpan().SequenceEqual(gcReleased);
            result["no_new_collection_observed"]=noNewCollection;
            result["immediate_residual_reference_observed"]=noNewCollection&&released>before;
            result["references_balanced"]=released==before;
            result["complete"]=true;
        }
        finally
        {
            if(graph is not null&&!graphDisposed)graph.Dispose();
            GC.KeepAlive(root);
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
        internal Action<string,IDisposable?,int,bool>? DisposalObservation{get;set;}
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
            List<Exception>? observationErrors=null;
            void Observe(string phase,IDisposable? holder=null,int ordinal=-1,bool inspect=false)
            {
                try{DisposalObservation?.Invoke(phase,holder,ordinal,inspect);}
                catch(Exception error){(observationErrors??=new()).Add(error);}
            }
            Remember();
            // All recorded generated resources were created solely by this
            // detached fixture. Shared shaders/banks and exported settings were
            // never enrolled. Keep aliases alive through the real terminal reset.
            Observe("owner_before_exit_tree");
            Terrain.cliff_normal_settings=null;Terrain._ExitTree();
            Observe("owner_after_exit_tree");
            Remember();Terrain.Free();
            Observe("owner_after_terrain_free");
            int ordinal=0;
            foreach(var value in containers)
            {
                Observe("owner_before_container_dispose",value,ordinal,true);
                value.Dispose();
                Observe("owner_after_container_dispose",null,ordinal);
                ordinal++;
            }
            Observe("owner_before_generated_resource_dispose");
            foreach(var value in resources.Values.Reverse())value.Dispose();
            Observe("owner_after_generated_resource_dispose");
            containers.Clear();resources.Clear();
            Observe("owner_completed");
            if(observationErrors is not null)
                throw new AggregateException("Owner-disposal diagnostics failed after completing original cleanup.",observationErrors);
        }
    }
}
