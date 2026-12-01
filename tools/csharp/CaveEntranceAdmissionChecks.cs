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

/// <summary>Admission across one hidden upload and the one completed cache slot.</summary>
internal static class CaveEntranceAdmissionChecks
{
    internal static D Run(Action<bool,string> require)
    {
        using var host=new ChunkTerrain{nested_rings=true,upload_budget_ms=1.5};
        using var stream=new CaveStreamer{host=host,
            configuration=GD.Load<Resource>("res://config/caves/cave_settings.tres")};
        using var arrays=new A();arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex]=new[]{Vector3.Zero,Vector3.Right*160,Vector3.Back*160,new Vector3(160,0,160)};
        var topology=new TerrainRingTopology().Get(1,false,TerrainRingLayout.Mask.None);
        arrays[(int)Mesh.ArrayType.Index]=topology.Indices.ToArray();
        const BindingFlags fields=BindingFlags.Instance|BindingFlags.NonPublic;
        var uploadField=typeof(CaveStreamer).GetField("initialUpload",fields)!;
        var readyField=typeof(CaveStreamer).GetField("generatedSurface",fields)!;
        var previewField=typeof(CaveStreamer).GetField("previewPending",fields)!;
        var capacityField=typeof(CaveStreamer).GetField("auxiliaryWorkerLimit",fields)!;
        var renderField=typeof(ChunkTerrain).GetField("committedRender",fields)!;
        typeof(ChunkTerrain).GetField("ringLayout",fields)!.SetValue(host,new TerrainRingLayout(32,1,4000));
        void PublishThrough(int lastX)
        {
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
        var current=Column(0);var next=Column(0);next[new Vector2I(1,0)]=true;
        var mouths=new A{Mouth(32,0),Mouth(96,1),Mouth(300,4)};
        stream._bundle=new D{["entrances"]=mouths,["cell"]=Vector2I.Zero,
            ["baked_signature"]="admission-fixture",[CaveCompiledFields.BundleId]=7L};
        stream._surface_interest=Vector3.Zero;stream._protected_point=Vector3.Zero;
        stream._detail_columns=current.Duplicate();
        var ready=new D{["valid"]=true,["cache_hit"]=true,["append"]=true,
            ["columns"]=next,["source_columns"]=Column(1),["bundle_id"]=7L,["cells"]=new A()};
        var uploadType=typeof(CaveStreamer).GetNestedType("EntranceUpload",BindingFlags.NonPublic)!;
        var upload=Activator.CreateInstance(uploadType,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,
            binder:null,args:new object[]{current,current,new D(),new A(),new Vector3(32,25,32),false},culture:null)!;
        uploadField.SetValue(stream,upload);readyField.SetValue(stream,ready);capacityField.SetValue(stream,4L);
        var ordinary=new Vector3I(8,-4,8);
        try
        {
            // Seed a real pending-rim reference, then make its requested
            // published owners available without touching that demand object.
            PublishThrough(0);stream.nearby_columns(Vector3.Zero);
            var rim=stream.PendingRimColumns;require(rim.Count>0,"Admission fixture has no pending rim identity to preserve");
            PublishThrough(2);
            byte[] mapBefore=GD.VarToBytes(stream._bundle),cutBefore=GD.VarToBytes(stream._surface_columns),
                detailBefore=GD.VarToBytes(stream._detail_columns),readyBefore=GD.VarToBytes(ready);
            require(stream.NeedsFollowingEntrancePreview(),"A ready cached mouth lost the exact supported successor's next worker lane");
            int last=stream.dispatch_allowance(4,3,false,4);
            require(last==1&&!stream.CanDispatchInterior(last,ordinary,Vector3.Zero)&&
                stream.CanDispatchInterior(2,ordinary,Vector3.Zero),
                "Interior refill consumed the last required preview lane or reserved more than one of four workers");
            require(!stream.CanDispatchInterior(0,Vector3I.Zero,Vector3.Zero)&&
                stream.CanDispatchInterior(1,Vector3I.Zero,Vector3.Zero),
                "Preview priority exceeded the shared budget or blocked the current underfoot cave cell");

            stream._protected_point=Vector3.Inf;
            var corner=new Vector3(2,2,2);var diagonal=new Vector3I(-1,-1,-1);
            using(var envelope=new TraversalEnvelope())
            {
                var resident=new D{[Vector3I.Zero]=true};var wanted=new D{[Vector3I.Zero]=true,[diagonal]=true};
                require(!envelope.ready(corner,resident,wanted)&&stream.CanDispatchInterior(1,diagonal,corner),
                    "Preview priority blocked a diagonal cell required by the actual capsule traversal envelope");
            }
            stream._protected_point=new Vector3(640,64,640);
            require(stream.CanDispatchInterior(1,new Vector3I(9,0,9),Vector3.Zero),
                "Preview priority ignored the protected actor while following a different camera");
            var actorCell=new Vector3I(9,0,9);stream._pending.Add(ordinary);stream._pending.Add(actorCell);
            require(stream.InteriorDispatchIndex(1,Vector3.Zero)==1&&stream.InteriorDispatchIndex(0,Vector3.Zero)==-1&&
                stream._pending.Count==2&&stream._pending[0].AsVector3I()==ordinary&&stream._pending[1].AsVector3I()==actorCell,
                "An ordinary queue head blocked a later protected-actor cell, exceeded capacity or changed the queue before dispatch");
            stream._pending.RemoveAt(1);
            require(stream.InteriorDispatchIndex(1,Vector3.Zero)==-1&&stream.InteriorDispatchIndex(2,Vector3.Zero)==0,
                "Interior selection consumed a reserved final lane or blocked additional free capacity");
            stream._pending.Clear();
            stream._protected_point=Vector3.Zero;

            previewField.SetValue(stream,true);
            require(stream.CanDispatchInterior(last,ordinary,Vector3.Zero)&&!stream.NeedsFollowingEntrancePreview(),
                "An active preview was charged twice in the shared worker allowance");
            previewField.SetValue(stream,false);
            capacityField.SetValue(stream,2L);
            require(stream.CanDispatchInterior(1,ordinary,Vector3.Zero),
                "A small worker budget lost its ordinary cave progress lane to future-cache reservation");
            capacityField.SetValue(stream,4L);

            PublishThrough(0);
            require(!stream.NeedsFollowingEntrancePreview()&&stream.CanDispatchInterior(last,ordinary,Vector3.Zero),
                "A missing future rim reserved a cave worker indefinitely");
            PublishThrough(2);
            stream._bundle["entrances"]=new A{mouths[0],mouths[1]};
            require(!stream.NeedsFollowingEntrancePreview(),"The last eligible mouth left a stale future-preview reservation");
            stream._bundle["entrances"]=mouths;
            ready["source_columns"]=Column(7);
            require(!stream.NeedsFollowingEntrancePreview(),"A changed append source retained stale cache admission priority");
            ready["source_columns"]=Column(1);ready["bundle_id"]=8L;
            require(!stream.NeedsFollowingEntrancePreview(),"A previous canonical bundle reserved a current worker lane");
            ready["bundle_id"]=7L;ready["append"]=false;
            require(!stream.NeedsFollowingEntrancePreview(),"A non-append result was treated as a completed next mouth");
            ready["append"]=true;ready["cache_hit"]=false;
            require(!stream.NeedsFollowingEntrancePreview(),"A numerical fallback acquired speculative cache-only priority");
            ready["cache_hit"]=true;
            stream._bundle["baked_signature"]="";
            require(!stream.NeedsFollowingEntrancePreview(),"Missing canonical cache provenance reserved a preview lane");
            stream._bundle["baked_signature"]="admission-fixture";
            var oversized=new D();for(int x=4;x<69;x++)oversized[new Vector2I(x,0)]=true;
            stream._bundle["entrances"]=new A{mouths[0],mouths[1],new D{["point"]=new Vector3(300,25,32),["columns"]=oversized}};
            require(!stream.NeedsFollowingEntrancePreview(),"A mouth beyond the unchanged64-column limit reserved a worker");
            stream._bundle["entrances"]=mouths;
            host.upload_budget_ms=0;
            require(!stream.NeedsFollowingEntrancePreview(),"Paused uploads retained a future-preview worker reservation");
            host.upload_budget_ms=1.5;host._teleport_pending=true;
            require(!stream.NeedsFollowingEntrancePreview(),"Teleport retirement retained an obsolete preview reservation");
            host._teleport_pending=false;host.authority_only=true;
            require(!stream.NeedsFollowingEntrancePreview(),"A physics authority worker was reserved for a visual cache preview");
            host.authority_only=false;uploadField.SetValue(stream,null);
            require(!stream.NeedsFollowingEntrancePreview(),"An abandoned upload retained its following-preview lane");
            uploadField.SetValue(stream,upload);readyField.SetValue(stream,null);
            require(!stream.NeedsFollowingEntrancePreview(),"A consumed or canceled result retained a cache handoff reservation");
            readyField.SetValue(stream,ready);
            require(stream.NeedsFollowingEntrancePreview()&&ReferenceEquals(rim,stream.PendingRimColumns)&&
                mapBefore.AsSpan().SequenceEqual(GD.VarToBytes(stream._bundle))&&
                cutBefore.AsSpan().SequenceEqual(GD.VarToBytes(stream._surface_columns))&&
                detailBefore.AsSpan().SequenceEqual(GD.VarToBytes(stream._detail_columns))&&
                readyBefore.AsSpan().SequenceEqual(GD.VarToBytes(ready))&&stream._surface_transaction is null,
                "Read-only preview reservation changed a cache payload, published cut, detail mask or terrain-rim demand");
            return new D{["shared_capacity"]=4,["reserved_preview_lanes"]=1,["minimum_capacity_for_reservation"]=3,
                ["current_and_protected_traversal_priority"]=true,["existing_native_lane_unchanged"]=true,
                ["protected_actor_bypasses_ordinary_queue_head"]=true,
                ["cache_buffers_added"]=0,["scope"]="Real next-mouth planner and rim coverage; exact source/bundle/append handoff, single-lane admission, final/blocked/invalid demand release and unchanged capsule-boundary priority."};
        }
        finally
        {
            previewField.SetValue(stream,false);uploadField.SetValue(stream,null);readyField.SetValue(stream,null);
            stream.shutdown();stream.Free();host.Free();
        }
    }
}
