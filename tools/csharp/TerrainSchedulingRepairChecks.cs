using Godot;
using PredatorIsle.Caves;
using PredatorIsle.Terrain;
using System;
using System.Collections.Generic;
using System.Linq;

namespace PredatorIsle.Checks;

internal static class TerrainSchedulingRepairChecks
{
    internal static void Run(Action<bool,string> require)
    {
        require(!CaveStreamer.CanOverlapEntranceGroundCut(1,0,0)&&
            !CaveStreamer.CanOverlapEntranceGroundCut(3,2,0)&&
            !CaveStreamer.CanOverlapEntranceGroundCut(3,3,1)&&
            CaveStreamer.CanOverlapEntranceGroundCut(3,1,0)&&
            CaveStreamer.CanOverlapEntranceGroundCut(3,2,1),
            "Entrance ground-cut prewarm must leave a native lane and stay within its shared allowance.");
        require(!TerrainWorkerAllocation.CanStartBackgroundCut(4,3,1),"A cave cut exceeded fully occupied shared worker capacity.");
        require(!TerrainWorkerAllocation.CanStartBackgroundCut(4,1,4),"A cave cut worsened an already oversubscribed worker pool.");
        require(TerrainWorkerAllocation.CanStartBackgroundCut(4,2,1),"A cave cut could not use the last genuinely free worker slot.");
        require(!TerrainWorkerAllocation.CanStartBackgroundCut(0,0,0),"A cave cut started with no worker capacity.");
        var layout=new TerrainRingLayout(32,3,4000);
        var initial=new Vector2(16,16);
        var plan=layout.Select(initial);
        using(var stream=new TerrainRingStream(new TerrainRingTopology()))
        {
            int supportQueries=0;
            stream.EntranceSupport=_=>{supportQueries++;return false;};
            stream.Request(plan,32,1);
            int initialSupportQueries=supportQueries;
            long generation=stream.Generation,misses=stream.CacheMisses;
            require(stream.NextBuild(out var current)&&current.Patch.Contains(16,16)&&current.Patch.Key.Z==0,
                "Startup did not admit the actual ground under the player first.");
            // Every move stays inside the two retained inner layers. Numerical
            // products and ownership anchors must not change to update priority.
            foreach(var point in new[]{new Vector2(47,16),new Vector2(-15,16),new Vector2(16,47),new Vector2(16,-15)})
            {
                require(!layout.NeedsUpdate(point,plan),"Priority fixture accidentally recentered a ring.");
                stream.UpdateFocus(point);
                require(stream.NextBuild(out var next)&&next.Patch.Key.Z==0&&next.Patch.Contains(point.X,point.Y),
                    "Motion within a retained ring left the missing ground behind stale anchor priorities.");
                require(stream.Generation==generation&&ReferenceEquals(stream.Requested,plan)&&
                    stream.CacheMisses==misses&&stream.CancelledJobs==0,
                    "Reprioritization changed ring ownership, cache identity or cancelled useful work.");
                require(supportQueries==initialSupportQueries,
                    "Sub-cell movement repeated unchanged cave support geometry queries.");
            }
            var focus=stream.PriorityFocus;
            stream.UpdateFocus(focus);
            require(stream.PriorityFocus==focus&&stream.Generation==generation,
                "Stopping invalidated stable streaming state.");
            stream.EntranceSupportVersion++;
            require(stream.NextBuild(out _)&&supportQueries>initialSupportQueries,
                "Changed cave support failed to invalidate its essential-work membership cache.");
        }
        // At an exact tile boundary the owner containing the point wins over
        // the neighboring tile whose closed bounding envelope also has zero distance.
        foreach(var focus in new[]{new Vector2(32,16),new Vector2(-32,-16)})
        {
            using var stream=new TerrainRingStream(new TerrainRingTopology());
            stream.Request(layout.Select(focus),32,1);
            require(stream.NextBuild(out var next)&&next.Patch.Contains(focus.X,focus.Y)&&next.Patch.Key.Z==0,
                "A boundary-adjacent tile displaced the exact half-open owner under the player.");
        }
        using(var stream=new TerrainRingStream(new TerrainRingTopology()))
        {
            stream.Request(plan,32,1);
            var selected=new List<TerrainRingLayout.Patch>();
            while(stream.NextBuild(out var next))selected.Add(next.Patch);
            require(selected.Count==plan.Patches.Length&&selected.Distinct().Count()==selected.Count,
                "Priority scheduling starved, duplicated or lost a requested ring owner.");
            int firstFar=selected.FindIndex(p=>p.Key.Z==3);
            require(firstFar>0&&selected.Skip(firstFar).All(p=>p.Key.Z==3),
                "A distant startup reservation displaced unfinished nearby terrain.");
        }
        using(var stream=new TerrainRingStream(new TerrainRingTopology()))
        {
            stream.Request(plan,32,1);long generation=stream.Generation;
            stream.DeferDistantSurface=true;
            int nearby=0;
            while(stream.NextBuild(out var next))
            {
                nearby++;require(next.Patch.Key.Z<=1,"Deep exploration admitted irrelevant distant surface work.");
            }
            require(nearby>0&&!stream.NeedsWorker&&stream.PendingPatches>0,
                "Parked distant work withheld idle capacity from cave exploration or discarded requests.");
            stream.DeferDistantSurface=false;
            int resumed=0;while(stream.NextBuild(out _))resumed++;
            require(nearby+resumed==plan.Patches.Length&&stream.Generation==generation&&stream.CancelledJobs==0,
                "Leaving a cave cancelled, regenerated or lost retained surface work.");
        }
        using(var stream=new TerrainRingStream(new TerrainRingTopology()))
        {
            stream.Request(plan,32,1);stream.DeferDistantSurface=true;
            long generation=stream.Generation,misses=stream.CacheMisses;
            var exits=plan.Patches.Where(p=>p.Key.Z==2&&p.Hole.Empty).Take(2).ToArray();
            require(exits.Length==2,"Exit-demand fixture lacks distinct deferred coarse owners.");
            Rect2 Demand(TerrainRingLayout.Patch patch)=>new(new Vector2((float)(patch.OriginX+patch.Size*.5),
                (float)(patch.OriginZ+patch.Size*.5)),Vector2.One*32);
            stream.RequireSurfaceRegions(new[]{Demand(exits[0])});
            bool supported=false;
            while(stream.NextBuild(out var next))
            {
                require(next.Patch.Key.Z<=1||next.Patch==exits[0],
                    "One blocked cave exit restarted unrelated horizon generation.");
                supported|=next.Patch==exits[0];
            }
            require(supported&&stream.PendingPatches>0&&!stream.NeedsWorker,
                "A required exit rim remained parked or withheld idle capacity after its bounded work drained.");
            stream.RequireSurfaceRegions(new[]{Demand(exits[1])});
            require(stream.NextBuild(out var changed)&&changed.Patch==exits[1],
                "Changing the required cave rim left its owner behind a stale deferred queue.");
            stream.RequireSurfaceRegions(Array.Empty<Rect2>());
            require(!stream.NextBuild(out _)&&stream.Generation==generation&&stream.CacheMisses==misses&&stream.CancelledJobs==0,
                "Exit support unnecessarily recentered rings, regenerated owners, cancelled jobs or resumed speculative work.");
        }
        CheckDependencies(require);
        // A running urgent job does not satisfy other waiting urgent jobs.
        require(TerrainWorkerAllocation.UrgentPreemptionCount(4,4,0,2,3)==2,
            "One running urgent job prevented two independent waiting jobs from acquiring workers.");
        require(TerrainWorkerAllocation.UrgentPreemptionCount(4,4,2,2,1)==0,
            "Outstanding cancellations were ignored and useful work was repeatedly discarded.");
        require(TerrainWorkerAllocation.UrgentPreemptionCount(4,3,0,2,2)==1&&
            TerrainWorkerAllocation.UrgentPreemptionCount(4,4,0,4,1)==1,
            "Urgent admission ignored existing free capacity or preemptible limits.");
        for(int capacity=1;capacity<=8;capacity++)
        {
            int reserve=TerrainWorkerAllocation.CaveReservation(capacity,true,true,true,false,true);
            require(capacity-reserve>=1,"Cave discovery or entrance preparation took every urgent terrain worker.");
            require(TerrainWorkerAllocation.CaveReservation(capacity,false,false,true,false,true)==capacity,
                "Idle terrain unnecessarily withheld capacity from runnable cave work.");
            require(TerrainWorkerAllocation.CaveReservation(capacity,true,true,false,false,true)==0,
                "A nonexistent cave workload reserved workers.");
        }
        require(TerrainWorkerAllocation.CaveReservation(1,true,false,true,false,true)==1&&
            TerrainWorkerAllocation.CaveReservation(1,true,false,true,false,false)==0,
            "Single-worker streaming lost fair admission after urgent ground completed.");
        for(int capacity=2;capacity<=8;capacity++)
        {
            for(int runnable=0;runnable<=5;runnable++)
            {
                int demand=TerrainWorkerAllocation.CaveReservation(capacity,true,false,true,false,true,true,
                    runnableEntranceLanes:runnable);
                require(demand==Math.Min(Math.Min(4,capacity-1),Math.Max(1,runnable)),
                    "Idle cave reservation displaced runnable terrain work or exceeded shared capacity.");
            }
            int cave=TerrainWorkerAllocation.CaveReservation(capacity,true,false,true,false,true,true);
            require(cave==Math.Min(4,capacity-1)&&capacity-cave>=1,
                "A pending entrance failed to share spare workers with nonurgent terrain.");
            int urgent=TerrainWorkerAllocation.CaveReservation(capacity,true,true,true,false,true,true);
            require(urgent==1&&capacity-urgent>=1,
                "Entrance preparation displaced the urgent terrain reservation.");
            for(int runnable=0;runnable<=4;runnable++)
            {
                int overlap=TerrainWorkerAllocation.CaveReservation(capacity,true,true,true,false,true,true,
                    runnableEntranceLanes:runnable,overlappingEntranceUpload:true);
                int expected=capacity>=4?Math.Min(2,Math.Max(1,runnable)):1;
                require(overlap==expected&&capacity-overlap>=Math.Min(2,capacity-1),
                    "An active hidden entrance failed to overlap bounded native/cache work or displaced urgent ground.");
            }
            int forecast=TerrainWorkerAllocation.CaveReservation(capacity,true,true,true,false,true,false,true);
            require(forecast==1&&capacity-forecast>=1,
                "A single predictive forecast consumed more than its bounded lane during urgent terrain work.");
            int visible=TerrainWorkerAllocation.CaveReservation(capacity,true,true,true,true,true,true,
                runnableEntranceLanes:1,foregroundInterior:true);
            require(visible==Math.Max(1,Math.Min(4,capacity-2))&&capacity-visible>=Math.Min(2,capacity-1),
                "An underground visible neighborhood did not receive bounded lanes alongside urgent ground.");
            int visibleAndEntrance=TerrainWorkerAllocation.CaveReservation(capacity,true,false,true,true,true,true,
                runnableEntranceLanes:1,foregroundInterior:true);
            require(visibleAndEntrance==Math.Min(Math.Min(4,capacity-1),Math.Max(1,capacity/2)),
                "A single pending entrance monopolized an underground interior reservation.");
            int parallel=TerrainWorkerAllocation.CaveReservation(capacity,true,true,true,false,true,false,false,true);
            require(parallel==Math.Max(1,Math.Min(4,capacity-2))&&capacity-parallel>=1,
                "Parallel canonical discovery failed to use bounded cave lanes while preserving terrain workers.");
        }
        for(int capacity=1;capacity<=8;capacity++)
        {
            int original=TerrainWorkerAllocation.CaveReservation(capacity,true,false,true,false,true,true);
            require(TerrainWorkerAllocation.CapCaveReservation(original,1)==Math.Min(original,1)&&
                TerrainWorkerAllocation.CapCaveReservation(original,int.MaxValue)==original,
                "A support-blocked entrance hoarded idle extraction lanes or changed ordinary discovery allocation.");
        }
        var admission=new CaveStreamer();
        bool parallelAllowance=admission.dispatch_allowance(3,0,true,4,2)==2&&
            admission.dispatch_allowance(3,1,true,4,2)==1&&
            admission.dispatch_allowance(1,0,true,4,2)==1;
        admission.Free();
        require(parallelAllowance,
            "Parallel discovery exceeded the shared worker allowance or failed to use its reserved second lane.");
        CheckPublicationNativeAllocation(require);
    }

