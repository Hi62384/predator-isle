using Godot;
using PredatorIsle.Caves;
using PredatorIsle.Terrain;
using System;
using System.Threading;
using System.Threading.Tasks;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

internal static class CaveParentCollisionChecks
{
    internal static async Task Run(Node3D owner,Action<bool,string> require)
    {
        var stream=new CaveStreamer();owner.AddChild(stream);
        var queue=stream.ParentCollisionPreparation;
        var parent=Parent(owner,160);
        var patch=Patch(owner);
        var original=parent.GetNode<CollisionShape3D>("NearTerrainCollision/Heightfield").Shape;
        var columns=new D{[Vector2I.Zero]=true};
        try
        {
            using var stale=new CaveSurfaceTransaction{CollisionPreparation=queue};
            require(stale.prepare(new A{parent},new A{patch},columns,Vector2.Zero),"Native parent fixture failed to prepare.");
            require(!stale.ready_to_commit()&&!stale.commit()&&!patch.Visible&&
                parent.GetNode<CollisionShape3D>("NearTerrainCollision/Heightfield").Shape==original,
                "An unprepared native parent changed the visible or physical cut.");
            require(!queue.Dispatch(0)&&stream.job_count()==0,"Cave collision preparation ignored a zero worker allowance.");
            require(queue.Dispatch(1)&&stream.job_count()==1&&stream.PreparingEntrance,
                "Cave native preparation was not charged to the stream's shared worker count.");
            require(!queue.Dispatch(4)&&stream.job_count()==1,"One cave stream started unbounded native preparation jobs.");
            parent.Position+=Vector3.Right;
            require(!stale.InputsCurrent()&&!stale.ready_to_commit(),"A moved parent remained eligible for atomic publication.");
            stale.CancelPreparation();
            parent.Position-=Vector3.Right;
            using var current=new CaveSurfaceTransaction{CollisionPreparation=queue};
            require(current.prepare(new A{parent},new A{patch},columns,Vector2.Zero),"Replacement parent preparation was rejected.");
            ulong start=Time.GetTicksMsec();
            while(!current.ready_to_commit())
            {
                queue.Collect();queue.Dispatch(1);
                require(Time.GetTicksMsec()-start<10000,"Native cave parent preparation timed out: "+queue.LastError);
                await owner.ToSignal(owner.GetTree(),SceneTree.SignalName.ProcessFrame);
            }
            require(stale.NativePreparation is {Complete:true,Ready:false}&&!stale.commit(),
                "A cancelled transaction became publishable after its native job finished.");
            require(current.commit()&&patch.Visible&&stream.job_count()==0,
                "A prepared exact parent failed to publish atomically or retained a worker slot.");
            var clipped=parent.GetNode<CollisionShape3D>("NearTerrainCollision/Heightfield").Shape as ConcavePolygonShape3D;
            require(clipped is not null&&clipped.GetFaces().Length>0,"The prepared parent lost retained ground triangles.");
            bool Hit(float x,float z)
            {
                using var query=PhysicsRayQueryParameters3D.Create(new Vector3(x,100,z),new Vector3(x,-100,z),1);
                using var hit=owner.GetWorld3D().DirectSpaceState.IntersectRay(query);return hit.Count>0;
            }
            require(Hit(120,125)&&!Hit(24,25),"Native-prepared parent collision disagreed with the exact entrance cut.");
            current.reset();
            require(!patch.Visible&&parent.GetNode<CollisionShape3D>("NearTerrainCollision/Heightfield").Shape==original,
                "Reset failed to restore original physical ground after asynchronous publication.");

            var fullyCovered=Parent(owner,32);var fullPatch=Patch(owner);
            using(var fullCut=new CaveSurfaceTransaction{CollisionPreparation=queue})
            {
                try
                {
                    long before=queue.Completed;
                    require(fullCut.prepare(new A{fullyCovered},new A{fullPatch},columns,Vector2.Zero)&&fullCut.ready_to_commit(),
                        "An intentionally empty parent collider was incorrectly sent to native mesh preparation.");
                    require(!queue.HasPending&&queue.Completed==before&&fullCut.commit(),
                        "A fully cut parent consumed a worker or failed atomic publication.");
                    var empty=fullyCovered.GetNode<CollisionShape3D>("NearTerrainCollision/Heightfield").Shape as ConcavePolygonShape3D;
                    require(empty is not null&&empty.GetFaces().Length==0,
                        "A fully replaced parent retained a physical cap over its cave entrance.");
                    fullCut.reset();
                }
                finally{fullyCovered.Free();fullPatch.Free();}
            }

            using var cancelledShape=TerrainCollision.CreateRingGroundShape(Faces(32));
            long completed=queue.Completed;
            var cancelled=queue.Enqueue(new[]{cancelledShape});cancelled.Cancel();queue.Dispatch(1);
            require(cancelled is {Complete:true,Ready:false}&&queue.Completed==completed&&stream.job_count()==0,
                "A cancelled queued cave parent consumed a worker or compiled stale collision.");

            using var shutdownShape=TerrainCollision.CreateRingGroundShape(Faces(256));
            var shutdown=queue.Enqueue(new[]{shutdownShape});
            require(queue.Dispatch(1)&&stream.job_count()==1,"Shutdown fixture did not consume one shared worker.");
            require(SpinWait.SpinUntil(()=>queue.NativeActive,5000),"Shutdown fixture never entered the native parent query.");
            queue.Dispose();
            require(shutdown is {Complete:true,Ready:false}&&stream.job_count()==0&&!queue.HasPending,
                "Shutdown released a private space before its native job completed or leaked queued work.");
            bool rejected=false;
            try{queue.Enqueue(new[]{shutdownShape});}catch(ObjectDisposedException){rejected=true;}
            require(rejected,"A disposed cave collision queue accepted new work.");
        }
        finally
        {
            queue.Dispose();parent.Free();patch.Free();stream.Free();
        }
    }

