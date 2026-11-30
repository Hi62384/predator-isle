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
        internal CancellationToken Token=>cancellation.Token;
        internal bool Cancelled=>!Complete&&cancellation.IsCancellationRequested;
        internal Ticket(Shape3D[] shapes){Shapes=shapes;}
        internal void Cancel(){if(!Complete)cancellation.Cancel();}
        internal void Finish(bool ready,string error="")
        {
            Ready=ready;Error=error;Complete=true;Shapes=Array.Empty<Shape3D>();cancellation.Dispose();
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
        // A stream has only an initial upload, a surface rebuild and one ring
        // rebind. Stale transactions must cancel their ticket before replacing
        // it; this bound also prevents an unexpected producer from leaking work.
        if(pending.Count>=8)throw new InvalidOperationException("Too many pending cave parent collision transactions.");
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
