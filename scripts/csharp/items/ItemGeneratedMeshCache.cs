using System.Collections.Generic;
using System.Linq;
using Godot;
using Array = Godot.Collections.Array;
using Dictionary = Godot.Collections.Dictionary;

namespace PredatorIsle.ItemStudio;

/// <summary>Bounded cache of packed item models. Each hit owns its editable meshes and materials.</summary>
public partial class ItemGeneratedMeshCache : RefCounted
{
    public const int MaximumEntries = 4;
    public const int MaximumTriangles = 100_000;
    private const string BridgePath = "res://studio_sources/PredatorIsleItemGenerator/scripts/core/GeneratedMeshCache.gd";

    private sealed record Entry(string Key, PackedScene Model, int Triangles, Dictionary Stats, Array Warnings)
    {
        public void Release()
        {
            Model.Dispose();
            Stats.Dispose();
            Warnings.Dispose();
        }
    }

    private readonly List<Entry> entries = new();
    private readonly object gate = new();

    public int EntryCount() { lock (gate) return entries.Count; }

    public int TotalTriangles() { lock (gate) return entries.Sum(entry => entry.Triangles); }

    public void Clear()
    {
        lock (gate)
        {
            foreach (var entry in entries)
                entry.Release();
            entries.Clear();
        }
    }

    public Dictionary Fetch(string key)
    {
        lock (gate)
        {
            int index = entries.FindIndex(entry => entry.Key == key);
            if (index < 0)
                return new Dictionary();

            var entry = entries[index];
            var model = entry.Model.Instantiate<Node3D>();
            bool success = false;
            try
            {
                Isolate(model, null);
                using var stats = entry.Stats.Duplicate(deep: true);
                using var warnings = entry.Warnings.Duplicate(deep: true);
                var result = new Dictionary
                {
                    ["root"] = model,
                    ["triangles"] = entry.Triangles,
                    ["stats"] = stats,
                    ["warnings"] = warnings
                };
                entries.RemoveAt(index);
                entries.Add(entry);
                success = true;
                return result;
            }
            finally
            {
                if (!success)
                    model.Free();
            }
        }
    }

    public void StoreResult(string key, Node3D root, int triangles, Dictionary stats, Array warnings)
    {
        if (triangles is <= 0 or > MaximumTriangles)
            return;

        var packed = new PackedScene();
        bool retained = false;
        try
        {
            // Duplicate the assembled tree without re-instantiating its source scenes.
            var copy = (Node3D)root.Duplicate((int)(Node.DuplicateFlags.Signals |
                Node.DuplicateFlags.Groups | Node.DuplicateFlags.Scripts));
            try
            {
                Isolate(copy, copy);
                if (packed.Pack(copy) != Error.Ok)
                    return;
            }
            finally { copy.Free(); }

            var replacement = new Entry(key, packed, triangles, stats.Duplicate(deep: true), warnings.Duplicate(deep: true));
            lock (gate)
            {
                int previous = entries.FindIndex(entry => entry.Key == key);
                if (previous >= 0)
                    RemoveAt(previous);
                entries.Add(replacement);
                retained = true;
                while (entries.Count > MaximumEntries || entries.Sum(entry => entry.Triangles) > MaximumTriangles)
                    RemoveAt(0);
            }
        }
        finally
        {
            if (!retained)
                packed.Dispose();
        }
    }

    private void RemoveAt(int index)
    {
        var entry = entries[index];
        entries.RemoveAt(index);
        entry.Release();
    }

    private static void Isolate(Node root, Node? owner)
    {
        var bridge = GD.Load<GDScript>(BridgePath);
        var meshes = new Dictionary<long, Variant>();
        var materials = new Dictionary<long, Variant>();
        try { Isolate(root, meshes, materials, owner, bridge); }
        finally
        {
            // The nodes and their mesh resources hold native references after assignment.
            foreach (var mesh in meshes.Values)
                mesh.Dispose();
            foreach (var material in materials.Values)
                material.Dispose();
        }
    }

