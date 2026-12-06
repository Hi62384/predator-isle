using Godot;
using System;

namespace PredatorIsle.Caves;

public partial class PortalCaveMesher : CaveMesher
{
    public override void emit(Vector3 a, Vector3 b, Vector3 c)
    {
        // Ownership is an exact half-open footprint decision. At a distant
        // world origin, averaging in float can round an interior triangle's
        // centroid onto the next column and silently drop it. Preserve the
        // representable input coordinates through the ownership calculation;
        // only the subsequent scalar query needs a Godot float position.
        double x=((double)a.X+b.X+c.X)/3,z=((double)a.Z+b.Z+c.Z)/3;
        var center=new Vector3((float)x,(float)(((double)a.Y+b.Y+c.Y)/3),(float)z);
        var column = new Vector2I((int)Math.Floor(x / 64), (int)Math.Floor(z / 64));
        if (!Field!.HasSurfaceColumn(column) && center.Y >= Field.SurfaceHeight(new Vector2(center.X, center.Z)) - 4) return;
        base.emit(a, b, c);
    }
}
