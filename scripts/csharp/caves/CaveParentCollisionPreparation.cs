using Godot;
using PredatorIsle.Terrain;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace PredatorIsle.Caves;

/// <summary>
/// One bounded native-collision lane per cave stream. It is charged to the
/// host's existing shared worker allowance, never attaches a live body, and
/// retains immutable shape references until the private query has finished.
/// </summary>
internal sealed class CaveParentCollisionPreparation : IDisposable
{
    internal sealed class Ticket
    {
        private readonly CancellationTokenSource cancellation=new();
        internal Shape3D[] Shapes;
        internal bool Complete {get;private set;}
        internal bool Ready {get;private set;}
        internal string Error {get;private set;}="";
        private Node? retiredNode;
        private CaveSurfaceTransaction? retiredTransaction;
        internal CancellationToken Token=>cancellation.Token;
        internal bool Cancelled=>!Complete&&cancellation.IsCancellationRequested;
        internal Ticket(Shape3D[] shapes){Shapes=shapes;}
        internal void Cancel(){if(!Complete)cancellation.Cancel();}
        internal void RetireNode(Node node)
        {
            if(OS.GetThreadCallerId()!=OS.GetMainThreadId())
                throw new InvalidOperationException("Detached cave cells must retire on the main thread.");
            if(Complete){if(GodotObject.IsInstanceValid(node))node.Free();return;}
            if(retiredNode!=null)throw new InvalidOperationException("One native ticket cannot own two retired cave cells.");
            retiredNode=node;
        }
        // The detached transaction owns its native record references until
        // every shape query has returned. Cancellation alone cannot release them.
        internal void RetireTransaction(CaveSurfaceTransaction transaction)
        {
            if(OS.GetThreadCallerId()!=OS.GetMainThreadId())
                throw new InvalidOperationException("Cave transaction retirement must occur on the main thread.");
            if(transaction.committed)
                throw new InvalidOperationException("A committed cave transaction must be restored or superseded before retirement.");
            if(Complete){transaction.ReleaseOwnedReferences();return;}
            if(retiredTransaction is not null&&!ReferenceEquals(retiredTransaction,transaction))
                throw new InvalidOperationException("One native ticket cannot own two retired transactions.");
            retiredTransaction=transaction;
            Cancel();
        }
        internal void Finish(bool ready,string error="")
        {
            Ready=ready;Error=error;Complete=true;Shapes=Array.Empty<Shape3D>();cancellation.Dispose();
            // Removing a detached CollisionShape still changes its native body
            // ownership. Keep the entire node alive until the query has joined,
            // then release it on this main-thread collection/shutdown path.
            var node=retiredNode;retiredNode=null;
            if(node!=null&&GodotObject.IsInstanceValid(node))node.Free();
            var transaction=retiredTransaction;retiredTransaction=null;
            transaction?.ReleaseOwnedReferences();
        }
    }

    private readonly Queue<Ticket> pending=new();
    private Ticket? active;
    private Task? task;
    private TerrainPhysicsPreparation? preparation;
    private bool disposed;
    internal int Running=>task is null?0:1;
    internal bool HasPending=>task is not null||pending.Count>0;
    internal long Completed=>preparation?.Completed??0;
    internal double NativeMilliseconds=>preparation?.Milliseconds??0;
    internal bool NativeActive=>preparation?.IsPreparing==true;
    internal string LastError {get;private set;}="";

    internal Ticket Enqueue(IReadOnlyList<ConcavePolygonShape3D> shapes)
    {
        ObjectDisposedException.ThrowIf(disposed,this);
        PruneCancelled();
        // At most three parent transactions and one detached cell for each
        // interior, initial-entrance and rebuilt-entrance upload can be pending.
        // Replacing an owner cancels its previous ticket before enqueuing again.
        if(pending.Count>=8)throw new InvalidOperationException("Too many pending cave collision preparations.");
        var resources=new Shape3D[shapes.Count];
        for(int i=0;i<resources.Length;i++)resources[i]=shapes[i];
        var ticket=new Ticket(resources);
        if(resources.Length==0||!TerrainPhysicsPreparation.IsSupported)
        {ticket.Finish(true);return ticket;}
        foreach(var shape in resources)TerrainPhysicsPreparation.InitializeShape(shape);
        pending.Enqueue(ticket);
        return ticket;
    }

    internal void Collect()
    {
        if(task is not {IsCompleted:true})return;
        FinishActive();
    }

    /// <returns>Whether one of the caller's available worker slots was used.</returns>
    internal bool Dispatch(int availableWorkers)
    {
        ObjectDisposedException.ThrowIf(disposed,this);
        Collect();PruneCancelled();
        if(availableWorkers<=0||task is not null||pending.Count==0)return false;
        preparation??=new TerrainPhysicsPreparation();
        active=pending.Dequeue();
        var ticket=active;
        var service=preparation;
        task=Task.Run(()=>
        {
            foreach(var shape in ticket.Shapes)service.Prepare(shape,ticket.Token);
        });
        return true;
    }

    private void PruneCancelled()
    {
        int count=pending.Count;
        for(int i=0;i<count;i++)
        {
            var ticket=pending.Dequeue();
            if(ticket.Cancelled)ticket.Finish(false);
            else pending.Enqueue(ticket);
        }
    }

    private void FinishActive()
    {
        try
        {
            task!.GetAwaiter().GetResult();
            active!.Finish(!active.Cancelled);
        }
        catch(OperationCanceledException){active!.Finish(false);}
        catch(Exception error){LastError=error.ToString();active!.Finish(false,LastError);}
        finally{task=null;active=null;}
    }

    public void Dispose()
    {
        if(disposed)return;
        if(OS.GetThreadCallerId()!=OS.GetMainThreadId())
            throw new InvalidOperationException("Cave collision preparation must be disposed on the main thread.");
        disposed=true;
        foreach(var ticket in pending)ticket.Cancel();
        PruneCancelled();
        active?.Cancel();
        if(task is not null)FinishActive();
        preparation?.Dispose();preparation=null;
    }
}
