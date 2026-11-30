using Godot;

namespace PredatorIsle.Caves;

public partial class SurfaceStreamingPolicy : RefCounted
{
    // Published mouths use a longer release envelope than near admission.
    // A fast camera can cross LOD boundaries during asynchronous preparation.
    internal static bool RetainPublishedMouth(Vector3 mouth,Vector3 focus,Vector3 protectedPoint)
    {
        var center=new Vector2(mouth.X,mouth.Z);
        return (focus.IsFinite() && center.DistanceSquaredTo(new Vector2(focus.X,focus.Z))<=448f*448f) ||
            (protectedPoint.IsFinite() && center.DistanceSquaredTo(new Vector2(protectedPoint.X,protectedPoint.Z))<=128f*128f);
    }
    public bool can_defer(Vector3 point, double ground, bool enabled, bool required_entrance) =>
        enabled && point.IsFinite() && double.IsFinite(ground) && ground - point.Y > 96 && !required_entrance;
}
