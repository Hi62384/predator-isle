using Godot;
using PredatorIsle.Terrain;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

// All observations use real scheduler entry points; no copied priority algorithm,
// fake jobs, reflection, native worker start, forced GC or timing threshold.
internal static class TerrainSchedulingAllocationChecks
{
    private const int Iterations=128;
    private const int Rounds=4;
    private static readonly Vector2[] Focus={new(16,16),new(47,16),new(-15,16),new(16,47),new(16,-15)};

    internal static D Run(Action<bool,string> require)
    {
        // Reuse the established policy checks, including the actual half-open
        // owner, no recenter/cancellation, dependency support and bounded lanes.
        TerrainSchedulingRepairChecks.Run(require);
        var layout=new TerrainRingLayout(32,3,4000);
        var plan=layout.Select(Focus[0]) with
        {CollisionInterests=new[]{new Vector2(-60,16),new Vector2(60,16)}};
        foreach(var focus in Focus)require(!layout.NeedsUpdate(focus,plan),
            "Allocation fixture escaped the retained ring owners.");
        string historyHash=CheckHistory(plan,require);

        var stationary=new long[Rounds];var moving=new long[Rounds];
        using(var stream=new TerrainRingStream(new TerrainRingTopology()))
        {
            stream.Request(plan,32,7);
            // Warm both code paths and all dictionary capacities, with no dequeue.
            MeasureRanks(stream,false);MeasureRanks(stream,true);
            for(int round=0;round<Rounds;round++)
            {
                var still=MeasureRanks(stream,false);var changed=MeasureRanks(stream,true);
                stationary[round]=still.Bytes;moving[round]=changed.Bytes;
                require(still.Runnable&&changed.Runnable,
                    "Warmed ranking stopped reporting the unchanged numerical backlog.");
            }
        }

        var drainBytes=new long[Rounds];string drainHash="";int drained=0;
        // Fresh setup/request allocation is outside each measured interval.
        // The first pass warms NextBuild and its complete key-scan paths.
        for(int round=-1;round<Rounds;round++)
        {
            using var stream=new TerrainRingStream(new TerrainRingTopology());
            stream.Request(plan,32,7);
            var selected=new TerrainRingStream.Key[plan.Patches.Length];int count=0;
            long before=GC.GetAllocatedBytesForCurrentThread();
            while(stream.NextBuild(out var key))
            {
                if(count==selected.Length)throw new InvalidOperationException("Scheduler duplicated a pending owner.");
                selected[count++]=key;
            }
            long bytes=GC.GetAllocatedBytesForCurrentThread()-before;
            require(count==plan.Patches.Length&&selected.Distinct().Count()==count,
                "Measured queue drain lost, duplicated or starved an owner.");
            string hash=Hash(selected);
            if(round<0)drainHash=hash;
            else
            {
                drainBytes[round]=bytes;drained+=count;
                require(hash==drainHash,"Warmed queue drains changed exact admission order.");
            }
        }
        return new D
        {
            ["schema"]=1,["patches"]=plan.Patches.Length,["rounds"]=Rounds,["iterations_per_round"]=Iterations,
            ["collision_interests"]=plan.CollisionInterests.Length,["history_choice_sha256"]=historyHash,
            ["drain_choice_sha256"]=drainHash,["drained_owners"]=drained,
            ["stationary_rank_allocated_bytes"]=stationary,["moving_rank_allocated_bytes"]=moving,
            ["queue_drain_allocated_bytes"]=drainBytes,["stationary_rank_total_bytes"]=stationary.Sum(),
            ["moving_rank_total_bytes"]=moving.Sum(),["queue_drain_total_bytes"]=drainBytes.Sum(),
            ["scope"]="Calling-thread allocation after explicit warmup; setup, assertions, hashing and evidence dictionaries excluded. Ranking keeps the backlog intact; queue drain includes real empty-job lattice guards. No wall-clock threshold or claim about occupied native-worker latency."
        };
    }

    private static (long Bytes,bool Runnable) MeasureRanks(TerrainRingStream stream,bool moving)
    {
        // The lead-in is outside the interval and makes the first moving focus
        // different too. Stationary reads start with already-current priorities.
        stream.UpdateFocus(moving?new Vector2(15,15):Focus[0]);
        _=stream.HasNumericalWork;
        bool runnable=true;long before=GC.GetAllocatedBytesForCurrentThread();
        for(int i=0;i<Iterations;i++)
        {
            stream.UpdateFocus(moving?Focus[i%Focus.Length]:Focus[0]);
            runnable&=stream.HasNumericalWork;
        }
        return(GC.GetAllocatedBytesForCurrentThread()-before,runnable);
    }

