using System;
using System.Globalization;
using Godot;
using VariantArray = Godot.Collections.Array;
using VariantDictionary = Godot.Collections.Dictionary;

namespace PredatorIsle.ItemStudio;

/// <summary>Measures intended item contacts against transformed visual triangles.</summary>
public partial class ItemContactValidator : RefCounted
{
    public VariantDictionary Validate(Node3D root)
    {
        using var contacts = root.GetMeta("intended_contacts", new VariantArray()).AsGodotArray();
        using var failures = new VariantArray();
        using var records = new VariantArray();
        foreach (Variant entry in contacts)
        {
            if (entry.VariantType != Variant.Type.Dictionary)
            {
                failures.Add("contact: invalid record");
                continue;
            }

            using var contact = entry.AsGodotDictionary();
            string id = contact.TryGetValue("id", out var name) ? name.AsString() : "contact";
            string pathText = contact.TryGetValue("target_path", out var pathValue) ? pathValue.AsString() : "";
            using var path = new NodePath(pathText);
            if (root.GetNodeOrNull(path) is not MeshInstance3D { Mesh: { } mesh } target)
            {
                failures.Add(id + ": target mesh missing");
                continue;
            }

            if (!contact.TryGetValue("point", out var endpoint) || endpoint.VariantType != Variant.Type.Array)
            {
                failures.Add(id + ": endpoint missing");
                continue;
            }

            using var coordinates = endpoint.AsGodotArray();
            if (coordinates.Count != 3)
            {
                failures.Add(id + ": endpoint missing");
                continue;
            }

            var point = new Vector3(coordinates[0].AsSingle(), coordinates[1].AsSingle(), coordinates[2].AsSingle());
            double limit = contact.TryGetValue("max_gap_m", out var tolerance) ? tolerance.AsDouble() : 0.003;
            if (!point.IsFinite() || !double.IsFinite(limit) || limit < 0 || limit > 0.05)
            {
                failures.Add(id + ": invalid contact tolerance");
                continue;
            }

            Transform3D transform = target.Transform;
            for (Node? parent = target.GetParent(); parent != root && parent is Node3D spatial; parent = parent.GetParent())
                transform = spatial.Transform * transform;

            double gap = GapToMesh(point, mesh, transform);
            records.Add(new VariantDictionary { ["id"] = id, ["gap_m"] = gap, ["allowed_gap_m"] = limit });
            if (gap > limit)
                failures.Add(id + ": endpoint exceeds contact gap " + (double.IsPositiveInfinity(gap) ? "inf" : gap.ToString(CultureInfo.InvariantCulture)));
        }

        return new VariantDictionary
        {
            ["passed"] = failures.Count == 0,
            ["checked"] = records.Count,
            ["failures"] = failures,
            ["contacts"] = records
        };
    }

    private double GapToMesh(Vector3 point, Mesh mesh, Transform3D transform)
    {
        double gap = double.PositiveInfinity;
        for (int surface = 0; surface < mesh.GetSurfaceCount(); surface++)
        {
            using var arrays = mesh.SurfaceGetArrays(surface);
            if (arrays.Count != (int)Mesh.ArrayType.Max)
                continue;

            using var vertexData = arrays[(int)Mesh.ArrayType.Vertex];
            using var indexData = arrays[(int)Mesh.ArrayType.Index];
            Vector3[] vertices = vertexData.AsVector3Array();
            int[] indices = indexData.VariantType == Variant.Type.Nil ? [] : indexData.AsInt32Array();
            int count = indices.Length == 0 ? vertices.Length : indices.Length;
            for (int i = 0; i + 2 < count; i += 3)
                gap = Math.Min(gap, TriangleDistance(point, Vertex(i), Vertex(i + 1), Vertex(i + 2)));

            Vector3 Vertex(int index) => transform * vertices[indices.Length == 0 ? index : indices[index]];
        }

        return gap;
    }

    public double TriangleDistance(Vector3 point, Vector3 a, Vector3 b, Vector3 c)
    {
        Vector3 normal = (b - a).Cross(c - a);
        if (normal.LengthSquared() > 1e-20)
        {
            normal = normal.Normalized();
            float height = (point - a).Dot(normal);
            Vector3 projected = point - normal * height;
            float x = (b - a).Cross(projected - a).Dot(normal);
            float y = (c - b).Cross(projected - b).Dot(normal);
            float z = (a - c).Cross(projected - c).Dot(normal);
            if (x >= -1e-10 && y >= -1e-10 && z >= -1e-10)
                return Math.Abs(height);
        }

        return Math.Min(point.DistanceTo(Geometry3D.GetClosestPointToSegment(point, a, b)),
            Math.Min(point.DistanceTo(Geometry3D.GetClosestPointToSegment(point, b, c)),
                point.DistanceTo(Geometry3D.GetClosestPointToSegment(point, c, a))));
    }
}
