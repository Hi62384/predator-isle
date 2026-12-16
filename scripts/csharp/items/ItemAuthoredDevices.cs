using System;
using Godot;
using VariantArray = Godot.Collections.Array;
using VariantDictionary = Godot.Collections.Dictionary;

namespace PredatorIsle.ItemStudio;

public partial class ItemAuthoredDevices : RefCounted
{
    private const string LightBackend = "powered_light_profile_backend";
    private const string DeviceBackend = "electronic_device_profile_backend";
    private const string AssetDirectory = "res://studio_sources/PredatorIsleItemGenerator/assets/modules/devices/";
    private readonly ItemProfileGeometry _geometry = new();

    public bool Supports(string id) => id is LightBackend or DeviceBackend;

    public Node3D? Generate(string backend, VariantDictionary config, Callable loadAsset, Callable makeMaterial, Callable addMount)
    {
        string profile = Text(config, "profile_id");
        bool light = backend == LightBackend;
        bool available = light ? profile is "flashlight" or "headlamp" or "lantern" or "floodlight" or "defensive"
            : profile is "radio" or "motion_alarm" or "mineral_scanner" or "crystal_detector" or "crystal_beacon" or "portable_research";

        if (!Supports(backend) || !available)
            return null;

        string path = AssetDirectory + profile + ".glb";
        if (!ResourceLoader.Exists(path) || loadAsset.Call(profile, path).AsGodotObject() is not Node3D root)
            return null;

        using var parameters = Object(config, "parameters");
        using var materials = Object(config, "materials");
        using var options = Object(config, "optional_components");
        using var attachments = Object(config, "attachments");
        double condition = Value(config, "condition", 1).AsDouble();
        long seed = Value(config, "seed", 731).AsInt64();
        double quality = Value(config, "quality", 1).AsDouble();
        float glow = Value(parameters, "glow", 0.12).AsSingle();
        root.Scale = Vector3.One * Value(parameters, "size", 1).AsSingle();
        using var assemblies = new VariantDictionary();
        using var sockets = root.GetMeta("sockets", new VariantArray()).AsGodotArray();
        using var contacts = new VariantArray();
        var socketPoints = new System.Collections.Generic.Dictionary<string, Vector3>();

        foreach (Node child in root.FindChildren("*", "MeshInstance3D", true, false))
        {
            if (child is not MeshInstance3D node)
                continue;

            using var extra = node.GetMeta("extras", new VariantDictionary()).AsGodotDictionary();
            string role = Text(extra, "device_role", "housing");
            node.SetMeta("component_id", role);
            node.SetMeta("uv_units", "metres");
            string name = node.Name.ToString().ToLowerInvariant();
            if ((name.Contains("antenna socket", StringComparison.Ordinal) || name.Contains("strap lug", StringComparison.Ordinal)) &&
                !socketPoints.ContainsKey(role))
                socketPoints.Add(role, RelativeTransform(node, root) * node.GetAabb().GetCenter());

            bool disabled = options.TryGetValue(role, out var option) && !option.AsBool();
            bool missingAttachment = (role is "antenna" or "head_strap") && !Value(attachments, "device_" + role, false).AsBool();
            if (disabled || missingAttachment)
            {
                node.GetParent().RemoveChild(node);
                node.Free();
                continue;
            }

            if (!assemblies.ContainsKey(role))
                assemblies[role] = new VariantArray();

            using var parts = assemblies[role].AsGodotArray();
            parts.Add(root.GetPathTo(node).ToString());
            ConfigureMaterials(node, role, Text(materials, role), condition, seed, quality, glow, light, makeMaterial);
        }

        var meshes = root.FindChildren("*", "MeshInstance3D", true, false);
        foreach (Node node in meshes)
        {
            using var extra = node.GetMeta("extras", new VariantDictionary()).AsGodotDictionary();
            if (!extra.TryGetValue("contact_target", out var target))
                continue;

            foreach (Node candidate in meshes)
            {
                using var candidateExtra = candidate.GetMeta("extras", new VariantDictionary()).AsGodotDictionary();
                if (Text(candidateExtra, "original_part_name") == target.AsString())
                    contacts.Add(Contact(node.Name.ToString() + " seated contact", extra["contact_point"], root, candidate, 0.003));
            }
        }

        if (profile is "radio" or "headlamp")
        {
            string socket = profile == "radio" ? "antenna" : "head_strap";
            socketPoints.TryGetValue(socket, out Vector3 where);
            VariantDictionary definition = Socket(socket, where, 1, 0.5);
            definition["interface"] = "authored fitted assembly; original per-part transforms preserved";
            sockets.Add(definition);
        }

        MeshInstance3D? largest = null;
        var box = new Aabb();
        float largestVolume = -1;
        foreach (Node child in meshes)
        {
            if (child is not MeshInstance3D node || node.GetMeta("component_id", "").AsString() != "housing")
                continue;

            Aabb bounds = RelativeTransform(node, root) * node.GetAabb();
            float volume = bounds.Volume;
            if (volume > largestVolume)
            {
                largest = node;
                box = bounds;
                largestVolume = volume;
            }
        }

        if (largest is not null)
        {
            Vector3 center = RearSurface(largest, root, box);
            sockets.Add(Socket("mount", center, box.Size.X * 0.5, 1));
            if (Value(attachments, "device_mount", false).AsBool())
            {
                Vector3 dimensions = new(box.Size.X * 0.45f, Math.Min(0.035f, box.Size.Y * 0.5f), 0.008f);
                var mount = (MeshInstance3D)addMount.Call(root, _geometry.RoundedBox(dimensions, 0.001)).AsGodotObject()!;
                mount.Position = new Vector3(center.X, center.Y, center.Z - 0.003f);
                mount.SetMeta("component_id", "mount");
                assemblies["mount"] = new VariantArray { mount.Name.ToString() };
                contacts.Add(Contact("rear mount seating", Coordinates(center), root, largest, 0.001));
            }
        }

        root.SetMeta("intended_contacts", contacts);
        root.SetMeta("assemblies", assemblies);
        root.SetMeta("complete", true);
        root.SetMeta("sockets", sockets);
        root.SetMeta("seed_behavior", "Fixed engineered exterior; seed varies material wear only, never internal mechanisms.");
        root.SetMeta("warnings", new VariantArray
        {
            "Original authored exterior assembly. Housing material families share compatible engineered shell geometry. Size scales the complete assembly; no unsupported emitter counts or electrical claims.",
            "Crystal appearance is configurable fictional game art, not an assigned canonical power."
        });
        return root;
    }

