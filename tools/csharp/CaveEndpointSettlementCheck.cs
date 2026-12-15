using Godot;
using PredatorIsle.Caves;
using PredatorIsle.Terrain;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

/// <summary>
/// Additive proof after the unchanged generated-mouth/deep live fixture. The
/// original live test, terrain route, generators and publication code are not
/// modified. Selection reads canonical scalar fields, never successful rays.
/// </summary>
internal static class CaveEndpointSettlementCheck
{
    private const ulong DeadlineMilliseconds=90000;
    private const int MaximumCheckpoints=128;
    private static readonly FieldInfo RingRebind=typeof(CaveStreamer).GetField("ringRebind",
        BindingFlags.Instance|BindingFlags.NonPublic)??throw new MissingFieldException("CaveStreamer.ringRebind");
    internal static D Measurements{get;private set;}=new();
    private readonly record struct FloorProbe(Vector3 Point,Vector3 Support,Vector3I Cell,double Air,double Rock);
    private sealed record Selection(Vector3 Endpoint,FloorProbe[] Probes,int TestedColumns,int TestedPoints);

    internal static async Task<D> Run(Node owner,Action<bool,string> require)
    {
        Measurements=new D
        {
            ["scope"]="Additive original-mouth endpoint proof after every unchanged live-cave assertion. This is neither a throughput measurement nor proof of future discovery completion.",
            ["phase"]="original live fixture",["accepted"]=false,["extension_deadline_ms"]=DeadlineMilliseconds,
            ["native_deadline_seconds"]=360,["native_memory_limit_mib"]=2048
        };
        int originalChildren=owner.GetChildCount();
        using(var live=await CaveLiveOverhaulCheck.Run(owner,require))Measurements["unchanged_live_fixture"]=live;
        require(owner.GetChildCount()==originalChildren+1,"The original live fixture did not leave exactly one owned world.");
        var world=owner.GetChild(originalChildren);
        var terrain=world.GetNode<ChunkTerrain>("Terrain");
        var camera=world.GetNode<Camera3D>("FreeCamera");
        var stream=terrain.GetNode<CaveStreamer>("CaveStreaming");
        using var liveValue=Measurements["unchanged_live_fixture"];
        using var liveEvidence=liveValue.AsGodotDictionary();
        using var mouthValue=liveEvidence["mouth"];
        using var mouthArray=mouthValue.AsGodotArray();
        require(mouthArray.Count==3,"Original live fixture omitted its exact mouth.");
        Vector3 mouth;
        using(var x=mouthArray[0])using(var y=mouthArray[1])using(var z=mouthArray[2])
            mouth=new((float)x.AsDouble(),(float)y.AsDouble(),(float)z.AsDouble());
        using var regionValue=liveEvidence["fixture_region"];
        var region=regionValue.AsVector2I();
        require(terrain.nested_rings&&!terrain.authority_only&&ReferenceEquals(terrain.target,camera),
            "Endpoint proof requires the original visual nested-ring world and actual camera.");
        require(stream._region==region&&FullBundle(stream,region),"Original live fixture did not leave its complete canonical home map.");
        var mouthColumns=OriginalMouthColumns(stream,mouth,region);
        require(mouthColumns.Length is >0 and <=64,"Original mouth has no supported canonical footprint.");
        long generation=stream._generation,bundle=BundleId(stream);
        require(bundle>0,"Original current cave bundle has no producer identity.");
        int oracleChecks=TerrainStopSettlementOracleChecks.Run(require)+CaveEndpointSettlementOracleChecks.Run(require);
        Measurements["oracle_checks"]=oracleChecks;Measurements["mouth"]=mouth;Measurements["region"]=region;
        Measurements["canonical_generation"]=generation;Measurements["canonical_bundle_id"]=bundle;
        using(var columns=ColumnsEvidence(mouthColumns))Measurements["original_mouth_columns"]=columns;

        ulong began=Time.GetTicksMsec();
        void Healthy()
        {
            require(GodotObject.IsInstanceValid(world)&&world.IsInsideTree()&&terrain.IsInsideTree()&&stream.IsInsideTree(),
                "Original world was removed during the endpoint proof.");
            require(terrain.last_error.Length==0&&stream.last_error.Length==0,
                "Endpoint producer failed: "+terrain.last_error+" "+stream.last_error);
            require(stream._generation==generation&&stream._region==region&&BundleId(stream)==bundle,
                "Endpoint selection's canonical source generation/scope changed.");
        }
        void Deadline(string reason)
        {
            Healthy();
            require(Time.GetTicksMsec()-began<DeadlineMilliseconds,
                "Original-mouth endpoint failed the unchanged 90-second extension deadline: "+reason);
        }

        // The original fixture ends deep; production may legitimately retire
        // the old mouth there. Re-request the SAME mouth through normal camera
        // interest before choosing a fixed supported endpoint. No alternate exit.
        Measurements["phase"]="return to original mouth";
        var returnPose=mouth+new Vector3(8,65,8);
        require(Region(returnPose)==region,"Original mouth return pose crosses its canonical source scope.");
        camera.GlobalPosition=returnPose;camera.LookAt(mouth);
        while(!OriginalMouthOpen(stream,mouthColumns))
        {
            Deadline("original mouth is not committed");
            await owner.ToSignal(owner.GetTree(),SceneTree.SignalName.ProcessFrame);
        }
        Deadline("select supported canonical air");
        Measurements["phase"]="select supported canonical air";
        var patchCells=CurrentPatches(stream).Keys.Where(key=>mouthColumns.Contains(new Vector2I(key.X,key.Z))).ToHashSet();
        require(patchCells.Count>0,"Original mouth has no current committed replacement cells.");
        Selection selection;
        ulong selectionStart=Time.GetTicksMsec();
        using(var work=stream.worker()??throw new InvalidOperationException("No configured canonical field worker."))
        {
            require(work.use_bundle(stream._bundle),"Current full canonical bundle could not configure its read-only field.");
            require(work.field is PortalCaveField,"Canonical entrance field is not the production portal field.");
            selection=SelectEndpoint(terrain,(PortalCaveField)work.field,mouth,region,mouthColumns,patchCells,Deadline);
        }
        Healthy();
        Measurements["selection_ms"]=Time.GetTicksMsec()-selectionStart;
        Measurements["selection_tested_columns"]=selection.TestedColumns;Measurements["selection_tested_points"]=selection.TestedPoints;
        Measurements["selection_rule"]="First deterministic 4m horizontal-grid /2m cover sample within 96m of the SAME mouth. All three points have 4–48m canonical cover, cave distance < -0.25, and rock > 0.25 within 24m in the same currently committed mouth cell. No physics query or mesh-array readback is used to select a passing location.";
        using(var probes=new A())
        {
            foreach(var sample in selection.Probes)
            {
                using var row=new D{["point"]=sample.Point,["support"]=sample.Support,["cell"]=sample.Cell,
                    ["canonical_air_distance"]=sample.Air,["canonical_rock_distance"]=sample.Rock};probes.Add(row);
            }
            Measurements["canonical_floor_probes"]=probes;
        }

        camera.GlobalPosition=selection.Endpoint;camera.LookAt(selection.Endpoint+Vector3.Forward);
        long stoppedTick=terrain.StreamingFrameSerial;
        ulong stoppedAt=Time.GetTicksMsec();
        Measurements["phase"]="stable stopped ownership";Measurements["endpoint"]=selection.Endpoint;
        Measurements["stopped_terrain_tick"]=stoppedTick;
        var oracle=new CaveEndpointSettlementOracle(stoppedTick,generation,bundle,region,mouthColumns,
            selection.Probes.Select(item=>item.Cell).ToArray());
        var probe=TerrainStopSettlementCheck.CreateEndpointProbe(terrain,camera,selection.Endpoint);
        using var checkpoints=new A();
        Measurements["checkpoints"]=checkpoints;
        ulong lastCheckpoint=0;string lastReason="";
        int observations=0;
        try
        {
            while(true)
            {
                Deadline(oracle.Reason);
                // ProcessFrame is after the preceding physics phase and before
                // this process phase. Every observation therefore sees the last
                // completed terrain tick; no worker or publication is advanced here.
                await owner.ToSignal(owner.GetTree(),SceneTree.SignalName.ProcessFrame);
                Healthy();
                var ground=probe.CaptureEndpoint();
                var cave=CaptureCave(terrain,stream,selection.Endpoint);
                var state=oracle.Observe(ground,cave);observations++;
                Measurements["last_wait_reason"]=oracle.Reason;Measurements["observations"]=observations;
                if(checkpoints.Count<MaximumCheckpoints&&(lastReason!=oracle.Reason||Time.GetTicksMsec()-lastCheckpoint>=1000))
                {
                    using var row=new D{["elapsed_ms"]=Time.GetTicksMsec()-began,["terrain_tick"]=ground.Tick,
                        ["physics_frame"]=ground.PhysicsFrame,["terrain_generation"]=ground.Generation,
                        ["partition_revision"]=ground.PartitionRevision,["committed_revision"]=ground.CommittedRevision,
                        ["host_source_revision"]=ground.HostSourceRevision,["requested_source_revision"]=ground.RequestedSourceRevision,
                        ["committed_source_revision"]=ground.CommittedSourceRevision,["cave_generation"]=cave.Identity.Generation,
                        ["bundle_id"]=cave.Identity.BundleId,["cut_id"]=cave.Identity.CutId,
                        ["requested_owners"]=ground.Requested?.Patches.Length??0,["actual_owners"]=ground.Owners.Length,
                        ["wanted_cells"]=cave.Identity.Wanted.Length,["publication_pending"]=cave.PendingPublication,["reason"]=oracle.Reason};
                    checkpoints.Add(row);lastReason=oracle.Reason;lastCheckpoint=Time.GetTicksMsec();
                }
                if(state==TerrainSettlementState.Settled)
                {
                    require(oracle.SecondStableTick==oracle.FirstStableTick+1&&oracle.FirstStableTick>stoppedTick,
                        "Cave endpoint lacks two consecutive completed terrain ticks after its final move.");
                    require(oracle.AuditedPhysicsFrame>oracle.ReadyPhysicsFrame,
                        "Cave endpoint lacks a later completed physics observation.");
                    Measurements["accepted"]=true;Measurements["phase"]="complete";
                    Measurements["elapsed_since_stop_ms"]=Time.GetTicksMsec()-stoppedAt;
                    Measurements["extension_elapsed_ms"]=Time.GetTicksMsec()-began;
                    Measurements["first_stable_tick"]=oracle.FirstStableTick;Measurements["second_stable_tick"]=oracle.SecondStableTick;
                    Measurements["ready_physics_frame"]=oracle.ReadyPhysicsFrame;Measurements["audited_physics_frame"]=oracle.AuditedPhysicsFrame;
                    Measurements["final_terrain_tick"]=ground.Tick;Measurements["terrain_generation"]=ground.Generation;
                    Measurements["partition_revision"]=ground.PartitionRevision;Measurements["committed_revision"]=ground.CommittedRevision;
                    Measurements["host_source_revision"]=ground.HostSourceRevision;
                    Measurements["requested_source_revision"]=ground.RequestedSourceRevision;
                    Measurements["committed_source_revision"]=ground.CommittedSourceRevision;
                    Measurements["same_requested_committed_plan"]=ReferenceEquals(ground.Requested,ground.Committed);
                    Measurements["verified_terrain_owners"]=ground.Owners.Length;
                    Measurements["terrain_owner_identity_sha256"]=TerrainStopSettlementCheck.EndpointOwnerDigest(ground.Owners);
                    Measurements["committed_cave_cut_id"]=cave.Identity.CutId;Measurements["cut_mask_id"]=cave.Identity.MaskId;
                    Measurements["cave_surface_serial"]=cave.Identity.SurfaceSerial;
                    using(var columns=ColumnsEvidence(cave.Identity.Columns))Measurements["final_cut_columns"]=columns;
                    using(var cells=CellsEvidence(cave.Identity.Cells))Measurements["final_cave_cells"]=cells;
                    Measurements["ownership_scope"]="Native instance IDs plus exact live dictionaries, mesh/body/shape-node bindings, transforms and collision layers. Public containers and borrowed resources are never disposed. ShapeFindOwner binds the returned physics shape index to the exact current CollisionShape3D and Shape3D. This is current publication ownership, not a cross-halo numerical provenance proof.";
                    GD.Print("CAVE_ENDPOINT_SETTLEMENT "+Json.Stringify(Measurements));
                    return Measurements;
                }
                if(state!=TerrainSettlementState.ReadyForPhysics)continue;
                // Use the same PhysicsFrame query boundary as the existing
                // live fixture. Requiring more than one later frame count
                // leaves a complete intervening physics phase after readiness.
                // Process observations continue between attempts, so the
                // consecutive-terrain-tick witness is not inferred from counts.
                await owner.ToSignal(owner.GetTree(),SceneTree.SignalName.PhysicsFrame);
                Deadline(oracle.Reason);
                var physicsGround=probe.CaptureEndpoint();
                var physicsCave=CaptureCave(terrain,stream,selection.Endpoint);
                if(oracle.Observe(physicsGround,physicsCave)!=TerrainSettlementState.ReadyForPhysics||
                    physicsGround.PhysicsFrame<=oracle.ReadyPhysicsFrame+1)continue;
                using var groundRays=AuditGround(terrain,probe,physicsGround,physicsCave,require);
                using var floorRays=AuditFloors(terrain,stream,probe,physicsGround,physicsCave,selection.Probes,require,out int cutHits);
                var afterGround=probe.CaptureEndpoint();
                var afterCave=CaptureCave(terrain,stream,selection.Endpoint);
                require(oracle.RecordPhysics(afterGround,afterCave,groundRays.Count,floorRays.Count,cutHits),
                    "Current terrain/cave identity changed during the later physical audit.");
                Measurements["ground_rays"]=groundRays;Measurements["floor_rays"]=floorRays;
                Measurements["ground_hits"]=groundRays.Count;Measurements["cave_floor_hits"]=floorRays.Count;
                Measurements["current_cut_floor_hits"]=cutHits;
            }
        }
        finally{probe.ReleaseEndpointProbe();}
    }

