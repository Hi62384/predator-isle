using Godot;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using PredatorIsle.Caves;
using PredatorIsle.Terrain;
using A = Godot.Collections.Array;
using D = Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

/// <summary>
/// Exports actual production-resolution cave triangles and scalar cross-sections
/// for offline geometry inspection. No screenshot or live-game acceptance is
/// implied. The fixed sequence includes rejected and empty cases in its report.
/// </summary>
public partial class CaveMeshEvidenceExport : Node
{
    private readonly A cases = new(), failures = new();
    private string output = "user://cave-mesh-evidence", revision = "unspecified";
    private int start, count = 1, maximumCells = 27;
    private bool world, interior, surveySchedule, allCells, projectionOnly;
    private long? explicitSeed;
    private Vector2I? explicitRegion;
    private Vector3? explicitAnchor;
    private TerrainBenchmarkResources? sourceResources;
    private Resource? sourceTerrain, sourceCaves;
    private static readonly Vector2I[] Regions = { new(0, 0), new(1, 0), new(-1, 1), new(0, -1) };

    public override async void _Ready()
    {
        try
        {
            foreach (string arg in OS.GetCmdlineUserArgs())
            {
                if (arg == "world") world = true;
                else if (arg == "interior") interior = true;
                else if (arg == "survey-schedule") surveySchedule = true;
                else if (arg == "all-cells") allCells = true;
                else if (arg == "projection-only") projectionOnly = true;
                else if (arg.StartsWith("output=")) output = arg[7..];
                else if (arg.StartsWith("revision=")) revision = arg[9..];
                else if (arg.StartsWith("start=")) start = Math.Clamp(int.Parse(arg[6..]), 0, 100000);
                else if (arg.StartsWith("cases=")) count = Math.Clamp(int.Parse(arg[6..]), 1, 64);
                else if (arg.StartsWith("max-cells=")) maximumCells = Math.Clamp(int.Parse(arg[10..]), 1, 216);
                else if (arg.StartsWith("seed=")) explicitSeed = long.Parse(arg[5..], CultureInfo.InvariantCulture);
                else if (arg.StartsWith("region="))
                {
                    var p = arg[7..].Split(','); explicitRegion = new Vector2I(int.Parse(p[0]), int.Parse(p[1]));
                }
                else if (arg.StartsWith("anchor="))
                {
                    var p = arg[7..].Split(','); explicitAnchor = new Vector3(float.Parse(p[0], CultureInfo.InvariantCulture),
                        float.Parse(p[1], CultureInfo.InvariantCulture), float.Parse(p[2], CultureInfo.InvariantCulture));
                }
            }
            output = ProjectSettings.GlobalizePath(output); Directory.CreateDirectory(output);
            for (int index = start; index < start + count; index++)
            {
                ulong seedRank = CaveGeometryMetrics.Rank(index, 19, -7, 0x51a7c0de);
                ulong regionRank = CaveGeometryMetrics.Rank(index, -11, 31, 0x51a7c0de);
                long seed = explicitSeed ?? (surveySchedule ? (long)(seedRank & 0x7fffffff) : 17 + 104729L * index);
                var cell = explicitRegion ?? (surveySchedule ?
                    new Vector2I((int)(regionRank % 17) - 8, (int)((regionRank >> 16) % 17) - 8) : Regions[index % Regions.Length]);
                string id = $"{(world ? "world" : "synthetic")}{(interior ? "-interior" : "")}-{index:D3}-seed-{seed}-region-{cell.X}-{cell.Y}";
                var record = new D { ["id"] = id, ["index"] = index, ["seed"] = seed,
                    ["region"] = new A { cell.X, cell.Y }, ["world_terrain"] = world,
                    ["capture_mode"] = interior ? "supported-walking-interior" : "ordinary-void-geometry" };
                cases.Add(record);
                try
                {
                    if (world) Production(seed, cell, record); else Synthetic(seed, cell, record);
                }
                catch (Exception error)
                {
                    record["export_error"] = error.ToString(); failures.Add(id + ": " + error.Message);
                    GD.PrintErr(error);
                }
                // Flush metadata after every case so interrupted exports retain
                // their exact seed, location and completed payload identities.
                SaveReport();
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }
        }
        catch (Exception error) { failures.Add(error.ToString()); GD.PrintErr(error); }
        try { SaveReport(); } catch (Exception error) { GD.PrintErr(error); }
        // ResourceLoader caches these native resources across every case.
        // Keep both source graphs and their managed script wrappers alive
        // until the complete fixed cohort has finished using them.
        sourceResources?.Dispose();
        sourceResources = null; sourceTerrain = null; sourceCaves = null;
        GetTree().Quit(failures.Count == 0 ? 0 : 1);
    }

