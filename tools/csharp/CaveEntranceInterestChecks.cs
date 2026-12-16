using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using PredatorIsle.Caves;
using PredatorIsle.Terrain;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

internal static class CaveEntranceInterestChecks
{
    internal static void Run(Action<bool,string> require)
    {
        require(CaveStreamer.DeferInitialEntranceForecast(false,true,true)&&
            !CaveStreamer.DeferInitialEntranceForecast(true,true,true)&&
            !CaveStreamer.DeferInitialEntranceForecast(false,false,true)&&
            !CaveStreamer.DeferInitialEntranceForecast(false,true,false),
            "Directional forecasts must yield only to a nearby unpublished entrance in preparation");
        require(!CaveStreamer.CanSpeculateSuccessor(false,false,false),
            "A speculative successor may consume the first entrance's ground-cut lane");
        require(CaveStreamer.CanSpeculateSuccessor(false,true,false)&&
            CaveStreamer.CanSpeculateSuccessor(false,false,true)&&
            CaveStreamer.CanSpeculateSuccessor(true,false,false),
            "A ready ground path or existing committed cut unnecessarily disables successor overlap");
        require(!CaveStreamer.CanPrewarmFollowingEntrance(2,0,0,true)&&
            CaveStreamer.CanPrewarmFollowingEntrance(3,0,0,true)&&
            !CaveStreamer.CanPrewarmFollowingEntrance(2,1,1,true)&&
            CaveStreamer.CanPrewarmFollowingEntrance(2,0,1,true)&&
            CaveStreamer.CanPrewarmFollowingEntrance(2,0,0,false),
            "Successor cache prewarm consumed current ground/native preparation capacity or blocked genuine spare capacity.");
        using var host=new ChunkTerrain{nested_rings=false};
        using var stream=new CaveStreamer{configuration=GD.Load<Resource>("res://config/caves/cave_settings.tres"),host=host};
        try
        {
        // Only an exact active canonical preview owns the pending ocean
        // request; a canceled/mismatched preview must not block fallback.
        using(var sampled=new D{[new Vector2I(5,2)]=true})
        using(var different=new D{[new Vector2I(6,2)]=true})
        {
            const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
            var preview=typeof(CaveStreamer).GetField("previewPending",flags)!;
            var attempted=typeof(CaveStreamer).GetField("attemptedColumns",flags)!;
            attempted.SetValue(stream,sampled);preview.SetValue(stream,true);
            try
            {
                require(stream.PreparingEntranceOceanSamples(sampled)&&
                    !stream.PreparingEntranceOceanSamples(different),
                    "Ocean prewarm confused different worker-owned entrance requests.");
                preview.SetValue(stream,false);
                require(!stream.PreparingEntranceOceanSamples(sampled),
                    "A canceled preview still suppressed ocean sampling fallback.");
            }
            finally {preview.SetValue(stream,false);attempted.SetValue(stream,null);}
        }
        var left=new D{[new Vector2I(23,0)]=true,[new Vector2I(23,1)]=true};
        var right=new D{[new Vector2I(24,0)]=true,[new Vector2I(24,1)]=true};
        D Mouth(float x,D columns)=>new(){["point"]=new Vector3(x,25,32),["columns"]=columns};
        var mouths=new A{Mouth(1496,left),Mouth(1576,right)};
        stream._bundle=new D{["entrances"]=mouths};
        require(stream._surface_columns.Count==0&&stream.EntranceInStreamingRange(new Vector3(1496,25,32),96)&&
            !stream.EntranceInStreamingRange(new Vector3(1496,1000,32),96),
            "Unpublished entrance preparation lost proximity or ignored vertical distance");
        var partial=new D{[new Vector2I(23,0)]=true};
        var retainedPartial=stream.RetainedSurfaceColumns(new Vector3(1496,25,32),partial,true);
        require(retainedPartial.RecursiveEqual(partial),
            "A nearby partially published mouth was not retained exactly as committed");
        require(stream.RetainedSurfaceColumns(new Vector3(1496,25,32),partial,false).Count==0,
            "An uncommitted mouth was treated as a published surface");
        foreach(float y in new[]{25f,-75f,-500f,-1000f,1525f})
        {
            var point=new Vector3(1536,y,32);var selected=stream.nearby_columns(point);
            require(selected.Count==2&&left.Keys.All(selected.ContainsKey),
                "Nearest independent mouth was coupled to another unpublished entrance at height "+y);
            // Discovery ordering must not remove an otherwise admitted mouth.
            stream._bundle["entrances"]=new A{mouths[1],mouths[0]};
            var reversed=stream.nearby_columns(point);
            require(reversed.RecursiveEqual(selected),"Nearby entrance union depends on discovery order");
            stream._bundle["entrances"]=mouths;
            stream._surface_columns=selected;
            stream._surface_transaction=new CaveSurfaceTransaction{committed=true};
            var next=stream.nearby_columns(point);
            require(next.Count==4&&left.Keys.All(next.ContainsKey)&&right.Keys.All(next.ContainsKey),
                "The next independent entrance was permanently suppressed after the first published");
            stream._surface_transaction=null;stream._surface_columns=new D();
        }
        stream._surface_columns=left;stream._surface_transaction=new CaveSurfaceTransaction{committed=true};
        var distantPublished=stream.nearby_columns(new Vector3(900,-500,32));
        require(distantPublished.Count==4&&left.Keys.All(distantPublished.ContainsKey)&&right.Keys.All(distantPublished.ContainsKey),
            "A published mouth outside the retention envelope permanently suppressed the next eligible exit");
        stream._surface_transaction=null;stream._surface_columns=new D();
        var large=new D();for(int i=0;i<64;i++)large[new Vector2I(100+i,100)]=true;
        // The nearest small mouth stays admitted. A larger candidate that
        // cannot fit must not abort consideration of another small mouth.
        stream._bundle["entrances"]=new A{Mouth(1535,left),Mouth(1534,large),Mouth(1533,right)};
        var initial=stream.nearby_columns(new Vector3(1536,-500,32));
        require(initial.Count==2&&left.Keys.All(initial.ContainsKey),"The nearest small entrance was not admitted first");
        stream._surface_columns=initial;stream._surface_transaction=new CaveSurfaceTransaction{committed=true};
        var bounded=stream.nearby_columns(new Vector3(1536,-500,32));
        require(bounded.Count==4&&left.Keys.All(bounded.ContainsKey)&&right.Keys.All(bounded.ContainsKey),
            "An over-budget mouth suppressed other valid nearby entrances");
        require(bounded.Count<=64,"Combined entrance mask exceeded its immutable surface budget");
        stream._surface_transaction=null;stream._surface_columns=new D();
        var west=new D();var east=new D();
        for(int i=0;i<33;i++){west[new Vector2I(200+i,0)]=true;east[new Vector2I(300+i,0)]=true;}
        var westMouth=Mouth(1496,west);var eastMouth=Mouth(1576,east);
        stream._bundle["entrances"]=new A{eastMouth,westMouth};
        var tie=stream.nearby_columns(new Vector3(1536,-500,32));
        stream._bundle["entrances"]=new A{westMouth,eastMouth};
        require(tie.Count==33&&tie.RecursiveEqual(stream.nearby_columns(new Vector3(1536,-500,32))),
            "Equal-distance mouths exceeding the shared budget depend on discovery order");
        }
        finally{stream.Free();host.Free();}
        CheckBlockedRimLookahead(require);
    }

