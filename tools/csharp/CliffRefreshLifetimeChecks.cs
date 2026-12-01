using Godot;
using PredatorIsle.Rendering;
using PredatorIsle.Terrain;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

internal sealed class CliffRefreshProbeState
{
    internal A Signature=null!;
    internal D Uniforms=null!;
    internal Texture2DArray? Built;
    internal int UniformCalls,SignatureCalls,BuildCalls;
}

/// <summary>Actual refresh calls, private native-view retention and surviving cache aliases.</summary>
internal static class CliffRefreshLifetimeChecks
{
    private const string ShaderCode="""
        shader_type spatial;
        uniform sampler2DArray cliff_ambient_normals;
        uniform bool enable_ambient_cliff_normals;
        uniform int cliff_layer_count;
        uniform vec4 cliff_layer_params[16];
        uniform vec4 cliff_layer_masks[16];
        uniform vec4 cliff_layer_transforms[16];
        uniform vec4 cliff_layer_extras[16];
        uniform float macro_detail_strength;
        uniform float medium_detail_strength;
        uniform float cliff_micro_strength;
        uniform int max_active_macro_layers;
        uniform int max_active_medium_layers;
        uniform float selection_blend_width;
        uniform float distance_fade_start;
        uniform float distance_fade_end;
        uniform float medium_fade_start;
        uniform float medium_fade_end;
        uniform int cliff_normal_debug;
        uniform int cliff_force_layer;
        void fragment(){ALBEDO=vec3(0.5);}
        """;

    internal static D Run(Action<bool,string> require)
    {
        var property=typeof(GD).Assembly.GetType("Godot.DisposablesTracker")?
            .GetProperty("OtherInstances",BindingFlags.Static|BindingFlags.NonPublic);
        var tracker=property?.GetValue(null) as ConcurrentDictionary<WeakReference<IDisposable>,byte>;
        require(tracker is not null,"Pinned Godot4.6.1 native collection tracker is unavailable.");
        using var owner=new FixtureOwner();
        var terrain=owner.Terrain;
        var saved=terrain.cliff_normal_settings as CliffNormalSettings;
        require(saved is not null&&saved.GetType()==typeof(CliffNormalSettings),
            "Actual terrain defaults did not provide the built-in saved cliff configuration.");
        var textures=Enumerable.Range(0,saved!.layers.Count).Select(i=>saved.layers[i].normal_texture!)
            .ToArray();
        require(textures.Length==6&&textures.All(GodotObject.IsInstanceValid),
            "The saved cliff control must contain its six real borrowed normal textures.");
        var sourceIds=textures.Select(texture=>texture.GetInstanceId()).ToArray();

        // Initialize equal public cache values without using texture_signature,
        // so its private per-element Variant retention is observed independently.
        terrain._cliff_texture_cache=owner.Own(Signature(textures));
        terrain._cliff_uniform_cache=owner.Own(saved.uniforms());
        var signature=terrain._cliff_texture_cache;var uniforms=terrain._cliff_uniform_cache;
        byte[] signatureBytes=Bytes(signature),uniformBytes=Bytes(uniforms);

        long[] signatureBefore=References(textures);int[] signatureGcBefore=Collections();
        using(var returned=saved.texture_signature())
        {
            require(returned.Count==textures.Length,"A direct built-in signature lost a layer.");
            for(int i=0;i<returned.Count;i++)
            {
                using var element=returned[i];
                require(element.AsGodotObject()==textures[i],"A direct built-in signature changed texture order or identity.");
            }
        }
        long[] signatureDelta=Difference(References(textures),signatureBefore);
        int[] signatureGcDelta=Difference(Collections(),signatureGcBefore);

        long[] refreshBefore=References(textures);int[] refreshGcBefore=Collections();
        using var views=new PrivateCollectionProbe(tracker!,terrain);
        const int reads=16;
        for(int i=0;i<reads;i++)
        {
            terrain._refresh_cliff_settings();
            views.Capture();
        }
        long[] refreshDelta=Difference(References(textures),refreshBefore);
        int[] refreshGcDelta=Difference(Collections(),refreshGcBefore);
        int retainedArrays=views.Arrays,retainedDictionaries=views.Dictionaries;
        require(ReferenceEquals(signature,terrain._cliff_texture_cache)&&ReferenceEquals(uniforms,terrain._cliff_uniform_cache),
            "An unchanged refresh replaced public cache wrappers.");
        require(Bytes(signature).AsSpan().SequenceEqual(signatureBytes)&&Bytes(uniforms).AsSpan().SequenceEqual(uniformBytes),
            "An unchanged refresh cleared or changed a retained public cache alias.");
        require(terrain._cliff_array is null,"An unchanged signature unexpectedly rebuilt the texture array.");

        // Pin only the newly observed, unpublished collection views during the
        // interval. Release these fixture-captured views before the other cases;
        // never dispose the public caches or another Resource's containers here.
        views.Dispose();
        VerifyBuiltInUniformChange(owner,saved,textures,require);
        var custom=owner.Own(new CliffRefreshFixture());
        custom.State=NewState(owner,textures[0]);
        VerifyDispatch(owner,custom,custom.State,textures,require);
        var derived=owner.Own(new CliffRefreshDerivedFixture());
        derived.State=NewState(owner,textures[0]);
        VerifyDispatch(owner,derived,derived.State,textures,require);
        require(textures.Select(texture=>texture.GetInstanceId()).SequenceEqual(sourceIds)&&
            textures.All(texture=>GodotObject.IsInstanceValid(texture)&&texture.GetWidth()==2048&&texture.GetHeight()==2048),
            "Refresh or private-view disposal invalidated a borrowed saved texture.");
        GC.KeepAlive(saved);GC.KeepAlive(textures);
        return new D
        {
            ["unchanged_refresh_reads"]=reads,["borrowed_saved_textures"]=textures.Length,
            ["direct_signature_texture_native_ref_delta"]=signatureDelta,
            ["unchanged_refresh_texture_native_ref_delta"]=refreshDelta,
            ["unpublished_array_wrappers_retained"]=retainedArrays,
            ["unpublished_dictionary_wrappers_retained"]=retainedDictionaries,
            ["native_collection_wrappers_retained"]=retainedArrays+retainedDictionaries,
            ["signature_gc_collection_delta"]=signatureGcDelta,
            ["refresh_gc_collection_delta"]=refreshGcDelta,
            ["observation_without_collection"]=signatureGcDelta.All(value=>value==0)&&refreshGcDelta.All(value=>value==0),
            ["texture_references_unchanged"]=signatureDelta.All(value=>value==0)&&refreshDelta.All(value=>value==0),
            ["old_cache_aliases_preserved"]=true,["custom_resource_dispatch_preserved"]=true,
            ["subclass_dispatch_preserved"]=true,["shader_parameters_match"]=true,
            ["scope"]="Fixture-only observation of immediate private collection/reference retention in the actual cliff refresh. No forced GC, finalizer wait or runtime GC policy. Functional cases verify old aliases, cached custom returns, subclass dispatch, changed uniforms/signatures and forced rebuild decisions. Collection during a measured interval makes the retention observation inconclusive. Does not identify leaked shutdown objects or establish native-crash causality."
        };
    }

