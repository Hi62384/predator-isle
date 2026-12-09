using Godot;
using Godot.NativeInterop;
using PredatorIsle.Rendering;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using A = Godot.Collections.Array;
using D = Godot.Collections.Dictionary;

namespace PredatorIsle.Caves;
/// <summary>Main-thread materialization of immutable replacement surface payloads.</summary>
public partial class CaveSurfaceRenderer : RefCounted
{
    // Object metadata takes StringName: keep these hot keys interned instead
    // of allocating a managed wrapper for every owner in each readiness check.
    private static readonly StringName OwnedRegionsMeta="terrain_owned_regions";
    private static readonly StringName OwnedBoundsMeta="terrain_owned_bounds";
    private static readonly StringName TileMeta="tile";
    private readonly CaveSurfaceShader _surfaceShader = new(); private readonly CaveWaterRenderer _water = new(); private readonly CaveStreamFrontiers _frontiers = new(); private readonly CaveMaterialPalette _palette = new();
    private readonly Dictionary<string, Shader> _shaders = new(); private readonly Queue<string> _shaderRing = new();
    private readonly Dictionary<(ulong Shader,bool Hive,bool Common),(string Original,string Extensions,string Compact)> _compactSources=new();
    private readonly Queue<(ulong Shader,bool Hive,bool Common)> _compactSourceRing=new();
    private readonly CaveBiomeMaterials _biomes = new(); private readonly CaveFeatureRenderer _features = new();
    private static readonly Dictionary<(int Mask,bool NoExtensions),Shader> entranceTerrainVariants=new();
    private static readonly Queue<(int Mask,bool NoExtensions)> entranceTerrainOrder=new();
    private static string? entranceTerrainBaseSource;
    private readonly Dictionary<ulong,MeshInstance3D> _parentDifference = new();
    private bool _parentComparisonActive;
    // Terminal stream cleanup releases only this owner's cached references.
    // Published nodes and other streams may still use the same Resources.
    internal void ReleaseCachedReferences()
    {
        _shaders.Clear();
        _shaderRing.Clear();
        _compactSources.Clear();
        _compactSourceRing.Clear();
        _water.ReleaseCachedReferences();
        _frontiers.ReleaseCachedReferences();
        _palette.ReleaseCachedReferences();
        _biomes.ReleaseCachedReferences();
        _features.ReleaseCachedReferences();
        _surfaceShader.ReleaseCachedReferences();
    }
    private static Variant Get(D d, string key, Variant fallback = default) => d.ContainsKey(key) ? d[key] : fallback;
    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();
    internal static D ParentSource(MeshInstance3D node)
    {
        var source=new D{["node"]=node,["mesh"]=node.Mesh,["origin"]=node.GlobalPosition};
        AddOwnership(source,node);
        return source;
    }
    private static void AddOwnership(D source,MeshInstance3D node)
    {
        if(!node.HasMeta(OwnedRegionsMeta))return;
        using var value=node.GetMeta(OwnedRegionsMeta);
        using var regions=value.AsGodotArray();
        using var copy=regions.Duplicate(true);
        source["owned_regions"]=copy;
    }
    internal static Rect2[] ColumnBounds(D columns)
    {
        var result = new Rect2[columns.Count];
        int index = 0;
        foreach (var key in columns.Keys)
            result[index++] = new Rect2((Vector2)key.AsVector2I()*64, Vector2.One*64);
        return result;
    }

    public bool touches(MeshInstance3D node, D columns) => Touches(node, ColumnBounds(columns));

    internal bool TouchesAny(A nodes, D columns)
    {
        var bounds=ColumnBounds(columns);
        if(bounds.Length==0)return false;
        foreach(var value in nodes)
            if(Touches(value.As<MeshInstance3D>(),bounds))return true;
        return false;
    }

    // Production ring partitions have unique tile keys. Inspect only
    // changed owners' bounds; if a node ever moves to another key the result
    // is conservatively false and the exhaustive publication path rechecks it.
    internal bool SameKeyedParents(D current,D proposed,D columns)
    {
        var bounds=ColumnBounds(columns);
        if(bounds.Length==0)return true;
        foreach(var pair in current)
        {
            var node=pair.Value.As<MeshInstance3D>();
            if(proposed.TryGetValue(pair.Key,out var next))
            {
                using(next)if(next.AsGodotObject()==node)continue;
            }
            if(Touches(node,bounds))return false;
        }
        foreach(var pair in proposed)
        {
            var node=pair.Value.As<MeshInstance3D>();
            if(current.TryGetValue(pair.Key,out var previous))
            {
                using(previous)if(previous.AsGodotObject()==node)continue;
            }
            if(Touches(node,bounds))return false;
        }
        return true;
    }

