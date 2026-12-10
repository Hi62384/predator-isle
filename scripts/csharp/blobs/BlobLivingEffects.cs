using Godot;
using System;
using System.Collections.Generic;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Blobs;

/// <summary>Bounded biological VFX, anchored to vertices of the actual final
/// organism. Native GPU particles on Forward+/Mobile, small CPU fallback on
/// Compatibility. Physics, cached geometry and replay remain unaffected.</summary>
internal sealed class BlobLivingEffects
{
    private const int GlobalEmitterLimit=24, PerBlobLimit=3;
    private static int liveEmitters;
    internal readonly record struct Anchor(Vector3 Rest,bool Vapor,int Owner);
    private sealed record Emitter(Node3D Node,Action<bool> Emit,Anchor Anchor);
    private readonly BlobOrganism actor;
    private readonly List<Anchor> anchors;
    private readonly List<Emitter> emitters=new();
    private readonly List<MeshInstance3D> slime=new();
    private readonly Vector3 slimeA,slimeB;
    private readonly bool hasSlime;
    internal int ActiveCount=>emitters.Count;

    internal BlobLivingEffects(BlobOrganism owner,D body)
    {
        actor=owner;anchors=SelectAnchors(body);
        if(anchors.Count==0)return;
        var first=anchors.FindIndex(a=>!a.Vapor);
        if(first<0)return;
        slimeA=anchors[first].Rest;
        var vertices=body["vertices"].AsVector3Array();var ids=body["feature_ids"].AsInt32Array();
        float best=float.PositiveInfinity;
        for(int i=0;i<vertices.Length;i++)
        {
            if(ids[i]!=anchors[first].Owner)continue;
            var delta=vertices[i]-slimeA;
            float length=delta.Length();
            if(length<.09f||length>.65f||delta.Y>-.055f)continue;
            float score=Math.Abs(length-.25f)+Math.Abs(delta.X)*.35f+Math.Abs(delta.Z)*.35f;
            if(score<best){best=score;slimeB=vertices[i];}
        }
        hasSlime=float.IsFinite(best);
    }