    private void SaveReport()
    {
        var report = new D { ["schema"] = "actual-cave-mesh-evidence-v1", ["revision"] = revision,
            ["schedule"] = surveySchedule ? "fixed-splitmix-coordinate-schedule-v1; identical seeds/regions to CaveGeometrySurvey" :
                "seed=17+104729*index; regions=(0,0),(1,0),(-1,1),(0,-1)",
            ["sampling"] = "Hash-selected geological-volume ordinal (legacy: seeded node ordinal); interior mode chooses nearest supported walking landmark; then nearest indexed chunks. No attractiveness ranking or retries. Interior views use all four fixed cardinal directions.",
            ["cases"] = cases, ["failures"] = failures, ["godot"] = Engine.GetVersionInfo()["string"],
            ["display_server"] = DisplayServer.GetName(), ["extraction_step_metres"] = 2,
            ["maximum_cells_per_case"] = maximumCells,
            ["all_indexed_region_cells"] = allCells,
            ["projection_only"] = projectionOnly,
            ["scope"] = "Bounded actual 2m production cave mesh extraction with production smoothing and 2m compiled-field slices. Offline renders are not in-game screenshots. This does not verify live physics, frame pacing, entrance flight, textures or lighting transitions. PLY faces reverse Godot clockwise indices to preserve the supplied normals in conventional CCW viewers." };
        File.WriteAllText(Path.Combine(output, "evidence.json"), Json.Stringify(report, "  "));
    }

    private void Synthetic(long seed, Vector2I cell, D record)
    {
        // A fixed flat overburden makes geometric differences legible. The
        // production option below uses the actual terrain and biome pipeline.
        var surface = Callable.From<double, double, double>((x, z) => 120);
        var water = Callable.From<double, double, double>((x, z) => -2000);
        using var network = new CaveNetwork { activity = .82, EntrancesPerRegion = 3,
            geological_morphology = true, chamber_variety = true };
        network.configure(surface, water, seed, -1000);
        var clock = Stopwatch.StartNew(); var region = network.region(cell);
        record["generation_ms"] = clock.Elapsed.TotalMilliseconds;
        if (!Admitted(region, record)) return;
        using var field = new CaveField { maximum_depth = -1000, minimum_roof = network.minimum_roof };
        if (!field.compile(new A { region }, surface)) throw new InvalidOperationException("Generated region did not compile");
        Extract(field, region, seed, cell, record);
    }

    private void Production(long seed, Vector2I cell, D record)
    {
        sourceResources ??= new TerrainBenchmarkResources();
        var terrain = sourceTerrain ??= sourceResources.Retain(GD.Load<Resource>("res://config/world/terrain_settings.tres"));
        var caves = sourceCaves ??= sourceResources.Retain(GD.Load<Resource>("res://config/caves/cave_settings.tres"));
        using var work = new CaveWorkload();
        if (!work.configure(terrain, caves, seed, 0)) throw new InvalidOperationException("Production configuration rejected");
        var clock = Stopwatch.StartNew(); var region = work.network.region(cell);
        record["generation_ms"] = clock.Elapsed.TotalMilliseconds;
        if (!Admitted(region, record)) return;
        var bundle = new D { ["cell"] = cell, ["regions"] = new A { region }, ["connections"] = new A(), ["local_only"] = true };
        if (!work.use_bundle(bundle) || work.field is not CaveField field) throw new InvalidOperationException("Production field rejected");
        if (field is PortalCaveField portal) portal.include_surface_air = false;
        Extract(field, region, seed, cell, record);
    }

