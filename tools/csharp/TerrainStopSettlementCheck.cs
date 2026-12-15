using Godot;
using PredatorIsle.Terrain;
using PredatorIsle.Caves;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

/// <summary>
/// Additive verifier for the existing long turn route. It observes settlement;
/// it never requests a plan, advances a worker, changes a budget or forces GC.
/// </summary>
public partial class TerrainStopSettlementCheck : Node
{
    private const ulong DeadlineMilliseconds=90000;
    private const BindingFlags PrivateInstance=BindingFlags.Instance|BindingFlags.NonPublic;
    private static readonly FieldInfo LayoutField=Field(typeof(ChunkTerrain),"ringLayout");
    private static readonly FieldInfo StreamField=Field(typeof(ChunkTerrain),"ringStream");
    private static readonly FieldInfo SourceField=Field(typeof(ChunkTerrain),"ringSourceRevision");
    private static readonly FieldInfo UploadField=Field(typeof(ChunkTerrain),"ringUploading");
    private static readonly FieldInfo RenderField=Field(typeof(ChunkTerrain),"committedRender");
    private static readonly FieldInfo RequestedSourceField=Field(typeof(TerrainRingStream),"revision");
    private static readonly FieldInfo CommittedSourceField=Field(typeof(TerrainRingStream),"committedSourceRevision");
    private static FieldInfo Field(Type type,string name)=>type.GetField(name,PrivateInstance)??
        throw new MissingFieldException(type.FullName,name);

    private readonly record struct Checkpoint(ulong Ticks,long TerrainTick,long Generation,
        long RequestedRevision,long CommittedRevision,int RequestedOwners,int ActiveOwners,
        int StagedOwners,bool UploadPending,bool CoverageComplete,string Reason);
    private readonly record struct RayWitness(Vector2I Cell,Vector3 Sample,Vector3 Hit,
        Vector3I RequestedOwner,ulong ColliderId,string OwnerKind,ulong RequestedNodeId,ulong RequestedBodyId,ulong CaveCutId);
    private readonly List<Checkpoint> checkpoints=new();
    private readonly List<RayWitness> rays=new();
    private ChunkTerrain? terrain;
    private Node3D? camera;
    private TerrainStopSettlementOracle? oracle;
    private TerrainSettlementSnapshot? finalSnapshot;
    private Vector3 endpoint;
    private ulong stopTime,lastCheckpoint,acceptedTime;
    private long stopTick;
    private int checks,oracleChecks,observations;
    private int physicalSamples,physicalHits,physicalMisses,visibleSamples,visibleMisses,uniquelyOwnedSamples;
    private bool began,accepted,failed,recorded;
    private string error="",lastReason="not begun",ownerDigest="";

    // Read-only adapter for the separate original-mouth endpoint fixture.
    // This detached node never enters a tree or runs the long-turn hooks.
    internal static TerrainStopSettlementCheck CreateEndpointProbe(ChunkTerrain host,Node3D target,Vector3 point)
    {
        var result=new TerrainStopSettlementCheck{terrain=host,camera=target,endpoint=point,recorded=true};
        result.SetProcess(false);result.SetPhysicsProcess(false);return result;
    }
    internal TerrainSettlementSnapshot CaptureEndpoint()
    {
        if(IsInsideTree())throw new InvalidOperationException("Endpoint probe must remain detached.");
        return Capture();
    }
    internal (string Kind,ulong Node,ulong Body,ulong Cut) VerifyEndpointPhysicalOwner(
        TerrainSettlementSnapshot snapshot,TerrainRingLayout.Patch owner,CollisionObject3D hit,double x,double z)
    {
        if(IsInsideTree())throw new InvalidOperationException("Endpoint probe must remain detached.");
        return VerifyPhysicalOwner(snapshot,owner,hit,x,z);
    }
    internal static string EndpointOwnerDigest(TerrainSettlementOwner[] owners)=>OwnerDigest(owners);
    internal void ReleaseEndpointProbe()
    {
        if(IsInsideTree())throw new InvalidOperationException("Endpoint probe was unexpectedly attached.");
        terrain=null;camera=null;oracle=null;finalSnapshot=null;recorded=true;Free();
    }