    private static void ConfigureMaterials(MeshInstance3D node, string role, string selected, double condition, long seed,
        double quality, float glow, bool light, Callable makeMaterial)
    {
        using var originals = new VariantArray();
        int count = node.Mesh!.GetSurfaceCount();
        for (int surface = 0; surface < count; surface++)
        {
            if (node.GetActiveMaterial(surface) is not StandardMaterial3D material)
                continue;

            string source = material.GetMeta("authored_source_material", material.ResourceName).AsString().ToLowerInvariant();
            bool rim = source.Contains("optical rim coating", StringComparison.Ordinal);
            bool crystal = source.Contains("crystal", StringComparison.Ordinal);
            bool applySelected = role == "housing"
                ? rim || source.Contains("anodized", StringComparison.Ordinal) || source.Contains("polymer", StringComparison.Ordinal) || source.Contains("satin", StringComparison.Ordinal)
                : (role is "power" or "functional_module") && crystal;

            if (role == "lens" && (selected is "glass" or "tempered_glass"))
            {
                material = Copy(material);
                material.Roughness = selected == "glass" ? 0.10f : 0.16f;
                node.SetSurfaceOverrideMaterial(surface, material);
            }

            if (applySelected && selected.Length > 0 &&
                makeMaterial.Call(selected, condition, seed, quality).AsGodotObject() is StandardMaterial3D replacement)
            {
                material = Copy(replacement);
                node.SetSurfaceOverrideMaterial(surface, material);
                node.SetMeta("material_id", selected);
            }

            if (role == "housing" && rim && selected.Length > 0)
            {
                material = Copy(material);
                material.Roughness = Math.Max(material.Roughness, 0.43f);
                material.MetallicSpecular = 0.35f;
                material.AlbedoColor = material.AlbedoColor.Darkened(0.35f);
                material.SetMeta("custom_surface", true);
                node.SetSurfaceOverrideMaterial(surface, material);
            }

            if (crystal && selected.StartsWith("crystal_", StringComparison.Ordinal))
            {
                material = Copy(material);
                material.AlbedoColor = selected switch
                {
                    "crystal_red" => new Color(0.47f, 0.17f, 0.12f, 0.84f),
                    "crystal_blue" => new Color(0.16f, 0.36f, 0.55f, 0.81f),
                    "crystal_green" => new Color(0.20f, 0.40f, 0.29f, 0.83f),
                    "crystal_yellow" => new Color(0.57f, 0.43f, 0.19f, 0.84f),
                    "crystal_purple" => new Color(0.37f, 0.23f, 0.48f, 0.82f),
                    _ => new Color(0.55f, 0.67f, 0.70f, 0.80f)
                };
                material.AlbedoTexture = null;
                material.NormalEnabled = false;
                material.NormalTexture = null;
                material.RoughnessTexture = null;
                material.Metallic = 0;
                material.Roughness = (float)(0.18 + 0.18 * (1 - condition));
                material.MetallicSpecular = 0.65f;
                material.Transparency = BaseMaterial3D.TransparencyEnum.AlphaDepthPrePass;
                material.EmissionEnabled = false;
                material.SetMeta("custom_surface", true);
                node.SetSurfaceOverrideMaterial(surface, material);
            }

            if (((role is "emitter" or "secondary_emitter") &&
                    (source.Contains("led", StringComparison.Ordinal) || source.Contains("lens", StringComparison.Ordinal))) ||
                (light && role == "lens" && material.Transparency == BaseMaterial3D.TransparencyEnum.Disabled))
            {
                material = Copy(material);
                material.EmissionEnabled = true;
                material.Emission = new Color(0.78f, 0.72f, 0.51f);
                material.EmissionEnergyMultiplier = glow;
                node.SetSurfaceOverrideMaterial(surface, material);
            }

            originals.Add(material);
        }

        node.SetMeta("_studio_material_refs", originals);
    }

