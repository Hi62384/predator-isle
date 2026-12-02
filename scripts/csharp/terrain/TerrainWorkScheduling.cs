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
    internal static int CaveReservation(int capacity,bool terrainDemand,bool urgentTerrain,
        bool caveDemand,bool underground,bool preferCave)
    {
        if(capacity<=0||!caveDemand)return 0;
        if(!terrainDemand)return capacity;
        if(capacity==1)return preferCave&&(!urgentTerrain||underground)?1:0;
        // Even a pending entrance cannot consume the last surface lane. Deep
        // exploration can use more cave lanes after nearby support is prepared.
        return underground&&!urgentTerrain?Math.Max(1,capacity/2):1;
    }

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
    {
        var index=requested.Select((patch,i)=>(patch,i)).ToDictionary(p=>p.patch,p=>p.i);
        int[] parents=Enumerable.Range(0,requested.Length).ToArray();
        var regions=new Dictionary<TerrainRingLayout.Patch,Rect2[]>();
        int Root(int i){while(parents[i]!=i){parents[i]=parents[parents[i]];i=parents[i];}return i;}
        void Join(int a,int b){a=Root(a);b=Root(b);if(a!=b)parents[b]=a;}
        Rect2[] Regions(TerrainRingLayout.Patch patch)
        {
            if(!regions.TryGetValue(patch,out var result))
                regions[patch]=result=patch.OwnedRegions().Select(r=>new Rect2(r.Position+
                    new Vector2((float)patch.OriginX,(float)patch.OriginZ),r.Size)).ToArray();
            return result;
        }
        bool Relates(TerrainRingLayout.Patch a,TerrainRingLayout.Patch b)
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
        foreach(var old in published)
        {
            if(index.ContainsKey(old))continue;
            int first=-1;
            for(int i=0;i<requested.Length;i++)
            {
                if(!Relates(old,requested[i]))continue;
                if(first<0)first=i;else Join(first,i);
            }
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
}