    public override void _Ready()
    {
        SetPhysicsProcess(false);
        try
        {
            var args=OS.GetCmdlineUserArgs();
            foreach(string arg in new[]{"frame-pacing","frame-pacing-fixture","warm","audit-ground","long-flight","turn","settle"})
                Require(args.Contains(arg),"Strict stop scene requires the unchanged long-turn argument: "+arg);
            Require(GetParent() is global::TerrainFlightCheck,"Strict stop verifier must observe the original TerrainFlightCheck.");
            oracleChecks=TerrainStopSettlementOracleChecks.Run(Require);
        }
        catch(Exception exception){Fail(exception);}
    }

    // Called only after the original fixture's serial/revision gate succeeds.
    // Returning false extends that wait; its route and final assertions remain.
    internal bool AllowFinish(ChunkTerrain host,Node3D target,ulong stopped,long stoppedTick)
    {
        if(failed)return false;
        try
        {
            if(!began)
            {
                Require(host.nested_rings&&!host.authority_only,"Strict stop fixture requires the saved visual nested-ring world.");
                Require(ReferenceEquals(host.target,target),"Terrain target differs from the actual route camera.");
                terrain=host;camera=target;endpoint=target.GlobalPosition;
                stopTime=stopped;stopTick=stoppedTick;oracle=new(stoppedTick);began=true;
                SetPhysicsProcess(true);
                GD.Print($"STOP_SETTLEMENT endpoint={endpoint}, stopped_tick={stopTick}");
            }
            Require(ReferenceEquals(terrain,host)&&ReferenceEquals(camera,target),"Terrain or route camera changed during settlement.");
            CheckDeadline();
            var snapshot=Capture();
            var state=oracle!.Observe(snapshot);Observe(snapshot);
            if(state!=TerrainSettlementState.Settled)return false;
            Require(oracle.SecondStableTick==oracle.FirstStableTick+1&&oracle.FirstStableTick>stopTick,
                "Settlement did not observe two consecutive completed terrain ticks after stopping.");
            Require(oracle.AuditedPhysicsFrame>oracle.ReadyPhysicsFrame&&rays.Count==9,
                "Settlement has no later complete physical audit.");
            Require(TerrainStopSettlementOracle.InvalidReason(snapshot,stopTick) is null,
                "Endpoint plan changed after the physical audit.");
            finalSnapshot=snapshot;ownerDigest=OwnerDigest(snapshot.Owners);acceptedTime=Time.GetTicksMsec();accepted=true;
            SetPhysicsProcess(false);
            GD.Print($"STOP_SETTLEMENT verified owners={snapshot.Owners.Length}, generation={snapshot.Generation}, ticks={oracle.FirstStableTick}/{oracle.SecondStableTick}, physical=9/9, elapsed_ms={Time.GetTicksMsec()-stopTime}");
            return true;
        }
        catch(Exception exception){Fail(exception);return false;}
    }

    public override void _PhysicsProcess(double delta)
    {
        if(!began||accepted||failed)return;
        try
        {
            CheckDeadline();
            var snapshot=Capture();
            var state=oracle!.Observe(snapshot);Observe(snapshot);
            if(state!=TerrainSettlementState.ReadyForPhysics||snapshot.PhysicsFrame<=oracle.ReadyPhysicsFrame)return;
            AuditPhysicalCoverage(snapshot);
        }
        catch(Exception exception){Fail(exception);}
    }

    private void CheckDeadline()
    {
        if(Time.GetTicksMsec()-stopTime>DeadlineMilliseconds)
            throw new InvalidOperationException("Endpoint terrain failed strict settlement within the unchanged 90-second stop deadline: "+oracle!.Reason);
    }

