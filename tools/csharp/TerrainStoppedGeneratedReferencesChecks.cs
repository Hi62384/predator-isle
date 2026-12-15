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
        "oceanLand", "oceanLandTexture", "oceanLookup", "oceanLookupTexture",
        "oceanBaseMaterial", "oceanRefractedMaterial", "oceanFarMaterial"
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
    private readonly List<D> nodeSnapshots = new();
    private Expression? nodeIdentity;
    private int capturedNodeEntries;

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
        VerifyFreedNodeIdentity(require);
        KeepNodeDictionary("ring staging", (D)Read("ringNext")!, require);
        KeepNodeDictionary("independent ring staging", (D)Read("ringIndependentNext")!, require);
        KeepNodeDictionary("staged owners", terrain._staged, require);
        KeepNodeDictionary("published owners", terrain._active_chunks, require);
        KeepDictionary("ocean pending columns", (D)Read("oceanCavePending")!);
        foreach (DictionaryEntry entry in (IDictionary)Read("previousEntranceSupports")!)
            if (entry.Value is ValueTuple<D, D, long> support)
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

    // Godot 4.6.1 marshalls.cpp encodes an invalid Object variant as NIL.
    // is_same compares its stored ObjectID even after Node.Free. Use the
    // native utility via Expression, not an unsafe managed Variant layout.
    private bool SameIdentity(Variant a, Variant b)
    {
        if(nodeIdentity is null)
        {
            nodeIdentity=new Expression();
            if(nodeIdentity.Parse("is_same(a, b)",new[]{"a","b"})!=Error.Ok)
                throw new InvalidOperationException("Cannot parse Godot identity comparison: "+nodeIdentity.GetErrorText());
        }
        using var arguments=new A{a,b};
        using var result=nodeIdentity.Execute(arguments);
        if(nodeIdentity.HasExecuteFailed()||result.VariantType!=Variant.Type.Bool)
            throw new InvalidOperationException("Godot identity comparison failed: "+nodeIdentity.GetErrorText());
        return result.AsBool();
    }

    private bool NodeMapPreserved(D dictionary,D snapshot)
    {
        if(dictionary.Count!=snapshot.Count)return false;
        using var keys=(A)snapshot.Keys;
        for(int i=0;i<keys.Count;i++)
        {
            using var key=keys[i];
            if(!dictionary.TryGetValue(key,out var value))return false;
            using(value)
            using(var expected=snapshot[key])
                if(!SameIdentity(value,expected))return false;
        }
        return true;
    }

    private void VerifyFreedNodeIdentity(Action<bool,string> require)
    {
        // Positive and negative controls independent of which streaming
        // phase happens to be active at the real-world interruption.
        var first=new Node();var second=new Node();
        try
        {
            using var original=new D{[Vector3I.Zero]=first,[Vector3I.One]=second};
            using var snapshot=original.Duplicate();
            using var firstRef=original[Vector3I.Zero];
            using var secondRef=original[Vector3I.One];
            byte[] liveBytes=GD.VarToBytes(original);
            require(NodeMapPreserved(original,snapshot)&&!SameIdentity(firstRef,secondRef),
                "Node identity fixture did not distinguish distinct live references.");
            first.Free();second.Free();
            require(!GodotObject.IsInstanceValid(first)&&!GodotObject.IsInstanceValid(second)&&
                !liveBytes.AsSpan().SequenceEqual(GD.VarToBytes(original)),
                "Node identity fixture did not reproduce the engine's freed-object serialization change.");
            require(NodeMapPreserved(original,snapshot)&&!SameIdentity(firstRef,secondRef)&&
                !SameIdentity(firstRef,default),
                "Freed node references must retain their exact identities, not compare as interchangeable nulls.");
            original[Vector3I.Zero]=secondRef;original[Vector3I.One]=firstRef;
            require(!NodeMapPreserved(original,snapshot),
                "Node map stop probe accepted swapped freed object identities.");
            original[Vector3I.Zero]=firstRef;original[Vector3I.One]=secondRef;
            original[Vector3I.Zero]=default(Variant);
            require(!NodeMapPreserved(original,snapshot),
                "Node map stop probe accepted replacing a freed reference with nil.");
            original.Clear();
            require(!NodeMapPreserved(original,snapshot),
                "Node map stop probe accepted a cleared borrowed dictionary.");
        }
        finally
        {
            if(GodotObject.IsInstanceValid(first))first.Free();
            if(GodotObject.IsInstanceValid(second))second.Free();
        }
    }

    private void KeepNodeDictionary(string name,D dictionary,Action<bool,string> require)
    {
        nativeOwner!.Add(dictionary);
        var snapshot=dictionary.Duplicate();
        nodeSnapshots.Add(snapshot);
        capturedNodeEntries+=snapshot.Count;
        using var values=(A)snapshot.Values;
        for(int i=0;i<values.Count;i++)
        {
            using var value=values[i];
            var node=value.AsGodotObject() as MeshInstance3D;
            require(GodotObject.IsInstanceValid(node),
                "Expected a live mesh owner before stopping "+name);
            borrowed.Add((name+" scene node retirement",()=>!GodotObject.IsInstanceValid(node)));
            if(node?.Mesh is Mesh mesh)Borrow(name+" mesh",mesh);
            if(node?.GetNodeOrNull<CollisionShape3D>("NearTerrainCollision/Heightfield")?.Shape is Shape3D shape)
                Borrow(name+" shape",shape);
        }
        borrowed.Add((name+" entries",()=>NodeMapPreserved(dictionary,snapshot)));
    }

    private void KeepDictionary(string name, D dictionary)
    {
        nativeOwner!.Add(dictionary);
        // Resource/value dictionaries still require byte-exact preservation.
        // Non-refcounted scene-node maps use KeepNodeDictionary instead.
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
            ((D)Read("ringNext")!).Count == 0 && ((D)Read("ringIndependentNext")!).Count==0 &&
            host!._staged.Count==0&&host._active_chunks.Count==0,
            "Stopped terrain retains borrowed entrance/staging holders");
        require(Read("_water") is null && Read("previewSeams") is null && Read("ringDebugMap") is null,
            "Stopped terrain retains generated scene-node aliases");
        foreach (var item in borrowed) require(item.Preserved(), "Terminal terrain release modified or disposed borrowed " + item.Name);
        return new D { ["observed_generated_resource_fields"] = observed.ToArray(), ["retained_resource_controls"] = identities.Count,
            ["borrowed_controls"] = borrowed.Count, ["checked_before_existing_gc"] = true,
            ["borrowed_node_map_entries"]=capturedNodeEntries,["freed_node_identity_controls"]=true,
            ["scope"] = "Actual saved-world setup and stop with the managed terrain wrapper plus original resource/collection aliases held. Verifies terminal reference release and surviving borrowed products; optional ocean/seam/mesh/shape fields are covered only when observed. Does not establish exit139 causality." };
    }

    public void Dispose()
    {
        if (nativeOwner is null) return;
        var releasing = nativeOwner; nativeOwner = null;
        try { releasing.Dispose(); }
        finally
        {
            borrowed.Clear();
            foreach(var snapshot in nodeSnapshots)snapshot.Dispose();
            nodeSnapshots.Clear();
            nodeIdentity?.Dispose();nodeIdentity=null;
            identities.Clear(); observed.Clear(); host = null;
        }
    }
}
