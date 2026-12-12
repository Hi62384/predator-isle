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
    private const int GlobalEmitterLimit=32,PerBlobLimit=4,DropLimit=12,Segments=5,MaxFilaments=3;
    private static int liveEmitters;
    internal readonly record struct Anchor(Vector3 Rest,bool Vapor,int Owner,Vector3 Normal,Vector4 Bind=default,Vector4 MotionAnchor=default)
    {
        internal Vector3 Position(BlobSurfaceCirculation solver)=>Bind.Z>=.7f?solver.MapSurfacePoint(Rest,Bind,MotionAnchor):solver.map_point(Rest);
        internal Vector3 Direction(BlobSurfaceCirculation solver)=>Bind.Z>=.7f?solver.MapSurfaceNormal(Rest,Normal,Bind,MotionAnchor):solver.map_normal(Rest,Normal);
    }
    private sealed record MistSource(Node3D Node,Action<bool> Emit,Anchor Anchor);
    private sealed class DripSource
    {
        internal Anchor[] Sites=Array.Empty<Anchor>();
        internal double Offset,Interval;
        internal double[] LastCycle=Array.Empty<double>();
        internal float Length;
    }
    private struct Drop {internal Vector3 Position,Velocity;internal float Life,Size;}
    private readonly BlobOrganism actor;
    private readonly List<Anchor> anchors;
    private readonly List<MistSource> mist=new();
    private readonly List<DripSource> drips=new();
    private readonly Drop[] drops=new Drop[DropLimit];
    private MultiMeshInstance3D? dropCloud,filamentCloud;
    private readonly Dictionary<int,Anchor[]> lipSites=new();
    private int detachedVisible;
    private double lastPhase=-1;
    internal int ActiveCount=>mist.Count+drips.Count;
    internal int VisibleDropCount=>detachedVisible;
    internal int VisibleFilamentSegments=>filamentCloud?.Multimesh?.VisibleInstanceCount??0;
    internal BlobLivingEffects(BlobOrganism owner,D data)
    {
        actor=owner;anchors=SelectAnchors(data);
        float scale=Math.Max(.1f,data["dna"].AsGodotDictionary()["size"].AsSingle());
        foreach(var anchor in anchors)if(!anchor.Vapor)lipSites[anchor.Owner]=FindLipSites(data,anchor,scale);
    }

    private static Anchor[] FindLipSites(D data,Anchor main,float scale)
    {
        var result=new List<Anchor>{main};
        foreach(var value in data["appendages"].AsGodotArray())
        {
            var entry=value.AsGodotDictionary();var feature=entry["feature"].AsGodotDictionary();
            if(feature["id"].AsInt32()!=main.Owner||!feature.TryGetValue("module_kind",out var kind)||!IsWetModule(kind.AsString()))continue;
            var mesh=entry["mesh"].AsGodotDictionary();var p=mesh["vertices"].AsVector3Array();var n=mesh["normals"].AsVector3Array();
            var uv=mesh["uvs"].AsVector2Array();var blend=mesh["uvs2"].AsVector2Array();
            var axis=Vector3.Up.Cross(main.Normal).Normalized();if(axis.LengthSquared()<.1f)axis=Vector3.Right;
            foreach(float side in new[]{-1f,1f})
            {
                int best=-1;float score=float.PositiveInfinity;
                var target=main.Rest+axis*side*scale*.095f+Vector3.Up*scale*.035f;
                for(int i=0;i<p.Length;i++)
                {
                    if((int)uv[i].X!=(kind.AsString()=="face"?12:8)||blend[i].Y>.55f||p[i].DistanceSquaredTo(main.Rest)>scale*scale*.14f||n[i].Dot(main.Normal)<-.5f)continue;
                    bool separated=true;foreach(var site in result)if(p[i].DistanceSquaredTo(site.Rest)<scale*scale*.002f){separated=false;break;}
                    if(!separated)continue;
                    float d=p[i].DistanceSquaredTo(target);
                    if(d<score){best=i;score=d;}
                }
                if(best>=0)result.Add(new Anchor(p[best],false,main.Owner,n[best]));
            }
            break;
        }
        return result.ToArray();
    }
    private static bool IsWetModule(string kind)=>kind is "face" or "cavity" or "nest";
    internal static List<Anchor> SelectAnchors(D data)
    {
        var candidates=new Dictionary<(int,bool),(Anchor Anchor,float Score)>();
        void Add(D mesh,bool face,bool module,bool chamber=false)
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
                if(chamber&&vapor&&normals[i].Y<.30f)
                {
                    var ooze=new Anchor(vertices[i],false,ids[i],normals[i]);var oozeKey=(ids[i],false);
                    float wetScore=score-.75f-vertices[i].Y*.26f;
                    if(!candidates.TryGetValue(oozeKey,out var old)||wetScore>old.Score)candidates[oozeKey]=(ooze,wetScore);
                }
            }
        }
        Anchor? cordTip=null;float tipScore=float.NegativeInfinity;
        if(data.ContainsKey("body"))
        {
            Add(data["body"].AsGodotDictionary(),false,false);
            foreach(var raw in data["appendages"].AsGodotArray())
            {
                var item=raw.AsGodotDictionary();var feature=item["feature"].AsGodotDictionary();
                if(feature.TryGetValue("module_kind",out var k))Add(item["mesh"].AsGodotDictionary(),k.AsString()=="face",true,k.AsString() is "nest" or "cavity");
                if(feature["feature_type"].AsString() is "slime_cord" or "network_fork" or "network_drape")
                {
                    var mesh=item["mesh"].AsGodotDictionary();var positions=mesh["vertices"].AsVector3Array();var normals=mesh["normals"].AsVector3Array();var binds=mesh["binds"].AsFloat32Array();var attached=mesh["anchors"].AsFloat32Array();var mechanics=mesh["mechanics"].AsFloat32Array();
                    for(int i=0;i<positions.Length;i++)
                    {
                        int at=i*4;if(mechanics[at+3]<.94f||binds[at+2]<.7f)continue;
                        float score=mechanics[at+3]+Math.Abs(normals[i].Y)*.12f+positions[i].Y*.035f;
                        if(score>tipScore){tipScore=score;cordTip=new Anchor(positions[i],false,feature["id"].AsInt32(),normals[i],new Vector4(binds[at],binds[at+1],binds[at+2],binds[at+3]),new Vector4(attached[at],attached[at+1],attached[at+2],attached[at+3]));}
                    }
                }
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
        if(cordTip is Anchor tip&&result.Count<PerBlobLimit)result.Add(tip);
        if(result.Count<PerBlobLimit&&mouths.Count>1)result.Add(mouths[1].Anchor);
        else if(result.Count<PerBlobLimit&&pores.Count>1)result.Add(pores[1].Anchor);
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
            emitter.Node.Position=emitter.Anchor.Position(actor.solver);
            emitter.Emit(active);emitter.Node.ProcessMode=active?Node.ProcessModeEnum.Inherit:Node.ProcessModeEnum.Disabled;
        }
        if(active&&dropCloud?.Multimesh is MultiMesh dropsMesh&&filamentCloud?.Multimesh is MultiMesh strandsMesh)
        {
            int tips=0,segments=0;
            foreach(var drip in drips)AnimateDrip(drip,phase,dropsMesh,strandsMesh,ref tips,ref segments);
            strandsMesh.VisibleInstanceCount=segments;AdvanceDrops((float)dt,dropsMesh,tips);
        }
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
        node.Name="BiologicalCavityMist";node.Position=anchor.Position(actor.solver);actor.body.AddChild(node);mist.Add(new MistSource(node,emit,anchor));
    }
    private void AddDrip(Anchor anchor)
    {
        if(dropCloud is null)
        {
            using var dropMesh=BlobEffectMeshes.Droplet();
            using var pool=new MultiMesh{TransformFormat=MultiMesh.TransformFormatEnum.Transform3D,Mesh=dropMesh,InstanceCount=DropLimit+PerBlobLimit*MaxFilaments,VisibleInstanceCount=0};
            dropCloud=new MultiMeshInstance3D{Name="BiologicalSaliva",Multimesh=pool,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off};actor.AddChild(dropCloud);
            using var material=new ShaderMaterial{Shader=GD.Load<Shader>("res://shaders/blob_liquid_drop.gdshader")};
            using var thread=new CylinderMesh{BottomRadius=.0065f,TopRadius=.0037f,Height=1,RadialSegments=7,Rings=1,Material=material};
            using var strands=new MultiMesh{TransformFormat=MultiMesh.TransformFormatEnum.Transform3D,Mesh=thread,InstanceCount=PerBlobLimit*MaxFilaments*Segments,VisibleInstanceCount=0};
            filamentCloud=new MultiMeshInstance3D{Name="BiologicalFilaments",Multimesh=strands,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off};actor.body.AddChild(filamentCloud);
        }
        var sites=lipSites.TryGetValue(anchor.Owner,out var points)?points:new[]{anchor};
        var state=new DripSource{Sites=sites,LastCycle=new double[sites.Length],Offset=anchor.Owner*.61803398875%1,Interval=1.9+anchor.Owner%5*.37,
            Length=.32f+(anchor.Owner%7)*.084f};
        Array.Fill(state.LastCycle,-1);drips.Add(state);
    }
    private void AnimateDrip(DripSource state,double phase,MultiMesh dropsMesh,MultiMesh strandsMesh,ref int tips,ref int segments)
    {
        for(int index=0;index<state.Sites.Length;index++)
        {
            var anchor=state.Sites[index];double clock=phase/(state.Interval*(1+index*.17))+state.Offset+index*.31,cycle=clock-Math.Floor(clock);
            var normal=anchor.Direction(actor.solver);
            var source=anchor.Position(actor.solver)+normal*.012f;
            float grow=(float)Math.Clamp(cycle/.79,0,1);grow=grow*grow*(3-2*grow);
            bool hanging=cycle<.81;
            float length=state.Length*(1-index*.17f);
            var down=actor.body.GlobalBasis.Inverse()*Vector3.Down;
            var end=source+down*length*(.16f+.84f*grow)+normal*(.025f+.045f*grow)+new Vector3(MathF.Sin((float)phase*1.8f+index*2.3f),0,MathF.Cos((float)phase*1.3f+index))*.027f*grow;
            Vector3 Point(float t)=>source.Lerp(end,t)+new Vector3(MathF.Sin(t*MathF.PI+(float)phase*1.2f+index),0,MathF.Cos(t*MathF.PI))*.018f*MathF.Sin(t*MathF.PI)*grow;
            if(state.LastCycle[index]>=0&&state.LastCycle[index]<.81&&cycle>=.81)
            {
                for(int i=0;i<drops.Length;i++)if(drops[i].Life<=0)
                {
                    drops[i]=new Drop{Position=actor.body.ToGlobal(end),Velocity=Vector3.Down*.20f,Life=2.1f,Size=.024f+(anchor.Owner%3)*.004f};break;
                }
            }
            state.LastCycle[index]=cycle;
            if(!hanging)continue;
            for(int i=0;i<Segments;i++)
            {
                var a=Point((float)i/Segments);var b=Point((float)(i+1)/Segments);var axis=b-a;
                float thickness=(1-.66f*grow)*(1-.40f*i/Segments)*(1-index*.16f);
                strandsMesh.SetInstanceTransform(segments++,new Transform3D(BlobEffectMeshes.VelocityBasis(axis,thickness,Math.Max(.001f,axis.Length())+.002f),(a+b)*.5f));
            }
            if(grow>.20f)
            {
                var tip=actor.ToLocal(actor.body.ToGlobal(end));
                dropsMesh.SetInstanceTransform(tips++,new Transform3D(BlobEffectMeshes.VelocityBasis(Vector3.Up,.017f+.010f*grow,.025f+.035f*grow),tip));
            }
        }
    }
    private void AdvanceDrops(float dt,MultiMesh mesh,int tips)
    {
        int visible=tips;
        for(int i=0;i<drops.Length;i++)
        {
            ref var drop=ref drops[i];if(drop.Life<=0)continue;
            drop.Life-=dt;drop.Velocity+=Vector3.Down*dt*7.5f;drop.Position+=drop.Velocity*dt;
            if(drop.Life<=0)continue;
            if(drop.Position.Y<actor.GlobalPosition.Y+.35f&&actor.ContactFeedback?.TryDripImpact(drop.Position)==true){drop.Life=0;continue;}
            float stretch=1+Math.Min(drop.Velocity.Length()*.28f,1.6f);
            mesh.SetInstanceTransform(visible++,new Transform3D(BlobEffectMeshes.VelocityBasis(-drop.Velocity,drop.Size/MathF.Sqrt(stretch),drop.Size*stretch),actor.ToLocal(drop.Position)));
        }
        detachedVisible=visible-tips;mesh.VisibleInstanceCount=visible;
    }
    internal void Release()
    {
        int count=ActiveCount;
        foreach(var emitter in mist)if(GodotObject.IsInstanceValid(emitter.Node)&&!emitter.Node.IsQueuedForDeletion())emitter.Node.QueueFree();
        if(filamentCloud is not null&&GodotObject.IsInstanceValid(filamentCloud)&&!filamentCloud.IsQueuedForDeletion())filamentCloud.QueueFree();
        filamentCloud=null;detachedVisible=0;
        if(dropCloud is not null&&GodotObject.IsInstanceValid(dropCloud)&&!dropCloud.IsQueuedForDeletion())dropCloud.QueueFree();
        liveEmitters=Math.Max(0,liveEmitters-count);mist.Clear();drips.Clear();dropCloud=null;Array.Clear(drops,0,drops.Length);lastPhase=-1;
    }
}