    private TerrainSettlementSnapshot Capture()
    {
        var host=terrain??throw new InvalidOperationException("Terrain observer is not bound.");
        var target=camera??throw new InvalidOperationException("Route camera observer is not bound.");
        if(!GodotObject.IsInstanceValid(host)||!GodotObject.IsInstanceValid(target)||!host.IsInsideTree()||!target.IsInsideTree())
            throw new InvalidOperationException("Terrain or camera was removed before settlement verification.");
        if(!ReferenceEquals(host.target,target)||host.GlobalTransform!=Transform3D.Identity)
            throw new InvalidOperationException("Saved route target or terrain world transform changed.");
        if(host.last_error.Length!=0||host._cave_streamer?.last_error.Length>0)
            throw new InvalidOperationException("Producer error during stop: "+host.last_error+" "+host._cave_streamer?.last_error);
        var layout=LayoutField.GetValue(host) as TerrainRingLayout??throw new InvalidOperationException("Terrain layout is absent.");
        var stream=StreamField.GetValue(host) as TerrainRingStream??throw new InvalidOperationException("Terrain stream is absent.");
        var render=RenderField.GetValue(host) as Dictionary<Vector3I,TerrainRingMeshGeometry.Data>??
            throw new InvalidOperationException("Committed render ownership map is absent.");
        var requested=stream.Requested;
        var owners=Array.Empty<TerrainSettlementOwner>();
        // Avoid hundreds of native metadata views while the numerical request
        // is visibly incomplete. All rejection predicates are read-only.
        bool canInspect=requested is not null&&ReferenceEquals(requested,stream.Committed)&&stream.IsCoverageComplete&&
            !layout.NeedsUpdate(new Vector2(endpoint.X,endpoint.Z),requested)&&
            UploadField.GetValue(host) is null&&host._staged.Count==0&&
            host._active_chunks.Count==requested.Patches.Length&&render.Count==requested.Patches.Length;
        if(canInspect)owners=ReadOwners(host,requested!,render);
        return new(host.StreamingFrameSerial,Engine.GetPhysicsFrames(),stream.Generation,
            host.partition_revision,host.committed_revision,(long)SourceField.GetValue(host)!,
            (long)RequestedSourceField.GetValue(stream)!,(long)CommittedSourceField.GetValue(stream)!,
            endpoint,target.GlobalPosition,layout,requested,stream.Committed,stream.IsCoverageComplete,
            UploadField.GetValue(host) is not null,host._staged.Count,host._active_chunks.Count,render.Count,
            host._teleport_pending,host.terrain_collision_enabled,CommittedCaveCutId(host),owners);
    }

    private static ulong CommittedCaveCutId(ChunkTerrain host)
    {
        var cut=host._cave_streamer?._surface_transaction;
        return cut is {committed:true}&&GodotObject.IsInstanceValid(cut)?cut.GetInstanceId():0;
    }

    private static TerrainSettlementOwner[] ReadOwners(ChunkTerrain host,TerrainRingLayout.Plan requested,
        IReadOnlyDictionary<Vector3I,TerrainRingMeshGeometry.Data> render)
    {
        var owners=new TerrainSettlementOwner[requested.Patches.Length];
        using var tileKey=new StringName("tile");
        using var fingerprintKey=new StringName("ring_geometry_fingerprint");
        using var sourceKey=new StringName("ring_source_revision");
        using var regionsKey=new StringName("terrain_owned_regions");
        for(int i=0;i<owners.Length;i++)
        {
            var requestedPatch=requested.Patches[i];
            if(!render.TryGetValue(requestedPatch.Key,out var data)||
                !host._active_chunks.TryGetValue(requestedPatch.Key,out var raw))continue;
            using(raw)
            {
                var node=raw.VariantType==Variant.Type.Object?raw.AsGodotObject() as MeshInstance3D:null;
                if(node is null||!GodotObject.IsInstanceValid(node)||node.Mesh is not {} mesh||!GodotObject.IsInstanceValid(mesh))continue;
                bool identity=data.Patch==requestedPatch&&node.GetParent()==host&&node.IsVisibleInTree()&&
                    node.Position==new Vector3((float)data.Patch.OriginX,0,(float)data.Patch.OriginZ)&&
                    node.Basis==Basis.Identity&&node.HasMeta(tileKey)&&node.HasMeta(fingerprintKey)&&
                    node.HasMeta(sourceKey)&&node.HasMeta(regionsKey);
                string fingerprint="";long tagged=-1;
                if(identity)
                {
                    using var tile=node.GetMeta(tileKey);
                    using var product=node.GetMeta(fingerprintKey);
                    using var source=node.GetMeta(sourceKey);
                    using var regionVariant=node.GetMeta(regionsKey);
                    identity=tile.VariantType==Variant.Type.Vector3I&&tile.AsVector3I()==data.Patch.Key&&
                        product.VariantType==Variant.Type.String&&source.VariantType==Variant.Type.Int&&
                        regionVariant.VariantType==Variant.Type.Array;
                    if(identity)
                    {
                        fingerprint=product.AsString();tagged=source.AsInt64();
                        using var regions=regionVariant.AsGodotArray();
                        var expected=data.Patch.OwnedRegions();
                        identity=fingerprint.Length>0&&fingerprint==data.GeometryFingerprint&&regions.Count==expected.Length;
                        for(int n=0;identity&&n<expected.Length;n++)
                        {
                            using var region=regions[n];
                            identity=region.VariantType==Variant.Type.Rect2&&region.AsRect2()==expected[n];
                        }
                    }
                }
                // A reused identical numerical product may legitimately retain
                // an older node tag. The exact stream/host source revisions and
                // complete product fingerprint establish current provenance.
                owners[i]=new(data.Patch,node.GetInstanceId(),mesh.GetInstanceId(),tagged,fingerprint,identity);
            }
        }
        return owners;
    }

