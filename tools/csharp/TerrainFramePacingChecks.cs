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
    private static void CheckPreviewKnots(Action<bool,string> require)
    {
        var topology=new TerrainRingTopology();
        var random=new Random(73921);
        int comparisons=0;
        foreach(int resolution in new[]{1,8,12,17,64,128,256})
        foreach(bool thirds in new[]{false,true})
        {
            var grid=topology.Get(resolution,thirds,TerrainRingLayout.Mask.None);
            var axis=grid.Axis.Span;
            for(int i=0;i<96;i++)
            {
                double unit=new[]{.5,1.0/3,9.0,81.0}[i%4];
                double origin=i%2==0?-12345.125:987654.5;
                double fixedAxis=random.NextDouble()*grid.Denominator;
                double start=origin+(random.NextDouble()*1.2-.1)*grid.Denominator*unit;
                if(i%4==0)start=origin+axis[i%axis.Length]*unit;
                double end=start+unit*(i%3==0?grid.Denominator:1+random.NextDouble()*12);
                int k=axis.BinarySearch((int)Math.Floor(fixedAxis));
                k=Math.Clamp(k<0?~k-1:k,0,axis.Length-2);
                double fraction=Math.Clamp((fixedAxis-axis[k])/(axis[k+1]-axis[k]),0,1);
                var expected=new SortedSet<double>{start,end};
                for(int station=0;station<axis.Length-1;station++)
                {
                    double edge=origin+axis[station]*unit;
                    double diagonal=edge+(1-fraction)*(axis[station+1]-axis[station])*unit;
                    if(edge>start&&edge<end)expected.Add(edge);
                    if(diagonal>start&&diagonal<end)expected.Add(diagonal);
                }
                var actual=new SortedSet<double>{start,end};
                ChunkTerrain.AddPreviewKnots(actual,axis,unit,origin,fixedAxis,start,end);
                require(expected.SetEquals(actual),"Bounded preview knot search changed a seam");
                comparisons++;
            }
        }
        GD.Print($"Preview seam knot parity: {comparisons} exact comparisons");
    }

    internal static void Run(Action<bool,string> require,Resource terrainSettings)
    {
        CaveFastPathChecks.Run(require);
        CheckPreviewKnots(require);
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
        long stableGeneration=stream.Generation;
        foreach(float x in new[]{-15f,-.1f,0f,15.9f,16f,31.9f,0f})
        {
            var position=new Vector2(x,0);
            require(!layout.NeedsUpdate(position,stream.Requested),"Protected movement requested a new ring");
            Advance(1);
            require(stream.Generation==stableGeneration&&stream.RunningJobs==0,"Protected movement started work");
        }
        var trigger=new Vector2(32,0);
        require(layout.NeedsUpdate(trigger,stream.Requested),"Layer three failed to trigger a recenter");
        var replacement=layout.Select(trigger,stream.Requested);
        require(stream.Request(replacement,8,1),"Layer-three request was not accepted");
        require(!layout.NeedsUpdate(trigger,stream.Requested)&&!stream.Request(replacement,8,1),
            "Pending replacement was requested twice");
        Advance(1);
        while(stream.RunningJobs>0&&stopwatch.Elapsed.TotalSeconds<60){Advance(0);Thread.Sleep(1);}
        require(stream.RunningJobs==0,"Paused surface work kept occupied slots after completion");
        while(!stream.IsCoverageComplete&&stopwatch.Elapsed.TotalSeconds<85){Advance(1);Thread.Sleep(1);}
        require(stream.IsCoverageComplete&&publications>=2&&peak==1,
            "One-slot terrain failed to resume and finish after cave entry");
        GD.Print($"Frame pacing native checks: peak_workers={peak} publications={publications}, elapsed_ms={stopwatch.ElapsedMilliseconds}");
    }
}
