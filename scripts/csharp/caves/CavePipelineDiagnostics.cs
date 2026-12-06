using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using PredatorIsle.Terrain;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Caves;

/// <summary>Opt-in fixed-capacity timeline. Normal gameplay does not allocate diagnostic records.</summary>
internal sealed class CavePipelineDiagnostics
{
    private readonly record struct Sample(ulong At,string Operation,double Milliseconds,Vector3I Cell,long Bytes);
    private readonly Sample[] samples=new Sample[512];
    private readonly double[] frames=new double[1800];
    private readonly double[] mainThreadCpu=new double[1800];
    private readonly double[] renderCpu=new double[1800],renderGpu=new double[1800],processCpu=new double[1800];
    private readonly D?[] completedCells=new D?[128];
    private readonly D?[] completedJobs=new D?[128];
    private int cursor,count,frameCursor,frameCount;
    private int cellCursor,cellCount;
    private int jobCursor,jobCount;
    private int renderCursor,renderCount;
    private ulong previousFrame;
    private long previousCollections;
    private long previousThreadTicks=-1;
    private int mainThreadCursor,mainThreadCount;
    private double previousGcPause,gcPauseMilliseconds;
    internal bool Enabled {get;set;}
    internal void Frame(ulong now)
    {
        if(!Enabled){previousFrame=0;previousThreadTicks=-1;return;}
        long threadTicks=TerrainThreadCpuClock.ReadTicks();
        long collections=GC.CollectionCount(0)+GC.CollectionCount(1)+GC.CollectionCount(2);
        double gcPause=GC.GetTotalPauseDuration().TotalMilliseconds;
        if(previousFrame==0){previousCollections=collections;previousGcPause=gcPause;}
        if(previousFrame>0&&now>previousFrame)
        {
            double milliseconds=(now-previousFrame)/1000.0;
            frames[frameCursor]=milliseconds;frameCursor=(frameCursor+1)%frames.Length;frameCount=Math.Min(frameCount+1,frames.Length);
            if(milliseconds>33.334)Record("frame_spike",milliseconds);
        }
        if(previousThreadTicks>=0&&threadTicks>=previousThreadTicks)
        {
            mainThreadCpu[mainThreadCursor]=(threadTicks-previousThreadTicks)/(double)TimeSpan.TicksPerMillisecond;
            mainThreadCursor=(mainThreadCursor+1)%mainThreadCpu.Length;mainThreadCount=Math.Min(mainThreadCount+1,mainThreadCpu.Length);
        }
        previousThreadTicks=threadTicks;
        previousFrame=now;
        if(collections!=previousCollections){Record("garbage_collection_count",0,default,collections-previousCollections);previousCollections=collections;}
        if(gcPause>previousGcPause){double elapsed=gcPause-previousGcPause;gcPauseMilliseconds+=elapsed;Record("garbage_collection_pause",elapsed);}
        previousGcPause=gcPause;
    }
    internal void Record(string operation,double milliseconds,Vector3I cell=default,long bytes=0)
    {
        if(!Enabled)return;
        samples[cursor]=new(Time.GetTicksUsec(),operation,milliseconds,cell,bytes);
        cursor=(cursor+1)%samples.Length;count=Math.Min(count+1,samples.Length);
    }
    internal void CompletedCell(Vector3I cell,D product,double totalMilliseconds)
    {
        if(!Enabled)return;
        var record=product.TryGetValue("generation",out var generation)?generation.AsGodotDictionary().Duplicate():new D{["backend"]="CPU"};
        record["cell"]=new A{cell.X,cell.Y,cell.Z};record["at_usec"]=Time.GetTicksUsec();record["job_and_collection_ms"]=totalMilliseconds;
        record["payload_bytes"]=product.TryGetValue("payload_bytes",out var bytes)?bytes:0L;
        completedCells[cellCursor]=record;cellCursor=(cellCursor+1)%completedCells.Length;cellCount=Math.Min(cellCount+1,completedCells.Length);
    }
    internal void CompletedJob(string kind,Vector3I cell,D product)
    {
        if(!Enabled||!product.TryGetValue("worker_profile",out var raw))return;
        var record=raw.AsGodotDictionary().Duplicate();
        ulong completed=record["completed_usec"].AsUInt64(),now=Time.GetTicksUsec();
        record["kind"]=kind;record["cell"]=new A{cell.X,cell.Y,cell.Z};
        record["collection_wait_ms"]=(now>=completed?now-completed:0)/1000.0;
        completedJobs[jobCursor]=record;jobCursor=(jobCursor+1)%completedJobs.Length;jobCount=Math.Min(jobCount+1,completedJobs.Length);
    }
    internal void RenderFrame(double cpuMilliseconds,double gpuMilliseconds,double processMilliseconds)
    {
        if(!Enabled)return;
        renderCpu[renderCursor]=cpuMilliseconds;renderGpu[renderCursor]=gpuMilliseconds;processCpu[renderCursor]=processMilliseconds;
        renderCursor=(renderCursor+1)%renderCpu.Length;renderCount=Math.Min(renderCount+1,renderCpu.Length);
    }
    private D RenderStatistics(double[] source,int? sampleCount=null)
    {
        var values=source.Take(sampleCount??renderCount).OrderBy(value=>value).ToArray();
        double Percentile(double q)=>values.Length==0?0:values[Math.Clamp((int)Math.Ceiling(values.Length*q)-1,0,values.Length-1)];
        return new(){["samples"]=values.Length,["p50_ms"]=Percentile(.5),["p95_ms"]=Percentile(.95),["p99_ms"]=Percentile(.99),
            ["worst_ms"]=Percentile(1),["timer_returned_values"]=values.Any(value=>value>0)};
    }
    internal D Snapshot()
    {
        var values=frames.Take(frameCount).OrderBy(v=>v).ToArray();
        double Percentile(double p)=>values.Length==0?0:values[Math.Clamp((int)Math.Ceiling(values.Length*p)-1,0,values.Length-1)];
        var timeline=new A();
        for(int index=0;index<count;index++)
        {
            var sample=samples[(cursor-count+index+samples.Length)%samples.Length];
            timeline.Add(new D{["at_usec"]=sample.At,["operation"]=sample.Operation,["milliseconds"]=sample.Milliseconds,
                ["cell"]=new A{sample.Cell.X,sample.Cell.Y,sample.Cell.Z},["bytes_or_count"]=sample.Bytes});
        }
        var cells=new A();
        for(int index=0;index<cellCount;index++)cells.Add(completedCells[(cellCursor-cellCount+index+completedCells.Length)%completedCells.Length]!);
        var jobs=new A();
        for(int index=0;index<jobCount;index++)jobs.Add(completedJobs[(jobCursor-jobCount+index+completedJobs.Length)%completedJobs.Length]!);
        return new(){["enabled"]=Enabled,["frame_samples"]=frameCount,["frame_p50_ms"]=Percentile(.5),
            ["frame_p95_ms"]=Percentile(.95),["frame_p99_ms"]=Percentile(.99),["worst_frame_ms"]=Percentile(1),
            ["managed_bytes"]=GC.GetTotalMemory(false),["godot_static_bytes"]=OS.GetStaticMemoryUsage(),
            ["main_thread_cpu"]=RenderStatistics(mainThreadCpu,mainThreadCount),["thread_cpu_clock"]=TerrainThreadCpuClock.Source,
            ["gc_pause_ms_while_observed"]=gcPauseMilliseconds,
            ["timeline"]=timeline,["timeline_capacity"]=samples.Length,["completed_cells"]=cells,["completed_cell_capacity"]=completedCells.Length,
            ["completed_workers"]=jobs,["completed_worker_capacity"]=completedJobs.Length,
            ["viewport_render_cpu"]=RenderStatistics(renderCpu),["viewport_render_gpu"]=RenderStatistics(renderGpu),
            ["engine_process_elapsed"]=RenderStatistics(processCpu)};
    }
}
