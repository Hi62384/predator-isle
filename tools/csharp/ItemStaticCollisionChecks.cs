using System;
using System.Linq;
using Godot;
using PredatorIsle.ItemStudio;

namespace PredatorIsle.Checks;

public partial class ItemStaticCollisionChecks : Node
{
    public override async void _Ready()
    {
        try
        {
            CheckExport();
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            GD.Print("Item Studio static collision checks passed.");
            GetTree().Quit();
        }
        catch (Exception error)
        {
            GD.PushError(error.ToString());
            GetTree().Quit(1);
        }
    }

    private static void CheckExport()
    {
        using var builder = new ItemStaticCollision();
        var root = new Node3D { Position = new Vector3(10, 20, 30) };
        try
        {
            using var empty = builder.Attach(root);
            Require(!empty["generated"].AsBool() && root.GetChildCount() == 0,
                "An empty export should not acquire a collider.");

            var pivot = new Node3D { Position = new Vector3(2, 3, 4), RotationDegrees = new Vector3(0, 35, 0) };
            root.AddChild(pivot);
            var triangle = new[] { Vector3.Zero, Vector3.Up, Vector3.Right };
            using var indexed = Triangle(triangle, true);
            using var unindexed = Triangle(triangle, false);
            var first = new MeshInstance3D { Mesh = indexed, Scale = new Vector3(2, 1, 1) };
            var second = new MeshInstance3D { Mesh = unindexed, Position = Vector3.Back };
            pivot.AddChild(first);
            pivot.AddChild(second);

            foreach (string flag in new[] { "preview_only", "moving" })
            {
                var excluded = new Node3D();
                excluded.SetMeta(flag, true);
                pivot.AddChild(excluded);
                excluded.AddChild(new MeshInstance3D { Mesh = indexed });
            }

            var expected = new[] { triangle[2], triangle[1], triangle[0] }
                .Select(point => pivot.Transform * (first.Transform * point))
                .Concat(triangle.Select(point => pivot.Transform * (second.Transform * point)))
                .ToArray();
            using var metadata = builder.Attach(root);
            Require(metadata["generated"].AsBool() && metadata["triangles"].AsInt32() == 2,
                "Export metadata should count both static surfaces.");

            using var packed = new PackedScene();
            Require(packed.Pack(root) == Error.Ok, "Could not pack the collision export.");
            var loaded = packed.Instantiate<Node3D>();
            try
            {
                var node = loaded.GetNode<CollisionShape3D>("StaticBuildingCollision/VisualTriangleCollision");
                using var shape = (ConcavePolygonShape3D)node.Shape;
                var actual = shape.GetFaces();
                Require(shape.BackfaceCollision && actual.Length == expected.Length &&
                    actual.Zip(expected).All(pair => pair.First.IsEqualApprox(pair.Second)),
                    "The packed collider should retain transformed root-local triangles and their winding.");
            }
            finally { loaded.Free(); }
        }
        finally { root.Free(); }
    }

    private static ArrayMesh Triangle(Vector3[] vertices, bool indexed)
    {
        using var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = vertices;
        if (indexed)
            arrays[(int)Mesh.ArrayType.Index] = new[] { 2, 1, 0 };
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
