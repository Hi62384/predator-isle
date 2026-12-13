using Godot;
using System;
using System.Linq;
using PredatorIsle.Blobs;
using D=Godot.Collections.Dictionary;
namespace PredatorIsle.Checks;
internal static class BlobRuntimeChecks
{
    internal static void Run(Node owner,Action<bool,string> require)
    {
        using var pipeline=new BlobOrganismPipeline();
        var result=pipeline.build(22,0,"auto",7,null,new D());
        require(!result.ContainsKey("error"),"Default blob generation failed: "+result);
        var integrity=result["mesh_integrity"].AsGodotDictionary();
        foreach(string name in new[]{"boundary_edges","nonmanifold_edges","inconsistent_edges"})require(integrity[name].AsInt32()==0,"Blob body failed closed topology: "+name);
        var vertices=result["body"].AsGodotDictionary()["vertices"].AsVector3Array();require(vertices.Length>100,"Blob body mesh is empty");foreach(var v in vertices)require(v.IsFinite(),"Blob body has nonfinite geometry");
        var actor=new BlobOrganism{simulation_enabled=false,travel_enabled=false};owner.AddChild(actor);
        try
        {
            actor.configure(result);require(actor.render_instances.Count>0&&actor.skeleton.GetBoneCount()>0,"Blob rendering or skeleton did not initialize");
            var collisionNodes=actor.GetChildren().OfType<CollisionShape3D>().ToArray();
            require(collisionNodes.Length==Math.Min(5,result["rig"].AsGodotDictionary()["collision_proxies"].AsGodotArray().Count)&&collisionNodes.Length>0,"Blob lost its native collision proxies");
            foreach(var collision in collisionNodes)
            {
                using var shape=collision.Shape;
                require(shape is SphereShape3D sphere&&sphere.Radius>=.12f&&shape.GetRid().IsValid,"Blob collision shape did not retain a live native resource");
            }
            require(actor.lod_count>0,"Generated anatomical index LODs did not reach the render meshes");
            var bind=new Vector4(0,1,.8f,.3f);var anchor=new Vector4(0,0,0,.8f);
            var root=Vector3.Zero;var tip=new Vector3(0,-.8f,0);
            double previousPhase=actor.solver.phase;actor.solver.phase=0;var before=actor.solver.SecondaryRest(tip,bind,anchor);
            actor.solver.phase=1.8;var after=actor.solver.SecondaryRest(tip,bind,anchor);
            require(before.DistanceTo(after)>.001f&&actor.solver.SecondaryRest(root,bind,anchor)==root,"Unbound tendril motion lost independent movement or root attachment");
            actor.solver.secondary_enabled=false;
            require(actor.solver.SecondaryRest(tip,bind,anchor)==tip,"Disabling secondary motion did not restore the unbound rest field");
            actor.solver.secondary_enabled=true;actor.solver.phase=previousPhase;
            foreach(string mode in new[]{"roll","vine","limb","contractile","peristaltic","drag","pulse","multicontact"})
            {
                actor.rest_pose_enabled=true;actor.set_locomotion(mode);
                require(Math.Abs(actor.body.Position.Y-actor.rest_height)<.0001,
                    "The paused rest-pose inspector did not update its ground support: "+mode);
                actor.rest_pose_enabled=false;for(int frame=0;frame<12;frame++)actor.simulate(1.0/60);
                require(actor.GlobalTransform.IsFinite()&&double.IsFinite(actor.solver.height),"Blob pose became invalid: "+mode);
                double restFloor=actor.rest_height+vertices.Min(v=>v.Y);
                require(actor.solver.use_leg_support?restFloor>=.009:Math.Abs(restFloor-.01)<.0001,
                    "Soft decorative anatomy lifted the body's rest support: "+mode);
                foreach(var v in vertices.AsSpan(0,Math.Min(32,vertices.Length)))require(actor.solver.map_point(v).IsFinite(),"Blob deformation became invalid: "+mode);
            }
            // Debug anatomy is refreshed every physics frame, but its mesh
            // and material resources must be retained (not recreated).
            actor.debug_contacts=true;
            actor.simulate(1.0/60);
            var debug=actor.GetChildren().OfType<MeshInstance3D>().Single();
            require(debug.Mesh is ImmediateMesh&&debug.Visible,
                "Blob debug geometry did not render");
            var first=debug.Mesh;
            for(int i=0;i<12;i++)actor.simulate(1.0/60);
            require(ReferenceEquals(first,debug.Mesh),
                "Blob debug physics recreated a GPU mesh each frame");
            actor.debug_contacts=false;
            actor.simulate(1.0/60);
            require(!debug.Visible,"Disabling blob debug draw left rendering active");
        }
        finally{actor.Free();}
    }
}
