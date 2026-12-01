using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

// Offline evidence validation only. The actual benchmark remains the existing,
// pinned runner and the unchanged TerrainThroughputCheck fixture. The frozen
// controller source is reused for its parser, input inventory and error scanner;
// this program never calls CaptureAsync, NativeStart or RunAsync.
internal static class Program
{
    internal static readonly string[] Metrics = {
        "first_visible_ms", "nearby_terrain_ms", "terrain_complete_ms", "cave_discovery_ms", "initial_complete_ms", "settle_after_flight_ms",
        "headless_process_p50_ms", "headless_process_p95_ms", "headless_process_p99_ms", "headless_process_worst_ms",
        "streaming_p50_ms", "streaming_p95_ms", "streaming_p99_ms", "streaming_worst_ms", "sampled_peak_working_set_bytes",
        "managed_process_allocated_bytes", "managed_worker_allocated_bytes", "process_cpu_ms", "average_cpu_cores_used",
        "canonical_evaluations", "completed_jobs", "cancelled_jobs", "fresh_surface_builds", "reused_surface_builds", "cache_bytes",
        "coverage_samples", "holes", "initial_requested_tiles", "initial_active_tiles", "requested_tiles", "render_width_metres" };
    internal static readonly (string Metric, double Ratio, double Margin)[] Gates = {
        ("first_visible_ms", 1.15, 150), ("terrain_complete_ms", 1.10, 250), ("initial_complete_ms", 1.10, 250),
        ("cave_discovery_ms", 1.10, 250), ("streaming_p95_ms", 1.10, 1), ("streaming_p99_ms", 1.10, 2) };
    internal static readonly string[] Suffixes = { ".err.log", ".identity.json", ".inputs-after.json", ".inputs-before.json", ".json", ".log", ".out.log", ".raw-result.json" };
    internal sealed record Run(string Label, string Revision, JsonObject Row, JsonObject Receipt, JsonObject Launcher,
        JsonObject Artifacts, DateTimeOffset Start, DateTimeOffset End);

    private static int Main(string[] args)
    {
        if (args.Length == 2 && args[0] == "self-checks") return CohortChecks.Run(args[1]);
        if (args.Length is not (3 or 4) || args[0] is not ("preflight" or "validate-one" or "aggregate") ||
            (args[0] == "validate-one") != (args.Length == 4))
        { Console.Error.WriteLine("Use preflight PLAN REPORT; validate-one PLAN LABEL REPORT; aggregate PLAN REPORT; or self-checks OUTPUT."); return 2; }
        string output = args[^1];
        try
        {
            JsonObject plan = LoadPlan(args[1]);
            JsonObject result;
            if (args[0] == "preflight") result = Preflight(plan);
            else if (args[0] == "aggregate") result = Aggregate(plan);
            else { Run run = ValidateOne(plan, args[2]); result = new() { ["validation_passed"] = true, ["run"] = Describe(run) }; }
            result["plan_sha256"] = ThroughputCapture.Digest(args[1]);
            result["aggregator_sha256"] = ThroughputCapture.Digest(typeof(Program).Assembly.Location);
            result["recorded_utc"] = DateTimeOffset.UtcNow;
            ThroughputCapture.SaveNew(output, result);
            bool passed = Bool(result, "validation_passed") && (result["allowances_passed"] == null || Bool(result, "allowances_passed"));
            Console.WriteLine($"{args[0]}: {(passed ? "PASS" : "FAIL")}; {output}");
            return passed ? 0 : 1;
        }
        catch (Exception error)
        {
            var result = new JsonObject { ["validation_passed"] = false, ["recorded_utc"] = DateTimeOffset.UtcNow,
                ["failure"] = error.GetType().Name + ": " + error.Message, ["summary"] = null, ["allowances"] = null };
            try { ThroughputCapture.SaveNew(output, result); }
            catch (Exception save) { Console.Error.WriteLine("Failure report could not be saved without overwriting existing evidence: " + save.Message); }
            Console.Error.WriteLine(error.Message); return 1;
        }
    }

