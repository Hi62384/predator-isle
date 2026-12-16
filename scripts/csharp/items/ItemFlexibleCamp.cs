using System;
using System.Collections.Generic;
using System.Globalization;
using Godot;
using VariantArray = Godot.Collections.Array;
using VariantDictionary = Godot.Collections.Dictionary;

namespace PredatorIsle.ItemStudio;

public partial class ItemFlexibleCamp : RefCounted
{
    private readonly ItemSweepGeometry _sweep = new();

    public void Generate(Node3D root, VariantDictionary config, string id, Callable addPart)
    {
        using var parameters = config.TryGetValue("parameters", out var raw) ? raw.AsGodotDictionary() : new VariantDictionary();
        double length = Number(parameters, "length", 2);
        double width = Number(parameters, "width", 1.2);
        if (id == "bedroll")
            AddBedroll(root, length, width, addPart);
        else
            AddShelter(root, id, length, width, Number(parameters, "height", 1.1),
                (long)Number(config, "seed", 0), (int)Number(config, "lod", 1), addPart);
    }

    private void AddShelter(Node3D root, string id, double length, double width, double height, long seed, int lod, Callable addPart)
    {
        int rows = 16 + Math.Clamp(lod, 0, 2) * 4;
        const int columns = 12;
        double phase = seed % 100 * 0.17;
        float canopyWidth = new Vector2((float)(width * 0.5), (float)height).Length();
        using var canopy = new ItemProfileGeometry.TriangleSurface(smooth: true, measureArea: true);

        foreach (int side in new[] { -1, 1 })
        {
            for (int row = 0; row < rows; row++)
            {
                for (int column = 0; column < columns; column++)
                {
                    double u = (double)column / columns;
                    double v = (double)(column + 1) / columns;
                    double t = (double)row / rows;
                    double q = (double)(row + 1) / rows;
                    Vector3 a = Roof(side, u, t);
                    Vector3 b = Roof(side, u, q);
                    Vector3 c = Roof(side, v, q);
                    Vector3 d = Roof(side, v, t);
                    Vector2 ua = MetricUv(u, t, canopyWidth, (float)length);
                    Vector2 ub = MetricUv(u, q, canopyWidth, (float)length);
                    Vector2 uc = MetricUv(v, q, canopyWidth, (float)length);
                    Vector2 ud = MetricUv(v, t, canopyWidth, (float)length);
                    if (side < 0)
                        canopy.Quad(a, b, c, d, ua, ub, uc, ud, reverse: false);
                    else
                        canopy.Quad(d, c, b, a, ud, uc, ub, ua, reverse: false);
                }
            }
        }

        Cloth(addPart, canopy, "FabricCanopy");
        using var contacts = new VariantArray();
        foreach (double z in new[] { -length * 0.5, length * 0.5 })
        {
            Vector3 tip = Point(0, height, z);
            string name = Label(z);
            MeshInstance3D pole = Part(addPart, Tube(0.017, 12, Point(0, 0.005, z), tip),
                "SupportPole" + name, "fittings", "hardwood");
            contacts.Add(Contact("ridge_post_" + name, tip, pole.Name.ToString(), 0.001));
        }

        Part(addPart, Tube(0.013, 12, Point(0, height - 0.012, -length * 0.5 - 0.018),
            Point(0, height - 0.012, length * 0.5 + 0.018)), "RidgePole", "fittings", "hardwood");

        foreach (int side in new[] { -1, 1 })
        {
            Part(addPart, SampleTube(rows, 0.0028, 6, t => Roof(side, 1, t)), "CanopyHem" + Label(side));
            foreach (int endpoint in new[] { 0, 1 })
            {
                string suffix = Label(side) + Label(endpoint);
                Part(addPart, SampleTube(12, 0.003, 6, t => Roof(side, t, endpoint)), "CanopyEndSeam" + suffix);
                Vector3 corner = Roof(side, 1, endpoint);
                Vector3 stake = Point(corner.X + side * 0.34, 0.012, corner.Z + (endpoint > 0 ? 0.26 : -0.26));
                MeshInstance3D line = Part(addPart, SampleTube(12, 0.0035, 6, t =>
                {
                    Vector3 at = corner.Lerp(stake, (float)t);
                    at.Y -= (float)(0.010 * Math.Sin(t * Math.PI));
                    return at;
                }), "GuyLine" + suffix, "fittings");

                MeshInstance3D peg = Part(addPart, Tube(0.009, 10,
                    stake + Point(0, -0.012, 0), stake + Point(side * 0.018, 0.08, 0.015)),
                    "GroundPeg" + suffix, "fittings", "hardwood");
                contacts.Add(Contact("rope_cloth_" + line.Name, corner, "FabricCanopy", 0.001));
                contacts.Add(Contact("rope_peg_" + line.Name, stake, peg.Name.ToString(), 0.012));
            }
        }

        if (id == "tent")
        {
            foreach (int end in new[] { -1, 1 })
            {
                foreach (int side in new[] { -1, 1 })
                    AddCurtain(addPart, length, width, height, end, side);
            }
        }

        root.SetMeta("intended_contacts", contacts);

        Vector3 Roof(int side, double u, double t)
        {
            double across = Math.Sin(u * Math.PI);
            double along = Math.Sin(t * Math.PI);
            double sag = 0.040 * across * along + 0.020 * u * along;
            double folds = 0.006 * Math.Sin(u * Math.Tau * 3 + t * Math.Tau * 2 + phase) * across * along;
            return Point(side * width * 0.5 * u, height * (1 - u) + 0.08 * u - sag + folds, (t - 0.5) * length);
        }
    }

