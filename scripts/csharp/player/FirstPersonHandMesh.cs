using Godot;
using System;
using System.Collections.Generic;

namespace PredatorIsle.Player;

/// <summary>
/// Authored human anatomy in metres. Extract one continuous, smooth, indexed
/// surface from the overlapping tissue volumes, rather than stacking visible
/// cylinders/spheres at the finger joints. Mirror topology for the other hand.
/// All geometry is built once per playable camera, never during animation.
/// </summary>
internal static class FirstPersonHandMesh
{
    private const float Step = .0045f;
    private static readonly Vector3 Min = new(-.095f, -.095f, -.215f);
    private const int Nx = 43, Ny = 36, Nz = 101;
    private const int FineZSlices = 57;
    private static readonly int[,] Tetrahedra =
    {
        { 0, 5, 1, 6 }, { 0, 1, 2, 6 }, { 0, 2, 3, 6 },
        { 0, 3, 7, 6 }, { 0, 7, 4, 6 }, { 0, 4, 5, 6 }
    };

    private readonly struct Tissue
    {
        internal readonly Vector3 A, B;
        private readonly Vector3 a, axis;
        private readonly float inverseLengthSquared, radiusA, radiusB, flatten;
        internal Tissue(Vector3 start, Vector3 end, float r0, float r1, float yScale = 1)
        {
            A = start; B = end;
            flatten = yScale;
            a = new Vector3(start.X, start.Y / yScale, start.Z);
            var b = new Vector3(end.X, end.Y / yScale, end.Z);
            axis = b - a;
            inverseLengthSquared = 1 / axis.LengthSquared();
            radiusA = r0; radiusB = r1;
        }
        internal float Distance(Vector3 p)
        {
            var d = new Vector3(p.X, p.Y / flatten, p.Z) - a;
            float t = Mathf.Clamp(d.Dot(axis) * inverseLengthSquared, 0, 1);
            return (d - axis * t).Length() - Mathf.Lerp(radiusA, radiusB, t);
        }
    }

    private readonly struct Digit
    {
        internal readonly Tissue Proximal, Middle, Distal;
        internal readonly float NailWidth;
        internal Digit(Vector3 a, Vector3 b, Vector3 c, Vector3 d,
            float r0, float r1, float r2, float r3, float nailWidth)
        {
            Proximal = new Tissue(a, b, r0, r1, .9f);
            Middle = new Tissue(b, c, r1, r2, .94f);
            Distal = new Tissue(c, d, r2, r3, .95f);
            NailWidth = nailWidth;
        }
        internal float Distance(Vector3 p)
        {
            float d = Join(Proximal.Distance(p), Middle.Distance(p), .003f);
            return Join(d, Distal.Distance(p), .0025f);
        }
        internal float Nail(Vector3 p)
        {
            // Nail plate lies on the dorsal surface of the last phalanx.
            // The local basis follows the naturally flexed fingertip.
            Vector3 axis = (Distal.B - Distal.A).Normalized();
            Vector3 across = axis.Cross(Vector3.Up).Normalized();
            Vector3 dorsal = across.Cross(axis);
            Vector3 q = p - Distal.A;
            float length = Distal.A.DistanceTo(Distal.B);
            float u = q.Dot(axis);
            float v = q.Dot(across);
            float h = q.Dot(dorsal);
            float ellipse = new Vector2((u - length * .65f) / (length * .58f + .0015f),
                v / NailWidth).Length();
            return (1 - Mathf.SmoothStep(.76f, 1.04f, ellipse)) *
                Mathf.SmoothStep(.0025f, .0055f, h);
        }
    }

    private static readonly Tissue Wrist = new(new(0, -.002f, -.006f), new(.003f, -.003f, .065f),
        .027f, .032f, .75f);
    private static readonly Tissue Forearm = new(new(.003f, -.003f, .045f), new(.025f, -.025f, .305f),
        .030f, .044f, .83f);