    internal bool SameParents(A current,A proposed,D columns)
    {
        bool trace=OS.GetCmdlineUserArgs().Contains("trace-scheduling");
        ulong started=trace?Time.GetTicksUsec():0;
        var bounds=ColumnBounds(columns);
        if(bounds.Length==0)return true;
        // This is one synchronous main-thread comparison. A shared node is
        // the same current mesh and transform in both partitions; only added
        // and removed identities can change their affected parent set. Avoid
        // decoding native ownership arrays for every surviving horizon tile
        // on each frame while an entrance preparation is still progressing.
        // Nothing survives this call except reusable managed capacity: changed
        // columns, meshes, transforms and recycled nodes are examined afresh.
        bool ownsScratch=!_parentComparisonActive;
        var changed=ownsScratch?_parentDifference:new Dictionary<ulong,MeshInstance3D>();
        if(ownsScratch)_parentComparisonActive=true;
        try
        {
            foreach(var raw in current)
            {
                var node=raw.As<MeshInstance3D>();
                if(GodotObject.IsInstanceValid(node))changed[node.GetInstanceId()]=node;
            }
            foreach(var raw in proposed)
            {
                var node=raw.As<MeshInstance3D>();
                if(!GodotObject.IsInstanceValid(node))continue;
                if(changed.Remove(node.GetInstanceId()))continue;
                // A second proposed affected node must still reject, matching
                // the original remove-once semantics; distant duplicates do not.
                if(Touches(node,bounds))return false;
            }
            foreach(var node in changed.Values)if(Touches(node,bounds))return false;
            return true;
        }
        finally
        {
            changed.Clear();
            if(ownsScratch)_parentComparisonActive=false;
            if(trace&&Time.GetTicksUsec()-started>4000)
                GD.Print($"CAVE_PARENT_COMPARE ms={(Time.GetTicksUsec()-started)/1000.0:F2} current={current.Count} proposed={proposed.Count} columns={columns.Count}");
        }
    }