    internal static List<Anchor> SelectAnchors(D body)
    {
        var vertices=body["vertices"].AsVector3Array();
        var ids=body["feature_ids"].AsInt32Array();
        var uvs=body["uvs"].AsVector2Array();var blend=body["uvs2"].AsVector2Array();
        var candidates=new Dictionary<int,(Anchor Anchor,float Score)>();
        for(int i=0;i<vertices.Length;i++)
        {
            int tissue=(int)uvs[i].X;bool vapor=tissue==8;
            if(tissue!=12&&!vapor)continue;
            float score=1-blend[i].Y;
            if(score<.32f)continue;
            score+=vapor?vertices[i].Y*.04f:-vertices[i].Y*.04f;
            var anchor=new Anchor(vertices[i],vapor,ids[i]);
            if(!candidates.TryGetValue(ids[i],out var current)||score>current.Score)candidates[ids[i]]=(anchor,score);
        }
        var mouths=new List<(Anchor Anchor,float Score)>();var pores=new List<(Anchor Anchor,float Score)>();
        foreach(var candidate in candidates.Values)(candidate.Anchor.Vapor?pores:mouths).Add(candidate);
        static int Order((Anchor Anchor,float Score) a,(Anchor Anchor,float Score) b)
        {int c=b.Score.CompareTo(a.Score);return c!=0?c:a.Anchor.Owner.CompareTo(b.Anchor.Owner);}
        mouths.Sort(Order);pores.Sort(Order);
        var result=new List<Anchor>();
        if(mouths.Count>0)result.Add(mouths[0].Anchor);
        if(pores.Count>0)result.Add(pores[0].Anchor);
        if(mouths.Count>1)result.Add(mouths[1].Anchor);
        else if(pores.Count>1)result.Add(pores[1].Anchor);
        return result;
    }
    internal void Update(float distance)
    {
        if(DisplayServer.GetName()=="headless")return;
        bool permitted=actor.effects_enabled&&actor.Visible&&!actor.rest_pose_enabled&&distance<(emitters.Count>0?32:24);
        if(!permitted){Release();return;}
        bool active=actor.simulation_enabled&&actor.playback_rate>0&&actor.solver.idle_enabled;
        if(active&&emitters.Count==0)
        {
            foreach(var anchor in anchors)
            {
                if(emitters.Count>=PerBlobLimit||liveEmitters>=GlobalEmitterLimit)break;
                AddEmitter(anchor);
            }
            if(hasSlime&&emitters.Count>0)CreateSlime();
        }
        foreach(var emitter in emitters)
        {
            emitter.Node.Position=actor.solver.map_point(emitter.Anchor.Rest);
            emitter.Emit(active);emitter.Node.ProcessMode=active?Node.ProcessModeEnum.Inherit:Node.ProcessModeEnum.Disabled;
        }
        UpdateSlime(active);
    }
    private void AddEmitter(Anchor anchor)
    {
        bool vapor=anchor.Vapor;
        using var material=new StandardMaterial3D{AlbedoColor=vapor?new Color(.29f,.23f,.34f):new Color(.15f,.075f,.19f),Roughness=vapor?.75f:.19f};
        float radius=vapor?.018f:.028f;
        using var mesh=new SphereMesh{Radius=radius,Height=radius*2,RadialSegments=6,Rings=3,Material=material};
        var gravity=vapor?new Vector3(0,.13f,0):new Vector3(0,-5.5f,0);
        var direction=vapor?Vector3.Up:Vector3.Down;
        Node3D node;Action<bool> emit;
        if(RenderingServer.GetCurrentRenderingMethod()=="gl_compatibility")
        {
            var particles=new CpuParticles3D{Amount=vapor?9:14,Lifetime=vapor?2.2f:1.4f,Randomness=.75f,FixedFps=30,LocalCoords=false,
                Direction=direction,Spread=vapor?45:28,Gravity=gravity,InitialVelocityMin=.10f,InitialVelocityMax=vapor?.45f:.8f,
                Mesh=mesh,Emitting=false,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off};
            node=particles;emit=on=>particles.Emitting=on;
        }
        else
        {
            using var process=new ParticleProcessMaterial{Direction=direction,Spread=vapor?45:28,Gravity=gravity,
                InitialVelocityMin=.10f,InitialVelocityMax=vapor?.45f:.8f};
            var particles=new GpuParticles3D{Amount=vapor?9:14,Lifetime=vapor?2.2f:1.4f,Randomness=.75f,FixedFps=30,LocalCoords=false,
                ProcessMaterial=process,DrawPass1=mesh,Emitting=false,VisibilityAabb=new Aabb(new Vector3(-4,-5,-4),new Vector3(8,9,8)),
                CastShadow=GeometryInstance3D.ShadowCastingSetting.Off};
            node=particles;emit=on=>particles.Emitting=on;
        }
        node.Name=vapor?"PoreMotes":"SalivaDrops";node.Position=actor.solver.map_point(anchor.Rest);
        actor.body.AddChild(node);emitters.Add(new Emitter(node,emit,anchor));liveEmitters++;
    }
    private void CreateSlime()
    {
        if(slime.Count>0)return;
        using var material=new StandardMaterial3D{AlbedoColor=new Color(.13f,.075f,.16f),Roughness=.16f};
        using var mesh=new CylinderMesh{TopRadius=.009f,BottomRadius=.012f,Height=1,RadialSegments=6,Rings=1,Material=material};
        for(int i=0;i<3;i++)
        {
            var piece=new MeshInstance3D{Mesh=mesh,Visible=false,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off};
            actor.body.AddChild(piece);slime.Add(piece);
        }
    }
    private void UpdateSlime(bool active)
    {
        if(slime.Count==0)return;
        var a=actor.solver.map_point(slimeA);var b=actor.solver.map_point(slimeB);
        float length=a.DistanceTo(b),restLength=slimeA.DistanceTo(slimeB);
        double cycle=actor.solver.phase%4.6;
        bool show=active&&cycle<3.7&&length<restLength*1.7f&&length>.04f;
        Vector3 Point(float t)=>a.Lerp(b,t)+Vector3.Down*(MathF.Sin(MathF.PI*t)*(.035f+length*.13f));
        for(int i=0;i<slime.Count;i++)
        {
            var piece=slime[i];piece.Visible=show;if(!show)continue;
            var from=Point((float)i/slime.Count);var to=Point((float)(i+1)/slime.Count);var axis=to-from;
            if(axis.LengthSquared()<1e-6f){piece.Visible=false;continue;}
            var y=axis.Normalized();var x=y.Cross(Vector3.Right).Normalized();if(x.LengthSquared()<.1f)x=y.Cross(Vector3.Forward).Normalized();
            var z=x.Cross(y).Normalized();
            float thickness=Math.Clamp(restLength/length,.55f,1.3f);
            piece.Transform=new Transform3D(new Basis(x*thickness,y*axis.Length(),z*thickness),(from+to)*.5f);
        }
    }
    internal void Release()
    {
        foreach(var emitter in emitters)
        {
            if(GodotObject.IsInstanceValid(emitter.Node)&&!emitter.Node.IsQueuedForDeletion())emitter.Node.QueueFree();
        }
        liveEmitters=Math.Max(0,liveEmitters-emitters.Count);emitters.Clear();
        foreach(var part in slime)if(GodotObject.IsInstanceValid(part)&&!part.IsQueuedForDeletion())part.QueueFree();
        slime.Clear();
    }
}