    private void AuditPhysicalCoverage(TerrainSettlementSnapshot before)
    {
        var host=terrain!;var cell=host.world_to_chunk(endpoint);
        var space=host.GetWorld3D().DirectSpaceState;
        var completed=new List<RayWitness>(9);
        using var positionKey=Variant.From("position");
        using var colliderKey=Variant.From("collider");
        for(int z=-1;z<=1;z++)for(int x=-1;x<=1;x++)
        {
            var sample=cell+new Vector2I(x,z);
            bool visible=host.HasVisibleGround(sample);visibleSamples++;
            if(!visible)visibleMisses++;
            Require(visible,"Final stop audit has uncovered visible ground at "+sample);
            float px=(float)((sample.X+.5)*host.chunk_size),pz=(float)((sample.Y+.5)*host.chunk_size);
            var possible=before.Requested!.Patches.Where(patch=>patch.Contains(px,pz)).ToArray();
            Require(possible.Length==1,"Final stop sample does not have exactly one requested owner at "+sample);
            uniquelyOwnedSamples++;
            using var query=PhysicsRayQueryParameters3D.Create(new Vector3(px,20000,pz),new Vector3(px,-20000,pz),1);
            query.CollideWithAreas=false;
            using var hit=space.IntersectRay(query);
            physicalSamples++;if(hit.Count==0)physicalMisses++;else physicalHits++;
            Require(hit.Count!=0&&hit.ContainsKey(positionKey)&&hit.ContainsKey(colliderKey),
                "Final stop physical ray missed terrain at "+sample);
            using var position=hit[positionKey];
            using var colliderVariant=hit[colliderKey];
            Require(position.VariantType==Variant.Type.Vector3&&position.AsVector3().IsFinite(),
                "Final stop ray returned an invalid physical point at "+sample);
            var collider=colliderVariant.VariantType==Variant.Type.Object?colliderVariant.AsGodotObject() as CollisionObject3D:null;
            Require(collider is not null&&GodotObject.IsInstanceValid(collider)&&host.IsAncestorOf(collider)&&
                (collider.CollisionLayer&1u)!=0,"Final stop ray hit an unrelated or disabled collider at "+sample);
            var ownership=VerifyPhysicalOwner(before,possible[0],collider!,px,pz);
            completed.Add(new(sample,new Vector3(px,endpoint.Y,pz),position.AsVector3(),possible[0].Key,
                collider!.GetInstanceId(),ownership.Kind,ownership.Node,ownership.Body,ownership.Cut));
        }
        var after=Capture();
        Require(oracle!.RecordPhysics(after,completed.Count,completed.Count,completed.Count,completed.Count),
            "Endpoint plan or actual owners changed during the final physical audit.");
        rays.Clear();rays.AddRange(completed);Observe(after);
    }

