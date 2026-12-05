using Godot;
using System;
using System.Linq;
using PredatorIsle.Caves;
using D = Godot.Collections.Dictionary;
using A = Godot.Collections.Array;

namespace PredatorIsle.Checks;
internal static class CaveFrontierChecks
{
    internal static void Run(Node owner, Action<bool, string> require)
    {
        using(var portal=new PortalCaveField())
        using(var crossing=new CaveMesher())
        {
            portal.top_height=Callable.From<double,double,double>((x,z)=>10+x*.1+z*.05);
            var point=new Vector3(4,12,6);
            crossing.PrepareCrossings(portal);
            require(Math.Abs(crossing.SampleCrossing(point)-portal.sample(point))<1e-10&&crossing.SampleCrossing(point)<0,
                "Entrance refinement ignored the surface-air field");
            crossing.PrepareCrossings(portal,true);
            require(Math.Abs(crossing.SampleCrossing(point)-portal.cave_sample(point))<1e-10,
                "Cave-only frontier refinement unexpectedly included daylight air");
            portal.top_height=Callable.From<double,double,double>((x,z)=>20+x*.1+z*.05);
            crossing.PrepareCrossings(portal);
            require(Math.Abs(crossing.SampleCrossing(point)-portal.sample(point))<1e-10,
                "Entrance refinement retained a surface-height cache from an earlier field");
            portal.height=Callable.From<double,double,double>((x,z)=>20+x*.1+z*.05);
            portal.StratigraphyEnabled=true;
            require(portal.append_feature(new Vector3(0,0,0),new Vector3(24,0,0),new Vector2(8,10),0),
                "Stratified portal cache fixture was rejected");
            crossing.PrepareCrossings(portal);
            foreach(var sample in new[]{new Vector3(4,2,1),new Vector3(6,5,2),new Vector3(4,12,6)})
                require(Math.Abs(crossing.SampleCrossing(sample)-portal.sample(sample))<1e-10,
                    "Cached portal bin changed the daylight or cave field");
            using var secondPortal=new PortalCaveField { StratigraphyEnabled=true, top_height=portal.top_height, height=portal.height };
            require(secondPortal.append_feature(new Vector3(0,0,0),new Vector3(24,0,0),new Vector2(2,3),0),
                "Second portal cache fixture was rejected");
            crossing.PrepareCrossings(secondPortal);
            var changedPoint=new Vector3(4,2,1);
            require(Math.Abs(crossing.SampleCrossing(changedPoint)-secondPortal.sample(changedPoint))<1e-10,
                "Crossing refinement retained a bin from the previous portal field");
        }
        var old = GD.Load<GDScript>("res://scripts/caves/stream_frontiers.gd"); using var current = new CaveStreamFrontiers();
        using var field = new CaveField(); field.height = Callable.From<double, double, double>((x, z) => 200); field.opening_rock_cover = 10;
        require(field.append_feature(new Vector3(-20, 0, 30), new Vector3(150, 0, 30), new Vector2(10, 20), 0), "Frontier fixture not admitted");
        int sealedFaces = 0;
        foreach (var key in new[] { new Vector3I(-1, 0, 0), Vector3I.Zero, new Vector3I(1, 0, 0), new Vector3I(2, 0, 0), new Vector3I(10, 10, 10) })
        {
            var expected = old.Call("build", field, key); var actual = current.build(field, key);
            require(GD.VarToBytes(expected).SequenceEqual(GD.VarToBytes(actual)), "Frontier seal differs: " + key);
            var collisionOnly=current.BuildCollision(field,key,new A());
            require(collisionOnly.Count==actual.Count,"Physics-only frontier changed the sealed faces");
            foreach(var face in collisionOnly.Keys)
            {
                var seal=collisionOnly[face].AsGodotArray();
                var reference=actual[face].AsGodotArray();
                require(seal[(int)Mesh.ArrayType.Vertex].AsVector3Array().SequenceEqual(reference[(int)Mesh.ArrayType.Vertex].AsVector3Array()),
                    "Physics-only frontier changed collision triangles");
                require(seal[(int)Mesh.ArrayType.Normal].VariantType==Variant.Type.Nil&&seal[(int)Mesh.ArrayType.Color].VariantType==Variant.Type.Nil,
                    "Physics-only frontier allocated unused rendering channels");
            }
            require(field.opening_rock_cover == 10, "Frontier failed to restore roof clip");
            if (actual.Count == 0) continue;
            var mesh = new MeshInstance3D(); owner.AddChild(mesh); using var material = new StandardMaterial3D();
            current.attach(mesh, actual, material, false); var cells = new D { [key] = mesh }; current.synchronize(cells);
            foreach (var node in mesh.GetNode<Node3D>("CaveFrontiers").GetChildren().Cast<MeshInstance3D>())
            {
                sealedFaces++;
                require(node.Visible && node.Mesh is ArrayMesh && node.CastShadow==GeometryInstance3D.ShadowCastingSetting.Off &&
                    node.GetNode<StaticBody3D>("FrontierCollision").CollisionLayer == 1, "Missing neighbour not sealed with dark aperture occlusion and physics guard");
                var visual=(ArrayMesh)node.Mesh;
                using var sealArrays=visual.SurfaceGetArrays(0);
                var collision=(ConcavePolygonShape3D)node.GetNode<StaticBody3D>("FrontierCollision").GetChild<CollisionShape3D>(0).Shape;
                require(sealArrays[(int)Mesh.ArrayType.Vertex].AsVector3Array().SequenceEqual(collision.Data),
                    "Temporary aperture occluder extends beyond canonical collision opening");
                require(visual.SurfaceGetMaterial(0) is ShaderMaterial dark && dark.Shader.Code.Contains("unshaded") &&
                    dark.Shader.Code.Contains("cave_project_vertex"),"Frontier material may expose sky tint or lose shared projection");
                require(node.GetNode<StaticBody3D>("FrontierCollision").GetChild<CollisionShape3D>(0).Shape is ConcavePolygonShape3D, "Frontier physics shape missing");
            }
            var neighbour = new MeshInstance3D();
            cells[key + Vector3I.Right] = neighbour; current.synchronize(cells);
            foreach(var node in mesh.GetNode<Node3D>("CaveFrontiers").GetChildren().Cast<MeshInstance3D>())
                if(node.GetMeta("face").AsInt32()==1)require(node.Visible&&node.GetNode<StaticBody3D>("FrontierCollision").CollisionLayer==1,
                    "A detached staged neighbour opened a frontier before publication");
            neighbour.Visible=false;owner.AddChild(neighbour);current.synchronize(cells);
            foreach(var node in mesh.GetNode<Node3D>("CaveFrontiers").GetChildren().Cast<MeshInstance3D>())
                if(node.GetMeta("face").AsInt32()==1)require(node.Visible&&node.GetNode<StaticBody3D>("FrontierCollision").CollisionLayer==1,
                    "A hidden staged neighbour opened a frontier before publication");
            neighbour.Visible=true;current.synchronize(cells);
            foreach (var node in mesh.GetNode<Node3D>("CaveFrontiers").GetChildren().Cast<MeshInstance3D>())
                if (node.GetMeta("face").AsInt32() == 1) require(!node.Visible && node.Mesh is null && node.GetNode<StaticBody3D>("FrontierCollision").CollisionLayer == 0, "Ready neighbour remained sealed");
            neighbour.QueueFree();current.synchronize(cells);
            foreach(var node in mesh.GetNode<Node3D>("CaveFrontiers").GetChildren().Cast<MeshInstance3D>())
                if(node.GetMeta("face").AsInt32()==1)require(node.Visible&&node.GetNode<StaticBody3D>("FrontierCollision").CollisionLayer==1,
                    "A queued-for-deletion neighbour opened a frontier into absent geometry");
            cells[key+Vector3I.Right]=default(Variant);current.synchronize(cells);
            foreach(var node in mesh.GetNode<Node3D>("CaveFrontiers").GetChildren().Cast<MeshInstance3D>())
                if(node.GetMeta("face").AsInt32()==1)require(!node.Visible&&node.GetNode<StaticBody3D>("FrontierCollision").CollisionLayer==0,
                    "A completed empty neighbour retained its visual or collision seal");
            cells.Remove(key + Vector3I.Right);
            neighbour.Free();
            current.Synchronize(cells, false,false);
            foreach (var node in mesh.GetNode<Node3D>("CaveFrontiers").GetChildren().Cast<MeshInstance3D>()) require(node.GetNode<StaticBody3D>("FrontierCollision").CollisionLayer == 0 && !node.Visible && node.Mesh is null, "Disabled frontier remained active");
            mesh.Free();
        }
        require(sealedFaces > 0, "Frontier fixture never exercised clipped occlusion or native collision");
        using(var portal=new PortalCaveField())
        {
            portal.height=Callable.From<double,double,double>((x,z)=>32);
            portal.top_height=Callable.From<double,double,double>((x,z)=>32);
            portal.opening_rock_cover=0;portal.include_surface_air=true;
            require(portal.append_feature(new Vector3(-20,25,30),new Vector3(150,25,30),new Vector2(12,20),1),
                "Portal frontier fixture not admitted");
            var entranceSeal=current.BuildCollision(portal,Vector3I.Zero,new A());
            require(entranceSeal.ContainsKey(1),"Entrance passage has no side frontier");
            var points=entranceSeal[1].AsGodotArray()[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            require(points.Any(point=>point.Y>30),"Entrance seal incorrectly retained six metres of roof cover");
            require(points.All(point=>point.Y<=32.001f),"Entrance seal covers daylight above terrain");
            require(portal.opening_rock_cover==0,"Entrance seal changed the portal field's opening cover");
            using var portalMesher=new CaveMesher();
            var portalArrays=portalMesher.build(portal,Vector3I.Zero,2);
            var wallPoints=portalArrays[(int)Mesh.ArrayType.Vertex].AsVector3Array()
                .Where(point=>Math.Abs(point.X-64)<.001f&&point.Y<29.5f).Distinct().ToArray();
            require(wallPoints.Length>0,"Portal fixture produced no submerged side-wall boundary");
            foreach(var wall in wallPoints)
                require(points.Any(seal=>seal.DistanceTo(wall)<.01f),"Entrance frontier did not meet the generated cave wall");
            portal.height=Callable.From<double,double,double>((x,z)=>32+.1*(z-30));
            portal.top_height=Callable.From<double,double,double>((x,z)=>32+.1*(z-30));
            var slopeSeal=current.BuildCollision(portal,Vector3I.Zero,new A());
            var slopePoints=slopeSeal[1].AsGodotArray()[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            require(slopePoints.All(point=>point.Y<=32+.1*(point.Z-30)+.002),
                "Entrance seal extended into daylight above sloped terrain");
        }
        var captured = new A(); for (int i = 0; i < 6; i++) { var values = new float[1089]; for (int j = 0; j < values.Length; j++) values[j] = j % 3 == 0 ? -.5f : 1.5f; captured.Add(values); }
        require(GD.VarToBytes(old.Call("build", field, Vector3I.Zero, captured)).SequenceEqual(GD.VarToBytes(current.build(field, Vector3I.Zero, captured))), "Captured frontier lattice differs");
        using var water = new CaveWaterRenderer(); var originalWater = GD.Load<GDScript>("res://scripts/caves/water_renderer.gd");
        foreach (bool common in new[] { false, true })
        {
            var expected = originalWater.Call("material", common).As<ShaderMaterial>(); var actual = water.material(common);
            require(expected.Shader.Code == actual.Shader.Code, "Cave water shader differs");
            foreach (string name in new[] { "swamp_water_opacity", "swamp_ripple", "swamp_flood_stage" }) require(expected.GetShaderParameter(name).Equals(actual.GetShaderParameter(name)), "Water material control differs");
            require(water.material(common) == actual, "Water material was recreated");
        }
        var parent = new Node3D(); owner.AddChild(parent);
        require(water.attach(parent, new D()) == null, "Empty water payload created a node");
        var arrays = new A(); arrays.Resize((int)Mesh.ArrayType.Max); arrays[(int)Mesh.ArrayType.Vertex] = new[] { Vector3.Zero, Vector3.Right, Vector3.Back };
        var waterNode = water.attach(parent, new D { ["arrays"] = arrays, ["ids"] = new A { "pool" } });
        require(waterNode != null && waterNode.GetMeta("pool_ids").AsGodotArray()[0].AsString() == "pool" && waterNode.GetChildCount() == 0, "Water renderer lost pool identity or created walking collision");
        parent.Free();
    }
}
