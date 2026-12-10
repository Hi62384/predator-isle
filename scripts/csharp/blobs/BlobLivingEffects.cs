using Godot;
using System;
using System.Collections.Generic;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Blobs;

/// <summary>Surface-anchored drool filaments, falling elongated drops and
/// soft cavity mist. A bounded, deterministic drip cycle works on every
/// renderer; only the atmospheric particles use native particle simulation.</summary>
internal sealed class BlobLivingEffects
{
    private const int GlobalEmitterLimit=24,PerBlobLimit=3,DropLimit=8,Segments=5;
    private static int liveEmitters;
    internal readonly record struct Anchor(Vector3 Rest,bool Vapor,int Owner,Vector3 Normal);
    private sealed record MistSource(Node3D Node,Action<bool> Emit,Anchor Anchor);
    private sealed class DripSource
    {
        internal Anchor Anchor;
        internal MeshInstance3D Tip=null!;
        internal readonly List<MeshInstance3D> Strands=new();
        internal double Offset,Interval,LastCycle=-1;
        internal float Length;
    }
    private struct Drop {internal Vector3 Position,Velocity;internal float Life,Size;}
    private readonly BlobOrganism actor;
    private readonly List<Anchor> anchors;
    private readonly List<MistSource> mist=new();
    private readonly List<DripSource> drips=new();
    private readonly Drop[] drops=new Drop[DropLimit];
    private MultiMeshInstance3D? dropCloud;
    private double lastPhase=-1;
    internal int ActiveCount=>mist.Count+drips.Count;
    internal int VisibleDropCount=>dropCloud?.Multimesh?.VisibleInstanceCount??0;
    internal BlobLivingEffects(BlobOrganism owner,D data){actor=owner;anchors=SelectAnchors(data);}