    internal static void CheckPublicationNativeAllocation(Action<bool,string> require)
    {
        for(int capacity=0;capacity<=8;capacity++)for(int activeCaves=0;activeCaves<=capacity+1;activeCaves++)
        foreach(bool numerical in new[]{false,true})foreach(bool urgent in new[]{false,true})
        foreach(bool dependency in new[]{false,true})foreach(bool preferCave in new[]{false,true})
        {
            int reserved=TerrainWorkerAllocation.PublicationNativeReservation(capacity,activeCaves,
                numerical,urgent,dependency,preferCave);
            require(reserved is 0 or 1,"A publication dependency reserved more than one worker.");
            require(reserved==0||dependency&&!urgent&&capacity>activeCaves,
                "A missing dependency, urgent ground or occupied capacity admitted borrowed native work.");
            require(reserved==0||capacity==1||!numerical||capacity-activeCaves-reserved>=1,
                "A publication dependency consumed the last runnable numerical terrain lane.");
            require(reserved==0||capacity!=1||!numerical||preferCave,
                "One-worker native preparation bypassed its existing fair cave turn.");
            for(int activeTerrain=0;activeTerrain<=capacity;activeTerrain++)
            {
                int free=capacity-activeCaves-activeTerrain;
                int started=reserved>0&&free>0?1:0;
                require(started==0||activeCaves+activeTerrain+started<=capacity,
                    "Native admission exceeded the shared cap when actual terrain jobs were counted.");
            }
        }

        // A preview occupies the ordinary cave lane while distant terrain has
        // an endless backlog. Protecting a slot before refill must admit the
        // parent dependency as soon as one existing numerical job finishes.
        const int limit=4;
        int numericalJobs=3,nativeJobs=0,admittedAt=-1;
        for(int frame=0;frame<8;frame++)
        {
            int caveJobs=1+nativeJobs;
            int normal=TerrainWorkerAllocation.CaveReservation(limit,true,false,true,false,true);
            int borrowed=TerrainWorkerAllocation.PublicationNativeReservation(limit,caveJobs,true,false,nativeJobs==0,true);
            int terrainSlots=Math.Max(0,limit-Math.Max(caveJobs+borrowed,normal));
            require(normal==1&&terrainSlots>=1,"Dependency admission changed the generic cave budget or parked all terrain.");
            numericalJobs=Math.Max(0,numericalJobs-1);
            while(numericalJobs<terrainSlots)numericalJobs++; // sustained distant refill
            if(nativeJobs==0&&borrowed>0&&limit-numericalJobs-caveJobs>0)
            {nativeJobs=1;admittedAt=frame;}
            require(numericalJobs+1+nativeJobs<=limit,
                "A held preview plus native dependency exceeded the existing shared capacity.");
        }
        require(admittedAt==0&&nativeJobs==1&&numericalJobs==2,
            "Sustained nonurgent terrain refills starved an already generated parent's native publication dependency.");

        // Aggregate all authority streams before reserving. Per-stream spare
        // capacity is not a fresh global worker budget.
        foreach(var actors in new[]{new[]{1,1},new[]{1,1,1},new[]{0,2,0},new[]{2,2}})
        {
            int total=actors.Sum();
            int reserved=TerrainWorkerAllocation.PublicationNativeReservation(4,total,true,false,true,true);
            require(reserved==(total<=2?1:0),
                "Multi-authority admission ignored another stream's active preview/native jobs.");
        }
        require(TerrainWorkerAllocation.PublicationNativeReservation(2,1,false,false,true,false)==1&&
            TerrainWorkerAllocation.PublicationNativeReservation(2,1,true,false,true,false)==0,
            "Publication-only demand withheld an idle slot or genuine numerical demand lost its final lane.");

        var layout=new TerrainRingLayout(32,3,4000);
        var full=layout.Select(Vector2.Zero);
        var distant=full with{Patches=full.Patches.Where(p=>p.Key.Z==3&&p.OriginX>=4000&&p.OriginZ>=4000).Take(3).ToArray()};
        require(distant.Patches.Length==3,"The numerical-demand fixture lost its distant owners.");
        using var stream=new TerrainRingStream(new TerrainRingTopology());
        stream.Request(distant,32,1);
        require(stream.NeedsWorker&&!stream.NeedsUrgentWorker&&stream.HasNumericalWork,
            "The distant-backlog fixture did not retain nonurgent numerical demand.");
        while(stream.NextBuild(out _)){}
        require(stream.NeedsWorker&&!stream.NeedsUrgentWorker&&!stream.HasNumericalWork,
            "Publication acknowledgment was conflated with runnable numerical terrain demand.");
    }

