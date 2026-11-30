using Godot;
using System;
using System.Linq;
using System.Threading.Tasks;
using PredatorIsle.Caves;
using PredatorIsle.Terrain;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

/// <summary>Real production-world entrance, changing ring LODs and deep cave
/// streaming. Uses generated locations; never assumes an old cave ID.</summary>
internal static class CaveLiveOverhaulCheck
{
    internal static D SelectMouth(CaveWorkload work,Vector3 focus)
    {
        var cell=new Vector2I(Mathf.FloorToInt(focus.X/1536),Mathf.FloorToInt(focus.Z/1536));
        D? best=null;float distance=float.PositiveInfinity;
        for(int radius=0;radius<=2&&best==null;radius++)
        for(int z=-radius;z<=radius;z++)for(int x=-radius;x<=radius;x++)
        {
            if(Math.Max(Math.Abs(x),Math.Abs(z))!=radius)continue;
            var key=cell+new Vector2I(x,z);
            var map=work.ReadStartupMap(key)??work.BuildLocalMap(key);
            foreach(var raw in map["entrances"].AsGodotArray())
            {
                var mouth=raw.AsGodotDictionary();
                if(mouth["columns"].AsGodotDictionary().Count is 0 or >64)continue;
                var point=mouth["point"].AsVector3();
                float d=new Vector2(point.X-focus.X,point.Z-focus.Z).LengthSquared();
                if(d>=distance)continue;
                best=mouth;distance=d;
            }
        }
        return best??throw new InvalidOperationException("No streamable generated entrance near production spawn");
    }
    internal static async Task<D> Run(Node owner,Action<bool,string> require)
    {
        var world=GD.Load<PackedScene>("res://scenes/main.tscn").Instantiate();
        var terrain=world.GetNode<ChunkTerrain>("Terrain");
        terrain.ring_settings=(TerrainRingSettings)terrain.ring_settings.Duplicate();
        terrain.ring_settings.outer_rings=3;
        terrain.ring_settings.maximum_workers=4;terrain.worker_count=4;
        var seedArg=Array.Find(OS.GetCmdlineUserArgs(),arg=>arg.StartsWith("interior-flight=",StringComparison.Ordinal));
        if(seedArg!=null)terrain.world_seed=int.Parse(seedArg.Split('=')[1]);
        owner.AddChild(world);
        var camera=world.GetNode<Camera3D>("FreeCamera");
        var stream=terrain.GetNode<CaveStreamer>("CaveStreaming");
        bool fromDeep=Array.IndexOf(OS.GetCmdlineUserArgs(),"live-cave-from-deep")>=0;
        Vector3 mouth,deep;
        D columns;
        using(var work=stream.worker()!)
        {
            var entrance=SelectMouth(work,camera.GlobalPosition);
            mouth=entrance["point"].AsVector3();
            columns=entrance["columns"].AsGodotDictionary();
            var region=work.network.region(entrance["region"].AsVector2I());
            var room=region["nodes"].AsGodotArray().Select(v=>v.AsGodotDictionary()).Where(v=>v["level"].AsInt32()>=0 && (!v.ContainsKey("geological_anchor") || v["walking_anchor"].AsBool()))
                .Where(v=>!fromDeep||stream.entrance_needed(entrance,v["point"].AsVector3()))
                .OrderBy(v=>v["point"].AsVector3().Y).First();
            deep=room["point"].AsVector3()+Vector3.Up*3;
            require(terrain.get_height_at(deep)-deep.Y>200,"Live fixture did not choose a deep generated chamber");
        }
        bool Open()=>stream._surface_transaction?.committed==true&&columns.Keys.All(k=>stream._surface_columns.ContainsKey(k));
        void Healthy()
        {
            require(terrain.last_error.Length==0&&stream.last_error.Length==0,"Live terrain/cave failure: "+terrain.last_error+" "+stream.last_error);
        }
        int invisibleGuards=0,activeGuards=0;
        void AuditFrontiers()
        {
            foreach(var item in stream._cells.Values)
            {
                if(item.AsGodotObject() is not MeshInstance3D node||!GodotObject.IsInstanceValid(node))continue;
                var root=node.GetNodeOrNull<Node3D>("CaveFrontiers");if(root==null)continue;
                foreach(var child in root.GetChildren())
                {
                    var guard=(MeshInstance3D)child;
                    var body=guard.GetNode<StaticBody3D>("FrontierCollision");
                    bool render=DisplayServer.GetName()!="headless";
                    bool closed=body.CollisionLayer!=0;
                    require(guard.CastShadow==GeometryInstance3D.ShadowCastingSetting.Off&&
                        (render&&closed?guard.Visible&&guard.Mesh is not null:!guard.Visible&&guard.Mesh is null),
                        "Live cave aperture closure disagrees with streamed frontier state");
                    require(body.GetChild<CollisionShape3D>(0).Shape is ConcavePolygonShape3D,"Live frontier lacks physics");
                    invisibleGuards++;if(body.CollisionLayer!=0)activeGuards++;
                }
            }
        }
        camera.GlobalPosition=fromDeep?deep:mouth+new Vector3(8,65,8);
        camera.LookAt(fromDeep?deep+Vector3.Forward:mouth);
        var initialPosition=camera.GlobalPosition;
        ulong started=Time.GetTicksMsec(),firstGround=0,firstFine=0;
        var tile=terrain.world_to_chunk(mouth);
        while(!Open())
        {
            Healthy();
            if(firstGround==0&&terrain.HasVisibleGround(tile))firstGround=Time.GetTicksMsec();
            if(firstFine==0&&terrain.HasVisibleFineCell(tile))firstFine=Time.GetTicksMsec();
            require(Time.GetTicksMsec()-started<90000,"Actual generated entrance failed to publish: "+stream.debug_text());
            await owner.ToSignal(owner.GetTree(),SceneTree.SignalName.ProcessFrame);
        }
        ulong opened=Time.GetTicksMsec();
        require(firstFine==0,"Fine terrain published before its generated cave cut");
        require(firstGround==0||opened-firstGround<=3000,"Generated opening appeared too late relative to visible ground");
        int frames=0;ulong settledDeadline=opened+30000;
        while(terrain._active_chunks.Count==0||terrain.UncoveredCaveBorderSegments>0||terrain.HasCavePreviewOverlap)
        {
            Healthy();require(Open(),"Published mouth disappeared while surrounding terrain settled");
            require(Time.GetTicksMsec()<settledDeadline,"Generated entrance never achieved a coherent terrain seam");
            await owner.ToSignal(owner.GetTree(),SceneTree.SignalName.ProcessFrame);
        }
        // Move through several fine-cell boundaries while holding the same
        // entrance in range, checking every publication frame for dropouts.
        for(int i=0;i<180;i++)
        {
            double angle=i*Math.Tau/180;
            camera.GlobalPosition=mouth+new Vector3((float)(64*Math.Cos(angle)),65,(float)(64*Math.Sin(angle)));
            camera.LookAt(mouth);
            await owner.ToSignal(owner.GetTree(),SceneTree.SignalName.ProcessFrame);
            Healthy();require(Open(),"Generated mouth flashed or disappeared during live terrain LOD movement");
            require(!terrain.HasCavePreviewOverlap&&terrain.UncoveredCaveBorderSegments==0,
                $"Generated entrance seam broke during LOD movement at frame {i}, camera={camera.GlobalPosition}, overlap={terrain.HasCavePreviewOverlap}, uncovered={terrain.UncoveredCaveBorderSegments}/{terrain.CaveBorderSegments}, firstMissing={terrain.FirstUncoveredCaveBorderCell}, ring={Json.Stringify(terrain.get_ring_progress())}");
            frames++;
        }
        AuditFrontiers();
        camera.GlobalPosition=deep;camera.LookAt(deep+Vector3.Forward);
        ulong deepStart=Time.GetTicksMsec();
        var key=(Vector3I)(deep/64).Floor();
        while(true)
        {
            await owner.ToSignal(owner.GetTree(),SceneTree.SignalName.PhysicsFrame);
            Healthy();
            if(stream._cells.TryGetValue(key,out var value)&&value.AsGodotObject() is MeshInstance3D cave&&cave.Mesh!=null&&cave.IsVisibleInTree())
            {
                using var ray=PhysicsRayQueryParameters3D.Create(deep,deep+Vector3.Down*24);
                var hit=camera.GetWorld3D().DirectSpaceState.IntersectRay(ray);
                if(hit.Count>0&&hit["collider"].AsGodotObject() is StaticBody3D body&&body.Name=="CaveCollision")break;
            }
            require(Time.GetTicksMsec()-deepStart<120000,"Deep generated chamber or its real floor collision failed to stream: "+stream.debug_text());
        }
        ulong floorReady=Time.GetTicksMsec();
        // The first floor can arrive before adjacent wall and ceiling cells.
        // Capture only after the streaming plan around the camera has settled.
        ulong settleDeadline=Time.GetTicksMsec()+120000;
        while(!stream.position_ready(deep))
        {
            Healthy();
            require(Time.GetTicksMsec()<settleDeadline,"Deep cave cells did not settle: "+stream.debug_text());
            await owner.ToSignal(owner.GetTree(),SceneTree.SignalName.ProcessFrame);
        }
        AuditFrontiers();
        require(invisibleGuards>0&&activeGuards>0,"Live cave test never exercised unloaded-neighbour collision guards");
        var evidence=new D{["mouth"]=new A{mouth.X,mouth.Y,mouth.Z},["deep_chamber"]=new A{deep.X,deep.Y,deep.Z},
            ["started_deep_underground"]=fromDeep,["initial_position"]=new A{initialPosition.X,initialPosition.Y,initialPosition.Z},
            ["entrance_open_ms"]=(long)(opened-started),["stable_lod_frames"]=frames,
            ["ground_observed_before_entrance"]=firstGround!=0,
            ["entrance_after_visible_ground_ms"]=firstGround==0?-1L:(long)(opened-firstGround),
            ["deep_floor_ready_ms"]=(long)(floorReady-deepStart),
            ["deep_cells_settled_ms"]=(long)(Time.GetTicksMsec()-deepStart),["invisible_frontiers_checked"]=invisibleGuards,
            ["active_collision_frontiers_checked"]=activeGuards,["dropouts"]=0};
        GD.Print("LIVE_CAVE_OVERHAUL "+Json.Stringify(evidence));
        if(DisplayServer.GetName()!="headless")
        {
            await owner.ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            using var image=owner.GetViewport().GetTexture().GetImage();
            var path=ProjectSettings.GlobalizePath("res://.godot/generated-deep-cave.png");
            require(image.SavePng(path)==Error.Ok,"Could not save the rendered cave evidence to "+path);
            evidence["capture"]=path;
        }
        return evidence;
    }
}