    private static void CheckBlockedRimLookahead(Action<bool,string> require)
    {
        using var host=new ChunkTerrain{nested_rings=true};
        using var stream=new CaveStreamer{configuration=GD.Load<Resource>("res://config/caves/cave_settings.tres"),host=host};
        using var arrays=new A();arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex]=new[]{Vector3.Zero,Vector3.Right*160,Vector3.Back*160,new Vector3(160,0,160)};
        var topology=new TerrainRingTopology().Get(1,false,TerrainRingLayout.Mask.None);
        arrays[(int)Mesh.ArrayType.Index]=topology.Indices.ToArray();
        var layoutField=typeof(ChunkTerrain).GetField("ringLayout",BindingFlags.Instance|BindingFlags.NonPublic)!;
        var renderField=typeof(ChunkTerrain).GetField("committedRender",BindingFlags.Instance|BindingFlags.NonPublic)!;
        layoutField.SetValue(host,new TerrainRingLayout(32,1,4000));
        void PublishThrough(int lastX)
        {
            // Install immutable published sources, as a normal commit does.
            // The production rim predicate still resolves each external 32m
            // cell through the real ownership lookup and its coverage cache.
            var published=new Dictionary<Vector3I,TerrainRingMeshGeometry.Data>();
            for(int z=-1;z<=0;z++)for(int x=-1;x<=lastX;x++)
            {
                var patch=new TerrainRingLayout.Patch(new Vector3I(x,z,1),160,default);
                published[patch.Key]=new TerrainRingMeshGeometry.Data(patch,topology,arrays,
                    Array.Empty<byte>(),0,0,-1,Array.Empty<byte>(),0);
            }
            renderField.SetValue(host,published);
        }
        D Column(int x)=>new(){[new Vector2I(x,0)]=true};
        D Mouth(float x,int column)=>new(){["point"]=new Vector3(x,25,32),["columns"]=Column(column)};
        try
        {
            stream._bundle=new D{["entrances"]=new A{Mouth(32,0),Mouth(96,1),Mouth(300,4),Mouth(500,7)}};
            byte[] originalMap=GD.VarToBytes(stream._bundle);
            PublishThrough(-2);
            var first=stream.nearby_columns(Vector3.Zero);
            require(first.Count==1&&first.ContainsKey(Vector2I.Zero)&&
                stream.PendingRimColumns.Count==2&&first.Keys.All(stream.PendingRimColumns.ContainsKey)&&
                stream.PendingRimColumns.ContainsKey(new Vector2I(1,0))&&
                !stream.PendingRimColumns.ContainsKey(new Vector2I(4,0)),
                "A close first mouth lost its own support or the bounded one-mouth lookahead.");
            stream._detail_columns=first.Duplicate();
            var foreground=stream.ForegroundEntranceRimColumns(Vector3.Zero);
            require(foreground is not null&&foreground.RecursiveEqual(first)&&
                !foreground.ContainsKey(new Vector2I(1,0)),
                "The exact foreground rim included a speculative successor instead of only the admitted cut.");
            var initialRim=stream.PendingRimColumns;
            require(stream.PreparationColumns(Vector3.Zero).RecursiveEqual(first)&&
                ReferenceEquals(initialRim,stream.PendingRimColumns),
                "Repeated initial rim requests changed the stable demand or blocked hidden extraction.");
            stream._detail_columns=new D();

            // Exercise the real scheduler, including a missing coarse owner
            // outside the immediate player footprint. Only the exact border
            // cells contribute; no interior cell or successor mouth is added.
            var layout=(TerrainRingLayout)layoutField.GetValue(host)!;
            var plan=layout.Select(Vector2.Zero);
            using(var scheduler=new TerrainRingStream(new TerrainRingTopology()))
            {
                scheduler.Request(plan,32,1);
                var owners=new HashSet<Vector3I>();
                using var missing=Column(4);
                host.CollectMissingEntranceRimOwners(missing,plan,owners);
                var cells=new[]{new Vector2I(7,0),new Vector2I(7,1),
                    new Vector2I(10,0),new Vector2I(10,1),
                    new Vector2I(8,-1),new Vector2I(9,-1),
                    new Vector2I(8,2),new Vector2I(9,2)};
                var expected=cells.Select(cell=>plan.Owner((cell.X+.5)*32,(cell.Y+.5)*32))
                    .Where(owner=>owner.HasValue).Select(owner=>owner!.Value.Key).ToHashSet();
                require(expected.Count>0&&owners.SetEquals(expected),
                    "Initial rim scheduling promoted an unrelated owner or missed an exact external cell.");
                Dictionary<Vector3I,int> Priorities()
                {
                    using var pending=scheduler.PendingWork;
                    return pending.Select(value=>value.AsGodotDictionary()).ToDictionary(
                        row=>row["key"].AsVector3I(),row=>row["effective_priority"].AsInt32());
                }
                var before=Priorities();
                require(owners.Any(key=>before[key]>1),
                    "Foreground rim priority fixture has no deferred owner to promote.");
                scheduler.RequireForegroundEntranceRimOwners(owners);
                var during=Priorities();
                require(owners.All(key=>during[key]<=1)&&
                    before.Where(pair=>!owners.Contains(pair.Key)).All(pair=>during[pair.Key]==pair.Value),
                    "Required rim work failed to advance independently of unrelated terrain priorities.");
                var rimPreviews=new HashSet<Vector2I>();
                host.CollectMissingEntranceRimOwners(missing,plan,owners,new Vector2I(5,0),rimPreviews);
                var expectedPreviews=cells.Where(cell=>Math.Max(Math.Abs(cell.X-5),Math.Abs(cell.Y))<=ChunkTerrain.FineRimRadius&&
                    plan.Owner((cell.X+.5)*32,(cell.Y+.5)*32) is {} owner&&owner.Key.Z>0).ToHashSet();
                require(expectedPreviews.Count>0&&rimPreviews.SetEquals(expectedPreviews),
                    "Missing near rim cells did not select only the bounded fine previews for coarse owners.");
                scheduler.RequireForegroundEntranceRimOwners(owners,rimPreviews);
                scheduler.FollowCamera(Vector2.Zero,false);
                require(!scheduler.HasFlightInterest&&rimPreviews.All(cell=>scheduler.HasFlightTile(new Vector3I(cell.X,cell.Y,0)))&&
                    !scheduler.HasFlightTile(Vector3I.Zero),
                    "Stationary rim preparation did not enqueue exactly the local entrance support.");
                scheduler.RequireForegroundEntranceRimOwners(Array.Empty<Vector3I>());
                scheduler.FollowCamera(Vector2.Zero,false);
                require(rimPreviews.All(cell=>!scheduler.HasFlightTile(new Vector3I(cell.X,cell.Y,0))),
                    "Released cave rim support retained flight work.");
                var after=Priorities();
                require(before.All(pair=>after[pair.Key]==pair.Value),
                    "Retiring the initial rim demand left unrelated urgent priorities behind.");
            }
            PublishThrough(0);
            var firstAndReady=Column(0);firstAndReady[new Vector2I(1,0)]=true;
            require(host.HasCaveRimCoverage(firstAndReady)&&!host.HasCaveRimCoverage(Column(4)),
                "Rim lookahead fixture did not cover the next mouth while leaving the later mouth unsupported");
            var admitted=stream.nearby_columns(Vector3.Zero);
            require(admitted.Count==1&&admitted.ContainsKey(Vector2I.Zero),
                "Looking ahead at a missing rim coupled another opening into the current publication");
            require(stream.PendingRimColumns.Count==2&&stream.PendingRimColumns.ContainsKey(Vector2I.Zero)&&
                stream.PendingRimColumns.ContainsKey(new Vector2I(4,0))&&
                !stream.PendingRimColumns.ContainsKey(new Vector2I(1,0))&&!stream.PendingRimColumns.ContainsKey(new Vector2I(7,0)),
                "An already-covered next mouth hid the first actually missing rim or requested multiple new rims");
            var pending=stream.PendingRimColumns;
            require(stream.nearby_columns(Vector3.Zero).RecursiveEqual(admitted)&&ReferenceEquals(pending,stream.PendingRimColumns),
                "Unchanged first-missing-rim lookahead invalidated priority identity or changed mouth admission");
            PublishThrough(2);
            require(host.HasCaveRimCoverage(Column(4))&&!host.HasCaveRimCoverage(Column(7)),
                "Rim progression fixture did not resolve exactly the first missing support");
            require(stream.nearby_columns(Vector3.Zero).RecursiveEqual(admitted)&&stream.PendingRimColumns.Count==2&&
                stream.PendingRimColumns.ContainsKey(new Vector2I(7,0))&&!stream.PendingRimColumns.ContainsKey(new Vector2I(4,0)),
                "Resolving one rim did not advance bounded support demand independently of mouth publication");
            require(originalMap.AsSpan().SequenceEqual(GD.VarToBytes(stream._bundle)),
                "Rim lookahead mutated the canonical entrance map");
        }
        finally{stream.Free();host.Free();}
    }
}