    private (string Kind,ulong Node,ulong Body,ulong Cut) VerifyPhysicalOwner(
        TerrainSettlementSnapshot snapshot,TerrainRingLayout.Patch requested,CollisionObject3D hit,double x,double z)
    {
        var host=terrain!;
        using var raw=host._active_chunks[requested.Key];
        var node=raw.As<MeshInstance3D>();
        if(!GodotObject.IsInstanceValid(node)||node.Mesh is not {} mesh||!GodotObject.IsInstanceValid(mesh))
            throw new InvalidOperationException("Requested physical owner has no current mesh: "+requested.Key);
        var witness=snapshot.Owners.First(owner=>owner.Patch.Key==requested.Key);
        Require(node.GetInstanceId()==witness.NodeId&&mesh.GetInstanceId()==witness.MeshId,
            "Requested physical owner changed after the stable snapshot: "+requested.Key);
        var body=node.GetNodeOrNull<StaticBody3D>("NearTerrainCollision");
        var ground=body?.GetNodeOrNull<CollisionShape3D>("Heightfield");
        bool bodyValid=body is not null&&GodotObject.IsInstanceValid(body)&&body.IsInsideTree();
        bool groundEnabled=bodyValid&&(body!.CollisionLayer&1u)!=0&&ground is not null&&
            GodotObject.IsInstanceValid(ground)&&!ground.Disabled&&ground.Shape is {} shape&&GodotObject.IsInstanceValid(shape);
        using var source=bodyValid?body!.GetMeta("terrain_collision_source_mesh",-1L):default;
        using var span=bodyValid?body!.GetMeta("terrain_collision_source_span",double.NaN):default;
        using var resolution=bodyValid?body!.GetMeta("terrain_collision_source_resolution",-1):default;
        using var nodeResolution=node.GetMeta("resolution",-2);
        // An absent body can be legitimate only for the exact cave
        // replacement branch below. An existing body must identify this mesh.
        bool sourceCurrent=body is null||bodyValid&&source.VariantType==Variant.Type.Int&&
            source.AsInt64()==unchecked((long)mesh.GetInstanceId())&&span.VariantType==Variant.Type.Float&&
            span.AsDouble()==requested.Size&&resolution.VariantType==Variant.Type.Int&&
            nodeResolution.VariantType==Variant.Type.Int&&resolution.AsInt32()==nodeResolution.AsInt32();

        bool caveColumn=false,currentPatch=false,parentBinding=false;
        ulong cutId=0;
        var cut=host._cave_streamer?._surface_transaction;
        if(cut is {committed:true,collision_enabled:true}&&GodotObject.IsInstanceValid(cut)&&
            cut.GetInstanceId()==snapshot.CommittedCaveCutId)
        {
            var column=new Vector2I((int)Math.Floor(x/64),(int)Math.Floor(z/64));
            caveColumn=cut.columns.ContainsKey(column);
            if(caveColumn)
            {
                cutId=cut.GetInstanceId();
                var patch=hit.GetParent() as MeshInstance3D;
                if(patch is not null&&GodotObject.IsInstanceValid(patch)&&patch.IsVisibleInTree()&&patch.Mesh is not null&&
                    ReferenceEquals(patch.GetNodeOrNull<StaticBody3D>("CaveCollision"),hit))
                {
                    int matches=0;
                    for(int i=0;i<cut.patches.Count;i++)
                    {
                        using var value=cut.patches[i];
                        if(value.VariantType==Variant.Type.Object&&value.AsGodotObject()==patch)matches++;
                    }
                    currentPatch=matches==1;
                }
                parentBinding=CaveParentBindingMatches(cut,node,mesh,ground);
            }
        }
        ulong bodyId=bodyValid?body!.GetInstanceId():0,hitId=hit.GetInstanceId();
        var proof=new TerrainSettlementPhysicalOwner(hitId,bodyId,sourceCurrent,groundEnabled,caveColumn,currentPatch,parentBinding);
        Require(TerrainStopSettlementOracle.PhysicalOwnerMatches(proof),
            "Final ray was not owned by the exact requested mesh/body or its current committed cave replacement: "+
            requested.Key+" hit="+hitId+" expected="+bodyId+" source="+sourceCurrent+" ground="+groundEnabled+
            " cave_column="+caveColumn+" cave_patch="+currentPatch+" cave_parent="+parentBinding);
        return(hitId==bodyId?"requested-body":"committed-cave-patch",node.GetInstanceId(),bodyId,cutId);
    }