    internal bool Touches(MeshInstance3D node, ReadOnlySpan<Rect2> columns)
    {
        if (columns.IsEmpty || !GodotObject.IsInstanceValid(node)) return false;
        var mesh=node.Mesh;
        if(mesh is null)return false;
        var position = node.GlobalPosition;
        var offset = new Vector2(position.X, position.Z);
        if(node.HasMeta(OwnedRegionsMeta))
        {
            using var ownership=node.GetMeta(OwnedRegionsMeta);
            // UploadRings emits this bound with frozen ownership rectangles.
            // The node can replace its ownership independently of its mesh, so
            // reject only when its current regions still match that producer.
            // GPU carrier AABBs do not describe ground; unknown or mutable
            // producers retain the exact current-node ownership path.
            if(mesh.HasMeta(OwnedBoundsMeta))
            {
                var whole=mesh.GetMeta(OwnedBoundsMeta).AsRect2();
                // The exact loop rounds (region.Position + offset) before
                // adding region.Size. Outward double bounds cover both float
                // additions, including fractional spans at large coordinates.
                const double floatRoundGuard=1.0/(1<<21);
                double guardX=(Math.Abs((double)offset.X)+Math.Abs((double)whole.Position.X)+Math.Abs((double)whole.Size.X))*floatRoundGuard+float.Epsilon;
                double guardZ=(Math.Abs((double)offset.Y)+Math.Abs((double)whole.Position.Y)+Math.Abs((double)whole.Size.Y))*floatRoundGuard+float.Epsilon;
                double minX=(double)offset.X+whole.Position.X-guardX,maxX=(double)offset.X+whole.End.X+guardX;
                double minZ=(double)offset.Y+whole.Position.Y-guardZ,maxZ=(double)offset.Y+whole.End.Y+guardZ;
                bool overlaps=false;
                foreach(var column in columns)
                    if(minX<column.End.X&&maxX>column.Position.X&&minZ<column.End.Y&&maxZ>column.Position.Y)
                    {overlaps=true;break;}
                if(!overlaps&&OwnershipMatchesBound(mesh,ownership))return false;
            }
            using var regions=ownership.AsGodotArray();
            foreach(var value in regions)
            {
                var owned=value.AsRect2();owned.Position+=offset;
                foreach(var column in columns)if(owned.Intersects(column))return true;
            }
            return false;
        }
        var aabb = node.GetAabb(); var bounds = new Rect2(offset + new Vector2(aabb.Position.X, aabb.Position.Z), new Vector2(aabb.Size.X, aabb.Size.Z));
        foreach (var column in columns) if (bounds.Intersects(column)) return true; return false;
    }
    private static bool OwnershipMatchesBound(Mesh mesh,in Variant current)
    {
        if(current.VariantType!=Variant.Type.Array||!mesh.HasMeta(OwnedRegionsMeta))return false;
        using var produced=mesh.GetMeta(OwnedRegionsMeta);
        if(produced.VariantType!=Variant.Type.Array)return false;
        // Public native views retain their own references and are disposed in
        // this call. Native array equality has an identity fast path and avoids
        // constructing managed Array wrappers for every distant owner.
        using var producedNative=produced.CopyNativeVariant();
        if(!producedNative.Array.IsReadOnly)return false;
        using var currentNative=current.CopyNativeVariant();
        return NativeFuncs.godotsharp_variant_equals(producedNative,currentNative).ToBool();
    }
    public bool matches(D snapshot, A nodes, D columns)
    {
        var seen = new HashSet<string>(); var sources = snapshot["sources"].AsGodotDictionary();
        var bounds = ColumnBounds(columns);
        foreach (var value in nodes)
        {
            var node = value.As<MeshInstance3D>(); if (!Touches(node, bounds)) continue;
            string id = node.GetMeta(TileMeta, Vector3I.Zero).AsVector3I().ToString();
            if (!sources.ContainsKey(id))
            {
                // capture() deliberately excludes a coarse overlapping ring
                // when fine parents cover the opening. It is still present in
                // the live parent list, so it must not invalidate that same
                // snapshot on every subsequent readiness check.
                if (IsSupersededCoarseParent(node)) continue;
                return false;
            }
            var source = sources[id].AsGodotDictionary();
            if (source["node"].AsGodotObject() != node || source["mesh"].As<Mesh>() != node.Mesh || source["origin"].AsVector3() != node.GlobalPosition || !node.GlobalBasis.IsEqualApprox(Basis.Identity)) return false;
            bool hasOwnership=source.ContainsKey("owned_regions");
            if(hasOwnership!=node.HasMeta(OwnedRegionsMeta))return false;
            if(hasOwnership)
            {
                using var expected=source["owned_regions"];
                using var actual=node.GetMeta(OwnedRegionsMeta);
                using var expectedRegions=expected.AsGodotArray();
                using var actualRegions=actual.AsGodotArray();
                if(!expectedRegions.RecursiveEqual(actualRegions))return false;
            }
            seen.Add(id);
        }
        return seen.Count == sources.Count;
    }
    private static bool IsSupersededCoarseParent(MeshInstance3D node)
    {
        var mesh=node.Mesh;if(mesh is null)return false;
        int resolution=node.GetMeta("resolution",0).AsInt32();if(resolution<1)return false;
        var span=mesh.HasMeta("terrain_render_bounds")?mesh.GetMeta("terrain_render_bounds").AsAabb().Size.X:mesh.GetAabb().Size.X;
        var key=node.GetMeta(TileMeta,Vector3I.Zero).AsVector3I();
        return mesh.GetMeta("terrain_canonical_surface",false).AsBool()
            ?span/resolution>9:key.Z!=0||span/(double)resolution>2.00001;
    }
    public D capture(A nodes, D columns)
    {
        bool trace=OS.GetCmdlineUserArgs().Contains("trace-scheduling");
        ulong started=trace?Time.GetTicksUsec():0;
        var records = new A(); var sources = new D();
        var candidates=new List<MeshInstance3D>();var coverage=new List<Rect2>();
        var columnBounds = ColumnBounds(columns);
        foreach(var value in nodes)
        {
            var node=value.As<MeshInstance3D>();if(!Touches(node,columnBounds))continue;
            if(!node.GlobalBasis.IsEqualApprox(Basis.Identity))return Reject("Unsupported rotated/scaled terrain parent");
            var mesh=node.Mesh;
            var span=mesh.HasMeta("terrain_render_bounds")?mesh.GetMeta("terrain_render_bounds").AsAabb().Size.X:mesh.GetAabb().Size.X;
            int resolution=node.GetMeta("resolution",0).AsInt32();var key=node.GetMeta(TileMeta,Vector3I.Zero).AsVector3I();
            if(resolution<1)return Reject($"Portal has invalid terrain parent at {key}");
            // Coarse ring meshes can overlap the aperture bounds while fine
            // terrain already owns the entire opening. They are fallback
            // coverage, not a publication dependency: rejecting the first
            // coarse overlap delayed the portal until the 800 m ring happened
            // to recenter, even when every opening column had fine coverage.
            // Omit superseded parents here; the full-footprint check below
            // still refuses publication if fine terrain leaves any gap.
            if(IsSupersededCoarseParent(node))continue;
            candidates.Add(node);
            var offset=new Vector2(node.GlobalPosition.X,node.GlobalPosition.Z);
            if(node.HasMeta(OwnedRegionsMeta))
            {
                // A ring patch can have holes owned by other levels. Its
                // bounding square is not evidence that the portal footprint
                // is covered by the parents actually retained in the snapshot.
                using var ownership=node.GetMeta(OwnedRegionsMeta);
                using var regions=ownership.AsGodotArray();
                foreach(var region in regions)
                {var bounds=region.AsRect2();bounds.Position+=offset;coverage.Add(bounds);}
            }
            else coverage.Add(new Rect2(offset,Vector2.One*span));
        }
        if(candidates.Count==0)return Reject("No parent coverage for portal");
        foreach(var key in columns.Keys)
        {
            var origin=(Vector2)key.AsVector2I()*64;
            if(!Covers(new Rect2(origin,Vector2.One*64),coverage))return Reject("Incomplete fine parent coverage");
        }
        foreach (var node in candidates)
        {
            ulong readbackStarted=trace?Time.GetTicksUsec():0;
            PredatorIsle.Terrain.TerrainGpuGrids.EnsureCpuSurface(node);
            if(trace&&Time.GetTicksUsec()-readbackStarted>4000)
                GD.Print($"CAVE_PARENT_CAPTURE readback_ms={(Time.GetTicksUsec()-readbackStarted)/1000.0:F2}");
            if (!node.GlobalBasis.IsEqualApprox(Basis.Identity)) return Reject("Unsupported rotated/scaled terrain parent");
            int resolution = node.GetMeta("resolution", 0).AsInt32(); var key = node.GetMeta(TileMeta, Vector3I.Zero).AsVector3I(); float span = node.Mesh.GetAabb().Size.X;
            bool ringGround = node.Mesh.GetMeta("terrain_canonical_surface",false).AsBool();
            if (resolution < 1 || (ringGround ? span / resolution > 9 : key.Z != 0 || span / (double)resolution > 2.00001)) return Reject($"Portal awaits fine terrain parent at {key} ({span} m, {resolution} subdivisions)");
            var arrays = node.Mesh.HasMeta("terrain_cpu_arrays") ? node.Mesh.GetMeta("terrain_cpu_arrays").AsGodotArray() : ((ArrayMesh)node.Mesh).SurfaceGetArrays(0);
            var material = node.Mesh.SurfaceGetMaterial(0); if (arrays.Count == 0 || material is not ShaderMaterial shaderMaterial) return Reject("Missing original surface payload/material");
            string id = key.ToString(); var ground = Get(node.Mesh.GetMeta("collision_data", new D()).AsGodotDictionary(), "ground_faces", System.Array.Empty<Vector3>());
            var record=new D { ["id"] = id, ["origin"] = node.GlobalPosition, ["span"] = span, ["resolution"] = resolution, ["arrays"] = arrays, ["extension_normalization"] = shaderMaterial.GetShaderParameter("extension_payload_enabled").AsBool(), ["ground_faces"] = ground };
            if(node.Mesh.GetMeta("terrain_canonical_surface",false).AsBool())record["canonical_surface"]=true;
            records.Add(record);
            var source=new D{["node"]=node,["mesh"]=node.Mesh,["material"]=material,["origin"]=node.GlobalPosition,["span"]=span};
            AddOwnership(source,node);
            sources[id] = source;
        }
        if (records.Count == 0) return Reject("No parent coverage for portal");
        if(trace&&Time.GetTicksUsec()-started>4000)
            GD.Print($"CAVE_PARENT_CAPTURE total_ms={(Time.GetTicksUsec()-started)/1000.0:F2} parents={records.Count} columns={columns.Count}");
        return new D { ["valid"] = true, ["records"] = records, ["sources"] = sources };
    }
    private static bool Covers(Rect2 target,List<Rect2> rectangles)
    {
        const float epsilon=.001f;
        float left=target.Position.X,right=target.End.X,top=target.Position.Y,bottom=target.End.Y;
        var xEdges=new List<float>{left,right};
        foreach(var rect in rectangles)
        {
            if(rect.End.X<=left||rect.Position.X>=right||rect.End.Y<=top||rect.Position.Y>=bottom)continue;
            xEdges.Add(Mathf.Clamp(rect.Position.X,left,right));xEdges.Add(Mathf.Clamp(rect.End.X,left,right));
        }
        xEdges.Sort();
        for(int x=1;x<xEdges.Count;x++)
        {
            float x0=xEdges[x-1],x1=xEdges[x];if(x1-x0<=epsilon)continue;
            float mid=(x0+x1)*.5f,cursor=top;
            foreach(var interval in rectangles.Where(rect=>rect.Position.X<=mid+epsilon&&rect.End.X>=mid-epsilon)
                .Select(rect=>(Start:Mathf.Max(top,rect.Position.Y),End:Mathf.Min(bottom,rect.End.Y)))
                .Where(interval=>interval.End>interval.Start).OrderBy(interval=>interval.Start))
            {
                if(interval.Start>cursor+epsilon)return false;
                cursor=Mathf.Max(cursor,interval.End);if(cursor>=bottom-epsilon)break;
            }
            if(cursor<bottom-epsilon)return false;
        }
        return true;
    }
    private static D Reject(string reason) => new() { ["valid"] = false, ["reason"] = reason };
    public Shader? shader(Shader original) => shader(original, false, true);
    public Shader? shader(Shader original, bool hive_entry) => shader(original, hive_entry, true);
    public Shader? shader(Shader original, bool hive_entry, bool common_projection)
    {
        string digest = Hash(original.Code) + (hive_entry ? "/hive/" + Hash(_surfaceShader.Extensions.Code) : "") + (common_projection ? "/shared_projection" : "");
        if (_shaders.TryGetValue(digest, out var cached)) return cached;
        bool trace=OS.GetCmdlineUserArgs().Contains("trace");ulong phase=trace?Time.GetTicksUsec():0;
        string code = _surfaceShader.CompactCode(original.Code, true, true, hive_entry, common_projection); if (code.Length == 0) return null;
        if(trace&&Time.GetTicksUsec()-phase>12000)GD.Print($"Entrance shader source took {(Time.GetTicksUsec()-phase)/1000.0:F1} ms");phase=trace?Time.GetTicksUsec():0;
        var result = new Shader { Code = code };
        if(trace&&Time.GetTicksUsec()-phase>12000)GD.Print($"Entrance shader code assignment took {(Time.GetTicksUsec()-phase)/1000.0:F1} ms");phase=trace?Time.GetTicksUsec():0;
        var names = new HashSet<string>(); foreach (var uniform in result.GetShaderUniformList()) names.Add(uniform.AsGodotDictionary()["name"].AsString());
        if(trace&&Time.GetTicksUsec()-phase>12000)GD.Print($"Entrance shader uniform inspection took {(Time.GetTicksUsec()-phase)/1000.0:F1} ms");
        if (!names.Contains("cave_surface_payload") || !names.Contains(hive_entry ? "cave_hive_entry_material" : "cave_entry_colors") || !names.Contains("cave_parent_origin")) return null;
        if (_shaderRing.Count >= 8) _shaders.Remove(_shaderRing.Dequeue()); _shaderRing.Enqueue(digest); _shaders[digest] = result; return result;
    }