    private static Transform3D RelativeTransform(Node3D node, Node root)
    {
        Transform3D result = node.Transform;
        for (Node? parent = node.GetParent(); parent != root && parent is Node3D spatial; parent = parent.GetParent())
            result = spatial.Transform * result;

        return result;
    }

    private static Vector3 RearSurface(MeshInstance3D node, Node root, Aabb box)
    {
        Transform3D transform = RelativeTransform(node, root);
        Vector3 end = box.GetCenter();
        Vector3 start = new(end.X, end.Y, box.Position.Z - 0.01f);
        Vector3 direction = end - start;
        Vector3 closest = end;
        float distance = float.PositiveInfinity;
        Mesh mesh = node.Mesh!;
        for (int surface = 0; surface < mesh.GetSurfaceCount(); surface++)
        {
            using var arrays = mesh.SurfaceGetArrays(surface);
            using var vertexData = arrays[(int)Mesh.ArrayType.Vertex];
            using var indexData = arrays[(int)Mesh.ArrayType.Index];
            Vector3[] vertices = vertexData.AsVector3Array();
            int[] indices = indexData.VariantType == Variant.Type.Nil ? [] : indexData.AsInt32Array();
            int count = indices.Length == 0 ? vertices.Length : indices.Length;
            for (int index = 0; index + 2 < count; index += 3)
            {
                Vector3 a = Vertex(index);
                Vector3 b = Vertex(index + 1);
                Vector3 c = Vertex(index + 2);
                Vector3 normal = (b - a).Cross(c - a).Normalized();
                float denominator = normal.Dot(direction);
                if (Math.Abs(denominator) < 1e-12)
                    continue;
                double t = (double)normal.Dot(a - start) / denominator;
                if (t < 0 || t > 1)
                    continue;
                Vector3 hit = start + direction * (float)t;
                if ((b - a).Cross(hit - a).Dot(normal) < -1e-10 || (c - b).Cross(hit - b).Dot(normal) < -1e-10 ||
                    (a - c).Cross(hit - c).Dot(normal) < -1e-10)
                    continue;

                float squared = start.DistanceSquaredTo(hit);
                if (squared < distance)
                {
                    closest = hit;
                    distance = squared;
                }
            }

            Vector3 Vertex(int index) => transform * vertices[indices.Length == 0 ? index : indices[index]];
        }

        return closest;
    }

    private static StandardMaterial3D Copy(StandardMaterial3D material) => (StandardMaterial3D)material.Duplicate();

    private static VariantDictionary Object(VariantDictionary config, string key) =>
        config.TryGetValue(key, out var value) ? value.AsGodotDictionary() : new VariantDictionary();

    private static Variant Value(VariantDictionary config, string key, Variant fallback) =>
        config.TryGetValue(key, out var value) ? value : fallback;

    private static string Text(VariantDictionary config, string key, string fallback = "") =>
        Value(config, key, fallback).AsString();

    private static VariantArray Coordinates(Vector3 value) => new() { value.X, value.Y, value.Z };

    private static VariantDictionary Socket(string id, Vector3 position, double size, double weight) => new()
    {
        ["id"] = id,
        ["category"] = id,
        ["position"] = Coordinates(position),
        ["rotation"] = new VariantArray { 0, 0, 0 },
        ["max_size"] = size,
        ["max_weight"] = weight
    };

    private static VariantDictionary Contact(string id, Variant point, Node root, Node target, double gap) => new()
    {
        ["id"] = id,
        ["point"] = point,
        ["target_path"] = root.GetPathTo(target).ToString(),
        ["max_gap_m"] = gap
    };
}
