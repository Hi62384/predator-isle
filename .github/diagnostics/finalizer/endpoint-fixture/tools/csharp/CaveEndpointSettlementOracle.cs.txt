using Godot;
using PredatorIsle.Terrain;
using System;
using System.Linq;

namespace PredatorIsle.Checks;

// Scalar/value witnesses only. No transaction, Node, Resource, Variant or native
// container is retained across frames by this oracle.
internal readonly record struct CaveEndpointCell(
    Vector3I Key,bool Wanted,bool CutPatch,bool Current,ulong NodeId,ulong MeshId,
    ulong BodyId,ulong ShapeNodeId,ulong ShapeId,uint CollisionLayer,bool ShapeDisabled,
    Transform3D NodeTransform,Transform3D BodyTransform,Transform3D ShapeTransform);

internal sealed record CaveEndpointIdentity(
    ulong StreamId,long Generation,long BundleId,Vector2I Region,long SurfaceSerial,
    ulong CutId,ulong MaskId,Vector2I[] Columns,Vector3I[] Wanted,CaveEndpointCell[] Cells);

internal sealed record CaveEndpointObservation(
    CaveEndpointIdentity Identity,bool FullCurrentBundle,bool CurrentPlan,
    bool ExactPublishedColumns,bool PendingPublication,bool SeamComplete);

internal readonly record struct CaveEndpointHit(
    Vector3I Key,ulong NodeId,ulong MeshId,ulong BodyId,ulong ShapeNodeId,ulong ShapeId,
    bool ExactCurrentCell,bool ExactShapeOwner,bool Visible,bool CollisionEnabled,bool CurrentCutPatch);

/// <summary>Composes the unchanged terrain oracle with current cave ownership.</summary>
internal sealed class CaveEndpointSettlementOracle
{
    private readonly long stoppedTick,expectedGeneration,expectedBundle;
    private readonly Vector2I expectedRegion;
    private readonly Vector2I[] mouthColumns;
    private readonly Vector3I[] probeCells;
    private TerrainStopSettlementOracle terrain;
    private CaveEndpointIdentity? candidate,physicalCave;
    internal string Reason{get;private set;}="cave endpoint not observed";
    internal long FirstStableTick=>terrain.FirstStableTick;
    internal long SecondStableTick=>terrain.SecondStableTick;
    internal ulong ReadyPhysicsFrame=>terrain.ReadyPhysicsFrame;
    internal ulong AuditedPhysicsFrame=>terrain.AuditedPhysicsFrame;

    internal CaveEndpointSettlementOracle(long stoppedTick,long generation,long bundle,Vector2I region,
        Vector2I[] mouthColumns,Vector3I[] probeCells)
    {
        this.stoppedTick=stoppedTick;expectedGeneration=generation;expectedBundle=bundle;expectedRegion=region;
        this.mouthColumns=(Vector2I[])mouthColumns.Clone();this.probeCells=(Vector3I[])probeCells.Clone();
        terrain=new(stoppedTick);
    }

    internal string? InvalidCaveReason(CaveEndpointObservation value)
    {
        var current=value.Identity;
        if(current.StreamId==0||current.CutId==0||current.MaskId==0)return "no actual committed cave cut";
        if(!value.FullCurrentBundle||current.Generation!=expectedGeneration||
            current.BundleId!=expectedBundle||current.Region!=expectedRegion)
            return "canonical source scope or generation changed";
        if(!value.CurrentPlan||current.Wanted.Length==0)return "current cave cell request is incomplete";
        if(!value.ExactPublishedColumns||current.Columns.Length is 0 or >64||
            current.Columns.Distinct().Count()!=current.Columns.Length||
            !mouthColumns.All(current.Columns.Contains))return "original mouth is not the exact current published cut";
        if(value.PendingPublication)return "current cave publication is still pending";
        if(!value.SeamComplete)return "current cave terrain seam is incomplete";
        if(current.Wanted.Distinct().Count()!=current.Wanted.Length||
            current.Cells.Select(cell=>cell.Key).Distinct().Count()!=current.Cells.Length||
            current.Cells.Any(cell=>!cell.Current))return "current cave cell identities are invalid";
        if(!current.Wanted.All(key=>current.Cells.Any(cell=>cell.Key==key&&cell.Wanted)))
            return "a requested cave cell has no current observation";
        foreach(var key in probeCells)
        {
            var matching=current.Cells.Where(cell=>cell.Key==key).ToArray();
            if(matching.Length!=1||!matching[0].Wanted||!Enabled(matching[0]))
                return "a supported endpoint cell lacks current collision";
        }
        return null;
    }