    private const string BaseTerrainPath="res://shaders/terrain_biomes.gdshader";
    private const string ConfiguredMarker="// CONFIGURED_TERRAIN_OWNERS_";
    private static bool TryBuiltInTerrainMask(Shader original,out int mask)
    {
        mask=65535;
        if(original.ResourcePath==BaseTerrainPath)return true;
        string code=original.Code;
        if(!code.StartsWith(ConfiguredMarker,StringComparison.Ordinal))return false;
        int newline=code.IndexOf('\n');
        return newline>ConfiguredMarker.Length&&
            int.TryParse(code.AsSpan(ConfiguredMarker.Length,newline-ConfiguredMarker.Length),out mask)&&mask>=0&&mask<65535;
    }

    private static Shader? SpecializedTerrain(Shader original,int occupied,bool extensions)
    {
        if(!TryBuiltInTerrainMask(original,out int configured))return null;
        // Keep the original coast and configured extension branches. Their
        // fragment weights are not fully represented by the seven decoded
        // legacy-biome ownership lanes. Remove only branches proven absent.
        int mask=configured&((occupied&127)|128|(extensions?65280:0));
        if(mask==configured)return original;
        var baseShader=GD.Load<Shader>(BaseTerrainPath);
        string baseSource=baseShader.Code;
        if(entranceTerrainBaseSource!=baseSource)
        {
            entranceTerrainVariants.Clear();entranceTerrainOrder.Clear();entranceTerrainBaseSource=baseSource;
        }
        var key=(mask,!extensions);
        if(entranceTerrainVariants.TryGetValue(key,out var cached))return cached;
        using var variants=new TerrainShaderVariants();
        string source=variants.source_for(baseSource,mask);
        if(source==baseSource)return null;
        if(!extensions)source=source.Replace("uniform bool extension_payload_enabled=false;",
            "const bool extension_payload_enabled=false;",StringComparison.Ordinal);
        var result=new Shader{Code=source};
        // Bound shader variants even while flying across many mixed biomes.
        // Published materials retain their own references after eviction.
        while(entranceTerrainVariants.Count>=12)
            entranceTerrainVariants.Remove(entranceTerrainOrder.Dequeue());
        entranceTerrainVariants.Add(key,result);entranceTerrainOrder.Enqueue(key);
        return result;
    }

