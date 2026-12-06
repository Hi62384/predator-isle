using Godot;
using System;

namespace PredatorIsle.Caves;

/// <summary>One publication allowance shared by entrance and interior work in a process frame.</summary>
internal sealed class CavePublicationBudget
{
    private ulong frame=ulong.MaxValue,spent;
    internal ulong Remaining(ulong currentFrame,ulong allowance)
    {
        if(frame!=currentFrame){frame=currentFrame;spent=0;}
        return spent>=allowance?0:allowance-spent;
    }
    internal void Charge(ulong currentFrame,ulong microseconds)
    {
        if(frame!=currentFrame){frame=currentFrame;spent=0;}
        spent=ulong.MaxValue-spent<microseconds?ulong.MaxValue:spent+microseconds;
    }
    internal Slice Begin(double milliseconds,bool unrestricted=false)
    {
        ulong current=Engine.GetProcessFrames(),start=Time.GetTicksUsec();
        ulong remaining=Remaining(current,(ulong)Math.Clamp(milliseconds*1000,0,1_000_000));
        return new(unrestricted?null:this,current,start,unrestricted?ulong.MaxValue:start+remaining);
    }
    internal readonly struct Slice(CavePublicationBudget? owner,ulong frame,ulong started,ulong deadline):IDisposable
    {
        internal ulong Started=>started;
        internal ulong Deadline=>deadline;
        internal bool Available=>deadline>started;
        public void Dispose()=>owner?.Charge(frame,Time.GetTicksUsec()-started);
    }
}
