using Godot;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using PredatorIsle.Terrain;

namespace PredatorIsle.Checks;

internal static class TerrainFramePacingChecks
{
    internal static void Run(Action<bool,string> require,Resource terrainSettings)
    {
        CaveFastPathChecks.Run(require);
        using var settings=new TerrainRingSettings{maximum_workers=4,upload_budget_ms=1.5,adaptive_budgets=true};
        var budget=new TerrainRingBudget(settings,4);
        require(budget.WorkerAllowance==2,"Adaptive generation failed to reserve render/physics CPU headroom");
        for(int i=0;i<90;i++)budget.Observe(1.0/30,3,settings);
        require(budget.WorkerAllowance==1&&budget.UploadMilliseconds>=.25&&budget.UploadMilliseconds<1.5,
            "Frame pressure failed to reduce generation without stopping it");
        for(int i=0;i<600;i++)budget.Observe(1.0/60,.1,settings);
        require(budget.WorkerAllowance==2&&budget.UploadMilliseconds<=1.5,
            "Healthy frames failed to restore the available worker allowance");
        settings.adaptive_budgets=false;
        budget.Observe(.2,100,settings);
        require(budget.WorkerAllowance==4&&budget.UploadMilliseconds==1.5,"Explicit fixed budget was overridden");
        settings.adaptive_budgets=true;
        var startup=new TerrainRingBudget(settings,4);
        for(int i=0;i<120;i++)startup.Observe(1.0/20,6,settings,true);
        require(startup.WorkerAllowance==2,"Initial coverage was starved by slow rendering despite spare worker cores");
        for(int i=0;i<120;i++)startup.Observe(1.0/20,6,settings);
        require(startup.WorkerAllowance==1,"Startup floor did not release after coverage");
        var gate=new TerrainFrameGate();
        require(gate.TryAcquire(1)&&!gate.TryAcquire(1)&&gate.TryAcquire(2),
            "Independent numerical GPU services exceeded one operation in a frame");
        gate.Report(12);
        require(!gate.AllowSubmission&&!gate.TryAcquire(3)&&gate.PressurePauses>0&&gate.Operations==2,
            "Synchronous transfer pressure failed to suspend automatic GPU jobs");
        var slow=new TerrainFrameGate();
        for(int i=0;i<5;i++)slow.Observe(1.0/24);
        require(!slow.AllowSubmission,"Repeated slow render frames did not suppress numerical GPU work");

        // Run real terrain mesh builds and stitching with one available slot,
        // including camera movement and paused surface generation underground.
        var layout=new TerrainRingLayout(16,1);
        using var stream=new TerrainRingStream(new TerrainRingTopology())
            {MaximumWorkers=8,MaxStartsPerTick=1,GenerateShapeRefinement=false};
        var stopwatch=Stopwatch.StartNew();
        var plan=layout.Select(Vector2.Zero);
        stream.Request(plan,8,1);
        int peak=0,publications=0;
        void Advance(int slots)
        {
            stream.Tick(slots,()=>TerrainGpuPipelineChecks.Builder(terrainSettings));
            peak=Math.Max(peak,stream.RunningJobs);
            require(stream.RunningJobs<=1,"Near patch or stitching bypassed the shared worker limit");
            require(stream.LastError.Length==0,"Terrain frame scheduling failed: "+stream.LastError);
            if(stream.TryPrepare(out long generation,out var cut)&&cut is not null)
            {
                require(cut.Meshes.Length>0,"Streaming published an empty cut");
                require(stream.Acknowledge(generation),"Streaming could not acknowledge a current cut");
                publications++;
            }
        }
        while(!stream.IsCoverageComplete&&stopwatch.Elapsed.TotalSeconds<40){Advance(1);Thread.Sleep(1);}
        require(stream.IsCoverageComplete,"One-slot generation did not finish the initial terrain");
        stream.Request(layout.Select(new Vector2(32,0)),8,1);
        stream.FollowCamera(new Vector2(32,0),true,new Vector2(50,0));
        Advance(1);
        while(stream.RunningJobs>0&&stopwatch.Elapsed.TotalSeconds<60){Advance(0);Thread.Sleep(1);}
        require(stream.RunningJobs==0,"Paused surface work kept occupied slots after completion");
        while(!stream.IsCoverageComplete&&stopwatch.Elapsed.TotalSeconds<85){Advance(1);Thread.Sleep(1);}
        require(stream.IsCoverageComplete&&publications>=2&&peak==1,
            "One-slot terrain failed to resume and finish after cave entry");
        GD.Print($"Frame pacing native checks: peak_workers={peak} publications={publications}, elapsed_ms={stopwatch.ElapsedMilliseconds}");
    }
}