    internal static Shader? SharedGrassAndCoastTerrain(Shader shared)
    {
        if(!CaveSurfaceShader.IsSharedTerrain(shared))return null;
        var compact=SpecializedTerrain(CaveSurfaceShader.OriginalTerrain(shared),0,false);
        if(compact is null)return null;
        var result=CaveSurfaceShader.SharedTerrain(compact);
        return CaveSurfaceShader.IsSharedTerrain(result)?result:null;
    }

    internal static int EntranceVariantKey(ShaderMaterial parent,D atlas,byte[] bytes,bool hive)
    {
        if(hive||!TryBuiltInTerrainMask(CaveSurfaceShader.OriginalTerrain(parent.Shader),out _))return -1;
        // The upper bit keeps materials that need the original extension
        // weight sampler distinct even with identical legacy-biome masks.
        return CaveSurfacePayload.GroupLandBiomeMask(atlas,bytes)|
            (parent.GetShaderParameter("extension_payload_enabled").AsBool()?128:0);
    }

    internal static Shader SharedEntranceShader(ShaderMaterial parent,D atlas,byte[] bytes)
    {
        var shared=parent.Shader;
        if(!CaveSurfaceShader.IsSharedTerrain(shared))return shared;
        int key=EntranceVariantKey(parent,atlas,bytes,false);
        if(key<0)return shared;
        var original=CaveSurfaceShader.OriginalTerrain(shared);
        var compact=SpecializedTerrain(original,key&127,(key&128)!=0);
        if(compact is null||compact==original)return shared;
        var result=CaveSurfaceShader.SharedTerrain(compact);
        return CaveSurfaceShader.IsSharedTerrain(result)?result:shared;
    }

