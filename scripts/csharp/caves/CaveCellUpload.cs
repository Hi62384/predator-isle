using Godot;
using System;
using System.Collections.Generic;

namespace PredatorIsle.Caves;

/// <summary>
/// Owns one detached cell until its existing nonempty collision shapes have
/// finished in the stream's shared native lane. Neither faces nor meshes are
/// copied, and no worker touches the node or its live physics world.
/// </summary>
internal sealed class CaveCellUpload : IDisposable
{
    private MeshInstance3D? node;
    private readonly CaveParentCollisionPreparation.Ticket preparation;
    private readonly ulong queuedAt=Time.GetTicksUsec();
    internal bool Ready=>preparation.Ready;
    internal bool Failed=>preparation.Complete&&!preparation.Ready;
    internal string Error=>preparation.Error;
    internal double QueueAndPreparationMilliseconds=>(Time.GetTicksUsec()-queuedAt)/1000.0;

    internal CaveCellUpload(MeshInstance3D node,CaveParentCollisionPreparation queue)
    {
        if(node.IsInsideTree()||node.GetParent()!=null)
            throw new InvalidOperationException("A cave cell must remain detached during native preparation.");
        this.node=node;
        var shapes=new List<ConcavePolygonShape3D>();
        var seen=new HashSet<ulong>();
        Gather(node);
        try{preparation=queue.Enqueue(shapes);}
        catch{node.Free();this.node=null;throw;}

        void Gather(Node parent)
        {
            if(parent is CollisionShape3D{Shape:ConcavePolygonShape3D shape}&&seen.Add(shape.GetInstanceId()))
                shapes.Add(shape);
            for(int i=0;i<parent.GetChildCount();i++)Gather(parent.GetChild(i));
        }
    }

    internal MeshInstance3D Attach(Node parent)
    {
        if(!Ready||node==null)
            throw new InvalidOperationException("Cave visual/collision publication requires a prepared detached cell.");
        var result=node;
        parent.AddChild(result);
        node=null;
        return result;
    }

    public void Dispose()
    {
        preparation.Cancel();
        // Node destruction removes collision-shape owners even while detached.
        // The ticket retires the whole node only after the native query joins.
        var retired=node;node=null;
        if(retired!=null)preparation.RetireNode(retired);
    }
}
