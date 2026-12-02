using Godot;
using PredatorIsle.Terrain;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

/// <summary>
/// Observer for the unchanged saved-world flight fixture. It changes neither
/// producer scheduling nor resolution and reports physical coverage separately
/// from the original runner's visual-ownership checks and exit status.
/// </summary>
public partial class TerrainFlightObserver : Node
{
    private ChunkTerrain? terrain;
    private Node3D? camera;
    private Vector3 origin;
    private bool began,recorded;
    private long lastFrame;
    private ulong nextMemory,nextPhysics;
    private int physicalSamples,physicalMisses,visualMisses;
    private int movingInterestSamples,activeInterestSamples;
    private double observerMilliseconds,largestAudit;
    private long peakWorkingSet,seed;
    private readonly A samples=new(),failures=new(),collections=new();
    private int lastCollection=-1;
    private readonly List<double> stationaryFrames=new(),movingFrames=new();
    private string label="flight-observer";
    private TerrainGcEvents? gcEvents;

    public override void _Ready()
    {
        foreach(string arg in OS.GetCmdlineUserArgs())
            if(arg.StartsWith("flight-evidence-label=",StringComparison.Ordinal))
                label=new string(arg["flight-evidence-label=".Length..].Where(c=>char.IsAsciiLetterOrDigit(c)||c is '-' or '_').ToArray());
        if(label.Length==0)label="flight-observer";
        bool allocations=OS.GetCmdlineUserArgs().Contains("gc-allocation-events");
        if(allocations||OS.GetCmdlineUserArgs().Contains("gc-events"))gcEvents=new TerrainGcEvents(allocations);
    }

    private bool Bind()
    {
        if(terrain is not null&&GodotObject.IsInstanceValid(terrain)&&camera is not null)return true;
        terrain=GetParent().FindChild("Terrain",true,false) as ChunkTerrain;
        if(terrain is null)return false;
        camera=terrain.GetParent().GetNodeOrNull<Node3D>("FreeCamera");
        if(camera is null)return false;
        seed=terrain.world_seed;origin=camera.GlobalPosition;return true;
    }

    public override void _Process(double delta)
    {
        if(!Bind())return;
        long auditStarted=Stopwatch.GetTimestamp();
        try
        {
        ulong now=Time.GetTicksMsec();
        if(!began&&terrain!.RequestedRingPlan is {} plan&&plan.Patches.Where(p=>p.Key.Z<=2)
            .All(p=>terrain._active_chunks.ContainsKey(p.Key)))
        {began=true;origin=camera!.GlobalPosition;lastFrame=0;}
        long current=Stopwatch.GetTimestamp();
        if(began&&lastFrame!=0)
        {
            var values=Moving()?movingFrames:stationaryFrames;
            if(values.Count<60000)values.Add((current-lastFrame)*1000.0/Stopwatch.Frequency);
        }
        lastFrame=current;
        int collection=GC.CollectionCount(0);
        if(collection!=lastCollection&&collections.Count<4096)
        {
            lastCollection=collection;var info=GC.GetGCMemoryInfo();
            double pause=0;foreach(var duration in info.PauseDurations)pause+=duration.TotalMilliseconds;
            var record=new D{["ticks_ms"]=now,["index"]=info.Index,["generation"]=info.Generation,
                ["gen0"]=collection,["gen1"]=GC.CollectionCount(1),["gen2"]=GC.CollectionCount(2),
                ["pause_ms"]=pause,["heap_bytes"]=info.HeapSizeBytes,["fragmented_bytes"]=info.FragmentedBytes,
                ["promoted_bytes"]=info.PromotedBytes,["pinned_objects"]=info.PinnedObjectsCount,
                ["finalization_pending"]=info.FinalizationPendingCount,["memory_load_bytes"]=info.MemoryLoadBytes,
                ["high_memory_threshold_bytes"]=info.HighMemoryLoadThresholdBytes,["available_memory_bytes"]=info.TotalAvailableMemoryBytes};
            if(gcEvents is not null)
            {
                var generations=new A();
                foreach(var generation in info.GenerationInfo)generations.Add(new D{
                    ["size_before"]=generation.SizeBeforeBytes,["size_after"]=generation.SizeAfterBytes,
                    ["fragmentation_before"]=generation.FragmentationBeforeBytes,["fragmentation_after"]=generation.FragmentationAfterBytes});
                record["generations"]=generations;
            }
            collections.Add(record);
        }
        if(now<nextMemory||samples.Count>=1024)return;
        nextMemory=now+1000;
        using var process=Process.GetCurrentProcess();
        long working=process.WorkingSet64;
        peakWorkingSet=Math.Max(peakWorkingSet,working);
        var progress=terrain!.get_ring_progress();
        if(began&&Moving())
        {
            movingInterestSamples++;
            var profile=progress["profile"].AsGodotDictionary();
            if(profile.TryGetValue("flight_interest_active",out var active)&&active.AsBool()&&
                profile.GetValueOrDefault("flight_queue_patches").AsInt32()>0)activeInterestSamples++;
        }
        samples.Add(new D
        {
            ["ticks_ms"]=now,["phase"]=!began?"startup":Moving()?"moving":"stationary",
            ["position"]=camera!.GlobalPosition,["process_working_set_bytes"]=working,
            ["process_cpu_ms"]=process.TotalProcessorTime.TotalMilliseconds,
            ["managed_heap_bytes"]=GC.GetTotalMemory(false),["managed_total_allocated_bytes"]=GC.GetTotalAllocatedBytes(false),
            ["main_thread_total_allocated_bytes"]=GC.GetAllocatedBytesForCurrentThread(),
            ["godot_static_memory_bytes"]=OS.GetStaticMemoryUsage(),["host"]=HostState(),
            ["ring_progress"]=progress,["terrain_error"]=terrain.last_error,
            ["cave_error"]=terrain._cave_streamer?.last_error??""
        });
        }
        finally{observerMilliseconds+=(Stopwatch.GetTimestamp()-auditStarted)*1000.0/Stopwatch.Frequency;}
    }

