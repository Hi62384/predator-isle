using System;
using Godot;
using VariantArray = Godot.Collections.Array;

namespace PredatorIsle.ItemStudio;

public partial class ItemProfileGeometry : RefCounted
{
    public ArrayMesh Loft(VariantArray rings, int sides, double curve, double irregularity, long seed, double crossPower)
    {
        if (rings.Count == 0 || sides < 1)
            return new ArrayMesh();

        var samples = new Vector3[rings.Count];
        for (int row = 0; row < samples.Length; row++)
            samples[row] = rings[row].AsVector3();

        Vector3 first = samples[0];
        double height = Math.Max((double)samples[^1].X - first.X, 0.001);
        var grid = new Vector3[rings.Count, sides + 1];
        var heights = new float[rings.Count];
        var capUvs = new Vector2[sides + 1];
        double power = 2.0 / crossPower;
        for (int side = 0; side <= sides; side++)
        {
            double angle = Math.Tau * side / sides;
            double cosine = Math.Cos(angle);
            double sine = Math.Sin(angle);
            double x = Math.CopySign(Math.Pow(Math.Abs(cosine), power), cosine);
            double z = Math.CopySign(Math.Pow(Math.Abs(sine), power), sine);
            capUvs[side] = new Vector2((float)(0.5 + cosine * 0.5), (float)(0.5 + sine * 0.5));
            for (int row = 0; row < rings.Count; row++)
            {
                Vector3 ring = samples[row];
                double t = ((double)ring.X - first.X) / height;
                heights[row] = (float)t;
                double uneven = 1 + irregularity * (Math.Sin(angle * 3 + t * 5 + seed * 0.13) * 0.6
                    + Math.Cos(angle * 5 - t * 3) * 0.4);
                grid[row, side] = new Vector3(
                    (float)(x * ring.Y * uneven + curve * Math.Sin(t * Math.PI) * t), ring.X,
                    (float)(z * ring.Z * uneven));
            }
        }

        using var surface = new TriangleSurface(smooth: true);
        for (int row = 0; row + 1 < rings.Count; row++)
        {
            for (int side = 0; side < sides; side++)
            {
                float u0 = (float)((double)side / sides);
                float u1 = (float)((double)(side + 1) / sides);
                surface.Quad(grid[row, side], grid[row + 1, side], grid[row + 1, side + 1], grid[row, side + 1],
                    new Vector2(u0, heights[row]), new Vector2(u0, heights[row + 1]),
                    new Vector2(u1, heights[row + 1]), new Vector2(u1, heights[row]), reverse: true);
            }
        }

        AddCap(0, bottom: true);
        AddCap(rings.Count - 1, bottom: rings.Count == 1);
        return surface.Commit();

        void AddCap(int row, bool bottom)
        {
            var center = Vector3.Zero;
            for (int side = 0; side < sides; side++)
                center += grid[row, side];
            center /= sides;
            var centerUv = new Vector2(0.5f, 0.5f);
            for (int side = 0; side < sides; side++)
            {
                int left = bottom ? side : side + 1;
                int right = bottom ? side + 1 : side;
                surface.Triangle(center, grid[row, left], grid[row, right], centerUv, capUvs[left], capUvs[right], reverse: true);
            }
        }
    }

    public ArrayMesh Profile(Vector2[] points, double depth, double bevel)
    {
        if (points.Length == 0)
            return new ArrayMesh();

        if (Geometry2D.IsPolygonClockwise(points))
        {
            points = (Vector2[])points.Clone();
            System.Array.Reverse(points);
        }

        Vector2 min = points[0];
        Vector2 max = points[0];
        var center = Vector2.Zero;
        foreach (Vector2 point in points)
        {
            min = min.Min(point);
            max = max.Max(point);
            center += point;
        }

        center /= points.Length;
        Vector2 size = (max - min).Max(new Vector2(0.001f, 0.001f));
        var inset = new Vector2[points.Length];
        for (int i = 0; i < points.Length; i++)
        {
            Vector2 delta = center - points[i];
            inset[i] = points[i] + delta.Normalized() * (float)Math.Min(bevel, delta.Length() * 0.18);
        }

        float halfDepth = (float)(depth * 0.5);
        float sideDepth = (float)Math.Max(depth * 0.5 - Math.Min(bevel, depth * 0.35), depth * 0.15);
        int[] indices = Geometry2D.TriangulatePolygon(inset);
        using var surface = new TriangleSurface(smooth: false);
        AddFace(-halfDepth, reverse: false);
        AddFace(halfDepth, reverse: true);

        for (int i = 0; i < points.Length; i++)
        {
            int next = (i + 1) % points.Length;
            Vector2 a = points[i];
            Vector2 b = points[next];
            Vector2 ai = inset[i];
            Vector2 bi = inset[next];

            surface.Quad(AtDepth(a, -sideDepth), AtDepth(b, -sideDepth), AtDepth(b, sideDepth), AtDepth(a, sideDepth),
                Vector2.Zero, Vector2.Right, Vector2.One, new Vector2(0, 1), reverse: true);

            if (bevel > 0)
            {
                surface.Quad(AtDepth(ai, halfDepth), AtDepth(a, sideDepth), AtDepth(b, sideDepth), AtDepth(bi, halfDepth),
                    Uv(ai), Uv(a), Uv(b), Uv(bi), reverse: true);
                surface.Quad(AtDepth(a, -sideDepth), AtDepth(ai, -halfDepth), AtDepth(bi, -halfDepth), AtDepth(b, -sideDepth),
                    Uv(a), Uv(ai), Uv(bi), Uv(b), reverse: true);
            }
        }

        return surface.Commit();

        Vector2 Uv(Vector2 point) => (point - min) / size;

        void AddFace(float z, bool reverse)
        {
            for (int i = 0; i + 2 < indices.Length; i += 3)
            {
                Vector2 a = inset[indices[i]];
                Vector2 b = inset[indices[i + 1]];
                Vector2 c = inset[indices[i + 2]];
                surface.Triangle(AtDepth(a, z), AtDepth(b, z), AtDepth(c, z), Uv(a), Uv(b), Uv(c), reverse);
            }
        }
    }

