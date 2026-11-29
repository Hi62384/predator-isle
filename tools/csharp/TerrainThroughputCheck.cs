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
    private ulong start,first,terrainReady,cavesReady,flightStart,settledAt,nextReport;
    private int peakWorkers,peakJobs,holes,coverageSamples;
    private readonly List<double> frameTimes=new(),streamingTimes=new();
    private double lastFlightDistance;
    private string label="candidate";
    public override void _Ready()
    {
        foreach(var argument in OS.GetCmdlineUserArgs())
            if(argument.StartsWith("benchmark-label=",StringComparison.Ordinal))label=argument["benchmark-label=".Length..];
        start=Time.GetTicksMsec();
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
        if(terrain._active_chunks.Count>0&&first==0)first=now;
        if(terrain.committed_revision==terrain.partition_revision&&terrain._active_chunks.Count>0&&terrainReady==0)terrainReady=now;
        if(cavesReady==0&&cave._bundle.Count>0&&!cave._bundle.ContainsKey("local_only")&&
            (Flag(cave.discovery_progress,"complete")||Flag(cave.discovery_progress,"cached")))cavesReady=now;
        if(now>=nextReport)
        {
            var progress=terrain.get_ring_progress();
            peakWorkers=Math.Max(peakWorkers,progress.GetValueOrDefault("workers").AsInt32());
            peakJobs=Math.Max(peakJobs,progress.GetValueOrDefault("jobs").AsInt32());
            nextReport=now+500;
            if(elapsed/1000%10==0)GD.Print($"Throughput {label}: {elapsed}ms, ready={progress.GetValueOrDefault("ready")}/{progress.GetValueOrDefault("requested")}, workers={progress.GetValueOrDefault("workers")}, cave={cave.discovery_progress}");
        }
        if(flightStart==0)
        {
            if(terrainReady>0&&cavesReady>0){flightStart=now;GD.Print("Throughput initial products complete: "+label);}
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
        var sorted=frameTimes.OrderBy(v=>v).ToArray();
        var streaming=streamingTimes.OrderBy(v=>v).ToArray();
        var result=new D
        {
            ["label"]=label,["render_width_metres"]=terrain.RequestedRingPlan?.Bounds.Size.X??0,["requested_tiles"]=profile.GetValueOrDefault("requested"),["first_visible_ms"]=(long)(first-start),["terrain_complete_ms"]=(long)(terrainReady-start),
            ["cave_discovery_ms"]=(long)(cavesReady-start),["initial_complete_ms"]=(long)(Math.Max(terrainReady,cavesReady)-start),
            ["settle_after_flight_ms"]=(long)(now-settledAt),["peak_workers"]=peakWorkers,["peak_jobs"]=peakJobs,
            ["coverage_samples"]=coverageSamples,["holes"]=holes,["distance_metres"]=distance,
            ["headless_process_p95_ms"]=sorted[(int)Math.Ceiling(sorted.Length*.95)-1],
            ["streaming_p95_ms"]=streaming[(int)Math.Ceiling(streaming.Length*.95)-1],
            ["streaming_p99_ms"]=streaming[(int)Math.Ceiling(streaming.Length*.99)-1],
            ["canonical_evaluations"]=profile.GetValueOrDefault("canonical_evaluations"),
            ["worker_stage_ms"]=profile.GetValueOrDefault("profile").AsGodotDictionary().GetValueOrDefault("worker_stage_ms"),
            ["managed_worker_allocated_bytes"]=profile.GetValueOrDefault("profile").AsGodotDictionary().GetValueOrDefault("managed_worker_allocated_bytes"),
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
    private void Fail(string error){GD.PushError("Throughput "+label+": "+error);SetProcess(false);GetTree().Quit(1);}
}
