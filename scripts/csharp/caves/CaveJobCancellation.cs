using System;
using System.Threading;

namespace PredatorIsle.Caves;

/// <summary>A worker-local cancellation scope. It changes when work stops,
/// never numerical decisions, random draws, cache keys or generation order.</summary>
internal static class CaveJobCancellation
{
    [ThreadStatic] private static CancellationToken current;
    internal static CancellationToken Current=>current;
    internal static void Checkpoint()=>current.ThrowIfCancellationRequested();
    internal static IDisposable Enter(CancellationToken token)
    {
        var previous=current;current=token;return new Scope(previous);
    }
    private sealed class Scope(CancellationToken previous):IDisposable
    {
        public void Dispose()=>current=previous;
    }
}