    private static bool Admitted(D region, D record)
    {
        record["valid"] = region["valid"];
        record["reason"] = region.TryGetValue("reason", out var reason) ? reason : "";
        if (!region["valid"].AsBool()) { GD.Print("CAVE_MESH_EVIDENCE rejected " + record["id"]); return false; }
        record["geology_first"] = region.TryGetValue("geology_first", out var geological) && geological.AsBool();
        record["entrances"] = region["entrances"].AsGodotArray().Count;
        return true;
    }

    private void Extract(CaveField field, D region, long seed, Vector2I cell, D record)
    {
        var volumes = region.TryGetValue("geological_volumes", out var raw) ? raw.AsGodotArray() : new A();
        record["geological_volumes"] = volumes.Count;
        record["geological_remnants"] = region.TryGetValue("geological_remnants", out var remnantRaw) ? remnantRaw.AsGodotArray().Count : 0;
        Vector3 anchor;
        if (explicitAnchor.HasValue) anchor = explicitAnchor.Value;
        else if (volumes.Count > 0)
        {
            ulong rank = CaveGeometryMetrics.Rank(cell.X, cell.Y, (int)record["index"].AsInt32(), seed);
            int ordinal = (int)(rank % (ulong)volumes.Count);
            var v = volumes[ordinal].AsGodotDictionary();
            anchor = (v["a"].AsVector3() + v["b"].AsVector3()) * .5f;
            record["selected_volume_ordinal"] = ordinal;
        }
        else
        {
            var nodes = region["nodes"].AsGodotArray().Select(v => v.AsGodotDictionary())
                .Where(v => v["level"].AsInt32() >= 0).ToArray();
            if (nodes.Length == 0) throw new InvalidOperationException("No geometric sampling anchor exists");
            int ordinal = (int)(CaveGeometryMetrics.Rank(cell.X, cell.Y, 0, seed) % (ulong)nodes.Length);
            anchor = nodes[ordinal]["point"].AsVector3() + Vector3.Up * 4;
            record["selected_legacy_node_ordinal"] = ordinal;
        }
        if (interior)
        {
            record["original_hash_anchor_world_metres"] = Vec(anchor);
            var landmarks = region["nodes"].AsGodotArray().Select(v => v.AsGodotDictionary())
                .Where(v => v["level"].AsInt32() >= 0)
                .OrderBy(v => v["point"].AsVector3().DistanceSquaredTo(anchor))
                .ThenBy(v => v["id"].AsString(), StringComparer.Ordinal);
            bool found = false;
            foreach (var landmark in landmarks)
            {
                var floor = landmark["point"].AsVector3();
                var eye = floor + Vector3.Up * 1.7f;
                if (field.sample(eye) >= -.2 || field.sample(floor - Vector3.Up * .2f) < 0 ||
                    field.sample(floor + Vector3.Up * .2f) >= 0) continue;
                anchor = eye; found = true;
                record["walking_anchor_id"] = landmark["id"];
                record["walking_anchor_mandatory"] = landmark.TryGetValue("mandatory", out var mandatory) && mandatory.AsBool();
                record["camera_eye_world_metres"] = Vec(eye);
                record["camera_eye_signed_distance"] = field.sample(eye);
                record["floor_support_signed_distance"] = field.sample(floor - Vector3.Up * .2f);
                record["camera_directions"] = new A { Vec(Vector3.Right), Vec(Vector3.Left), Vec(Vector3.Back), Vec(Vector3.Forward) };
                break;
            }
            record["supported_camera_found"] = found;
            if (!found)
            {
                record["reason"] = "No supported walking landmark passed canonical field checks; no interior view substituted";
                GD.Print("CAVE_MESH_EVIDENCE no supported camera " + record["id"]); return;
            }
        }
        record["anchor_world_metres"] = Vec(anchor);
        var keys = field.chunks.Keys.Select(v => v.AsVector3I()).ToArray();
        record["total_indexed_chunks"] = keys.Length;
        if (keys.Length == 0) throw new InvalidDataException("Admitted region produced no indexed field chunks");
        if (allCells && keys.Length > 8192) throw new InvalidDataException("Complete-region capture exceeds the explicit 8192-chunk export limit");
        var selected = allCells ? keys.OrderBy(k => k.X).ThenBy(k => k.Y).ThenBy(k => k.Z).ToArray() :
            keys.OrderBy(k => ((Vector3)k * 64 + Vector3.One * 32).DistanceSquaredTo(anchor))
                .ThenBy(k => k.X).ThenBy(k => k.Y).ThenBy(k => k.Z).Take(maximumCells).ToArray();
        record["complete_indexed_region_mesh"] = selected.Length == keys.Length;
        var selectedMin = selected.Select(k => (Vector3)k * 64).Aggregate(Vector3.One * float.PositiveInfinity, (a, b) => a.Min(b));
        var selectedMax = selected.Select(k => (Vector3)(k + Vector3I.One) * 64).Aggregate(Vector3.One * float.NegativeInfinity, (a, b) => a.Max(b));
        record["extraction_bounds"] = new A { Vec(selectedMin), Vec(selectedMax) };
        var box = new Aabb(selectedMin, selectedMax - selectedMin);
        var camera = new Vector3(.6f, .7f, .4f).Normalized();
        var rightAxis = new Vector3(camera.Z, 0, -camera.X).Normalized();
        var projections = projectionOnly ? new[] {
            new CaveMeshEvidenceProjection(box, Vector3.Right, Vector3.Back, Vector3.Up, "top"),
            new CaveMeshEvidenceProjection(box, Vector3.Right, Vector3.Up, Vector3.Forward, "side"),
            new CaveMeshEvidenceProjection(box, rightAxis, camera.Cross(rightAxis), camera, "oblique")
        } : Array.Empty<CaveMeshEvidenceProjection>();
        var chunks = new A(); int totalVertices = 0;
        string prefix = record["id"].AsString();
        string spoolPath = Path.Combine(output, prefix + ".vertices.tmp");
        double meshMilliseconds = 0;
        float minimumY = float.PositiveInfinity, maximumY = float.NegativeInfinity;
        var clock = Stopwatch.StartNew();
        using var mesher = new CaveMesher { SmoothSurface = true };
        using (var spool = new BinaryWriter(projectionOnly ? Stream.Null : File.Create(spoolPath)))
        foreach (var key in selected)
        {
            var meshClock = Stopwatch.StartNew();
            using var arrays = mesher.build(field, key, 2);
            meshMilliseconds += meshClock.Elapsed.TotalMilliseconds;
            int count = 0;
            if (arrays.Count > 0)
            {
                var points = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                var ns = arrays[(int)Mesh.ArrayType.Normal].AsVector3Array(); count = points.Length;
                if (points.Length != ns.Length || points.Length % 3 != 0) throw new InvalidDataException("Invalid production mesh arrays");
                if ((long)totalVertices + count > 60000000) throw new InvalidDataException("Capture exceeds the explicit 60-million-vertex export limit");
                for (int i = 0; i < points.Length; i++)
                {
                    var p = points[i] + (Vector3)key * 64;
                    if (!p.IsFinite() || !ns[i].IsFinite()) throw new InvalidDataException("Non-finite production mesh");
                    minimumY = Math.Min(minimumY, p.Y); maximumY = Math.Max(maximumY, p.Y);
                    if (!projectionOnly)
                    {
                        spool.Write(p.X); spool.Write(p.Y); spool.Write(p.Z);
                        spool.Write(ns[i].X); spool.Write(ns[i].Y); spool.Write(ns[i].Z);
                    }
                }
                if (projectionOnly)
                    for (int i = 0; i < count; i += 3)
                    {
                        var offset = (Vector3)key * 64; var normal = ns[i] + ns[i + 1] + ns[i + 2];
                        foreach (var projection in projections)
                            projection.Triangle(points[i] + offset, points[i + 1] + offset, points[i + 2] + offset, normal);
                    }
                totalVertices += count;
            }
            chunks.Add(new D { ["cell"] = new A { key.X, key.Y, key.Z }, ["vertices"] = count });
        }
        record["extraction_ms"] = clock.Elapsed.TotalMilliseconds; record["chunks"] = chunks;
        record["extraction_includes_export_projection"] = true;
        record["mesh_build_ms"] = meshMilliseconds;
        record["vertices"] = totalVertices; record["triangles"] = totalVertices / 3;
        if (totalVertices > 0) { record["mesh_minimum_world_y"] = minimumY; record["mesh_maximum_world_y"] = maximumY; }
        if (projectionOnly)
        {
            var rendered = new A(); int view = 0;
            foreach (var projection in projections) rendered.Add(projection.Save(Path.Combine(output, prefix + $"-projection-{view++}.png")));
            record["mesh_projections"] = rendered;
        }
        else
        {
            string meshPath = Path.Combine(output, prefix + ".ply");
            WritePly(meshPath, spoolPath, totalVertices); File.Delete(spoolPath);
            record["mesh"] = Path.GetFileName(meshPath);
        }
        // Entire regional slices preserve network context outside the bounded
        // 3-D extraction. Binary float distances remain available for review.
        float lower = Math.Max(-1016, keys.Min(k => k.Y) * 64f), upper = keys.Max(k => k.Y + 1) * 64f;
        var xzOrigin = new Vector2(cell.X * 1536f, cell.Y * 1536f);
        record["horizontal_slice"] = Slice(field, Path.Combine(output, prefix + "-horizontal.f32"),
            new Vector3(xzOrigin.X, anchor.Y, xzOrigin.Y), Vector3.Right, Vector3.Back, 769, 769);
        record["vertical_slice"] = Slice(field, Path.Combine(output, prefix + "-vertical.f32"),
            new Vector3(xzOrigin.X, lower, anchor.Z), Vector3.Right, Vector3.Up, 769,
            Math.Clamp((int)Math.Ceiling((upper - lower) / 2) + 1, 2, 2049));
        File.WriteAllText(Path.Combine(output, prefix + ".json"), Json.Stringify(record, "  "));
        GD.Print($"CAVE_MESH_EVIDENCE {prefix}: {totalVertices / 3} triangles, {selected.Length} cells, anchor {anchor}");
    }

