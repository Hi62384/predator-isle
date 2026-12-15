using Godot;
using System;
using PredatorIsle.Caves;
using A = Godot.Collections.Array;
using D = Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;
internal static class CaveTransactionChecks
{
    internal static void Run(Node owner, Action<bool, string> require)
    {
        foreach (bool collision in new[] { false, true }) foreach (bool stale in new[] { false, true })
        {
            using var old = GD.Load<GDScript>("res://scripts/caves/surface_transaction.gd").New().AsGodotObject(); using var current = new CaveSurfaceTransaction();
            var originals = new[] { Parent(owner), Parent(owner) }; var replacements = new[] { Patch(owner), Patch(owner) };
            var columns = new D { [Vector2I.Zero] = true }; old.Set("collision_enabled", collision); current.collision_enabled = collision;
            require(old.Call("prepare", new A { originals[0] }, new A { replacements[0] }, columns, Vector2.Zero).AsBool() == current.prepare(new A { originals[1] }, new A { replacements[1] }, columns, Vector2.Zero), "Surface transaction preparation differs");
            require(current.prepared && originals[1].GetSurfaceOverrideMaterial(0) == null && !replacements[1].Visible, "Preparation altered visible terrain");
            require(old.Call("ready_to_commit").AsBool() == current.ready_to_commit(), "Surface cut readiness differs");
            if (stale) { originals[0].Position += Vector3.Right; originals[1].Position += Vector3.Right; }
            bool expected = old.Call("commit").AsBool(), actual = current.commit(); require(expected == actual && actual == !stale, "Stale surface cut committed");
            require(replacements[0].Visible == replacements[1].Visible && replacements[0].GetNode<StaticBody3D>("CaveCollision").CollisionLayer == replacements[1].GetNode<StaticBody3D>("CaveCollision").CollisionLayer, "Replacement visibility/physics differs");
            require(old.Call("materials").AsGodotArray().Count == current.materials().Count, "Committed cut material list differs");
            old.Call("reset"); current.reset();
            require(originals[1].GetSurfaceOverrideMaterial(0) == null && !replacements[1].Visible && replacements[1].GetNode<StaticBody3D>("CaveCollision").CollisionLayer == 0, "Reset failed to restore original surface");
            var restored = originals[1].GetNode<CollisionShape3D>("NearTerrainCollision/Heightfield");
            require(restored.Shape is BoxShape3D && restored.Position == new Vector3(32, 0, 32), "Reset failed to restore original ground shape and transform");
            foreach (var node in originals) node.Free(); foreach (var node in replacements) node.Free();
        }
        foreach (bool legacy in new[] { true, false })
        {
            using GodotObject first = legacy ? GD.Load<GDScript>("res://scripts/caves/surface_transaction.gd").New().AsGodotObject() : new CaveSurfaceTransaction();
            using GodotObject second = legacy ? GD.Load<GDScript>("res://scripts/caves/surface_transaction.gd").New().AsGodotObject() : new CaveSurfaceTransaction();
            var parent = Parent(owner); var initial = Patch(owner); var replacement = Patch(owner); var columns = new D { [Vector2I.Zero] = true };
            require(first.Call("prepare", new A { parent }, new A { initial }, columns, Vector2.Zero).AsBool() && first.Call("commit").AsBool(), "Initial cut did not commit");
            require(second.Call("prepare", new A { parent }, new A { replacement }, columns, Vector2.Zero, first).AsBool() && second.Call("commit").AsBool(), "Replacement cut did not supersede old cut");
            require(!initial.Visible && initial.GetNode<StaticBody3D>("CaveCollision").CollisionLayer == 0 && replacement.Visible && !first.Get("committed").AsBool(), "Superseded cave patch remained active");
            second.Call("reset");
            require(parent.GetSurfaceOverrideMaterial(0) == null && parent.GetNode<CollisionShape3D>("NearTerrainCollision/Heightfield").Shape is BoxShape3D, "Replacement reset restored a previous mask instead of original terrain");
            parent.Free(); initial.Free(); replacement.Free();
        }
        CheckRetainedPublication(owner, require);
    }

