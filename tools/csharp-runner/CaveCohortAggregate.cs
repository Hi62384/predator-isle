using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

/// <summary>Strict assembly-independent merge of the original 32+8 cave
/// schedule. This controller never loads Godot or substitutes a sampled subset
/// for a missing shard. Per-case evidence, not a reported total, supplies all
/// aggregate admission and geometry counts.</summary>
internal static class CaveCohortAggregate
{
    internal sealed record Input(string Path, JsonElement Document);
    internal sealed record Validation(bool Passed, int Checks, List<string> Failures, Dictionary<string, object?> Report);
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private const int Shards = 4, SyntheticCases = 32, WorldCases = 8;

    internal static int Run(string[] args)
    {
        if (args.Length == 1 && args[0] == "--self-test") return CaveCohortAggregateChecks.Run();
        if (args.Length is < 1 or > 2)
            throw new ArgumentException("Use cave-cohort-aggregate RECEIPT_FOLDER [OUTPUT_JSON], or --self-test.");
        string folder = Path.GetFullPath(args[0]);
        string output = args.Length == 2 ? Path.GetFullPath(args[1]) : Path.Combine(folder, "cave-cohort-aggregate.json");
        var inputs = new List<Input>();
        var loadErrors = new List<string>();
        if (!Directory.Exists(folder)) loadErrors.Add("Receipt folder does not exist: " + folder);
        else
            foreach (string file in Directory.EnumerateFiles(folder, "csharp_check_cave-generation-safety-shard-*-of-*_latest.json", SearchOption.AllDirectories)
                .OrderBy(x => x, StringComparer.Ordinal))
                try
                {
                    using var document = JsonDocument.Parse(File.ReadAllText(file));
                    inputs.Add(new Input(file, document.RootElement.Clone()));
                }
                catch (Exception error) when (error is IOException or JsonException or UnauthorizedAccessException)
                { loadErrors.Add(file + ": " + error.Message); }
        var validation = Validate(inputs, loadErrors);
        Directory.CreateDirectory(Path.GetDirectoryName(output)!);
        File.WriteAllText(output, JsonSerializer.Serialize(validation.Report, JsonOptions) + Environment.NewLine);
        Console.WriteLine($"cave-cohort-aggregate: {(validation.Passed ? "PASS" : "FAIL")} ({validation.Checks} checks); {output}");
        foreach (string error in validation.Failures) Console.Error.WriteLine(error);
        return validation.Passed ? 0 : 1;
    }

