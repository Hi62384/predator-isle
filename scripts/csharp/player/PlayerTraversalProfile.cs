using Godot;

namespace PredatorIsle.Player;

/// <summary>Single source of truth for the walking body, generated passage
/// admission and collision-based acceptance. Dimensions are metres.</summary>
internal static class PlayerTraversalProfile
{
    internal const float Height=1.8f;
    internal const float Radius=.35f;
    internal const float EyeHeight=1.65f;
    internal const float Skin=.035f;
    internal const float FloorSnap=.32f;
    internal const float MaximumStep=.25f;
    // Generator stays well below the real body's step capability; final
    // collision probes still test both directions and cumulative floor grade.
    internal const float GeneratedStep=.08f;
    internal const float MaximumSlopeRadians=Mathf.Pi/5;
    internal const float WalkSpeed=5;
    internal const float SprintSpeed=8;
    internal const float Gravity=22;
    internal static CapsuleShape3D CreateCapsule()=>new(){Radius=Radius,Height=Height};
}