    // Never create a new cold shared entrance program in the live
    // publication loop. Use a previously drawn specialization if available,
    // otherwise retain the already prepared complete program. Offline and
    // headless parity checks still exercise every source-group variant.
    internal static Shader PreparedEntranceShader(ShaderMaterial parent,D atlas,byte[] bytes)
    {
        if(DisplayServer.GetName()=="headless")return SharedEntranceShader(parent,atlas,bytes);
        var shared=parent.Shader;
        int key=EntranceVariantKey(parent,atlas,bytes,false);
        var original=CaveSurfaceShader.OriginalTerrain(shared);
        if(key<0||!TryBuiltInTerrainMask(original,out int configured))return shared;
        bool extensions=(key&128)!=0;
        int mask=configured&((key&127)|128|(extensions?65280:0));
        if(mask==configured||!entranceTerrainVariants.TryGetValue((mask,!extensions),out var cached))return shared;
        var candidate=CaveSurfaceShader.SharedTerrain(cached);
        return TerrainShaderPreparation.IsEntrancePrepared(candidate)?candidate:shared;
    }

    internal static void ApplyEntranceShader(ShaderMaterial material,ShaderMaterial source,Shader selected)
    {
        if(material.Shader==selected)return;
        material.Shader=selected;
        // Preserve all surviving parent uniforms even if replacing the
        // Shader resets the native material's parameter storage.
        foreach(var value in selected.GetShaderUniformList())
        {
            using var uniform=value.AsGodotDictionary();
            string name=uniform["name"].AsString();
            using var parameter=source.GetShaderParameter(name);
            if(parameter.VariantType!=Variant.Type.Nil)material.SetShaderParameter(name,parameter);
        }
    }

