using Godot;
using PredatorIsle.Terrain;
using System;
using System.Linq;

namespace PredatorIsle.Checks;

// Pure managed witnesses. The verifier keeps no Node, Mesh, collision shape,
// material, Godot Array or Dictionary in a settlement observation.
internal readonly record struct TerrainSettlementOwner(
    TerrainRingLayout.Patch Patch,ulong NodeId,ulong MeshId,long TaggedSourceRevision,
    string GeometryFingerprint,bool SceneIdentityMatches);

internal sealed record TerrainSettlementSnapshot(
    long Tick,ulong PhysicsFrame,long Generation,long PartitionRevision,long CommittedRevision,
    long HostSourceRevision,long RequestedSourceRevision,long CommittedSourceRevision,
    Vector3 Endpoint,Vector3 ActualPosition,TerrainRingLayout Layout,
    TerrainRingLayout.Plan? Requested,TerrainRingLayout.Plan? Committed,
    bool CoverageComplete,bool UploadPending,int StagedCount,int ActiveCount,int RenderCount,
    bool TeleportPending,bool CollisionEnabled,ulong CommittedCaveCutId,TerrainSettlementOwner[] Owners);

internal readonly record struct TerrainSettlementPhysicalOwner(
    ulong HitBodyId,ulong RequestedBodyId,bool ParentSourceCurrent,bool GroundEnabled,
    bool CommittedCaveColumn,bool CurrentCavePatch,bool CaveParentBindingCurrent);

internal enum TerrainSettlementState { Waiting,ReadyForPhysics,Settled }

/// <summary>
/// A test oracle, not a scheduler. A complete previous request is insufficient
/// when the retained layout still needs to follow the actual stopped endpoint.
/// </summary>
internal sealed class TerrainStopSettlementOracle
{
    private readonly long stoppedTick;
    private TerrainSettlementSnapshot? candidate,physicalProof;
    private long lastTick=-1;
    internal string Reason{get;private set;}="endpoint not observed";
    internal int StableTicks{get;private set;}
    internal long FirstStableTick{get;private set;}=-1;
    internal long SecondStableTick{get;private set;}=-1;
    internal ulong ReadyPhysicsFrame{get;private set;}
    internal ulong AuditedPhysicsFrame{get;private set;}

    internal TerrainStopSettlementOracle(long stoppedTick)=>this.stoppedTick=stoppedTick;

    internal static string? InvalidReason(TerrainSettlementSnapshot value,long stoppedTick)
    {
        if(value.Tick<=stoppedTick)return "endpoint has not completed a terrain tick";
        if(!value.Endpoint.IsFinite()||value.ActualPosition!=value.Endpoint)return "camera is not at the frozen endpoint";
        if(value.TeleportPending)return "teleport is still pending";
        if(!value.CollisionEnabled)return "terrain collision is disabled";
        if(value.Requested is not {} requested||value.Committed is null||requested.Patches.Length==0)
            return "requested or committed plan is absent";
        if(requested.BaseSize!=value.Layout.BaseSize||requested.OuterRings!=value.Layout.OuterRings)
            return "requested plan belongs to a different terrain layout";
        if(value.Layout.NeedsUpdate(new Vector2(value.Endpoint.X,value.Endpoint.Z),requested))
            return "requested layout still needs the endpoint replan";
        if(!ReferenceEquals(requested,value.Committed)||!value.CoverageComplete)
            return "the actual current request is not fully committed";
        if(value.HostSourceRevision!=value.RequestedSourceRevision||
            value.RequestedSourceRevision!=value.CommittedSourceRevision)
            return "current and committed source revisions differ";
        if(value.PartitionRevision!=value.CommittedRevision)return "partition revision is not committed";
        if(value.UploadPending||value.StagedCount!=0)return "publication upload or staging remains";
        int count=requested.Patches.Length;
        if(value.ActiveCount!=count||value.RenderCount!=count||value.Owners.Length!=count)
            return "actual owner maps do not match the requested population";
        if(requested.Patches.Select(p=>p.Key).Distinct().Count()!=count||
            value.Owners.Select(p=>p.NodeId).Distinct().Count()!=count)
            return "a requested key or active node identity is duplicated";
        for(int i=0;i<count;i++)
        {
            var owner=value.Owners[i];
            if(owner.Patch!=requested.Patches[i]||!owner.SceneIdentityMatches||
                owner.NodeId==0||owner.MeshId==0||string.IsNullOrEmpty(owner.GeometryFingerprint))
                return "actual owner geometry, mask or node identity differs";
        }
        return null;
    }