    public ArrayMesh RoundedBox(Vector3 size, double radius)
    {
        double x = size.X * 0.5;
        double y = size.Y * 0.5;
        double cornerRadius = Math.Min(Math.Max(radius, 0), Math.Min(x, y) * 0.35);
        if (cornerRadius < 0.00001)
            return Profile([Point(-x, -y), Point(x, -y), Point(x, y), Point(-x, y)], size.Z, 0);

        Vector2[] centers = [Point(x - cornerRadius, -y + cornerRadius), Point(x - cornerRadius, y - cornerRadius),
            Point(-x + cornerRadius, y - cornerRadius), Point(-x + cornerRadius, -y + cornerRadius)];
        var outline = new Vector2[20];
        for (int corner = 0; corner < centers.Length; corner++)
        {
            for (int sample = 0; sample < 5; sample++)
            {
                double angle = -Math.PI * 0.5 + corner * Math.PI * 0.5 + sample * Math.PI * 0.125;
                outline[corner * 5 + sample] = centers[corner] + Point(Math.Cos(angle), Math.Sin(angle)) * (float)cornerRadius;
            }
        }

        return Profile(outline, size.Z, cornerRadius * 0.45);
    }

    public ArrayMesh Lathe(VariantArray section, int sides)
    {
        using var surface = new TriangleSurface(smooth: true);
        double length = 0;
        for (int row = 0; row + 1 < section.Count; row++)
        {
            Vector2 a = section[row].AsVector2();
            Vector2 b = section[row + 1].AsVector2();
            double nextLength = length + a.DistanceTo(b);
            for (int side = 0; side < sides; side++)
            {
                double start = Math.Tau * side / sides;
                double end = Math.Tau * (side + 1) / sides;
                double u0 = (double)side / sides;
                double u1 = (double)(side + 1) / sides;
                surface.Quad(Polar(a, start), Polar(b, start), Polar(b, end), Polar(a, end),
                    Point(u0, length), Point(u0, nextLength), Point(u1, nextLength), Point(u1, length), reverse: true);
            }

            length = nextLength;
        }

        return surface.Commit();
    }