    private static D HostState()
    {
        var result=new D{["processor_count"]=System.Environment.ProcessorCount,["server_gc"]=System.Runtime.GCSettings.IsServerGC};
        if(!OperatingSystem.IsLinux())return result;
        foreach(string name in new[]{"loadavg","pressure/cpu","pressure/memory"})
        {
            string path="/proc/"+name;
            if(System.IO.File.Exists(path))result[name]=System.IO.File.ReadAllText(path).Trim();
        }
        if(System.IO.File.Exists("/proc/meminfo"))foreach(string line in System.IO.File.ReadLines("/proc/meminfo"))
        {
            var parts=line.Split(' ',StringSplitOptions.RemoveEmptyEntries);
            if(parts.Length>1&&parts[0] is "MemTotal:" or "MemAvailable:" or "SwapTotal:" or "SwapFree:"&&long.TryParse(parts[1],out long kib))
                result[parts[0][..^1]+"_bytes"]=kib*1024;
        }
        foreach(string name in new[]{"memory.current","memory.max","memory.events","cpu.max","cpu.stat"})
        {
            string path="/sys/fs/cgroup/"+name;
            if(System.IO.File.Exists(path))result["cgroup_"+name]=System.IO.File.ReadAllText(path).Trim();
        }
        return result;
    }

    public override void _PhysicsProcess(double delta)
    {
        if(!began||!Bind()||Time.GetTicksMsec()<nextPhysics)return;
        nextPhysics=Time.GetTicksMsec()+100;
        long start=Stopwatch.GetTimestamp();
        var cell=terrain!.world_to_chunk(camera!.GlobalPosition);
        var state=terrain.GetWorld3D().DirectSpaceState;
        for(int z=-1;z<=1;z++)for(int x=-1;x<=1;x++)
        {
            var point=cell+new Vector2I(x,z);
            bool visible=terrain.HasVisibleGround(point);
            if(!visible)visualMisses++;
            float px=(float)((point.X+.5)*terrain.chunk_size),pz=(float)((point.Y+.5)*terrain.chunk_size);
            using var query=PhysicsRayQueryParameters3D.Create(new Vector3(px,20000,pz),new Vector3(px,-20000,pz),1);
            query.CollideWithAreas=false;
            using var hit=state.IntersectRay(query);
            physicalSamples++;
            if(hit.Count!=0)continue;
            physicalMisses++;
            if(failures.Count<32)failures.Add(new D
            {
                ["ticks_ms"]=Time.GetTicksMsec(),["cell"]=point,["x"]=px,["z"]=pz,
                ["visible_ground"]=visible,["camera"]=camera.GlobalPosition,
                ["publication"]=terrain.GroundPublicationState(point)
            });
            if(physicalMisses==1)GD.Print($"FLIGHT_OBSERVER first missing physical terrain: seed={seed}, cell={point}, camera={camera.GlobalPosition}, visible={visible}");
        }
        double cost=(Stopwatch.GetTimestamp()-start)*1000.0/Stopwatch.Frequency;
        observerMilliseconds+=cost;largestAudit=Math.Max(largestAudit,cost);
    }

