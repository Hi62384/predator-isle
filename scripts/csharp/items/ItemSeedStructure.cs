using System;
using Godot;
using Array = Godot.Collections.Array;
using Dictionary = Godot.Collections.Dictionary;

namespace PredatorIsle.ItemStudio;

/// <summary>Applies the same seed-dependent shape to a model and its attachment coordinates.</summary>
public partial class ItemSeedStructure : RefCounted
{
    public const int ProfileVersion = 1;

    private static readonly string[] StyleLabels = ["full_belly", "tapered", "high_shoulder", "low_shoulder"];
    private static readonly double[] ShaftWidth = [.14, -.12, .08, -.06];
    private static readonly double[] ShaftDepth = [-.05, .10, .04, -.08];
    private static readonly double[] StorageWidth = [.12, -.14, .16, -.16];
    private static readonly double[] StorageDepth = [.14, -.10, -.10, .12];

    private readonly record struct Profile(string Family, int Style, double Bend, double Variation);

    private sealed class Warp(Profile profile, Aabb bounds)
    {
        public readonly Profile Profile = profile;
        public readonly Aabb Bounds = bounds;
        public readonly double Step = Math.Max(bounds.Size.Length() * .00005, .000001);
        public int MeshNodes;
        public int Vertices;
        public float MaximumDisplacement;
        public float MinimumJacobian = float.PositiveInfinity;
    }

    public string FamilyFor(Dictionary blueprint)
    {
        if (blueprint.TryGetValue("method", out var method) && method.AsString() == "premade")
            return "";
        return blueprint.TryGetValue("id", out var id) ? id.AsString() switch
        {
            "dagger" or "sword" => "blade_profile",
            "mace" or "spear" or "staff" or "mining_hammer" or "scythe" or "excavation_brush" or
                "throwing_spear" or "fishing_spear" or "harpoon" or "oar" or "paddle" => "shaft_profile",
            "small_pouch" or "satchel" or "small_backpack" or "expedition_backpack" or "heavy_cargo_pack" or
                "medical_bag" or "medical_pouch" or "first_aid_kit" or "bait_container" or "waterskin" or
                "quiver" or "weapon_sheath" or "holster" => "storage_profile",
            "bedroll" or "hammock" => "cloth_profile",
            _ => ""
        } : "";
    }

    public Dictionary Descriptor(Dictionary blueprint, Dictionary config)
    {
        var family = FamilyFor(blueprint);
        return family.Length == 0 ? Unsupported("Fixed or separately authored construction.")
            : Describe(BuildProfile(family, config));
    }

    public Dictionary Apply(Node3D root, Dictionary blueprint, Dictionary config)
    {
        var family = FamilyFor(blueprint);
        if (family.Length == 0)
            return Unsupported("Fixed or separately authored construction.");

        if (root.HasMeta("seed_structure"))
        {
            using var existing = root.GetMeta("seed_structure").AsGodotDictionary();
            return existing.Duplicate(deep: true);
        }

        var bounds = FindBounds(root, Transform3D.Identity);
        if (bounds is not { } box || box.Size.Length() < .00001f)
            return Unsupported("Empty geometry.");

        var profile = BuildProfile(family, config);
        var warp = new Warp(profile, box);
        WarpNodes(root, Transform3D.Identity, warp);
        WarpPositions(root, "intended_contacts", "point", warp);
        WarpPositions(root, "sockets", "position", warp);
        using var report = Describe(profile);
        report["max_displacement_m"] = warp.MaximumDisplacement;
        report["mesh_nodes"] = warp.MeshNodes;
        report["vertices"] = warp.Vertices;
        report["minimum_jacobian"] = warp.MinimumJacobian;
        report["scope"] = "Coherent bounded section profiles; fixed authored designs are excluded.";
        root.SetMeta("seed_structure", report);
        return report.Duplicate(deep: true);
    }

    private static Profile BuildProfile(string family, Dictionary config)
    {
        long seed = config.TryGetValue("seed", out var configuredSeed) ? configuredSeed.AsInt64() : 0;
        using var random = new RandomNumberGenerator { Seed = unchecked((ulong)(seed * 1664525 + 1013904223)) };
        string handle = "hardwood";
        if (config.TryGetValue("materials", out var value) && value.VariantType == Variant.Type.Dictionary)
        {
            using var materials = value.AsGodotDictionary();
            if (materials.TryGetValue("handle", out var material))
                handle = material.AsString();
        }
        double bend = random.RandfRange(-1, 1);
        if (handle is "bamboo" or "steel" or "stainless_steel" or "iron" or "aluminum" or "titanium")
            bend *= .12;
        return new Profile(family, (int)((seed % 4 + 4) % 4), bend, random.RandfRange(-1, 1));
    }

