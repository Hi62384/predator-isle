using Godot;
using System;
using System.Collections.Generic;
using PredatorIsle.Terrain;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Blobs;

/// <summary>Locomotion-driven, short-lived surface feedback. Eight nearby
/// organisms at most own the 12-drop/4-mark pools. Droplets use a local
/// ground/water plane and verify real terrain height at impact, rather than
/// requiring GPU particle collision objects for every streamed chunk.</summary>
internal sealed class BlobContactFeedback
{
    private const int DropLimit=12,MarkLimit=4,GlobalPoolLimit=8;
    private static int activePools;
    internal readonly record struct Contact(Vector3 Position,Vector3 Normal,bool Water,float Strength,bool Drag);
    private struct Drop
    {
        internal Vector3 Position,Velocity,Plane,Normal;
        internal float Life,Size;
        internal bool Water,Dust;
    }
    private sealed record Mark(MeshInstance3D Node,ShaderMaterial Material)
    {
        internal double Age,Duration;
        internal Vector3 Point;
        internal Basis Orientation;
        internal bool Water,Dragged;
        internal float Deposit,Width,Length;
    }
    private readonly BlobOrganism actor;
    private readonly Random random;
    private readonly Dictionary<int,int> cycles=new();
    private readonly Drop[] drops=new Drop[DropLimit];
    private readonly List<Mark> marks=new();
    private MultiMeshInstance3D? cloud;
    private double lastPhase=-1,nextContact,nextSeep=-1,previousSeepPhase=-1;
    private int seepIndex;
    private Vector3 lastPosition;
    private float traveled;
    private int nextMark;
    internal int ActiveDrops{get;private set;}