    internal static bool Enabled(CaveEndpointCell value)=>value.Current&&value.NodeId!=0&&value.MeshId!=0&&
        value.BodyId!=0&&value.ShapeNodeId!=0&&value.ShapeId!=0&&(value.CollisionLayer&1u)!=0&&!value.ShapeDisabled;

    internal static bool PhysicalOwnerMatches(CaveEndpointCell expected,CaveEndpointHit hit)=>
        Enabled(expected)&&hit.Key==expected.Key&&hit.NodeId==expected.NodeId&&hit.MeshId==expected.MeshId&&
        hit.BodyId==expected.BodyId&&hit.ShapeNodeId==expected.ShapeNodeId&&hit.ShapeId==expected.ShapeId&&
        hit.ExactCurrentCell&&hit.ExactShapeOwner&&hit.Visible&&hit.CollisionEnabled&&
        hit.CurrentCutPatch==expected.CutPatch;

    internal static bool SameIdentity(CaveEndpointIdentity left,CaveEndpointIdentity right)=>
        left.StreamId==right.StreamId&&left.Generation==right.Generation&&left.BundleId==right.BundleId&&
        left.Region==right.Region&&left.SurfaceSerial==right.SurfaceSerial&&left.CutId==right.CutId&&
        left.MaskId==right.MaskId&&left.Columns.SequenceEqual(right.Columns)&&left.Wanted.SequenceEqual(right.Wanted)&&
        left.Cells.SequenceEqual(right.Cells);

    internal TerrainSettlementState Observe(TerrainSettlementSnapshot ground,CaveEndpointObservation cave)
    {
        string? invalid=InvalidCaveReason(cave);
        if(invalid is not null||ground.CommittedCaveCutId!=cave.Identity.CutId)
        {
            Reset();Reason=invalid??"terrain and cave cut identities differ";return TerrainSettlementState.Waiting;
        }
        if(candidate is null||!SameIdentity(candidate,cave.Identity))
        {
            terrain=new(stoppedTick);physicalCave=null;candidate=cave.Identity;
        }
        var state=terrain.Observe(ground);Reason=terrain.Reason;
        if(state==TerrainSettlementState.Settled&&
            (physicalCave is null||!SameIdentity(physicalCave,cave.Identity)))
        {Reset();Reason="cave ownership changed after physics";return TerrainSettlementState.Waiting;}
        return state;
    }

    internal bool RecordPhysics(TerrainSettlementSnapshot ground,CaveEndpointObservation cave,
        int groundHits,int caveHits,int currentCutHits)
    {
        if(Observe(ground,cave)!=TerrainSettlementState.ReadyForPhysics||groundHits!=9||caveHits!=3||currentCutHits is <1 or >3)
            return false;
        if(!terrain.RecordPhysics(ground,9,groundHits,9,9))return false;
        physicalCave=cave.Identity;return true;
    }

    private void Reset(){terrain=new(stoppedTick);candidate=physicalCave=null;}
}

