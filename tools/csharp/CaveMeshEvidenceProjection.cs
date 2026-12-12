using Godot;
using System;
using System.IO;
using A = Godot.Collections.Array;
using D = Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

/// <summary>
/// Bounded software projection of exact cave triangles. This is diagnostic
/// geometry evidence, not a screenshot of the game renderer or its lighting.
/// A fixed depth buffer permits complete-region views without retaining the
/// complete region mesh or a dense underground voxel array in memory.
/// </summary>
internal sealed class CaveMeshEvidenceProjection
{
    private readonly int pixels;
    private readonly float[] depth;
    private readonly byte[] rgb;
    private readonly Vector3 origin, right, up, towardCamera;
    private readonly Vector2 centre;
    private readonly float scale;
    private readonly string label;
    private long triangles;

    internal CaveMeshEvidenceProjection(Aabb bounds, Vector3 rightAxis, Vector3 upAxis,
        Vector3 depthAxis, string view, int resolution = 1536)
    {
        pixels = Math.Clamp(resolution, 256, 2048); label = view;
        origin = bounds.GetCenter(); right = rightAxis.Normalized();
        up = upAxis.Normalized(); towardCamera = depthAxis.Normalized();
        depth = new float[pixels * pixels]; rgb = new byte[pixels * pixels * 3];
        Array.Fill(depth, float.NegativeInfinity);
        for (int i = 0; i < rgb.Length; i += 3) { rgb[i] = 242; rgb[i + 1] = 243; rgb[i + 2] = 244; }
        var minimum = Vector2.One * float.PositiveInfinity;
        var maximum = Vector2.One * float.NegativeInfinity;
        for (int z = 0; z < 2; z++)
        for (int y = 0; y < 2; y++)
        for (int x = 0; x < 2; x++)
        {
            var point = bounds.Position + bounds.Size * new Vector3(x, y, z) - origin;
            var projected = new Vector2(point.Dot(right), -point.Dot(up));
            minimum = minimum.Min(projected); maximum = maximum.Max(projected);
        }
        centre = (minimum + maximum) * .5f;
        var extent = maximum - minimum;
        scale = Math.Min((pixels - 48) / Math.Max(1, extent.X), (pixels - 48) / Math.Max(1, extent.Y));
    }

    private Vector3 Project(Vector3 point)
    {
        var p = point - origin;
        return new Vector3((p.Dot(right) - centre.X) * scale + pixels * .5f,
            (-p.Dot(up) - centre.Y) * scale + pixels * .5f, p.Dot(towardCamera));
    }

    internal void Triangle(Vector3 a, Vector3 b, Vector3 c, Vector3 normal)
    {
        triangles++;
        var p = Project(a); var q = Project(b); var r = Project(c);
        float area = (q.X - p.X) * (r.Y - p.Y) - (q.Y - p.Y) * (r.X - p.X);
        if (Math.Abs(area) < .000001f) return;
        int minX = Math.Max(0, (int)MathF.Floor(Math.Min(p.X, Math.Min(q.X, r.X))));
        int maxX = Math.Min(pixels - 1, (int)MathF.Ceiling(Math.Max(p.X, Math.Max(q.X, r.X))));
        int minY = Math.Max(0, (int)MathF.Floor(Math.Min(p.Y, Math.Min(q.Y, r.Y))));
        int maxY = Math.Min(pixels - 1, (int)MathF.Ceiling(Math.Max(p.Y, Math.Max(q.Y, r.Y))));
        normal = normal.Normalized();
        var light = (towardCamera * .6f + up * .7f - right * .35f).Normalized();
        // Shade the exterior of the excavated air volume; mesh normals
        // normally face into the cave. This is a solid void-volume view.
        float lit=Math.Clamp(.25f+.63f*Math.Abs(normal.Dot(light))+.12f*Math.Abs(normal.Y),0,1);
        byte grey=(byte)Math.Clamp(lit*235,0,255);
        float inverse = 1 / area;
        for (int y = minY; y <= maxY; y++)
        for (int x = minX; x <= maxX; x++)
        {
            float px = x + .5f, py = y + .5f;
            float u = ((q.X - px) * (r.Y - py) - (q.Y - py) * (r.X - px)) * inverse;
            float v = ((r.X - px) * (p.Y - py) - (r.Y - py) * (p.X - px)) * inverse;
            float w = 1 - u - v;
            if (u < -.00001f || v < -.00001f || w < -.00001f) continue;
            int index = y * pixels + x; float z = u * p.Z + v * q.Z + w * r.Z;
            if (z <= depth[index]) continue;
            depth[index] = z; int color = index * 3;
            rgb[color]=(byte)Math.Min(255,grey*1.04f);
            rgb[color+1]=(byte)(grey*.96f);rgb[color+2]=(byte)(grey*.83f);
        }
    }

    internal D Save(string path)
    {
        using var image = Image.CreateFromData(pixels, pixels, false, Image.Format.Rgb8, rgb);
        if (image.SavePng(path) != Error.Ok) throw new IOException("Failed to save exact-mesh projection: " + path);
        A Vec(Vector3 v) => new() { v.X, v.Y, v.Z };
        return new D { ["file"] = Path.GetFileName(path), ["view"] = label, ["pixels"] = pixels,
            ["world_origin"] = Vec(origin), ["right_axis"] = Vec(right), ["up_axis"] = Vec(up),
            ["toward_camera"] = Vec(towardCamera), ["pixels_per_metre"] = scale,
            ["triangles_submitted"] = triangles, ["depth_buffered"] = true,
            ["scope"] = "Offline orthographic projection of every submitted actual 2m triangle; neutral two-sided shading. Not an in-game screenshot or a game-lighting test." };
    }
}