    private static bool SameIdentity(TerrainSettlementSnapshot left,TerrainSettlementSnapshot right)=>
        left.Endpoint==right.Endpoint&&ReferenceEquals(left.Layout,right.Layout)&&
        ReferenceEquals(left.Requested,right.Requested)&&ReferenceEquals(left.Committed,right.Committed)&&
        left.Generation==right.Generation&&left.PartitionRevision==right.PartitionRevision&&
        left.HostSourceRevision==right.HostSourceRevision&&
        left.RequestedSourceRevision==right.RequestedSourceRevision&&
        left.CommittedSourceRevision==right.CommittedSourceRevision&&left.CommittedCaveCutId==right.CommittedCaveCutId&&
        left.Owners.SequenceEqual(right.Owners);

    internal TerrainSettlementState Observe(TerrainSettlementSnapshot value)
    {
        if(InvalidReason(value,stoppedTick) is {} invalid)
        {
            Reset();Reason=invalid;return TerrainSettlementState.Waiting;
        }
        if(candidate is null||!SameIdentity(candidate,value)||value.Tick<lastTick||value.Tick>lastTick+1)
        {
            candidate=value;physicalProof=null;StableTicks=1;lastTick=value.Tick;
            FirstStableTick=value.Tick;SecondStableTick=-1;ReadyPhysicsFrame=AuditedPhysicsFrame=0;
        }
        else if(value.Tick>lastTick)
        {
            lastTick=value.Tick;StableTicks++;
            if(StableTicks==2){SecondStableTick=value.Tick;ReadyPhysicsFrame=value.PhysicsFrame;}
        }
        if(StableTicks<2){Reason="awaiting a second completed terrain tick";return TerrainSettlementState.Waiting;}
        if(physicalProof is not null&&SameIdentity(physicalProof,value)&&AuditedPhysicsFrame>ReadyPhysicsFrame)
        {Reason="current endpoint request and final physical coverage verified";return TerrainSettlementState.Settled;}
        Reason="awaiting a later physics audit of the same plan and owners";
        return TerrainSettlementState.ReadyForPhysics;
    }

    internal static bool PhysicalOwnerMatches(TerrainSettlementPhysicalOwner value)
    {
        if(value.HitBodyId==0||!value.ParentSourceCurrent)return false;
        if(value.CommittedCaveColumn&&!value.CaveParentBindingCurrent)return false;
        if(value.RequestedBodyId!=0&&value.HitBodyId==value.RequestedBodyId)return value.GroundEnabled;
        return value.CommittedCaveColumn&&value.CurrentCavePatch&&value.CaveParentBindingCurrent;
    }

    internal bool RecordPhysics(TerrainSettlementSnapshot value,int samples,int physicalHits,int visibleCells,int uniquelyOwnedSamples)
    {
        var state=Observe(value);
        if(state==TerrainSettlementState.Waiting||value.PhysicsFrame<=ReadyPhysicsFrame||
            samples!=9||physicalHits!=9||visibleCells!=9||uniquelyOwnedSamples!=9)return false;
        physicalProof=value;AuditedPhysicsFrame=value.PhysicsFrame;return true;
    }

    private void Reset()
    {
        candidate=physicalProof=null;StableTicks=0;lastTick=-1;
        FirstStableTick=SecondStableTick=-1;ReadyPhysicsFrame=AuditedPhysicsFrame=0;
    }
}