    private bool Moving()=>new Vector2(camera!.GlobalPosition.X-origin.X,camera.GlobalPosition.Z-origin.Z).LengthSquared()>1;

    internal bool AcceptancePassed=>began&&physicalSamples>0&&physicalMisses==0&&visualMisses==0&&
        (!OS.GetCmdlineUserArgs().Contains("sprint")||movingInterestSamples==0||activeInterestSamples>0)&&
        samples.All(value=>value.AsGodotDictionary()["terrain_error"].AsString().Length==0&&
            value.AsGodotDictionary()["cave_error"].AsString().Length==0);

    public override void _ExitTree()
    {
        if(recorded)return;recorded=true;
        bool passed=AcceptancePassed;
        using var process=Process.GetCurrentProcess();
        using var gcSnapshot=gcEvents?.Snapshot()??new D();
        using var measurements=new D
        {
            ["seed"]=seed,["initial_position"]=origin,["physical_samples"]=physicalSamples,
            ["physical_misses"]=physicalMisses,["visual_misses_at_physics_audit"]=visualMisses,
            ["moving_interest_samples"]=movingInterestSamples,["active_flight_interest_samples"]=activeInterestSamples,
            ["first_physical_failures"]=failures,["samples"]=samples,
            ["gc_collections"]=collections,
            ["gc_runtime_events"]=gcSnapshot,
            ["sampled_peak_working_set_bytes"]=peakWorkingSet,
            ["process_peak_working_set_bytes"]=process.PeakWorkingSet64,
            ["stationary_wall_frame_ms"]=stationaryFrames.ToArray(),["moving_wall_frame_ms"]=movingFrames.ToArray(),
            ["observer_cpu_ms"]=observerMilliseconds,["maximum_physics_audit_ms"]=largestAudit,
            ["observer_timing_note"]="Observer and main/worker stage durations use monotonic elapsed time and include scheduling/GC suspension. Process CPU time is separate. Nested stage totals overlap; GC-pause counter deltas are diagnostic counter changes, not a CPU-time subtraction. Optional terrain-thread-cpu records calling-thread OS CPU separately, including GC work executed on that thread. Peak CPU lower/upper values bracket clock-read uncertainty. Elapsed minus CPU does not distinguish scheduling, native waiting, or GC suspension.",
            ["scope"]="Unchanged saved-world TerrainFlightCheck observed in the actual game. Nine physical rays every100ms after initial near coverage; ownership, streaming stages, process/managed/static memory and real wall frame intervals recorded separately. Rendering and GPU frame rate are unverified when headless. Observer does not override the original runner's exit result."
        };
        MigrationEvidence.Write(label,physicalSamples,passed,measurements,
            passed?"":"Physical/visual coverage, producer error, or initial-coverage condition failed; inspect measurements and original flight log.");
        GD.Print($"FLIGHT_OBSERVER passed={passed}, physical={physicalSamples}, misses={physicalMisses}, visual_missing={visualMisses}, peak_working_set={peakWorkingSet}");
        gcEvents?.Dispose();gcEvents=null;
        // These private diagnostic containers have no surviving consumers
        // after the semantic report. Drop native and managed references
        // before the production autoload reaches its finalization barrier.
        samples.Clear();failures.Clear();collections.Clear();
        samples.Dispose();failures.Dispose();collections.Dispose();
        terrain=null;camera=null;
    }
}
