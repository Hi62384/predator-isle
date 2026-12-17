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

    public Godot.Collections.Dictionary MeasureMeshVolume(Mesh mesh)
    {
        double signedVolume = 0;
        double area = 0;
        Vector3 centroidSum = Vector3.Zero;
        for (int surface = 0; surface < mesh.GetSurfaceCount(); surface++)
        {
            using var arrays = mesh.SurfaceGetArrays(surface);
            using var vertexValue = arrays[(int)Mesh.ArrayType.Vertex];
            using var indexValue = arrays[(int)Mesh.ArrayType.Index];
            Vector3[] vertices = vertexValue.AsVector3Array();
            int[] indices = indexValue.VariantType == Variant.Type.Nil ? [] : indexValue.AsInt32Array();
            int count = indices.Length > 0 ? indices.Length : vertices.Length;
            for (int i = 0; i + 2 < count; i += 3)
            {
                Vector3 a = vertices[indices.Length > 0 ? indices[i] : i];
                Vector3 b = vertices[indices.Length > 0 ? indices[i + 1] : i + 1];
                Vector3 c = vertices[indices.Length > 0 ? indices[i + 2] : i + 2];
                double tetraVolume = a.Dot(b.Cross(c)) / 6.0;
                signedVolume += tetraVolume;
                centroidSum += (a + b + c) * (float)(0.25 * tetraVolume);
                area += (b - a).Cross(c - a).Length() * 0.5;
            }
        }

        double volume = System.Math.Abs(signedVolume);
        bool shell = volume < area * 0.0002;
        Vector3 centroid = mesh.GetAabb().GetCenter();
        if (shell)
            volume = area * 0.001;
        else if (System.Math.Abs(signedVolume) > 1e-12)
            centroid = centroidSum / (float)signedVolume;

        return new Godot.Collections.Dictionary
        {
            ["volume"] = volume,
            ["centroid"] = centroid,
            ["shell"] = shell
        };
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
