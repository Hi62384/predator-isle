using System;
using System.Globalization;
using Godot;
using VariantArray = Godot.Collections.Array;
using VariantDictionary = Godot.Collections.Dictionary;

namespace PredatorIsle.ItemStudio;

/// <summary>Constructs the static arrow and bolt models used by Item Studio.</summary>
public partial class ItemProjectileProfiles : RefCounted
{
    private readonly ItemProfileGeometry _profiles = new();
    private readonly ItemSweepGeometry _sweeps = new();

    public Node3D Generate(VariantDictionary config, GodotObject parts, bool bamboo, bool stone)
    {
        using var parameters = config.TryGetValue("parameters", out var values) ? values.AsGodotDictionary() : new VariantDictionary();
        using var components = config.TryGetValue("optional_components", out var optional) ? optional.AsGodotDictionary() : new VariantDictionary();
        int sides = 8 + (int)Number(config, "lod", 1) * 4;
        double length = Number(parameters, "length", 0.70);
        double radius = Number(parameters, "diameter", 0.008) * 0.5;
        double taper = Number(parameters, "shaft_taper", 0.07);
        double tipLength = Math.Min(0.08, length * 0.17);
        double shaftLength = length - tipLength;
        string style = parameters.TryGetValue("tip_shape", out var tipShape) ? tipShape.AsString() : "leaf";
        string profile = config["profile_id"].AsString();
        var root = new Node3D { Name = profile == "arrow" ? "Arrow" : "Bolt" };
        root.SetMeta("complete", true);
        root.SetMeta("external_game_prop_only", true);

        using var shaft = Sample(24, t => Ring(0.012 + t * (shaftLength - 0.012),
            radius * (1 - taper * t), radius * (1 - taper * t)));
        Part(Loft(shaft, sides), "TaperedProjectileShaft", "shaft", "hardwood");
        if (bamboo)
        {
            foreach (double position in new[] { 0.28, 0.64 })
            {
                double center = shaftLength * position;
                Part(LoftRings(12, RoundRing(center - 0.002, radius * 1.02),
                    RoundRing(center, radius * 1.10), RoundRing(center + 0.003, radius * 1.02)),
                    "CulmNode" + position.ToString(CultureInfo.InvariantCulture), "shaft", "bamboo");
            }
        }

        double width = radius * (style == "bodkin" ? 1.1 : style == "broadhead" ? 2.6 : 1.8);
        using var tip = Sample(16, t =>
        {
            double shape = style == "bodkin" ? (1 - t) * 0.70 + 0.04
                : Math.Pow(Math.Sin(t * Math.PI), style == "broadhead" ? 0.43 : 0.72);
            return Ring(shaftLength - 0.012 + t * (tipLength + 0.012),
                Math.Max(0.00025, width * shape), Math.Max(0.00025, radius * 0.52 * shape));
        });
        Part(Loft(tip, stone ? 4 : 8, crossPower: 1), "ShapedProjectilePoint", "tip", "steel");

        double fletchingSize = Number(parameters, "fletching_size", 0.065);
        int fletchingCount = (int)Number(parameters, "fletching_count", 3);
        long seed = (long)Number(config, "seed", 731);
        double curve = 0.05 * Math.Sin(seed * 0.43);
        var outline = new Vector2[2 * (sides + 1)];
        for (int step = 0; step <= sides; step++)
        {
            double t = (double)step / sides;
            double y = 0.03 + t * fletchingSize;
            outline[step] = new Vector2((float)(radius + 0.001 + fletchingSize * 0.27
                * Math.Pow(Math.Sin(t * Math.PI), 0.72) * (1 + curve)), (float)y);
            outline[outline.Length - 1 - step] = new Vector2((float)(radius - 0.0003), (float)y);
        }

        for (int index = 0; index < fletchingCount; index++)
        {
            MeshInstance3D fin = Part(_profiles.Profile(outline, 0.0008, 0.00015),
                "Fletching" + index.ToString(CultureInfo.InvariantCulture), "fletching", "hard_polymer");
            fin.Rotation = new Vector3(0, (float)(Math.Tau * index / fletchingCount), 0);
        }

        Part(LoftRings(12, RoundRing(0.006, radius * 1.10), RoundRing(0.022, radius * 1.02)),
            "NockShoulder", "nock", "bone");
        foreach (int side in new[] { -1, 1 })
        {
            var size = new Vector3((float)(radius * 0.65), 0.012f, (float)(radius * 1.7));
            MeshInstance3D cheek = Part(_profiles.RoundedBox(size, radius * 0.18),
                "NockCheek" + side.ToString(CultureInfo.InvariantCulture), "nock", "bone");
            cheek.Position = new Vector3((float)(side * radius * 0.70), 0.004f, 0);
        }

        if (Enabled(components, "shaft_reinforcement"))
        {
            Part(LoftRings(12, RoundRing(shaftLength - 0.035, radius * 1.05), RoundRing(shaftLength - 0.006, radius * 1.05)),
                "PointCollar", "shaft_reinforcement", "bronze");
        }

        if (Enabled(components, "wrapping"))
        {
            using var cord = Sample(64, t =>
            {
                double angle = Math.Tau * 8 * t;
                return Ring(Math.Cos(angle) * (radius + 0.0007), 0.024 + t * 0.018,
                    Math.Sin(angle) * (radius + 0.0007));
            });
            Part(_sweeps.Tube(cord, 0.0008, 5), "FletchingBinding", "wrapping", "sinew_cord");
        }

        root.SetMeta("sockets", new VariantArray());
        root.SetMeta("assemblies", new VariantDictionary
        {
            ["body"] = new VariantArray { "TaperedProjectileShaft", "ShapedProjectilePoint" },
            ["shaft"] = new VariantArray { "TaperedProjectileShaft" },
            ["tip"] = new VariantArray { "ShapedProjectilePoint" },
            ["nock"] = new VariantArray { "NockShoulder", "NockCheek-1", "NockCheek1" }
        });
        return root;

        MeshInstance3D Part(ArrayMesh mesh, string label, string slot, string fallback) =>
            (MeshInstance3D)parts.Call("add_part", root, mesh, label, config, slot, fallback).AsGodotObject()!;
    }

    private ArrayMesh Loft(VariantArray rings, int sides, double crossPower = 2) =>
        _profiles.Loft(rings, sides, 0, 0, 0, crossPower);

    private ArrayMesh LoftRings(int sides, params Vector3[] rings)
    {
        using var values = new VariantArray();
        foreach (Vector3 ring in rings)
            values.Add(ring);

        return Loft(values, sides);
    }

    private static VariantArray Sample(int subdivisions, Func<double, Vector3> sample)
    {
        var values = new VariantArray();
        for (int index = 0; index <= subdivisions; index++)
            values.Add(sample((double)index / subdivisions));

        return values;
    }

    private static bool Enabled(VariantDictionary values, string key) =>
        values.TryGetValue(key, out var value) && value.AsBool();

    private static double Number(VariantDictionary values, string key, double fallback) =>
        values.TryGetValue(key, out var value) ? value.AsDouble() : fallback;

    private static Vector3 Ring(double x, double y, double z) => new((float)x, (float)y, (float)z);

    private static Vector3 RoundRing(double height, double radius) => Ring(height, radius, radius);
}