    private static Dictionary Describe(Profile profile) => new()
    {
        ["version"] = ProfileVersion,
        ["supported"] = true,
        ["family"] = profile.Family,
        ["style"] = profile.Style,
        ["bend"] = profile.Bend,
        ["variation"] = profile.Variation,
        ["style_label"] = StyleLabels[profile.Style]
    };

    private static Dictionary Unsupported(string reason) => new()
    {
        ["version"] = ProfileVersion, ["supported"] = false, ["reason"] = reason
    };

    private static Aabb? FindBounds(Node node, Transform3D transform)
    {
        if (node.GetMeta("preview_only", false).AsBool())
            return null;
        string name = node.Name;
        if (name.StartsWith("Attached", StringComparison.Ordinal) || name is "GripWrap" or "Lanyard" or "CarryLoop" or "CarryingLoop")
            return null;

        Aabb? bounds = node is MeshInstance3D { Mesh: { } mesh } ? transform * mesh.GetAabb() : null;
        var children = node.GetChildren();
        foreach (var child in children)
        {
            var childTransform = child is Node3D spatial ? transform * spatial.Transform : transform;
            if (FindBounds(child, childTransform) is { } childBounds)
                bounds = bounds is { } current ? current.Merge(childBounds) : childBounds;
        }
        return bounds;
    }

    private static Vector3 Map(Vector3 point, Warp warp)
    {
        var box = warp.Bounds;
        var profile = warp.Profile;
        int style = profile.Style;
        var center = box.GetCenter();
        double t = Math.Clamp(((double)point.Y - box.Position.Y) / Math.Max(box.Size.Y, .0001), 0, 1);
        switch (profile.Family)
        {
            case "blade_profile":
            {
                double bladeT = Math.Clamp((t - .22) / .78, 0, 1);
                double envelope = Math.Sin(bladeT * Math.PI);
                double shoulder = Math.Sin(bladeT * Math.Tau);
                double shape = style switch { 0 => .26 * envelope, 1 => -.25 * envelope, 2 => .27 * shoulder, _ => -.27 * shoulder };
                double factor = 1 + shape * envelope * (.85 + .20 * profile.Variation);
                point.X = (float)(center.X + ((double)point.X - center.X) * factor);
                break;
            }
            case "shaft_profile":
            {
                double q = Math.Clamp(t / .80, 0, 1);
                double sine = Math.Sin(q * Math.PI);
                double envelope = sine * sine;
                point.X = (float)(center.X + ((double)point.X - center.X) * (1 + ShaftWidth[style] * envelope)
                    + box.Size.Y * .020 * profile.Bend * envelope);
                point.Z = (float)(center.Z + ((double)point.Z - center.Z) * (1 + ShaftDepth[style] * envelope));
                break;
            }
            case "storage_profile":
            {
                double sine = Math.Sin(t * Math.PI);
                double envelope = sine * sine;
                double shoulder = style > 1 ? Math.Sin(t * Math.Tau) : 1;
                double variation = .85 + .20 * profile.Variation;
                point.X = (float)(center.X + ((double)point.X - center.X) * (1 + StorageWidth[style] * envelope * shoulder * variation));
                point.Z = (float)(center.Z + ((double)point.Z - center.Z) * (1 + StorageDepth[style] * envelope * variation));
                break;
            }
            case "cloth_profile":
            {
                double u = Math.Clamp(((double)point.X - box.Position.X) / Math.Max(box.Size.X, .0001), 0, 1);
                double v = Math.Clamp(((double)point.Z - box.Position.Z) / Math.Max(box.Size.Z, .0001), 0, 1);
                double edgeFade = Math.Sin(u * Math.PI) * Math.Sin(v * Math.PI);
                point.Y = (float)(point.Y + Math.Min(box.Size.X, box.Size.Z) * (.018 + .020 * style / 3)
                    * edgeFade * edgeFade * (1 + .25 * profile.Variation * Math.Cos(u * Math.Tau)));
                break;
            }
        }
        return point;
    }

    private static Basis Jacobian(Vector3 point, Warp warp)
    {
        var x = Vector3.Right * (float)warp.Step;
        var y = Vector3.Up * (float)warp.Step;
        var z = Vector3.Back * (float)warp.Step;
        float span = (float)(2 * warp.Step);
        return new Basis((Map(point + x, warp) - Map(point - x, warp)) / span,
            (Map(point + y, warp) - Map(point - y, warp)) / span,
            (Map(point + z, warp) - Map(point - z, warp)) / span);
    }

