using System.Collections.Generic;
using Godot;
using Godot.Collections;

namespace PredatorIsle.ItemStudio;

/// <summary>Creates root-local concave collision for static Item Studio exports.</summary>
public partial class ItemStaticCollision : RefCounted
{
    public Vector3[] GetFaces(Node3D root)
    {
        var faces = new List<Vector3>();
        Collect(root, Transform3D.Identity, faces);
        return faces.ToArray();
    }

    public Dictionary Attach(Node3D root)
    {
        var faces = GetFaces(root);
        if (faces.Length == 0)
            return new Dictionary { ["generated"] = false, ["reason"] = "No visual triangles" };

        using var shape = new ConcavePolygonShape3D { BackfaceCollision = true };
        shape.SetFaces(faces);
        var body = new StaticBody3D { Name = "StaticBuildingCollision" };
        var collider = new CollisionShape3D { Name = "VisualTriangleCollision", Shape = shape };
        root.AddChild(body);
        body.Owner = root;
        body.AddChild(collider);
        collider.Owner = root;

        return new Dictionary
        {
            ["generated"] = true,
            ["strategy"] = "concave_static_visual_triangles",
            ["triangles"] = faces.Length / 3,
            ["layer"] = body.CollisionLayer,
            ["mask"] = body.CollisionMask,
            ["backface_collision"] = shape.BackfaceCollision,
            ["note"] = "Static collision for exported building geometry. Configure layers and character traversal in the game."
        };
    }

    private static void Collect(Node node, Transform3D transform, List<Vector3> faces)
    {
        if (node.GetMeta("preview_only", false).AsBool() || node.GetMeta("moving", false).AsBool())
            return;

        if (node is MeshInstance3D { Mesh: { } mesh })
        {
            for (int surface = 0; surface < mesh.GetSurfaceCount(); surface++)
            {
                if (mesh is ArrayMesh arrayMesh && arrayMesh.SurfaceGetPrimitiveType(surface) != Mesh.PrimitiveType.Triangles)
                    continue;

                using var arrays = mesh.SurfaceGetArrays(surface);
                var vertices = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                var indices = arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
                bool indexed = indices.Length > 0;
                int count = indexed ? indices.Length : vertices.Length;
                int complete = count - count % 3;
                for (int i = 0; i < complete; i++)
                    faces.Add(transform * vertices[indexed ? indices[i] : i]);
            }
        }

        foreach (var child in node.GetChildren())
        {
            var childTransform = child is Node3D spatial ? transform * spatial.Transform : transform;
            Collect(child, childTransform, faces);
        }
    }
}