    private static Vector2I Region(Vector3 point)=>new(Mathf.FloorToInt(point.X/1536),Mathf.FloorToInt(point.Z/1536));
    private static Vector3I Cell(Vector3 point)=>new(Mathf.FloorToInt(point.X/64),Mathf.FloorToInt(point.Y/64),Mathf.FloorToInt(point.Z/64));
    private static long BundleId(CaveStreamer stream)
    {using var id=stream._bundle.TryGetValue(CaveCompiledFields.BundleId,out var value)?value:default;return id.VariantType==Variant.Type.Int?id.AsInt64():-1;}
    private static bool FullBundle(CaveStreamer stream,Vector2I region)
    {
        if(stream._discovery_pending||stream._bundle.Count==0||stream._bundle.ContainsKey("local_only"))return false;
        using var cell=stream._bundle.TryGetValue("cell",out var value)?value:default;
        return cell.VariantType==Variant.Type.Vector2I&&cell.AsVector2I()==region;
    }
    private static Vector2I[] Columns(D data)
    {
        var values=new List<Vector2I>(data.Count);
        foreach(var entry in data)
        {using var key=entry.Key;using var value=entry.Value;if(key.VariantType!=Variant.Type.Vector2I)throw new InvalidOperationException("Non-column cut key.");values.Add(key.AsVector2I());}
        return values.OrderBy(key=>key.Y).ThenBy(key=>key.X).ToArray();
    }
    private static Vector3I[] CellKeys(D data)
    {
        var values=new List<Vector3I>(data.Count);
        foreach(var entry in data)
        {using var key=entry.Key;using var value=entry.Value;if(key.VariantType!=Variant.Type.Vector3I)throw new InvalidOperationException("Non-cell cave key.");values.Add(key.AsVector3I());}
        return values.OrderBy(key=>key.Z).ThenBy(key=>key.Y).ThenBy(key=>key.X).ToArray();
    }
    private static Vector2I[] OriginalMouthColumns(CaveStreamer stream,Vector3 mouth,Vector2I region)
    {
        using var entrancesValue=stream._bundle["entrances"];using var entrances=entrancesValue.AsGodotArray();
        using var regionsValue=stream._bundle["regions"];using var regions=regionsValue.AsGodotArray();
        Vector2I[]? result=null;
        for(int i=0;i<entrances.Count;i++)
        {
            using var raw=entrances[i];using var entry=raw.AsGodotDictionary();
            using var pointValue=entry["point"];using var regionValue=entry["region"];
            if(pointValue.AsVector3()!=mouth||regionValue.AsVector2I()!=region)continue;
            if(result is not null)throw new InvalidOperationException("Original mouth identity is ambiguous in the current map.");
            using var columns=CaveWorkload.FootprintColumns(entry,regions);result=Columns(columns);
        }
        return result??throw new InvalidOperationException("Original mouth is absent from the current canonical map.");
    }
    private static bool OriginalMouthOpen(CaveStreamer stream,Vector2I[] columns)=>stream._surface_transaction is
        {committed:true,collision_enabled:true} cut&&GodotObject.IsInstanceValid(cut)&&
        columns.All(column=>cut.columns.ContainsKey(column)&&stream._surface_columns.ContainsKey(column));

