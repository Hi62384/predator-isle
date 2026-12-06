using Godot;
using System;

namespace PredatorIsle.Player;

/// <summary>Collision-backed exploration using the same body dimensions as
/// cave admission and acceptance. The camera remains the streaming target.</summary>
public partial class CaveWalkingController : CharacterBody3D
{
    private CollisionShape3D? collider;
    private CapsuleShape3D? capsule;
    public bool Active {get;private set;}
    internal Vector3 EyePosition=>GlobalPosition+Vector3.Up*PlayerTraversalProfile.EyeHeight;
    public override void _Ready()
    {
        TopLevel=true;
        MotionMode=MotionModeEnum.Grounded;
        FloorMaxAngle=PlayerTraversalProfile.MaximumSlopeRadians;
        FloorSnapLength=PlayerTraversalProfile.FloorSnap;
        FloorStopOnSlope=true;FloorConstantSpeed=true;MaxSlides=6;
        SafeMargin=PlayerTraversalProfile.Skin;
        CollisionLayer=2;CollisionMask=1;
        capsule=PlayerTraversalProfile.CreateCapsule();
        collider=new CollisionShape3D{Name="WalkingCapsule",Shape=capsule,
            Position=Vector3.Up*(PlayerTraversalProfile.Height*.5f),Disabled=true};
        AddChild(collider);
    }

    internal bool TryActivate(Vector3 eye,out string reason)
    {
        reason="";if(collider is null||capsule is null||!IsInsideTree()){reason="Walking body is not ready";return false;}
        using var ray=PhysicsRayQueryParameters3D.Create(eye+Vector3.Up*.2f,eye-Vector3.Up*128,1);
        ray.Exclude=new Godot.Collections.Array<Rid>{GetRid()};
        using var ground=GetWorld3D().DirectSpaceState.IntersectRay(ray);
        if(ground.Count==0){reason="Move near loaded ground to start walking";return false;}
        var normal=ground["normal"].AsVector3();
        if(normal.Dot(Vector3.Up)<MathF.Cos(PlayerTraversalProfile.MaximumSlopeRadians))
        {reason="Move above a walkable floor to start walking";return false;}
        var foot=ground["position"].AsVector3()+Vector3.Up*PlayerTraversalProfile.Skin;
        using var query=new PhysicsShapeQueryParameters3D{Shape=capsule,CollisionMask=1,
            Transform=new Transform3D(Basis.Identity,foot+Vector3.Up*(PlayerTraversalProfile.Height*.5f)),
            Margin=PlayerTraversalProfile.Skin*.25f,Exclude=new Godot.Collections.Array<Rid>{GetRid()}};
        var blocked=GetWorld3D().DirectSpaceState.IntersectShape(query,1);
        if(blocked.Count>0){reason="There is not enough room to stand here";return false;}
        GlobalPosition=foot;Velocity=Vector3.Zero;collider.Disabled=false;Active=true;return true;
    }

    internal void Deactivate()
    {
        Active=false;Velocity=Vector3.Zero;if(collider is not null)collider.Disabled=true;
    }

    internal void Walk(double delta,Vector3 desired,bool sprint,bool jump=false)
    {
        if(!Active||!double.IsFinite(delta)||delta<=0)return;
        float dt=(float)Math.Min(delta,.1);
        desired.Y=0;if(desired.LengthSquared()>1)desired=desired.Normalized();
        float speed=sprint?PlayerTraversalProfile.SprintSpeed:PlayerTraversalProfile.WalkSpeed;
        var velocity=Velocity;velocity.X=desired.X*speed;velocity.Z=desired.Z*speed;
        velocity.Y=IsOnFloor()?(jump?6.2f:-.1f):Math.Max(-45,velocity.Y-PlayerTraversalProfile.Gravity*dt);
        if(IsOnFloor()&&!jump&&TryStep(new Vector3(velocity.X,0,velocity.Z)*dt))
            // A positive contact velocity suppresses floor snapping for this
            // single assisted step. Otherwise snap immediately pulls the body
            // back onto the old lower floor before its toe reaches the ledge.
            velocity.Y=.001f;
        Velocity=velocity;MoveAndSlide();
    }

    private bool TryStep(Vector3 motion)
    {
        if(motion.LengthSquared()<.000001f||!TestMove(GlobalTransform,motion))return false;
        float rise=PlayerTraversalProfile.MaximumStep;
        if(TestMove(GlobalTransform,Vector3.Up*rise))return false;
        var raised=GlobalTransform;raised.Origin+=Vector3.Up*rise;
        if(TestMove(raised,motion))return false;
        // The capsule toe contacts a vertical riser before its centre reaches
        // it. Probe the toe's landing, not the still-lower floor under centre.
        var ahead=GlobalPosition+motion+motion.Normalized()*(PlayerTraversalProfile.Radius+PlayerTraversalProfile.Skin);
        using var ray=PhysicsRayQueryParameters3D.Create(ahead+Vector3.Up*(rise+PlayerTraversalProfile.Skin),
            ahead-Vector3.Up*PlayerTraversalProfile.Skin,1);
        ray.Exclude=new Godot.Collections.Array<Rid>{GetRid()};
        using var hit=GetWorld3D().DirectSpaceState.IntersectRay(ray);
        if(hit.Count==0||hit["normal"].AsVector3().Dot(Vector3.Up)<MathF.Cos(PlayerTraversalProfile.MaximumSlopeRadians))return false;
        float elevation=hit["position"].AsVector3().Y-GlobalPosition.Y;
        if(elevation<=0||elevation>rise)return false;
        GlobalPosition+=Vector3.Up*(elevation+PlayerTraversalProfile.Skin);
        return true;
    }
}
