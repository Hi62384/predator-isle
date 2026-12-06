using Godot;
using System;
using PredatorIsle.Terrain;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Caves;

/// <summary>Opt-in measurements of one synchronous worker phase. A measurement
/// must finish on its starting thread; GPU waits are never charged as CPU.</summary>
internal readonly struct CaveWorkerMeasurement
{
    private readonly bool enabled;
    private readonly int thread;
    private readonly long cpu,allocated;
    internal CaveWorkerMeasurement(bool capture)
    {
        enabled=capture;thread=capture?System.Environment.CurrentManagedThreadId:0;
        cpu=capture?TerrainThreadCpuClock.ReadTicks():-1;
        allocated=capture?GC.GetAllocatedBytesForCurrentThread():0;
    }
    internal void Write(D? report,string stage)
    {
        if(!enabled||report is null)return;
        if(thread!=System.Environment.CurrentManagedThreadId)throw new InvalidOperationException("A cave worker measurement crossed threads");
        long end=TerrainThreadCpuClock.ReadTicks();
        long bytes=GC.GetAllocatedBytesForCurrentThread()-allocated;
        report[stage+"_worker_cpu_ms"]=cpu>=0&&end>=cpu?Variant.From((end-cpu)/(double)TimeSpan.TicksPerMillisecond):default;
        report[stage+"_managed_allocated_bytes"]=Math.Max(0,bytes);
        report["worker_cpu_clock_source"]=TerrainThreadCpuClock.Source;
    }
}
