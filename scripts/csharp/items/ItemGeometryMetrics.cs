using Godot;

namespace PredatorIsle.ItemStudio;

/// <summary>Measures the generated item bounds used by gameplay statistics.</summary>
public partial class ItemGeometryMetrics : RefCounted
{
    public Aabb BoundsOf(Node3D root) => MeasureBounds(root, Transform3D.Identity) ?? new Aabb();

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