    private static void CheckRetainedPublication(Node owner, Action<bool, string> require)
    {
        using var first = new CaveSurfaceTransaction();
        using var second = new CaveSurfaceTransaction();
        var parent = Parent(owner);
        var removed = Parent(owner);
        var patch = Patch(owner);
        var columns = new D { [Vector2I.Zero] = true };
        var heightfield = parent.GetNode<CollisionShape3D>("NearTerrainCollision/Heightfield");
        var oldShape = heightfield.Shape;
        var oldTransform = heightfield.Transform;
        try
        {
            require(first.prepare(new A { parent, removed }, new A { patch }, columns, Vector2.Zero)
                && first.commit(), "Retained cut fixture failed to publish");
            using(var absent=first.baseline(patch))
                require(absent.Count==0,"Unrelated streamed node acquired a cave baseline");
            int writes=first.StateWrites;
            for(int i=0;i<20;i++){first.apply_node(patch);first.release_node(patch);}
            require(first.StateWrites==writes&&patch.Visible,"Unrelated streaming changed cave state");
            var cutShape = heightfield.Shape;
            var cutTransform = heightfield.Transform;
            var cutMaterial = parent.GetSurfaceOverrideMaterial(0);
            require(first.StateWrites > 0 && cutMaterial != null && cutShape != oldShape, "Fixture did not cut the parent");
            require(second.prepare(new A { parent }, new A { patch }, columns, Vector2.Zero, first)
                && second.mask_texture == first.mask_texture, "Retained parent failed to reuse its mask");
            require(second.commit() && second.StateWrites == 0, "Retained publication made redundant server writes");
            require(!first.committed && second.committed && patch.Visible &&
                parent.GetSurfaceOverrideMaterial(0) == cutMaterial && heightfield.Shape == cutShape &&
                heightfield.Transform == cutTransform, "Retained publication altered the cave surface");
            require(removed.GetSurfaceOverrideMaterial(0) == null &&
                removed.GetNode<CollisionShape3D>("NearTerrainCollision/Heightfield").Shape is BoxShape3D,
                "Parent leaving the transaction was not restored");
            using var active=new D{[Vector3I.Zero]=parent};
            for (int i=0; i<20; i++) second.ApplyActiveParents(active);
            require(second.StateWrites == 0, "Unchanged parent was republished");
            // A retired record must never write state onto a no-longer-active
            // node, even if its mesh and transform are otherwise unchanged.
            active[Vector3I.Zero]=removed;
            parent.SetSurfaceOverrideMaterial(0,null);
            second.ApplyActiveParents(active);
            require(parent.GetSurfaceOverrideMaterial(0)==null&&second.StateWrites==0,
                "Targeted publication reapplied a retired parent");
            active[Vector3I.Zero]=parent;
            second.ApplyActiveParents(active);
            require(parent.GetSurfaceOverrideMaterial(0)==cutMaterial,"Targeted publication failed to restore live parent");
            parent.SetSurfaceOverrideMaterial(0, null);
            heightfield.Shape = oldShape;
            heightfield.Transform = oldTransform;
            // An unrelated active owner and recycled tile cannot receive the
            // old cut; the actual recorded parent still repairs its state.
            active[Vector3I.Zero]=removed;
            int before=second.StateWrites;
            second.ApplyActiveParents(active);
            require(second.StateWrites==before&&removed.GetSurfaceOverrideMaterial(0)==null,
                "Bound-parent publication modified a replaced owner.");
            active[Vector3I.Zero]=parent;
            second.ApplyActiveParents(active);
            require(second.StateWrites > before && parent.GetSurfaceOverrideMaterial(0) == cutMaterial &&
                heightfield.Shape == cutShape && heightfield.Transform == cutTransform,
                "Retained publication did not repair externally changed state");
            second.reset();
            require(parent.GetSurfaceOverrideMaterial(0) == null && heightfield.Shape == oldShape &&
                heightfield.Transform == oldTransform && !patch.Visible &&
                patch.GetNode<StaticBody3D>("CaveCollision").CollisionLayer == 0,
                "Reset after retained publication did not restore the original cut");
        }
        finally { parent.Free(); removed.Free(); patch.Free(); }
    }

    private static A Arrays()
    {
        var arrays = new A(); arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = new[] { Vector3.Zero, new Vector3(64, 0, 0), new Vector3(0, 0, 64), new Vector3(64, 0, 64) };
        arrays[(int)Mesh.ArrayType.Index] = new[] { 0, 1, 2, 1, 3, 2 }; return arrays;
    }
    private static MeshInstance3D Parent(Node owner)
    {
        var arrays = Arrays(); var mesh = new ArrayMesh(); mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        mesh.SurfaceSetMaterial(0, new ShaderMaterial { Shader = new Shader { Code = "shader_type spatial;\nvarying vec3 forest_local_position;\nvoid vertex() {forest_local_position=VERTEX;}\nvoid fragment() {ALBEDO=vec3(.5);}" } });
        mesh.SetMeta("terrain_cpu_arrays", arrays); var node = new MeshInstance3D { Mesh = mesh }; node.SetMeta("resolution", 1); node.SetMeta("tile", Vector3I.Zero);
        var body = new StaticBody3D { Name = "NearTerrainCollision" }; body.AddChild(new CollisionShape3D { Name = "Heightfield", Shape = new BoxShape3D(), Position = new Vector3(32, 0, 32) }); node.AddChild(body); owner.AddChild(node); return node;
    }
    private static MeshInstance3D Patch(Node owner)
    {
        var mesh = new ArrayMesh(); mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, Arrays()); var node = new MeshInstance3D { Mesh = mesh, Visible = false };
        node.AddChild(new StaticBody3D { Name = "CaveCollision", CollisionLayer = 0, CollisionMask = 0 }); owner.AddChild(node); return node;
    }
}