    private static void Isolate(Node node, Dictionary<long, Variant> meshes, Dictionary<long, Variant> materials, Node? owner, GDScript bridge)
    {
        node.SceneFilePath = "";
        if (owner != null && node != owner)
            node.Owner = owner;

        foreach (var name in node.GetMetaList())
        {
            if (name == "_studio_material_refs" && node is MeshInstance3D)
                continue;
            using var value = node.GetMeta(name);
            if (value.VariantType == Variant.Type.Dictionary)
            {
                using var original = value.AsGodotDictionary();
                using var copy = original.Duplicate(deep: true);
                using var metadata = Variant.From(copy);
                node.SetMeta(name, metadata);
            }
            else if (value.VariantType == Variant.Type.Array)
            {
                using var original = value.AsGodotArray();
                using var copy = original.Duplicate(deep: true);
                using var metadata = Variant.From(copy);
                node.SetMeta(name, metadata);
            }
        }

        if (node is MeshInstance3D instance)
            IsolateMesh(instance, meshes, materials, bridge);

        int children = node.GetChildCount();
        for (int index = 0; index < children; index++)
            Isolate(node.GetChild(index), meshes, materials, owner, bridge);
    }

    private static void IsolateMesh(MeshInstance3D instance, Dictionary<long, Variant> meshes,
        Dictionary<long, Variant> materials, GDScript bridge)
    {
        // Keep resource references in scoped Variants. Typed Mesh and Material
        // wrappers can keep native resources alive until a managed collection.
        using var source = instance.Get(MeshInstance3D.PropertyName.Mesh);
        if (!source.AsBool())
            return;

        using var meshId = CallResource(bridge, source, "get_instance_id");
        using var count = CallResource(bridge, source, "get_surface_count");
        long key = meshId.AsInt64();
        int surfaces = count.AsInt32();
        if (!meshes.TryGetValue(key, out var mesh))
        {
            mesh = CallResource(bridge, source, "duplicate");
            meshes.Add(key, mesh);
            for (int surface = 0; surface < surfaces; surface++)
            {
                using var material = CallResource(bridge, source, "surface_get_material", surface);
                if (material.AsBool())
                {
                    using var _ = CallResource(bridge, mesh, "surface_set_material",
                        surface, CopyMaterial(bridge, material, materials));
                }
            }
        }

        // Assigning a mesh can reset override slots, so capture their copies first.
        var overrides = new Variant[surfaces];
        for (int surface = 0; surface < surfaces; surface++)
        {
            using var material = instance.Call("get_surface_override_material", surface);
            if (material.AsBool())
                overrides[surface] = CopyMaterial(bridge, material, materials);
        }
        instance.Set(MeshInstance3D.PropertyName.Mesh, mesh);
        for (int surface = 0; surface < surfaces; surface++)
        {
            using var _ = instance.Call("set_surface_override_material", surface, overrides[surface]);
        }
        IsolateInstanceMaterial(instance, GeometryInstance3D.PropertyName.MaterialOverride, materials, bridge);
        IsolateInstanceMaterial(instance, GeometryInstance3D.PropertyName.MaterialOverlay, materials, bridge);
        instance.RemoveMeta("_studio_material_refs");
    }

    private static void IsolateInstanceMaterial(MeshInstance3D instance, StringName property,
        Dictionary<long, Variant> materials, GDScript bridge)
    {
        using var material = instance.Get(property);
        if (material.AsBool())
            instance.Set(property, CopyMaterial(bridge, material, materials));
    }

    private static Variant CopyMaterial(GDScript bridge, Variant material, Dictionary<long, Variant> materials)
    {
        using var materialId = CallResource(bridge, material, "get_instance_id");
        long key = materialId.AsInt64();
        if (!materials.TryGetValue(key, out var copy))
        {
            copy = CallResource(bridge, material, "duplicate");
            materials.Add(key, copy);
        }
        return copy;
    }

    private static Variant CallResource(GDScript bridge, Variant resource, string method, params Variant[] arguments)
    {
        using var args = new Array(arguments);
        using var methodName = Variant.From(method);
        using var packedArgs = Variant.From(args);
        return bridge.Call("_call_native_resource", resource, methodName, packedArgs);
    }
}