    private static void CheckDependencies(Action<bool,string> require)
    {
        var parent=new TerrainRingLayout.Patch(new Vector3I(0,0,1),160,default);
        var children=TerrainRingLayout.Children(parent.Key)
            .Select(key=>new TerrainRingLayout.Patch(key,32,default)).ToArray();
        var independent=new TerrainRingLayout.Patch(new Vector3I(-1,0,0),32,default);
        var desired=children.Append(independent).ToArray();
        // Each transferred fine tile changes exactly one owned parent cell.
        // Check the production selector and actual topology index coverage,
        // including negative parent coordinates and a previously masked parent.
        foreach(var p in new[]{parent,new TerrainRingLayout.Patch(new Vector3I(-3,-2,1),160,default)})
        {
            var owned=p;
            var topology=new TerrainRingTopology();
            var childKeys=TerrainRingLayout.Children(p.Key);
            for(int index=0;index<childKeys.Length-1;index++)
            {
                var child=new TerrainRingLayout.Patch(childKeys[index],32,default);
                var old=owned;
                require(TerrainLocalPublication.TryCellTransfer(new[]{old},child,out var transfer),
                    "A ready full child could not independently remask its immediate parent.");
                owned=transfer.Remainder;
                require(transfer.Parent==old&&transfer.Child==child&&
                    owned.Hole.CoveredBits==(old.Hole.CoveredBits|(1u<<index)),
                    "A cell transfer modified unrelated parent ownership.");
                require(!owned.Contains(child.OriginX+16,child.OriginZ+16),
                    "A transferred child still overlapped its coarse parent.");
                var grid=topology.Get(20,true,owned.Hole);
                require(grid.Indices.Length==20*20*6*(24-index)/25,
                    "The actual remasked mesh still submitted triangles from a transferred cell.");
                for(int cell=0;cell<childKeys.Length;cell++)
                {
                    var key=childKeys[cell];
                    require(owned.Contains(key.X*32+16,key.Y*32+16)==(cell>index),
                        "An independent ownership transfer left a hole or duplicate in another child cell.");
                }
            }
            var last=new TerrainRingLayout.Patch(childKeys[^1],32,default);
            require(!TerrainLocalPublication.TryCellTransfer(new[]{owned},last,out _),
                "A fully masked parent should use the normal retirement transaction.");
        }
        var dependencies=TerrainPublicationDependencies.Build(new[]{parent},desired);
        var dependencyWorkspace=new TerrainPublicationDependencies.Workspace(desired,null);
        foreach(var published in new[]{new[]{parent},Array.Empty<TerrainRingLayout.Patch>(),new[]{independent,parent},new[]{parent}})
        {
            var cached=dependencyWorkspace.Build(published);
            var fresh=TerrainPublicationDependencies.Build(published,desired);
            require(cached.Count==fresh.Count&&fresh.All(pair=>cached.TryGetValue(pair.Key,out var component)&&component==pair.Value),
                "Cached publication dependencies changed after the published cut changed.");
        }
        require(children.Select(p=>dependencies[p]).Distinct().Count()==1&&
            dependencies[independent]!=dependencies[children[0]],
            "Replacement collision/ownership dependencies did not form a local priority component.");
        var ready=children.Skip(1).Append(independent).ToHashSet();
        var partial=TerrainLocalPublication.Select(new[]{parent},desired,ready);
        require(partial is not null&&partial.Contains(parent)&&partial.Contains(independent)&&partial.Length==2,
            "An incomplete nearby replacement removed old safe coverage or blocked unrelated ready terrain.");
        ready.Add(children[0]);
        var complete=TerrainLocalPublication.Select(new[]{parent},desired,ready);
        require(complete is not null&&complete.ToHashSet().SetEquals(desired),
            "A complete local replacement closure could not publish independently.");

        TerrainRingLayout.Patch Fine(int x)=>new(new Vector3I(x,0,0),32,default);
        var near=new[]{Fine(0),Fine(1)};var far=new[]{Fine(10),Fine(11)};
        var unrelated=Fine(5);var patches=near.Concat(far).Append(unrelated).ToArray();
        var groups=TerrainPublicationDependencies.EntranceGroups(patches,p=>p!=unrelated);
        require(groups.Length==2&&groups.All(g=>g.Count==2),
            "Unrelated entrances were joined into one global terrain transaction.");
        var available=near.Append(unrelated).ToHashSet();
        var local=TerrainLocalPublication.Select(Array.Empty<TerrainRingLayout.Patch>(),patches,available,
            entranceGroups:groups);
        require(local is not null&&local.ToHashSet().SetEquals(available),
            "A distant unready entrance blocked a complete nearby mouth and ordinary terrain.");
        // A ready independent tile must publish even when the first ranked
        // owner is deliberately unavailable. A wholly obsolete owner can
        // retire without an unrelated replacement finishing.
        var obsolete=Fine(-50);
        var independentCut=TerrainLocalPublication.Select(new[]{obsolete},patches,
            new HashSet<TerrainRingLayout.Patch>{unrelated},additionBudget:1,entranceGroups:groups);
        require(independentCut is not null&&independentCut.ToHashSet().SetEquals(new[]{obsolete,unrelated}),
            "Missing central terrain or an obsolete distant tile blocked a ready independent owner.");
        var retired=TerrainLocalPublication.Select(new[]{obsolete,unrelated},patches,
            new HashSet<TerrainRingLayout.Patch>{unrelated},additionBudget:1,entranceGroups:groups,retireObsolete:true);
        require(retired is not null&&retired.SequenceEqual(new[]{unrelated}),
            "A wholly obsolete owner remained resident without a coverage dependency.");
        var protectedRetirement=TerrainLocalPublication.Select(new[]{obsolete,unrelated},patches,
            new HashSet<TerrainRingLayout.Patch>{unrelated},additionBudget:1,entranceGroups:groups,
            retireObsolete:true,protectedOwners:new(){obsolete});
        require(protectedRetirement is null,"Retirement bypassed an affected cave parent.");
        var batch=TerrainLocalPublication.Select(Array.Empty<TerrainRingLayout.Patch>(),patches,
            patches.ToHashSet(),additionBudget:8,entranceGroups:groups,protectedOwners:near.Concat(far).ToHashSet());
        require(batch is not null&&batch.ToHashSet().SetEquals(near),
            "Protected mouth publication was batched with unrelated terrain.");
        var twoOrdinary=new[]{Fine(20),Fine(25)};
        var budgeted=TerrainLocalPublication.Select(Array.Empty<TerrainRingLayout.Patch>(),
            twoOrdinary.Append(near[0]).ToArray(),twoOrdinary.ToHashSet(),additionBudget:8);
        require(budgeted is not null&&budgeted.ToHashSet().SetEquals(twoOrdinary),
            "Already ready independent ordinary work was not admitted within its budget.");
        require(TerrainLocalPublication.CanRebase(new[]{obsolete},new[]{obsolete,unrelated},patches),
            "Compatible ready publication was discarded on a harmless recenter.");
        require(!TerrainLocalPublication.CanRebase(new[]{obsolete},new[]{obsolete,unrelated},near),
            "An obsolete staged owner was admitted after a recenter.");
        require(!TerrainLocalPublication.CanRebase(new[]{parent},new[]{children[0]},children),
            "A stale retirement left an uncovered part of the latest request.");
        require(TerrainLocalPublication.CanRebase(new[]{parent},children,children.Append(unrelated).ToArray()),
            "A complete local replacement became invalid when an unrelated owner was requested.");
        var incomplete=TerrainLocalPublication.Select(Array.Empty<TerrainRingLayout.Patch>(),patches,
            new HashSet<TerrainRingLayout.Patch>{near[0]},entranceGroups:groups);
        require(incomplete is null,"A partial mouth transaction exposed ground without its complete local replacement.");
        var entranceDependencies=TerrainPublicationDependencies.Build(Array.Empty<TerrainRingLayout.Patch>(),patches,groups);
        require(entranceDependencies[near[0]]==entranceDependencies[near[1]]&&
            entranceDependencies[near[0]]!=entranceDependencies[far[0]],
            "Entrance dependency priority crossed an unrelated terrain region.");
    }
}
