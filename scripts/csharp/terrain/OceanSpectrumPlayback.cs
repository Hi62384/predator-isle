using Godot;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;

namespace PredatorIsle.Terrain;

/// <summary>One numerical worker, reusable staging storage and two GPU
/// snapshots. Main-thread publication interpolates complete spectra; no
/// partial-band updates, readbacks, or queued work proportional to frames.</summary>
internal sealed class OceanSpectrumPlayback : IDisposable
{
    internal const double StepSeconds=.125;
    private static readonly string[] Names={"swell","wind","chop"};
    private readonly OceanSpectrumSolver solver=new();
    private readonly byte[][] staging=OceanSpectrumSolver.AllocateFrame();
    private readonly ImageTexture?[][] textures={new ImageTexture?[3],new ImageTexture?[3]};
    private readonly List<ShaderMaterial> consumers=new(5);
    private Task<double>? pending;
    private double requested,fromTime,toTime,playbackTime;
    private int currentSlot;
    private bool initialized,disposed,faulted;
    internal bool Ready=>initialized;
    internal double LastSolveMilliseconds{get;private set;}
    internal int PublishedFrames{get;private set;}
    internal double Time=>playbackTime;

    internal void Attach(ShaderMaterial material)
    {
        ObjectDisposedException.ThrowIf(disposed,this);
        if(consumers.Contains(material))return;
        consumers.Add(material);
        if(initialized)Bind(material,Fraction());
    }
    private void Request(double time)
    {
        if(pending is not null)throw new InvalidOperationException("Ocean FFT already owns the staging buffer.");
        requested=time;
        pending=Task.Run(()=>
        {
            var clock=Stopwatch.StartNew();
            solver.Compute(time,staging);
            return clock.Elapsed.TotalMilliseconds;
        });
    }
    private void Upload(int slot)
    {
        for(int i=0;i<OceanSpectrumSolver.BandCount;i++)
        {
            int n=OceanSpectrumSolver.Spec(i).Size;
            using var image=Image.CreateFromData(n,n,true,Image.Format.Rgbaf,staging[i]);
            if(textures[slot][i] is {} texture)texture.Update(image);
            else textures[slot][i]=ImageTexture.CreateFromImage(image);
        }
        PublishedFrames++;
    }
    private float Fraction()=>toTime>fromTime?
        (float)Math.Clamp((playbackTime-fromTime)/(toTime-fromTime),0,1):0;
    private void Bind(ShaderMaterial material,float fraction)
    {
        if(!GodotObject.IsInstanceValid(material))return;
        for(int i=0;i<Names.Length;i++)
        {
            material.SetShaderParameter("ocean_spectral_"+Names[i],textures[currentSlot][i]!);
            material.SetShaderParameter("ocean_spectral_next_"+Names[i],textures[1-currentSlot][i]!);
        }
        material.SetShaderParameter("ocean_spectrum_enabled",true);
        material.SetShaderParameter("ocean_spectrum_dynamic",true);
        material.SetShaderParameter("ocean_spectrum_mix",fraction);
    }
    private void BindAll()
    {
        float fraction=Fraction();
        foreach(var material in consumers)Bind(material,fraction);
    }

    // Explicit deterministic fixtures use the same physical spectrum as
    // gameplay rather than the old static scrolling maps.
    internal void Seek(double time)
    {
        ObjectDisposedException.ThrowIf(disposed,this);
        if(pending is not null)throw new InvalidOperationException("Cannot seek during asynchronous ocean evolution.");
        var timer=Stopwatch.StartNew();solver.Compute(time,staging);
        LastSolveMilliseconds=timer.Elapsed.TotalMilliseconds;
        // A seek invalidates both interpolation endpoints. Retaining an
        // earlier inactive texture would blend a pre-seek frame into the
        // next live update and create an abrupt change in wave geometry.
        Upload(0);
        Upload(1);
        currentSlot=0;
        initialized=true;
        fromTime=toTime=playbackTime=time;
        // Both endpoints now contain exactly the requested spectral frame.
        BindAll();
    }

    internal void Advance(double delta,double startTime=0)
    {
        if(disposed||faulted||!double.IsFinite(delta)||delta<=0)return;
        try
        {
            if(!initialized)
            {
                if(pending is null){Request(Math.Max(0,startTime));return;}
                if(!pending.IsCompleted)return;
                LastSolveMilliseconds=pending.GetAwaiter().GetResult();pending=null;
                Upload(0);Upload(1);initialized=true;
                fromTime=toTime=playbackTime=requested;
                BindAll();Request(toTime+StepSeconds);
                return;
            }
            if(pending is null)Request(toTime+StepSeconds);
            // If the numerical worker misses its deadline, hold the final
            // available sample rather than jumping to an uncomputed time.
            // No backlog and no abrupt catch-up of foam or displacements.
            double desiredTime=playbackTime+Math.Min(delta,.25);
            if(desiredTime>=toTime&&pending is {IsCompleted:true})
            {
                LastSolveMilliseconds=pending.GetAwaiter().GetResult();pending=null;
                // The pending buffer represents requested (the NEXT frame).
                // Publish it into the previously-current slot, then switch so
                // currentSlot stays the earlier endpoint of interpolation.
                int old=currentSlot;
                Upload(old);
                currentSlot=1-currentSlot;
                fromTime=toTime;toTime=requested;
                // Retain the fractional frame remainder instead of losing
                // up to one render tick at every 125ms boundary.
                playbackTime=Math.Min(desiredTime,toTime);
                BindAll();Request(toTime+StepSeconds);
            }
            else playbackTime=Math.Min(desiredTime,toTime);
            float fraction=Fraction();
            foreach(var material in consumers)
                if(GodotObject.IsInstanceValid(material))material.SetShaderParameter("ocean_spectrum_mix",fraction);
        }
        catch(Exception error)
        {
            faulted=true;
            GD.PushError("Ocean spectral worker failed: "+error);
        }
    }
    public void Dispose()
    {
        if(disposed)return;
        disposed=true;
        // The bounded pure CPU worker does not wait for the render thread.
        // Retire it before releasing any owning scene resources.
        try{pending?.GetAwaiter().GetResult();}catch(Exception){/* Already reported by Advance, if observed. */}
        pending=null;
        consumers.Clear();
        foreach(var slot in textures)foreach(var texture in slot)texture?.Dispose();
    }
}
