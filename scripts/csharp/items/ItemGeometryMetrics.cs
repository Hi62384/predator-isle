using Godot;

namespace PredatorIsle.ItemStudio;

/// <summary>Measures the generated item bounds used by gameplay statistics.</summary>
public partial class ItemGeometryMetrics : RefCounted
{
    public Aabb BoundsOf(Node3D root) => MeasureBounds(root, Transform3D.Identity) ?? new Aabb();

    public int TriangleCount(Node node)
    {
        if (node.GetMeta("preview_only", false).AsBool())
            return 0;

        int count = 0;
        if (node is MeshInstance3D { Mesh: { } mesh })
        {
            for (int surface = 0; surface < mesh.GetSurfaceCount(); surface++)
            {
                using var arrays = mesh.SurfaceGetArrays(surface);
                if (arrays.Count != (int)Mesh.ArrayType.Max)
                    continue;

                using var indices = arrays[(int)Mesh.ArrayType.Index];
                int indexCount = indices.VariantType == Variant.Type.Nil ? 0 : indices.AsInt32Array().Length;
                using var vertices = arrays[(int)Mesh.ArrayType.Vertex];
                count += (indexCount > 0 ? indexCount : vertices.AsVector3Array().Length) / 3;
            }
        }

        int children = node.GetChildCount();
        for (int index = 0; index < children; index++)
            count += TriangleCount(node.GetChild(index));

        return count;
    }

    private static Aabb? MeasureBounds(Node node, Transform3D transform)
    {
        if (node.GetMeta("preview_only", false).AsBool())
            return null;
        if (node is Node3D spatial)
            transform *= spatial.Transform;

        Aabb? bounds = null;
        if (node is MeshInstance3D instance)
        {
            // Keep the mesh reference native. Wrapping every imported mesh in managed
            // code would keep its buffers alive until managed collection.
            using var mesh = instance.Get(MeshInstance3D.PropertyName.Mesh);
            if (mesh.AsBool())
                bounds = transform * instance.GetAabb();
        }
        int children = node.GetChildCount();
        for (int index = 0; index < children; index++)
        {
            if (MeasureBounds(node.GetChild(index), transform) is { } childBounds)
                bounds = bounds is { } current ? current.Merge(childBounds) : childBounds;
        }
        return bounds;
    }
}