    private static Vector3[] Faces(int span)
    {
        var faces=new Vector3[span*span*6];int i=0;
        for(int z=0;z<span;z++)for(int x=0;x<span;x++)
        {
            var a=new Vector3(x,0,z);var b=a+Vector3.Right;var c=a+Vector3.Back;var d=b+Vector3.Back;
            faces[i++]=a;faces[i++]=b;faces[i++]=c;faces[i++]=b;faces[i++]=d;faces[i++]=c;
        }
        return faces;
    }
    private static MeshInstance3D Parent(Node owner,int span)
    {
        var faces=Faces(span);var arrays=new A();arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex]=faces;
        var mesh=new ArrayMesh();mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,arrays);
        mesh.SurfaceSetMaterial(0,new ShaderMaterial{Shader=new Shader{Code="shader_type spatial;\nvarying vec3 forest_local_position;\nvoid vertex() {forest_local_position=VERTEX;}\nvoid fragment() {ALBEDO=vec3(.5);}"}});
        mesh.SetMeta("collision_data",new D{["ground_faces"]=faces});
        var node=new MeshInstance3D{Mesh=mesh};node.SetMeta("tile",Vector3I.Zero);node.SetMeta("resolution",span);
        var body=new StaticBody3D{Name="NearTerrainCollision",CollisionLayer=1};
        body.AddChild(new CollisionShape3D{Name="Heightfield",Shape=TerrainCollision.CreateRingGroundShape(faces)});
        node.AddChild(body);owner.AddChild(node);return node;
    }
    private static MeshInstance3D Patch(Node owner)
    {
        var arrays=new A();arrays.Resize((int)Mesh.ArrayType.Max);arrays[(int)Mesh.ArrayType.Vertex]=Faces(1);
        var mesh=new ArrayMesh();mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,arrays);
        var node=new MeshInstance3D{Mesh=mesh,Visible=false};
        node.AddChild(new StaticBody3D{Name="CaveCollision",CollisionLayer=0,CollisionMask=0});owner.AddChild(node);return node;
    }
}
