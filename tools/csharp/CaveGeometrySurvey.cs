using Godot;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using PredatorIsle.Caves;
using PredatorIsle.Terrain;
using A = Godot.Collections.Array;
using D = Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

/// <summary>
/// Reproducible, field-first quality survey. Run the identical measurement code
/// against the preserved baseline and candidate; rejected cases are retained.
/// This scene does not require a graphical renderer or alter persistent maps.
/// </summary>
public partial class CaveGeometrySurvey : Node
{
    private readonly A failures = new(), cases = new();
    private readonly List<double[]> descriptors = new();
    private int checks;
    private string output = "user://cave_geometry_survey.json";
    private bool extended, meshes = true;
    private int requested = 32, worldCases;
    private string baseline = "", revision = "unspecified";
    private string timingContext = "uncontrolled";
    private string phase = "instrument";
    private TerrainBenchmarkResources? worldSources;
    private Resource? worldTerrain, worldCaves;

    public override void _ExitTree()
    {
        worldSources?.Dispose();
        worldSources = null; worldTerrain = worldCaves = null;
    }

    public override async void _Ready()
    {
        var total = Stopwatch.StartNew();
        try
        {
            foreach (string arg in OS.GetCmdlineUserArgs())
            {
                if (arg == "extended") extended = true;
                else if (arg == "no-meshes") meshes = false;
                else if (arg.StartsWith("cases=")) requested = Math.Clamp(int.Parse(arg[6..]), 0, 256);
                else if (arg.StartsWith("actual-world=")) worldCases = Math.Clamp(int.Parse(arg[13..]), 0, 128);
                else if (arg.StartsWith("output=")) output = arg[7..];
                else if (arg.StartsWith("baseline=")) baseline = arg[9..];
                else if (arg.StartsWith("revision=")) revision = arg[9..];
                else if (arg == "quiet-cpu-window") timingContext = "coordinated_quiet_cpu_window";
            }
            CheckInstrument();
            for (int i = 0; i < requested; i++)
            {
                RunCase("synthetic", i, SyntheticCase);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }
            for (int i = 0; i < worldCases; i++)
            {
                RunCase("world", i, WorldCase);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }
        }
        catch (Exception error) { failures.Add(error.ToString()); GD.PushError(error.ToString()); }
        var report = new D
        {
            ["schema"] = CaveGeometryMetrics.Schema, ["revision"] = revision, ["utc"] = DateTime.UtcNow.ToString("O"),
            ["schedule"] = "fixed-splitmix-coordinate-schedule-v1", ["synthetic_cases_requested"] = requested,
            ["actual_world_cases_requested"] = worldCases, ["extended"] = extended, ["mesh_checks_requested"] = meshes,
            ["checks"] = checks, ["correctness_passed"] = failures.Count == 0, ["failures"] = failures,
            ["cases"] = cases, ["summary"] = Summary(), ["morphology_similarity"] = CaveGeometryMetrics.Similarity(descriptors),
            ["morphology_similarity_available_cases"]=descriptors.Count,
            ["morphology_similarity_unavailable_measured_cases"]=cases.Count(v=>v.AsGodotDictionary().ContainsKey("geometry"))-descriptors.Count,
            ["elapsed_ms"] = total.Elapsed.TotalMilliseconds,
            ["timing_context"] = timingContext,
            ["environment"] = new D { ["godot"] = Engine.GetVersionInfo()["string"], ["display_server"] = DisplayServer.GetName(),
                ["os"] = OS.GetName(), ["processor_count"] = System.Environment.ProcessorCount,
                ["working_set_bytes"] = Process.GetCurrentProcess().WorkingSet64, ["managed_heap_bytes"] = GC.GetTotalMemory(false) },
            ["acceptance_scope"] = "Geometry measurement and bounded numerical/mesh checks only. This report does not verify aesthetics, live physics traversal, GPU execution, multiplayer, 60 FPS, entrance flight, or long exploration. No such checks are inferred from a successful exit."
        };
        try
        {
            var assembly=MigrationEvidence.AssemblyIdentity();report["assembly_identity"]=assembly;
            if(!assembly.TryGetValue("sha256",out var digest)||digest.AsString().Length!=64)
                throw new InvalidDataException("Loaded assembly could not be identified: "+Json.Stringify(assembly));
            report["assembly_sha256"]=digest;
            report["source_sha256"]=SourceGuards();
        }
        catch(Exception error){failures.Add("Source provenance: "+error.Message);}
        if (baseline.Length > 0)
        {
            try { report["baseline_comparison"] = Compare(report, Read(baseline)); }
            catch (Exception error) { failures.Add("Baseline comparison: " + error.Message); }
        }
        report["correctness_passed"] = failures.Count == 0;
        try
        {
            string path = ProjectSettings.GlobalizePath(output);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, Json.Stringify(report, "  "));
            foreach(var failure in failures)GD.Print("CAVE_GEOMETRY_FAILURE "+failure);
            GD.Print($"CAVE_GEOMETRY_SURVEY {path}: {cases.Count} fixed cases; {checks} checks; {failures.Count} failures");
        }
        catch (Exception error) { GD.PushError("Survey output: " + error); failures.Add(error.Message); }
        GetTree().Quit(failures.Count == 0 ? 0 : 1);
    }

    private static D SourceGuards()
    {
        string root=ProjectSettings.GlobalizePath("res://");var guards=new D();
        foreach(string folder in new[]{"scripts","tools/csharp","config","scenes","shaders"})
        foreach(string path in Directory.EnumerateFiles(Path.Combine(root,folder),"*",SearchOption.AllDirectories)
            .OrderBy(p=>p,StringComparer.Ordinal))
        {
            if(!new[]{".gd",".cs",".tres",".tscn",".gdshader",".gdshaderinc"}.Contains(Path.GetExtension(path)))continue;
            string relative="res://"+Path.GetRelativePath(root,path).Replace('\\','/');
            guards[relative]=Godot.FileAccess.GetSha256(relative);
        }
        return guards;
    }

    private void Require(bool condition, string error)
    {
        checks++;
        if (condition) return;
        // Do not abort on the first bad mesh: retain every scheduled case so a
        // failure cannot accidentally select the attractive parts of the world.
        if (failures.Count < 256) failures.Add(error);
    }

    private void RunCase(string family, int index, Action<int> run)
    {
        int before = cases.Count;
        try { run(index); }
        catch (Exception error)
        {
            string id = $"{family}:{index}";
            Require(false, id + ": " + error);
            if (cases.Count == before)
            {
                var (seed, cell) = Identity(index);
                cases.Add(new D { ["id"] = id, ["seed"] = seed, ["region"] = new A { cell.X, cell.Y },
                    ["valid"] = false, ["reason"] = "measurement_exception", ["error"] = error.Message });
            }
            else cases[cases.Count - 1].AsGodotDictionary()["measurement_error"] = error.Message;
        }
        finally { phase = $"{family}:{index}:finished"; Checkpoint(); }
    }

    private void Checkpoint()
    {
        // Native crashes cannot execute the final report writer. Preserve the
        // measured cases and current phase so an interrupted run is reviewable
        // without accidentally presenting it as a passing completed survey.
        var partial = new D { ["schema"] = CaveGeometryMetrics.Schema, ["incomplete"] = true,
            ["revision"] = revision, ["phase"] = phase, ["checks"] = checks, ["failures"] = failures, ["cases"] = cases };
        string path = ProjectSettings.GlobalizePath(output) + ".partial.json";
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path + ".writing", Json.Stringify(partial, "  "));
        File.Move(path + ".writing", path, true);
    }

    private static (long Seed, Vector2I Cell) Identity(int index)
    {
        ulong a = CaveGeometryMetrics.Rank(index, 19, -7, 0x51a7c0de);
        ulong b = CaveGeometryMetrics.Rank(index, -11, 31, 0x51a7c0de);
        return ((long)(a & 0x7fffffff), new((int)(b % 17) - 8, (int)((b >> 16) % 17) - 8));
    }

    private void SyntheticCase(int index)
    {
        var (seed, cell) = Identity(index); int landscape = index % 4;
        double Height(double x, double z) => landscape switch
        {
            0 => 120,
            1 => 650 + 110 * Math.Sin(x * .0017) + 100 * Math.Cos(z * .0012),
            2 => 1750 + 180 * Math.Sin(x * .0011) + 140 * Math.Cos(z * .0016),
            _ => 750 + 220 * Math.Sin(x * .003) + 180 * Math.Cos(z * .0032)
        };
        var surface = Callable.From<double, double, double>(Height);
        var water = Callable.From<double, double, double>((x, z) => -2000);
        using var network = new CaveNetwork { activity = .82, EntrancesPerRegion = 3, geological_morphology = true, chamber_variety = true };
        network.configure(surface, water, seed, -1000);
        var timer = Stopwatch.StartNew(); var region = network.region(cell);
        double generateMs = timer.Elapsed.TotalMilliseconds;
        var entry = Entry($"synthetic:{index}", seed, cell, region, generateMs); entry["landscape"] = landscape;
        AddGenerationProfile(entry,network);
        cases.Add(entry);
        if (!region["valid"].AsBool()) { GD.Print($"CAVE_SURVEY_CASE synthetic:{index} rejected: {entry["reason"]}"); return; }
        using var field = new CaveField { maximum_depth = -1000, minimum_roof = network.minimum_roof };
        timer.Restart(); bool compiled = field.compile(new A { region }, surface);
        entry["compile_ms"] = timer.Elapsed.TotalMilliseconds;
        Require(compiled, $"synthetic:{index}: generated field exceeded compiler bounds");
        if (!compiled) return;
        Measure(entry, field, Height, seed);
        // Discovery-order and eviction checks compare canonical data separately
        // from timed generation and geometry measurement.
        using var other = new CaveNetwork { activity = .82, EntrancesPerRegion = 3, geological_morphology = true, chamber_variety = true };
        phase=$"synthetic:{index}:discovery-order";Checkpoint();
        other.configure(surface, water, seed, -1000); other.region(cell + Vector2I.Right);
        Require(GD.VarToBytes(region).AsSpan().SequenceEqual(GD.VarToBytes(other.region(cell))), $"synthetic:{index}: neighbouring discovery changed region");
        if (index % 8 == 0)
        {
            phase=$"synthetic:{index}:cache-eviction";Checkpoint();
            // The eviction test isolates cache lifetime. Populating the FIFO
            // with valid empty regions avoids generating another 33 complete
            // worlds; neighbouring generation order is checked independently.
            network.activity=-1;
            for (int j = 0; j < network.MAX_REGIONS + 1; j++) network.region(cell + new Vector2I(j + 10, 11));
            network.activity=.82;
            Require(GD.VarToBytes(region).AsSpan().SequenceEqual(GD.VarToBytes(network.region(cell))), $"synthetic:{index}: cache eviction changed region");
        }
    }

    private void WorldCase(int index)
    {
        var (seed, cell) = Identity(index);
        // Reuse the two immutable source graphs for the whole survey. Releasing
        // and reloading cached C# resources between cases can resurrect a weak
        // managed wrapper while its previous wrapper is being finalized.
        // Workers/compiled fields still have their ordinary per-case lifetimes.
        worldSources ??= new TerrainBenchmarkResources();
        worldTerrain ??= worldSources.Retain(GD.Load<Resource>("res://config/world/terrain_settings.tres"));
        worldCaves ??= worldSources.Retain(GD.Load<Resource>("res://config/caves/cave_settings.tres"));
        using var work = new CaveWorkload();
        bool configured = work.configure(worldTerrain, worldCaves, seed, 0);
        Require(configured, "Production-world survey configuration rejected");
        if (!configured) return;
        var timer = Stopwatch.StartNew(); var region = work.network.region(cell);
        var entry = Entry($"world:{index}", seed, cell, region, timer.Elapsed.TotalMilliseconds); cases.Add(entry);
        AddGenerationProfile(entry,work.network);
        if (!region["valid"].AsBool()) { GD.Print($"CAVE_SURVEY_CASE world:{index} rejected: {entry["reason"]}"); return; }
        var bundle = new D { ["cell"] = cell, ["regions"] = new A { region }, ["connections"] = new A(), ["local_only"] = true };
        timer.Restart(); bool compiled = work.use_bundle(bundle); entry["compile_ms"] = timer.Elapsed.TotalMilliseconds;
        Require(compiled, $"world:{index}: production field compilation rejected");
        if (!compiled || work.field is not CaveField field) return;
        // Measure the canonical cave CSG shared by the interior and portal
        // pipelines, with daylight excluded. Keep opening cover at zero here;
        // the live interior's 6m surface exclusion and the portal's terrain
        // union/fillet are separately verified by integration/runtime checks.
        // Enabling global daylight would turn this into an outdoor-air survey.
        if(field is PortalCaveField portal)portal.include_surface_air=false;
        var builder = (TerrainMeshBuilder)work.builder;
        Measure(entry, field, builder._sample_normal_height, seed);
    }

    private static D Entry(string id, long seed, Vector2I cell, D region, double milliseconds) => new()
    {
        ["id"] = id, ["seed"] = seed, ["region"] = new A { cell.X, cell.Y }, ["valid"] = region["valid"],
        ["reason"] = region.ContainsKey("reason") ? region["reason"] : "", ["generation_ms"] = milliseconds
    };

    private static void AddGenerationProfile(D entry,CaveNetwork network)
    {
        // The measurement instrument also compiles unchanged against the old
        // baseline, which predates stage-level generation instrumentation.
        var property=network.GetType().GetProperty("LastGenerationProfile",
            System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.NonPublic);
        if(property?.GetValue(network) is D profile)
        {entry["generation_profile"]=profile.Duplicate(true);GD.Print("CAVE_GENERATION_PROFILE "+entry["id"]+" "+Json.Stringify(profile));}
    }

    private void Measure(D entry, CaveField field, Func<double, double, double> surface, long seed)
    {
        entry["field_numeric_bytes"] = field.numeric_bytes();
        var result = CaveGeometryMetrics.Measure(field, field, field.chunks.Keys.Select(v => v.AsVector3I()), surface,
            seed, extended, (value, error) => Require(value, entry["id"].AsString() + ": " + error), meshes);
        entry["geometry"] = result.Report;
        if(result.Report["section_geometry_available"].AsBool())descriptors.Add(result.Descriptor);
        phase=entry["id"].AsString()+":geometry-measured";Checkpoint();
        GD.Print($"CAVE_SURVEY_CASE {entry["id"]}: seed={seed}, region={entry["region"]}, generation_ms={entry["generation_ms"]}, compile_ms={entry["compile_ms"]}, measurement_ms={result.Report["measurement_ms"]}, volume={result.Report["void_volume_estimate_m3"]}, sections={result.Report["cross_sections"]}");
    }

    private D Summary()
    {
        var valid = cases.Select(v => v.AsGodotDictionary()).Where(d => d.ContainsKey("geometry")).ToArray();
        var geometry = valid.Select(d => d["geometry"].AsGodotDictionary()).ToArray();
        var result = new D { ["scheduled"] = cases.Count, ["valid_measured"] = geometry.Length,
            ["rejected"] = cases.Count - valid.Length,
            ["regions_without_enclosed_section_measurements"]=geometry.Count(d=>!d["section_geometry_available"].AsBool())};
        foreach (string metric in new[] { "void_volume_estimate_m3", "above_surface_feature_air_volume_estimate_m3",
            "unclassified_surface_exposed_void_estimate_m3","surface_exposed_sections","sampled_vertical_span_m", "measurement_ms" })
            result[metric] = CaveGeometryMetrics.Distribution(geometry.Select(d => d[metric].AsDouble()));
        foreach(string metric in new[]{"broad_void_sample_fraction","narrow_void_sample_fraction"})
            result[metric]=CaveGeometryMetrics.Distribution(geometry.Where(d=>d["section_geometry_available"].AsBool()).Select(d=>d[metric].AsDouble()));
        foreach (string metric in new[] { "width_m", "height_m", "cross_section_asymmetry", "uninterrupted_horizontal_sightline_m" })
            result[metric + "_region_medians"] = CaveGeometryMetrics.Distribution(geometry.Where(d=>d["section_geometry_available"].AsBool())
                .Select(d => d[metric].AsGodotDictionary()["p50"].AsDouble()));
        foreach (string metric in new[] { "generation_ms", "compile_ms", "field_numeric_bytes" })
            result[metric] = CaveGeometryMetrics.Distribution(valid.Select(d => d[metric].AsDouble()));
        var extractions=geometry.Where(d=>d.ContainsKey("extracted_meshes"))
            .SelectMany(d=>d["extracted_meshes"].AsGodotDictionary()["production_extractions"].AsGodotArray())
            .Select(v=>v.AsGodotDictionary()).ToArray();
        foreach(string metric in new[]{"extraction_ms","triangles","output_numeric_bytes","managed_allocated_bytes"})
            result["production_mesh_"+metric]=CaveGeometryMetrics.Distribution(extractions.Select(d=>d[metric].AsDouble()));
        result["passage_traces_reaching_48m_by_region"]=CaveGeometryMetrics.Distribution(geometry.Select(d=>d["passage_traces_reaching_48m"].AsDouble()));
        result["field_trace_attempts"]=geometry.Sum(d=>d["field_trace_attempts"].AsInt32());
        result["field_traces_reaching_48m"]=geometry.Sum(d=>d["field_traces_reaching_48m"].AsInt32());
        result["passage_trace_attempts"]=geometry.Sum(d=>d["passage_trace_attempts"].AsInt32());
        result["passage_traces_reaching_48m"]=geometry.Sum(d=>d["passage_traces_reaching_48m"].AsInt32());
        result["repetitive_passage_trace_fraction"]=CaveGeometryMetrics.Distribution(geometry.Where(d=>d["passage_trace_rate_available"].AsBool())
            .Select(d=>d["repetitive_passage_trace_fraction"].AsDouble()));
        foreach(string scale in new[]{"4m","8m","16m"})foreach(string surface in new[]{"floor","ceiling","wall_width"})
        {
            var profiles=geometry.Select(d=>d["surface_profiles"].AsGodotDictionary()[scale].AsGodotDictionary()[surface+"_residual_m"].AsGodotDictionary());
            result[surface+"_"+scale+"_residual_rms_m"]=CaveGeometryMetrics.Distribution(profiles.Where(d=>d["count"].AsInt32()>0).Select(d=>d["rms_m"].AsDouble()));
        }
        return result;
    }

    private static D Read(string path)
    {
        var value = Json.ParseString(File.ReadAllText(ProjectSettings.GlobalizePath(path)));
        if (value.VariantType != Variant.Type.Dictionary) throw new InvalidDataException("Not a JSON object");
        return value.AsGodotDictionary();
    }

    private static D Compare(D candidate, D previous)
    {
        // Compare serialized values rather than boxed Variant identity.
        foreach(string key in new[]{"schema","schedule"})
            if(candidate[key].AsString()!=previous[key].AsString())throw new InvalidDataException("Baseline measurement configuration differs: "+key);
        foreach(string key in new[]{"synthetic_cases_requested","actual_world_cases_requested"})
            if(candidate[key].AsDouble()!=previous[key].AsDouble())throw new InvalidDataException("Baseline measurement configuration differs: "+key);
        foreach(string key in new[]{"extended","mesh_checks_requested"})
            if(candidate[key].AsBool()!=previous[key].AsBool())throw new InvalidDataException("Baseline measurement configuration differs: "+key);
        static bool SameRegion(Variant a,Variant b)
        {
            var x=a.AsGodotArray();var y=b.AsGodotArray();
            return x.Count==2&&y.Count==2&&x[0].AsDouble()==y[0].AsDouble()&&x[1].AsDouble()==y[1].AsDouble();
        }
        var before = previous["cases"].AsGodotArray().Select(v => v.AsGodotDictionary()).ToDictionary(d => d["id"].AsString());
        var paired = new A();
        foreach (var value in candidate["cases"].AsGodotArray())
        {
            var after = value.AsGodotDictionary(); string id = after["id"].AsString();
            if (!before.TryGetValue(id, out var old) || old["seed"].AsInt64() != after["seed"].AsInt64() ||
                !SameRegion(old["region"],after["region"])) throw new InvalidDataException("Baseline case identity differs: " + id);
            paired.Add(new D { ["id"] = id, ["before_valid"] = old["valid"], ["after_valid"] = after["valid"] });
        }
        if (before.Count != paired.Count) throw new InvalidDataException("Baseline case count differs");
        var changes = new D(); var a = candidate["summary"].AsGodotDictionary(); var b = previous["summary"].AsGodotDictionary();
        foreach (var key in a.Keys)
        {
            if (a[key].VariantType != Variant.Type.Dictionary || !b.ContainsKey(key)) continue;
            var current = a[key].AsGodotDictionary(); var old = b[key].AsGodotDictionary(); var quantiles = new D();
            if(current["count"].AsInt32()==0||old["count"].AsInt32()==0)
            {
                changes[key]=new D{["available"]=false,["before_samples"]=old["count"],["after_samples"]=current["count"],
                    ["reason"]="No measured values in at least one cohort; absent geometry measurements are not zero-valued observations."};
                continue;
            }
            foreach (string q in new[] { "p10", "p50", "p90", "p95" })
            {
                double bv = old[q].AsDouble(), av = current[q].AsDouble();
                var delta = new D { ["before"] = bv, ["after"] = av, ["difference"] = av - bv };
                if (Math.Abs(bv) > 1e-12) delta["percent_change"] = (av - bv) / Math.Abs(bv) * 100;
                quantiles[q] = delta;
            }
            changes[key] = quantiles;
        }
        return new D { ["baseline_revision"] = previous["revision"], ["candidate_revision"] = candidate["revision"],
            ["case_validity"] = paired, ["distribution_changes"] = changes,
            ["scope"] = "Identical preselected coordinates, seeds and measurement budgets. Rejected cases are recorded. These distribution changes are evidence, not automatic visual or gameplay acceptance." };
    }

    private void CheckInstrument()
    {
        using var shape = new CaveGeometrySurveyFixture();
        shape.Sampler = p => p.DistanceTo(new Vector3(32, 32, 32)) - 20;
        var sphere = CaveGeometryMetrics.Measure(shape, shape, new[] { Vector3I.Zero }, (x, z) => 1000, 0x4382, false, Require, false);
        double exact = 4.0 / 3 * Math.PI * 20 * 20 * 20;
        Require(Math.Abs(sphere.Report["void_volume_estimate_m3"].AsDouble() / exact - 1) < .25,
            "Geometry instrument failed independent analytic sphere volume tolerance");
        var hemisphere=CaveGeometryMetrics.Measure(shape,shape,new[]{Vector3I.Zero},(x,z)=>32,0x4382,false,Require,false);
        Require(Math.Abs(hemisphere.Report["void_volume_estimate_m3"].AsDouble()/(exact*.5)-1)<.25,
            "Geometry instrument counted above-terrain feature air as underground volume");
        Require(Math.Abs(hemisphere.Report["above_surface_feature_air_volume_estimate_m3"].AsDouble()/(exact*.5)-1)<.25,
            "Geometry instrument discarded above-terrain feature air instead of reporting it");
        Require(hemisphere.Report["all_feature_air_samples"].AsInt64()==hemisphere.Report["air_samples"].AsInt64()+
            hemisphere.Report["above_surface_feature_air_samples"].AsInt64(),"Geometry instrument lost feature-air accounting across terrain");
        Require(hemisphere.Report["cross_section_attempts"].AsInt32()>0&&hemisphere.Report["cross_sections"].AsInt32()==0&&
            hemisphere.Report["surface_exposed_sections"].AsInt32()==hemisphere.Report["cross_section_attempts"].AsInt32(),
            "Geometry instrument measured an exposed envelope cap as an underground ceiling");
        shape.Sampler = p =>
        {
            var q = p - new Vector3(64, 64, 64);
            return new Vector2(new Vector2(q.X, q.Z).Length() - 28, q.Y).Length() - 12;
        };
        var torus = CaveGeometryMetrics.Topology(shape, Vector3.Zero);
        Require(torus["void_components_6_connected"].AsInt32() == 1 && torus["local_topological_tunnels"].AsInt32() == 1,
            "Geometry instrument failed analytic torus connectivity/retained-rock loop");
        shape.Sampler = p => Math.Min(p.DistanceTo(new Vector3(28, 64, 64)) - 16, p.DistanceTo(new Vector3(100, 64, 64)) - 16);
        var separated = CaveGeometryMetrics.Topology(shape, Vector3.Zero);
        Require(separated["void_components_6_connected"].AsInt32() == 2, "Geometry instrument merged disconnected analytic voids");
        shape.Sampler = p => Math.Max(new Vector2(p.Y - 32, p.Z - 32).Length() - 6, Math.Abs(p.X) - 512);
        var tube = CaveGeometryMetrics.Measure(shape, shape, new[] { Vector3I.Zero, Vector3I.Right }, (x, z) => 1000, 991, false, Require, false);
        Require(tube.Report["repetitive_corridor_trace_fraction"].AsDouble() >= .5,
            "Geometry instrument failed to detect an independently defined constant-width straight corridor");
    }
}