    private static Dictionary<Vector3I,ulong> CurrentPatches(CaveStreamer stream)
    {
        var cells=new Dictionary<Vector3I,ulong>();
        var cut=stream._surface_transaction;
        if(cut is not {committed:true}||!GodotObject.IsInstanceValid(cut))return cells;
        for(int i=0;i<cut.patches.Count;i++)
        {
            using var raw=cut.patches[i];var node=raw.AsGodotObject() as MeshInstance3D;
            if(node is null||!GodotObject.IsInstanceValid(node)||!node.IsVisibleInTree())continue;
            using var cell=node.HasMeta("cave_cell")?node.GetMeta("cave_cell"):default;
            if(cell.VariantType!=Variant.Type.Vector3I||!cells.TryAdd(cell.AsVector3I(),node.GetInstanceId()))
                throw new InvalidOperationException("Committed cave patch metadata is missing or duplicated.");
        }
        return cells;
    }

    private static Selection SelectEndpoint(ChunkTerrain terrain,PortalCaveField field,Vector3 mouth,Vector2I region,
        Vector2I[] columns,HashSet<Vector3I> patches,Action<string> deadline)
    {
        var offsets=new List<Vector2I>();
        for(int z=-24;z<=24;z++)for(int x=-24;x<=24;x++)if(x*x+z*z<=24*24)offsets.Add(new(x,z));
        var ordered=offsets.OrderBy(value=>value.LengthSquared()).ThenBy(value=>value.Y).ThenBy(value=>value.X);
        int testedColumns=0,testedPoints=0;
        foreach(var offset in ordered)
        {
            if((testedColumns++&31)==0)deadline("bounded canonical-air selection");
            float x=mouth.X+offset.X*4,z=mouth.Z+offset.Y*4;
            if(!columns.Contains(new Vector2I(Mathf.FloorToInt(x/64),Mathf.FloorToInt(z/64))))continue;
            double ground=terrain.get_height_at(new Vector3(x,mouth.Y,z));
            if(!double.IsFinite(ground))continue;
            for(int cover=4;cover<=48;cover+=2)
            {
                testedPoints++;
                var point=new Vector3(x,(float)(ground-cover),z);
                if(Region(point)!=region||Math.Abs(point.Y-mouth.Y)>96)continue;
                var probes=new FloorProbe[3];bool valid=true;
                var points=new[]{point,point+new Vector3(.5f,0,0),point+new Vector3(0,0,.5f)};
                for(int i=0;i<points.Length;i++)
                {
                    var origin=points[i];var key=Cell(origin);
                    double localCover=terrain.get_height_at(origin)-origin.Y;
                    if(Region(origin)!=region||!patches.Contains(key)||!columns.Contains(new(key.X,key.Z))||
                        !double.IsFinite(localCover)||localCover<4||localCover>48){valid=false;break;}
                    double air=field.cave_sample(origin);
                    if(!double.IsFinite(air)||air>=-.25){valid=false;break;}
                    bool supported=false;
                    for(int drop=1;drop<=24;drop++)
                    {
                        var support=origin+Vector3.Down*drop;
                        if(Cell(support)!=key)break;
                        double rock=field.cave_sample(support);
                        if(!double.IsFinite(rock))break;
                        if(rock<=.25)continue;
                        probes[i]=new(origin,support,key,air,rock);supported=true;break;
                    }
                    if(!supported){valid=false;break;}
                }
                if(valid)return new(point,probes,testedColumns,testedPoints);
            }
        }
        throw new InvalidOperationException("The SAME original mouth has no supported canonical-air endpoint in its committed cut cells within the declared fixed search. No alternative exit or physics-selected fallback was used.");
    }

