using Godot;

public partial class ItemGenerationMetrics : RefCounted
{
    private static readonly StringName PreviewOnly = new("preview_only");

    public Aabb ModelBounds(Node3D root) => CollectBounds(root, Transform3D.Identity) ?? new Aabb();

    public ArrayMesh BuildSurface(Godot.Collections.Array vertices, Godot.Collections.Array uvs, bool smooth)
    {
        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);
        surface.SetSmoothGroup(smooth ? 0u : uint.MaxValue);
        for (int index = 0; index < vertices.Count; index++)
        {
            surface.SetUV(uvs[index].AsVector2());
            surface.AddVertex(vertices[index].AsVector3());
        }

        surface.GenerateNormals();
        surface.GenerateTangents();
        surface.Index();
        return surface.Commit();
    }

    public int TriangleCount(Node node)
    {
        if (IsPreview(node))
            return 0;

        int count = 0;
        if (node is MeshInstance3D { Mesh: { } mesh })
        {
            for (int surface = 0; surface < mesh.GetSurfaceCount(); surface++)
            {
                var arrays = mesh.SurfaceGetArrays(surface);
                if (arrays.Count != (int)Mesh.ArrayType.Max)
                    continue;

                var indices = arrays[(int)Mesh.ArrayType.Index];
                int indexCount = indices.VariantType == Variant.Type.Nil ? 0 : indices.AsInt32Array().Length;
                count += (indexCount > 0 ? indexCount : arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array().Length) / 3;
            }
        }

        foreach (Node child in node.GetChildren())
            count += TriangleCount(child);

        return count;
    }

    public bool IsFiniteConfiguration(Variant value, int depth)
    {
        if (depth > 12)
            return false;

        switch (value.VariantType)
        {
            case Variant.Type.Nil:
            case Variant.Type.Int:
            case Variant.Type.Bool:
            case Variant.Type.String:
                return true;
            case Variant.Type.Float:
                return double.IsFinite(value.AsDouble());
            case Variant.Type.Dictionary:
                var dictionary = value.AsGodotDictionary();
                if (dictionary.Count > 256)
                    return false;

                foreach (var entry in dictionary)
                {
                    if (entry.Key.VariantType is not (Variant.Type.String or Variant.Type.StringName) ||
                        !IsFiniteConfiguration(entry.Value, depth + 1))
                        return false;
                }

                return true;
            case Variant.Type.Array:
                var array = value.AsGodotArray();
                if (array.Count > 256)
                    return false;

                foreach (Variant member in array)
                {
                    if (!IsFiniteConfiguration(member, depth + 1))
                        return false;
                }

                return true;
            default:
                return false;
        }
    }

    private static Aabb? CollectBounds(Node node, Transform3D transform)
    {
        if (IsPreview(node))
            return null;

        if (node is Node3D spatial)
            transform *= spatial.Transform;

        Aabb? bounds = node is MeshInstance3D { Mesh: { } mesh }
            ? transform * mesh.GetAabb()
            : null;

        foreach (Node child in node.GetChildren())
        {
            if (CollectBounds(child, transform) is { } childBounds)
                bounds = bounds?.Merge(childBounds) ?? childBounds;
        }

        return bounds;
    }

    private static bool IsPreview(Node node) => node.GetMeta(PreviewOnly, false).AsBool();
}
