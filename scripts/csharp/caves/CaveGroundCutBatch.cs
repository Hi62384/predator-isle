using Godot;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace PredatorIsle.Caves;

/// <summary>Numerical ground cuts over caller-owned immutable snapshots.
/// This type never reads scene nodes or Godot containers on its worker.</summary>
internal sealed class CaveGroundCutBatch : IDisposable
{
    internal readonly record struct Input(Vector3I Tile,Vector3 Origin,Vector3[] Faces);
    internal readonly record struct Output(Vector3I Tile,CaveSurfaceCut.GroundCut Cut);
    private readonly CancellationTokenSource cancellation=new();
    private readonly Task<Output[]> task;

    internal CaveGroundCutBatch(Input[] inputs,HashSet<Vector2I> columns)
    {
        // Own the array and set themselves; the face arrays are immutable
        // snapshots transferred by the caller and must not be mutated.
        var work=(Input[])inputs.Clone();
        var mask=new HashSet<Vector2I>(columns);
        var token=cancellation.Token;
        task=Task.Run(()=>
        {
            var result=new Output[work.Length];
            for(int i=0;i<work.Length;i++)
            {
                token.ThrowIfCancellationRequested();
                var item=work[i];
                result[i]=new Output(item.Tile,CaveSurfaceCut.CutGroundCanonical(item.Faces,item.Origin,mask,token));
            }
            token.ThrowIfCancellationRequested();
            return result;
        },token);
    }

    internal bool IsCompleted=>task.IsCompleted;
    internal Output[] Result()=>task.GetAwaiter().GetResult();
    internal void Cancel()=>cancellation.Cancel();
    public void Dispose()
    {
        cancellation.Cancel();
        // Result() reports worker errors to the owner. Disposal also runs for
        // stale work and must not turn an abandoned task into an editor crash.
        try{task.GetAwaiter().GetResult();}catch(OperationCanceledException){}catch(Exception){}
        finally{cancellation.Dispose();}
    }
}