    // Index, middle, ring, little and opposed thumb. Different lengths, widths,
    // base heights, splay, and curl angles are intentional.
    private static readonly Digit[] Digits =
    {
        new(new(-.029f, .001f, -.079f), new(-.034f, .001f, -.113f), new(-.035f, -.012f, -.137f),
            new(-.034f, -.027f, -.150f), .0115f, .0100f, .0085f, .0070f, .0066f),
        new(new(-.009f, .003f, -.087f), new(-.010f, .002f, -.125f), new(-.010f, -.014f, -.151f),
            new(-.009f, -.031f, -.166f), .0114f, .0103f, .0087f, .0073f, .0068f),
        new(new(.012f, .002f, -.084f), new(.013f, -.002f, -.120f), new(.013f, -.018f, -.143f),
            new(.013f, -.035f, -.155f), .0108f, .0095f, .0080f, .0067f, .0063f),
        new(new(.032f, -.001f, -.071f), new(.036f, -.006f, -.100f), new(.037f, -.020f, -.119f),
            new(.035f, -.035f, -.130f), .0094f, .0082f, .0068f, .0059f, .0052f),
        new(new(-.023f, -.006f, -.030f), new(-.052f, -.009f, -.050f), new(-.064f, -.013f, -.070f),
            new(-.060f, -.023f, -.090f), .017f, .0135f, .0105f, .0088f, .0076f)
    };

    private static float Join(float a, float b, float width)
    {
        float h = Mathf.Max(width - Mathf.Abs(a - b), 0) / width;
        return Mathf.Min(a, b) - h * h * width * .25f;
    }

    private static float Ellipsoid(Vector3 p, Vector3 center, Vector3 radii)
    {
        Vector3 q = p - center;
        q = new Vector3(q.X / radii.X, q.Y / radii.Y, q.Z / radii.Z);
        return (q.Length() - 1) * Mathf.Min(radii.X, Mathf.Min(radii.Y, radii.Z));
    }

    private static float Field(Vector3 p)
    {
        float d = Join(Wrist.Distance(p), Forearm.Distance(p), .007f);
        // Broad, slightly asymmetric palm with a narrower wrist and a raised
        // thumb pad and heel on the palmar side.
        d = Join(d, Ellipsoid(p, new(.001f, -.001f, -.047f), new(.041f, .020f, .053f)), .007f);
        d = Join(d, Ellipsoid(p, new(-.021f, -.009f, -.036f), new(.025f, .017f, .036f)), .004f);
        d = Join(d, Ellipsoid(p, new(.024f, -.008f, -.036f), new(.017f, .016f, .032f)), .004f);
        foreach (var digit in Digits)
            d = Join(d, digit.Distance(p), .0035f);
        // Slight dorsal metacarpal ridges, blended into the hand, not separate meshes.
        for (int i = 0; i < 4; i++)
        {
            Vector3 joint = Digits[i].Proximal.A;
            d = Join(d, Ellipsoid(p, joint + new Vector3(0, .012f, .012f),
                new Vector3(.0095f, .0095f, .027f)), .002f);
        }
        return d + .000013f;
    }

    private static Vector3 Normal(Vector3 p)
    {
        const float e = .00065f;
        var x = Vector3.Right * e;
        var y = Vector3.Up * e;
        var z = Vector3.Back * e;
        return new Vector3(Field(p + x) - Field(p - x), Field(p + y) - Field(p - y),
            Field(p + z) - Field(p - z)).Normalized();
    }

    private static Color Tint(Vector3 p)
    {
        // Linear skin tones with warmer knuckles and lighter palms, subtle
        // asymmetry and local nail material encoded in alpha (not transparency).
        float warmth = 0, nail = 0;
        foreach (var digit in Digits)
        {
            float nearest = Mathf.Min(p.DistanceSquaredTo(digit.Proximal.B), p.DistanceSquaredTo(digit.Middle.B));
            warmth = Mathf.Max(warmth, Mathf.Exp(-nearest / .00013f));
            nail = Mathf.Max(nail, digit.Nail(p));
        }
        float palm = 1 - Mathf.SmoothStep(-.022f, -.004f, p.Y);
        palm *= 1 - Mathf.SmoothStep(-.005f, .045f, p.Z);
        float variation = .018f * Mathf.Sin(p.Z * 83 + p.X * 52) * Mathf.Sin(p.X * 121 - p.Y * 77);
        var skin = new Color(.49f + variation, .265f + variation, .18f + variation);
        skin = skin.Lerp(new Color(.49f, .205f, .15f), warmth * .48f);
        skin = skin.Lerp(new Color(.57f, .33f, .24f), palm * .36f);
        var plate = skin.Lerp(new Color(.59f, .395f, .34f), nail * .85f);
        return new Color(plate.R, plate.G, plate.B, nail);
    }

    private static Vector3 Point(int id)
    {
        int x = id % Nx, y = id / Nx % Ny, z = id / (Nx * Ny);
        // Keep full resolution on digits and wrist; the broader forearm is
        // sampled more coarsely along its length to avoid wasted triangles.
        float depth = Math.Min(z, FineZSlices) * Step + Math.Max(z - FineZSlices, 0) * .008f;
        return Min + new Vector3(x * Step, y * Step, depth);
    }

