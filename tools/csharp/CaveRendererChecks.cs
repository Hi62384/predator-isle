using Godot;
using System;
using System.Linq;
using PredatorIsle.Caves;
using A = Godot.Collections.Array;
using D = Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;
internal static class CaveRendererChecks
{
    internal static void Run(Node owner, Action<bool, string> require)
    {
        var old = GD.Load<GDScript>("res://scripts/caves/surface_renderer.gd"); using var current = new CaveSurfaceRenderer();
        var arrays = new A(); arrays.Resize((int)Mesh.ArrayType.Max); var vertices = new Vector3[33 * 33]; var indices = new int[32 * 32 * 6];
        for (int z = 0; z < 33; z++) for (int x = 0; x < 33; x++) vertices[x + z * 33] = new Vector3(x * 2, 0, z * 2);
        for (int z = 0, cursor = 0; z < 32; z++) for (int x = 0; x < 32; x++) { int a = x + z * 33; foreach (int index in new[] { a, a + 1, a + 33, a + 1, a + 34, a + 33 }) indices[cursor++] = index; }
        arrays[(int)Mesh.ArrayType.Vertex] = vertices; arrays[(int)Mesh.ArrayType.Index] = indices;
        using var mesh = new ArrayMesh(); mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays); mesh.SetMeta("terrain_cpu_arrays", arrays);
        using var material = new ShaderMaterial { Shader = new Shader { Code = "shader_type spatial; uniform bool extension_payload_enabled=false; void fragment(){ALBEDO=vec3(.5);}" } }; mesh.SurfaceSetMaterial(0, material);
        material.SetShaderParameter("extension_payload_enabled", false);
        material.SetMeta("biome_registry", GD.Load<Resource>("res://config/caves/cave_biome_regions.tres"));
        var parent = new MeshInstance3D { Mesh = mesh }; parent.SetMeta("tile", Vector3I.Zero); parent.SetMeta("resolution", 32); owner.AddChild(parent);
        MeshInstance3D? coarse=null,expectedNode=null,actualNode=null;
        try
        {
        var nodes = new A { parent }; var columns = new D { [Vector2I.Zero] = true };
        // Compare batched overlap against the independent legacy AABB path,
        // including negative cells and the exact touching-but-not-overlapping edge.
        foreach(int x in new[]{-2,-1,0,1,2}) foreach(int z in new[]{-2,-1,0,1,2})
        {
            var cells=new D{[new Vector2I(x,z)]=true};
            require(old.Call("touches",parent,cells).AsBool()==current.Touches(parent,CaveSurfaceRenderer.ColumnBounds(cells)),
                "Batched cave column overlap differs");
        }
        foreach (int resolution in new[] { 0, 1, 32 })
        {
            parent.SetMeta("resolution", resolution); var expected = old.Call("capture", nodes, columns); var actual = current.capture(nodes, columns);
            require(expected.AsGodotDictionary()["valid"].AsBool()==actual["valid"].AsBool(), "Surface snapshot admission differs");
            if (resolution<32)
                require(!actual["valid"].AsBool() && (actual["reason"].AsString().StartsWith("No parent coverage",StringComparison.Ordinal)||
                    resolution==0&&actual["reason"].AsString().StartsWith("Portal has invalid terrain parent",StringComparison.Ordinal)),"Insufficiently resolved parent was not rejected");
            else require(GD.VarToBytes(expected).SequenceEqual(GD.VarToBytes(actual)), "Accepted surface snapshot capture differs");
            if (actual["valid"].AsBool())
            {
                require(old.Call("matches", actual, nodes, columns).AsBool() == current.matches(actual, nodes, columns), "Surface snapshot match differs");
                parent.Position = Vector3.Right; require(!current.matches(actual, nodes, columns), "Moved parent retained stale snapshot"); parent.Position = Vector3.Zero;
            }
        }
        // A coarse ring patch may overlap the opening while a canonical fine
        // patch fully owns it. That fallback must not block the local portal.
        parent.SetMeta("resolution",32);
        using var coarseMesh=new ArrayMesh();coarseMesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,arrays);
        coarseMesh.SetMeta("terrain_canonical_surface",true);
        coarseMesh.SetMeta("terrain_render_bounds",new Aabb(Vector3.Zero,new Vector3(800,1,800)));
        coarseMesh.SurfaceSetMaterial(0,material);
        coarse=new MeshInstance3D{Mesh=coarseMesh};coarse.SetMeta("tile",new Vector3I(17,15,2));coarse.SetMeta("resolution",30);owner.AddChild(coarse);
        var overlap=current.capture(new A{parent,coarse},columns);
        require(overlap["valid"].AsBool(),"Coarse overlapping fallback blocked a fine-covered cave entrance");
        require(overlap["records"].AsGodotArray().Count==1,"Portal retained a superseded coarse terrain parent");
        require(current.matches(overlap,new A{parent,coarse},columns),"Superseded coarse fallback invalidated its own fine-covered snapshot");
        coarse.SetMeta("resolution",100);
        require(!current.matches(overlap,new A{parent,coarse},columns),"New eligible parent failed to invalidate a stale surface snapshot");
        coarse.Free();coarse=null;
        parent.SetMeta("terrain_owned_regions",new A{new Rect2(Vector2.Zero,new Vector2(32,64))});
        require(!current.capture(nodes,columns)["valid"].AsBool(),"A parent's unowned half was counted as fine portal coverage");
        parent.SetMeta("terrain_owned_regions",new A{new Rect2(Vector2.Zero,new Vector2(32,64)),new Rect2(new Vector2(32,0),new Vector2(32,64))});
        var ownedSnapshot=current.capture(nodes,columns);
        require(ownedSnapshot["valid"].AsBool(),"Adjacent owned regions failed to cover the portal footprint");
        require(current.matches(ownedSnapshot,nodes,columns),"Unchanged owned-region snapshot did not match");
        var initialSnapshot=new D{["sources"]=new D{[Vector3I.Zero.ToString()]=CaveSurfaceRenderer.ParentSource(parent)}};
        require(current.matches(initialSnapshot,nodes,columns),"Initial entrance parent snapshot rejected unchanged ownership");
        parent.GetMeta("terrain_owned_regions").AsGodotArray().RemoveAt(1);
        require(!current.matches(ownedSnapshot,nodes,columns),"In-place ownership change retained a stale portal snapshot");
        require(!current.matches(initialSnapshot,nodes,columns),"Initial entrance snapshot missed an ownership change");
        parent.RemoveMeta("terrain_owned_regions");
        var surface = new A(); surface.Resize((int)Mesh.ArrayType.Max); var faces = new[] { Vector3.Zero, Vector3.Right, Vector3.Back }; surface[(int)Mesh.ArrayType.Vertex] = faces;
        var data = new D { ["valid"] = true, ["key"] = new Vector3I(1, -1, 2), ["groups"] = new D { ["__interior__"] = new D { ["arrays"] = surface } }, ["collision_faces"] = faces };
        expectedNode = old.Call("node", data, new D(), material, 0).AsGodotDictionary()["node"].As<MeshInstance3D>();
        actualNode = current.node(data, new D(), material, 0)["node"].As<MeshInstance3D>();
        require(expectedNode.Position == actualNode.Position && expectedNode.Visible == actualNode.Visible && expectedNode.CastShadow == actualNode.CastShadow, "Replacement node state differs");
        require(GD.VarToBytes(((ArrayMesh)expectedNode.Mesh).SurfaceGetArrays(0)).SequenceEqual(GD.VarToBytes(((ArrayMesh)actualNode.Mesh).SurfaceGetArrays(0))), "Uploaded replacement mesh differs");
        var expectedBody = expectedNode.GetNode<StaticBody3D>("CaveCollision"); var actualBody = actualNode.GetNode<StaticBody3D>("CaveCollision");
        require(expectedBody.CollisionLayer == actualBody.CollisionLayer && actualBody.CollisionLayer == 0 && ((ConcavePolygonShape3D)expectedBody.GetChild<CollisionShape3D>(0).Shape).Data.SequenceEqual(((ConcavePolygonShape3D)actualBody.GetChild<CollisionShape3D>(0).Shape).Data), "Hidden replacement collision differs");
        // The native publisher adds partitioned upload buffers. The old
        // synchronous renderer never knew those fields; compare its original
        // contract independently and require both new buffers to be released.
        require(data["surface_parts"].AsGodotArray().Count>0&&data["collision_parts"].AsGodotArray().Count>0,
            "Native upload fixture failed to exercise partitioned buffers");
        data["water"]=new D{["probe"]=1};data["frontiers"]=new D{[1]=surface};
        data["features"]=new A{new D{["probe"]=1}};data["biome_ids"]=new A{"fixture"};
        byte[] originalData=GD.VarToBytes(data);
        using var released = data.Duplicate(); using var referenceReleased = data.Duplicate();
        referenceReleased.Remove("surface_parts");referenceReleased.Remove("collision_parts");
        current.release_uploaded_data(released); old.Call("release_uploaded_data", referenceReleased);
        require(!released.ContainsKey("surface_parts")&&!released.ContainsKey("collision_parts"),
            "Partitioned upload buffers retained");
        require(GD.VarToBytes(released).SequenceEqual(GD.VarToBytes(referenceReleased)), "Uploaded surface buffers retained");
        require(released.Count==2&&released["key"].AsVector3I()==data["key"].AsVector3I()&&released["valid"].AsBool(),
            "Publication lost retained transaction identity");
        require(originalData.SequenceEqual(GD.VarToBytes(data)),"Releasing a copy mutated the immutable original payload");
        }
        finally
        {
            // The detached replacement nodes are not scene-owned. Release
            // them even when an earlier assertion fails, so the runner can
            // distinguish actual production leaks from failed fixture cleanup.
            foreach(var node in new[]{expectedNode,actualNode,coarse,parent})
                if(node is not null&&GodotObject.IsInstanceValid(node))node.Free();
            current.ReleaseCachedReferences();
        }
        CheckTemporaryFrontier(owner, require);
    }

    private static void CheckTemporaryFrontier(Node owner, Action<bool, string> require)
    {
        using var frontiers = new CaveStreamFrontiers();
        var parent = new MeshInstance3D();
        var neighbour = new MeshInstance3D();
        owner.AddChild(parent); owner.AddChild(neighbour);
        try
        {
            var arrays = new A(); arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = new[] { Vector3.Zero, Vector3.Up, Vector3.Back };
            frontiers.attach(parent, new D { [1] = arrays }, new StandardMaterial3D(), true);
            var guard = parent.GetNode<Node3D>("CaveFrontiers").GetChild<MeshInstance3D>(0);
            var collision = guard.GetNode<StaticBody3D>("FrontierCollision");
            var cells = new D { [Vector3I.Zero] = parent };
            frontiers.synchronize(cells);
            require(guard.Visible && guard.Mesh is ArrayMesh && guard.CastShadow == GeometryInstance3D.ShadowCastingSetting.Off,
                "Unloaded neighbour lacks a bounded non-shadowing aperture occluder");
            var initialMesh=guard.Mesh;
            frontiers.synchronize(cells);
            require(ReferenceEquals(guard.Mesh,initialMesh),"Unchanged frontier rebuilt its render mesh");
            require(collision.CollisionLayer == 1 && collision.GetChild<CollisionShape3D>(0).Shape is ConcavePolygonShape3D,
                "Frontier lost its collision guard");
            cells[Vector3I.Right] = neighbour;
            frontiers.synchronize(cells);
            require(collision.CollisionLayer == 0 && !guard.Visible && guard.Mesh is null, "Resident neighbour retained frontier collision or render closure");
            cells.Remove(Vector3I.Right);
            frontiers.synchronize(cells);
            require(collision.CollisionLayer == 1 && guard.Visible && guard.Mesh is not null, "Evicted neighbour was not guarded again");
            frontiers.Synchronize(cells, true,false);
            require(collision.CollisionLayer == 1 && !guard.Visible && guard.Mesh is null, "Headless authority allocated a frontier render mesh");
            frontiers.Synchronize(cells, false,false);
            require(collision.CollisionLayer == 0 && !guard.Visible, "Shutdown still activated a frontier");
        }
        finally { parent.Free(); neighbour.Free(); }
    }
}
