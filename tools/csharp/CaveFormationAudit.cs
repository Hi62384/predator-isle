using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using PredatorIsle.Caves;
using A = Godot.Collections.Array;
using D = Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

/// <summary>Measures the canonical natural field at fixed geological columns.
/// This is a diagnostic, not a navigation or morphology acceptance substitute.
/// Empty, steep and unsupported columns remain in the report.</summary>
internal static class CaveFormationAudit
{
    internal static D Measure(CaveField compiled, D region, long seed)
    {
        // Strip derived access/support before measuring the geology that was
        // actually available to traversal. Biome fixtures and original maps
        // remain untouched; this independently compiled field is temporary.
        var naturalRegion = region.Duplicate(); naturalRegion["edges"] = new A();
        using var field = new CaveField { maximum_depth = compiled.maximum_depth,
            minimum_roof = compiled.minimum_roof };
        if (!field.compile(new A { naturalRegion }, compiled.height))
            throw new InvalidOperationException("Formation audit could not compile the natural field");
        var raw = region["geological_volumes"].AsGodotArray();
        var rows = new A(); var shallow = new A();
        var nodes = region["nodes"].AsGodotArray().Select(v => v.AsGodotDictionary()).ToArray();
        var edges = region["edges"].AsGodotArray().Select(v => v.AsGodotDictionary()).ToArray();
        bool Walking(D n) => n.TryGetValue("walking_anchor", out var value) && value.AsBool();
        bool Entrance(D e) => e.TryGetValue("entrance", out var value) && value.AsBool();
        var all = raw.Select((value, index) => (Index: index, Value: value.AsGodotDictionary())).ToArray();
        Vector3 Center(D value) => (value["a"].AsVector3() + value["b"].AsVector3()) * .5f;
        double EnvelopeCover(D v)
        {
            var a = v["a"].AsVector3(); var b = v["b"].AsVector3();
            return field.ground_height(Center(v)) - Math.Max(a.Y, b.Y) - v["height"].AsDouble();
        }
        int count = Math.Min(84, raw.Count);
        var selected = new SortedSet<int>();
        for (int ordinal = 0; ordinal < count; ordinal++) selected.Add(ordinal * raw.Count / count);
        foreach (int index in selected) rows.Add(Column(field, all[index].Value, index, Center(all[index].Value), seed));
        foreach (var entry in all.OrderBy(v => EnvelopeCover(v.Value)).ThenBy(v => v.Index).Take(24))
        {
            var v = entry.Value; var a = v["a"].AsVector3(); var b = v["b"].AsVector3();
            var center = (a + b) * .5f; var axis = new Vector2(b.X - a.X, b.Z - a.Z).Normalized();
            if (axis.LengthSquared() < .01f) axis = Vector2.Right;
            var side = axis.Orthogonal() * (v["radius"].AsSingle() * .65f);
            foreach (var point in new[] { a, center, b, center + new Vector3(side.X, 0, side.Y),
                center - new Vector3(side.X, 0, side.Y) })
                shallow.Add(Column(field, v, entry.Index, point, seed));
        }
        return new D { ["schema"] = "canonical-geological-floor-audit-v2", ["geological_volumes"] = raw.Count,
            ["world_stratigraphy"] = field.StratigraphyEnabled,
            ["landmarks"] = nodes.Length, ["walking_anchors"] = nodes.Count(Walking),
            ["natural_walking_edges"] = edges.Count(e => !Entrance(e)), ["entrance_edges"] = edges.Count(Entrance),
            ["sample_schedule"] = "Up to84 evenly spaced geological-volume centre columns, then5 fixed columns for each of24 shallowest conservative volume envelopes; duplicates are retained with provenance",
            ["natural_field"] = "Derived route/access/support edges removed before compilation; same terrain, geology, profiles, warp and depth constraints",
            ["ordinary_columns"] = rows, ["shallow_columns"] = shallow,
            ["ordinary_summary"] = Summary(rows), ["shallow_summary"] = Summary(shallow) };
    }