    private static bool CaveParentBindingMatches(CaveSurfaceTransaction cut,MeshInstance3D node,Mesh mesh,CollisionShape3D? ground)
    {
        if(ground is not null&&!GodotObject.IsInstanceValid(ground))return false;
        // Read only private native-copy views. Do not call baseline() or
        // InputsCurrent(), and never dispose the public records/patches aliases.
        for(int i=0;i<cut.records.Count;i++)
        {
            using var value=cut.records[i];
            using var record=value.AsGodotDictionary();
            using var nodeValue=record["node"];
            if(nodeValue.AsGodotObject()!=node)continue;
            using var meshValue=record["mesh"];
            using var transformValue=record["transform"];
            using var shapeNodeValue=record["shape_node"];
            using var assignedValue=record["ground_shape"];
            using var originalValue=record["original_shape"];
            using var originalTransform=record["original_shape_transform"];
            if(meshValue.As<Mesh>()!=mesh||transformValue.AsTransform3D()!=node.GlobalTransform)return false;
            if(shapeNodeValue.VariantType==Variant.Type.Nil)
                return ground is null&&assignedValue.VariantType==Variant.Type.Nil&&originalValue.VariantType==Variant.Type.Nil;
            var recordedNode=shapeNodeValue.As<CollisionShape3D>();
            if(ground is null||!GodotObject.IsInstanceValid(recordedNode)||recordedNode!=ground)return false;
            var assigned=assignedValue.As<Shape3D>();
            var expectedTransform=assigned==originalValue.As<Shape3D>()?originalTransform.AsTransform3D():Transform3D.Identity;
            // Null or empty clipped ground and an already disabled parent are
            // legitimate when this exact committed cave patch supplies the hit.
            return ground.Shape==assigned&&ground.Transform==expectedTransform;
        }
        return false;
    }

    private void Observe(TerrainSettlementSnapshot snapshot)
    {
        observations++;ulong now=Time.GetTicksMsec();
        string reason=oracle!.Reason;
        if(checkpoints.Count<128&&(checkpoints.Count==0||reason!=lastReason||now-lastCheckpoint>=1000))
        {
            checkpoints.Add(new(now,snapshot.Tick,snapshot.Generation,snapshot.PartitionRevision,snapshot.CommittedRevision,
                snapshot.Requested?.Patches.Length??0,snapshot.ActiveCount,snapshot.StagedCount,
                snapshot.UploadPending,snapshot.CoverageComplete,reason));lastCheckpoint=now;
        }
        lastReason=reason;
    }

    private static string OwnerDigest(TerrainSettlementOwner[] owners)
    {
        using var bytes=new MemoryStream();
        using(var writer=new BinaryWriter(bytes,Encoding.UTF8,leaveOpen:true))
        {
            writer.Write(owners.Length);
            foreach(var owner in owners)
            {
                var p=owner.Patch;
                writer.Write(p.Key.X);writer.Write(p.Key.Y);writer.Write(p.Key.Z);writer.Write(p.Size);
                writer.Write(p.Hole.CoveredBits);writer.Write(p.DetailDivisor);writer.Write(p.LocalGround);writer.Write(p.ExactGroundCells);
                writer.Write(owner.NodeId);writer.Write(owner.MeshId);writer.Write(owner.TaggedSourceRevision);
                writer.Write(owner.GeometryFingerprint);writer.Write(owner.SceneIdentityMatches);
            }
        }
        return Convert.ToHexString(SHA256.HashData(bytes.GetBuffer().AsSpan(0,checked((int)bytes.Length)))).ToLowerInvariant();
    }

    private void Require(bool condition,string message)
    {checks++;if(!condition)throw new InvalidOperationException(message);}
    private void Fail(Exception exception)
    {
        if(failed)return;failed=true;error=exception.ToString();SetPhysicsProcess(false);
        GD.PushError("Strict terrain stop settlement failed: "+error);GetTree().Quit(1);
    }

