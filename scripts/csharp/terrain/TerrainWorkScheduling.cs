using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace PredatorIsle.Terrain;

/// <summary>Priority is separate from the retained ring anchors and numerical cache identity.</summary>
internal readonly record struct TerrainWorkPriority(int Tier,double Distance) : IComparable<TerrainWorkPriority>
{
    public int CompareTo(TerrainWorkPriority other)
    {
        int tier=Tier.CompareTo(other.Tier);
        return tier!=0?tier:Distance.CompareTo(other.Distance);
    }
}

/// <summary>Reserve runnable terrain capacity before admitting unrelated cave discovery.</summary>
internal static class TerrainWorkerAllocation
{
    internal static bool CanStartBackgroundCut(int capacity,int terrainJobs,int caveJobs)
        =>capacity>0&&Math.Max(0,terrainJobs)+(long)Math.Max(0,caveJobs)<capacity;
    internal static int CaveReservation(int capacity,bool terrainDemand,bool urgentTerrain,
        bool caveDemand,bool underground,bool preferCave,bool entrancePending=false,bool forecastDemand=false,bool parallelDiscoveryDemand=false,
        int runnableEntranceLanes=int.MaxValue,bool overlappingEntranceUpload=false,bool foregroundInterior=false)
    {
        if(capacity<=0||!caveDemand)return 0;
        if(!terrainDemand)return capacity;
        if(capacity==1)return preferCave&&(!urgentTerrain||underground)?1:0;
        // Even a pending entrance cannot consume the last surface lane. Deep
        // exploration can use more cave lanes after nearby support is prepared.
        if(urgentTerrain&&(parallelDiscoveryDemand||foregroundInterior))return Math.Max(1,Math.Min(4,capacity-2));
        // Once a portal has its extracted cells, reserve a second lane for
        // the successor cache/ground cut alongside collision preparation.
        // Do not displace either of the two urgent surface lanes on a
        // four-worker host, or change smaller/single-worker configurations.
        if(urgentTerrain&&entrancePending&&overlappingEntranceUpload&&capacity>=4)
            return Math.Min(2,Math.Max(1,runnableEntranceLanes));
        if(urgentTerrain&&forecastDemand)return 1;
        // Once immediate terrain is no longer waiting, use spare lanes for
        // the local entrance batch while retaining one lane for terrain.
        if(!urgentTerrain&&entrancePending)
            return Math.Min(Math.Min(4,capacity-1),Math.Max(foregroundInterior?capacity/2:1,runnableEntranceLanes));
        return !urgentTerrain&&(underground||entrancePending)?Math.Max(1,capacity/2):1;
    }

    internal static int CapCaveReservation(int reservation,int runnableLimit)
        =>Math.Min(Math.Max(0,reservation),Math.Max(0,runnableLimit));

    // Cancel only the number of occupied, preemptible slots needed for
    // distinct urgent requests after existing cancellations have drained.
    internal static int UrgentPreemptionCount(int capacity,int running,int cancelling,int urgentWaiting,int eligible)
    {
        int remaining=Math.Max(0,running-cancelling);
        int target=Math.Min(Math.Max(0,capacity),Math.Max(0,urgentWaiting));
        // If capacity has contracted, first account for the excess running
        // workers; cancellation cannot make more than capacity lanes runnable.
        int needed=Math.Max(0,remaining-Math.Max(0,capacity-target));
        return Math.Min(Math.Max(0,eligible),Math.Min(remaining,Math.Max(0,needed)));
    }

    // A clipped parent collider completes already generated terrain. Protect
    // one existing slot from distant numerical refills without enlarging the
    // allowance used by cave discovery or entrance preview jobs.
    internal static int PublicationNativeReservation(int capacity,int caveJobs,
        bool numericalTerrain,bool urgentTerrain,bool dependencyPending,bool preferCave)
    {
        if(capacity<=0||urgentTerrain||!dependencyPending)return 0;
        int available=Math.Max(0,capacity-Math.Max(0,caveJobs));
        if(available==0)return 0;
        if(!numericalTerrain)return 1;
        // One-worker configurations retain their existing alternating turns.
        // With multiple workers, runnable terrain always retains one lane.
        if(capacity==1)return preferCave?1:0;
        return available>=2?1:0;
    }
}