    private static CaveEndpointObservation CaptureCave(ChunkTerrain terrain,CaveStreamer stream,Vector3 endpoint)
    {
        var cut=stream._surface_transaction;
        bool current=cut is {committed:true,collision_enabled:true}&&GodotObject.IsInstanceValid(cut);
        var columns=current?Columns(cut!.columns):Array.Empty<Vector2I>();
        var published=Columns(stream._surface_columns);var wanted=CellKeys(stream._wanted);
        var patches=CurrentPatches(stream);
        var keys=wanted.Concat(patches.Keys).Distinct().OrderBy(key=>key.Z).ThenBy(key=>key.Y).ThenBy(key=>key.X).ToArray();
        var cells=keys.Select(key=>ReadCell(stream,key,wanted.Contains(key),patches.GetValueOrDefault(key))).ToArray();
        bool plan=stream._last_plan.IsFinite()&&stream._last_plan.DistanceTo(endpoint)<16&&
            wanted.All(key=>stream._cells.ContainsKey(key))&&cells.All(cell=>cell.Current)&&
            (!current||patches.Count==cut!.patches.Count);
        bool pending=stream.PreparingEntrance||stream._surface_build_pending||stream._surface_request.Count!=0||
            stream._surface_staging.Count!=0||stream._surface_prepared is not null||RingRebind.GetValue(stream) is not null||
            stream._rebuild_nodes.Count!=0||stream._close_surface_on_partition;
        ulong mask=current&&cut!.mask_texture is {} texture&&GodotObject.IsInstanceValid(texture)?texture.GetInstanceId():0;
        var identity=new CaveEndpointIdentity(stream.GetInstanceId(),stream._generation,BundleId(stream),stream._region,
            stream._surface_serial,current?cut!.GetInstanceId():0,mask,columns,wanted,cells);
        return new(identity,FullBundle(stream,Region(endpoint)),plan,columns.SequenceEqual(published),pending,
            !terrain.HasCavePreviewOverlap&&terrain.UncoveredCaveBorderSegments==0);
    }