    internal BlobContactFeedback(BlobOrganism owner)
    {
        actor=owner;random=new Random(unchecked((int)owner.anatomy["dna"].AsGodotDictionary()["seed"].AsInt64()*397+11));
    }
    private bool Running=>actor.simulation_enabled&&!actor.rest_pose_enabled&&actor.playback_rate>0;
    internal Contact? Update(double delta,float distance)
    {
        if(DisplayServer.GetName()=="headless")return null;
        bool near=actor.Visible&&distance<(cloud is null?24:32);
        if(!near||!actor.effects_enabled||actor.rest_pose_enabled)Release();
        if(!near||!Running)
        {
            // Pausing and seeking cannot replay a backlog of footfalls.
            ResetSampler();return null;
        }
        if(cloud is not null)Advance(Math.Min(delta*actor.playback_rate,.05));
        var hit=Observe();
        if(hit is Contact contact&&actor.effects_enabled)EmitContact(contact);
        if(actor.effects_enabled)FeedSettledSlime();
        return hit;
    }
    internal bool EmitContact(Contact contact)
    {
        if(!actor.effects_enabled||!contact.Position.IsFinite()||!contact.Normal.IsFinite())return false;
        if(cloud is null&&activePools<GlobalPoolLimit)Allocate();
        if(cloud is null)return false;Burst(contact);return true;
    }
    internal bool TryDripImpact(Vector3 location)
    {
        var contact=Surface(location,.15f,false);
        if(location.Y>contact.Position.Y+.025f)return false;
        if(actor.effects_enabled){if(cloud is null&&activePools<GlobalPoolLimit)Allocate();if(cloud is not null)Burst(contact,true);}
        return true;
    }
    internal int ActiveMarks=>marks.FindAll(mark=>mark.Node.Visible).Count;
    internal static bool IsWaterContact(bool enabled,float water,float ground,float contactHeight)
        =>enabled&&float.IsFinite(water)&&float.IsFinite(ground)&&float.IsFinite(contactHeight)&&water>ground+.025f&&contactHeight<=water+.45f;
    private void ResetSampler()
    {
        lastPhase=-1;traveled=0;cycles.Clear();nextSeep=-1;previousSeepPhase=-1;
    }
    internal void Reset(){Release();ResetSampler();nextContact=0;seepIndex=0;}
    private void FeedSettledSlime()
    {
        double phase=actor.solver.phase;
        if(nextSeep<0||phase<previousSeepPhase){nextSeep=phase+1.4;previousSeepPhase=phase;return;}
        previousSeepPhase=phase;
        if(phase<nextSeep)return;
        nextSeep=phase+1.65;
        var dna=actor.anatomy["dna"].AsGodotDictionary();float wetness=dna["wetness"].AsSingle();
        if(wetness<.25f||Math.Abs(actor.solver.current_speed)>.28||actor.solver.contact_count<=0)return;
        // Gather only actual solved body contacts, not a speculative floor
        // circle under the organism's center. Cycle deterministically across
        // the support footprint as the resting skin exudes mucus.
        var supports=actor.solver.support_samples;int count=supports.Count;
        if(count==0)return;
        for(int i=0;i<count;i++)
        {
            var sample=supports[(seepIndex+i)%count];var point=actor.solver.map_point(sample["p"].AsVector3());
            if(!point.IsFinite()||Math.Abs(point.Y+actor.solver.height-actor.solver.ground_at(point.X,point.Z))>.065)continue;
            var world=actor.body.ToGlobal(point);var hit=Surface(world,.16f+wetness*.22f,false);
            if(hit.Water||Math.Abs(world.Y-hit.Position.Y)>.12f)continue;
            seepIndex=(seepIndex+i+1)%count;
            if(cloud is null&&activePools<GlobalPoolLimit)Allocate();
            if(cloud is not null)Burst(hit,false,true);
            return;
        }
    }
    private Contact? Observe()
    {
        double phase=actor.solver.phase;
        var position=actor.GlobalPosition;
        bool first=lastPhase<0||phase<lastPhase;
        if(first){cycles.Clear();nextContact=phase;traveled=0;lastPosition=position;}
        float distance=(position-lastPosition).Length();lastPosition=position;lastPhase=phase;
        traveled+=Math.Min(distance,1);
        Vector3? location=null;float strength=.4f;
        foreach(var value in actor.contacts.chains)
        {
            var chain=value.AsGodotDictionary();int id=chain["feature_id"].AsInt32(),current=chain["cycles"].AsInt32();
            bool newPlant=cycles.TryGetValue(id,out var old)&&current>old;
            cycles[id]=current;
            if(first||!newPlant||!chain["active"].AsBool()||chain["state"].AsString()!="stance")continue;
            var points=chain["points"].AsVector3Array();
            if(points.Length==0||points[^1].DistanceTo(chain["target"].AsVector3())>.065f)continue;
            location=points[^1];strength=(float)Math.Clamp(chain["radius"].AsDouble()*3,.25,1);
        }
        bool drag=location is null;
        if(location is null&&traveled>.45f&&actor.solver.contact_count>0&&actor.travel_enabled)
        {
            location=position;strength=(float)Math.Clamp(.32+Math.Abs(actor.solver.current_speed)*.18,.25,1);
        }
        if(!actor.travel_enabled||phase<nextContact||location is null)return null;
        traveled=0;nextContact=phase+.22;
        return Surface(location.Value,strength,drag);
    }
    private float Height(Vector3 p)
    {
        return GodotObject.IsInstanceValid(actor.terrain)?(float)actor.terrain!.Call("get_height_at",p).AsDouble():actor.GlobalPosition.Y;
    }
    private Contact Surface(Vector3 point,float strength,bool drag)
    {
        float ground=Height(point),water=ground;bool wet=false;
        // Use the same biome-dependent liquid height as the terrain sampler,
        // not a constant ocean plane over lakes, swamps or disabled water.
        if(actor.terrain is ChunkTerrain terrain&&GodotObject.IsInstanceValid(terrain)&&terrain._sampler is not null)
        {
            var settings=terrain._settings_snapshot??terrain.settings;
            if(GodotObject.IsInstanceValid(settings)&&settings.Get("water_enabled").AsBool())
            {
                water=(float)terrain._sampler.get_water_surface_height(point.X,point.Z);
                wet=IsWaterContact(true,water,ground,point.Y);
            }
        }
        point.Y=wet?water:ground;
        Vector3 normal=Vector3.Up;
        if(!wet)
        {
            const float e=.14f;
            normal=new Vector3(Height(point-Vector3.Right*e)-Height(point+Vector3.Right*e),e*2,
                Height(point-Vector3.Back*e)-Height(point+Vector3.Back*e)).Normalized();
            if(!normal.IsFinite()||normal.Y<.3f)normal=Vector3.Up;
        }
        return new Contact(point,normal,wet,strength,drag);
    }
    private void Allocate()
    {
        using var sphere=BlobEffectMeshes.Droplet();
        using var mesh=new MultiMesh{TransformFormat=MultiMesh.TransformFormatEnum.Transform3D,UseColors=true,Mesh=sphere,
            InstanceCount=DropLimit,VisibleInstanceCount=0};
        cloud=new MultiMeshInstance3D{Multimesh=mesh,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off,Name="BiologicalContactDrops"};
        actor.AddChild(cloud);activePools++;
        using var shader=GD.Load<Shader>("res://shaders/blob_contact_residue.gdshader");
        // A small shared grid gives the meniscus actual thickness. The fixed
        // four-mark pool is unchanged and no mesh is rebuilt while it ages.
        using var plane=new PlaneMesh{Size=Vector2.One,SubdivideWidth=7,SubdivideDepth=7};
        for(int i=0;i<MarkLimit;i++)
        {
            var mat=new ShaderMaterial{Shader=shader};
            var node=new MeshInstance3D{Mesh=plane,MaterialOverride=mat,Visible=false,ExtraCullMargin=.06f,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off};
            actor.AddChild(node);node.TopLevel=true;marks.Add(new Mark(node,mat));
        }
    }
    private float R(float a,float b)=>a+(float)random.NextDouble()*(b-a);
    private void Burst(Contact hit,bool drip=false,bool seep=false)
    {
        // Passive seepage and dry drips add mass without splashing like
        // water. The falling drops themselves are drawn by LivingEffects.
        int amount=seep?0:drip?(hit.Water?2:0):hit.Water?10:hit.Drag?5:8;
        for(int i=0;i<DropLimit&&amount>0;i++)
        {
            if(drops[i].Life>0)continue;
            float angle=R(0,MathF.Tau);var side=new Vector3(MathF.Cos(angle),0,MathF.Sin(angle));
            bool dust=false;
            drops[i]=new Drop{Position=hit.Position+hit.Normal*.065f,Plane=hit.Position,Normal=hit.Normal,
                Velocity=side*R(.35f,1.6f)*hit.Strength+hit.Normal*R(.55f,hit.Water?2.4f:1.25f),
                Life=dust?R(.35f,.7f):R(.6f,1.1f),Size=R(.016f,hit.Water?.046f:.042f),
                Water=hit.Water,Dust=dust};
            amount--;
        }
        if(marks.Count==0)return;
        // Repeated drips and footfalls feed the nearest compatible deposit.
        // Previously each hit replaced another isolated, quickly fading disk.
        Mark? pooled=null;float nearest=float.PositiveInfinity;
        if(!hit.Water)foreach(var candidate in marks)
        {
            if(!candidate.Node.Visible||candidate.Water||candidate.Orientation.Y.Dot(hit.Normal)<.90f)continue;
            var offset=hit.Position-candidate.Point;
            if(Math.Abs(offset.Dot(hit.Normal))>.075f)continue;
            float distance=offset.LengthSquared(),reach=Math.Max(.12f,candidate.Width*(drip||seep?.43f:.34f));
            if(distance<reach*reach&&distance<nearest){nearest=distance;pooled=candidate;}
        }
        // Recycle an unused mark first; separate water and slime when
        // the four-slot pool is full, then replace the oldest compatible mark.
        Mark SelectMark()
        {
            Mark? oldest=null;double oldestAge=-1;
            for(int i=0;i<marks.Count;i++)
            {
                var candidate=marks[(nextMark+i)%marks.Count];
                if(!candidate.Node.Visible){nextMark=(nextMark+i+1)%marks.Count;return candidate;}
                if(candidate.Water==hit.Water)
                {
                    double age=candidate.Age/Math.Max(candidate.Duration,.001);
                    if(age>oldestAge){oldestAge=age;oldest=candidate;}
                }
            }
            if(oldest is not null)return oldest;
            var fallback=marks[nextMark%marks.Count];nextMark=(nextMark+1)%marks.Count;return fallback;
        }
        var mark=pooled??SelectMark();
        float size=seep?.30f+hit.Strength*.28f:drip?.20f:.35f+hit.Strength*(hit.Water?.75f:.45f);
        bool merged=pooled is not null;
        mark.Deposit=hit.Water?0:Math.Clamp((merged?mark.Deposit:0)+(seep?.12f:drip?.24f:.42f+hit.Strength*.25f),0,1);
        mark.Width=Math.Min(1.15f,merged?Math.Max(mark.Width,size)*(1+.045f*mark.Deposit):size);
        mark.Length=Math.Min(1.80f,merged?Math.Max(mark.Length,size*(hit.Drag?1.55f:1))*(1+.035f*mark.Deposit):size*(hit.Drag?1.55f:1));
        mark.Dragged=hit.Drag||merged&&mark.Dragged;mark.Water=hit.Water;
        mark.Age=0;mark.Duration=hit.Water?1.35:12+mark.Deposit*14;
        if(!merged)mark.Point=hit.Position+hit.Normal*(hit.Water?.016f:.010f);
        // A merged mark keeps the tangent plane at its original anchor;
        // rotating it to a nearby footfall normal can cut through a slope.
        var normal=merged?mark.Orientation.Y:hit.Normal;
        var x=merged?mark.Orientation.X.Normalized():Vector3.Right-normal*normal.X;
        if(x.LengthSquared()<.1f)x=Vector3.Forward-normal*normal.Dot(Vector3.Forward);
        x=x.Normalized();var z=x.Cross(normal).Normalized();
        mark.Orientation=new Basis(x*mark.Width,normal,z*mark.Length);
        mark.Material.SetShaderParameter("water_ripple",hit.Water);
        if(!merged)mark.Material.SetShaderParameter("variation",R(0,100));
        mark.Material.SetShaderParameter("deposit",mark.Deposit);mark.Material.SetShaderParameter("smear",mark.Dragged?1f:0f);
        mark.Material.SetShaderParameter("footprint",new Vector2(mark.Width,mark.Length));
        mark.Material.SetShaderParameter("age",0f);mark.Node.GlobalTransform=new Transform3D(mark.Orientation,mark.Point);mark.Node.Visible=true;
    }
    private void Advance(double seconds)
    {
        if(cloud is null||!GodotObject.IsInstanceValid(cloud))return;
        float dt=(float)seconds;int active=0;
        // The MultiMesh resource is retained by its node; no mesh allocation
        // occurs while droplets move or marks fade.
        var mesh=cloud.Multimesh;
        if(mesh is null)return;
        for(int i=0;i<DropLimit;i++)
        {
            ref var drop=ref drops[i];if(drop.Life<=0)continue;
            drop.Life-=dt;drop.Velocity+=Vector3.Down*dt*(drop.Dust?1.4f:8.5f);
            drop.Position+=drop.Velocity*dt;
            if(drop.Life<=0)continue;
            if(drop.Velocity.Y<0&&(drop.Position-drop.Plane).Dot(drop.Normal)<=.015f)
            {
                // The predicted plane is cheap. Check actual terrain only on
                // impact; water uses the sampled local surface.
                float surface=drop.Water?drop.Plane.Y:Height(drop.Position);
                if(drop.Position.Y<=surface+.025f){drop.Life=0;continue;}
            }
            float size=drop.Size*(drop.Dust?Math.Clamp(drop.Life*2,.2f,1):1);
            float stretch=1.1f+Math.Min(drop.Velocity.Length()*.33f,1.4f);
            mesh.SetInstanceTransform(active,new Transform3D(BlobEffectMeshes.VelocityBasis(-drop.Velocity,size/MathF.Sqrt(stretch),size*stretch),actor.ToLocal(drop.Position)));
            mesh.SetInstanceColor(active,drop.Water?new Color(.74f,.78f,.83f):new Color(.45f,.40f,.46f));
            active++;
        }
        mesh.VisibleInstanceCount=active;ActiveDrops=active;
        foreach(var mark in marks)
        {
            if(!mark.Node.Visible)continue;mark.Age+=seconds;
            float age=(float)(mark.Age/mark.Duration);
            if(age>=1){mark.Node.Visible=false;continue;}
            mark.Material.SetShaderParameter("age",age);
        }
    }
    internal void Release()
    {
        if(cloud is null)return;
        if(GodotObject.IsInstanceValid(cloud)&&!cloud.IsQueuedForDeletion())cloud.QueueFree();
        cloud=null;activePools=Math.Max(0,activePools-1);ActiveDrops=0;Array.Clear(drops,0,drops.Length);
        foreach(var mark in marks)
        {
            if(GodotObject.IsInstanceValid(mark.Node)&&!mark.Node.IsQueuedForDeletion())mark.Node.QueueFree();
            mark.Material.Dispose();
        }
        marks.Clear();nextMark=0;
    }
}