    internal static (ArrayMesh Right, ArrayMesh Left) BuildPair()
    {
        int stride = Nx * Ny;
        var field = new float[Nx * Ny * Nz];
        for (int i = 0; i < field.Length; i++) field[i] = Field(Point(i));

        var vertices = new List<Vector3>(18000);
        var normals = new List<Vector3>(18000);
        var colors = new List<Color>(18000);
        var indices = new List<int>(90000);
        var edgeVertices = new Dictionary<ulong, int>();
        int Edge(int a, int b)
        {
            uint lo = (uint)Math.Min(a, b), hi = (uint)Math.Max(a, b);
            ulong key = ((ulong)lo << 32) | hi;
            if (edgeVertices.TryGetValue(key, out int existing)) return existing;
            float t = field[a] / (field[a] - field[b]);
            Vector3 p = Point(a).Lerp(Point(b), t);
            int id = vertices.Count;
            vertices.Add(p); normals.Add(Normal(p)); colors.Add(Tint(p));
            edgeVertices.Add(key, id);
            return id;
        }

        void Triangle(int a, int b, int c, Vector3 outward)
        {
            // Godot front faces are clockwise. A vector from an inside to
            // an outside tetrahedron corner is guaranteed to cross its
            // interpolated isosurface outward, even on tiny curved facets.
            if ((vertices[b] - vertices[a]).Cross(vertices[c] - vertices[a])
                .Dot(outward) > 0)
                (b, c) = (c, b);
            indices.Add(a); indices.Add(b); indices.Add(c);
        }

        var cell = new int[8];
        var inside = new int[4];
        var outside = new int[4];
        for (int z = 0; z < Nz - 1; z++)
        for (int y = 0; y < Ny - 1; y++)
        for (int x = 0; x < Nx - 1; x++)
        {
            int a = x + y * Nx + z * stride;
            cell[0] = a; cell[1] = a + 1; cell[2] = a + Nx + 1; cell[3] = a + Nx;
            for (int i = 0; i < 4; i++) cell[i + 4] = cell[i] + stride;
            int mask = 0;
            for (int i = 0; i < 8; i++) if (field[cell[i]] < 0) mask |= 1 << i;
            if (mask == 0 || mask == 255) continue;
            for (int t = 0; t < 6; t++)
            {
                int ni = 0, no = 0;
                for (int v = 0; v < 4; v++)
                {
                    int id = cell[Tetrahedra[t, v]];
                    if (field[id] < 0) inside[ni++] = id;
                    else outside[no++] = id;
                }
                if (ni == 0 || ni == 4) continue;
                Vector3 outward = Point(outside[0]) - Point(inside[0]);
                if (ni == 1)
                    Triangle(Edge(inside[0], outside[0]), Edge(inside[0], outside[1]), Edge(inside[0], outside[2]), outward);
                else if (ni == 3)
                    Triangle(Edge(outside[0], inside[0]), Edge(outside[0], inside[1]), Edge(outside[0], inside[2]), outward);
                else if (ni == 2)
                {
                    int ac = Edge(inside[0], outside[0]), ad = Edge(inside[0], outside[1]);
                    int bc = Edge(inside[1], outside[0]), bd = Edge(inside[1], outside[1]);
                    Triangle(ac, ad, bd, outward); Triangle(ac, bd, bc, outward);
                }
            }
        }

        var right = ToMesh(vertices.ToArray(), normals.ToArray(), colors.ToArray(), indices.ToArray());
        for (int i = 0; i < vertices.Count; i++)
        {
            Vector3 p = vertices[i], n = normals[i];
            vertices[i] = new Vector3(-p.X, p.Y, p.Z);
            normals[i] = new Vector3(-n.X, n.Y, n.Z);
        }
        for (int i = 0; i < indices.Count; i += 3)
            (indices[i + 1], indices[i + 2]) = (indices[i + 2], indices[i + 1]);
        var left = ToMesh(vertices.ToArray(), normals.ToArray(), colors.ToArray(), indices.ToArray());
        return (right, left);
    }

    private static ArrayMesh ToMesh(Vector3[] vertices, Vector3[] normals, Color[] colors, int[] indices)
    {
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = vertices;
        arrays[(int)Mesh.ArrayType.Normal] = normals;
        arrays[(int)Mesh.ArrayType.Color] = colors;
        arrays[(int)Mesh.ArrayType.Index] = indices;
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }
}