    private static D Column(CaveField field, D volume, int index, Vector3 probe, long seed)
    {
        var a = volume["a"].AsVector3(); var b = volume["b"].AsVector3();
        float radius = volume["radius"].AsSingle(), height = volume["height"].AsSingle();
        double surface = field.ground_height(probe);
        float lower = Math.Max((float)CaveDepthLimit.LowerFloor(surface, field.maximum_depth) - 2,
            Math.Min(a.Y, b.Y) - height - CaveGeologicalSurface.AxisBound - 12);
        float upper = Math.Min((float)(surface - field.minimum_roof),
            Math.Max(a.Y, b.Y) + height + CaveGeologicalSurface.AxisBound + 12);
        var row = new D { ["volume"] = index, ["column"] = Vec(probe), ["surface_y"] = surface,
            ["axis_grade"] = GradeOfAxis(b - a), ["envelope_roof_cover"] = surface - Math.Max(a.Y, b.Y) - height,
            ["search_y"] = new A { lower, upper }, ["floor_found"] = false, ["supported_anchor"] = false };
        var levels = new A();
        foreach (var point in CaveGeologicalNavigation.Floors(field, new Vector2(probe.X, probe.Z), lower, upper, 8))
            levels.Add(new D { ["floor"] = Vec(point), ["depth"] = surface - point.Y,
                ["grade"] = GradeOfNormal(Gradient(field, point)),
                ["world_material_distance"] = field.StratigraphyEnabled ?
                    CaveStratigraphy.RetainedDistance(point, field.GeologicalSeed) : -32f });
        row["natural_floor_levels"] = levels;
        if (!CaveGeologicalNavigation.Floor(field, new Vector2(probe.X, probe.Z), lower, upper, 8,
            upper - 8, out var floor)) return row;
        row["floor_found"] = true; row["floor"] = Vec(floor); row["floor_depth"] = surface - floor.Y;
        row["floor_signed_distance"] = field.sample(floor);
        var normal = Gradient(field, floor); row["floor_normal"] = Vec(normal); row["floor_grade"] = GradeOfNormal(normal);
        var rock = CaveGeology.At(floor, seed); row["world_material_bed_normal"] = Vec(rock.BedNormal);
        row["world_material_bed_grade"] = GradeOfNormal(rock.BedNormal);
        row["floor_alignment_world_material"] = Math.Abs(normal.Dot(rock.BedNormal));
        row["world_flow_grade"] = GradeOfAxis(rock.Grain);
        bool supported = CaveGeologicalEntrance.FloorAnchor(field, new Vector2(probe.X, probe.Z), lower, upper,
            4, 8, out var anchor, out _);
        row["supported_anchor"] = supported;
        if (supported) { row["anchor"] = Vec(anchor); row["anchor_depth"] = surface - anchor.Y; }
        float ceiling = floor.Y + 8;
        double current = field.sample(new Vector3(floor.X, ceiling, floor.Z));
        if (current < 0)
            while (ceiling + 1.5f < surface && current < 0)
            { ceiling += 1.5f; current = field.sample(new Vector3(floor.X, ceiling, floor.Z)); }
        if (current >= 0)
        {
            float low = ceiling - 1.5f, high = ceiling;
            for (int i = 0; i < 12; i++)
            {
                float middle = (low + high) * .5f;
                if (field.sample(new Vector3(floor.X, middle, floor.Z)) < 0) low = middle; else high = middle;
            }
            row["ceiling_y"] = (low + high) * .5f; row["ceiling_cover"] = surface - (low + high) * .5f;
            row["vertical_clearance"] = (low + high) * .5f - floor.Y;
        }
        field.SampleWithController(floor, out int controller); row["controller"] = controller;
        int feature = controller / 2;
        if (controller >= 0 && feature < field.Kinds.Count)
        {
            row["controller_kind"] = field.Kinds[feature];
            row["controller_axis_grade"] = GradeOfAxis(field.Ends[feature] - field.Begins[feature]);
            var shape = field.GeologicalSections[feature];
            if (shape.Enabled)
            {
                var size = field.Dimensions[feature]; var scale = new Vector3(size.X, size.Y, size.X);
                var axis = (field.Ends[feature] - field.Begins[feature]) / scale;
                var bed = (shape.BedNormal / scale).Normalized();
                var projected = shape.BedNormal - axis * (shape.BedNormal.Dot(axis) / Math.Max(axis.LengthSquared(), .000001f));
                var effective = (projected / scale).Normalized();
                row["section_world_bed_grade"] = GradeOfNormal(bed);
                row["interior_axis_relative_bed_grade"] = GradeOfNormal(effective);
                row["floor_alignment_world_bed"] = Math.Abs(normal.Dot(bed));
                row["floor_alignment_axis_relative_bed"] = Math.Abs(normal.Dot(effective));
            }
        }
        return row;
    }

    private static Vector3 Gradient(CaveField f, Vector3 p)
    {
        const float step = .5f;
        return new Vector3((float)(f.sample(p + Vector3.Right * step) - f.sample(p - Vector3.Right * step)),
            (float)(f.sample(p + Vector3.Up * step) - f.sample(p - Vector3.Up * step)),
            (float)(f.sample(p + Vector3.Back * step) - f.sample(p - Vector3.Back * step))).Normalized();
    }
    private static double GradeOfAxis(Vector3 axis) => Math.Min(10000, Math.Abs(axis.Y) /
        Math.Max(.0001, new Vector2(axis.X, axis.Z).Length()));
    private static double GradeOfNormal(Vector3 normal) => Math.Min(10000,
        new Vector2(normal.X, normal.Z).Length() / Math.Max(.0001, Math.Abs(normal.Y)));
    private static A Vec(Vector3 p) => new() { p.X, p.Y, p.Z };
    private static D Summary(A source)
    {
        var rows = source.Select(v => v.AsGodotDictionary()).ToArray();
        var summary = new D { ["columns"] = rows.Length,
            ["floors"] = rows.Count(r => r["floor_found"].AsBool()),
            ["supported_anchors"] = rows.Count(r => r["supported_anchor"].AsBool()),
            ["columns_with_multiple_floors"] = rows.Count(r => r["natural_floor_levels"].AsGodotArray().Count > 1),
            ["natural_floor_levels"] = rows.Sum(r => r["natural_floor_levels"].AsGodotArray().Count),
            ["floors_grade_at_most_0_2"] = rows.Count(r => r.TryGetValue("floor_grade", out var g) && g.AsDouble() <= .2) };
        foreach (string key in new[] { "floor_depth", "ceiling_cover", "vertical_clearance", "floor_grade", "axis_grade",
            "world_material_bed_grade", "world_flow_grade", "controller_axis_grade", "section_world_bed_grade",
            "interior_axis_relative_bed_grade", "floor_alignment_world_bed", "floor_alignment_axis_relative_bed",
            "floor_alignment_world_material" })
        {
            var values = rows.Where(r => r.ContainsKey(key)).Select(r => r[key].AsDouble()).Where(double.IsFinite).Order().ToArray();
            if (values.Length == 0) continue;
            double P(double fraction) => values[(int)Math.Round((values.Length - 1) * fraction)];
            summary[key] = new D { ["count"] = values.Length, ["minimum"] = values[0], ["p10"] = P(.1),
                ["median"] = P(.5), ["p90"] = P(.9), ["maximum"] = values[^1] };
        }
        return summary;
    }
}
