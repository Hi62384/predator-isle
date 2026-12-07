using Godot;
using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using PredatorIsle.Terrain;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Caves;

/// <summary>
/// One demand-driven worker preparation, admitted by the stream's existing
/// shared worker budget. The main-thread owner must join before releasing
/// its immutable input snapshots. No scene or rendering objects are created.
/// </summary>
internal sealed class CaveWorkerPreparation : IDisposable
{
    internal readonly record struct Request(Resource TerrainSettings,Resource CaveSettings,long Seed,double Water,
        CaveComputePipeline? ComputePipeline=null,CaveCompiledFields? CompiledFields=null,
        bool PublishLocalEntrances=true,bool IndexLiveMeshes=true,bool TrackRegionPayloadBytes=false,bool CaptureDiagnostics=false);

    private sealed record Outcome(CaveWorkload? Work,string Failure,D Profile);
    private Task<Outcome>? pending;
    private CancellationTokenSource? cancellation;
    private bool disposed;
    internal bool HasPending=>pending is not null;
    // A completed preparation still belongs to this owner until collected,
    // but no longer consumes a CPU lane. HasPending prevents another start.
    internal int RunningCount=>pending is {IsCompleted:false}?1:0;
    internal D LastProfile{get;private set;}=new();

    internal bool TryStart(Request request)
    {
        ObjectDisposedException.ThrowIf(disposed,this);
        if(pending is not null)return false;
        var source=new CancellationTokenSource();cancellation=source;
        try
        {
            // Do not pass the token to Task.Run: even cancellation before the
            // callback starts produces an owned, collectable outcome.
            pending=Task.Run(()=>Prepare(request,source.Token));
            return true;
        }
        catch{cancellation=null;source.Dispose();throw;}
    }

    internal bool TryTake(out CaveWorkload? work,out string failure)
    {
        work=null;failure="";
        if(pending is not {IsCompleted:true} completed)return false;
        var result=completed.GetAwaiter().GetResult();
        pending=null;cancellation!.Dispose();cancellation=null;
        LastProfile=result.Profile;work=result.Work;failure=result.Failure;
        return true;
    }

    /// <summary>Explicit synchronous/offline entry point with identical setup.</summary>
    internal static CaveWorkload? Create(Request request,CancellationToken token=default)
    {
        using var scope=CaveJobCancellation.Enter(token);
        CaveJobCancellation.Checkpoint();
        var work=new CaveWorkload{ComputePipeline=request.ComputePipeline,CompiledFields=request.CompiledFields,
            ShareImmutableTerrainSettings=true,PublishLocalEntrances=request.PublishLocalEntrances,
            IndexLiveMeshes=request.IndexLiveMeshes,CaptureGenerationDiagnostics=request.CaptureDiagnostics};
        try
        {
            CaveJobCancellation.Checkpoint();
            if(!work.configure(request.TerrainSettings,request.CaveSettings,request.Seed,request.Water))
            {work.Dispose();return null;}
            work.network.TrackRegionPayloadBytes=request.TrackRegionPayloadBytes;
            CaveJobCancellation.Checkpoint();
            return work;
        }
        catch{work.Dispose();throw;}
    }

    private static Outcome Prepare(Request request,CancellationToken token)
    {
        bool capture=request.CaptureDiagnostics;
        long started=capture?Stopwatch.GetTimestamp():0;
        long cpu=capture?TerrainThreadCpuClock.ReadTicks():-1;
        long allocated=capture?GC.GetAllocatedBytesForCurrentThread():0;
        CaveWorkload? work=null;string failure="";bool cancelled=false;
        try
        {
            work=Create(request,token);
            token.ThrowIfCancellationRequested();
            if(work is null)failure="Cave settings validation rejected worker preparation";
        }
        catch(OperationCanceledException)
        {work?.Dispose();work=null;cancelled=true;failure="Cave worker preparation cancelled";}
        catch(Exception error)
        {work?.Dispose();work=null;failure=error.ToString();}
        var profile=new D{["cancelled"]=cancelled,["valid"]=work is not null};
        if(capture)
        {
            long finishedCpu=TerrainThreadCpuClock.ReadTicks();
            profile["worker_elapsed_ms"]=Stopwatch.GetElapsedTime(started).TotalMilliseconds;
            profile["worker_cpu_ms"]=cpu>=0&&finishedCpu>=cpu?(finishedCpu-cpu)/(double)TimeSpan.TicksPerMillisecond:-1;
            profile["managed_allocated_bytes"]=GC.GetAllocatedBytesForCurrentThread()-allocated;
            profile["thread_cpu_clock"]=TerrainThreadCpuClock.Source;
        }
        return new Outcome(work,failure,profile);
    }

    /// <summary>Cancel and join before releasing inputs; discard unclaimed workers.</summary>
    internal void CancelAndJoin()
    {
        if(pending is null)return;
        cancellation!.Cancel();
        try
        {
            var result=pending.GetAwaiter().GetResult();LastProfile=result.Profile;
            result.Work?.Dispose();
        }
        finally{pending=null;cancellation.Dispose();cancellation=null;}
    }

    public void Dispose()
    {
        if(disposed)return;disposed=true;CancelAndJoin();
    }
}