    private static Shader EntranceTerrainShader(ShaderMaterial parent,D atlas,byte[] bytes,bool hive)
    {
        var original=CaveSurfaceShader.OriginalTerrain(parent.Shader);
        int key=EntranceVariantKey(parent,atlas,bytes,hive);
        return key<0?original:SpecializedTerrain(original,key&127,(key&128)!=0)??original;
    }

    internal string EntranceCompactSource(Shader shader,bool hive,bool common)
    {
        var key=(shader.GetInstanceId(),hive,common);
        string original=shader.Code;
        string extensions=hive?_surfaceShader.Extensions.Code:"";
        if(_compactSources.TryGetValue(key,out var cached)&&cached.Original==original&&cached.Extensions==extensions)return cached.Compact;
        string compact=_surfaceShader.CompactCode(original,true,true,hive,common);
        if(!_compactSources.ContainsKey(key))
        {
            if(_compactSourceRing.Count>=16)_compactSources.Remove(_compactSourceRing.Dequeue());
            _compactSourceRing.Enqueue(key);
        }
        _compactSources[key]=(original,extensions,compact);
        return compact;
    }

    public void release_uploaded_data(D data)
    {
        foreach(string field in new[]{"groups","collision_faces","surface_parts","collision_parts","water","frontiers","features","biome_ids"})data.Remove(field);
    }
    public D node(D data,D sources,ShaderMaterial interior,int style)=>node(data,sources,interior,style,true,true);
    public D node(D data,D sources,ShaderMaterial interior,int style,bool shadows)=>node(data,sources,interior,style,shadows,true);
    // Synchronous compatibility entry for offline baking and geometry checks.
    // The live streamer advances BeginPublication one bounded step at a time.
    public D node(D data,D sources,ShaderMaterial interior,int style,bool shadows,bool specialize_insect)
    {
        try
        {
            using var publication=BeginPublication(data,sources,interior,style,shadows,specialize_insect);
            while(!publication.Complete)publication.Step();
            return publication.TakeResult();
        }
        catch(Exception error){return Reject(error.Message);}
    }
    internal Publication BeginPublication(D data,D sources,ShaderMaterial interior,int style,bool shadows,bool specializeInsect)
        =>new(this,data,sources,interior,style,shadows,specializeInsect);