    private static void AddCurtain(Callable addPart, double length, double width, double height, int end, int side)
    {
        const int steps = 12;
        using var surface = new ItemProfileGeometry.TriangleSurface(smooth: true, measureArea: true);
        double inner = end > 0 ? side * 0.075 : -side * 0.020;
        for (int row = 0; row < steps; row++)
        {
            for (int column = 0; column < steps; column++)
            {
                double u = (double)column / steps;
                double v = (double)(column + 1) / steps;
                double t = (double)row / steps;
                double q = (double)(row + 1) / steps;
                surface.Quad(Curtain(u, t), Curtain(u, q), Curtain(v, q), Curtain(v, t),
                    Uv(u, t), Uv(u, q), Uv(v, q), Uv(v, t), reverse: false);
            }
        }

        Cloth(addPart, surface, "EntranceFlap" + Label(end) + Label(side));

        Vector2 Uv(double u, double v) => MetricUv(u, v, (float)(width * 0.5), (float)height);

        Vector3 Curtain(double u, double v) =>
            Point(Lerp(side * width * 0.5, inner, u) * (1 - v),
                0.08 + (height - 0.08) * v - 0.015 * Math.Sin(u * Math.PI) * Math.Sin(v * Math.PI),
                end * length * 0.5 + end * 0.018 * Math.Sin(u * Math.PI * 3) * Math.Sin(v * Math.PI));
    }

