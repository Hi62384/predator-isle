using Godot;
using System;

namespace PredatorIsle.Player;

/// <summary>A real, upright physics capsule. Its origin is at the player's feet.</summary>
public partial class GroundPlayer : CharacterBody3D
{
    public const float EyeHeight = 1.65f;
    public const float Height = 1.8f;
    public const float Radius = .32f;
    public const float WalkSpeed = 4.5f;
    public const float RunSpeed = 7.5f;
    public const float JumpSpeed = 5.2f;
    public const float Gravity = 12f;
    // CollisionShape3D owns the native resource. Retain only its non-owning
    // RID for synchronous physics queries, not a managed RefCounted wrapper
    // whose finalizer could run after the Jolt server has shut down.
    private Rid capsuleRid;
    private bool relocated = true;

    public override void _Ready()
    {
        UpDirection = Vector3.Up;
        FloorMaxAngle = Mathf.DegToRad(50f);
        FloorSnapLength = .35f;
        FloorStopOnSlope = true;
        SafeMargin = .015f;
        using var capsule = new CapsuleShape3D { Height = Height, Radius = Radius };
        capsuleRid = capsule.GetRid();
        AddChild(new CollisionShape3D { Shape = capsule, Position = Vector3.Up * (Height / 2) });
        SetActive(false);
    }

    internal Vector3 Eye => GlobalPosition + Vector3.Up * EyeHeight;

    internal void SetActive(bool active)
    {
        // Terrain, structures, cave walls and streaming frontiers use layer 1.
        // The player is on layer 2 so terrain-only probes never hit the capsule.
        CollisionLayer = active ? 2u : 0u;
        CollisionMask = active ? 1u : 0u;
        Velocity = Vector3.Zero;
        relocated = true;
    }

    internal void PlaceEye(Vector3 eye)
    {
        GlobalPosition = eye - Vector3.Up * EyeHeight;
        Velocity = Vector3.Zero;
        relocated = true;
    }

    internal bool ClearAtEye(Vector3 eye)
    {
        using var query = new PhysicsShapeQueryParameters3D
        {
            ShapeRid = capsuleRid,
            Transform = new Transform3D(Godot.Basis.Identity, eye + Vector3.Up * (Height / 2 - EyeHeight)),
            CollisionMask = 1,
            CollideWithAreas = false,
            Margin = .005f
        };
        return GetWorld3D().DirectSpaceState.IntersectShape(query, 1).Count == 0;
    }

    // Use actual published collision, never the procedural heightfield as a
    // fake floor: the latter would seal off cave entrances and overhangs.
    internal bool TryPlaceOnGround(Vector3 approximateEye)
    {
        using var ray = PhysicsRayQueryParameters3D.Create(
            approximateEye + Vector3.Up * 12, approximateEye - Vector3.Up * 20, 1);
        var hit = GetWorld3D().DirectSpaceState.IntersectRay(ray);
        if (hit.Count == 0 || hit["normal"].AsVector3().Y < Mathf.Cos(FloorMaxAngle)) return false;
        var eye = hit["position"].AsVector3() + Vector3.Up * (EyeHeight + .08f);
        if (!ClearAtEye(eye)) return false;
        PlaceEye(eye);
        return true;
    }

    internal static Vector3 HorizontalDirection(Basis view, Vector2 axes)
    {
        var forward = -view.Z;
        forward.Y = 0;
        forward = forward.Normalized();
        var right = forward.Cross(Vector3.Up);
        return (right * axes.X - forward * axes.Y).LimitLength();
    }

    internal void Step(Vector3 direction, bool running, bool jump, double delta)
    {
        bool grounded = !relocated && IsOnFloor();
        relocated = false;
        var velocity = Velocity;
        var target = direction * (running ? RunSpeed : WalkSpeed);
        float acceleration = (grounded ? 40f : 18f) * (float)delta;
        velocity.X = Mathf.MoveToward(velocity.X, target.X, acceleration);
        velocity.Z = Mathf.MoveToward(velocity.Z, target.Z, acceleration);
        if (grounded && jump) velocity.Y = JumpSpeed;
        else if (grounded) velocity.Y = 0;
        else velocity.Y = Math.Max(velocity.Y - Gravity * (float)delta, -65f);
        Velocity = velocity;
        MoveAndSlide();
    }
}
