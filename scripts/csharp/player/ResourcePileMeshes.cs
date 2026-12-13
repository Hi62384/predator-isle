using Godot;
using System;
using System.Collections.Generic;

namespace PredatorIsle.Player;

/// <summary>Seven reusable, colored low-poly resource meshes; no textures or per-unit geometry.</summary>
internal static class ResourcePileMeshes
{
    internal static ArrayMesh Build(ResourceKind kind)
    {
        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);
        var color = new Color(InventoryResources.Get(kind).Color);
        switch (kind)
        {
            case ResourceKind.Wood:
                for (int i = 0; i < 3; i++)
                {
                    var start = new Vector3(-.34f, .10f + (i == 2 ? .14f : 0), (i - 1) * .18f);
                    var end = start + new Vector3(.68f, .02f, (i - 1) * -.09f);
                    Cylinder(surface, start, end, .105f, .085f, 9, new Color("755031"), new Color("c8a06b"), i);
                }
                break;
            case ResourceKind.Stone:
                Rock(surface, new Vector3(-.10f, .02f, .02f), new Vector3(.32f, .30f, .26f), color, 9);
                Rock(surface, new Vector3(.20f, .01f, -.10f), new Vector3(.15f, .16f, .14f), color.Darkened(.16f), 17);
                break;
            case ResourceKind.IronOre:
                Rock(surface, new Vector3(0, .015f, 0), new Vector3(.34f, .36f, .28f), new Color("5b5d58"), 31);
                Rock(surface, new Vector3(-.16f, .22f, .10f), new Vector3(.15f, .13f, .13f), color, 11);
                Rock(surface, new Vector3(.16f, .15f, -.13f), new Vector3(.13f, .16f, .13f), color.Darkened(.12f), 21);
                Rock(surface, new Vector3(.14f, .08f, .19f), new Vector3(.10f, .12f, .10f), new Color("9b4d35"), 41);
                break;
            case ResourceKind.Iron:
                Ingot(surface, new Vector3(-.09f, .035f, -.11f), .54f, .20f, .13f, color, -.16f);
                Ingot(surface, new Vector3(.07f, .17f, .04f), .52f, .20f, .13f, color.Lightened(.13f), .28f);
                break;
            case ResourceKind.Fiber:
                for (int i = 0; i < 13; i++)
                {
                    float angle = i * 2.39996f;
                    var start = new Vector3(-.26f, .04f + (i % 3) * .015f, Mathf.Sin(angle) * .14f);
                    var mid = new Vector3(0, .13f + Mathf.Cos(angle) * .07f, Mathf.Sin(angle) * .065f);
                    var end = new Vector3(.30f + Mathf.Cos(angle) * .07f, .05f + (i % 4) * .025f, Mathf.Sin(angle + 1) * .23f);
                    Tube(surface, new[] { start, mid, end }, .013f + (i % 3) * .003f, 5, color.Lerp(new Color("e5c982"), (i % 5) * .12f));
                }
                Cylinder(surface, new Vector3(-.025f, .09f, -.13f), new Vector3(-.025f, .09f, .13f), .045f, .045f, 7, new Color("8b7144"), new Color("8b7144"), 0);
                break;
            case ResourceKind.Rope:
                var points = new List<Vector3>();
                for (int i = 0; i <= 84; i++)
                {
                    float t = i / 84f;
                    float angle = t * Mathf.Tau * 3.25f;
                    float radius = .26f - .12f * t;
                    points.Add(new Vector3(Mathf.Cos(angle) * radius, .045f + .12f * t, Mathf.Sin(angle) * radius));
                }
                points.Add(new Vector3(.04f, .07f, -.34f));
                Tube(surface, points, .041f, 7, color, true);
                break;
            case ResourceKind.Leather:
                Hide(surface, color);
                break;
        }
        surface.GenerateNormals();
        using var material = new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            Metallic = kind == ResourceKind.Iron ? .66f : kind == ResourceKind.IronOre ? .12f : 0f,
            Roughness = kind == ResourceKind.Iron ? .46f : .88f,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled
        };
        surface.SetMaterial(material);
        return surface.Commit();
    }

    private static void Triangle(SurfaceTool s, Vector3 a, Vector3 b, Vector3 c, Color color)
    {
        s.SetColor(color); s.AddVertex(a); s.AddVertex(b); s.AddVertex(c);
    }

    private static void Quad(SurfaceTool s, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color)
    {
        Triangle(s, a, b, c, color); Triangle(s, a, c, d, color);
    }

    private static Vector3[] Ring(Vector3 center, Vector3 axis, float radius, int sides, float twist = 0)
    {
        var normal = axis.Normalized();
        var u = normal.Cross(Mathf.Abs(normal.Y) > .9f ? Vector3.Right : Vector3.Up).Normalized();
        var v = normal.Cross(u);
        var ring = new Vector3[sides];
        for (int i = 0; i < sides; i++)
        {
            float a = i * Mathf.Tau / sides + twist;
            ring[i] = center + radius * (u * Mathf.Cos(a) + v * Mathf.Sin(a));
        }
        return ring;
    }

    private static void Cylinder(SurfaceTool s, Vector3 start, Vector3 end, float r1, float r2,
        int sides, Color bark, Color cut, int variation)
    {
        var axis = end - start;
        var a = Ring(start, axis, r1, sides);
        var b = Ring(end, axis, r2, sides, .08f);
        for (int i = 0; i < sides; i++)
        {
            int j = (i + 1) % sides;
            Quad(s, a[i], a[j], b[j], b[i], bark.Lightened(((i + variation) % 4) * .055f));
            Triangle(s, start, a[j], a[i], cut.Darkened(i % 2 * .09f));
            Triangle(s, end, b[i], b[j], cut.Lightened(i % 2 * .07f));
        }
    }

    private static void Tube(SurfaceTool s, IReadOnlyList<Vector3> points, float radius, int sides, Color color, bool twisted = false)
    {
        var rings = new Vector3[points.Count][];
        for (int i = 0; i < points.Count; i++)
        {
            Vector3 tangent = points[Math.Min(i + 1, points.Count - 1)] - points[Math.Max(0, i - 1)];
            rings[i] = Ring(points[i], tangent, radius, sides, twisted ? i * .24f : 0);
        }
        for (int k = 0; k < rings.Length - 1; k++)
            for (int i = 0; i < sides; i++)
            {
                int j = (i + 1) % sides;
                Quad(s, rings[k][i], rings[k][j], rings[k+1][j], rings[k+1][i],
                    color.Darkened(((k + i) % 3) * (twisted ? .10f : .04f)));
            }
        for (int i = 0; i < sides; i++)
        {
            int j = (i + 1) % sides;
            Triangle(s, points[0], rings[0][j], rings[0][i], color);
            Triangle(s, points[points.Count - 1], rings[rings.Length - 1][i], rings[rings.Length - 1][j], color);
        }
    }

    private static void Rock(SurfaceTool s, Vector3 position, Vector3 size, Color color, int seed)
    {
        var random = new Random(seed);
        const int sides = 7;
        var bottom = new Vector3[sides]; var middle = new Vector3[sides]; var top = new Vector3[sides];
        for (int i = 0; i < sides; i++)
        {
            float a = i * Mathf.Tau / sides;
            float r = .80f + (float)random.NextDouble() * .30f;
            var offset = new Vector3(Mathf.Cos(a) * size.X * r, 0, Mathf.Sin(a) * size.Z * r);
            bottom[i] = position + offset * .67f;
            middle[i] = position + offset + Vector3.Up * size.Y * (.30f + (float)random.NextDouble() * .22f);
            top[i] = position + offset * (.45f + (float)random.NextDouble() * .30f) + Vector3.Up * size.Y * (.75f + (float)random.NextDouble() * .23f);
        }
        var peak = position + Vector3.Up * size.Y;
        for (int i = 0; i < sides; i++)
        {
            int j = (i + 1) % sides;
            Quad(s, bottom[i], bottom[j], middle[j], middle[i], color.Darkened(.18f + (i % 3) * .06f));
            Triangle(s, middle[i], middle[j], top[i], color.Lightened((i % 3) * .055f));
            Triangle(s, middle[j], top[j], top[i], color.Darkened((i % 4) * .07f));
            Triangle(s, top[i], top[j], peak, color.Lightened(.06f + (i % 3) * .055f));
            Triangle(s, position, bottom[j], bottom[i], color.Darkened(.25f));
        }
    }

    private static void Ingot(SurfaceTool s, Vector3 position, float width, float depth, float height, Color color, float angle)
    {
        var a = new Vector3[4]; var b = new Vector3[4];
        for (int i = 0; i < 4; i++)
        {
            float x = i == 0 || i == 3 ? -1 : 1, z = i < 2 ? -1 : 1;
            a[i] = position + new Vector3(x * width/2, 0, z * depth/2).Rotated(Vector3.Up, angle);
            b[i] = position + new Vector3(x * width*.40f, height, z * depth*.36f).Rotated(Vector3.Up, angle);
        }
        for (int i = 0; i < 4; i++)
        {
            int j = (i + 1) % 4;
            Quad(s, a[i], a[j], b[j], b[i], color.Darkened(.12f + i*.06f));
        }
        Quad(s, b[0], b[1], b[2], b[3], color.Lightened(.12f));
        Quad(s, a[3], a[2], a[1], a[0], color.Darkened(.25f));
    }

    private static void Hide(SurfaceTool s, Color color)
    {
        var outline = new Vector3[12];
        for (int i = 0; i < outline.Length; i++)
        {
            float a = i * Mathf.Tau / outline.Length;
            float r = i % 3 == 0 ? .78f : 1;
            outline[i] = new Vector3(Mathf.Cos(a) * .34f * r, .07f + Mathf.Sin(a * 3) * .035f, Mathf.Sin(a) * .25f * r);
        }
        var center = new Vector3(0, .14f, 0);
        for (int i = 0; i < outline.Length; i++)
        {
            int j = (i + 1) % outline.Length;
            var a = outline[i]; var b = outline[j];
            Triangle(s, center, a, b, color.Lightened((i % 4) * .055f));
            Quad(s, a, a - Vector3.Up*.025f, b - Vector3.Up*.025f, b, color.Darkened(.28f));
            Triangle(s, center - Vector3.Up*.025f, b - Vector3.Up*.025f, a - Vector3.Up*.025f, color.Darkened(.18f));
        }
    }
}