    private static CaveEndpointCell ReadCell(CaveStreamer stream,Vector3I key,bool wanted,ulong patchNodeId)
    {
        bool patch=patchNodeId!=0;
        bool present=stream._cells.TryGetValue(key,out var raw);
        using(raw)
        {
            if(!present||raw.VariantType==Variant.Type.Nil)
                return new(key,wanted,patch,present&&!patch,0,0,0,0,0,0,true,default,default,default);
            var node=raw.VariantType==Variant.Type.Object?raw.AsGodotObject() as MeshInstance3D:null;
            if(node is null||!GodotObject.IsInstanceValid(node))
                return new(key,wanted,patch,false,0,0,0,0,0,0,true,default,default,default);
            var mesh=node.Mesh;var body=node.GetNodeOrNull<StaticBody3D>("CaveCollision");
            if(body is not null&&!GodotObject.IsInstanceValid(body))body=null;
            var shapeNode=body is not null&&GodotObject.IsInstanceValid(body)&&body.GetChildCount()>0?
                body.GetChild(0) as CollisionShape3D:null;
            var shape=shapeNode is not null&&GodotObject.IsInstanceValid(shapeNode)?shapeNode.Shape:null;
            using var tagged=patch&&node.HasMeta("cave_cell")?node.GetMeta("cave_cell"):default;
            // Interior cells intentionally do not carry cave_cell metadata and
            // feature/frontier-only cells may have no mesh. Their live dictionary
            // key, exact node origin and visibility remain authoritative. Portal
            // replacements additionally require their actual committed patch ID.
            bool exact=node.GetParent()==stream&&node.IsVisibleInTree()&&
                node.Position==(Vector3)key*64&&node.Basis==Basis.Identity&&
                (mesh is null||GodotObject.IsInstanceValid(mesh))&&
                (!patch||mesh is not null&&tagged.VariantType==Variant.Type.Vector3I&&tagged.AsVector3I()==key&&
                    node.GetInstanceId()==patchNodeId&&stream._surface_owned.ContainsKey(key));
            return new(key,wanted,patch,exact,node.GetInstanceId(),mesh is not null&&GodotObject.IsInstanceValid(mesh)?mesh.GetInstanceId():0,
                body is not null&&GodotObject.IsInstanceValid(body)?body.GetInstanceId():0,
                shapeNode is not null&&GodotObject.IsInstanceValid(shapeNode)?shapeNode.GetInstanceId():0,
                shape is not null&&GodotObject.IsInstanceValid(shape)?shape.GetInstanceId():0,body?.CollisionLayer??0,
                shapeNode?.Disabled??true,node.GlobalTransform,body?.GlobalTransform??default,shapeNode?.Transform??default);
        }
    }