    internal static List<Anchor> SelectAnchors(D data)
    {
        var candidates=new Dictionary<(int,bool),(Anchor Anchor,float Score)>();
        void Add(D mesh,bool face,bool module)
        {
            var vertices=mesh["vertices"].AsVector3Array();var normals=mesh["normals"].AsVector3Array();
            var ids=mesh["feature_ids"].AsInt32Array();var uvs=mesh["uvs"].AsVector2Array();var blend=mesh["uvs2"].AsVector2Array();
            for(int i=0;i<vertices.Length;i++)
            {
                int tissue=(int)uvs[i].X;bool vapor=tissue==8;
                if(tissue!=12&&!vapor||vapor&&face)continue; // never emit haze from eye sockets
                float score=1-blend[i].Y;if(score<.32f)continue;
                score+=(module?.65f:0)+(vapor?vertices[i].Y*.04f:-vertices[i].Y*.18f)+Math.Abs(normals[i].Y)*.07f;
                var anchor=new Anchor(vertices[i],vapor,ids[i],normals[i]);var key=(ids[i],vapor);
                if(!candidates.TryGetValue(key,out var current)||score>current.Score)candidates[key]=(anchor,score);
            }
        }
        if(data.ContainsKey("body"))
        {
            Add(data["body"].AsGodotDictionary(),false,false);
            foreach(var raw in data["appendages"].AsGodotArray())
            {
                var item=raw.AsGodotDictionary();var feature=item["feature"].AsGodotDictionary();
                if(feature.TryGetValue("module_kind",out var k))Add(item["mesh"].AsGodotDictionary(),k.AsString()=="face",true);
            }
        }
        else Add(data,false,false);
        var mouths=new List<(Anchor Anchor,float Score)>();var pores=new List<(Anchor Anchor,float Score)>();
        foreach(var item in candidates.Values)(item.Anchor.Vapor?pores:mouths).Add(item);
        static int Order((Anchor Anchor,float Score) a,(Anchor Anchor,float Score) b)
        {int c=b.Score.CompareTo(a.Score);return c!=0?c:a.Anchor.Owner.CompareTo(b.Anchor.Owner);}
        mouths.Sort(Order);pores.Sort(Order);var result=new List<Anchor>();
        if(mouths.Count>0)result.Add(mouths[0].Anchor);
        if(pores.Count>0)result.Add(pores[0].Anchor);
        if(mouths.Count>1)result.Add(mouths[1].Anchor);
        else if(pores.Count>1)result.Add(pores[1].Anchor);
        return result;
    }
    internal void Update(float distance)
    {
        if(DisplayServer.GetName()=="headless")return;
        bool permitted=actor.effects_enabled&&actor.Visible&&!actor.rest_pose_enabled&&distance<(ActiveCount>0?32:24);
        if(!permitted){Release();return;}
        bool active=actor.simulation_enabled&&actor.playback_rate>0&&actor.solver.idle_enabled;
        if(active&&ActiveCount==0)foreach(var anchor in anchors)
        {
            if(ActiveCount>=PerBlobLimit||liveEmitters>=GlobalEmitterLimit)break;
            if(anchor.Vapor)AddMist(anchor);else AddDrip(anchor);
            liveEmitters++;
        }
        double phase=actor.solver.phase,dt=lastPhase<0||phase<lastPhase?0:Math.Clamp(phase-lastPhase,0,.05);
        lastPhase=phase;
        foreach(var emitter in mist)
        {
            emitter.Node.Position=actor.solver.map_point(emitter.Anchor.Rest);
            emitter.Emit(active);emitter.Node.ProcessMode=active?Node.ProcessModeEnum.Inherit:Node.ProcessModeEnum.Disabled;
        }
        if(active){foreach(var drip in drips)AnimateDrip(drip,phase);AdvanceDrops((float)dt);}
    }
    private void AddMist(Anchor anchor)
    {
        using var mesh=BlobEffectMeshes.Mist();var gravity=new Vector3(0,.07f,0);
        Node3D node;Action<bool> emit;
        if(RenderingServer.GetCurrentRenderingMethod()=="gl_compatibility")
        {
            var particles=new CpuParticles3D{Amount=11,Lifetime=2.8f,Randomness=.75f,FixedFps=24,LocalCoords=false,
                Direction=Vector3.Up,Spread=53,Gravity=gravity,InitialVelocityMin=.045f,InitialVelocityMax=.18f,
                ScaleAmountMin=.65f,ScaleAmountMax=1.5f,Mesh=mesh,Emitting=false,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off};
            node=particles;emit=on=>particles.Emitting=on;
        }
        else
        {
            using var process=new ParticleProcessMaterial{Direction=Vector3.Up,Spread=53,Gravity=gravity,InitialVelocityMin=.045f,InitialVelocityMax=.18f,ScaleMin=.65f,ScaleMax=1.5f};
            var particles=new GpuParticles3D{Amount=11,Lifetime=2.8f,Randomness=.75f,FixedFps=24,LocalCoords=false,ProcessMaterial=process,
                DrawPass1=mesh,Emitting=false,VisibilityAabb=new Aabb(new Vector3(-2,-1,-2),new Vector3(4,5,4)),CastShadow=GeometryInstance3D.ShadowCastingSetting.Off};
            node=particles;emit=on=>particles.Emitting=on;
        }
        node.Name="BiologicalCavityMist";node.Position=actor.solver.map_point(anchor.Rest);actor.body.AddChild(node);mist.Add(new MistSource(node,emit,anchor));
    }
    private void AddDrip(Anchor anchor)
    {
        using var dropMesh=BlobEffectMeshes.Droplet();
        if(dropCloud is null)
        {
            using var pool=new MultiMesh{TransformFormat=MultiMesh.TransformFormatEnum.Transform3D,Mesh=dropMesh,InstanceCount=DropLimit,VisibleInstanceCount=0};
            dropCloud=new MultiMeshInstance3D{Name="DetachedSalivaDrops",Multimesh=pool,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off};actor.AddChild(dropCloud);
        }
        var state=new DripSource{Anchor=anchor,Offset=anchor.Owner*.61803398875%1,Interval=2.4+anchor.Owner%5*.37,
            Length=.19f+(anchor.Owner%7)*.047f};
        using var material=new ShaderMaterial{Shader=GD.Load<Shader>("res://shaders/blob_liquid_drop.gdshader")};
        using var thread=new CylinderMesh{TopRadius=.0065f,BottomRadius=.0035f,Height=1,RadialSegments=7,Rings=1,Material=material};
        for(int i=0;i<Segments;i++)
        {
            var piece=new MeshInstance3D{Mesh=thread,Visible=false,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off};actor.body.AddChild(piece);state.Strands.Add(piece);
        }
        state.Tip=new MeshInstance3D{Mesh=dropMesh,Visible=false,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off};actor.body.AddChild(state.Tip);drips.Add(state);
    }
    private void AnimateDrip(DripSource state,double phase)
    {
        double clock=phase/state.Interval+state.Offset,cycle=clock-Math.Floor(clock);
        var source=actor.solver.map_point(state.Anchor.Rest);
        float grow=(float)Math.Clamp(cycle/.77,0,1);grow=grow*grow*(3-2*grow);
        bool hanging=cycle<.79;
        var end=source+Vector3.Down*state.Length*(.17f+.83f*grow)+new Vector3(MathF.Sin((float)phase*2.2f+(float)state.Offset*5),0,MathF.Cos((float)phase*1.6f))*.042f*grow;
        Vector3 Point(float t)=>source.Lerp(end,t)+new Vector3(MathF.Sin(t*MathF.PI+(float)phase*1.2f),0,MathF.Cos(t*MathF.PI))*.023f*MathF.Sin(t*MathF.PI)*grow;
        if(state.LastCycle>=0&&state.LastCycle<.79&&cycle>=.79)
        {
            for(int i=0;i<drops.Length;i++)if(drops[i].Life<=0)
            {
                drops[i]=new Drop{Position=actor.body.ToGlobal(end),Velocity=Vector3.Down*.20f,Life=2.1f,Size=.024f+(state.Anchor.Owner%3)*.004f};break;
            }
        }
        state.LastCycle=cycle;
        for(int i=0;i<state.Strands.Count;i++)
        {
            var part=state.Strands[i];part.Visible=hanging;if(!hanging)continue;
            var a=Point((float)i/Segments);var b=Point((float)(i+1)/Segments);var axis=b-a;
            float thickness=(1-.58f*grow)*(1-.40f*i/Segments);
            part.Transform=new Transform3D(BlobEffectMeshes.VelocityBasis(axis,thickness,Math.Max(.001f,axis.Length())),(a+b)*.5f);
        }
        state.Tip.Visible=hanging&&grow>.26f;
        state.Tip.Transform=new Transform3D(BlobEffectMeshes.VelocityBasis(Vector3.Up,.021f+.010f*grow,.022f+.025f*grow),end);
    }
    private void AdvanceDrops(float dt)
    {
        if(dropCloud?.Multimesh is not MultiMesh mesh)return;
        int visible=0;
        for(int i=0;i<drops.Length;i++)
        {
            ref var drop=ref drops[i];if(drop.Life<=0)continue;
            drop.Life-=dt;drop.Velocity+=Vector3.Down*dt*7.5f;drop.Position+=drop.Velocity*dt;
            if(drop.Life<=0)continue;
            if(drop.Position.Y<actor.GlobalPosition.Y+.35f&&actor.ContactFeedback?.TryDripImpact(drop.Position)==true){drop.Life=0;continue;}
            float stretch=1+Math.Min(drop.Velocity.Length()*.28f,1.6f);
            mesh.SetInstanceTransform(visible++,new Transform3D(BlobEffectMeshes.VelocityBasis(-drop.Velocity,drop.Size/MathF.Sqrt(stretch),drop.Size*stretch),actor.ToLocal(drop.Position)));
        }
        mesh.VisibleInstanceCount=visible;
    }
    internal void Release()
    {
        int count=ActiveCount;
        foreach(var emitter in mist)if(GodotObject.IsInstanceValid(emitter.Node)&&!emitter.Node.IsQueuedForDeletion())emitter.Node.QueueFree();
        foreach(var drip in drips)
        {
            foreach(var strand in drip.Strands)if(GodotObject.IsInstanceValid(strand)&&!strand.IsQueuedForDeletion())strand.QueueFree();
            if(GodotObject.IsInstanceValid(drip.Tip)&&!drip.Tip.IsQueuedForDeletion())drip.Tip.QueueFree();
        }
        if(dropCloud is not null&&GodotObject.IsInstanceValid(dropCloud)&&!dropCloud.IsQueuedForDeletion())dropCloud.QueueFree();
        liveEmitters=Math.Max(0,liveEmitters-count);mist.Clear();drips.Clear();dropCloud=null;Array.Clear(drops,0,drops.Length);lastPhase=-1;
    }
}
