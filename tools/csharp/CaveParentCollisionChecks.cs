using Godot;
using PredatorIsle.Caves;
using PredatorIsle.Terrain;
using System;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

internal static class CaveParentCollisionChecks
{
    internal static async Task Run(Node3D owner,Action<bool,string> require)
    {
        await CheckPublicationDependency(owner,require);
        await CheckCellUploads(owner,require);
        await CheckBatchedEntranceNative(owner,require);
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

    private static async Task CheckBatchedEntranceNative(Node3D owner,Action<bool,string> require)
    {
        using var queue=new CaveParentCollisionPreparation();
        using var first=TerrainCollision.CreateRingGroundShape(Faces(16));
        using var second=TerrainCollision.CreateRingGroundShape(Faces(16));
        using var third=TerrainCollision.CreateRingGroundShape(Faces(16));
        using var fourth=TerrainCollision.CreateRingGroundShape(Faces(16));
        var a=queue.Enqueue(new[]{first});var b=queue.Enqueue(new[]{second});
        var c=queue.Enqueue(new[]{third});var d=queue.Enqueue(new[]{fourth});
        require(!queue.Dispatch(0,3)&&queue.Running==0,"Batched collision bypassed shared worker allowance");
        require(queue.Dispatch(1,3)&&queue.Running==1,"Batched collision did not acquire its one shared lane");
        b.Cancel();
        ulong started=Time.GetTicksMsec();
        while(queue.Running>0)
        {
            queue.Collect();
            require(Time.GetTicksMsec()-started<10000,"Batched collision failed to finish without another dispatch");
            await owner.ToSignal(owner.GetTree(),SceneTree.SignalName.ProcessFrame);
        }
        require(a.Ready&&b.Complete&&!b.Ready&&c.Ready&&!d.Complete&&queue.HasPending,
            "Batch cancellation prevented an independent ticket or exceeded the FIFO batch bound");
        require(queue.Dispatch(1)&&queue.Running==1,"Remaining FIFO native ticket failed to dispatch");
        queue.Dispose();
        require(d.Complete&&queue.Running==0&&!queue.HasPending,"Batched native shutdown left work behind");
    }

    private static async Task CheckPublicationDependency(Node3D owner,Action<bool,string> require)
    {
        // Hold a real entrance-preview worker while a current terrain cut
        // needs a real native parent collider. The ordinary one-cave-worker
        // allowance cannot admit it; the bounded publication reservation can.
        var host=new ChunkTerrain{nested_rings=true,worker_count=4};
        var stream=new CaveStreamer{host=host};owner.AddChild(stream);
        var queue=stream.ParentCollisionPreparation;
        var oldParent=Parent(owner,96);var nextParent=Parent(owner,96);var alternateParent=Parent(owner,96);var patch=Patch(owner);
        nextParent.Mesh.SetMeta("terrain_canonical_surface",true);
        nextParent.Visible=false;nextParent.GetNode<StaticBody3D>("NearTerrainCollision").CollisionLayer=0;
        var nextOriginal=nextParent.GetNode<CollisionShape3D>("NearTerrainCollision/Heightfield").Shape;
        var columns=new D{[Vector2I.Zero]=true};
        const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
        var generation=typeof(ChunkTerrain).GetField("ringUploadGeneration",flags)!;
        var rebind=typeof(CaveStreamer).GetField("ringRebind",flags)!;
        var cancelRebind=typeof(CaveStreamer).GetMethod("CancelRingRebind",flags)!;
        var startJob=typeof(CaveStreamer).GetMethod("StartJob",flags)!;
        using var started=new ManualResetEventSlim();using var release=new ManualResetEventSlim();
        using var current=new CaveSurfaceTransaction{CollisionPreparation=queue};
        using var precedingShape=TerrainCollision.CreateRingGroundShape(Faces(16));
        using var unrelatedShape=TerrainCollision.CreateRingGroundShape(Faces(16));
        try
        {
            require(current.prepare(new A{oldParent},new A{patch},columns,Vector2.Zero),
                "Publication worker fixture could not prepare its existing cut.");
            ulong began=Time.GetTicksMsec();
            while(!current.ready_to_commit())
            {
                queue.Collect();queue.Dispatch(1);
                require(Time.GetTicksMsec()-began<10000,"Existing parent preparation timed out: "+queue.LastError);
                await owner.ToSignal(owner.GetTree(),SceneTree.SignalName.ProcessFrame);
            }
            require(current.commit(),"Publication worker fixture could not commit its existing cut.");
            var retainedShape=oldParent.GetNode<CollisionShape3D>("NearTerrainCollision/Heightfield").Shape;
            stream._surface_transaction=current;stream._surface_columns=columns;
            stream._surface_snapshot=new D{["sources"]=new D{[Vector3I.Zero.ToString()]=new D
                {["node"]=oldParent,["mesh"]=oldParent.Mesh,["origin"]=oldParent.GlobalPosition}}};
            host._active_chunks=new D{[Vector3I.Zero]=oldParent};generation.SetValue(host,17L);
            // An older protected cell stays ahead of the parent in the same
            // bounded FIFO. The borrowing path may not reorder or cancel it.
            var preceding=queue.Enqueue(new[]{precedingShape});
            var proposed=new A{nextParent};
            async System.Threading.Tasks.Task AwaitNativeDependency()
            {
                ulong start=Time.GetTicksMsec();
                do
                {
                    require(!stream.partition_ready(proposed),"A parent cut published before its native collision was ready.");
                    if(stream.HasPublicationNativeDependency)return;
                    require(Time.GetTicksMsec()-start<10000,"Background parent cut did not reach native preparation.");
                    await owner.ToSignal(owner.GetTree(),SceneTree.SignalName.ProcessFrame);
                }while(true);
            }
            await AwaitNativeDependency();
            require(stream.HasPublicationNativeDependency,
                "Current exact parent preparation did not expose its queued publication dependency.");
            var pending=(CaveSurfaceTransaction)rebind.GetValue(stream)!;
            require(!stream.partition_ready(new A{alternateParent})&&ReferenceEquals(rebind.GetValue(stream),pending)&&
                stream.HasPublicationNativeDependency,
                "Inspecting a different candidate canceled an otherwise current in-flight parent preparation.");
            require(!stream.DispatchPublicationNative(0)&&queue.Running==0,
                "Publication dependency ignored a zero physical worker allowance.");

            host._teleport_pending=true;
            require(!stream.HasPublicationNativeDependency&&!stream.DispatchPublicationNative(1),
                "A teleport retained a borrowed lane for an obsolete surface cut.");
            host._teleport_pending=false;generation.SetValue(host,18L);
            require(!stream.HasPublicationNativeDependency&&!stream.DispatchPublicationNative(1),
                "A superseded terrain publication dispatched an old native parent.");
            generation.SetValue(host,17L);stream._surface_columns=new D{[Vector2I.One]=true};
            require(!stream.HasPublicationNativeDependency&&!stream.DispatchPublicationNative(1),
                "Changed opening columns retained a stale native reservation.");
            stream._surface_columns=columns;stream._surface_transaction=null;
            require(!stream.HasPublicationNativeDependency&&!stream.DispatchPublicationNative(1),
                "A changed predecessor retained an abandoned native transaction.");
            stream._surface_transaction=current;nextParent.Position+=Vector3.Right;
            require(!stream.HasPublicationNativeDependency&&!stream.DispatchPublicationNative(1),
                "A moved parent dispatched collision for a stale transform.");
            nextParent.Position-=Vector3.Right;
            var savedMesh=nextParent.Mesh;using(var changedMesh=new ArrayMesh())
            {
                nextParent.Mesh=changedMesh;
                require(!stream.HasPublicationNativeDependency&&!stream.DispatchPublicationNative(1),
                    "A replacement parent mesh retained stale native eligibility.");
                nextParent.Mesh=savedMesh;
            }
            nextParent.Basis=new Basis(Vector3.Up,.1f);
            require(!stream.HasPublicationNativeDependency&&!stream.DispatchPublicationNative(1),
                "A changed parent basis retained stale native eligibility.");
            nextParent.Basis=Basis.Identity;
            pending.CancelPreparation();
            require(!stream.HasPublicationNativeDependency&&!stream.DispatchPublicationNative(1),
                "A canceled native ticket borrowed publication capacity.");
            cancelRebind.Invoke(stream,null);
            await AwaitNativeDependency();
            require(stream.HasPublicationNativeDependency,
                "Canceling an obsolete ticket prevented a current replacement from preparing.");
            pending=(CaveSurfaceTransaction)rebind.GetValue(stream)!;

            var work=new CaveWorkload();
            var job=new D{["kind"]="entrance-preview",["generation"]=stream._generation,["work"]=work,["result"]=new A()};
            try{startJob.Invoke(stream,new object[]{job,(Func<D>)(()=>
                {started.Set();release.Wait();return new D{["valid"]=true};})});}
            catch{work.Dispose();throw;}
            require(started.Wait(TimeSpan.FromSeconds(10))&&stream.job_count()==1&&stream.CancelledJobs==0,
                "The real entrance-preview worker did not occupy its ordinary cave lane.");
            require(stream.dispatch_allowance(1,stream.job_count(),false,4)==0&&
                TerrainWorkerAllocation.PublicationNativeReservation(4,stream.job_count(),true,false,true,true)==1,
                "A held preview bypassed its generic allowance or prevented the bounded parent reservation.");
            require(stream.DispatchPublicationNative(1)&&stream.job_count()==2&&queue.Running==1&&!stream.HasPublicationNativeDependency,
                "The parent dependency failed admission or created a second native worker.");
            require(!pending.NativePreparation!.Complete,
                "Native dependency admission skipped an older protected FIFO ticket.");
            began=Time.GetTicksMsec();
            while(!pending.ready_to_commit())
            {
                queue.Collect();
                // Two ongoing numerical jobs plus the held preview leave
                // exactly one existing worker for native preparation.
                int free=4-2-stream.job_count();
                stream.DispatchPublicationNative(Math.Max(0,free));
                require(2+stream.job_count()<=4&&stream.CancelledJobs==0&&!release.IsSet,
                    "Native publication exceeded shared capacity or canceled the held preview.");
                require(Time.GetTicksMsec()-began<10000,
                    "A held entrance preview starved current native parent preparation: "+queue.LastError);
                await owner.ToSignal(owner.GetTree(),SceneTree.SignalName.ProcessFrame);
            }
            require(preceding.Ready&&stream.job_count()==1&&patch.Visible&&current.committed&&
                oldParent.GetNode<CollisionShape3D>("NearTerrainCollision/Heightfield").Shape==retainedShape&&
                nextParent.GetNode<CollisionShape3D>("NearTerrainCollision/Heightfield").Shape==nextOriginal&&
                !nextParent.Visible&&nextParent.GetNode<StaticBody3D>("NearTerrainCollision").CollisionLayer==0,
                "Native preparation changed the published cut or attached staged collision before atomic commit.");
            var unrelated=queue.Enqueue(new[]{unrelatedShape});
            require(!stream.HasPublicationNativeDependency&&!stream.DispatchPublicationNative(1)&&!unrelated.Complete,
                "An already-ready parent loan admitted unrelated native work.");
            unrelated.Cancel();
            require(stream.partition_ready(proposed),"The completed native dependency remained blocked behind its held preview.");
            host._active_chunks=new D{[Vector3I.Zero]=nextParent};stream.partition_committed();
            require(ReferenceEquals(stream._surface_transaction,pending)&&pending.committed&&patch.Visible&&
                nextParent.GetNode<CollisionShape3D>("NearTerrainCollision/Heightfield").Shape!=nextOriginal,
                "Prepared parent collision did not join the exact current atomic terrain publication.");
        }
        finally
        {
            release.Set();stream.shutdown();
            bool stoppedClean=!stream.HasPublicationNativeDependency&&stream.job_count()==0;
            host._active_chunks=new();oldParent.Free();nextParent.Free();alternateParent.Free();patch.Free();stream.Free();host.Free();
            require(stoppedClean,"Shutdown retained native dependency admission or a held preview worker.");
        }
    }

    private static async Task CheckCellUploads(Node3D owner,Action<bool,string> require)
    {
        var stream=new CaveStreamer();owner.AddChild(stream);
        var queue=stream.ParentCollisionPreparation;
        var faces=Faces(80);
        var node=Patch(owner);owner.RemoveChild(node);
        using var shape=TerrainCollision.CreateRingGroundShape(faces);
        node.GetNode<StaticBody3D>("CaveCollision").AddChild(new CollisionShape3D{Shape=shape});
        using var upload=new CaveCellUpload(node,queue);
        try
        {
            require(!upload.Ready&&!node.IsInsideTree()&&!node.Visible&&
                node.GetNode<StaticBody3D>("CaveCollision").CollisionLayer==0,
                "A cave cell became live before its native collision was prepared.");
            bool rejected=false;
            try{upload.Attach(owner);}catch(InvalidOperationException){rejected=true;}
            require(rejected&&!queue.Dispatch(0)&&stream.job_count()==0,
                "A pending cave cell bypassed its native readiness or shared worker allowance.");
            require(queue.Dispatch(1)&&stream.job_count()==1&&!queue.Dispatch(4),
                "Cave cell preparation added an unbounded native worker lane.");
            ulong start=Time.GetTicksMsec();
            while(!upload.Ready)
            {
                queue.Collect();
                require(!upload.Failed&&Time.GetTicksMsec()-start<10000,
                    "Cave cell native preparation failed or timed out: "+upload.Error);
                await owner.ToSignal(owner.GetTree(),SceneTree.SignalName.ProcessFrame);
            }
            require(shape.GetFaces().AsSpan().SequenceEqual(faces),
                "Native cell preparation changed the exact numerical collider faces.");
            var published=upload.Attach(owner);
            require(published==node&&node.IsInsideTree()&&!node.Visible&&
                node.GetNode<StaticBody3D>("CaveCollision").CollisionLayer==0&&stream.job_count()==0,
                "Prepared entrance attachment changed hidden visual/collision state or retained its worker slot.");
            upload.Dispose();
            require(GodotObject.IsInstanceValid(node)&&node.IsInsideTree(),
                "Releasing completed upload ownership freed an already published cell.");

            var queuedNode=Patch(owner);owner.RemoveChild(queuedNode);
            using var queuedShape=TerrainCollision.CreateRingGroundShape(Faces(16));
            queuedNode.GetNode<StaticBody3D>("CaveCollision").AddChild(new CollisionShape3D{Shape=queuedShape});
            using var cancelled=new CaveCellUpload(queuedNode,queue);
            cancelled.Dispose();
            require(!queue.Dispatch(1)&&cancelled.Failed&&stream.job_count()==0&&
                !GodotObject.IsInstanceValid(queuedNode),
                "Cancelling a queued cell leaked detached nodes or compiled stale geometry.");

            var stagedNodes=new MeshInstance3D[3];var stagedUploads=new CaveCellUpload[3];
            var stagedShapes=new ConcavePolygonShape3D[3];
            try
            {
                for(int i=0;i<3;i++)
                {
                    stagedNodes[i]=Patch(owner);owner.RemoveChild(stagedNodes[i]);
                    stagedShapes[i]=TerrainCollision.CreateRingGroundShape(Faces(20+i));
                    stagedNodes[i].GetNode<StaticBody3D>("CaveCollision").AddChild(new CollisionShape3D{Shape=stagedShapes[i]});
                    stagedUploads[i]=new CaveCellUpload(stagedNodes[i],queue);
                }
                require(queue.Dispatch(1)&&stream.job_count()==1&&!queue.Dispatch(4),
                    "Three staged entrance cells started more than one native lane.");
                stagedUploads[2].Dispose();
                ulong deadline=Time.GetTicksMsec()+10000;
                while(!stagedUploads[0].Ready||!stagedUploads[1].Ready)
                {
                    queue.Collect();queue.Dispatch(1);
                    require(!stagedUploads[0].Failed&&!stagedUploads[1].Failed&&stream.job_count()<=1&&Time.GetTicksMsec()<deadline,
                        "Bounded staged-cell native preparation failed or exceeded its one worker.");
                    await owner.ToSignal(owner.GetTree(),SceneTree.SignalName.ProcessFrame);
                }
                require(stagedUploads[2].Failed&&!GodotObject.IsInstanceValid(stagedNodes[2])&&
                    !stagedNodes[0].Visible&&!stagedNodes[1].Visible&&!stagedNodes[0].IsInsideTree()&&!stagedNodes[1].IsInsideTree(),
                    "Queued cancellation or staged-cell visibility changed before atomic publication.");
            }
            finally
            {
                foreach(var staged in stagedUploads)staged?.Dispose();
                foreach(var stagedShape in stagedShapes)stagedShape?.Dispose();
            }

            var activeNode=Patch(owner);owner.RemoveChild(activeNode);
            using var activeShape=TerrainCollision.CreateRingGroundShape(Faces(256));
            activeNode.GetNode<StaticBody3D>("CaveCollision").AddChild(new CollisionShape3D{Shape=activeShape});
            using var interrupted=new CaveCellUpload(activeNode,queue);
            require(queue.Dispatch(1)&&stream.job_count()==1,
                "Active cell shutdown fixture failed to reserve the shared native lane.");
            require(SpinWait.SpinUntil(()=>queue.NativeActive,5000),
                "Cell shutdown fixture never entered native mesh compilation.");
            interrupted.Dispose();
            interrupted.Dispose();
            require(GodotObject.IsInstanceValid(activeNode)&&!activeNode.IsInsideTree(),
                "Cancelling an active cell changed native shape ownership before the query completed.");
            queue.Dispose();
            require(interrupted.Failed&&!interrupted.Ready&&!GodotObject.IsInstanceValid(activeNode)&&
                stream.job_count()==0&&!queue.HasPending,
                "Cell cancellation released active native resources early or left shutdown work behind.");
        }
        finally{queue.Dispose();if(GodotObject.IsInstanceValid(node))node.Free();stream.Free();}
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
