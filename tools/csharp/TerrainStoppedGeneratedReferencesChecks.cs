using Godot;
using PredatorIsle.Terrain;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using A = Godot.Collections.Array;
using D = Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

/// <summary>Inspect a stopped real world while its managed wrapper and borrowed products survive.</summary>
internal sealed class TerrainStoppedGeneratedReferencesChecks : IDisposable
{
    private static readonly string[] resourceNames = {
        "_terrain_material", "_swamp_water_material", "_cliff_array", "_settings_snapshot",
        "flightMask", "flightTexture", "middleMask", "middleTexture", "seamMaterial",
        "oceanLand", "oceanLandTexture", "oceanLookup", "oceanLookupTexture"
    };
    private static readonly string[] dictionaryNames = {
        "_lod_materials", "_cliff_uniform_cache", "_ground_uniform_cache",
        "_extension_mesh_tiles", "_badlands_mesh_tiles", "_tropical_mesh_tiles", "_coast_mesh_tiles",
        "_mountain_mesh_tiles", "_swamp_mesh_tiles", "_jungle_mesh_tiles", "_forest_mesh_tiles", "_savanna_mesh_tiles"
    };
    private static readonly string[] savedNames = {
        "settings", "cave_settings", "cliff_normal_settings", "ground_material_settings", "ring_settings"
    };
    private ChunkTerrain? host;
    private A? nativeOwner = new();
    private readonly HashSet<ulong> identities = new();
    private readonly List<(string Name, Func<bool> Preserved)> borrowed = new();
    private readonly List<string> observed = new();

    private TerrainStoppedGeneratedReferencesChecks(ChunkTerrain terrain) { host = terrain; }

    internal static TerrainStoppedGeneratedReferencesChecks Capture(ChunkTerrain terrain, Action<bool, string> require)
    {
        var probe = new TerrainStoppedGeneratedReferencesChecks(terrain);
        try { probe.Capture(require); return probe; }
        catch { probe.Dispose(); throw; }
    }