    private static A AuditGround(ChunkTerrain terrain,TerrainStopSettlementCheck probe,TerrainSettlementSnapshot ground,
        CaveEndpointObservation cave,Action<bool,string> require)
    {
        var selected=new List<(Vector2I Cell,TerrainRingLayout.Patch Patch)>();
        var center=terrain.world_to_chunk(ground.Endpoint);
        // Bounded current-plan selection: skip the real cut, not missing hits.
        // Only fine/local-ground owners are required to carry physical ground.
        var offsets=new List<Vector2I>();
        for(int z=-10;z<=10;z++)for(int x=-10;x<=10;x++)offsets.Add(new(x,z));
        foreach(var offset in offsets.OrderBy(value=>value.LengthSquared()).ThenBy(value=>value.Y).ThenBy(value=>value.X))
        {
            var cell=center+offset;double x=(cell.X+.5)*terrain.chunk_size,z=(cell.Y+.5)*terrain.chunk_size;
            if(cave.Identity.Columns.Contains(new Vector2I((int)Math.Floor(x/64),(int)Math.Floor(z/64))))continue;
            var owners=ground.Requested!.Patches.Where(patch=>patch.Contains(x,z)).ToArray();
            require(owners.Length==1,"Outside-cut endpoint ground has no unique current requested owner.");
            if(owners[0].Key.Z!=0&&!owners[0].LocalGround)continue;
            selected.Add((cell,owners[0]));if(selected.Count==9)break;
        }
        require(selected.Count==9,"Current endpoint plan has fewer than nine nearby outside-cut physical ground samples.");
        var result=new A();
        try
        {
            foreach(var item in selected)
            {
                require(terrain.HasVisibleGround(item.Cell),"Outside-cut current ground is not visibly covered: "+item.Cell);
                float x=(float)((item.Cell.X+.5)*terrain.chunk_size),z=(float)((item.Cell.Y+.5)*terrain.chunk_size);
                using var ray=PhysicsRayQueryParameters3D.Create(new Vector3(x,20000,z),new Vector3(x,-20000,z),1);
                ray.CollideWithAreas=false;
                using var hit=terrain.GetWorld3D().DirectSpaceState.IntersectRay(ray);
                require(hit.Count!=0,"Outside-cut current ground ray missed: "+item.Cell);
                using var colliderValue=hit["collider"];using var pointValue=hit["position"];
                var collider=colliderValue.AsGodotObject() as CollisionObject3D;
                require(collider is not null&&GodotObject.IsInstanceValid(collider)&&pointValue.AsVector3().IsFinite(),
                    "Outside-cut ground ray returned an invalid body or point.");
                var binding=probe.VerifyEndpointPhysicalOwner(ground,item.Patch,collider!,x,z);
                require(binding.Kind=="requested-body","An outside-cut ray was satisfied by a cave/fallback/retired body.");
                using var row=new D{["cell"]=item.Cell,["hit"]=pointValue.AsVector3(),["owner"]=item.Patch.Key,
                    ["node_id"]=binding.Node,["body_id"]=binding.Body,["kind"]=binding.Kind};result.Add(row);
            }
            return result;
        }
        catch{result.Dispose();throw;}
    }