    private static void WarpNodes(Node node, Transform3D transform, Warp warp)
    {
        if (node.GetMeta("preview_only", false).AsBool())
            return;
        if (node is MeshInstance3D { Mesh: { } source } instance)
            WarpMesh(instance, source, transform, warp);

        var children = node.GetChildren();
        foreach (var child in children)
        {
            var childTransform = child is Node3D spatial ? transform * spatial.Transform : transform;
            WarpNodes(child, childTransform, warp);
        }
    }

    private static void WarpMesh(MeshInstance3D instance, Mesh source, Transform3D transform, Warp warp)
    {
        using var mesh = new ArrayMesh();
        var inverse = transform.AffineInverse();
        double volumeFactor = 0;
        int count = 0;
        for (int surface = 0; surface < source.GetSurfaceCount(); surface++)
        {
            using var arrays = source.SurfaceGetArrays(surface);
            using var sourceVertices = arrays[(int)Mesh.ArrayType.Vertex];
            using var sourceNormals = arrays[(int)Mesh.ArrayType.Normal];
            using var sourceTangents = arrays[(int)Mesh.ArrayType.Tangent];
            var vertices = sourceVertices.AsVector3Array();
            var normals = sourceNormals.AsVector3Array();
            var tangents = sourceTangents.AsFloat32Array();
            for (int index = 0; index < vertices.Length; index++)
            {
                var point = transform * vertices[index];
                var mapped = Map(point, warp);
                var jacobian = Jacobian(point, warp);
                var local = inverse.Basis * jacobian * transform.Basis;
                float determinant = jacobian.Determinant();
                vertices[index] = inverse * mapped;
                if (index < normals.Length)
                    normals[index] = (local.Inverse().Transposed() * normals[index]).Normalized();
                int offset = index * 4;
                if (offset + 3 < tangents.Length)
                {
                    var tangent = local * new Vector3(tangents[offset], tangents[offset + 1], tangents[offset + 2]);
                    if (index < normals.Length)
                        tangent -= normals[index] * tangent.Dot(normals[index]);
                    tangent = tangent.Normalized();
                    tangents[offset] = tangent.X;
                    tangents[offset + 1] = tangent.Y;
                    tangents[offset + 2] = tangent.Z;
                }
                volumeFactor += determinant;
                warp.MinimumJacobian = Math.Min(warp.MinimumJacobian, determinant);
                warp.MaximumDisplacement = Math.Max(warp.MaximumDisplacement, point.DistanceTo(mapped));
            }
            using var mappedVertices = Variant.From(vertices);
            arrays[(int)Mesh.ArrayType.Vertex] = mappedVertices;
            if (normals.Length > 0)
            {
                using var mappedNormals = Variant.From(normals);
                arrays[(int)Mesh.ArrayType.Normal] = mappedNormals;
            }
            if (tangents.Length > 0)
            {
                using var mappedTangents = Variant.From(tangents);
                arrays[(int)Mesh.ArrayType.Tangent] = mappedTangents;
            }

            var primitive = source is ArrayMesh array ? array.SurfaceGetPrimitiveType(surface) : Mesh.PrimitiveType.Triangles;
            mesh.AddSurfaceFromArrays(primitive, arrays);
            mesh.SurfaceSetMaterial(surface, source.SurfaceGetMaterial(surface));
            count += vertices.Length;
        }
        instance.Mesh = mesh;
        if (count > 0 && instance.HasMeta("volume_m3"))
            instance.SetMeta("volume_m3", instance.GetMeta("volume_m3").AsDouble() * volumeFactor / count);
        warp.Vertices += count;
        warp.MeshNodes++;
    }

    private static void WarpPositions(Node root, string metadata, string key, Warp warp)
    {
        if (!root.HasMeta(metadata))
            return;
        var value = root.GetMeta(metadata);
        if (value.VariantType != Variant.Type.Array)
            return;
        using var original = value.AsGodotArray();
        using var entries = original.Duplicate(deep: true);
        foreach (var entry in entries)
        {
            if (entry.VariantType != Variant.Type.Dictionary)
                continue;
            using var record = entry.AsGodotDictionary();
            if (!record.TryGetValue(key, out var position) || position.VariantType != Variant.Type.Array)
                continue;
            using var point = position.AsGodotArray();
            if (point.Count != 3)
                continue;
            var mapped = Map(new Vector3(point[0].AsSingle(), point[1].AsSingle(), point[2].AsSingle()), warp);
            using var coordinates = new Array { mapped.X, mapped.Y, mapped.Z };
            record[key] = coordinates;
        }
        root.SetMeta(metadata, entries);
    }
}
