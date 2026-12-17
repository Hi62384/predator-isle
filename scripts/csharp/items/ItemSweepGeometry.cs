using System;
using System.Collections.Generic;
using Godot;
using VariantArray = Godot.Collections.Array;

namespace PredatorIsle.ItemStudio;

public partial class ItemSweepGeometry : RefCounted
{
    public Godot.Collections.Dictionary Frames(VariantArray path)
    {
        if (MakeFrames(path) is not { } sweep)
            return new Godot.Collections.Dictionary();

        var points = new VariantArray();
        var axes = new VariantArray();
        var across = new VariantArray();
        var lengths = new VariantArray();
        for (int row = 0; row < sweep.Points.Count; row++)
        {
            points.Add(sweep.Points[row]);
            axes.Add(sweep.Axes[row]);
            across.Add(sweep.Across[row]);
            lengths.Add(sweep.Lengths[row]);
        }

        return new Godot.Collections.Dictionary
        {
            ["points"] = points,
            ["axes"] = axes,
            ["across"] = across,
            ["lengths"] = lengths,
            ["closed"] = sweep.Closed
        };
    }

    public ArrayMesh Tube(VariantArray path, double radius, int sides)
    {
        if (sides < 1 || MakeFrames(path) is not { } sweep)
            return new ArrayMesh();

        Vector3[,] rings = MakeRings(sweep, (float)radius, sides);
        using var surface = new ItemProfileGeometry.TriangleSurface(smooth: true);
        AddWalls(surface, sweep, rings, sides, inner: false);
        if (!sweep.Closed)
        {
            int last = sweep.Points.Count - 1;
            for (int side = 0; side < sides; side++)
            {
                surface.Triangle(sweep.Points[0], rings[0, side], rings[0, side + 1],
                    CenterUv, Vector2.Zero, Vector2.Right, reverse: false);
                surface.Triangle(sweep.Points[last], rings[last, side + 1], rings[last, side],
                    CenterUv, Vector2.Right, Vector2.Zero, reverse: false);
            }
        }

        ArrayMesh mesh = surface.Commit();
        if (sweep.Closed)
            mesh.SetMeta("uv_loop_m", sweep.Lengths[^1]);

        return mesh;
    }

    public ArrayMesh Pipe(VariantArray path, double radius, double wall, int sides)
    {
        if (sides < 1 || MakeFrames(path) is not { } sweep)
            return new ArrayMesh();

        Vector3[,] outer = MakeRings(sweep, (float)radius, sides);
        Vector3[,] inner = MakeRings(sweep, (float)Math.Max(radius - wall, radius * 0.2), sides);
        using var surface = new ItemProfileGeometry.TriangleSurface(smooth: true);
        for (int row = 0; row + 1 < sweep.Points.Count; row++)
        {
            for (int side = 0; side < sides; side++)
            {
                AddWall(surface, sweep, outer, sides, row, side, inner: false);
                AddWall(surface, sweep, inner, sides, row, side, inner: true);
            }
        }

        if (!sweep.Closed)
        {
            int last = sweep.Points.Count - 1;
            for (int side = 0; side < sides; side++)
            {
                surface.Quad(outer[0, side], outer[0, side + 1], inner[0, side + 1], inner[0, side],
                    Vector2.Zero, Vector2.Right, Vector2.One, PositiveYuv, reverse: false);
                surface.Quad(outer[last, side], inner[last, side], inner[last, side + 1], outer[last, side + 1],
                    Vector2.Zero, PositiveYuv, Vector2.One, Vector2.Right, reverse: false);
            }
        }

        return surface.Commit();
    }

    private static readonly Vector2 CenterUv = new(0.5f, 0.5f);
    private static readonly Vector2 PositiveYuv = new(0, 1);

    private sealed record Sweep(List<Vector3> Points, Vector3[] Axes, Vector3[] Across, double[] Lengths, bool Closed);