    private static void VerifyBuiltInUniformChange(FixtureOwner owner,CliffNormalSettings saved,Texture2D[] textures,Action<bool,string> require)
    {
        var settings=owner.Own((CliffNormalSettings)saved.Duplicate());
        var terrain=owner.Terrain;terrain.cliff_normal_settings=settings;
        terrain._cliff_texture_cache=owner.Own(Signature(textures));
        terrain._cliff_uniform_cache=owner.Own(settings.uniforms());
        var oldSignature=terrain._cliff_texture_cache;var oldUniforms=terrain._cliff_uniform_cache;
        byte[] oldSignatureBytes=Bytes(oldSignature),oldUniformBytes=Bytes(oldUniforms);
        settings.macro_strength=.3125;settings.debug_mode=4;
        terrain._refresh_cliff_settings();owner.RememberCaches();
        require(terrain._cliff_array is null&&ReferenceEquals(oldSignature,terrain._cliff_texture_cache),
            "A built-in uniform-only edit rebuilt textures or replaced the equal signature.");
        require(!ReferenceEquals(oldUniforms,terrain._cliff_uniform_cache)&&
            Bytes(oldUniforms).AsSpan().SequenceEqual(oldUniformBytes)&&Bytes(oldSignature).AsSpan().SequenceEqual(oldSignatureBytes),
            "Publishing built-in uniforms disposed or mutated an older cache alias.");
        using var expected=settings.uniforms();VerifyMaterial(owner.Material,expected,require);
        require(saved.macro_strength!=settings.macro_strength&&saved.debug_mode!=settings.debug_mode,
            "The private built-in edit changed the saved source graph.");
        var newUniforms=terrain._cliff_uniform_cache;
        terrain._refresh_cliff_settings();
        require(ReferenceEquals(newUniforms,terrain._cliff_uniform_cache),"Equal edited uniforms did not retain their current cache.");
    }