    public ArrayMesh PocketShell(VariantArray rings, double wall, int sides)
    {
        if (rings.Count == 0 || sides < 1)
            return new ArrayMesh();

        var outside = new Vector3[rings.Count, sides + 1];
        var inside = new Vector3[rings.Count, sides + 1];
        var heights = new float[rings.Count];
        for (int row = 0; row < rings.Count; row++)
        {
            Vector3 ring = rings[row].AsVector3();
            heights[row] = ring.X;
            double outsideX = Math.Max(0.001, ring.Y);
            double outsideZ = Math.Max(0.001, ring.Z);
            double insideX = Math.Max(0.001, ring.Y - wall);
            double insideZ = Math.Max(0.001, ring.Z - wall);
            float insideHeight = (float)(ring.X + (row == 0 ? wall : 0));
            for (int side = 0; side <= sides; side++)
            {
                double angle = Math.Tau * side / sides;
                double cosine = Math.Cos(angle);
                double sine = Math.Sin(angle);
                double x = Math.CopySign(Math.Sqrt(Math.Abs(cosine)), cosine);
                double z = Math.CopySign(Math.Sqrt(Math.Abs(sine)), sine);
                outside[row, side] = new Vector3((float)(x * outsideX), ring.X, (float)(z * outsideZ));
                inside[row, side] = new Vector3((float)(x * insideX), insideHeight, (float)(z * insideZ));
            }
        }

        using var surface = new TriangleSurface(smooth: true);
        var topLeft = new Vector2(0, 1);
        var centerUv = new Vector2(0.5f, 0.5f);
        AddLayer(outside, lined: false);
        AddLayer(inside, lined: true);
        int last = rings.Count - 1;
        for (int side = 0; side < sides; side++)
        {
            surface.Quad(outside[last, side], inside[last, side], inside[last, side + 1], outside[last, side + 1],
                Vector2.Zero, Vector2.Right, Vector2.One, topLeft, reverse: true);
        }

        return surface.Commit();

        void AddLayer(Vector3[,] grid, bool lined)
        {
            for (int row = 0; row + 1 < rings.Count; row++)
            {
                for (int side = 0; side < sides; side++)
                {
                    Vector3 a = grid[row, side];
                    Vector3 b = grid[row + 1, side];
                    Vector3 c = grid[row + 1, side + 1];
                    Vector3 d = grid[row, side + 1];
                    if (lined)
                    {
                        surface.Quad(d, c, b, a, Vector2.Zero, topLeft, Vector2.One, Vector2.Right, reverse: true);
                    }
                    else
                    {
                        double u0 = (double)side / sides;
                        double u1 = (double)(side + 1) / sides;
                        surface.Quad(a, b, c, d, Point(u0, heights[row]), Point(u0, heights[row + 1]),
                            Point(u1, heights[row + 1]), Point(u1, heights[row]), reverse: true);
                    }
                }
            }

            var center = new Vector3(0, (float)(heights[0] + (lined ? wall : 0)), 0);
            for (int side = 0; side < sides; side++)
            {
                if (lined)
                    surface.Triangle(center, grid[0, side + 1], grid[0, side], centerUv, Vector2.Zero, Vector2.Right, reverse: true);
                else
                    surface.Triangle(center, grid[0, side], grid[0, side + 1], centerUv, Vector2.Zero, Vector2.Right, reverse: true);
            }
        }
    }

    public VariantArray SmoothRings(VariantArray rings, int subdivisions)
    {
        var output = new VariantArray();
        if (rings.Count == 0)
            return output;

        for (int row = 0; row + 1 < rings.Count; row++)
        {
            Vector3 start = rings[row].AsVector3();
            Vector3 end = rings[row + 1].AsVector3();
            Vector3 previous = rings[Math.Max(0, row - 1)].AsVector3();
            Vector3 following = rings[Math.Min(rings.Count - 1, row + 2)].AsVector3();
            for (int sample = 0; sample < subdivisions; sample++)
            {
                double t = (double)sample / subdivisions;
                Vector3 point = start.CubicInterpolate(end, previous, following, (float)t);
                point.X = (float)(start.X + ((double)end.X - start.X) * t);
                point.Y = Math.Max(point.Y, 0.001f);
                point.Z = Math.Max(point.Z, 0.001f);
                output.Add(point);
            }
        }

        output.Add(rings[rings.Count - 1]);
        return output;
    }

    private static Vector2 Point(double x, double y) => new((float)x, (float)y);

    private static Vector3 AtDepth(Vector2 point, float depth) => new(point.X, point.Y, depth);

    private static Vector3 Polar(Vector2 point, double angle) =>
        new((float)(point.X * Math.Cos(angle)), point.Y, (float)(point.X * Math.Sin(angle)));

    internal sealed class TriangleSurface : IDisposable
    {
        private readonly SurfaceTool _surface = new();
        private readonly bool _measureArea;
        private bool _hasVertices;

        public double Area { get; private set; }

        public TriangleSurface(bool smooth, bool measureArea = false)
        {
            _measureArea = measureArea;
            _surface.Begin(Mesh.PrimitiveType.Triangles);
            _surface.SetSmoothGroup(smooth ? 0u : uint.MaxValue);
        }

        public void Triangle(Vector3 a, Vector3 b, Vector3 c, Vector2 uvA, Vector2 uvB, Vector2 uvC, bool reverse)
        {
            Vector3 cross = (b - a).Cross(c - a);
            if (cross.LengthSquared() < 1e-20)
                return;

            if (_measureArea)
                Area += cross.Length() * 0.5;

            _hasVertices = true;
            Add(a, uvA);
            if (reverse)
            {
                Add(c, uvC);
                Add(b, uvB);
            }
            else
            {
                Add(b, uvB);
                Add(c, uvC);
            }
        }

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 uvA, Vector2 uvB, Vector2 uvC, Vector2 uvD, bool reverse)
        {
            Triangle(a, b, c, uvA, uvB, uvC, reverse);
            Triangle(a, c, d, uvA, uvC, uvD, reverse);
        }

        public ArrayMesh Commit()
        {
            if (!_hasVertices)
                return new ArrayMesh();

            _surface.GenerateNormals();
            _surface.GenerateTangents();
            _surface.Index();
            return _surface.Commit();
        }

        public void Dispose() => _surface.Dispose();

        private void Add(Vector3 vertex, Vector2 uv)
        {
            _surface.SetUV(uv);
            _surface.AddVertex(vertex);
        }
    }
}