internal static class CaveEndpointSettlementOracleChecks
{
    internal static int Run(Action<bool,string> require)
    {
        int count=0;void Check(bool value,string message){count++;require(value,message);}
        var point=new Vector3(16,6,16);var region=Vector2I.Zero;var key=Vector3I.Zero;
        var layout=new TerrainRingLayout(32,3,4000);
        var plan=TerrainRingGround.Apply(layout.Select(new Vector2(point.X,point.Z)),Array.Empty<Rect2>());
        var owners=plan.Patches.Select((patch,index)=>new TerrainSettlementOwner(patch,(ulong)(100+index),
            (ulong)(1000+index),7,"geometry-"+index,true)).ToArray();
        var ground=new TerrainSettlementSnapshot(11,20,3,5,5,7,7,7,point,point,layout,plan,plan,true,
            false,0,owners.Length,owners.Length,false,true,77,owners);
        var cell=new CaveEndpointCell(key,true,true,true,1,2,3,4,5,1,false,
            Transform3D.Identity,Transform3D.Identity,Transform3D.Identity);
        var identity=new CaveEndpointIdentity(10,4,9,region,2,77,78,new[]{region},new[]{key},new[]{cell});
        var cave=new CaveEndpointObservation(identity,true,true,true,false,true);
        CaveEndpointSettlementOracle New()=>new(10,4,9,region,new[]{region},new[]{key,key,key});
        void Rejected(CaveEndpointObservation changed,string text)
        {
            var rejectedOracle=New();Check(rejectedOracle.Observe(ground,changed)==TerrainSettlementState.Waiting&&
                rejectedOracle.Reason.Contains(text,StringComparison.Ordinal),"Cave endpoint accepted invalid state: "+text);
        }
        Check(New().InvalidCaveReason(cave) is null,"Valid current cave witness was rejected.");
        var terrainOnly=ground with{CommittedCaveCutId=0};
        Check(TerrainStopSettlementOracle.InvalidReason(terrainOnly,10) is null,
            "The terrain-only control no longer represents the original no-cut proof scope.");
        Check(New().Observe(terrainOnly,cave with{Identity=identity with{CutId=0}})==TerrainSettlementState.Waiting,
            "A terrain-only endpoint with no actual cave cut satisfied the new cave proof.");
        Rejected(cave with{Identity=identity with{CutId=0}},"committed cave cut");
        Rejected(cave with{Identity=identity with{MaskId=0}},"committed cave cut");
        Rejected(cave with{FullCurrentBundle=false},"source scope");
        Rejected(cave with{Identity=identity with{Generation=5}},"source scope");
        Rejected(cave with{Identity=identity with{BundleId=10}},"source scope");
        Rejected(cave with{Identity=identity with{Region=Vector2I.Right}},"source scope");
        Rejected(cave with{CurrentPlan=false},"cell request");
        Rejected(cave with{ExactPublishedColumns=false},"original mouth");
        Rejected(cave with{Identity=identity with{Columns=new[]{Vector2I.Right}}},"original mouth");
        Rejected(cave with{PendingPublication=true},"publication");
        Rejected(cave with{SeamComplete=false},"seam");
        Rejected(cave with{Identity=identity with{Cells=new[]{cell with{Current=false}}}},"cell identities");
        Rejected(cave with{Identity=identity with{Cells=new[]{cell with{Wanted=false}}}},"requested cave cell");
        Rejected(cave with{Identity=identity with{Cells=new[]{cell with{ShapeId=0}}}},"current collision");
        var hit=new CaveEndpointHit(key,1,2,3,4,5,true,true,true,true,true);
        Check(CaveEndpointSettlementOracle.PhysicalOwnerMatches(cell,hit),"Exact current cut shape was rejected.");
        foreach(var changed in new[]{
            hit with{BodyId=33},hit with{NodeId=11},hit with{MeshId=22},hit with{ShapeId=55},
            hit with{ShapeNodeId=44},hit with{ExactCurrentCell=false},hit with{ExactShapeOwner=false},
            hit with{CurrentCutPatch=false},hit with{Visible=false},hit with{CollisionEnabled=false}})
            Check(!CaveEndpointSettlementOracle.PhysicalOwnerMatches(cell,changed),
                "A stale, unrelated, frontier, disabled or unbound cave collider certified the endpoint.");
        var oracle=New();
        Check(oracle.Observe(ground,cave)==TerrainSettlementState.Waiting,"One terrain tick certified the cave endpoint.");
        var second=ground with{Tick=12,PhysicsFrame=21};
        Check(oracle.Observe(second,cave)==TerrainSettlementState.ReadyForPhysics,"Two stable completed ticks were not recognized.");
        Check(!oracle.RecordPhysics(second,cave,9,3,3),"A same-frame physics query certified the endpoint.");
        var later=second with{PhysicsFrame=22};
        Check(!oracle.RecordPhysics(later,cave,9,3,0),"Three interior floors with no current cut hit certified the missing cut branch.");
        Check(!oracle.RecordPhysics(later,cave,8,3,3),"Incomplete terrain coverage certified the endpoint.");
        Check(!oracle.RecordPhysics(later,cave,9,2,2),"Incomplete cave floor coverage certified the endpoint.");
        Check(oracle.RecordPhysics(later,cave,9,3,3)&&
            oracle.Observe(later,cave)==TerrainSettlementState.Settled,"Later exact physical ownership did not certify the endpoint.");
        var replacement=cave with{Identity=identity with{Cells=new[]{cell with{ShapeId=56}}}};
        Check(oracle.Observe(later,replacement)==TerrainSettlementState.Waiting,
            "An in-place cell-shape replacement reused old physical evidence.");
        var changedCut=cave with{Identity=identity with{CutId=79}};
        Check(New().Observe(ground,changedCut)==TerrainSettlementState.Waiting,
            "Different terrain/cave committed cuts were accepted.");
        var fresh=New();fresh.Observe(ground,cave);
        Check(fresh.Observe(second,cave with{Identity=identity with{SurfaceSerial=3}})==TerrainSettlementState.Waiting,
            "A new publication serial reused the first stable tick.");
        return count;
    }
}