    private static Sweep? MakeFrames(VariantArray path)
    {
        var points = new List<Vector3>(path.Count);
        foreach (Variant value in path)
        {
            Vector3 point = value.AsVector3();
            if (points.Count == 0 || point.DistanceSquaredTo(points[^1]) > 1e-16)
                points.Add(point);
        }

        if (points.Count < 2)
            return null;

        bool closed = points.Count > 3 && points[0].DistanceSquaredTo(points[^1]) < 1e-14;
        if (closed)
            points[^1] = points[0];

        int count = closed ? points.Count - 1 : points.Count;
        var tangents = new Vector3[points.Count];
        var axes = new Vector3[points.Count];
        var across = new Vector3[points.Count];
        var lengths = new double[points.Count];
        for (int row = 0; row < points.Count; row++)
        {
            int previous = closed ? (row - 1 + count) % count : Math.Max(row - 1, 0);
            int following = closed ? (row + 1) % count : Math.Min(row + 1, count - 1);
            Vector3 tangent = (points[following] - points[previous]).Normalized();
            if (tangent.LengthSquared() < 0.1)
                tangent = (points[following] - points[row]).Normalized();
            if (tangent.LengthSquared() < 0.1)
                tangent = row == 0 ? Vector3.Up : tangents[row - 1];
            tangents[row] = tangent;

            Vector3 axis;
            if (row == 0)
            {
                axis = Math.Abs(tangent.X) < 0.8 ? Vector3.Right : Vector3.Up;
            }
            else
            {
                lengths[row] = lengths[row - 1] + points[row].DistanceTo(points[row - 1]);
                axis = axes[row - 1];
                Vector3 oldTangent = tangents[row - 1];
                Vector3 rotationAxis = oldTangent.Cross(tangent);
                float sine = rotationAxis.Length();
                if (sine > 1e-7)
                {
                    float angle = (float)Math.Atan2(sine, Math.Clamp(oldTangent.Dot(tangent), -1f, 1f));
                    axis = new Basis(rotationAxis / sine, angle) * axis;
                }
            }

            axes[row] = (axis - tangent * axis.Dot(tangent)).Normalized();
        }

        if (closed)
        {
            double correction = axes[^1].SignedAngleTo(axes[0], tangents[0]);
            double length = Math.Max(lengths[^1], 0.00001);
            for (int row = 1; row < axes.Length; row++)
                axes[row] = new Basis(tangents[row], (float)(correction * lengths[row] / length)) * axes[row];

            axes[^1] = axes[0];
            tangents[^1] = tangents[0];
        }

        for (int row = 0; row < across.Length; row++)
            across[row] = tangents[row].Cross(axes[row]).Normalized();

        return new Sweep(points, axes, across, lengths, closed);
    }

    private static Vector3[,] MakeRings(Sweep sweep, float radius, int sides)
    {
        var rings = new Vector3[sweep.Points.Count, sides + 1];
        for (int side = 0; side <= sides; side++)
        {
            double angle = Math.Tau * side / sides;
            float sine = (float)Math.Sin(angle);
            float cosine = (float)Math.Cos(angle);
            for (int row = 0; row < sweep.Points.Count; row++)
            {
                rings[row, side] = sweep.Closed && row == sweep.Points.Count - 1
                    ? rings[0, side]
                    : sweep.Points[row] + radius * (sweep.Axes[row] * cosine + sweep.Across[row] * sine);
            }
        }

        return rings;
    }

    private static void AddWalls(ItemProfileGeometry.TriangleSurface surface, Sweep sweep, Vector3[,] rings, int sides, bool inner)
    {
        for (int row = 0; row + 1 < sweep.Points.Count; row++)
        {
            for (int side = 0; side < sides; side++)
                AddWall(surface, sweep, rings, sides, row, side, inner);
        }
    }

    private static void AddWall(ItemProfileGeometry.TriangleSurface surface, Sweep sweep, Vector3[,] rings, int sides, int row, int side, bool inner)
    {
        float start = (float)((double)side / sides);
        float end = (float)((double)(side + 1) / sides);
        float length = (float)sweep.Lengths[row];
        float nextLength = (float)sweep.Lengths[row + 1];
        Vector3 a = rings[row, side];
        Vector3 b = rings[row + 1, side];
        Vector3 c = rings[row + 1, side + 1];
        Vector3 d = rings[row, side + 1];
        var uvA = new Vector2(start, length);
        var uvB = new Vector2(start, nextLength);
        var uvC = new Vector2(end, nextLength);
        var uvD = new Vector2(end, length);
        if (inner)
            surface.Quad(d, c, b, a, uvD, uvC, uvB, uvA, reverse: false);
        else
            surface.Quad(a, b, c, d, uvA, uvB, uvC, uvD, reverse: false);
    }
}
