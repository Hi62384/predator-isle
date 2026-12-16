using Godot;
using System;
using System.Linq;
using System.Threading.Tasks;
using PredatorIsle.Caves;
using PredatorIsle.Player;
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
        if(Array.IndexOf(OS.GetCmdlineUserArgs(),"live-rocky-cave")>=0)
            world.GetNode<Camera3D>("FreeCamera").Position=new Vector3(-5768,35,485);
        owner.AddChild(world);
        var camera=world.GetNode<Camera3D>("FreeCamera");
        if(Array.IndexOf(OS.GetCmdlineUserArgs(),"live-rocky-cave")>=0)
            camera.GlobalPosition=new Vector3(-5768,35,485);
        var stream=terrain.GetNode<CaveStreamer>("CaveStreaming");
        bool fromDeep=Array.IndexOf(OS.GetCmdlineUserArgs(),"live-cave-from-deep")>=0;
        bool walk=Array.IndexOf(OS.GetCmdlineUserArgs(),"cave-player-walk")>=0;
        Vector3 mouth=Vector3.Inf,deep=Vector3.Inf;
        Vector3[] access=Array.Empty<Vector3>();
        Vector2I fixtureRegion=default;
        double nearestMouthDistance=double.PositiveInfinity;
        D columns=new();var searchedPairs=new A();
        using(var work=stream.worker()!)
        {
            var focus=camera.GlobalPosition;
            var origin=new Vector2I(Mathf.FloorToInt(focus.X/1536),Mathf.FloorToInt(focus.Z/1536));
            // Absolute elevation is not rock cover. Search a fixed bounded
            // cohort for an actual buried, supported point instead of assuming
            // the nearest mouth's lowest world-space anchor is a deep chamber.
            for(int radius=0;radius<=2&&!deep.IsFinite();radius++)
            for(int z=-radius;z<=radius&&!deep.IsFinite();z++)for(int x=-radius;x<=radius&&!deep.IsFinite();x++)
            {
                if(Math.Max(Math.Abs(x),Math.Abs(z))!=radius)continue;
                var cell=origin+new Vector2I(x,z);
                var map=work.ReadStartupMap(cell)??work.BuildLocalMap(cell);
                var regions=map["regions"].AsGodotArray();
                // Saved startup maps contain a complete halo in row-major
                // order. Its first region is not necessarily the map's home
                // region, and cannot be paired with an unrelated entrance.
                var region=regions.Select(value=>value.AsGodotDictionary())
                    .FirstOrDefault(value=>value["id"].AsVector2I()==cell);
                if(region is null||!region["valid"].AsBool()||!work.use_bundle(map))continue;
                var field=(PortalCaveField)work.field;
                var points=region["nodes"].AsGodotArray().Select(v=>v.AsGodotDictionary())
                    .Where(v=>v["level"].AsInt32()>=0&&(!v.ContainsKey("geological_anchor")||v["walking_anchor"].AsBool()))
                    .OrderBy(v=>v["id"].AsString(),StringComparer.Ordinal)
                    .SelectMany(v=>new[]{1.5f,2f,3f,4f}.Select(height=>v["point"].AsVector3()+Vector3.Up*height))
                    .Where(point=>new Vector2I(Mathf.FloorToInt(point.X/1536),Mathf.FloorToInt(point.Z/1536))==cell)
                    .Select(point=>(Point:point,Cover:terrain.get_height_at(point)-point.Y))
                    .Where(candidate=>candidate.Cover>200&&field.cave_sample(candidate.Point)<-.25)
                    .Where(candidate=>Enumerable.Range(1,24).Any(drop=>field.cave_sample(candidate.Point+Vector3.Down*drop)>.25))
                    .OrderByDescending(candidate=>candidate.Cover).ToArray();
                searchedPairs.Add(new D{["region"]=cell,["supported_deep_points"]=points.Length});
                foreach(var entry in map["entrances"].AsGodotArray().Select(value=>value.AsGodotDictionary())
                    .Where(value=>value["region"].AsVector2I()==cell)
                    .OrderBy(value=>new Vector2(value["point"].AsVector3().X-focus.X,value["point"].AsVector3().Z-focus.Z).LengthSquared()))
                {
                    var admitted=CaveWorkload.FootprintColumns(entry,regions);
                    if(admitted.Count is 0 or >64||(walk&&!entry.ContainsKey("access")))continue;
                    foreach(var candidate in points)
                    {
                        if(fromDeep&&!stream.entrance_needed(entry,candidate.Point))continue;
                        mouth=entry["point"].AsVector3();deep=candidate.Point;columns=admitted;fixtureRegion=cell;
                        if(walk)access=entry["access"].AsGodotDictionary()["points"].AsVector3Array();
                        nearestMouthDistance=map["entrances"].AsGodotArray().Select(value=>value.AsGodotDictionary())
                            .Where(value=>stream.entrance_needed(value,deep))
                            .Select(value=>new Vector2(value["point"].AsVector3().X-deep.X,value["point"].AsVector3().Z-deep.Z).Length())
                            .DefaultIfEmpty(float.PositiveInfinity).Min();
                        break;
                    }
                    if(deep.IsFinite())break;
                }
            }
            require(deep.IsFinite()&&terrain.get_height_at(deep)-deep.Y>200,
                "Fixed production cohort has no canonical-air chamber with >200m cover, nearby floor and required exit interest: "+Json.Stringify(searchedPairs));
        }
        double selectedMouthDistance=new Vector2(mouth.X-deep.X,mouth.Z-deep.Z).Length();
        GD.Print($"LIVE_CAVE_FIXTURE region={fixtureRegion}, mouth={mouth}, deep={deep}, cover={terrain.get_height_at(deep)-deep.Y:0.0}m, selected_exit_distance={selectedMouthDistance:0.0}m, nearest_exit_distance={nearestMouthDistance:0.0}m, columns={columns.Count}, from_deep={fromDeep}");
        bool Open()=>stream._surface_transaction?.committed==true&&columns.Keys.All(k=>stream._surface_columns.ContainsKey(k));
        var mouthColumn=new Vector2I(Mathf.FloorToInt(mouth.X/64),Mathf.FloorToInt(mouth.Z/64));
        bool LocalOpening()
        {
            if(stream._surface_transaction is not {committed:true} cut||!stream._surface_columns.ContainsKey(mouthColumn))return false;
            foreach(var raw in cut.patches)
            {
                if(raw.AsGodotObject() is not MeshInstance3D node||!GodotObject.IsInstanceValid(node)||
                    node.IsQueuedForDeletion()||!node.IsVisibleInTree())continue;
                var key=node.GetMeta("cave_cell").AsVector3I();
                if(key.X!=mouthColumn.X||key.Z!=mouthColumn.Y)continue;
                if(node.GetNodeOrNull<StaticBody3D>("CaveCollision") is {} body&&(body.CollisionLayer&1)!=0&&
                    body.GetChildren().Any(child=>child is CollisionShape3D {Disabled:false,Shape:not null}))return true;
            }
            return false;
        }
        bool initialOceanVisibility=terrain._water?.Visible??false;
        void Healthy()
        {
            require(terrain.last_error.Length==0&&stream.last_error.Length==0,"Live terrain/cave failure: "+terrain.last_error+" "+stream.last_error);
            require(terrain._water is null||terrain._water.Visible==initialOceanVisibility,
                "The global ocean changed visibility while crossing the cave boundary");
            if(terrain._water is not null)
                foreach(var item in stream._cells.Keys)
                {
                    var cell=item.AsVector3I();
                    require(terrain.HasPublishedCaveOceanCell(cell),
                        "Published sea-level cave cell lacks its ocean exclusion: "+cell);
                }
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
        ulong started=Time.GetTicksMsec(),firstGround=0,firstFine=0,firstPartial=0;int solidGroundChecks=0;
        bool trace=Array.IndexOf(OS.GetCmdlineUserArgs(),"trace")>=0;
        bool capture=Array.IndexOf(OS.GetCmdlineUserArgs(),"capture-streaming")>=0&&DisplayServer.GetName()!="headless";
        int captureStage=0;
        async Task Capture(string stage)
        {
            var viewport=owner.GetViewport();
            foreach(var wire in new[]{false,true})
            {
                viewport.DebugDraw=wire?Viewport.DebugDrawEnum.Wireframe:Viewport.DebugDrawEnum.Disabled;
                await owner.ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                using var image=viewport.GetTexture().GetImage();
                string path=ProjectSettings.GlobalizePath($"res://.godot/cave-stream-{stage}-{(wire?"wire":"shaded")}.png");
                require(image.SavePng(path)==Error.Ok,"Could not save streaming evidence: "+path);
            }
            viewport.DebugDraw=Viewport.DebugDrawEnum.Disabled;
        }
        ulong nextTrace=started;
        var tile=terrain.world_to_chunk(mouth);
        while(!Open())
        {
            Healthy();
            if(firstPartial==0&&LocalOpening())
            {
                firstPartial=Time.GetTicksMsec();
                GD.Print($"LIVE_CAVE_PARTIAL elapsed_ms={firstPartial-started} mouth_column={mouthColumn} columns={stream._surface_columns.Count} uncovered={terrain.UncoveredCaveBorderSegments}");
                AuditFrontiers();
                if(capture)await Capture("first-local");
            }
            if(capture&&captureStage<2&&Time.GetTicksMsec()-started>=(captureStage==0?2000UL:10000UL))
            {await Capture(captureStage++==0?"early":"waiting");}
            if(firstGround==0&&terrain.HasVisibleGround(tile))firstGround=Time.GetTicksMsec();
            if(firstFine==0&&terrain.HasVisibleFineCell(tile))firstFine=Time.GetTicksMsec();
            if(trace&&Time.GetTicksMsec()>=nextTrace)
            {
                var now=Time.GetTicksMsec();nextTrace=now+200;
                var progress=terrain.get_ring_progress();
                var sample=new D
                {
                    ["time_ms"]=now,["elapsed_ms"]=now-started,
                    ["first_ground_ms"]=firstGround==0?-1L:(long)(firstGround-started),
                    ["pending_rim"]=terrain.CaveRimDiagnostics(stream.PendingRimColumns),
                    ["target_rim"]=terrain.CaveRimDiagnostics(columns),["cave"]=stream.EntranceDiagnostics
                };
                foreach(var name in new[]{"job_stages","pending_work","pending_publication","terrain_worker_allowance",
                    "terrain_worker_demand","terrain_urgent_worker_needed","cave_active_jobs","shared_worker_capacity",
                    "distant_surface_deferred","publication_wait","seconds_since_publication"})
                    if(progress.ContainsKey(name))sample[name]=progress[name];
                // Distant deferred horizon entries can number in the hundreds.
                // Keep this diagnostic about current ground and the actual
                // missing rim owners, with the full runtime snapshot available
                // separately to callers that need its global queue.
                var rimOwners=new System.Collections.Generic.HashSet<Variant>();
                foreach(var rim in new[]{sample["pending_rim"].AsGodotDictionary(),sample["target_rim"].AsGodotDictionary()})
                    foreach(var missing in rim["missing_cells"].AsGodotArray())
                        if(missing.AsGodotDictionary().TryGetValue("requested_owner",out var requestedOwner))rimOwners.Add(requestedOwner);
                foreach(var name in new[]{"pending_work","pending_publication"})
                    if(sample.ContainsKey(name))sample[name]=new A(sample[name].AsGodotArray().Where(value=>
                    {
                        var row=value.AsGodotDictionary();
                        return row["required_surface_dependency"].AsBool()||row["effective_priority"].AsInt32()<=2||rimOwners.Contains(row["key"]);
                    }));
                GD.Print("LIVE_CAVE_TRACE "+Json.Stringify(sample));
            }
            if(!fromDeep&&stream._surface_transaction==null&&terrain.HasVisibleFineCell(tile))
            {
                // Fine terrain may publish while the first cave upload is still
                // hidden. It must remain physically solid until the complete
                // opening, lining and replacement collision commit together.
                var ground=mouth;ground.Y=(float)terrain.get_height_at(mouth);
                using var query=PhysicsRayQueryParameters3D.Create(ground+Vector3.Up*32,ground+Vector3.Down*32,1);
                using var hit=camera.GetWorld3D().DirectSpaceState.IntersectRay(query);
                require(hit.Count>0&&hit["collider"].AsGodotObject() is StaticBody3D body&&
                    (body.Name=="NearTerrainCollision"||body.Name=="FlightGroundCollision"),
                    "Visible fine ground lost its solid collision before the initial cave cut was ready: "+Json.Stringify(hit));
                solidGroundChecks++;
            }
            require(Time.GetTicksMsec()-started<90000,"Actual generated entrance failed to publish at "+mouth+", deep="+deep+", expected_columns="+columns+", published_columns="+stream._surface_columns+", pending_rim="+stream.PendingRimColumns+", cache="+Json.Stringify(stream.EntranceCacheProfile)+": "+stream.debug_text());
            await owner.ToSignal(owner.GetTree(),SceneTree.SignalName.PhysicsFrame);
        }
        ulong opened=Time.GetTicksMsec();
        if(firstPartial==0&&LocalOpening())firstPartial=opened;
        require(firstPartial!=0,"No visible collision-ready replacement was observed in the selected mouth column.");
        GD.Print($"LIVE_CAVE_OPENING elapsed_ms={opened-started}, first_ground_ms={(firstGround==0?-1L:(long)(firstGround-started))}, cache={Json.Stringify(stream.EntranceCacheProfile)}");
        if(capture)
        {
            foreach(var item in stream._cells)
            {
                if(item.Value.AsGodotObject() is not MeshInstance3D node||!GodotObject.IsInstanceValid(node))continue;
                var root=node.GetNodeOrNull<Node3D>("CaveFrontiers");if(root is null)continue;
                foreach(var child in root.GetChildren())
                {
                    var guard=(MeshInstance3D)child;if(!guard.Visible||guard.Mesh is null)continue;
                    var shape=(ConcavePolygonShape3D)guard.GetNode<StaticBody3D>("FrontierCollision").GetChild<CollisionShape3D>(0).Shape;
                    var vertices=shape.Data;if(vertices.Length==0)continue;
                    Vector3 average=Vector3.Zero;foreach(var vertex in vertices)average+=vertex;average/=vertices.Length;
                    var center=node.ToGlobal(average);
                    GD.Print($"LIVE_CAVE_FRONTIER cell={item.Key} face={guard.GetMeta("face")} center={center} screen={camera.UnprojectPosition(center)} vertices={vertices.Length}");
                }
            }
        }
        if(capture)await Capture("published");
        if(!walk)require(firstGround==0||opened-firstGround<=3000,$"Generated opening appeared too late relative to visible ground: opening_ms={opened-started}, ground_ms={(firstGround==0?-1L:(long)(firstGround-started))}, cache={Json.Stringify(stream.EntranceCacheProfile)}, entrance={Json.Stringify(stream.EntranceDiagnostics)}");
        int frames=0;ulong settledDeadline=opened+30000;
        while(terrain._active_chunks.Count==0||terrain.UncoveredCaveBorderSegments>0||terrain.HasCavePreviewOverlap)
        {
            Healthy();require(Open(),"Published mouth disappeared while surrounding terrain settled");
            require(Time.GetTicksMsec()<settledDeadline,"Generated entrance never achieved a coherent terrain seam");
            await owner.ToSignal(owner.GetTree(),SceneTree.SignalName.ProcessFrame);
        }
        if(walk)
        {
            var result=await WalkEntrance(owner,(FreeCamera)camera,terrain,access,Open,require);
            result["entrance_open_ms"]=(long)(opened-started);
            result["entrance_cache"]=stream.EntranceCacheProfile;
            result["fixture_region"]=fixtureRegion;
            GD.Print("CAVE_PLAYER_WALK "+Json.Stringify(result));
            return result;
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
            ["fixture_regions"]=searchedPairs,["deep_rock_cover_m"]=terrain.get_height_at(deep)-deep.Y,
            ["fixture_region"]=fixtureRegion,["selected_exit_horizontal_m"]=selectedMouthDistance,
            ["nearest_eligible_exit_horizontal_m"]=nearestMouthDistance,["entrance_cache"]=stream.EntranceCacheProfile,
            ["entrance_open_ms"]=(long)(opened-started),["first_local_mouth_ms"]=(long)(firstPartial-started),
            ["first_local_mouth_after_visible_ground_ms"]=firstGround==0?-1L:(long)firstPartial-(long)firstGround,
            ["stable_lod_frames"]=frames,
            ["first_fine_ground_ms"]=firstFine==0?-1L:(long)(firstFine-started),["solid_ground_before_open_checks"]=solidGroundChecks,
            ["ground_observed_before_entrance"]=firstGround!=0,
            ["entrance_after_visible_ground_ms"]=firstGround==0?-1L:(long)(opened-firstGround),
            ["deep_floor_ready_ms"]=(long)(floorReady-deepStart),
            ["deep_cells_settled_ms"]=(long)(Time.GetTicksMsec()-deepStart),["invisible_frontiers_checked"]=invisibleGuards,
            ["active_collision_frontiers_checked"]=activeGuards,["dropouts"]=0};
        evidence["ocean_visibility_consistent"]=true;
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

    private static async Task<D> WalkEntrance(Node owner,FreeCamera camera,ChunkTerrain terrain,Vector3[] access,
        Func<bool> entranceOpen,Action<bool,string> require)
    {
        const float waypointTolerance=.24f;
        const double tick=1.0/60;
        int interior=Array.FindIndex(access,point=>terrain.get_height_at(point)-point.Y>=8);
        require(interior>0,"The selected walking route never reaches a covered entrance passage");

        var start=access[0];
        camera.SetPhysicsProcess(false);
        camera.GlobalPosition=start+Vector3.Up*(GroundPlayer.EyeHeight+.35f);
        ulong deadline=Time.GetTicksMsec()+30000;
        do
        {
            require(Time.GetTicksMsec()<deadline,"Walking route start has no published player collision coverage");
            await owner.ToSignal(owner.GetTree(),SceneTree.SignalName.PhysicsFrame);
        }
        while(!terrain.HasPlayerCollisionCoverage(camera.GlobalPosition));
        using var floorRay=PhysicsRayQueryParameters3D.Create(start+Vector3.Up*1.5f,start-Vector3.Up*1.5f,1);
        using var floor=camera.GetWorld3D().DirectSpaceState.IntersectRay(floorRay);
        require(floor.Count>0&&floor["normal"].AsVector3().Y>.65f,"Walking route start lacks a traversable floor");
        camera.GlobalPosition=floor["position"].AsVector3()+Vector3.Up*(GroundPlayer.EyeHeight+.08f);
        camera.ToggleFlight();
        require(!camera.Flying,"Player capsule cannot enter walking mode at the approach");
        var player=camera.GetNode<GroundPlayer>("PlayerBody");
        for(int frame=0;frame<30;frame++)
        {
            await owner.ToSignal(owner.GetTree(),SceneTree.SignalName.PhysicsFrame);
            camera.MoveGrounded(Vector2.Zero,false,false,tick);
        }
        require(player.IsOnFloor(),"Player capsule did not settle on the entrance approach");

        int groundedFrames=0,totalFrames=0;
        float distance=0;
        async Task Follow(int from,int to,int step)
        {
            for(int index=from;index!=to;index+=step)
            {
                Vector3 waypoint=access[index];
                float initialDistance=(waypoint-player.GlobalPosition).Slide(Vector3.Up).Length();
                int limit=(int)Math.Ceiling((initialDistance/2+2)/tick);
                for(int frame=0;;frame++)
                {
                    Vector3 direction=(waypoint-player.GlobalPosition).Slide(Vector3.Up);
                    if(direction.LengthSquared()<=waypointTolerance*waypointTolerance)break;
                    require(frame<limit,$"Player could not reach cave waypoint {index} at {waypoint} from {player.GlobalPosition}");
                    await owner.ToSignal(owner.GetTree(),SceneTree.SignalName.PhysicsFrame);
                    camera.LookAt(camera.GlobalPosition+direction);
                    Vector3 before=player.GlobalPosition;
                    camera.MoveGrounded(new Vector2(0,-1),false,false,tick);
                    require(!camera.Flying&&entranceOpen()&&terrain.last_error.Length==0,
                        "Player movement lost the live entrance or switched to flight");
                    distance+=player.GlobalPosition.DistanceTo(before);
                    totalFrames++;
                    if(player.IsOnFloor())groundedFrames++;
                }
                require(Mathf.Abs(player.GlobalPosition.Y-waypoint.Y)<1.5f,
                    $"Player fell off the supported route at waypoint {index}: {player.GlobalPosition}");
            }
        }
        await Follow(1,interior+1,1);
        float cover=(float)terrain.get_height_at(camera.GlobalPosition)-camera.GlobalPosition.Y;
        require(cover>5&&player.IsOnFloor(),"Player did not reach supported ground inside the covered passage");
        float inboundDistance=distance;
        await Follow(interior-1,-1,-1);
        require(player.IsOnFloor()&&groundedFrames>=totalFrames*.95f,"Entrance walk did not stay supported by real collision");
        return new D{["approach"]=start,["covered_waypoint"]=access[interior],["covered_eye_depth_m"]=cover,
            ["inbound_m"]=inboundDistance,["round_trip_m"]=distance,
            ["physics_frames"]=totalFrames,["grounded_frames"]=groundedFrames};
    }
}