    private ShaderMaterial GroupMaterial(Vector3I key,string id,D group,D sources,ShaderMaterial interior,int style,
        bool specializeInsect,Dictionary<(string Source,int Variant),ShaderMaterial> templates,out byte[]? buriedVertices)
    {
        buriedVertices=null;
        if(id=="__interior__")return interior;
        if(!sources.TryGetValue(id,out var rawParent))throw new InvalidOperationException("Original parent material unavailable");
        using var parent=rawParent.AsGodotDictionary();
        var original=parent["material"].As<ShaderMaterial>();
        using var atlas=group["atlas"].AsGodotDictionary();
        var atlasBytes=atlas["bytes"].AsByteArray();
        buriedVertices=atlas.TryGetValue("buried_vertices",out var preparedBuried)?preparedBuried.AsByteArray():
            CaveSurfacePayload.BuriedVertices(atlas,atlasBytes);
        using var ids=interior.GetMeta("biome_ids",new A()).AsGodotArray();
        var registry=interior.HasMeta("biome_registry")?interior.GetMeta("biome_registry").As<Resource>():null;
        bool shared=style!=7&&ids.Count==0&&CaveSurfaceShader.IsSharedTerrain(original.Shader);
        // Keep proven compact and mixed-biome material templates distinct.
        int variant=EntranceVariantKey(original,atlas,atlasBytes,style==7);
        var templateKey=(id,variant);
        bool trace=Array.IndexOf(OS.GetCmdlineUserArgs(),"trace")>=0;ulong began=trace?Time.GetTicksUsec():0;
        void Mark(string operation)
        {
            if(!trace)return;
            ulong now=Time.GetTicksUsec();
            if(now-began>12000)GD.Print($"Entrance material {operation} took {(now-began)/1000.0:F1} ms cell={key}");
            began=now;
        }
        if(!templates.TryGetValue(templateKey,out var template))
        {
            template=(ShaderMaterial)original.Duplicate();
            templates.Add(templateKey,template);
            bool common=interior.GetMeta("cave_common_projection",true).AsBool();
            if(shared)
            {
                var selected=PreparedEntranceShader(original,atlas,atlasBytes);
                ApplyEntranceShader(template,original,selected);
                if(trace)GD.Print($"CAVE_ENTRANCE_VARIANT cell={key} source={id} compact={selected!=original.Shader} land_mask={variant&127} extensions={(variant&128)!=0}");
                template.SetShaderParameter("cave_surface_enabled",true);
                template.SetShaderParameter("cave_common_projection",common);
                template.SetShaderParameter("terrain_grid_enabled",false);
                template.SetShaderParameter("cave_cut_enabled",false);
                template.SetShaderParameter("flight_cell_size",0.0);
            }
            else
            {
                var terrainShader=EntranceTerrainShader(template,atlas,atlasBytes,style==7);
                Mark("terrain shader selection");
                string source=EntranceCompactSource(terrainShader,style==7,common);
                Mark("entrance shader source");
                if(source.Length==0)throw new InvalidOperationException("Surface material compilation rejected");
                var alternate=_biomes.shader_source(source,ids,registry,true);
                Mark("biome shader creation");
                if(alternate is null)throw new InvalidOperationException("Cave biome surface adapter rejected");
                if(trace)GD.Print($"CAVE_ENTRANCE_SHADER cell={key} biomes={ids} style={style} shared={CaveSurfaceShader.IsSharedTerrain(template.Shader)} source_bytes={source.Length} shader_id={alternate.GetInstanceId()}");
                template.Shader=alternate;
                Mark("shader assignment");
            }
            var origin=(Vector3)key*64;
            template.SetShaderParameter("cave_parent_offset",origin-parent["origin"].AsVector3());
            template.SetShaderParameter("cave_parent_origin",parent["origin"]);
            if(ids.Count>0)
            {
                using var context=interior.GetMeta("biome_context",new D()).AsGodotDictionary();
                _biomes.bind(template,ids,registry,context);
            }
            Mark("biome binding");
            if(style==7)
            {
                template.SetShaderParameter("biological_colors",GD.Load<Resource>("res://materials/biological_colors_v3.tres"));
                template.SetShaderParameter("cave_hive_entry_material",true);
                template.SetShaderParameter("alien_tissue_variation_enabled",interior.GetShaderParameter("alien_tissue_variation_enabled"));
            }
            else
            {
                using var bank=_palette.paths(style,specializeInsect);
                template.SetShaderParameter("cave_entry_geology",style);
                template.SetShaderParameter("cave_entry_colors",GD.Load<Resource>(bank["colors"].AsString()));
                template.SetShaderParameter("cave_entry_normals",GD.Load<Resource>(bank["normals"].AsString()));
                template.SetShaderParameter("cave_entry_compact_palette",bank["compact"]);
            }
            Mark("template palette");
        }
        // Only the atlas and its lane addressing are mutable per partition.
        // Each part still has a separate material and native texture.
        var material=(ShaderMaterial)template.Duplicate();
        using var image=Image.CreateFromData(atlas["width"].AsInt32(),atlas["height"].AsInt32(),false,Image.Format.Rgbaf,atlasBytes);
        material.SetShaderParameter("cave_surface_payload",ImageTexture.CreateFromImage(image));
        material.SetShaderParameter("cave_surface_texel_mask",Get(atlas,"texel_mask",(1<<CaveSurfacePayload.Texels)-1));
        material.SetShaderParameter("cave_surface_texels",Get(atlas,"texels_per_vertex",CaveSurfacePayload.Texels));
        Mark("partition atlas");
        return material;
    }
}
