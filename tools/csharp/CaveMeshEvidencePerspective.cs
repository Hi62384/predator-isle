using Godot;
using System;
using System.IO;
using A = Godot.Collections.Array;
using D = Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

/// <summary>
/// Exact perspective visibility of exported production triangles. Near-plane
/// clipping and reciprocal-depth interpolation avoid painter-sort artifacts
/// where sloping cave walls or thin retained beds overlap in an image.
/// This diagnostic renderer does not simulate game lighting or frame pacing.
/// </summary>
internal sealed class CaveMeshEvidencePerspective
{
    private const float Near = .15f;
    private readonly int width, height;
    private readonly Vector3 eye, right, up, forward;
    private readonly float focal;
    private readonly float[] depth;
    private readonly byte[] rgb;
    private readonly string label;
    private readonly bool inspectionLighting;
    private long submitted, rasterized;

    internal CaveMeshEvidencePerspective(Vector3 cameraEye, Vector3 direction, string view,
        int imageWidth = 1020, int imageHeight = 670,bool inspectionLighting=false)
    {
        eye = cameraEye; forward = direction.Normalized(); label = view;this.inspectionLighting=inspectionLighting;
        if (!eye.IsFinite() || !forward.IsFinite() || forward.LengthSquared() < .9f)
            throw new ArgumentException("Invalid evidence camera");
        width = Math.Clamp(imageWidth, 256, 2048); height = Math.Clamp(imageHeight, 256, 2048);
        right = forward.Cross(Math.Abs(forward.Y) > .97f ? Vector3.Back : Vector3.Up).Normalized();
        up = right.Cross(forward);
        focal = width / (2 * MathF.Tan(80 * MathF.PI / 360));
        depth = new float[width * height]; rgb = new byte[width * height * 3];
        for (int i = 0; i < rgb.Length; i += 3) { rgb[i] = 220; rgb[i + 1] = 227; rgb[i + 2] = 235; }
    }

    private Vector3 Camera(Vector3 world)
    {
        var offset = world - eye;
        return new Vector3(offset.Dot(right), offset.Dot(up), offset.Dot(forward));
    }

    internal void Triangle(Vector3 a, Vector3 b, Vector3 c, Vector3 normal)
    {
        submitted++;
        Span<Vector3> input = stackalloc Vector3[3] { Camera(a), Camera(b), Camera(c) };
        if (input[0].Z < Near && input[1].Z < Near && input[2].Z < Near) return;
        var towardEye = eye - (a + b + c) / 3;
        float distance = towardEye.Length();
        normal = normal.Normalized();
        float lighting = Math.Clamp(.22f + .66f * Math.Abs(normal.Dot(towardEye.Normalized())) +
            .08f * Math.Abs(normal.Y), 0, 1);
        float fog = Math.Clamp(distance / 400, 0, .35f);
        if(inspectionLighting)
        {
            // Keep dark distant surfaces distinguishable, without altering
            // the geometry, depth or collision-source triangle positions.
            var key=(towardEye.Normalized()*.55f+Vector3.Up*.45f-right*.25f).Normalized();
            lighting=.34f+.56f*Math.Abs(normal.Dot(key))+.10f*Math.Abs(normal.Y);
            fog=Math.Clamp(distance/180,0,.16f);
        }
        byte grey = (byte)Math.Clamp(lighting * 230 * (1 - fog) + 170 * fog, 0, 255);
        Span<Vector3> clipped = stackalloc Vector3[4];
        int count = 0;
        for (int i = 0; i < 3; i++)
        {
            var previous = input[(i + 2) % 3]; var current = input[i];
            bool previousInside = previous.Z >= Near, currentInside = current.Z >= Near;
            if (previousInside != currentInside)
                clipped[count++] = previous.Lerp(current, (Near - previous.Z) / (current.Z - previous.Z));
            if (currentInside) clipped[count++] = current;
        }
        for (int i = 1; i + 1 < count; i++) Raster(clipped[0], clipped[i], clipped[i + 1], grey);
    }

    private Vector3 Project(Vector3 point) => new(point.X / point.Z * focal + width * .5f,
        -point.Y / point.Z * focal + height * .5f, 1 / point.Z);

    private void Raster(Vector3 a, Vector3 b, Vector3 c, byte grey)
    {
        var p = Project(a); var q = Project(b); var r = Project(c);
        float area = (q.X - p.X) * (r.Y - p.Y) - (q.Y - p.Y) * (r.X - p.X);
        if (Math.Abs(area) < .000001f) return;
        int minX = Math.Max(0, (int)MathF.Floor(Math.Min(p.X, Math.Min(q.X, r.X))));
        int maxX = Math.Min(width - 1, (int)MathF.Ceiling(Math.Max(p.X, Math.Max(q.X, r.X))));
        int minY = Math.Max(0, (int)MathF.Floor(Math.Min(p.Y, Math.Min(q.Y, r.Y))));
        int maxY = Math.Min(height - 1, (int)MathF.Ceiling(Math.Max(p.Y, Math.Max(q.Y, r.Y))));
        if (minX > maxX || minY > maxY) return;
        rasterized++;
        float inverse = 1 / area;
        for (int y = minY; y <= maxY; y++)
        for (int x = minX; x <= maxX; x++)
        {
            float px = x + .5f, py = y + .5f;
            float u = ((q.X - px) * (r.Y - py) - (q.Y - py) * (r.X - px)) * inverse;
            float v = ((r.X - px) * (p.Y - py) - (r.Y - py) * (p.X - px)) * inverse;
            float w = 1 - u - v;
            if (u < -.00001f || v < -.00001f || w < -.00001f) continue;
            int pixel = y * width + x;
            float reciprocal = u * p.Z + v * q.Z + w * r.Z;
            if (reciprocal <= depth[pixel]) continue;
            depth[pixel] = reciprocal; int color = pixel * 3;
            rgb[color] = rgb[color + 1] = rgb[color + 2] = grey;
        }
    }

    internal D Save(string path)
    {
        using var image = Image.CreateFromData(width, height, false, Image.Format.Rgb8, rgb);
        if (image.SavePng(path) != Error.Ok) throw new IOException("Cannot save mesh perspective " + path);
        A Vec(Vector3 v) => new() { v.X, v.Y, v.Z };
        return new D { ["file"] = Path.GetFileName(path), ["view"] = label, ["eye"] = Vec(eye),
            ["forward"] = Vec(forward), ["width"] = width, ["height"] = height,
            ["horizontal_fov_degrees"] = 80, ["near_plane_metres"] = Near,
            ["submitted_triangles"] = submitted, ["rasterized_triangles"] = rasterized,
            ["depth_buffered"] = true, ["scope"] = "Offline exact-mesh perspective with near-plane clipping and reciprocal-depth visibility; neutral two-sided diagnostic light. Not an in-game screenshot or a frame-pacing measurement." };
    }
}
