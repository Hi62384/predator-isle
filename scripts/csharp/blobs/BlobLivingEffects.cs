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
    internal const int GlobalEmitterLimit=42,PerBlobLimit=10,DropLimit=24,Segments=5,MaxFilaments=3;
    private static int liveEmitters;
    internal readonly record struct Anchor(Vector3 Rest,bool Vapor,int Owner,Vector3 Normal,Vector4 Bind=default,Vector4 MotionAnchor=default,bool SurfaceDrip=false)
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
    private int detachedVisible,secretionBeads;
    private const double EffectStep=1.0/30;
    private double lastPhase=-1;
    internal int ActiveCount=>mist.Count+drips.Count;
    internal int VisibleDropCount=>detachedVisible;
    internal int VisibleSecretionBeads=>secretionBeads;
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
        if(main.SurfaceDrip)
        {
            // Wet sheets and broad drapes shed several small strings from
            // their actual exposed lip. Thin cords still have one source.
            foreach(var value in data["appendages"].AsGodotArray())
            {
                var part=value.AsGodotDictionary();var feature=part["feature"].AsGodotDictionary();
                if(feature["id"].AsInt32()!=main.Owner)continue;
                var mesh=part["mesh"].AsGodotDictionary();
                var p=mesh["vertices"].AsVector3Array();var n=mesh["normals"].AsVector3Array();
                var binds=mesh["binds"].AsFloat32Array();var attached=mesh["anchors"].AsFloat32Array();var mechanics=mesh["mechanics"].AsFloat32Array();
                bool bridge=feature.TryGetValue("persistent_tether",out var wetBridge)&&wetBridge.AsBool();
                for(int site=1;site<MaxFilaments;site++)
                {
                    int best=-1;float score=float.NegativeInfinity;
                    for(int i=0;i<p.Length;i++)
                    {
                        int at=i*4;float t=mechanics[at+3];
                        if(bridge?t<.15f||t>.85f:t<.76f)continue;
                        if(p[i].Y>main.Rest.Y+scale*.14f||p[i].DistanceSquaredTo(main.Rest)>scale*scale*.19f)continue;
                        float separation=float.PositiveInfinity;
                        foreach(var old in result)separation=Math.Min(separation,p[i].DistanceSquaredTo(old.Rest));
                        if(separation<scale*scale*.0025f)continue;
                        float rank=separation/(scale*scale)-n[i].Y*.12f-(p[i].Y-main.Rest.Y)/scale*.40f;
                        if(rank>score){score=rank;best=i;}
                    }
                    if(best<0)break;
                    int j=best*4;
                    result.Add(new Anchor(p[best],false,main.Owner,n[best],new Vector4(binds[j],binds[j+1],binds[j+2],binds[j+3]),new Vector4(attached[j],attached[j+1],attached[j+2],attached[j+3]),true));
                }
                break;
            }
            return result.ToArray();
        }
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
        var surfaceTips=new List<(Anchor Anchor,float Score)>();
        if(data.ContainsKey("body"))
        {
            Add(data["body"].AsGodotDictionary(),false,false);
            foreach(var raw in data["appendages"].AsGodotArray())
            {
                var item=raw.AsGodotDictionary();var feature=item["feature"].AsGodotDictionary();
                if(feature.TryGetValue("module_kind",out var k))Add(item["mesh"].AsGodotDictionary(),k.AsString()=="face",true,k.AsString() is "nest" or "cavity");
                if(feature["feature_type"].AsString() is "slime_cord" or "mucus_tether" or "network_fork" or "network_drape" or "surface_veil" or "network_web" or "network_sac" or "network_rootlet" or "network_tissue_knot")
                {
                    var mesh=item["mesh"].AsGodotDictionary();var positions=mesh["vertices"].AsVector3Array();var normals=mesh["normals"].AsVector3Array();var binds=mesh["binds"].AsFloat32Array();var attached=mesh["anchors"].AsFloat32Array();var mechanics=mesh["mechanics"].AsFloat32Array();
                    Anchor? tip=null;float best=float.NegativeInfinity;
                    bool veil=feature["feature_type"].AsString() is "surface_veil" or "network_web" or "network_sac" or "network_rootlet" or "network_tissue_knot"||
                        feature.TryGetValue("surface_liquid_fringe",out var fringe)&&fringe.AsBool();
                    bool tether=feature.TryGetValue("persistent_tether",out var persistent)&&persistent.AsBool();
                    for(int i=0;i<positions.Length;i++)
                    {
                        int at=i*4;
                        // Free strands drip from their tips; supported mucus
                        // bridges drip from their sagging middle. A fixed
                        // bridge still follows the continuous body map.
                        if(tether)
                        {
                            if(mechanics[at+3]<.18f||mechanics[at+3]>.82f)continue;
                        }
                        else if(mechanics[at+3]<.88f||!veil&&binds[at+2]<.7f)continue;
                        float score=(tether?1:mechanics[at+3])-normals[i].Y*.18f-positions[i].Y*.17f;
                        if(veil)score+=.24f;
                        if(score>best){best=score;tip=new Anchor(positions[i],false,feature["id"].AsInt32(),normals[i],new Vector4(binds[at],binds[at+1],binds[at+2],binds[at+3]),new Vector4(attached[at],attached[at+1],attached[at+2],attached[at+3]),true);}
                    }
                    if(tip is Anchor point)surfaceTips.Add((point,best));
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
        surfaceTips.Sort(Order);
        float scale=data.TryGetValue("dna",out var dnaValue)?Math.Max(.15f,dnaValue.AsGodotDictionary()["size"].AsSingle()):1;
        foreach(var candidate in surfaceTips)
        {
            if(result.Count>=PerBlobLimit-1)break;
            if(result.Exists(a=>a.Rest.DistanceSquaredTo(candidate.Anchor.Rest)<scale*scale*.0169f))continue;
            result.Add(candidate.Anchor);
        }
        if(result.Count<PerBlobLimit&&mouths.Count>1)result.Add(mouths[1].Anchor);
        else if(result.Count<PerBlobLimit&&pores.Count>1)result.Add(pores[1].Anchor);
        foreach(var candidate in surfaceTips)
        {
            if(result.Count>=PerBlobLimit)break;
            if(!result.Exists(a=>a.Rest.DistanceSquaredTo(candidate.Anchor.Rest)<scale*scale*.0169f))result.Add(candidate.Anchor);
        }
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
            if(anchor.Vapor){if(mist.Count>=1)continue;AddMist(anchor);}else AddDrip(anchor);
            liveEmitters++;
        }
        double phase=actor.solver.phase;
        // Native MultiMesh uploads and CPU attachment sampling need not run
        // at 144/240 Hz. Bound effects to a simulation cadence.
        if(active&&lastPhase>=0&&phase>=lastPhase&&phase-lastPhase<EffectStep)return;
        double dt=lastPhase<0||phase<lastPhase?0:Math.Clamp(phase-lastPhase,0,.05);
        lastPhase=phase;
        foreach(var emitter in mist)
        {
            emitter.Node.Position=emitter.Anchor.Position(actor.solver);
            emitter.Emit(active);emitter.Node.ProcessMode=active?Node.ProcessModeEnum.Inherit:Node.ProcessModeEnum.Disabled;
        }
        if(active&&dropCloud?.Multimesh is MultiMesh dropsMesh&&filamentCloud?.Multimesh is MultiMesh strandsMesh)
        {
            int tips=0,segments=0;secretionBeads=0;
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
            using var pool=new MultiMesh{TransformFormat=MultiMesh.TransformFormatEnum.Transform3D,Mesh=dropMesh,InstanceCount=DropLimit+PerBlobLimit*(MaxFilaments+1),VisibleInstanceCount=0};
            dropCloud=new MultiMeshInstance3D{Name="BiologicalSaliva",Multimesh=pool,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off};actor.AddChild(dropCloud);
            using var material=new ShaderMaterial{Shader=GD.Load<Shader>("res://shaders/blob_liquid_drop.gdshader")};
            using var thread=new CylinderMesh{BottomRadius=.0092f,TopRadius=.0051f,Height=1,RadialSegments=7,Rings=1,Material=material};
            using var strands=new MultiMesh{TransformFormat=MultiMesh.TransformFormatEnum.Transform3D,Mesh=thread,InstanceCount=PerBlobLimit*MaxFilaments*Segments,VisibleInstanceCount=0};
            filamentCloud=new MultiMeshInstance3D{Name="BiologicalFilaments",Multimesh=strands,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off};actor.body.AddChild(filamentCloud);
        }
        var sites=lipSites.TryGetValue(anchor.Owner,out var points)?points:new[]{anchor};
        var state=new DripSource{Sites=sites,LastCycle=new double[sites.Length],Offset=anchor.Owner*.61803398875%1,Interval=1.30+anchor.Owner%5*.31,
            Length=(.60f+(anchor.Owner%7)*.15f)*(anchor.SurfaceDrip?1.20f:1)*Math.Clamp(actor.anatomy["dna"].AsGodotDictionary()["size"].AsSingle(),.75f,1.8f)};
        Array.Fill(state.LastCycle,-1);drips.Add(state);
    }
    private void AnimateDrip(DripSource state,double phase,MultiMesh dropsMesh,MultiMesh strandsMesh,ref int tips,ref int segments)
    {
        for(int index=0;index<state.Sites.Length;index++)
        {
            var anchor=state.Sites[index];double clock=phase/(state.Interval*(1+index*.17))+state.Offset+index*.31,cycle=clock-Math.Floor(clock);
            var normal=anchor.Direction(actor.solver);
            if(!normal.IsFinite()||normal.LengthSquared()<.1f)normal=Vector3.Up;
            var source=anchor.Position(actor.solver)+normal*.012f;
            float grow=(float)Math.Clamp(cycle/.86,0,1);grow=grow*grow*(3-2*grow);
            bool hanging=cycle<.88;
            float length=state.Length*(1-index*.17f);
            var localSource=actor.ToLocal(actor.body.ToGlobal(source));
            float clearance=localSource.Y-(float)actor.solver.ground_at(localSource.X,localSource.Z)-.018f;
            length=Math.Min(length,Math.Max(.015f,clearance));
            if(clearance<.025f)hanging=false;
            var down=actor.body.GlobalBasis.Inverse()*Vector3.Down;
            var end=source+down*length*(.31f+.69f*grow)+normal*(.025f+.045f*grow)+new Vector3(MathF.Sin((float)phase*1.8f+index*2.3f),0,MathF.Cos((float)phase*1.3f+index))*.027f*grow;
            Vector3 Point(float t)=>source.Lerp(end,t)+new Vector3(MathF.Sin(t*MathF.PI+(float)phase*1.2f+index),0,MathF.Cos(t*MathF.PI))*.018f*MathF.Sin(t*MathF.PI)*grow;
            if(clearance>.025f&&state.LastCycle[index]>=0&&state.LastCycle[index]<.88&&(cycle>=.88||cycle<state.LastCycle[index]&&state.LastCycle[index]>.45))
            {
                for(int i=0;i<drops.Length;i++)if(drops[i].Life<=0)
                {
                    drops[i]=new Drop{Position=actor.body.ToGlobal(end),Velocity=Vector3.Down*.20f,Life=2.1f,Size=.033f+(anchor.Owner%3)*.006f};break;
                }
            }
            state.LastCycle[index]=cycle;
            // A pulsing bead collects at each primary secretion lip.
            // It uses the existing pooled mesh, not a new emitter.
            if(index==0&&hanging)
            {
                float pulse=.62f+.38f*MathF.Sin((float)cycle*MathF.PI);
                float bead=.024f+.019f*grow;
                var point=actor.ToLocal(actor.body.ToGlobal(source+normal*bead*.42f+down*bead*.38f));
                dropsMesh.SetInstanceTransform(tips++,new Transform3D(BlobEffectMeshes.VelocityBasis(Vector3.Up,bead*pulse,bead*(1.14f+.26f*grow)),point));
                secretionBeads++;
            }
            if(!hanging)continue;
            for(int i=0;i<Segments;i++)
            {
                var a=Point((float)i/Segments);var b=Point((float)(i+1)/Segments);var axis=b-a;
                float thickness=(1-.56f*grow)*(1-.52f*i/Segments)*(1-index*.18f);
                strandsMesh.SetInstanceTransform(segments++,new Transform3D(BlobEffectMeshes.VelocityBasis(axis,thickness,Math.Max(.001f,axis.Length())+.002f),(a+b)*.5f));
            }
            if(grow>.20f)
            {
                var tip=actor.ToLocal(actor.body.ToGlobal(end));
                dropsMesh.SetInstanceTransform(tips++,new Transform3D(BlobEffectMeshes.VelocityBasis(Vector3.Up,.025f+.014f*grow,.034f+.048f*grow),tip));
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
        filamentCloud=null;detachedVisible=0;secretionBeads=0;
        if(dropCloud is not null&&GodotObject.IsInstanceValid(dropCloud)&&!dropCloud.IsQueuedForDeletion())dropCloud.QueueFree();
        liveEmitters=Math.Max(0,liveEmitters-count);mist.Clear();drips.Clear();dropCloud=null;Array.Clear(drops,0,drops.Length);lastPhase=-1;
    }
}