    private static string CheckHistory(TerrainRingLayout.Plan plan,Action<bool,string> require)
    {
        using var reused=new TerrainRingStream(new TerrainRingTopology());
        reused.Request(plan,32,7);long generation=reused.Generation,misses=reused.CacheMisses;
        var admitted=new HashSet<TerrainRingStream.Key>();var sequence=new List<TerrainRingStream.Key>();
        var exits=plan.Patches.Where(p=>p.Key.Z==2&&p.Hole.Empty).Take(2).ToArray();
        require(exits.Length==2,"Scheduling history needs two independent coarse exit owners.");
        Rect2[] Demand(TerrainRingLayout.Patch patch)=>new[]{new Rect2(
            new Vector2((float)(patch.OriginX+patch.Size*.5),(float)(patch.OriginZ+patch.Size*.5)),Vector2.One*32)};

        // Compare the long-lived stream with a fresh stream at the identical
        // state, excluding only previously admitted owners. The fresh stream
        // has no historical scratch state and uses the production policy.
        void Visit(Vector2 focus,Rect2[] support,bool defer,bool drain)
        {
            reused.UpdateFocus(focus);reused.RequireSurfaceRegions(support);reused.DeferDistantSurface=defer;
            using var fresh=new TerrainRingStream(new TerrainRingTopology());
            fresh.Request(plan with{Camera=focus},32,7);
            fresh.RequireSurfaceRegions(support);fresh.DeferDistantSurface=defer;
            var expected=new List<TerrainRingStream.Key>();
            while(fresh.NextBuild(out var key))if(!admitted.Contains(key))expected.Add(key);
            int count=0;
            do
            {
                bool found=reused.NextBuild(out var actual);
                require(found==(count<expected.Count),"Historical priority state changed whether an owner is runnable.");
                if(!found)break;
                require(actual==expected[count],"Historical priority state changed the exact next owner.");
                require(admitted.Add(actual),"History admitted an owner twice.");sequence.Add(actual);count++;
            }while(drain);
            if(drain)require(count==expected.Count,"History failed to drain the fresh-state runnable closure.");
            require(reused.Generation==generation&&ReferenceEquals(reused.Requested,plan)&&
                reused.CacheMisses==misses&&reused.CancelledJobs==0,
                "Focus/support allocation checks changed ownership, regenerated products or cancelled jobs.");
        }
        foreach(var focus in Focus)Visit(focus,Array.Empty<Rect2>(),false,false);
        Visit(Focus[0],Array.Empty<Rect2>(),true,true);
        int nearby=admitted.Count;
        Visit(Focus[1],Demand(exits[0]),true,true);
        require(admitted.Count==nearby+1&&admitted.Any(k=>k.Patch==exits[0]),
            "The first required exit did not admit exactly its missing coarse owner.");
        Visit(Focus[2],Array.Empty<Rect2>(),true,true);
        require(admitted.Count==nearby+1,"Clearing required support retained stale runnable work.");
        Visit(Focus[3],Demand(exits[1]),true,true);
        require(admitted.Count==nearby+2&&admitted.Any(k=>k.Patch==exits[1]),
            "Changed required support did not admit exactly its new coarse owner.");
        Visit(Focus[4],Array.Empty<Rect2>(),true,true);
        Visit(Focus[0],Array.Empty<Rect2>(),false,true);
        require(admitted.Count==plan.Patches.Length,"Resuming the horizon did not finish every retained owner.");
        return Hash(sequence);
    }

    // An optional after-vs-before assertion for the coordinating harness. Run
    // both receipts on identical inputs; the before observation need not fail.
    internal static void VerifyImprovement(D before,D after,Action<bool,string> require)
    {
        foreach(string field in new[]{"schema","patches","rounds","iterations_per_round","collision_interests","drained_owners"})
            require(before[field].AsInt64()==after[field].AsInt64(),"Allocation comparison changed workload: "+field);
        foreach(string field in new[]{"history_choice_sha256","drain_choice_sha256"})
            require(before[field].AsString()==after[field].AsString(),"Allocation optimization changed scheduling: "+field);
        require(after["moving_rank_total_bytes"].AsInt64()<before["moving_rank_total_bytes"].AsInt64(),
            "Warmed live reranking did not reduce calling-thread allocation.");
        require(after["queue_drain_total_bytes"].AsInt64()<before["queue_drain_total_bytes"].AsInt64(),
            "Pending-lattice scan did not reduce calling-thread allocation.");
    }

    private static string Hash(IEnumerable<TerrainRingStream.Key> keys)
    {
        using var bytes=new MemoryStream();using var writer=new BinaryWriter(bytes);
        foreach(var key in keys)
        {
            var patch=key.Patch;writer.Write(patch.Key.X);writer.Write(patch.Key.Y);writer.Write(patch.Key.Z);
            writer.Write(patch.Size);writer.Write(patch.Hole.CoveredBits);writer.Write(patch.DetailDivisor);
            writer.Write(patch.LocalGround);writer.Write(patch.ExactGroundCells);
            writer.Write(key.Resolution);writer.Write(key.SourceRevision);
        }
        writer.Flush();return Convert.ToHexString(SHA256.HashData(bytes.ToArray()));
    }
}
