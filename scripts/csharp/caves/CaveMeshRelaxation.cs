using Godot;
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace PredatorIsle.Caves;

internal sealed class CaveMeshRelaxation
{
    private struct Corner
    {
        public Vector3 Point, Adjusted, Normal, Offset;
        public float Area, MinimumAltitude;
        public bool Fixed;
    }

    private readonly record struct Face(int A, int B, int C, Vector3 Cross);
    private readonly Dictionary<Vector3, int> _byPosition = new();
    private readonly List<Corner> _corners = new();
    private readonly List<Face> _faces = new();
    private readonly Dictionary<(int, int, int), int> _flatFaces = new();
    private readonly HashSet<int> _discardedFaces = new();

    public void Clear()
    {
        _byPosition.Clear();
        _corners.Clear();
        _faces.Clear();
        _flatFaces.Clear();
        _discardedFaces.Clear();
    }

    private int Index(Vector3 point)
    {
        ref int index = ref CollectionsMarshal.GetValueRefOrAddDefault(_byPosition, point, out bool exists);
        if (!exists)
        {
            index = _corners.Count;
            _corners.Add(new Corner { Point = point, Adjusted = point, MinimumAltitude = float.PositiveInfinity });
        }
        return index;
    }

    public void Add(Vector3 a, Vector3 b, Vector3 c, Vector3 cross)
    {
        int first = Index(a), second = Index(b), third = Index(c);
        // Zeros on a lattice face can emit the same triangle from both sides.
        // Opposite winding here encloses no rock, so discard both copies.
        if ((a.X == b.X && b.X == c.X && a.X % 2 == 0) ||
            (a.Y == b.Y && b.Y == c.Y && a.Y % 2 == 0) ||
            (a.Z == b.Z && b.Z == c.Z && a.Z % 2 == 0))
        {
            int low = Math.Min(first, Math.Min(second, third));
            int high = Math.Max(first, Math.Max(second, third));
            var key = (low, first + second + third - low - high, high);
            if (!_flatFaces.TryAdd(key, _faces.Count))
            {
                int prior = _flatFaces[key];
                if (_faces[prior].Cross.Dot(cross) < 0) _discardedFaces.Add(prior);
                return;
            }
        }
        _faces.Add(new Face(first, second, third, cross));
    }

