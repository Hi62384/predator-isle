using Godot;
using PredatorIsle.Terrain;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;
using D=Godot.Collections.Dictionary;

public partial class TerrainThroughputCheck:Node
{
    private ChunkTerrain terrain=null!;
    private Node3D camera=null!;
    private Vector3 origin;
    private ulong start,first,nearbyReady,terrainReady,cavesReady,flightStart,settledAt,nextReport;
    private int peakWorkers,peakJobs,holes,coverageSamples;
    private readonly List<double> frameTimes=new(),streamingTimes=new();
    private readonly List<double> loadingFrameTimes=new(),loadingStreamingTimes=new();
    private readonly Godot.Collections.Array loadingProgress=new();
    private readonly Dictionary<(Vector3I Key,long Source,long Generation),D> chunkLatencies=new();
    private long peakWorkingSet,allocatedAtStart;
    private double processorAtStart;
    private double lastFlightDistance;
    private int initialRequestedTiles,initialActiveTiles;
    private string label="candidate";
    public override void _Ready()
    {
        foreach(var argument in OS.GetCmdlineUserArgs())
            if(argument.StartsWith("benchmark-label=",StringComparison.Ordinal))label=argument["benchmark-label=".Length..];
        start=Time.GetTicksMsec();
        allocatedAtStart=GC.GetTotalAllocatedBytes(false);
        using(var process=Process.GetCurrentProcess())processorAtStart=process.TotalProcessorTime.TotalMilliseconds;
        var world=GD.Load<PackedScene>("res://scenes/main.tscn").Instantiate();
        terrain=world.GetNode<ChunkTerrain>("Terrain");
        terrain.ring_settings=(TerrainRingSettings)terrain.ring_settings.Duplicate();
        // Compare the actual saved view distance on both revisions rather than
        // equating an old 864 m outer tile with the new 4 km horizon.
        // The baseline fixture is copied verbatim into the earlier source tree.
        terrain.ring_settings.maximum_workers=4;
        terrain.worker_count=4;
        AddChild(world);
        camera=world.GetNode<Node3D>("FreeCamera");origin=camera.GlobalPosition;
        GD.Print("Throughput fixture: "+label+", configured render distance, 4 workers, actual configured world and cave resources");
    }
    public override void _Process(double delta)
    {
        ulong now=Time.GetTicksMsec(),elapsed=now-start;
        if(terrain.last_error.Length>0){Fail(terrain.last_error);return;}
        if(terrain._cave_streamer is null){Fail("Cave streaming missing");return;}
        var cave=terrain._cave_streamer;
        if(cave.last_error.Length>0){Fail(cave.last_error);return;}
        if(flightStart==0)
        {
            loadingFrameTimes.Add(delta*1000);
            loadingStreamingTimes.Add(terrain.LastTerrainStreamingMilliseconds);
        }
        if(terrain._active_chunks.Count>0&&first==0)first=now;
        if(nearbyReady==0&&NearbyGroundReady())nearbyReady=now;
        if(terrain.committed_revision==terrain.partition_revision&&terrain._active_chunks.Count>0&&terrainReady==0)terrainReady=now;
        if(cavesReady==0&&cave._bundle.Count>0&&!cave._bundle.ContainsKey("local_only")&&
            (Flag(cave.discovery_progress,"complete")||Flag(cave.discovery_progress,"cached")))cavesReady=now;
        if(now>=nextReport)
        {
            var progress=terrain.get_ring_progress();
            peakWorkers=Math.Max(peakWorkers,progress.GetValueOrDefault("workers").AsInt32());
            peakJobs=Math.Max(peakJobs,progress.GetValueOrDefault("jobs").AsInt32());
            nextReport=now+500;
            using(var process=Process.GetCurrentProcess())peakWorkingSet=Math.Max(peakWorkingSet,process.WorkingSet64);
            CaptureLatencies(progress,elapsed);
            if(flightStart==0)loadingProgress.Add(new D
            {
                ["elapsed_ms"]=(long)elapsed,["ready"]=progress.GetValueOrDefault("ready"),
                ["published"]=terrain._active_chunks.Count,["terrain_jobs"]=progress.GetValueOrDefault("jobs"),
                ["cave_jobs"]=cave.job_count(),["publication_wait"]=progress.GetValueOrDefault("publication_wait"),
                ["seconds_since_publication"]=progress.GetValueOrDefault("seconds_since_publication")
            });
            if(elapsed/1000%10==0)GD.Print($"Throughput {label}: {elapsed}ms, ready={progress.GetValueOrDefault("ready")}/{progress.GetValueOrDefault("requested")}, workers={progress.GetValueOrDefault("workers")}, cave={cave.discovery_progress}");
        }
        if(flightStart==0)
        {
            // Discovery can revise a plan after an earlier partition completed.
            // Start the identical flight only when the current partition and
            // canonical discovery are both complete, not from a stale latch.
            if(terrainReady>0&&cavesReady>0&&terrain.committed_revision==terrain.partition_revision&&terrain._active_chunks.Count>0)
            {
                var completed=terrain.get_ring_progress();
                CaptureLatencies(completed,elapsed);
                flightStart=now;
                initialRequestedTiles=completed.GetValueOrDefault("requested").AsInt32();
                initialActiveTiles=terrain._active_chunks.Count;
                GD.Print("Throughput initial products complete: "+label);
            }
            else if(elapsed>150000)Fail("Initial terrain or cave discovery timed out");
            return;
        }
        double distance=Math.Min(420,(now-flightStart)/1000.0*35);
        frameTimes.Add(delta*1000);
        streamingTimes.Add(terrain.LastTerrainStreamingMilliseconds);
        camera.GlobalPosition=origin+Vector3.Right*(float)distance;
        var tile=terrain.world_to_chunk(camera.GlobalPosition);
        for(int z=-1;z<=1;z++)for(int x=-1;x<=1;x++)
        {
            coverageSamples++;if(!terrain.HasVisibleGround(tile+new Vector2I(x,z)))holes++;
        }
        if(distance>=420&&lastFlightDistance<420)settledAt=now;
        lastFlightDistance=distance;
        if(settledAt==0)return;
        if(terrain.committed_revision!=terrain.partition_revision||terrain._active_chunks.Count==0)
        {if(now-settledAt>90000)Fail("Terrain failed to settle after movement");return;}
        var profile=terrain.get_ring_progress();
        CaptureLatencies(profile,elapsed);
        var workerProfile=profile.GetValueOrDefault("profile").AsGodotDictionary();
        var sorted=frameTimes.OrderBy(v=>v).ToArray();
        var streaming=streamingTimes.OrderBy(v=>v).ToArray();
        using var completedProcess=Process.GetCurrentProcess();
        double processorMs=completedProcess.TotalProcessorTime.TotalMilliseconds-processorAtStart;
        var result=new D
        {
            ["label"]=label,["render_width_metres"]=terrain.RequestedRingPlan?.Bounds.Size.X??0,["requested_tiles"]=profile.GetValueOrDefault("requested"),["first_visible_ms"]=(long)(first-start),["terrain_complete_ms"]=(long)(terrainReady-start),
            ["cave_discovery_ms"]=(long)(cavesReady-start),["initial_complete_ms"]=(long)(flightStart-start),
            ["initial_requested_tiles"]=initialRequestedTiles,["initial_active_tiles"]=initialActiveTiles,
            ["nearby_terrain_ms"]=nearbyReady==0?-1:(long)(nearbyReady-start),
            ["settle_after_flight_ms"]=(long)(now-settledAt),["peak_workers"]=peakWorkers,["peak_jobs"]=peakJobs,
            ["coverage_samples"]=coverageSamples,["holes"]=holes,["distance_metres"]=distance,
            ["headless_process_p95_ms"]=sorted[(int)Math.Ceiling(sorted.Length*.95)-1],
            ["headless_process_p50_ms"]=Percentile(sorted,.50),
            ["headless_process_p99_ms"]=Percentile(sorted,.99),
            ["headless_process_worst_ms"]=sorted[^1],
            ["streaming_p50_ms"]=Percentile(streaming,.50),
            ["streaming_p95_ms"]=streaming[(int)Math.Ceiling(streaming.Length*.95)-1],
            ["streaming_p99_ms"]=streaming[(int)Math.Ceiling(streaming.Length*.99)-1],
            ["streaming_worst_ms"]=streaming[^1],
            ["loading_frame_ms"]=Stats(loadingFrameTimes),
            ["loading_streaming_ms"]=Stats(loadingStreamingTimes),
            ["loading_progress"]=loadingProgress,
            ["sampled_peak_working_set_bytes"]=peakWorkingSet,
            ["managed_process_allocated_bytes"]=GC.GetTotalAllocatedBytes(false)-allocatedAtStart,
            ["process_cpu_ms"]=processorMs,
            ["average_cpu_cores_used"]=processorMs/Math.Max(1,elapsed),
            ["renderer"]=RenderingServer.GetCurrentRenderingMethod(),
            ["display"]=DisplayServer.GetName(),
            ["canonical_evaluations"]=profile.GetValueOrDefault("canonical_evaluations"),
            ["worker_stage_ms"]=workerProfile.GetValueOrDefault("worker_stage_ms"),
            ["managed_worker_allocated_bytes"]=workerProfile.GetValueOrDefault("managed_worker_allocated_bytes"),
            ["completed_jobs"]=workerProfile.GetValueOrDefault("completed_jobs"),
            ["cancelled_jobs"]=workerProfile.GetValueOrDefault("cancelled_jobs"),
            ["fresh_surface_builds"]=workerProfile.GetValueOrDefault("fresh_surface_builds"),
            ["reused_surface_builds"]=workerProfile.GetValueOrDefault("reused_surface_builds"),
            ["recent_completion_latency_ms"]=workerProfile.GetValueOrDefault("recent_completion_latency_ms"),
            ["recent_publication_latency_ms"]=workerProfile.GetValueOrDefault("recent_publication_latency_ms"),
            ["observed_chunk_latencies"]=new Godot.Collections.Array(chunkLatencies.Values.Select(value=>(Variant)value)),
            ["main_stage_timings"]=profile.GetValueOrDefault("main_stage_timings"),
            ["local_publications"]=profile.GetValueOrDefault("local_publications"),
            ["ground_cell_cache_hits"]=profile.GetValueOrDefault("ground_cell_cache_hits"),
            ["cache_bytes"]=profile.GetValueOrDefault("cache_bytes"),
            ["grid_page_bytes_uploaded"]=profile.GetValueOrDefault("grid_page_bytes_uploaded"),
            ["mean_frame_ms"]=frameTimes.Average(),
            ["compiled_cache_hits"]=profile.GetValueOrDefault("cave_compiled_cache_hits"),
            ["compiled_field_builds"]=profile.GetValueOrDefault("cave_compiled_field_builds")
        };
        GD.Print("THROUGHPUT_RESULT "+Json.Stringify(result));
        GetTree().Quit(holes==0&&coverageSamples>0?0:1);
        SetProcess(false);
    }
    private static bool Flag(D data,string key)=>data.TryGetValue(key,out var value)&&value.AsBool();
    private void CaptureLatencies(D progress,ulong elapsed)
    {
        // Runtime history stays bounded at 256 records. This finite benchmark
        // retains each observed publication once, including early nearby ground
        // that would otherwise leave that window before startup finishes.
        var profile=progress.GetValueOrDefault("profile").AsGodotDictionary();
        if(!profile.TryGetValue("recent_chunk_latencies",out var rows))return;
        foreach(var raw in rows.AsGodotArray())
        {
            var row=raw.AsGodotDictionary();
            var key=(row["key"].AsVector3I(),row["source_revision"].AsInt64(),row["generation"].AsInt64());
            if(chunkLatencies.ContainsKey(key))continue;
            row["phase"]=flightStart==0?"startup":"movement";
            row["first_observed_ms"]=(long)elapsed;
            chunkLatencies.Add(key,row);
        }
    }
    private bool NearbyGroundReady()
    {
        var cell=terrain.world_to_chunk(camera.GlobalPosition);
        for(int z=-1;z<=1;z++)for(int x=-1;x<=1;x++)
        {
            var key=new Vector3I(cell.X+x,cell.Y+z,0);
            if(!terrain._active_chunks.TryGetValue(key,out var value))return false;
            var node=value.As<MeshInstance3D>();
            var body=node.GetNodeOrNull<StaticBody3D>("NearTerrainCollision");
            if(!node.Visible||body?.CollisionLayer!=1||body.GetNodeOrNull<CollisionShape3D>("Heightfield")?.Shape is null)return false;
        }
        return true;
    }
    private static double Percentile(double[] sorted,double fraction)=>sorted.Length==0?0:sorted[Math.Clamp((int)Math.Ceiling(sorted.Length*fraction)-1,0,sorted.Length-1)];
    private static D Stats(List<double> samples)
    {
        var values=samples.OrderBy(value=>value).ToArray();
        return new D{["samples"]=values.Length,["p50"]=Percentile(values,.50),["p95"]=Percentile(values,.95),
            ["p99"]=Percentile(values,.99),["worst"]=values.Length==0?0:values[^1]};
    }
    private void Fail(string error){GD.PushError("Throughput "+label+": "+error);SetProcess(false);GetTree().Quit(1);}
}