internal static class TerrainStopSettlementOracleChecks
{
    internal static int Run(Action<bool,string> require)
    {
        int checks=0;void Check(bool ok,string message){checks++;require(ok,message);}
        var layout=new TerrainRingLayout(32,3,4000);
        var point=new Vector3(16,100,16);
        var plan=TerrainRingGround.Apply(layout.Select(new Vector2(point.X,point.Z)),Array.Empty<Rect2>());
        var owners=plan.Patches.Select((patch,index)=>new TerrainSettlementOwner(patch,
            (ulong)(index+1),(ulong)(index+1001),7,"product-"+index,true)).ToArray();
        var value=new TerrainSettlementSnapshot(11,20,5,9,9,7,7,7,point,point,layout,plan,plan,true,
            false,0,owners.Length,owners.Length,false,true,0,owners);
        TerrainStopSettlementOracle New()=>new(10);
        void Rejected(TerrainSettlementSnapshot sample,string expected)
        {
            var oracle=New();Check(oracle.Observe(sample)==TerrainSettlementState.Waiting&&
                oracle.Reason.Contains(expected,StringComparison.Ordinal),"Settlement accepted invalid state: "+expected);
        }
        Check(TerrainStopSettlementOracle.InvalidReason(value,10) is null,"Valid endpoint plan was rejected.");
        Rejected(value with{Tick=10},"completed a terrain tick");
        Rejected(value with{ActualPosition=point+Vector3.Right},"frozen endpoint");
        var differentLayout=plan with{BaseSize=64};
        Rejected(value with{Requested=differentLayout,Committed=differentLayout},"different terrain layout");

        var beyond=point+Vector3.Right*64;
        var stale=value with{Endpoint=beyond,ActualPosition=beyond};
        Check(layout.NeedsUpdate(new Vector2(beyond.X,beyond.Z),plan),"Stale-plan control did not cross a real recenter boundary.");
        Check(stale.Tick>10&&stale.PartitionRevision==stale.CommittedRevision&&stale.CoverageComplete,
            "Stale-plan counterexample no longer satisfies the old serial/revision stop predicate.");
        Rejected(stale,"endpoint replan");
        Rejected(value with{CoverageComplete=false},"fully committed");
        Rejected(value with{Committed=plan with{Patches=plan.Patches[..^1]}},"fully committed");
        Rejected(value with{Committed=plan with{}},"fully committed");
        Rejected(value with{CommittedSourceRevision=6},"source revisions");
        Rejected(value with{HostSourceRevision=8},"source revisions");
        Rejected(value with{CommittedRevision=8},"partition revision");
        Rejected(value with{UploadPending=true},"upload or staging");
        Rejected(value with{StagedCount=1},"upload or staging");
        Rejected(value with{TeleportPending=true},"teleport");
        Rejected(value with{CollisionEnabled=false},"collision");
        Rejected(value with{ActiveCount=owners.Length-1},"owner maps");

        var changed=(TerrainSettlementOwner[])owners.Clone();
        changed[0]=changed[0] with{Patch=changed[0].Patch with{Hole=new TerrainRingLayout.Mask(0,0,1,1)}};
        Check(changed.Length==owners.Length&&changed[0].Patch.Key==owners[0].Patch.Key,
            "Wrong-mask control changed counts or keys instead of ownership.");
        Rejected(value with{Owners=changed},"geometry, mask or node");
        changed=(TerrainSettlementOwner[])owners.Clone();changed[1]=changed[1] with{NodeId=changed[0].NodeId};
        Rejected(value with{Owners=changed},"duplicated");
        changed=(TerrainSettlementOwner[])owners.Clone();changed[0]=changed[0] with{SceneIdentityMatches=false};
        Rejected(value with{Owners=changed},"geometry, mask or node");

        var ordinary=new TerrainSettlementPhysicalOwner(10,10,true,true,false,false,false);
        Check(TerrainStopSettlementOracle.PhysicalOwnerMatches(ordinary),"Current requested-owner ground was rejected.");
        Check(!TerrainStopSettlementOracle.PhysicalOwnerMatches(ordinary with{HitBodyId=20}),
            "A terrain-descendant fallback body certified a missing requested-owner hit.");
        Check(!TerrainStopSettlementOracle.PhysicalOwnerMatches(ordinary with{ParentSourceCurrent=false}),
            "A body from an old source mesh certified current ownership.");
        Check(!TerrainStopSettlementOracle.PhysicalOwnerMatches(ordinary with{GroundEnabled=false}),
            "A missing or disabled requested ground shape certified settlement.");
        Check(!TerrainStopSettlementOracle.PhysicalOwnerMatches(ordinary with{RequestedBodyId=0}),
            "An absent requested collision body certified settlement.");
        Check(!TerrainStopSettlementOracle.PhysicalOwnerMatches(ordinary with{HitBodyId=0}),
            "An absent ray collider certified settlement.");
        var cave=new TerrainSettlementPhysicalOwner(20,10,true,true,true,true,true);
        Check(TerrainStopSettlementOracle.PhysicalOwnerMatches(cave),
            "A current committed cave patch with its exact clipped-parent binding was rejected.");
        Check(TerrainStopSettlementOracle.PhysicalOwnerMatches(cave with{GroundEnabled=false}),
            "A committed replacement with an exact empty/null/disabled parent ground binding was rejected.");
        Check(TerrainStopSettlementOracle.PhysicalOwnerMatches(cave with{GroundEnabled=false,RequestedBodyId=0}),
            "A committed replacement with an explicitly absent parent shape/body binding was rejected.");
        Check(!TerrainStopSettlementOracle.PhysicalOwnerMatches(cave with{GroundEnabled=false,CurrentCavePatch=false}),
            "A fallback hit bypassed the absent-parent-ground rule.");
        Check(!TerrainStopSettlementOracle.PhysicalOwnerMatches(cave with{ParentSourceCurrent=false}),
            "A committed replacement hid a stale existing parent body source.");
        Check(!TerrainStopSettlementOracle.PhysicalOwnerMatches(cave with{CommittedCaveColumn=false}),
            "An uncommitted or unrelated cave column certified settlement.");
        Check(!TerrainStopSettlementOracle.PhysicalOwnerMatches(cave with{CurrentCavePatch=false}),
            "A retired cave patch certified current physical coverage.");
        Check(!TerrainStopSettlementOracle.PhysicalOwnerMatches(cave with{CaveParentBindingCurrent=false}),
            "A cave patch with a stale parent mesh/shape binding certified settlement.");
        Check(!TerrainStopSettlementOracle.PhysicalOwnerMatches(cave with{HitBodyId=10,CaveParentBindingCurrent=false}),
            "An unclipped current body hid a stale committed cave-parent binding.");

        var stable=New();
        Check(stable.Observe(value)==TerrainSettlementState.Waiting&&stable.StableTicks==1,"One completed tick certified settlement.");
        Check(stable.Observe(value)==TerrainSettlementState.Waiting&&stable.StableTicks==1,"Repeated reads counted as completed ticks.");
        var second=value with{Tick=12,PhysicsFrame=21};
        Check(stable.Observe(second)==TerrainSettlementState.ReadyForPhysics&&stable.StableTicks==2,
            "Two identical completed ticks failed to request the physical audit.");
        Check(!stable.RecordPhysics(second,9,9,9,9),"An audit from the same physics frame bypassed the fence.");
        var audit=second with{PhysicsFrame=22};
        Check(!stable.RecordPhysics(audit,9,8,9,9),"A physical miss was accepted.");
        Check(!stable.RecordPhysics(audit,9,9,8,9),"A missing visible cell was accepted.");
        Check(!stable.RecordPhysics(audit,9,9,9,8),"An ambiguous or absent requested owner was accepted.");
        Check(stable.RecordPhysics(audit,9,9,9,9),"A later complete physical audit was rejected.");
        Check(stable.Observe(audit with{Tick=13})==TerrainSettlementState.Settled,"Current settled proof did not survive its revalidation.");
        Check(stable.Observe(audit with{Tick=14,Generation=6})==TerrainSettlementState.Waiting&&stable.StableTicks==1,
            "A new generation reused the old physical proof.");

        var replacement=New();replacement.Observe(value);replacement.Observe(second);
        changed=(TerrainSettlementOwner[])owners.Clone();changed[0]=changed[0] with{NodeId=999999};
        Check(!replacement.RecordPhysics(audit with{Owners=changed},9,9,9,9)&&replacement.StableTicks==1,
            "Replacement scene owners reused the earlier physical audit window.");
        var caveChanged=New();caveChanged.Observe(value);caveChanged.Observe(second);
        Check(!caveChanged.RecordPhysics(audit with{CommittedCaveCutId=42},9,9,9,9)&&caveChanged.StableTicks==1,
            "A changed committed cave cut reused the earlier physics proof.");
        var gap=New();gap.Observe(value);
        Check(gap.Observe(value with{Tick=13})==TerrainSettlementState.Waiting&&gap.StableTicks==1,
            "Unobserved intervening terrain ticks counted as consecutive settlement evidence.");
        var invalidated=New();invalidated.Observe(value);invalidated.Observe(second);
        invalidated.Observe(second with{UploadPending=true});
        Check(invalidated.Observe(second with{Tick=13})==TerrainSettlementState.Waiting&&invalidated.StableTicks==1,
            "An intervening pending publication failed to reset settlement.");
        return checks;
    }
}
