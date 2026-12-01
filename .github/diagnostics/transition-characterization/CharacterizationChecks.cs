using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using PredatorIsle.Terrain;

// Pure scalar/counter, lifecycle and bound checks. No Godot, native child,
// forced collection, generated terrain or performance acceptance threshold.
internal static class CharacterizationChecks
{
    internal static int Run()
    {
        int checks=0;
        void Require(bool value,string name){checks++;if(!value)throw new InvalidOperationException("Characterization control: "+name);}
        var first=new TerrainWorkCharacterization.Stamp(100,7,1000,500,10,1,2,3,4);
        var last=new TerrainWorkCharacterization.Stamp(200,7,1200,800,30,2,2,4,5);
        var metric=new TerrainWorkCharacterization.Metric();metric.Add(first,last);
        Require(metric.Calls==1&&metric.WallTicks==100&&metric.CpuTicks==200&&metric.CpuSamples==1,"Same-thread CPU delta");
        Require(metric.AllocatedBytes==300&&metric.AllocationSamples==1,"Same-thread allocation delta");
        Require(metric.GlobalPauseTicks==20&&metric.GlobalGen0==1&&metric.GlobalGen1==0&&metric.GlobalGen2==1,"Explicit overlapping global GC deltas");
        Require(metric.CounterReadCalls==2&&metric.CounterReadWallTicks==9,"Endpoint overhead fields");
        var migrated=new TerrainWorkCharacterization.Metric();migrated.Add(first,last with{Thread=8});
        Require(migrated.ThreadChanges==1&&migrated.CpuSamples==0&&migrated.CpuUnavailable==1&&migrated.CpuTicks==0,"Thread migration never yields CPU");
        Require(migrated.AllocationSamples==0&&migrated.AllocationUnavailable==1&&migrated.AllocatedBytes==0,"Thread migration never yields allocation");
        var unavailable=new TerrainWorkCharacterization.Metric();unavailable.Add(first with{CpuTicks=-1},last with{CpuTicks=-1});
        Require(unavailable.CpuSamples==0&&unavailable.CpuUnavailable==1&&unavailable.AllocationSamples==1,"Unsupported CPU leaves allocation independent");
        var backwards=new TerrainWorkCharacterization.Metric();backwards.Add(first,last with{Clock=50,CpuTicks=900,Allocated=400,PauseTicks=5,Gen0=0});
        Require(backwards.InvalidWallIntervals==1&&backwards.WallTicks==0,"Reversed wall endpoints are explicit");
        Require(backwards.CpuUnavailable==1&&backwards.AllocationUnavailable==1,"Counter regression is not a negative valid sample");
        Require(backwards.GlobalPauseTicks==0&&backwards.GlobalGen0==0,"Global counter regression does not create negative attributed work");
        metric.Merge(migrated);metric.Merge(unavailable);metric.Merge(backwards);
        Require(metric.Calls==4&&metric.CpuSamples==1&&metric.CpuUnavailable==3&&metric.ThreadChanges==1,"Merge preserves sample denominators");
        Require(metric.MaximumWallTicks==100&&metric.MaximumCpuTicks==200&&metric.InvalidWallIntervals==1,"Merge retains maxima and invalid count");
        Require(TerrainWorkCharacterization.PhaseNames.Length==(int)TerrainWorkCharacterization.Phase.Count,"Fixed phase labels match storage");

        var capture=new TerrainWorkCharacterization();
        var outer=capture.QueuePublication(1,1,3);
        using(outer.BeginPublication())
        {
            using(TerrainWorkCharacterization.MeasurePublication(TerrainWorkCharacterization.Phase.Stitch)){}
            var inner=capture.QueuePublication(1,1,2);
            using(inner.BeginPublication())
            {
                TerrainWorkCharacterization.Witness(false,2,80);
                using(TerrainWorkCharacterization.MeasurePublication(TerrainWorkCharacterization.Phase.NormalizeBoundaries)){}
            }
            Require(inner.EdgeWitnessCopies==1&&inner.EdgeWitnessSamples==2&&inner.EdgeWitnessBytes==80,"Witness counts bind to current publication");
            Require(outer.EdgeWitnessCopies==0,"Nested observation does not enter previous publication");
            TerrainWorkCharacterization.Witness(true,3,120);
            Require(outer.BoundaryWitnessCopies==1&&outer.BoundaryWitnessSamples==3,"Nested scope restores previous publication");
            Require(inner.Metrics[(int)TerrainWorkCharacterization.Phase.NormalizeBoundaries].Calls==1,"Nested phase closes");
        }
        Require(outer.Metrics[(int)TerrainWorkCharacterization.Phase.PublicationTask].Calls==1&&outer.Metrics[(int)TerrainWorkCharacterization.Phase.Stitch].Calls==1,"Inclusive phase calls are separate");
        long before=outer.EdgeWitnessCopies;
        TerrainWorkCharacterization.Witness(false,9,360);
        Require(outer.EdgeWitnessCopies==before,"Publication thread local is cleared after return");
        try{using(outer.BeginPublication()){throw new OperationCanceledException("control");}}
        catch(OperationCanceledException){}
        before=outer.BoundaryWitnessCopies;TerrainWorkCharacterization.Witness(true,9,360);
        Require(outer.BoundaryWitnessCopies==before,"Publication thread local is cleared after cancellation");

        var job=capture.QueueTerrain(2,1,-2,3,1,16);
        using(job.EnterTask())
        using(job.BeginNumerical())
        {
            job.MarkStage("surface samples");
            job.MarkStage("filtered normals");
            job.MarkStage("complete");
        }
        Require(job.TaskEntry>0&&job.TaskEnd>=job.TaskEntry&&job.NumericalStart>0&&job.NumericalEnd>=job.NumericalStart,"Numeric lifetime/synchronous endpoints");
        Require(job.Metrics[(int)TerrainWorkCharacterization.Phase.NumericalSynchronous].Calls==1,"Whole synchronous numerical interval");
        Require(job.Metrics[(int)TerrainWorkCharacterization.Phase.SurfaceSamples].Calls==1&&job.Metrics[(int)TerrainWorkCharacterization.Phase.FilteredNormals].Calls==1,"Existing stage boundaries are recorded once");
        Require(job.CounterReads>0&&job.CounterReadWallTicks>=0,"Unique scalar read counters");
        job.Collected(false);job.QueueNative();using(job.BeginNative()){}job.Collected(true);job.Admitted();
        Require(job.FirstCollected>0&&job.NativeEntry>=job.NativeQueued&&job.NativeEnd>=job.NativeEntry&&job.FinalCollected>=job.NativeEnd,"Separate native preparation and collection endpoints");
        Require(job.ReadyAdmitted>=job.FinalCollected,"Ready admission follows native/main collection");
        capture.Complete(job,"completed");capture.Complete(job,"completed");

        var writer=new StringWriter();TextWriter saved=Console.Out;
        try
        {
            Console.SetOut(writer);
            capture.Observe(1000,2,1,3,3,3,0,false,1,2,3,-1,-1,-1);
            capture.Observe(1100,2,1,3,3,3,0,false,1,2,3,-1,-1,-1,final:true);
            capture.Observe(1200,2,1,3,3,3,0,false,1,2,3,-1,-1,-1,final:true);
        }
        finally{Console.SetOut(saved);}
        JsonObject[] rows=Rows(writer.ToString());
        Require(rows.Length==2,"One final flush, no post-close duplicate");
        Require((long)rows[0]["completed_terrain_observations"]! ==1,"Repeated completion is idempotent");
        Require((string)rows[0]["phase"]! =="progress_query"&&(string)rows[1]["phase"]! =="shutdown_after_joins","Workload and teardown remain distinct");
        Require(!(bool)rows[0]["cache_cumulative"]!["exact_cache_counters_available"]!,"Absent baseline exact-cache counters are explicit");
        Require(rows[0]["publication_rows"]!.AsArray().Count==0&&rows[0]["worst_terrain_rows"]!.AsArray().Count==0,"Progress records omit growing histories");
        Require(rows[1]["worst_terrain_rows"]!.AsArray().Count==1,"Final row carries bounded scalar terrain observations");
        var unobserved=rows[1]["worst_terrain_rows"]![0]!.AsObject();
        Require(!(bool)unobserved["cache_observed"]!&&!(bool)unobserved["cache_cumulative"]!["exact_cache_counters_available"]!,
            "Unobserved numerical work never invents exact-cache availability");
        Require((long)unobserved["cache_cumulative"]!["exact_edge_hits"]! ==-1&&
            (long)unobserved["cache_cumulative"]!["exact_boundary_hits"]! ==-1&&
            (long)unobserved["cache_cumulative"]!["witness_payload_bytes"]! ==-1,
            "Unobserved exact-cache counters remain explicitly unavailable");

        var bounded=new TerrainWorkCharacterization();
        for(int i=0;i<300;i++)bounded.Complete(bounded.QueuePublication(i,1,1),"cancelled_before_entry");
        for(int i=0;i<50;i++)bounded.Complete(bounded.QueueTerrain(i,1,i,0,0,1),"cancelled_before_entry");
        writer=new StringWriter();saved=Console.Out;
        try
        {
            Console.SetOut(writer);
            for(int i=0;i<130;i++)bounded.Observe(i,1,1,1,0,0,0,false,0,0,0,0,0,0);
            bounded.Observe(200,1,1,1,0,0,0,false,0,0,0,0,0,0,final:true);
        }
        finally{Console.SetOut(saved);}
        rows=Rows(writer.ToString());var terminal=rows[^1];var bounds=terminal["bounds"]!.AsObject();
        Require(rows.Length==TerrainWorkCharacterization.MaximumSnapshots,"Snapshot count is bounded including final");
        Require((long)bounds["snapshot_omissions"]! ==3,"Capped progress observations report every omission");
        Require(terminal["publication_rows"]!.AsArray().Count==256&&(long)bounds["publication_omissions"]! ==44,"Publication records cap with omission count");
        Require(terminal["worst_terrain_rows"]!.AsArray().Count==32&&(long)bounds["terrain_rows_omitted_from_worst_set"]! ==18,"Worst terrain rows cap with explicit omission");
        Require((long)terminal["endpoint_availability"]!["publication_without_task_entry"]! ==300,"Cancelled before entry is visible");
        Require((long)terminal["endpoint_availability"]!["terrain_without_task_entry"]! ==50,"Unstarted terrain is visible");
        Require((long)terminal["timings"]!["terrain_queue_to_entry"]!["missing_endpoint_count"]! ==50,"Missing endpoints are not valid zero queue waits");
        Require(rows.All(row=>row["incomplete"] is null),"Bounded representative report fits its one MiB serialization cap");
        Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(new{passed=true,checks,
            scope="Pure scalar/lifecycle/bound controls; no native engine, terrain product, wall-speed assertion or performance acceptance."}));
        return 0;

        static JsonObject[] Rows(string output)=>output.Split('\n',StringSplitOptions.RemoveEmptyEntries)
            .Select(line=>line.TrimEnd('\r')).Select(line=>
            {
                if(!line.StartsWith(TerrainWorkCharacterization.Prefix,StringComparison.Ordinal))throw new InvalidOperationException("Unexpected diagnostic line.");
                return JsonNode.Parse(line[TerrainWorkCharacterization.Prefix.Length..])!.AsObject();
            }).ToArray();
    }
}