    public override void _ExitTree()
    {
        if(recorded)return;recorded=true;
        try
        {
            using var observationsArray=new A();
            foreach(var point in checkpoints)
            {
                using var row=new D{["ticks_ms"]=point.Ticks,["terrain_tick"]=point.TerrainTick,["generation"]=point.Generation,
                    ["partition_revision"]=point.RequestedRevision,["committed_revision"]=point.CommittedRevision,
                    ["requested_owners"]=point.RequestedOwners,["active_owners"]=point.ActiveOwners,["staged_owners"]=point.StagedOwners,
                    ["upload_pending"]=point.UploadPending,["coverage_complete"]=point.CoverageComplete,["reason"]=point.Reason};
                observationsArray.Add(row);
            }
            using var rayArray=new A();
            foreach(var ray in rays)
            {
                using var row=new D{["cell"]=ray.Cell,["sample"]=ray.Sample,["hit"]=ray.Hit,
                    ["requested_owner"]=ray.RequestedOwner,["collider_id"]=ray.ColliderId,["physical_owner_kind"]=ray.OwnerKind,
                    ["requested_node_id"]=ray.RequestedNodeId,["requested_body_id"]=ray.RequestedBodyId,["committed_cave_cut_id"]=ray.CaveCutId};rayArray.Add(row);
            }
            using var measurements=new D
            {
                ["scope"]="Additive endpoint-settlement verification after the unchanged long-turn flight. Exact requested/committed plan identity, endpoint layout validity, source revisions, complete patch/mask/node ownership, two consecutive completed terrain ticks and a later nine-ray physical audit. Original flight coverage/ring assertions and observer remain independently required by native exit. This is not a throughput measurement or completion proof for future cave discoveries.",
                ["oracle_checks"]=oracleChecks,["observations"]=observations,["began"]=began,["accepted"]=accepted,
                ["endpoint"]=endpoint,["stopped_terrain_tick"]=stopTick,["stop_deadline_ms"]=DeadlineMilliseconds,
                ["elapsed_since_stop_ms"]=began?Time.GetTicksMsec()-stopTime:0,
                ["verified_elapsed_since_stop_ms"]=accepted?(long)(acceptedTime-stopTime):-1,
                ["first_stable_terrain_tick"]=oracle?.FirstStableTick??-1,["second_stable_terrain_tick"]=oracle?.SecondStableTick??-1,
                ["ready_physics_frame"]=oracle?.ReadyPhysicsFrame??0,["audited_physics_frame"]=oracle?.AuditedPhysicsFrame??0,
                ["generation"]=finalSnapshot?.Generation??-1,["partition_revision"]=finalSnapshot?.PartitionRevision??-1,
                ["final_terrain_tick"]=finalSnapshot?.Tick??-1,["final_physics_frame"]=finalSnapshot?.PhysicsFrame??0,
                ["committed_cave_cut_id"]=finalSnapshot?.CommittedCaveCutId??0,
                ["committed_revision"]=finalSnapshot?.CommittedRevision??-1,
                ["host_source_revision"]=finalSnapshot?.HostSourceRevision??-1,
                ["requested_source_revision"]=finalSnapshot?.RequestedSourceRevision??-1,
                ["committed_source_revision"]=finalSnapshot?.CommittedSourceRevision??-1,
                ["same_requested_committed_plan"]=finalSnapshot is {} final&&ReferenceEquals(final.Requested,final.Committed),
                ["requested_camera"]=finalSnapshot?.Requested?.Camera??Vector2.Inf,
                ["requested_base_size"]=finalSnapshot?.Requested?.BaseSize??0,
                ["requested_outer_rings"]=finalSnapshot?.Requested?.OuterRings??-1,
                ["verified_owners"]=finalSnapshot?.Owners.Length??0,["owner_identity_sha256"]=ownerDigest,
                ["physical_samples"]=physicalSamples,["physical_hits"]=physicalHits,["physical_misses"]=physicalMisses,
                ["visible_samples"]=visibleSamples,["visible_misses"]=visibleMisses,["uniquely_owned_samples"]=uniquelyOwnedSamples,
                ["final_physical_samples"]=rays.Count,
                ["last_wait_reason"]=lastReason,["checkpoints"]=observationsArray,["final_physical_audit"]=rayArray,
                ["physical_owner_rule"]="A terrain-descendant hit alone is insufficient. The ordinary hit must be the exact current requested node's NearTerrainCollision with matching mesh/span/resolution metadata and enabled Heightfield. A cave hit must instead be a current committed replacement in that sample's cut column, with the exact current requested parent record, mesh, transform and assigned shape binding, including legitimate null/empty/disabled parent ground. Existing parent bodies still require current source metadata; an absent shape node must be explicitly absent in the record. Temporary flight support and retired cut nodes cannot certify settlement.",
                ["native_ownership_note"]="Witnesses retain only managed plans, values, strings and instance IDs. Native metadata/result views are private scoped copies; borrowed nodes, meshes and colliders are never disposed. No forced collection or scheduling mutation is introduced."
            };
            bool passed=began&&accepted&&!failed&&oracleChecks>0&&rays.Count==9;
            GD.Print("STOP_SETTLEMENT_PROOF "+Json.Stringify(measurements));
            MigrationEvidence.Write("terrain-stop-settlement",checks,passed,measurements,
                failed?error:passed?"":"The original scene exited before the strict endpoint settlement proof completed.");
        }
        catch(Exception exception){GD.PushError("Could not write strict terrain stop evidence: "+exception);}
        finally{terrain=null;camera=null;oracle=null;finalSnapshot=null;}
    }
}