    private static A AuditFloors(ChunkTerrain terrain,CaveStreamer stream,TerrainStopSettlementCheck probe,
        TerrainSettlementSnapshot ground,CaveEndpointObservation cave,FloorProbe[] selected,Action<bool,string> require,out int cutHits)
    {
        cutHits=0;var result=new A();
        try
        {
            foreach(var sample in selected)
            {
                var expected=cave.Identity.Cells.Single(cell=>cell.Key==sample.Cell);
                using var ray=PhysicsRayQueryParameters3D.Create(sample.Point,sample.Point+Vector3.Down*24,1);
                ray.CollideWithAreas=false;
                using var hit=terrain.GetWorld3D().DirectSpaceState.IntersectRay(ray);
                require(hit.Count!=0,"Canonical-air endpoint floor ray missed its physical cave: "+sample.Point);
                using var colliderValue=hit["collider"];using var positionValue=hit["position"];
                using var normalValue=hit["normal"];using var indexValue=hit["shape"];
                var body=colliderValue.AsGodotObject() as StaticBody3D??
                    throw new InvalidOperationException("Cave floor ray did not return a static body.");
                var position=positionValue.AsVector3();var normal=normalValue.AsVector3();
                require(body is not null&&GodotObject.IsInstanceValid(body)&&body.IsInsideTree()&&
                    position.IsFinite()&&normal.IsFinite()&&normal.Y>0&&position.Y<=sample.Point.Y&&
                    position.Y>=sample.Point.Y-24&&Cell(position)==sample.Cell,
                    "Canonical-air endpoint ray did not hit a supported floor in the expected cell.");
                var node=body!.GetParent() as MeshInstance3D;
                var shapeNode=body.GetChildCount()>0?body.GetChild(0) as CollisionShape3D:null;
                var shape=shapeNode?.Shape;
                bool exactCell=false;
                if(stream._cells.TryGetValue(sample.Cell,out var currentValue))
                {using(currentValue)exactCell=currentValue.AsGodotObject()==node;}
                bool exactOwner=false;long shapeOwnerId=-1;
                if(indexValue.VariantType==Variant.Type.Int&&indexValue.AsInt32()>=0&&shapeNode is not null&&shape is not null)
                {
                    var ownerId=body.ShapeFindOwner(indexValue.AsInt32());shapeOwnerId=ownerId;
                    exactOwner=body.ShapeOwnerGetOwner(ownerId)==shapeNode&&body.ShapeOwnerGetShapeCount(ownerId)==1&&
                        body.ShapeOwnerGetShape(ownerId,0)==shape&&shape is ConcavePolygonShape3D&&
                        body.ShapeOwnerGetTransform(ownerId)==shapeNode.Transform&&!body.IsShapeOwnerDisabled(ownerId);
                }
                var currentPatches=CurrentPatches(stream);
                bool currentPatch=node is not null&&GodotObject.IsInstanceValid(node)&&
                    currentPatches.TryGetValue(sample.Cell,out ulong patchNode)&&patchNode==node.GetInstanceId()&&
                    stream._surface_owned.ContainsKey(sample.Cell);
                var physical=new CaveEndpointHit(sample.Cell,
                    node is not null&&GodotObject.IsInstanceValid(node)?node.GetInstanceId():0,
                    node?.Mesh is {} mesh&&GodotObject.IsInstanceValid(mesh)?mesh.GetInstanceId():0,body.GetInstanceId(),
                    shapeNode is not null&&GodotObject.IsInstanceValid(shapeNode)?shapeNode.GetInstanceId():0,
                    shape is not null&&GodotObject.IsInstanceValid(shape)?shape.GetInstanceId():0,
                    node is not null&&exactCell&&node.GetParent()==stream&&node.GetNodeOrNull<StaticBody3D>("CaveCollision")==body,
                    exactOwner,node?.IsVisibleInTree()==true,(body.CollisionLayer&1u)!=0&&shapeNode?.Disabled==false,currentPatch);
                require(CaveEndpointSettlementOracle.PhysicalOwnerMatches(expected,physical),
                    "Floor hit is not the exact current requested cave cell/body/shape owner: "+sample.Cell);
                var parents=ground.Requested!.Patches.Where(patch=>patch.Contains(position.X,position.Z)).ToArray();
                require(parents.Length==1,"Cave floor has no unique current terrain parent ownership.");
                if(currentPatch)
                {
                    var binding=probe.VerifyEndpointPhysicalOwner(ground,parents[0],body,position.X,position.Z);
                    require(binding.Kind=="committed-cave-patch"&&binding.Cut==cave.Identity.CutId,
                        "Cave floor patch lacks the exact current cut and clipped-parent binding.");
                    cutHits++;
                }
                using var row=new D{["origin"]=sample.Point,["hit"]=position,["normal"]=normal,["cell"]=sample.Cell,
                    ["node_id"]=physical.NodeId,["mesh_id"]=physical.MeshId,["body_id"]=physical.BodyId,
                    ["shape_node_id"]=physical.ShapeNodeId,["shape_id"]=physical.ShapeId,["physics_shape_index"]=indexValue.AsInt32(),
                    ["physics_shape_owner_id"]=shapeOwnerId,["exact_shape_owner"]=exactOwner,["kind"]=currentPatch?"current-cut-patch":"current-interior-cell",
                    ["current_cut_id"]=currentPatch?cave.Identity.CutId:0,["requested_terrain_parent"]=parents[0].Key};
                result.Add(row);
            }
            return result;
        }
        catch{result.Dispose();throw;}
    }

    private static A ColumnsEvidence(Vector2I[] columns)
    {var result=new A();foreach(var key in columns)result.Add(key);return result;}
    private static A CellsEvidence(CaveEndpointCell[] cells)
    {
        var result=new A();
        foreach(var cell in cells)
        {
            using var row=new D{["cell"]=cell.Key,["wanted"]=cell.Wanted,["cut_patch"]=cell.CutPatch,["current"]=cell.Current,
                ["node_id"]=cell.NodeId,["mesh_id"]=cell.MeshId,["body_id"]=cell.BodyId,["shape_node_id"]=cell.ShapeNodeId,
                ["shape_id"]=cell.ShapeId,["collision_layer"]=cell.CollisionLayer,["shape_disabled"]=cell.ShapeDisabled,
                ["node_transform"]=cell.NodeTransform,["body_transform"]=cell.BodyTransform,["shape_transform"]=cell.ShapeTransform};
            result.Add(row);
        }
        return result;
    }
}