    private void AddBedroll(Node3D root, double length, double width, Callable addPart)
    {
        const int rows = 105;
        const int columns = 10;
        double radius = 0.11 + length * 0.015;
        double centerZ = -length * 0.28;
        double centerY = radius + 0.022;
        var path = new Vector3[rows];
        var normals = new Vector3[rows];
        var distance = new double[rows];
        for (int row = 0; row < rows; row++)
        {
            if (row < 25)
            {
                path[row] = Point(0, 0.022, Lerp(length * 0.5, centerZ, (double)row / 24));
                normals[row] = Vector3.Up;
            }
            else
            {
                double t = (double)(row - 24) / 80;
                double angle = -Math.Tau * 1.55 * t;
                double shellRadius = Lerp(radius, 0.035, t);
                path[row] = Point(0, centerY - shellRadius * Math.Cos(angle), centerZ + shellRadius * Math.Sin(angle));
                Vector3 tangent = path[row] - path[row - 1];
                normals[row] = new Vector3(0, -tangent.Z, tangent.Y).Normalized();
            }

            if (row > 0)
                distance[row] = distance[row - 1] + path[row - 1].DistanceTo(path[row]);
        }

        var grid = new Vector3[2, rows, columns + 1];
        using var fabric = new ItemProfileGeometry.TriangleSurface(smooth: true);
        for (int layer = 0; layer < 2; layer++)
        {
            for (int row = 0; row < rows; row++)
            {
                for (int column = 0; column <= columns; column++)
                {
                    double t = (double)column / columns;
                    double fold = 0.0025 * Math.Sin(t * Math.Tau * 3 + row * 0.25) * Math.Sin(t * Math.PI);
                    grid[layer, row, column] = path[row] + Point((t - 0.5) * width, 0, 0)
                        + normals[row] * (float)(fold - layer * 0.010);
                }
            }

            for (int row = 0; row + 1 < rows; row++)
            {
                for (int column = 0; column < columns; column++)
                {
                    Vector3 a = grid[layer, row, column];
                    Vector3 b = grid[layer, row + 1, column];
                    Vector3 c = grid[layer, row + 1, column + 1];
                    Vector3 d = grid[layer, row, column + 1];
                    Vector2 ua = Uv(column, row);
                    Vector2 ub = Uv(column, row + 1);
                    Vector2 uc = Uv(column + 1, row + 1);
                    Vector2 ud = Uv(column + 1, row);
                    if (layer == 0)
                        fabric.Quad(a, b, c, d, ua, ub, uc, ud, reverse: false);
                    else
                        fabric.Quad(d, c, b, a, ud, uc, ub, ua, reverse: false);
                }
            }
        }

        var border = new List<Vector2I>();
        for (int col = 0; col <= columns; col++)
            border.Add(new Vector2I(col, 0));
        for (int row = 1; row < rows; row++)
            border.Add(new Vector2I(columns, row));
        for (int col = columns - 1; col >= 0; col--)
            border.Add(new Vector2I(col, rows - 1));
        for (int row = rows - 2; row > 0; row--)
            border.Add(new Vector2I(0, row));

        for (int i = 0; i < border.Count; i++)
        {
            Vector2I a = border[i];
            Vector2I b = border[(i + 1) % border.Count];
            fabric.Quad(grid[0, b.Y, b.X], grid[1, b.Y, b.X], grid[1, a.Y, a.X], grid[0, a.Y, a.X],
                Vector2.Zero, Uv(0, rows - 1), Uv(columns, rows - 1), Uv(columns, 0), reverse: false);
        }

        const string body = "ContinuousRolledBlanketBody";
        MeshInstance3D blanket = Part(addPart, fabric.Commit(), body);
        blanket.SetMeta("volume_m3", distance[^1] * width * 0.003);
        blanket.SetMeta("visual_loft_thickness_m", 0.010);
        blanket.SetMeta("material_shell_thickness_m", 0.003);
        foreach (int side in new[] { 0, columns })
        {
            using var seam = new VariantArray();
            for (int row = 0; row < rows; row++)
                seam.Add(grid[0, row, side]);
            Part(addPart, _sweep.Tube(seam, 0.0022, 6), "BlanketEdgeSeam" + side.ToString(CultureInfo.InvariantCulture));
        }

        foreach (double x in new[] { -width * 0.28, width * 0.28 })
        {
            Part(addPart, SampleTube(20, 0.003, 6, t => Point(x + Math.Sin(t * Math.Tau) * 0.025, 0.026, length * 0.15 + t * 0.32)),
                "BlanketTieCord" + Label(x), "fittings");
        }

        root.SetMeta("intended_contacts", new VariantArray
        {
            Contact("blanket_spiral_continuity", Point(0, 0.022, centerZ), body, 0.003)
        });

        Vector2 Uv(int column, int row) => new((float)((double)(float)((double)column / columns) * width), (float)distance[row]);
    }

    private ArrayMesh Tube(double radius, int sides, params Vector3[] points)
    {
        using var path = new VariantArray();
        foreach (Vector3 point in points)
            path.Add(point);

        return _sweep.Tube(path, radius, sides);
    }

    private ArrayMesh SampleTube(int steps, double radius, int sides, Func<double, Vector3> sample)
    {
        using var path = new VariantArray();
        for (int i = 0; i <= steps; i++)
            path.Add(sample((double)i / steps));

        return _sweep.Tube(path, radius, sides);
    }

    private static void Cloth(Callable addPart, ItemProfileGeometry.TriangleSurface surface, string label)
    {
        MeshInstance3D node = Part(addPart, surface.Commit(), label);
        node.SetMeta("volume_m3", surface.Area * 0.0015);
        node.SetMeta("fabric_area_m2", surface.Area);
        var material = (BaseMaterial3D)node.MaterialOverride!.Duplicate();
        material.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
        node.MaterialOverride = material;
    }

    private static MeshInstance3D Part(Callable addPart, ArrayMesh mesh, string name, string slot = "body", string material = "") =>
        (MeshInstance3D)addPart.Call(mesh, name, slot, material).AsGodotObject()!;

    private static VariantDictionary Contact(string id, Vector3 point, string path, double gap) => new()
    {
        ["id"] = id,
        ["point"] = new VariantArray { point.X, point.Y, point.Z },
        ["target_path"] = path,
        ["max_gap_m"] = gap
    };

    private static double Number(VariantDictionary values, string key, double fallback) =>
        values.TryGetValue(key, out var value) ? value.AsDouble() : fallback;

    private static Vector2 MetricUv(double u, double v, float width, float height) => new((float)u * width, (float)v * height);
    private static Vector3 Point(double x, double y, double z) => new((float)x, (float)y, (float)z);
    private static double Lerp(double a, double b, double t) => a + (b - a) * t;
    private static string Label(double number) => number.ToString("0.0#############", CultureInfo.InvariantCulture);
}