    private static CliffRefreshProbeState NewState(FixtureOwner owner,Texture2D texture)=>new()
    {
        Signature=owner.Own(Signature(new[]{texture})),
        Uniforms=owner.Own(new D{["macro_detail_strength"]=.375,["cliff_normal_debug"]=2}),
        Built=owner.Own(SmallTexture())
    };

    private static void VerifyDispatch(FixtureOwner owner,Resource source,CliffRefreshProbeState state,Texture2D[] textures,Action<bool,string> require)
    {
        var terrain=owner.Terrain;terrain.cliff_normal_settings=source;
        terrain._cliff_texture_cache=owner.Own(new A());terrain._cliff_uniform_cache=owner.Own(new D());
        terrain._cliff_array=null;
        terrain._refresh_cliff_settings();owner.RememberCaches();
        require(state.UniformCalls==1&&state.SignatureCalls==1&&state.BuildCalls==1&&terrain._cliff_array==state.Built,
            "Custom/subclass Godot methods did not control the initial refresh and texture result.");
        var firstSignature=terrain._cliff_texture_cache;var firstUniforms=terrain._cliff_uniform_cache;
        byte[] firstSignatureBytes=Bytes(firstSignature),firstUniformBytes=Bytes(firstUniforms);
        require(!ReferenceEquals(firstSignature,state.Signature)&&!ReferenceEquals(firstUniforms,state.Uniforms)&&
            firstSignature.RecursiveEqual(state.Signature)&&firstUniforms.RecursiveEqual(state.Uniforms),
            "Custom Call conversion did not produce independent owning views of cached returns.");
        VerifyMaterial(owner.Material,state.Uniforms,require);VerifyTexture(owner.Material,state.Built!,require);
        terrain._refresh_cliff_settings();
        require(state.UniformCalls==2&&state.SignatureCalls==2&&state.BuildCalls==1&&
            ReferenceEquals(firstSignature,terrain._cliff_texture_cache)&&ReferenceEquals(firstUniforms,terrain._cliff_uniform_cache),
            "An unchanged custom refresh altered dispatch or cache-rebuild decisions.");
        require(state.Signature.Count==1&&state.Uniforms.Count==2,
            "Private Call view cleanup disposed the custom Resource's original containers.");

        state.Uniforms=owner.Own(new D{["macro_detail_strength"]=.625,["cliff_normal_debug"]=5});
        terrain._refresh_cliff_settings();owner.RememberCaches();
        require(state.BuildCalls==1&&ReferenceEquals(firstSignature,terrain._cliff_texture_cache)&&
            !ReferenceEquals(firstUniforms,terrain._cliff_uniform_cache),"A custom uniform edit changed the signature/rebuild decision.");
        VerifyMaterial(owner.Material,state.Uniforms,require);
        var secondUniforms=terrain._cliff_uniform_cache;byte[] secondUniformBytes=Bytes(secondUniforms);
        state.Signature=owner.Own(Signature(new[]{textures[1]}));state.Built=owner.Own(SmallTexture());
        terrain._refresh_cliff_settings();owner.RememberCaches();
        require(state.BuildCalls==2&&terrain._cliff_array==state.Built&&ReferenceEquals(secondUniforms,terrain._cliff_uniform_cache),
            "A custom texture edit changed uniform publication or lost its returned texture.");
        VerifyTexture(owner.Material,state.Built!,require);
        var secondSignature=terrain._cliff_texture_cache;byte[] secondSignatureBytes=Bytes(secondSignature);
        terrain._refresh_cliff_settings(true);owner.RememberCaches();
        require(state.UniformCalls==5&&state.SignatureCalls==5&&state.BuildCalls==3&&
            !ReferenceEquals(secondSignature,terrain._cliff_texture_cache)&&!ReferenceEquals(secondUniforms,terrain._cliff_uniform_cache),
            "Forced custom refresh did not retain the original force/rebuild/cache publication behavior.");
        require(Bytes(firstSignature).AsSpan().SequenceEqual(firstSignatureBytes)&&Bytes(firstUniforms).AsSpan().SequenceEqual(firstUniformBytes)&&
            Bytes(secondSignature).AsSpan().SequenceEqual(secondSignatureBytes)&&Bytes(secondUniforms).AsSpan().SequenceEqual(secondUniformBytes),
            "A later custom refresh mutated or disposed a previously exposed cache alias.");
        require(state.Signature.RecursiveEqual(terrain._cliff_texture_cache)&&state.Uniforms.RecursiveEqual(terrain._cliff_uniform_cache),
            "Custom original returned containers did not survive forced publication.");
        VerifyMaterial(owner.Material,state.Uniforms,require);VerifyTexture(owner.Material,state.Built!,require);
    }

