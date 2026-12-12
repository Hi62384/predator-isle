using Godot;
using PredatorIsle.Terrain;
using System;
using System.Linq;

namespace PredatorIsle.Checks;

internal static class TerrainFlightSchedulingChecks
{
    internal static void Run(Action<bool,string> require)
    {
        foreach(var anchor in new[]{new Vector2(1,1),new Vector2(-12001,3999),new Vector2(23456,-34567)})
        {
            var plan=new TerrainRingLayout(32,3,23328).Select(anchor);
            var far=plan.Residency!.Value.Far;
            require(plan.Patches.All(p=>p.Key.Z<4&&p.Size<=4000),
                "Outer distance layers introduced a forbidden larger physical terrain chunk.");
            foreach(int layer in new[]{3,4,5})
            {
                var band=plan.Patches.Where(p=>p.Key.Z==3&&TerrainRingResidency.DistanceLayer(
                    new(p.Key.X,p.Key.Y),far.Anchor)==layer).ToArray();
                require(band.Length==(layer-1)*8&&band.All(p=>p.Size==4000),
                    "A world-aligned4km outer distance layer was missing cells or changing physical dimensions.");
            }
        }
        foreach(var origin in new[]{Vector2I.Zero,new Vector2I(-1,-1)})
        {
            var coarse=new TerrainRingLayout.Patch(new Vector3I(origin.X,origin.Y,1),160,
                new TerrainRingLayout.Mask(2,2,3,3));
            var fine=new TerrainRingLayout.Patch(new Vector3I(origin.X*5+2,origin.Y*5+2,0),32,default);
            var complete=new TerrainRingLayout.Plan(new[]{coarse,fine},coarse.Bounds,Vector2.Zero,32,1);
            require(TerrainRingStream.CoveredBounds(coarse with{Hole=default},complete),
                "Mixed ownership failed the exact visual-coverage proof.");
            require(!TerrainRingStream.CoveredBounds(coarse with{Hole=default},complete with{Patches=new[]{coarse}}),
                "A missing interior cell was treated as covered because its outer corners had terrain.");
            require(!TerrainRingStream.CoveredBounds(coarse with{Key=coarse.Key+new Vector3I(1,0,0)},complete),
                "Preview coverage proof extended beyond committed terrain.");
        }
        foreach(var camera in new[]{new Vector2(16,16),new Vector2(-31,65)})
        {
            var coarse=new TerrainRingLayout.Patch(new Vector3I((int)Math.Floor(camera.X/160),
                (int)Math.Floor(camera.Y/160),1),160,default);
            var pending=new TerrainRingLayout.Plan(new[]{coarse},coarse.Bounds,camera,32,2);
            using var stream=new TerrainRingStream(new TerrainRingTopology());
            stream.Request(pending,32,1);
            stream.FollowCamera(camera,true,new Vector2(0,-105));
            require(stream.NextBuild(out var next)&&next.Patch.Key.Z==0,
                "A fast-moving camera matching the requested anchor was misclassified as stationary startup.");
            var initial=stream.FlightFocus;
            stream.FollowCamera(camera,true,new Vector2(105,0));
            require(stream.FlightFocus!=initial&&stream.NextBuild(out next)&&next.Patch.Key.Z==0,
                "A turn within one cell retained obsolete forward interest or lost near priority.");
            var middle=new Vector2I((int)Math.Floor(camera.X/800),(int)Math.Floor(camera.Y/800));
            require(stream.HasFlightTile(new Vector3I(middle.X+1,middle.Y,2))&&
                !stream.HasFlightTile(new Vector3I(middle.X-1,middle.Y,2))&&
                !stream.HasFlightTile(new Vector3I(middle.X,middle.Y+1,2)),
                "The 800 m preview queue did not follow the turn or retained unrelated side work.");
            require(stream.HasFlightTile(new Vector3I(middle.X+1,middle.Y-1,2))&&
                stream.HasFlightTile(new Vector3I(middle.X+1,middle.Y+1,2)),
                "The forward 800 m strip omitted its side tiles during straight flight.");
            require(Enumerable.Range(-2,5).All(side=>stream.HasFlightTile(new Vector3I(middle.X+3,middle.Y+side,2)))&&
                !stream.HasFlightTile(new Vector3I(middle.X-3,middle.Y,2)),
                "The next outer edge of the 800 m window was not prefetched in the travel direction.");
            var center=(Vector2I)(camera/32).Floor();
            var rim=center+new Vector2I(0,3);
            var rimKey=new Vector3I(rim.X,rim.Y,0);
            require(!stream.HasFlightTile(rimKey),"The rim fixture unexpectedly overlaps ordinary flight interest.");
            stream.RequireSurfaceRegions(new[]{new Rect2((Vector2)rim*32,Vector2.One*32)});
            stream.FollowCamera(camera,true,new Vector2(105,0));
            require(stream.HasFlightTile(rimKey),"A new nearby entrance rim did not refresh the unchanged flight window.");
            stream.EntranceSupport=patch=>patch.Key==rimKey;
            stream.EntranceSupportVersion++;
            stream.FollowCamera(camera,true,new Vector2(105,0));
            require(!stream.HasFlightTile(rimKey),"A cave-owned cell was queued as ordinary rim terrain.");
            stream.EntranceSupport=null;
            stream.EntranceSupportVersion++;
            var leadRim=stream.FlightFocus+new Vector2I(ChunkTerrain.FineRimPrefetchRadius,0);
            var leadKey=new Vector3I(leadRim.X,leadRim.Y,0);
            stream.RequireSurfaceRegions(new[]{new Rect2((Vector2)leadRim*32,Vector2.One*32)});
            stream.FollowCamera(camera,true,new Vector2(105,0));
            require(stream.HasFlightTile(leadKey),"A rim near the forward flight focus was not queued ahead of the camera.");
            stream.RequireSurfaceRegions(Array.Empty<Rect2>());
            stream.FollowCamera(camera,true,new Vector2(105,0));
            require(!stream.HasFlightTile(rimKey)&&!stream.HasFlightTile(leadKey),"A retired entrance rim left speculative flight work behind.");
            stream.FollowCamera(camera,false);
            using var profile=stream.Profile;
            require(!profile["flight_interest_active"].AsBool()&&profile["flight_queue_patches"].AsInt32()==0,
                "Disabled flight interest retained speculative work.");
        }
        require(TerrainRingStream.RetainForwardFlightProduct(new Vector2I(3,1),Vector2I.Zero,new Vector2(105,0))&&
            TerrainRingStream.RetainForwardFlightProduct(new Vector2I(2,1),Vector2I.Zero,new Vector2(105,0))&&
            !TerrainRingStream.RetainForwardFlightProduct(new Vector2I(-1,1),Vector2I.Zero,new Vector2(105,0))&&
            !TerrainRingStream.RetainForwardFlightProduct(new Vector2I(3,3),Vector2I.Zero,new Vector2(105,0))&&
            !TerrainRingStream.RetainForwardFlightProduct(new Vector2I(3,1),Vector2I.Zero,new Vector2(-105,0)),
            "Forward flight products were dropped too early or survived behind a turn/outside the bounded window.");
        {
            var camera=new Vector2(16,16);
            var coarse=new TerrainRingLayout.Patch(new Vector3I(0,0,1),160,default);
            var plan=new TerrainRingLayout.Plan(new[]{coarse},coarse.Bounds,camera,32,2);
            using var stream=new TerrainRingStream(new TerrainRingTopology());
            stream.Request(plan,32,1);
            var published=new Vector2I(-1,0);var pendingMouth=new Vector2I(1,0);
            stream.EntranceSupport=patch=>
            {
                var cell=new Vector2I(patch.Key.X,patch.Key.Y);
                return cell.X is >= -2 and <= -1 && cell.Y is >= 0 and <= 1 ||
                    cell.X is >= 2 and <= 3 && cell.Y is >= 0 and <= 1;
            };
            stream.RequireSurfaceRegions(ChunkTerrain.CaveRimSupportRegions(
                new[]{pendingMouth},new[]{published},32));
            stream.FollowCamera(camera,true,new Vector2(105,0));
            require(stream.HasFlightTile(new Vector3I(-3,0,0))&&stream.HasFlightTile(new Vector3I(4,0,0)),
                "A pending entrance displaced the fine rim of an already published cave");
            stream.RequireSurfaceRegions(ChunkTerrain.CaveRimSupportRegions(
                new[]{pendingMouth},Array.Empty<Vector2I>(),32));
            stream.FollowCamera(camera,true,new Vector2(105,0));
            require(!stream.HasFlightTile(new Vector3I(-3,0,0))&&stream.HasFlightTile(new Vector3I(4,0,0)),
                "Removing a published cave retained its fine rim interest");
            var urgent=new Vector2I(-3,0);
            stream.RequireUrgentCaveRims(new[]{urgent});
            stream.FollowCamera(camera,true,new Vector2(105,0));
            var urgentState=stream.FineWorkState(urgent);
            require(stream.HasFlightTile(new Vector3I(urgent.X,urgent.Y,0))&&urgentState["tier"].AsInt32()==1&&
                stream.NextBuild(out var immediate)&&immediate.Patch.Contains(camera.X,camera.Y),
                "A mismatched cave rim did not become urgent or displaced the player footprint");
            stream.RequireUrgentCaveRims(Array.Empty<Vector2I>());
            stream.FollowCamera(camera,true,new Vector2(105,0));
            require(!stream.HasFlightTile(new Vector3I(urgent.X,urgent.Y,0)),
                "A repaired cave rim retained urgent flight work");
        }
        {
            var camera=new Vector2(16,16);
            var rim=new Vector2I(3,0);
            var requestedRim=new TerrainRingLayout.Patch(new Vector3I(rim.X,rim.Y,0),32,default);
            var plan=new TerrainRingLayout.Plan(new[]{requestedRim},requestedRim.Bounds,camera,32,2);
            using var stream=new TerrainRingStream(new TerrainRingTopology());
            stream.Request(plan,32,1);
            stream.RequireSurfaceRegions(new[]{new Rect2((Vector2)rim*32,Vector2.One*32)});
            stream.FollowCamera(camera,true,new Vector2(105,0));
            var state=stream.FineWorkState(rim);
            require(state["requested"].AsBool()&&state["tier"].AsInt32()==1,
                "A requested cave rim was demoted below speculative terrain.");
            require(stream.NextBuild(out var immediate)&&immediate.Patch.Contains(camera.X,camera.Y),
                "Prioritizing a requested cave rim displaced the camera footprint.");
        }
        {
            // Reproduce the first walking entrance's mixed ring stall: a
            // middle owner of its exposed rim previously ranked below all
            // unrelated ordinary near/middle tiles. No promotion of a
            // retired mouth, no change to ownership or camera priority.
            var camera=new Vector2(16,16);
            var immediate=new TerrainRingLayout.Patch(new Vector3I(0,0,0),32,default);
            var unrelated=new TerrainRingLayout.Patch(new Vector3I(3,0,0),32,default);
            var rimOwner=new TerrainRingLayout.Patch(new Vector3I(1,0,1),160,default);
            var plan=new TerrainRingLayout.Plan(new[]{immediate,unrelated,rimOwner},
                new Rect2(0,0,320,160),camera,32,2);
            using var stream=new TerrainRingStream(new TerrainRingTopology());
            stream.Request(plan,32,1);
            var rim=new[]{new Rect2(160,0,32,32)};
            stream.RequireSurfaceRegions(rim);
            stream.RequirePendingEntranceRegions(rim);
            require(stream.NextBuild(out var first)&&first.Patch==immediate,
                "Pending coarse entrance rim displaced the camera footprint");
            require(stream.NextBuild(out var second)&&second.Patch==rimOwner,
                "A required coarse cave rim waited behind unrelated near terrain");
            require(stream.NextBuild(out var third)&&third.Patch==unrelated,
                "Prioritizing the cave rim lost another requested owner");
            using var retired=new TerrainRingStream(new TerrainRingTopology());
            retired.Request(plan,32,1);
            retired.RequireSurfaceRegions(rim);
            retired.RequirePendingEntranceRegions(rim);
            retired.RequirePendingEntranceRegions(Array.Empty<Rect2>());
            require(retired.NextBuild(out first)&&first.Patch==immediate&&
                retired.NextBuild(out second)&&second.Patch==unrelated&&
                retired.NextBuild(out third)&&third.Patch==rimOwner,
                "A retired entrance left its coarse owner at urgent priority");
        }
        {
            var camera=new Vector2(16,16);
            var forward=new TerrainRingLayout.Patch(new Vector3I(1,0,2),800,default);
            var plan=new TerrainRingLayout.Plan(new[]{forward},forward.Bounds,camera,32,2);
            using var stream=new TerrainRingStream(new TerrainRingTopology());
            stream.Request(plan,32,1);
            stream.FollowCamera(camera,true,new Vector2(105,0));
            var state=stream.FlightTileWorkState(forward.Key);
            require(state["queued"].AsBool()&&state["requested"].AsBool()&&state["tier"].AsInt32()==2,
                "A requested forward ring 3 preview was left behind ordinary speculative work");
            require(stream.NextBuild(out var immediate)&&immediate.Patch.Key.Z==0&&
                immediate.Patch.Contains(camera.X,camera.Y),
                "Forward ring 3 work displaced the player's immediate ground");
        }
        var distant=new TerrainRingLayout.Patch(new Vector3I(0,0,3),4000,default);
        var ring3=new TerrainRingLayout.Patch(new Vector3I(0,0,2),800,default);
        var fallback=new TerrainRingLayout.Plan(new[]{distant},distant.Bounds,Vector2.Zero,32,3);
        require(TerrainRingStream.CoveredBounds(ring3,fallback),"Coarse fallback did not provide terrain coverage");
        require(!TerrainRingStream.CoveredBounds(ring3,fallback,2),"A 4 km fallback incorrectly satisfied 800 m preview detail");
    }
}
