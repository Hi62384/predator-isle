using System;
using System.Diagnostics;
using System.Threading;

namespace PredatorIsle.Terrain;

/// <summary>One admission controller for all automatic numerical GPU jobs
/// in the world. A GPU transfer can synchronously stall even after FramePostDraw.
/// Prefer CPU generation on a worker when measured graphics headroom is absent.</summary>
internal sealed class TerrainFrameGate
{
    private long pausedUntil;
    private long lastOperationFrame=-1;
    private int slowFrames;
    private double frameAverage=1.0/60;
    private long operations,deferrals,pressurePauses;
    internal bool AllowSubmission=>Stopwatch.GetTimestamp()>=Interlocked.Read(ref pausedUntil);
    internal long Operations=>Interlocked.Read(ref operations);
    internal long Deferrals=>Interlocked.Read(ref deferrals);
    internal long PressurePauses=>Interlocked.Read(ref pressurePauses);
    internal double FrameMilliseconds=>frameAverage*1000;
    internal void Observe(double seconds)
    {
        if(!double.IsFinite(seconds)||seconds<=0)return;
        seconds=Math.Min(seconds,.5);
        double weight=1-Math.Exp(-seconds/.35);
        frameAverage+=(seconds-frameAverage)*weight;
        slowFrames=seconds>1.0/43?Math.Min(slowFrames+1,8):Math.Max(0,slowFrames-1);
        if(slowFrames>=3||seconds>.075||frameAverage>1.0/42)Pause(1.5);
    }
    internal bool TryAcquire(long frame)
    {
        if(!AllowSubmission||lastOperationFrame==frame){Interlocked.Increment(ref deferrals);return false;}
        lastOperationFrame=frame;Interlocked.Increment(ref operations);return true;
    }
    internal void Report(double milliseconds)
    {
        if(double.IsFinite(milliseconds)&&milliseconds>2.5)Pause(Math.Clamp(milliseconds*.08,1.5,8));
    }
    private void Pause(double seconds)
    {
        long next=Stopwatch.GetTimestamp()+(long)(seconds*Stopwatch.Frequency);
        long previous;
        do{previous=Interlocked.Read(ref pausedUntil);if(previous>=next)return;}
        while(Interlocked.CompareExchange(ref pausedUntil,next,previous)!=previous);
        Interlocked.Increment(ref pressurePauses);
    }
}