internal static class TerrainPublicationDependencies
{
    // An entrance can span several fine tiles. Only spatially connected support
    // participates in the same transaction; an unrelated mouth cannot hold it up.
    internal static HashSet<TerrainRingLayout.Patch>[] EntranceGroups(
        IEnumerable<TerrainRingLayout.Patch> patches,Func<TerrainRingLayout.Patch,bool>? supports)
    {
        if(supports is null)return Array.Empty<HashSet<TerrainRingLayout.Patch>>();
        var pending=patches.Where(supports).ToDictionary(p=>p.Key);
        var result=new List<HashSet<TerrainRingLayout.Patch>>();
        var queue=new Queue<TerrainRingLayout.Patch>();
        while(pending.Count>0)
        {
            var seed=pending.First().Value;pending.Remove(seed.Key);queue.Enqueue(seed);
            var group=new HashSet<TerrainRingLayout.Patch>{seed};
            while(queue.TryDequeue(out var patch))
            {
                for(int dz=-1;dz<=1;dz++)for(int dx=-1;dx<=1;dx++)
                    if(pending.Remove(patch.Key+new Vector3I(dx,dz,0),out var neighbor))
                    {group.Add(neighbor);queue.Enqueue(neighbor);}
            }
            result.Add(group);
        }
        return result.ToArray();
    }

    // Owners replacing the same old mesh form an atomic dependency component.
    // A distant parent remask therefore inherits the priority of the nearby
    // child it blocks. This graph is rebuilt on ownership changes, not movement.
    internal static Dictionary<TerrainRingLayout.Patch,int> Build(
        TerrainRingLayout.Patch[] published,TerrainRingLayout.Patch[] requested,
        IReadOnlyList<HashSet<TerrainRingLayout.Patch>>? entranceGroups=null)
        =>new Workspace(requested,entranceGroups).Build(published);

    // The requested cut stays fixed across many independent publications.
    // Cache each old owner's exact overlap list for that cut; rebuilding the
    // same geometric relationships on every commit stalls the main thread.
    internal sealed class Workspace
    {
        private readonly TerrainRingLayout.Patch[] requested;
        private readonly IReadOnlyList<HashSet<TerrainRingLayout.Patch>>? entranceGroups;
        private readonly Dictionary<TerrainRingLayout.Patch,int> index;
        private readonly Dictionary<TerrainRingLayout.Patch,Rect2[]> regions=new();
        private readonly Dictionary<TerrainRingLayout.Patch,int[]> related=new();
        internal Workspace(TerrainRingLayout.Patch[] requested,IReadOnlyList<HashSet<TerrainRingLayout.Patch>>? entranceGroups)
        {this.requested=requested;this.entranceGroups=entranceGroups;index=requested.Select((patch,i)=>(patch,i)).ToDictionary(p=>p.patch,p=>p.i);}
        internal Dictionary<TerrainRingLayout.Patch,int> Build(TerrainRingLayout.Patch[] published)
        {
        int[] parents=Enumerable.Range(0,requested.Length).ToArray();
        int Root(int i){while(parents[i]!=i){parents[i]=parents[parents[i]];i=parents[i];}return i;}
        void Join(int a,int b){a=Root(a);b=Root(b);if(a!=b)parents[b]=a;}
        foreach(var old in published)
        {
            if(index.ContainsKey(old))continue;
            if(!related.TryGetValue(old,out var matches))
            {
                var found=new List<int>();
                for(int i=0;i<requested.Length;i++)if(Relates(old,requested[i]))found.Add(i);
                related[old]=matches=found.ToArray();
            }
            if(matches.Length>1)for(int i=1;i<matches.Length;i++)Join(matches[0],matches[i]);
        }
        if(entranceGroups is not null)
            foreach(var group in entranceGroups)
            {
                int first=-1;
                foreach(var patch in group)if(index.TryGetValue(patch,out int i))
                {if(first<0)first=i;else Join(first,i);}
            }
        return index.ToDictionary(pair=>pair.Key,pair=>Root(pair.Value));
        }
        private Rect2[] Regions(TerrainRingLayout.Patch patch)
        {
            if(!regions.TryGetValue(patch,out var result))
                regions[patch]=result=patch.OwnedRegions().Select(r=>new Rect2(r.Position+
                    new Vector2((float)patch.OriginX,(float)patch.OriginZ),r.Size)).ToArray();
            return result;
        }
        private bool Relates(TerrainRingLayout.Patch a,TerrainRingLayout.Patch b)
        {
            if(a.Key==b.Key)return true;
            if(a.OriginX>b.OriginX+b.Size||a.OriginX+a.Size<b.OriginX||
                a.OriginZ>b.OriginZ+b.Size||a.OriginZ+a.Size<b.OriginZ)return false;
            foreach(var x in Regions(a))foreach(var y in Regions(b))
            {
                if(x.Intersects(y))return true;
                // A mixed old/new boundary separated by more than one level
                // also needs the neighboring owner's balanced replacement.
                if(Math.Abs(a.Key.Z-b.Key.Z)>1 &&
                    (((x.End.X==y.Position.X||x.Position.X==y.End.X)&&Math.Min(x.End.Y,y.End.Y)>Math.Max(x.Position.Y,y.Position.Y))||
                     ((x.End.Y==y.Position.Y||x.Position.Y==y.End.Y)&&Math.Min(x.End.X,y.End.X)>Math.Max(x.Position.X,y.Position.X))))return true;
            }
            return false;
        }
    }
}
