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
        var budget=new TerrainRingBudget(settings);
        foreach(bool adaptive in new[]{true,false})
        {
            settings.adaptive_budgets=adaptive;
            foreach(bool startup in new[]{true,false})
            {
                for(int i=0;i<300;i++)
                {
                    budget.Observe(i%3==0?.2:1.0/15,18,settings,startup);
                    require(budget.WorkerAllowance==4&&budget.UploadMilliseconds==1.5,
                        "Slow rendering reduced generation throughput");
                }
            }
        }
        settings.maximum_workers=6;settings.upload_budget_ms=2;
        budget.Observe(.2,100,settings);
        require(budget.WorkerAllowance==6&&budget.UploadMilliseconds==2,
            "Throughput budget did not honor configured worker count");
        // A live stream must fill its configured lanes in the same tick,
        // even if the renderer just reported a very slow frame.
        using(var parallel=new TerrainRingStream(new TerrainRingTopology())
            {MaximumWorkers=4,ConcurrentPublication=true,GenerateShapeRefinement=false})
        {
            parallel.Request(new TerrainRingLayout(16,1).Select(Vector2.Zero),8,1);
            parallel.Tick(4,()=>TerrainGpuPipelineChecks.Builder(terrainSettings));
            require(parallel.NumericalJobs==4,"Available numerical workers were not filled");
        }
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