    private static D Slice(CaveField field, string path, Vector3 origin, Vector3 u, Vector3 v, int columns, int rows)
    {
        int air = 0;
        using (var writer = new BinaryWriter(File.Create(path)))
            for (int row = 0; row < rows; row++)
            for (int column = 0; column < columns; column++)
            {
                float distance = (float)field.sample(origin + u * (column * 2) + v * (row * 2));
                if (!float.IsFinite(distance)) throw new InvalidDataException("Non-finite scalar slice");
                if (distance < 0) air++;
                writer.Write(distance);
            }
        return new D { ["file"] = Path.GetFileName(path), ["format"] = "little-endian-float32-row-major",
            ["origin"] = Vec(origin), ["u_axis"] = Vec(u), ["v_axis"] = Vec(v), ["columns"] = columns,
            ["rows"] = rows, ["step_metres"] = 2, ["air_samples"] = air };
    }

    private static A Vec(Vector3 p) => new() { p.X, p.Y, p.Z };

    private static void WritePly(string path, string spoolPath, int vertexCount)
    {
        using var writer = new BinaryWriter(File.Create(path));
        string header = "ply\nformat binary_little_endian 1.0\ncomment actual Godot CaveMesher 2m triangles; offline evidence\n" +
            $"element vertex {vertexCount}\nproperty float x\nproperty float y\nproperty float z\n" +
            "property float nx\nproperty float ny\nproperty float nz\n" +
            $"element face {vertexCount / 3}\nproperty list uchar int vertex_indices\nend_header\n";
        writer.Write(Encoding.ASCII.GetBytes(header));
        writer.Flush();
        using (var source = File.OpenRead(spoolPath)) source.CopyTo(writer.BaseStream);
        for (int i = 0; i < vertexCount; i += 3)
        { writer.Write((byte)3); writer.Write(i); writer.Write(i + 2); writer.Write(i + 1); }
    }
}