    internal static Validation Validate(IReadOnlyList<Input> inputs, IEnumerable<string>? initialErrors = null)
    {
        var errors = initialErrors?.ToList() ?? new List<string>();
        int checks = 0;
        void Require(bool condition, string message) { checks++; if (!condition) errors.Add(message); }
        var synthetic = new SortedDictionary<int, JsonElement>();
        var worlds = new SortedDictionary<int, JsonElement>();
        var collisionByIndex = new SortedDictionary<int, JsonElement>();
        var shardRows = new List<object>();
        var shardIds = new HashSet<int>();
        SortedDictionary<string, string>? sources = null;
        string? assembly = null, module = null;
        long totalAssertions = 0, totalRays = 0, totalSamples = 0, totalRoutes = 0, totalDecorationTriangles = 0;
        double totalMetres = 0, maximumFacetGrade = 0, processCpu = 0, threadCpu = 0, elapsedSum = 0;
        bool allThreadCpuAvailable = true;
        Require(inputs.Count == Shards, $"Exactly four shard receipts are required; found {inputs.Count}.");
        foreach (var input in inputs)
        {
            string prefix = Path.GetFileName(input.Path) + ": ";
            void Check(bool ok, string message) => Require(ok, prefix + message);
            try
            {
                var root = input.Document;
                var m = Object(root, "measurements");
                int shard = Int(m, "shard_index");
                string mode = $"cave-generation-safety-shard-{shard}-of-{Shards}";
                Check(shard is >= 0 and < Shards && shardIds.Add(shard), "Shard index is out of range or duplicated.");
                Check(Path.GetFileName(input.Path) == "csharp_check_" + mode + "_latest.json", "Filename does not match the reported shard.");
                Check(Text(root, "mode") == mode && Bool(root, "passed") && Int(root, "checks") > 0, "Shard did not pass its expected semantic mode.");
                Check(Text(root, "error").Length == 0 && Int(m, "failure_count") == 0 && Array(m, "failures").Length == 0,
                    "Shard contains a reported exception or failed assertion.");
                Check(Bool(m, "completed_shard") && !Bool(m, "completed_cohort") && !Bool(m, "completed_focused_cases") &&
                    Int(m, "shard_count") == Shards, "Receipt is not a completed original-cohort shard.");
                Check(Bool(m, "route_checks_completed") == (shard == 0) && (shard == 0 ? Int(m, "route_checks") > 0 : Int(m, "route_checks") == 0),
                    "The original route suite must complete exactly once, in shard zero.");
                Check(Int(m, "requested_synthetic_cases") == 8 && Int(m, "requested_actual_world_cases") == 2, "Shard request lost original scheduled cases.");
                string sha = Text(root, "assembly_sha256");
                var identity = Object(root, "assembly_identity");
                string mvid = Text(identity, "module_version_id");
                Check(IsHash(sha) && Text(identity, "sha256") == sha && Guid.TryParse(mvid, out _) &&
                    Text(identity, "hash_status") == "On-disk PE module identity matches executed assembly", "Executed assembly identity is missing or unverified.");
                assembly ??= sha; module ??= mvid;
                Check(sha == assembly && mvid == module, "Shards executed different assemblies.");
                var source = SourceMap(Object(root, "source_sha256"));
                foreach (string required in new[] { "scripts/csharp/caves/CaveRegionGrowth.cs", "scripts/csharp/caves/CaveNetwork.cs",
                    "scripts/csharp/caves/CaveMesher.cs", "tools/csharp/CaveGenerationQualityChecks.cs", "tools/csharp/CaveGenerationSafetySurvey.cs",
                    "tools/csharp/CaveRouteChecks.cs", "tools/csharp/CaveTraversalMeshChecks.cs", "config/caves/cave_settings.tres" })
                    Check(source.ContainsKey("res://" + required), "Source identity omits " + required + ".");
                Check(source.Count > 0 && source.Values.All(IsHash), "Source identity contains missing or malformed digests.");
                sources ??= source;
                Check(sources.Count == source.Count && sources.All(pair => source.TryGetValue(pair.Key, out string? value) && value == pair.Value),
                    "Shards have different source/configuration/shader inventories or bytes.");
                var quality = Object(m, "quality");
                Check(Text(quality, "schema") == "traversable-geology-v4" && Int(quality, "algorithm_revision") == 4,
                    "Unexpected generation contract version.");
                Check(!Bool(quality, "focused_known_facets") && Bool(quality, "global_acceptance_requires_aggregation") &&
                    Int(quality, "cohort_shard_index") == shard && Int(quality, "cohort_shard_count") == Shards &&
                    Int(quality, "scheduled_synthetic_cases") == SyntheticCases && Int(quality, "scheduled_actual_world_cases") == WorldCases,
                    "Quality measurements do not identify the original fixed schedule.");
                var cases = Array(quality, "cases");
                var collisions = Array(quality, "complete_collision_route_cases");
                Check(cases.Length == 8 && Int(quality, "requested") == cases.Length, "Shard did not visit exactly eight assigned synthetic cases.");
                var localSynthetic = new Dictionary<int, JsonElement>();
                foreach (var record in cases)
                {
                    int index = Identity(record, "synthetic", shard, Check);
                    Check(Int(record, "landscape") == index % 4, "Synthetic landscape schedule changed.");
                    Check(Number(record, "plan_ms") >= 0, "Planning duration is invalid.");
                    if (!Bool(record, "valid")) Check(Text(record, "reason").Length > 0, "Rejected case has no reason.");
                    else
                    {
                        Check(IsHash(Text(record, "plan_sha256")), "Admitted case has no complete layout identity.");
                        Check(Int(record, "route_count") > 0 && Number(record, "route_metres") >= 600 &&
                            Number(record, "reachable_node_fraction") == 1 && Number(record, "minimum_connected_floor_y") >= -1000,
                            "Admitted region lost the original connected-route/depth requirements.");
                        Check(Int(record, "loops") >= 0 && Int(record, "geological_chambers") >= 0 &&
                            Int(record, "surface_entrances") is > 0 and <= 3 && Int(record, "mandatory_anchors") > 0,
                            "Admitted region has invalid structural counts.");
                    }
                    Check(localSynthetic.TryAdd(index, record) && synthetic.TryAdd(index, record), "Synthetic case is duplicated.");
                }
                int admitted = cases.Count(r => Bool(r, "valid"));
                var admittedCases = cases.Where(r => Bool(r, "valid")).ToArray();
                Check(Int(quality, "admitted") == admitted && Int(quality, "rejected") == cases.Length - admitted,
                    "Reported admission counts disagree with the individual cases.");
                Check(Int(quality, "unique_plan_hashes") == admittedCases.Select(r => Text(r, "plan_sha256")).Distinct(StringComparer.OrdinalIgnoreCase).Count(),
                    "Reported layout diversity count disagrees with the individual cases.");
                foreach (string key in new[] { "surface_entrances", "mandatory_anchors", "loops", "geological_chambers" })
                    Check(Long(quality, key) == admittedCases.Sum(r => Long(r, key)), "Reported " + key + " disagrees with the individual cases.");
                Check(Long(quality, "traversal_edges") == admittedCases.Sum(r => Long(r, "route_count")) &&
                    Near(Number(quality, "connected_route_metres"), admittedCases.Sum(r => Number(r, "route_metres"))), "Reported route coverage disagrees with the individual cases.");
                Check(Int(quality, "deep_connected_networks") == admittedCases.Count(r => Number(r, "minimum_connected_floor_y") <= -850),
                    "Reported deep-network count disagrees with the individual cases.");
                if (admittedCases.Length > 0) Check(Near(Number(quality, "minimum_connected_floor_y"), admittedCases.Min(r => Number(r, "minimum_connected_floor_y"))),
                    "Reported minimum floor disagrees with the individual cases.");
                var localCollisions = new Dictionary<int, JsonElement>();
                var localWorlds = new List<JsonElement>();
                long shardRays = 0;
                foreach (var record in collisions)
                {
                    string family = Text(record, "family");
                    Check(family is "synthetic" or "actual-world", "Unknown case family.");
                    int index = Identity(record, family, shard, Check);
                    JsonElement measured;
                    if (family == "actual-world")
                    {
                        bool admittedWorld = Bool(record, "valid");
                        Check(worlds.TryAdd(index, record), "Actual-world case is duplicated."); localWorlds.Add(record);
                        if (!admittedWorld)
                        {
                            Check(Text(record, "reason").Length > 0 && !record.TryGetProperty("collision", out _), "Rejected production case is inconsistent.");
                            continue;
                        }
                        measured = Object(record, "collision");
                    }
                    else
                    {
                        Check(localSynthetic.TryGetValue(index, out var plan) && Bool(plan, "valid"), "Collision record has no admitted planned case.");
                        if (localSynthetic.TryGetValue(index, out plan) && Bool(plan, "valid"))
                            Check(Int(record, "routes") == Int(plan, "route_count") && Near(Number(record, "route_length_m"), Number(plan, "route_metres")),
                                "Final collision coverage omits or changes planned routes.");
                        measured = record;
                    }
                    Check(localCollisions.TryAdd(index, measured) && collisionByIndex.TryAdd(index, measured), "Collision case is duplicated.");
                    ValidateCollision(measured, Check);
                    shardRays += Long(measured, "floor_rays") + Long(measured, "head_and_shoulder_rays");
                    totalSamples += Long(measured, "sample_positions"); totalRoutes += Long(measured, "routes"); totalMetres += Number(measured, "route_length_m");
                    maximumFacetGrade = Math.Max(maximumFacetGrade, Number(Object(measured, "collision_floor_facet_grade"), "max"));
                    var decoration = Object(measured, "decoration_products");
                    totalDecorationTriangles += Long(decoration, "geological_collision_triangles") + Long(decoration, "biome_collision_triangles");
                }
                Check(localWorlds.Count == 2, "Shard did not visit exactly two assigned actual-world cases.");
                Check(admittedCases.All(r => localCollisions.ContainsKey(Int(r, "cohort_index"))) &&
                    localCollisions.Count == admitted + localWorlds.Count(r => Bool(r, "valid")), "An admitted case lacks complete final collision evidence.");
                Check(Long(quality, "collision_source_rays") == shardRays, "Reported ray total disagrees with complete collision evidence.");
                ValidateCover(Array(quality, "rock_cover_and_geometric_opening_cases"), admittedCases, localWorlds, Check);
                totalRays += shardRays; totalAssertions += Long(root, "checks");
                double elapsed = Number(m, "elapsed_ms"), cpu = Number(m, "process_cpu_ms"), thread = Number(m, "main_thread_cpu_ms");
                bool threadAvailable = Bool(m, "main_thread_cpu_available");
                Check(elapsed > 0 && cpu >= 0 && thread >= 0, "Invalid elapsed/CPU accounting.");
                elapsedSum += elapsed; processCpu += cpu; threadCpu += thread; allThreadCpuAvailable &= threadAvailable;
                shardRows.Add(new { shard_index = shard, receipt = input.Path, receipt_sha256 = Hash(Encoding.UTF8.GetBytes(root.GetRawText())),
                    checks = Long(root, "checks"), synthetic_admitted = admitted, synthetic_rejected = cases.Length - admitted,
                    actual_world_admitted = localWorlds.Count(r => Bool(r, "valid")), route_checks = Int(m, "route_checks"),
                    elapsed_ms = elapsed, process_cpu_ms = cpu, main_thread_cpu_available = threadAvailable, main_thread_cpu_ms = thread });
            }
            catch (Exception error) when (error is InvalidOperationException or KeyNotFoundException or FormatException or OverflowException)
            { Require(false, prefix + "Malformed or incomplete evidence: " + error.Message); }
        }
        Require(shardIds.SetEquals(Enumerable.Range(0, Shards)), "Shard index union must be exactly 0..3.");
        Require(synthetic.Keys.SequenceEqual(Enumerable.Range(0, SyntheticCases)), "Synthetic index union must be exactly 0..31, each once.");
        Require(worlds.Keys.SequenceEqual(Enumerable.Range(SyntheticCases, WorldCases)), "Actual-world index union must be exactly 32..39, each once.");
        var valid = synthetic.Values.Where(r => Bool(r, "valid")).ToArray();
        var validWorlds = worlds.Values.Where(r => Bool(r, "valid")).ToArray();
        // These are the unchanged whole-cohort requirements from the unsharded
        // survey. They are evaluated here only after every original index is present.
        Require(valid.Length >= SyntheticCases / 2, "Representative survey admits fewer than 16 explorable synthetic networks.");
        Require(valid.Select(r => Text(r, "plan_sha256")).Distinct(StringComparer.OrdinalIgnoreCase).Count() == valid.Length,
            "Different seed/regions repeated an entire cave layout.");
        long loops = valid.Sum(r => Long(r, "loops")), chambers = valid.Sum(r => Long(r, "geological_chambers"));
        int deep = valid.Count(r => Number(r, "minimum_connected_floor_y") <= -850);
        Require(loops > 0 && chambers > 0, "Representative survey lacks reconnecting branches or geological chambers.");
        Require(deep > 0, "Original fixed cohort did not reach a physically verified entrance-connected floor below -850m.");
        Require(totalRays > 0, "No route was checked against extracted collision-source triangles.");
        Require(validWorlds.Length >= 2 && validWorlds.All(r => collisionByIndex.ContainsKey(Int(r, "cohort_index"))),
            "Original actual-world cohort did not verify complete collision routes in multiple networks.");
        Require(collisionByIndex.Count == valid.Length + validWorlds.Length, "Aggregate collision case coverage differs from all admitted regions.");
        var report = new Dictionary<string, object?>
        {
            ["mode"] = "cave-cohort-aggregate", ["schema"] = "traversable-geology-cohort-v1", ["passed"] = errors.Count == 0,
            ["utc"] = DateTime.UtcNow.ToString("O"), ["checks"] = checks, ["failures"] = errors,
            ["cohort_assembly_sha256"] = assembly, ["cohort_module_version_id"] = module, ["source_sha256"] = sources,
            ["cohort_source_inventory_sha256"] = sources is null ? null : Hash(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(sources))),
            ["aggregator_assembly_sha256"] = Hash(File.ReadAllBytes(typeof(CaveCohortAggregate).Assembly.Location)),
            ["scheduled_synthetic_cases"] = SyntheticCases, ["scheduled_actual_world_cases"] = WorldCases,
            ["visited_synthetic_cases"] = synthetic.Count, ["visited_actual_world_cases"] = worlds.Count,
            ["synthetic_admitted"] = valid.Length, ["synthetic_rejected"] = synthetic.Count - valid.Length,
            ["actual_world_admitted"] = validWorlds.Length, ["actual_world_rejected"] = worlds.Count - validWorlds.Length,
            ["unique_plan_hashes"] = valid.Select(r => Text(r, "plan_sha256")).Distinct(StringComparer.OrdinalIgnoreCase).Count(),
            ["deep_connected_networks"] = deep, ["minimum_connected_floor_y"] = valid.Length == 0 ? null : valid.Min(r => Number(r, "minimum_connected_floor_y")),
            ["loops"] = loops, ["geological_chambers"] = chambers, ["route_count"] = totalRoutes, ["final_mesh_survey_metres"] = totalMetres,
            ["sample_positions"] = totalSamples, ["collision_source_rays"] = totalRays, ["maximum_collision_facet_grade"] = maximumFacetGrade,
            ["production_decoration_triangles"] = totalDecorationTriangles, ["shard_assertions"] = totalAssertions,
            ["sum_shard_elapsed_ms"] = elapsedSum, ["sum_process_cpu_ms"] = processCpu,
            ["all_main_thread_cpu_available"] = allThreadCpuAvailable, ["sum_main_thread_cpu_ms"] = threadCpu,
            ["shards"] = shardRows, ["synthetic_cases"] = synthetic.Values.ToArray(), ["actual_world_cases"] = worlds.Values.ToArray(),
            ["collision_cases"] = collisionByIndex.Select(pair => new { cohort_index = pair.Key, collision = pair.Value }).ToArray(),
            ["scope"] = "Strict union of all original 32 synthetic and eight actual-world cases, identical executed game assembly and source bytes, all original whole-cohort gates, and final relaxed rock plus actual geological/biome collision products along every admitted route. Distances are triangle-ray survey coverage, not CharacterBody3D walk distance. CPU sums are diagnostics under concurrent execution, not isolated speed acceptance. Native process exits and engine diagnostics remain the responsibility of the owning shard runner."
        };
        return new Validation(errors.Count == 0, checks, errors, report);
    }

    private static int Identity(JsonElement record, string family, int shard, Action<bool, string> check)
    {
        int index = Int(record, "cohort_index"), schedule = Int(record, "schedule_index");
        check(Text(record, "family") == family && schedule >= 0 && schedule < (family == "synthetic" ? SyntheticCases : WorldCases) &&
            index == schedule + (family == "synthetic" ? 0 : SyntheticCases) && index % Shards == shard, "Case identity or shard assignment changed.");
        var expected = ScheduledIdentity(schedule);
        var region = Array(record, "region");
        check(Long(record, "seed") == expected.Seed && region.Length == 2 && Integer(region[0]) == expected.X && Integer(region[1]) == expected.Z,
            "Original deterministic seed/region schedule changed at index " + index + ".");
        return index;
    }

    internal static (long Seed, int X, int Z) ScheduledIdentity(int index)
    {
        ulong position = Rank(index, -11, 31, 0x51a7c0de);
        return ((long)(Rank(index, 19, -7, 0x51a7c0de) & 0x7fffffff), (int)(position % 17) - 8, (int)((position >> 16) % 17) - 8);
    }

    private static ulong Rank(int x, int y, int z, long seed)
    {
        unchecked
        {
            ulong value = (ulong)seed ^ (ulong)(long)x * 0x9e3779b97f4a7c15UL ^ (ulong)(long)y * 0xbf58476d1ce4e5b9UL ^ (ulong)(long)z * 0x94d049bb133111ebUL;
            value = (value ^ (value >> 30)) * 0xbf58476d1ce4e5b9UL;
            value = (value ^ (value >> 27)) * 0x94d049bb133111ebUL;
            return value ^ (value >> 31);
        }
    }

    private static void ValidateCollision(JsonElement c, Action<bool, string> check)
    {
        long routes = Long(c, "routes"), samples = Long(c, "sample_positions");
        double grade = Number(c, "permitted_grade"), tolerance = Number(c, "extraction_grade_tolerance");
        check(routes > 0 && samples > 0 && Number(c, "route_length_m") > 0, "Collision case has no physical route coverage.");
        check(grade > 0 && grade <= .2 && tolerance == .05 && Bool(c, "smooth_surface") && Number(c, "maximum_sample_spacing_m") == 2,
            "Collision contract was weakened or omitted final mesh relaxation.");
        check(Long(c, "floor_rays") == samples * 3 && Long(c, "head_and_shoulder_rays") == samples * 3,
            "Collision rays omit a floor lane, headroom or shoulder direction.");
        var perRoute = Array(c, "per_route");
        check(perRoute.Length == routes && perRoute.Sum(r => Long(r, "sample_positions")) == samples &&
            Near(perRoute.Sum(r => Number(r, "length_m")), Number(c, "route_length_m")), "Per-route measurements disagree with collision totals.");
        check(perRoute.All(r => Text(r, "from").Length > 0 && Text(r, "to").Length > 0 && Long(r, "sample_positions") >= 2 && Number(r, "length_m") > 0),
            "Collision route record is incomplete.");
        var offsets = Object(c, "collision_floor_offset_m");
        var grades = Object(c, "collision_floor_grade");
        var facets = Object(c, "collision_floor_facet_grade");
        check(Long(offsets, "count") == samples * 3 && Number(offsets, "min") >= -.75001 && Number(offsets, "max") <= .75001,
            "Final floor support is missing or displaced.");
        check(Long(grades, "count") > 0 && Number(grades, "max") <= grade + tolerance + 1e-9 &&
            Long(facets, "count") > 0 && Number(facets, "max") <= grade + tolerance + 1e-9 && Long(c, "failed_facet_count") == 0,
            "Final collision samples or facets exceed the unchanged walking grade.");
        check(Long(c, "extracted_chunks") > 0 && Long(c, "decoration_owner_chunks") > 0, "Final rock or adjacent decoration owners were not extracted.");
        check(Long(c,"canonical_surface_extracted_chunks")>0&&Long(c,"interior_extracted_chunks")>=0&&
            Long(c,"canonical_surface_extracted_chunks")+Long(c,"interior_extracted_chunks")==Long(c,"extracted_chunks"),
            "Final route coverage omitted the production canonical terrain boundary or has inconsistent cell modes.");
        var decoration = Object(c, "decoration_products");
        check(Long(decoration, "unique_owner_cells") > 0 && Long(decoration, "nonempty_owner_cells") >= 0 &&
            Long(decoration, "nonempty_owner_cells") <= Long(decoration, "unique_owner_cells") &&
            Long(decoration, "geological_collision_triangles") >= 0 && Long(decoration, "biome_collision_triangles") >= 0 &&
            Number(decoration, "formation_density") == .75 && Number(decoration, "adjacent_owner_reach_m") == 64,
            "Actual decoration collision coverage was omitted or its density/reach changed.");
    }

    private static void ValidateCover(JsonElement[] cover, JsonElement[] synthetic, List<JsonElement> world, Action<bool, string> check)
    {
        string Key(JsonElement value, string family) => family + "/" + Long(value, "seed") + "/" + string.Join(',', Array(value, "region").Select(Integer));
        var expected = synthetic.Select(r => Key(r, "synthetic")).Concat(world.Where(r => Bool(r, "valid")).Select(r => Key(r, "actual-world"))).ToHashSet(StringComparer.Ordinal);
        var found = new HashSet<string>(StringComparer.Ordinal);
        foreach (var record in cover)
        {
            string family = record.TryGetProperty("family", out var named) ? named.GetString() ?? "" : "synthetic";
            check(found.Add(Key(record, family)), "Generated roof-cover evidence is duplicated.");
            check(Long(record, "sampled_columns") > 0 && Long(record, "roof_band_samples") > 0 && Long(record, "covered_rock_samples") > 0 &&
                Long(record, "covered_rock_samples") + Long(record, "bounded_opening_air_samples") == Long(record, "roof_band_samples") &&
                Long(record, "above_surface_feature_air_samples") <= Long(record, "bounded_opening_air_samples"), "Generated roof-cover evidence is incomplete.");
        }
        check(found.SetEquals(expected), "Generated roof-cover evidence omits an admitted region or adds an unvisited one.");
    }

    private static SortedDictionary<string, string> SourceMap(JsonElement value)
    {
        var result = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var pair in value.EnumerateObject())
            if (!result.TryAdd(pair.Name, pair.Value.GetString() ?? "")) throw new InvalidOperationException("Duplicate source identity key.");
        return result;
    }
    private static JsonElement Object(JsonElement value, string key)
    { var result = value.GetProperty(key); if (result.ValueKind != JsonValueKind.Object) throw new InvalidOperationException(key + " must be an object."); return result; }
    private static JsonElement[] Array(JsonElement value, string key) => value.GetProperty(key).EnumerateArray().ToArray();
    private static string Text(JsonElement value, string key) => value.GetProperty(key).GetString() ?? throw new InvalidOperationException(key + " must be a string.");
    private static bool Bool(JsonElement value, string key) => value.GetProperty(key).GetBoolean();
    private static double Number(JsonElement value, string key)
    { double result = value.GetProperty(key).GetDouble(); return double.IsFinite(result) ? result : throw new InvalidOperationException(key + " must be finite."); }
    private static long Integer(JsonElement value)
    {
        if (value.TryGetInt64(out long exact)) return exact;
        double number = value.GetDouble();
        if (!double.IsFinite(number) || Math.Truncate(number) != number || number < long.MinValue || number >= (double)long.MaxValue)
            throw new InvalidOperationException("Expected an exact signed integer.");
        return (long)number;
    }
    private static long Long(JsonElement value, string key) => Integer(value.GetProperty(key));
    private static int Int(JsonElement value, string key) => checked((int)Long(value, key));
    private static bool IsHash(string value) => value.Length == 64 && value.All(Uri.IsHexDigit);
    private static bool Near(double a, double b) => Math.Abs(a - b) <= .0001;
    private static string Hash(byte[] data) => Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant();
}
