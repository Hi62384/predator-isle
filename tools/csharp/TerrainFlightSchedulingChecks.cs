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
            var pending=new TerrainRingLayout.Plan(new[]{coarse},coarse.Bounds,camera,32,1);
            using var stream=new TerrainRingStream(new TerrainRingTopology());
            stream.Request(pending,32,1);
            stream.FollowCamera(camera,true,new Vector2(0,-105));
            require(stream.NextBuild(out var next)&&next.Patch.Key.Z==0,
                "A fast-moving camera matching the requested anchor was misclassified as stationary startup.");
            var initial=stream.FlightFocus;
            stream.FollowCamera(camera,true,new Vector2(105,0));
            require(stream.FlightFocus!=initial&&stream.NextBuild(out next)&&next.Patch.Key.Z==0,
                "A turn within one cell retained obsolete forward interest or lost near priority.");
            stream.FollowCamera(camera,false);
            using var profile=stream.Profile;
            require(!profile["flight_interest_active"].AsBool()&&profile["flight_queue_patches"].AsInt32()==0,
                "Disabled flight interest retained speculative work.");
        }
    }
}