    private static A Signature(IEnumerable<Texture2D> textures)
    {
        var result=new A();
        foreach(var texture in textures){using var value=Variant.From(texture);result.Add(value);}
        return result;
    }
    private static Texture2DArray SmallTexture()
    {
        using var image=Image.CreateEmpty(2,2,false,Image.Format.Rgba8);image.Fill(new Color(.5f,.5f,1));
        var images=new Godot.Collections.Array<Image>();
        try
        {
            images.Add(image);var texture=new Texture2DArray();
            if(texture.CreateFromImages(images)==Error.Ok)return texture;
            texture.Dispose();throw new InvalidOperationException("Fixture texture array construction failed.");
        }
        finally{((A)images).Dispose();}
    }
    private static void VerifyMaterial(ShaderMaterial material,D expected,Action<bool,string> require)
    {
        foreach(var pair in expected)
        {
            using var key=pair.Key;using var value=pair.Value;using var name=key.AsStringName();
            using var actual=material.GetShaderParameter(name);
            require(GD.VarToBytes(value).AsSpan().SequenceEqual(GD.VarToBytes(actual)),
                "Refresh changed the uploaded uniform: "+name);
        }
    }
    private static void VerifyTexture(ShaderMaterial material,Texture2DArray expected,Action<bool,string> require)
    {
        using var actual=material.GetShaderParameter("cliff_ambient_normals");
        require(actual.AsGodotObject()==expected&&GodotObject.IsInstanceValid(expected),
            "Refresh changed or disposed the texture assigned to the material.");
    }
    private static byte[] Bytes(A value){using var variant=Variant.From(value);return GD.VarToBytes(variant);}
    private static byte[] Bytes(D value){using var variant=Variant.From(value);return GD.VarToBytes(variant);}
    private static long[] References(Texture2D[] textures)=>textures.Select(texture=>(long)texture.GetReferenceCount()).ToArray();
    private static int[] Collections()=>new[]{GC.CollectionCount(0),GC.CollectionCount(1),GC.CollectionCount(2)};
    private static long[] Difference(long[] after,long[] before)=>after.Zip(before,(a,b)=>a-b).ToArray();
    private static int[] Difference(int[] after,int[] before)=>after.Zip(before,(a,b)=>a-b).ToArray();

    private sealed class PrivateCollectionProbe : IDisposable
    {
        private readonly ConcurrentDictionary<WeakReference<IDisposable>,byte> tracker;
        private readonly HashSet<WeakReference<IDisposable>> seen;
        private readonly List<IDisposable> captured=new();
        private readonly ChunkTerrain terrain;
        internal int Arrays{get;private set;}
        internal int Dictionaries{get;private set;}
        internal PrivateCollectionProbe(ConcurrentDictionary<WeakReference<IDisposable>,byte> tracker,ChunkTerrain terrain)
        {this.tracker=tracker;this.terrain=terrain;seen=new(tracker.Keys);}
        internal void Capture()
        {
            foreach(var key in tracker.Keys)
            {
                if(!seen.Add(key)||!key.TryGetTarget(out var value)||value is not A&&value is not D)continue;
                if(ReferenceEquals(value,terrain._cliff_texture_cache)||ReferenceEquals(value,terrain._cliff_uniform_cache))continue;
                captured.Add(value);if(value is A)Arrays++;else Dictionaries++;
            }
        }
        public void Dispose()
        {
            foreach(var value in captured)value.Dispose();captured.Clear();
        }
    }

    private sealed class FixtureOwner : IDisposable
    {
        internal ChunkTerrain Terrain{get;}=new();
        internal ShaderMaterial Material{get;}
        private readonly HashSet<IDisposable> owned=new(ReferenceEqualityComparer.Instance);
        internal FixtureOwner()
        {
            Own(Terrain._cliff_texture_cache);Own(Terrain._cliff_uniform_cache);Own(Terrain._lod_materials);
            Material=Own(new ShaderMaterial{Shader=Own(new Shader{Code=ShaderCode})});
            using var value=Variant.From(Material);Terrain._lod_materials[0]=value;
        }
        internal T Own<T>(T value) where T:class,IDisposable{owned.Add(value);return value;}
        internal void RememberCaches(){Own(Terrain._cliff_texture_cache);Own(Terrain._cliff_uniform_cache);}
        public void Dispose()
        {
            RememberCaches();Terrain.cliff_normal_settings=null;Terrain._cliff_array=null;Terrain.Free();
            // These are fixture-owned containers/resources, released only after
            // every surviving-alias assertion. Saved source resources are absent.
            foreach(var value in owned.Where(value=>value is A or D))value.Dispose();
            foreach(var value in owned.Where(value=>value is not A&&value is not D).Reverse())value.Dispose();
            owned.Clear();
        }
    }
}
