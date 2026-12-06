using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Caves;

/// <summary>Opt-in fixed-capacity timeline. Normal gameplay does not allocate diagnostic records.</summary>
internal sealed class CavePipelineDiagnostics
{
    private readonly record struct Sample(ulong At,string Operation,double Milliseconds,Vector3I Cell,long Bytes);
    private readonly Sample[] samples=new Sample[512];
    private readonly double[] frames=new double[1800];
    private int cursor,count,frameCursor,frameCount;
    private ulong previousFrame;
    private long previousCollections;
    internal bool Enabled {get;set;}
    internal void Frame(ulong now)
    {
        if(!Enabled){previousFrame=0;return;}
        if(previousFrame>0&&now>previousFrame)
        {
            double milliseconds=(now-previousFrame)/1000.0;
            frames[frameCursor]=milliseconds;frameCursor=(frameCursor+1)%frames.Length;frameCount=Math.Min(frameCount+1,frames.Length);
            if(milliseconds>33.334)Record("frame_spike",milliseconds);
        }
        previousFrame=now;
        long collections=GC.CollectionCount(0)+GC.CollectionCount(1)+GC.CollectionCount(2);
        if(collections!=previousCollections){Record("garbage_collection_count",0,default,collections-previousCollections);previousCollections=collections;}
    }
    internal void Record(string operation,double milliseconds,Vector3I cell=default,long bytes=0)
    {
        if(!Enabled)return;
        samples[cursor]=new(Time.GetTicksUsec(),operation,milliseconds,cell,bytes);
        cursor=(cursor+1)%samples.Length;count=Math.Min(count+1,samples.Length);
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
        return new(){["enabled"]=Enabled,["frame_samples"]=frameCount,["frame_p50_ms"]=Percentile(.5),
            ["frame_p95_ms"]=Percentile(.95),["frame_p99_ms"]=Percentile(.99),["worst_frame_ms"]=Percentile(1),
            ["managed_bytes"]=GC.GetTotalMemory(false),["godot_static_bytes"]=OS.GetStaticMemoryUsage(),
            ["timeline"]=timeline,["timeline_capacity"]=samples.Length};
    }
}