    private object? Read(string name)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        var property = typeof(ChunkTerrain).GetProperty(name, flags);
        if (property is not null) return property.GetValue(host);
        var field = typeof(ChunkTerrain).GetField(name, flags)
            ?? throw new InvalidOperationException("Missing terrain lifetime field: " + name);
        return field.GetValue(host);
    }

    private void Capture(Action<bool, string> require)
    {
        var terrain = host!;
        require(terrain.IsInsideTree() && terrain.nested_rings && terrain._terrain_material is not null &&
            terrain._lod_materials.Count > 1 && terrain._feature_materials.Count > 0 && terrain._extension_materials.Count > 0,
            "The saved-world stop probe did not observe production-generated terrain materials");
        require(Read("flightMask") is Image && Read("middleMask") is Image &&
            Read("flightTexture") is ImageTexture && Read("middleTexture") is ImageTexture,
            "The saved-world stop probe did not observe the actual generated coverage images and textures");
        foreach (string name in resourceNames)
            if (Read(name) is Resource resource) { observed.Add(name); Borrow(name, resource); }
        foreach (string name in savedNames)
            if (Read(name) is Resource resource)
            {
                Borrow("saved " + name, resource);
                borrowed.Add(("saved export " + name, () => ReferenceEquals(Read(name), resource)));
            }
        foreach (string name in dictionaryNames) KeepDictionary(name, (D)Read(name)!);
        KeepArray("feature materials", (A)terrain._feature_materials);
        KeepArray("extension materials", (A)terrain._extension_materials);
        KeepArray("cliff signature", terrain._cliff_texture_cache);
        foreach (var value in terrain._lod_materials.Values)
            if (value.AsGodotObject() is Resource material) Borrow("actual LOD material", material);
        foreach (var material in terrain._feature_materials) Borrow("actual feature material", material);
        foreach (var material in terrain._extension_materials) Borrow("actual extension material", material);
        KeepNodeMap("ring staging", (D)Read("ringNext")!,require);
        KeepNodeMap("active terrain owners",terrain._active_chunks,require);
        KeepNodeMap("detached terrain staging",terrain._staged,require);
        KeepDictionary("ocean pending columns", (D)Read("oceanCavePending")!);
        foreach (DictionaryEntry entry in (IDictionary)Read("previousEntranceSupports")!)
            if (entry.Value is ValueTuple<D, D> support)
            { KeepDictionary("borrowed detail columns", support.Item1); KeepDictionary("borrowed rim columns", support.Item2); }
        if (terrain._water?.Mesh is Mesh water) Borrow("actual water mesh", water);
        // Initial cancellation may precede the first uploaded terrain owner.
        // Inspect an actual mesh/shape when present; do not add waits or fabricate one.
        foreach (var value in terrain._active_chunks.Values)
        {
            var node = value.As<MeshInstance3D>();
            if (node.Mesh is Mesh mesh) Borrow("actual terrain mesh", mesh);
            if (node.GetNodeOrNull<CollisionShape3D>("NearTerrainCollision/Heightfield")?.Shape is Shape3D shape)
                Borrow("actual terrain shape", shape);
            break;
        }
    }

    // Scene-owned Nodes, unlike the borrowed Resource controls below,
    // must die when the world is freed. Godot serializes dead object
    // Variants differently from live instance IDs, so byte equality across
    // Node destruction is not a dictionary mutation proof. Check exact
    // membership and each original node's actual lifetime instead.
    private void KeepNodeMap(string name,D dictionary,Action<bool,string> require)
    {
        nativeOwner!.Add(dictionary);
        var entries=dictionary.Select(pair=>(Key:pair.Key.AsVector3I(),
            Node:pair.Value.AsGodotObject() as Node)).ToArray();
        require(entries.All(entry=>GodotObject.IsInstanceValid(entry.Node)),
            "The live "+name+" contains a missing or freed owner");
        observed.Add(name+" entries="+entries.Length);
        borrowed.Add((name,()=>
        {
            if(dictionary.Count!=entries.Length)return false;
            foreach(var entry in entries)
            {
                if(GodotObject.IsInstanceValid(entry.Node)||!dictionary.TryGetValue(entry.Key,out var value))return false;
                using(value)
                {
                    if(value.VariantType==Variant.Type.Nil)continue;
                    if(value.VariantType!=Variant.Type.Object||GodotObject.IsInstanceValid(value.AsGodotObject()))return false;
                }
            }
            return true;
        }));
    }

    private void KeepDictionary(string name, D dictionary)
    {
        nativeOwner!.Add(dictionary);
        // VarToBytes defaults to object IDs, not full object/property serialization.
        byte[] bytes = GD.VarToBytes(dictionary);
        borrowed.Add((name, () => bytes.AsSpan().SequenceEqual(GD.VarToBytes(dictionary))));
    }
    private void KeepArray(string name, A array)
    {
        nativeOwner!.Add(array);
        byte[] bytes = GD.VarToBytes(array);
        borrowed.Add((name, () => bytes.AsSpan().SequenceEqual(GD.VarToBytes(array))));
    }
    private void Borrow(string name, Resource resource)
    {
        ulong identity = resource.GetInstanceId();
        if (!identities.Add(identity)) return;
        nativeOwner!.Add(resource);
        borrowed.Add((name + " identity", () => GodotObject.IsInstanceValid(resource) && resource.GetInstanceId() == identity));
        if (resource is Image image)
        {
            int width = image.GetWidth(), height = image.GetHeight(); var format = image.GetFormat(); byte[] bytes = image.GetData();
            borrowed.Add((name + " pixels", () => image.GetWidth() == width && image.GetHeight() == height &&
                image.GetFormat() == format && bytes.AsSpan().SequenceEqual(image.GetData())));
        }
        else if (resource is Texture2D texture)
        {
            int width = texture.GetWidth(), height = texture.GetHeight();
            borrowed.Add((name + " dimensions", () => texture.GetWidth() == width && texture.GetHeight() == height));
        }
        else if (resource is ShaderMaterial material)
        {
            ulong shader = material.Shader?.GetInstanceId() ?? 0;
            borrowed.Add((name + " shader", () => (material.Shader?.GetInstanceId() ?? 0) == shader));
        }
        else if (resource is ConcavePolygonShape3D shape)
        {
            var faces = shape.GetFaces();
            borrowed.Add((name + " faces", () => faces.AsSpan().SequenceEqual(shape.GetFaces())));
        }
        else if (resource is ArrayMesh mesh)
        {
            int surfaces = mesh.GetSurfaceCount();
            borrowed.Add((name + " surfaces", () => mesh.GetSurfaceCount() == surfaces));
        }
    }

    internal D AssertReleased(Action<bool, string> require)
    {
        require(host is not null && !GodotObject.IsInstanceValid(host), "Stop probe must retain the freed world's managed terrain wrapper");
        foreach (string name in resourceNames) require(Read(name) is null, "Stopped terrain retains generated resource: " + name);
        foreach (string name in dictionaryNames) require(((D)Read(name)!).Count == 0, "Stopped terrain retains generated cache: " + name);
        require(host!._feature_materials.Count == 0 && host._extension_materials.Count == 0 && host._cliff_texture_cache.Count == 0,
            "Stopped terrain retains generated material/signature arrays");
        require(((D)Read("oceanCavePending")!).Count == 0 &&
            ((IDictionary)Read("oceanCaveSamples")!).Count == 0 &&
            ((ICollection<Vector2I>)Read("oceanPublishedCells")!).Count == 0 &&
            ((IDictionary)Read("oceanCaveSlots")!).Count == 0 &&
            !(bool)Read("oceanCavePendingReady")! && !(bool)Read("oceanCaveNeedsRefresh")!,
            "Stopped terrain retains ocean atlas columns, samples, slots or pending work");
        require(((IDictionary)Read("previousEntranceSupports")!).Count == 0 &&
            ((D)Read("ringNext")!).Count == 0&&host!._active_chunks.Count==0&&host._staged.Count==0,
            "Stopped terrain retains borrowed entrance/staging holders");
        require(Read("_water") is null && Read("previewSeams") is null && Read("ringDebugMap") is null,
            "Stopped terrain retains generated scene-node aliases");
        foreach (var item in borrowed) require(item.Preserved(), "Terminal terrain release modified or disposed borrowed " + item.Name);
        return new D { ["observed_generated_resource_fields"] = observed.ToArray(), ["retained_resource_controls"] = identities.Count,
            ["borrowed_controls"] = borrowed.Count, ["checked_before_existing_gc"] = true,
            ["scope"] = "Actual saved-world setup and stop with the managed terrain wrapper plus original resource/collection aliases held. Verifies terminal reference release and surviving borrowed products; optional ocean/seam/mesh/shape fields are covered only when observed. Does not establish exit139 causality." };
    }

    public void Dispose()
    {
        if (nativeOwner is null) return;
        var releasing = nativeOwner; nativeOwner = null;
        try { releasing.Dispose(); }
        finally { borrowed.Clear(); identities.Clear(); observed.Clear(); host = null; }
    }
}