    internal static JsonObject LoadPlan(string path)
    {
        JsonObject plan = Read(path);
        plan["loaded_plan_sha256"] = ThroughputCapture.Digest(path);
        Require(Number(plan, "schema_version") == 1, "Unknown cohort plan schema.");
        var order = Array(plan, "run_order");
        Require(order.Count == 6 && order.Select(n => Text(n!.AsObject(), "revision")).SequenceEqual(new[] { "main", "candidate", "candidate", "main", "main", "candidate" }), "Six-run order differs from the existing protocol.");
        Require(order.Select(n => Text(n!.AsObject(), "label")).Distinct(StringComparer.Ordinal).Count() == 6, "Duplicate planned label.");
        foreach (var item in order)
        {
            string label = Text(item!.AsObject(), "label");
            Require(label.Length is > 0 and <= 64 && label.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_'), "Unsafe planned label.");
        }
        Require(Number(plan, "native_deadline_seconds") == 180 && Number(plan, "memory_limit_bytes") == 2147483648, "Capture limits changed.");
        foreach (string revision in new[] { "main", "candidate" }) _ = ExpectedFiles(plan, revision);
        foreach (var entry in Obj(plan, "shared_inputs_sha256"))
            foreach (string revision in new[] { "main", "candidate" }) Require(Text(ExpectedFiles(plan, revision), entry.Key) == entry.Value!.GetValue<string>(), "Shared fixture/configuration mismatch: " + entry.Key);
        return plan;
    }

    private static JsonObject ExpectedFiles(JsonObject plan, string revision)
    {
        JsonObject spec = Obj(Obj(plan, "revisions"), revision);
        string path = Text(spec, "expected_inputs_path");
        Require(ThroughputCapture.Digest(path) == Text(spec, "expected_inputs_sha256"), "Frozen expected-input manifest changed: " + revision);
        JsonObject files = Obj(Read(path), "files");
        Require(Text(files, ThroughputCapture.AssemblyPath) == Text(spec, "assembly_sha256"), "Expected PE and input manifest disagree.");
        Require(files.Count == Number(spec, "guarded_file_count"), "Expected file count differs.");
        foreach (var entry in files) Require(SafeRelative(entry.Key) && entry.Value is JsonValue && IsDigest(entry.Value.GetValue<string>()), "Invalid guarded-input entry.");
        return files;
    }

    internal static JsonObject Preflight(JsonObject plan)
    {
        string engine = Text(plan, "engine_path"), controller = Text(plan, "controller_path");
        Require(ThroughputCapture.Digest(engine) == Text(plan, "engine_sha256"), "Engine changed.");
        Require(ThroughputCapture.Digest(controller) == Text(plan, "controller_sha256"), "Controller changed.");
        foreach (string variable in new[] { "DOTNET_EnableEventPipe", "DOTNET_EventPipeConfig", "DOTNET_DiagnosticPorts", "DOTNET_EventPipeOutputPath",
                     "COMPlus_EnableEventPipe", "COMPlus_EventPipeConfig", "COMPlus_DiagnosticPorts", "CORECLR_ENABLE_PROFILING", "COR_ENABLE_PROFILING" })
            Require(string.IsNullOrEmpty(Environment.GetEnvironmentVariable(variable)), "Profiling environment is not part of this cohort: " + variable);
        foreach (var entry in Obj(plan, "required_environment")) Require(Environment.GetEnvironmentVariable(entry.Key) == entry.Value!.GetValue<string>(), "Environment mismatch: " + entry.Key);
        var revisions = new JsonObject();
        foreach (string revision in new[] { "main", "candidate" })
        {
            JsonObject spec = Obj(Obj(plan, "revisions"), revision);
            var snapshot = ThroughputCapture.CaptureInputs(new(Text(spec, "project"), "offline-preflight", Text(plan, "output_directory"), engine));
            Require(snapshot.Errors.Count == 0 && !snapshot.OverridePresent, string.Join("; ", snapshot.Errors));
            JsonObject files = JsonSerializer.SerializeToNode(snapshot.Files)!.AsObject();
            Require(JsonNode.DeepEquals(files, ExpectedFiles(plan, revision)), "Current guarded inputs differ from the frozen " + revision + " plan.");
            Require(snapshot.CompiledSourceCount == Number(spec, "compiled_source_count"), "Compile input count changed.");
            // CaptureInputs reports this offline utility as its own assembly;
            // the benchmark controller identity is checked independently above.
            revisions[revision] = new JsonObject { ["guarded_files"] = files.Count, ["compiled_sources"] = snapshot.CompiledSourceCount };
        }
        return new() { ["validation_passed"] = true, ["scope"] = "Read-only file/environment preflight; no engine or benchmark process launched.", ["revisions"] = revisions };
    }

    internal static Run ValidateOne(JsonObject plan, string label)
    {
        JsonObject run = Array(plan, "run_order").Select(n => n!.AsObject()).Single(n => Text(n, "label") == label);
        string revision = Text(run, "revision"), directory = Text(plan, "output_directory"), prefix = Path.Combine(directory, label);
        JsonObject spec = Obj(Obj(plan, "revisions"), revision), expected = ExpectedFiles(plan, revision);
        string outerPrefix = OuterPrefix(prefix);
        JsonObject receipt = Read(prefix + ".receipt.json"), launcher = Read(outerPrefix + ".launcher.json");
        Require(Text(receipt, "label") == label && Text(receipt, "prefix") == prefix && Text(receipt, "project") == Text(spec, "project"), "Receipt label/project/prefix mismatch.");
        Require(Number(receipt, "schema_version") == 1 && Bool(receipt, "passed") && Number(receipt, "native_exit_code") == 0 &&
            Bool(receipt, "native_joined") && Bool(receipt, "pipes_drained") && Bool(receipt, "inputs_unchanged") &&
            !Bool(receipt, "kill_requested") && !Bool(receipt, "test_process") && Array(receipt, "failures").Count == 0, "Native/controller outcome is not clean and complete.");
        Require(Number(receipt, "native_pid") > 0 && Number(receipt, "native_elapsed_ms") is > 0 and <= 180000 && Number(receipt, "deadline_seconds") == 180 &&
            Number(receipt, "memory_limit_bytes") == 2147483648 && Number(receipt, "memory_sample_period_ms") == 500 &&
            Number(receipt, "sampled_peak_private_bytes") is > 0 and <= 2147483648, "Native limits/measurement invalid.");
        Require(Number(receipt, "result_line_count") == 1 && Number(receipt, "runtime_error_line_count") == 0 && Array(receipt, "runtime_error_examples").Count == 0, "Receipt reports invalid result/error counts.");
        foreach (string key in new[] { "engine_sha256", "controller_sha256" }) Require(Text(receipt, key) == Text(plan, key), "Wrong " + key);
        Require(Text(receipt, "assembly_sha256") == Text(spec, "assembly_sha256") && Text(receipt, "fixture_sha256") == Text(expected, ThroughputCapture.FixturePath), "Wrong game/fixture identity.");
        Require(Text(receipt, "attempted_executable") == Text(plan, "engine_path"), "Wrong actual engine executable.");
        string[] nativeArgs = { "--headless", "--path", Text(spec, "project"), "--audio-driver", "Dummy", "--max-fps", "60", "res://" + ThroughputCapture.ScenePath, "--", "benchmark-label=" + label };
        Require(Strings(receipt, "native_arguments").SequenceEqual(nativeArgs), "Workload arguments differ.");
        string[] command = ControllerCommand(plan, label);
        Require(Number(launcher, "schema_version") == 1 && Text(launcher, "label") == label && Number(launcher, "exit_code") == 0 &&
            launcher["exception"] == null && Number(launcher, "pid") > 0 && Strings(launcher, "argv").SequenceEqual(command), "Actual controller invocation did not complete cleanly.");
        Require(Text(launcher, "receipt_sha256") == ThroughputCapture.Digest(prefix + ".receipt.json"), "Controller receipt changed after owning process completion.");
        Require(Text(launcher, "plan_sha256") == Text(plan, "loaded_plan_sha256"), "Launcher used another plan.");
        foreach (string stream in new[] { "out", "err" }) Require(Text(launcher, stream + "_sha256") == ThroughputCapture.Digest(outerPrefix + ".controller." + stream + ".log"), "Controller log changed.");
        var start = Time(receipt, "started_utc"); var end = Time(receipt, "completed_utc");
        Require(Time(launcher, "started_utc") >= Time(plan, "not_before_utc") && Time(launcher, "started_utc") <= start &&
            start <= Time(receipt, "native_started_utc") && Time(receipt, "native_started_utc") <= Time(receipt, "native_completed_utc") &&
            Time(receipt, "native_completed_utc") <= end && end <= Time(launcher, "completed_utc"), "Stale/inconsistent invocation times.");
        JsonObject artifacts = Obj(receipt, "artifact_sha256");
        Require(artifacts.Count == Suffixes.Length, "Missing or extra controller artifacts.");
        foreach (string suffix in Suffixes) Require(Text(artifacts, label + suffix) == ThroughputCapture.Digest(prefix + suffix), "Artifact missing or changed: " + suffix);
        foreach (string phase in new[] { "before", "after" })
        {
            JsonObject snapshot = Read(prefix + ".inputs-" + phase + ".json");
            Require(Array(snapshot, "errors").Count == 0 && !Bool(snapshot, "override_present"), "Invalid input guard.");
            foreach (string key in new[] { "engine_sha256", "controller_sha256" }) Require(Text(snapshot, key) == Text(plan, key), "Snapshot identity differs.");
            Require(JsonNode.DeepEquals(Obj(snapshot, "files"), expected) && Number(snapshot, "compiled_source_count") == Number(spec, "compiled_source_count"), "Guarded input map differs from frozen intended tree.");
            var captured = Time(snapshot, "captured_utc");
            Require(phase == "before" ? captured >= start && captured <= Time(receipt, "native_started_utc") : captured >= Time(receipt, "native_completed_utc") && captured <= end, "Snapshot is outside its process interval.");
        }
        Require(Number(receipt, "guarded_file_count") == expected.Count, "Guarded file count mismatch.");
        var validation = ThroughputCapture.ValidateOutput(File.ReadLines(prefix + ".out.log"), File.ReadLines(prefix + ".err.log"), label);
        Require(validation.Failures.Length == 0 && validation.Row != null, string.Join("; ", validation.Failures));
        JsonObject raw = Read(prefix + ".raw-result.json"), accepted = Read(prefix + ".json");
        Require(JsonNode.DeepEquals(raw, validation.Row), "Raw result does not equal this stdout result.");
        JsonObject stripped = accepted.DeepClone().AsObject();
        foreach (string field in new[] { "run_identity", "engine_exit_code", "engine_log_sha256" }) Require(stripped.Remove(field), "Accepted result lacks identity metadata.");
        Require(JsonNode.DeepEquals(stripped, raw), "Accepted numerical row differs from raw output.");
        Require(Number(accepted, "engine_exit_code") == 0 && Text(accepted, "engine_log_sha256") == Text(artifacts, label + ".log"), "Accepted result lacks exact clean exit/log proof.");
        JsonObject embedded = Obj(accepted, "run_identity"), identity = Read(prefix + ".identity.json");
        foreach (string key in new[] { "label", "started_utc", "assembly_sha256", "fixture_sha256", "engine_sha256", "controller_sha256", "scope" })
            Require(JsonNode.DeepEquals(embedded[key], receipt[key]) && JsonNode.DeepEquals(identity[key], receipt[key]), "Per-run identity mismatch: " + key);
        Require(JsonNode.DeepEquals(embedded["completed_utc"], receipt["completed_utc"]) && Text(embedded, "receipt") == prefix + ".receipt.json" &&
            Text(identity, "input_snapshot") == prefix + ".inputs-before.json" && Text(identity, "scene_sha256") == Text(expected, ThroughputCapture.ScenePath), "Sidecar/embedded identity mismatch.");
        foreach (string phase in new[] { "before", "after" }) Require(Text(embedded, "inputs_" + phase + "_sha256") == Text(artifacts, label + ".inputs-" + phase + ".json"), "Embedded snapshot hash mismatch.");
        Require(Number(raw, "render_width_metres") == 60000 && Number(raw, "initial_requested_tiles") >= 300 && Number(raw, "initial_active_tiles") == Number(raw, "initial_requested_tiles") &&
            (revision != "main" || Number(raw, "initial_requested_tiles") == 300), "Owner/width coverage differs from the preserved workload.");
        Require(Text(raw, "display") == "headless" && Text(raw, "renderer") == Text(plan, "renderer"), "Renderer/display changed.");
        foreach (string metric in Metrics) if (raw[metric] != null) _ = Number(raw, metric);
        return new(label, revision, raw, receipt, launcher, artifacts, Time(launcher, "started_utc"), Time(launcher, "completed_utc"));
    }

    internal static JsonObject Aggregate(JsonObject plan)
    {
        var valid = new List<Run>(); var outcomes = new JsonArray(); var failures = new List<string>();
        string directory = Text(plan, "output_directory");
        var labels = Array(plan, "run_order").Select(n => Text(n!.AsObject(), "label")).ToHashSet(StringComparer.Ordinal);
        foreach (string receipt in Directory.EnumerateFiles(directory, "*.receipt.json"))
            if (!labels.Contains(Path.GetFileName(receipt)[..^".receipt.json".Length])) failures.Add("Unexpected/stale capture receipt: " + Path.GetFileName(receipt));
        foreach (JsonObject item in Array(plan, "run_order").Select(n => n!.AsObject()))
        {
            string label = Text(item, "label");
            try { Run run = ValidateOne(plan, label); valid.Add(run); outcomes.Add(Describe(run)); }
            catch (Exception error)
            {
                failures.Add(label + ": " + error.Message);
                outcomes.Add(new JsonObject { ["label"] = label, ["status"] = Directory.EnumerateFiles(directory, label + ".*").Any() ? "rejected" : "not_started", ["reason"] = error.Message });
            }
        }
        for (int i = 1; i < valid.Count; i++) if (valid[i].Start < valid[i - 1].End) failures.Add("Actual controller invocations overlap or run out of order.");
        var report = new JsonObject { ["validation_passed"] = failures.Count == 0 && valid.Count == 6, ["runs"] = outcomes,
            ["failures"] = JsonSerializer.SerializeToNode(failures), ["summary"] = null, ["allowances"] = null, ["allowances_passed"] = false,
            ["scope"] = "Six fresh processes, original e6 local counterpart, unchanged 420m fixture. Native/guard validation precedes all aggregation. Numerical allowances are the existing CI rules; passing them is not acceptance of every performance metric. No loaded MVID is claimed. No pooling with previous cohorts." };
        if (!Bool(report, "validation_passed")) return report;
        var summaries = new JsonObject();
        foreach (string revision in new[] { "main", "candidate" })
        {
            Run[] group = valid.Where(r => r.Revision == revision).ToArray(); var summary = new JsonObject();
            foreach (string metric in Metrics) summary[metric] = Stats(group.Where(r => r.Row[metric] != null).Select(r => Number(r.Row, metric)));
            summary["controller_sampled_peak_private_bytes"] = Stats(group.Select(r => Number(r.Receipt, "sampled_peak_private_bytes")));
            summaries[revision] = summary;
        }
        var changes = new JsonObject();
        foreach (string metric in Obj(summaries, "main").Select(p => p.Key))
        {
            JsonObject? main = Obj(summaries, "main")[metric] as JsonObject, candidate = Obj(summaries, "candidate")[metric] as JsonObject;
            changes[metric] = main != null && candidate != null && Number(main, "n") == 3 && Number(candidate, "n") == 3 && Number(main, "median") > 0
                ? JsonValue.Create(100 * (Number(candidate, "median") / Number(main, "median") - 1)) : null;
        }
        var allowances = new JsonArray(); bool passed = true;
        foreach (var gate in Gates)
        {
            double main = Number(Obj(Obj(summaries, "main"), gate.Metric), "median"), candidate = Number(Obj(Obj(summaries, "candidate"), gate.Metric), "median");
            double maximum = main * gate.Ratio + gate.Margin; bool ok = candidate <= maximum; passed &= ok;
            allowances.Add(new JsonObject { ["metric"] = gate.Metric, ["ratio"] = gate.Ratio, ["margin_ms"] = gate.Margin, ["main_median"] = main, ["candidate_median"] = candidate, ["maximum"] = maximum, ["passed"] = ok });
        }
        report["summary"] = summaries; report["candidate_percent_change_of_medians"] = changes; report["allowances"] = allowances; report["allowances_passed"] = passed;
        return report;
    }

    private static JsonObject Describe(Run run)
    {
        var metrics = new JsonObject(); foreach (string metric in Metrics) metrics[metric] = run.Row[metric]?.DeepClone();
        var hashes = run.Artifacts.DeepClone().AsObject();
        string prefix = Text(run.Receipt, "prefix"); hashes[run.Label + ".receipt.json"] = ThroughputCapture.Digest(prefix + ".receipt.json");
        hashes["launcher/" + run.Label + ".launcher.json"] = ThroughputCapture.Digest(OuterPrefix(prefix) + ".launcher.json");
        return new() { ["label"] = run.Label, ["revision"] = run.Revision, ["status"] = "validated", ["native_exit_code"] = Number(run.Receipt, "native_exit_code"),
            ["native_elapsed_ms"] = Number(run.Receipt, "native_elapsed_ms"), ["controller_sampled_peak_private_bytes"] = Number(run.Receipt, "sampled_peak_private_bytes"),
            ["assembly_sha256"] = Text(run.Receipt, "assembly_sha256"), ["guarded_file_count"] = Number(run.Receipt, "guarded_file_count"),
            ["metrics"] = metrics, ["artifact_sha256"] = hashes };
    }

    internal static string[] ControllerCommand(JsonObject plan, string label)
    {
        var run = Array(plan, "run_order").Select(n => n!.AsObject()).Single(n => Text(n, "label") == label);
        return new[] { Text(plan, "dotnet_path"), Text(plan, "controller_path"), "throughput-capture", "--project", Text(Obj(Obj(plan, "revisions"), Text(run, "revision")), "project"), "--label", label, "--output", Text(plan, "output_directory") };
    }
    internal static string OuterPrefix(string nativePrefix) => Path.Combine(Path.GetDirectoryName(nativePrefix)!, "launcher", Path.GetFileName(nativePrefix));
    internal static JsonObject? Stats(IEnumerable<double> source) { double[] values = source.Order().ToArray(); return values.Length == 0 ? null : new() { ["n"] = values.Length, ["median"] = (values[(values.Length - 1) / 2] + values[values.Length / 2]) / 2, ["min"] = values[0], ["max"] = values[^1] }; }
    internal static JsonObject Read(string path)
    {
        using var document = JsonDocument.Parse(File.ReadAllBytes(path)); RejectDuplicates(document.RootElement);
        return JsonNode.Parse(document.RootElement.GetRawText())!.AsObject();
    }
    private static void RejectDuplicates(JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.Object)
        { var names = new HashSet<string>(StringComparer.Ordinal); foreach (var item in value.EnumerateObject()) { Require(names.Add(item.Name), "Duplicate JSON property: " + item.Name); RejectDuplicates(item.Value); } }
        else if (value.ValueKind == JsonValueKind.Array) foreach (var item in value.EnumerateArray()) RejectDuplicates(item);
    }
    internal static JsonObject Obj(JsonObject node, string key) => node[key]?.AsObject() ?? throw new InvalidDataException("Missing object: " + key);
    internal static JsonArray Array(JsonObject node, string key) => node[key]?.AsArray() ?? throw new InvalidDataException("Missing array: " + key);
    internal static string Text(JsonObject node, string key) => node[key]?.GetValue<string>() ?? throw new InvalidDataException("Missing string: " + key);
    internal static bool Bool(JsonObject node, string key) => node[key]?.GetValue<bool>() ?? throw new InvalidDataException("Missing boolean: " + key);
    internal static double Number(JsonObject node, string key) { double value = node[key]?.Deserialize<double>() ?? throw new InvalidDataException("Missing number: " + key); Require(double.IsFinite(value), "Nonfinite number: " + key); return value; }
    internal static DateTimeOffset Time(JsonObject node, string key) => DateTimeOffset.Parse(Text(node, key), CultureInfo.InvariantCulture, DateTimeStyles.None);
    internal static IEnumerable<string> Strings(JsonObject node, string key) => Array(node, key).Select(n => n?.GetValue<string>() ?? throw new InvalidDataException("Null string array item."));
    internal static bool IsDigest(string value) => value.Length == 64 && value.All(c => char.IsAsciiHexDigit(c) && !char.IsUpper(c));
    internal static bool SafeRelative(string value) => !Path.IsPathRooted(value) && value.Split('/').All(p => p.Length > 0 && p is not ("." or "..")) && !value.Contains('\\');
    internal static void Require(bool condition, string message) { if (!condition) throw new InvalidDataException(message); }
}