    public void Write(ICaveField field, Vector3 origin, bool portal, bool preciseShore,
        List<Vector3> vertices, List<Vector3> normals)
    {
        var corners = CollectionsMarshal.AsSpan(_corners);
        var faces = CollectionsMarshal.AsSpan(_faces);
        bool protectedFloors=field is CaveField native&&native.Kinds.Contains(6);
        bool stratified=field is CaveField { StratigraphyEnabled:true };
        float absoluteBed=float.NegativeInfinity;
        if(field is CaveField depthField&&depthField.maximum_depth<0)
        {
            absoluteBed=(float)depthField.maximum_depth;
            if(absoluteBed<depthField.maximum_depth)absoluteBed=MathF.BitIncrement(absoluteBed);
        }
        for (int i = 0; i < faces.Length; i++)
        {
            if (_discardedFaces.Contains(i)) continue;
            var face = faces[i];
            ref var a = ref corners[face.A];
            ref var b = ref corners[face.B];
            ref var c = ref corners[face.C];
            float area = face.Cross.Length();
            var center = (a.Point + b.Point + c.Point) / 3;
            Accumulate(ref a, center, face.Cross, area);
            Accumulate(ref b, center, face.Cross, area);
            Accumulate(ref c, center, face.Cross, area);
            if(stratified)
            {
                a.MinimumAltitude=Math.Min(a.MinimumAltitude,area/Math.Max(.00001f,b.Point.DistanceTo(c.Point)));
                b.MinimumAltitude=Math.Min(b.MinimumAltitude,area/Math.Max(.00001f,a.Point.DistanceTo(c.Point)));
                c.MinimumAltitude=Math.Min(c.MinimumAltitude,area/Math.Max(.00001f,a.Point.DistanceTo(b.Point)));
            }
        }
        foreach (ref var corner in corners)
        {
            if (corner.Area == 0) continue;
            var local = corner.Point - origin;
            corner.Fixed = local.X is 0 or 64 || local.Y is 0 or 64 || local.Z is 0 or 64;
            var normal = corner.Normal.Normalized();
            bool terrain = portal && normal.Y > .25f &&
                Math.Abs(field.SurfaceHeight(new Vector2(corner.Point.X, corner.Point.Z)) - corner.Point.Y) < 1.25;
            // The narrow admitted support tops already satisfy the walking
            // grade. Relaxing them with neighbouring wall/underside faces can
            // create a steep collision facet even when average route samples
            // remain flat. Preserve only these existing tops; natural floors,
            // walls and ceilings retain ordinary geometric relaxation.
            if (corner.Fixed || terrain || preciseShore || protectedFloors&&OnProtectedFloor(field,corner.Point)) continue;
            float offset = (corner.Offset / corner.Area).Dot(normal);
            // A 40cm normal move is tiny on a broad wall but enormous on
            // a narrow CSG sliver. Bound it by the smallest incident altitude
            // rather than allowing relaxation to manufacture a sawtooth.
            float cap=stratified?Math.Min(.40f,corner.MinimumAltitude*.22f):.40f;
            corner.Adjusted += normal * Mathf.Clamp(offset * .92f, -cap, cap);
            // Relaxation cannot move an exact hard-bed vertex, or a nearby
            // natural face, through the specified absolute world floor.
            corner.Adjusted.Y=Math.Max(corner.Adjusted.Y,absoluteBed);
        }
        // Moving a corner shared by several faces must preserve every face's winding.
        // Reset corners of any face that would fold and recheck its neighbours.
        bool changed;
        do
        {
            changed = false;
            for (int i = 0; i < faces.Length; i++)
            {
                if (_discardedFaces.Contains(i)) continue;
                var face = faces[i];
                ref var a = ref corners[face.A];
                ref var b = ref corners[face.B];
                ref var c = ref corners[face.C];
                var cross = (c.Adjusted - a.Adjusted).Cross(b.Adjusted - a.Adjusted);
                // A projected-area bound alone allows a tiny sliver to grow
                // while turning almost ninety degrees. Its winding stays the
                // same algebraically but its face can point into the rock.
                // Bound angular rotation as well as projected area.
                float alignment = cross.Dot(face.Cross);
                float minimumAlignment = Math.Max(.12f * face.Cross.LengthSquared(),
                    .75f * MathF.Sqrt(cross.LengthSquared() * face.Cross.LengthSquared()));
                if (alignment >= minimumAlignment ||
                    a.Adjusted == a.Point && b.Adjusted == b.Point && c.Adjusted == c.Point) continue;
                a.Adjusted = a.Point;
                b.Adjusted = b.Point;
                c.Adjusted = c.Point;
                changed = true;
            }
        } while (changed);

        foreach (ref var corner in corners) corner.Normal = Vector3.Zero;
        for (int i = 0; i < faces.Length; i++)
        {
            if (_discardedFaces.Contains(i)) continue;
            var face = faces[i];
            ref var a = ref corners[face.A];
            ref var b = ref corners[face.B];
            ref var c = ref corners[face.C];
            var cross = (c.Adjusted - a.Adjusted).Cross(b.Adjusted - a.Adjusted);
            a.Normal += cross;
            b.Normal += cross;
            c.Normal += cross;
        }
        foreach (ref var corner in corners)
            corner.Normal = corner.Fixed ? field.Normal(corner.Point) : corner.Normal.Normalized();
        for (int i = 0; i < faces.Length; i++)
        {
            if (_discardedFaces.Contains(i)) continue;
            var face = faces[i];
            var a = corners[face.A];
            var b = corners[face.B];
            var c = corners[face.C];
            var normal = (c.Adjusted - a.Adjusted).Cross(b.Adjusted - a.Adjusted).Normalized();
            WriteCorner(a, normal);
            WriteCorner(b, normal);
            WriteCorner(c, normal);
        }

        void WriteCorner(Corner corner, Vector3 faceNormal)
        {
            vertices.Add(corner.Adjusted - origin);
            var normal = corner.Normal;
            float alignment = normal.Dot(faceNormal);
            // Keep the shared normals for smooth walls but keep them in the
            // front hemisphere on tight folds and at floor-wall junctions.
            normals.Add(alignment < .15f ? (normal + faceNormal * (.35f - alignment)).Normalized() : normal);
        }
    }

    private static bool OnProtectedFloor(ICaveField source,Vector3 point)
    {
        if(source is not CaveField field || !field.TryGetBin(field.bin_cell(point),out var features))return false;
        foreach(int feature in features)
        {
            if(field.Kinds[feature]!=6)continue;
            var a=field.Begins[feature];var b=field.Ends[feature];
            var q=new Vector2(point.X-a.X,point.Z-a.Z);var direction=field.Directions[feature];
            double along=q.Dot(direction)/field.SpanSquared[feature];
            double floor=CaveField.Lerp(a.Y,b.Y,along);
            if(field.continuous_route_floors)
            {
                if(along<0&&double.IsFinite(field.EndpointGrades[feature*2]))
                    floor=a.Y+along*field.SpanLength[feature]*field.EndpointGrades[feature*2];
                else if(along>1&&double.IsFinite(field.EndpointGrades[feature*2+1]))
                    floor=b.Y+(along-1)*field.SpanLength[feature]*field.EndpointGrades[feature*2+1];
            }
            if(Math.Abs(point.Y-floor)>.012)continue;
            double radiusSquared=(q-direction*(float)Math.Clamp(along,0,1)).LengthSquared();
            double width=field.Dimensions[feature].X;
            if(radiusSquared<=width*width+.002)return true;
        }
        return false;
    }

    private static void Accumulate(ref Corner corner, Vector3 center, Vector3 cross, float area)
    {
        corner.Normal += cross;
        corner.Offset += (center - corner.Point) * area;
        corner.Area += area;
    }
}
