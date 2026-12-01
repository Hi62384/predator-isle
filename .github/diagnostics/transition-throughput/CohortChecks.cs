using System.Text.Json;
using System.Text.Json.Nodes;
using static Program;

// Pure protocol counterexamples, not fabricated performance observations.
// No process, engine, network, build or capture is launched by these checks.
internal static class CohortChecks
{
    private static string Hash(char value) => new(value, 64);
    private static void Save(string path, object value) => File.WriteAllText(path, JsonSerializer.Serialize(value, ThroughputCapture.JsonOptions));
    private static readonly string[] Revisions = { "main", "candidate", "candidate", "main", "main", "candidate" };
    private static readonly string[] Labels = { "main-test-1", "candidate-test-1", "candidate-test-2", "main-test-2", "main-test-3", "candidate-test-3" };

    internal static int Run(string output)
    {
        output = Path.GetFullPath(output);
        if (Directory.Exists(output)) { Console.Error.WriteLine("Self-check output must be new."); return 1; }
        Directory.CreateDirectory(output); var cases = new JsonArray(); int checks = 0;
        try
        {
            Case("clean-six", (_, _) => { }, true, true);
            Case("native-zero-leak", (p, prefix) => { File.WriteAllText(prefix + ".err.log", "WARNING: 1 RID of type JoltShape3D was leaked.\n"); Rehash(prefix); }, false);
            Case("native-nonzero-with-result", (p, prefix) => { Mutate(prefix + ".receipt.json", d => d["native_exit_code"] = 139); Rehash(prefix); }, false);
            Case("outer-controller-failed", (_, prefix) => Mutate(OuterPrefix(prefix) + ".launcher.json", d => d["exit_code"] = 1), false);
            Case("native-not-joined", (p, prefix) => { Mutate(prefix + ".receipt.json", d => d["native_joined"] = false); Rehash(prefix); }, false);
            Case("pipes-not-drained", (p, prefix) => { Mutate(prefix + ".receipt.json", d => d["pipes_drained"] = false); Rehash(prefix); }, false);
            Case("native-killed", (p, prefix) => { Mutate(prefix + ".receipt.json", d => d["kill_requested"] = true); Rehash(prefix); }, false);
            Case("changed-after-guard", (p, prefix) => { Mutate(prefix + ".inputs-after.json", d => Obj(d, "files")[ThroughputCapture.FixturePath] = Hash('f')); Rehash(prefix); }, false);
            Case("wrong-both-guards", (p, prefix) => { foreach (string phase in new[] { "before", "after" }) Mutate(prefix + ".inputs-" + phase + ".json", d => Obj(d, "files")[ThroughputCapture.FixturePath] = Hash('f')); Rehash(prefix); }, false);
            Case("override-active", (p, prefix) => { Mutate(prefix + ".inputs-before.json", d => d["override_present"] = true); Rehash(prefix); }, false);
            Case("wrong-pe", (p, prefix) => { Mutate(prefix + ".receipt.json", d => d["assembly_sha256"] = Hash('f')); Rehash(prefix); }, false);
            Case("wrong-controller", (p, prefix) => { Mutate(prefix + ".receipt.json", d => d["controller_sha256"] = Hash('f')); Rehash(prefix); }, false);
            Case("wrong-fixture", (p, prefix) => { Mutate(prefix + ".receipt.json", d => d["fixture_sha256"] = Hash('f')); Rehash(prefix); }, false);
            Case("workload-argument", (p, prefix) => { Mutate(prefix + ".receipt.json", d => Array(d, "native_arguments").Add("trace")); Rehash(prefix); }, false);
            Case("loosened-memory-bound", (p, prefix) => { Mutate(prefix + ".receipt.json", d => d["memory_limit_bytes"] = 4294967296L); Rehash(prefix); }, false);
            Case("elapsed-deadline-violation", (p, prefix) => { Mutate(prefix + ".receipt.json", d => d["native_elapsed_ms"] = 180001); Rehash(prefix); }, false);
            Case("stale-interval", (p, prefix) => { Mutate(OuterPrefix(prefix) + ".launcher.json", d => d["started_utc"] = "2025-01-01T00:00:00Z"); Rehash(prefix); }, false);
            Case("duplicate-result", (p, prefix) => { string line = File.ReadAllText(prefix + ".out.log"); File.AppendAllText(prefix + ".out.log", line); Rehash(prefix); }, false);
            Case("stderr-result", (p, prefix) => { File.WriteAllText(prefix + ".err.log", File.ReadAllText(prefix + ".out.log")); Rehash(prefix); }, false);
            Case("duplicate-json-key", (p, prefix) => { string line = File.ReadAllText(prefix + ".out.log"); File.WriteAllText(prefix + ".out.log", line.Replace("\"holes\":0", "\"holes\":0,\"holes\":0", StringComparison.Ordinal)); Rehash(prefix); }, false);
            Case("coverage-hole", (p, prefix) => ChangeRow(prefix, d => d["holes"] = 1), false);
            Case("short-route", (p, prefix) => ChangeRow(prefix, d => d["distance_metres"] = 419), false);
            Case("invalid-gate-metric", (p, prefix) => ChangeRow(prefix, d => d["streaming_p99_ms"] = "NaN"), false);
            Case("different-accepted-row", (p, prefix) => { Mutate(prefix + ".json", d => d["first_visible_ms"] = 1); Rehash(prefix); }, false);
            Case("tampered-log", (_, prefix) => File.AppendAllText(prefix + ".out.log", "after-hash\n"), false);
            Case("missing-artifact", (_, prefix) => File.Delete(prefix + ".raw-result.json"), false);
            Case("missing-run", (_, prefix) => File.Delete(prefix + ".receipt.json"), false);
            Case("stale-rejected-attempt", (_, prefix) => File.WriteAllText(prefix + ".rejected-old.receipt.json", "{}"), false);
            Case("overlapping-processes", (p, prefix) =>
            {
                string previous = OuterPrefix(Path.Combine(Text(p, "output_directory"), Labels[0])) + ".launcher.json";
                Mutate(previous, d => d["completed_utc"] = "2026-01-01T00:02:00Z");
            }, false);
            Case("numerical-regression", (p, _) =>
            {
                foreach (string label in Labels.Where(l => l.StartsWith("candidate", StringComparison.Ordinal)))
                    ChangeRow(Path.Combine(Text(p, "output_directory"), label), d => d["first_visible_ms"] = 1000);
            }, true, false);
            Require(Stats(new[] { 1d, 3d })!["median"]!.GetValue<double>() == 2, "Even optional sample median is wrong."); checks++;
            string layout = Path.Combine(output, "transport-prefix-isolation"), nativePrefix = Path.Combine(layout, "fresh-label");
            Directory.CreateDirectory(Path.GetDirectoryName(OuterPrefix(nativePrefix))!);
            foreach (string suffix in new[] { ".launcher.json", ".controller.out.log", ".controller.err.log" }) File.WriteAllText(OuterPrefix(nativePrefix) + suffix, "");
            Require(!Directory.EnumerateFiles(layout, "fresh-label.*").Any(), "Outer logs must not reserve the native controller's fresh prefix."); checks++;
            File.WriteAllText(nativePrefix + ".receipt.json", "{}");
            Require(Directory.EnumerateFiles(layout, "fresh-label.*").Any(), "A real prior native receipt must still trigger the existing stale-prefix guard."); checks++;
            ThroughputCapture.SaveNew(Path.Combine(output, "selfchecks.json"), new { passed = true, checks, cases,
                scope = "Synthetic offline evidence only; no actual engine, controller child or performance measurement." });
            Console.WriteLine($"Throughput cohort offline self-checks: PASS {checks}"); return 0;
        }
        catch (Exception error)
        { ThroughputCapture.SaveNew(Path.Combine(output, "selfchecks.json"), new { passed = false, checks, cases, failure = error.ToString() }); Console.Error.WriteLine(error); return 1; }

        void Case(string name, Action<JsonObject, string> mutate, bool expectedValidation, bool expectedAllowances = false)
        {
            JsonObject plan = Fixture(Path.Combine(output, name));
            string prefix = Path.Combine(Text(plan, "output_directory"), Labels[1]);
            mutate(plan, prefix); JsonObject report = Aggregate(plan);
            Require(Bool(report, "validation_passed") == expectedValidation, name + ": validation outcome differs."); checks++;
            Require(Bool(report, "allowances_passed") == expectedAllowances, name + ": allowance outcome differs."); checks++;
            Require(expectedValidation || (report["summary"] == null && report["allowances"] == null), name + ": invalid cohort acquired medians."); checks++;
            Save(Path.Combine(Text(plan, "output_directory"), "offline-validation.json"), report);
            cases.Add(new JsonObject { ["name"] = name, ["validation_passed"] = expectedValidation, ["allowances_passed"] = expectedAllowances });
        }
    }

    private static JsonObject Fixture(string root)
    {
        Directory.CreateDirectory(root); Directory.CreateDirectory(Path.Combine(root, "launcher"));
        var plan = new JsonObject { ["schema_version"] = 1, ["not_before_utc"] = "2026-01-01T00:00:00Z", ["output_directory"] = root,
            ["engine_path"] = "/synthetic/godot", ["engine_sha256"] = Hash('e'), ["controller_path"] = "/synthetic/controller.dll", ["controller_sha256"] = Hash('c'),
            ["dotnet_path"] = "/synthetic/dotnet", ["renderer"] = "mobile", ["native_deadline_seconds"] = 180, ["memory_limit_bytes"] = 2147483648L,
            ["required_environment"] = new JsonObject(), ["shared_inputs_sha256"] = new JsonObject { [ThroughputCapture.FixturePath] = Hash('d'), [ThroughputCapture.ScenePath] = Hash('d') },
            ["run_order"] = new JsonArray(Labels.Select((label, i) => (JsonNode)new JsonObject { ["label"] = label, ["revision"] = Revisions[i] }).ToArray()), ["revisions"] = new JsonObject() };
        foreach (string revision in new[] { "main", "candidate" })
        {
            string pe = Hash(revision == "main" ? 'a' : 'b');
            var files = new JsonObject { [ThroughputCapture.AssemblyPath] = pe, [ThroughputCapture.FixturePath] = Hash('d'), [ThroughputCapture.ScenePath] = Hash('d') };
            string path = Path.Combine(root, revision + "-expected.json"); Save(path, new JsonObject { ["files"] = files });
            Obj(plan, "revisions")[revision] = new JsonObject { ["project"] = "/synthetic/" + revision, ["assembly_sha256"] = pe, ["expected_inputs_path"] = path,
                ["expected_inputs_sha256"] = ThroughputCapture.Digest(path), ["guarded_file_count"] = 3, ["compiled_source_count"] = 1 };
        }
        string planPath = Path.Combine(root, "plan.json"); Save(planPath, plan); plan = LoadPlan(planPath);
        for (int i = 0; i < Labels.Length; i++)
        {
            string label = Labels[i], revision = Revisions[i], prefix = Path.Combine(root, label);
            var spec = Obj(Obj(plan, "revisions"), revision); var files = Obj(Read(Text(spec, "expected_inputs_path")), "files");
            var time = DateTimeOffset.Parse("2026-01-01T00:01:00Z").AddSeconds(i * 3);
            string Stamp(double seconds) => time.AddSeconds(seconds).ToString("O");
            var row = new JsonObject(); foreach (string metric in Metrics) row[metric] = 10;
            row["label"] = label; row["holes"] = 0; row["coverage_samples"] = 100; row["distance_metres"] = 420;
            row["first_visible_ms"] = 100; row["render_width_metres"] = 60000; row["initial_requested_tiles"] = 300; row["initial_active_tiles"] = 300;
            row["display"] = "headless"; row["renderer"] = "mobile";
            Save(prefix + ".raw-result.json", row); File.WriteAllText(prefix + ".out.log", ThroughputCapture.ResultPrefix + row.ToJsonString() + "\n"); File.WriteAllText(prefix + ".err.log", "");
            var receipt = new JsonObject { ["schema_version"] = 1, ["label"] = label, ["project"] = Text(spec, "project"), ["prefix"] = prefix,
                ["started_utc"] = Stamp(.1), ["completed_utc"] = Stamp(1.4), ["native_started_utc"] = Stamp(.3), ["native_completed_utc"] = Stamp(1.2),
                ["passed"] = true, ["native_pid"] = i + 100, ["native_exit_code"] = 0, ["native_elapsed_ms"] = 900,
                ["deadline_seconds"] = 180, ["memory_limit_bytes"] = 2147483648L, ["memory_sample_period_ms"] = 500, ["sampled_peak_private_bytes"] = 1000000,
                ["kill_requested"] = false, ["native_joined"] = true, ["pipes_drained"] = true, ["test_process"] = false, ["inputs_unchanged"] = true,
                ["native_arguments"] = JsonSerializer.SerializeToNode(new[] { "--headless", "--path", Text(spec, "project"), "--audio-driver", "Dummy", "--max-fps", "60", "res://" + ThroughputCapture.ScenePath, "--", "benchmark-label=" + label }),
                ["attempted_executable"] = Text(plan, "engine_path"), ["engine_sha256"] = Text(plan, "engine_sha256"), ["assembly_sha256"] = Text(spec, "assembly_sha256"),
                ["fixture_sha256"] = Hash('d'), ["controller_sha256"] = Text(plan, "controller_sha256"), ["guarded_file_count"] = files.Count,
                ["result_line_count"] = 1, ["runtime_error_line_count"] = 0, ["runtime_error_examples"] = new JsonArray(), ["failures"] = new JsonArray(), ["scope"] = "synthetic offline self-check" };
            Save(prefix + ".receipt.json", receipt);
            foreach (string phase in new[] { "before", "after" }) Save(prefix + ".inputs-" + phase + ".json", new JsonObject {
                ["captured_utc"] = Stamp(phase == "before" ? .2 : 1.3), ["files"] = files.DeepClone(), ["errors"] = new JsonArray(), ["override_present"] = false,
                ["engine_sha256"] = Text(plan, "engine_sha256"), ["controller_sha256"] = Text(plan, "controller_sha256"), ["compiled_source_count"] = 1 });
            var identity = new JsonObject(); foreach (string key in new[] { "label", "started_utc", "assembly_sha256", "fixture_sha256", "engine_sha256", "controller_sha256", "scope" }) identity[key] = receipt[key]!.DeepClone();
            identity["scene_sha256"] = Hash('d'); identity["input_snapshot"] = prefix + ".inputs-before.json"; Save(prefix + ".identity.json", identity);
            var accepted = row.DeepClone().AsObject(); var embedded = identity.DeepClone().AsObject(); embedded.Remove("scene_sha256"); embedded.Remove("input_snapshot");
            embedded["completed_utc"] = Stamp(1.4); embedded["receipt"] = prefix + ".receipt.json";
            accepted["run_identity"] = embedded; accepted["engine_exit_code"] = 0; Save(prefix + ".json", accepted);
            File.WriteAllText(OuterPrefix(prefix) + ".controller.out.log", "synthetic\n"); File.WriteAllText(OuterPrefix(prefix) + ".controller.err.log", "");
            Save(OuterPrefix(prefix) + ".launcher.json", new JsonObject { ["schema_version"] = 1, ["label"] = label, ["argv"] = JsonSerializer.SerializeToNode(ControllerCommand(plan, label)),
                ["started_utc"] = Stamp(0), ["completed_utc"] = Stamp(1.5), ["exit_code"] = 0, ["exception"] = null, ["pid"] = i + 200, ["plan_sha256"] = Text(plan, "loaded_plan_sha256") });
            Rehash(prefix);
        }
        return plan;
    }

    private static void ChangeRow(string prefix, Action<JsonObject> change)
    {
        JsonObject raw = Read(prefix + ".raw-result.json"); change(raw); Save(prefix + ".raw-result.json", raw);
        File.WriteAllText(prefix + ".out.log", ThroughputCapture.ResultPrefix + raw.ToJsonString() + "\n");
        JsonObject old = Read(prefix + ".json"); foreach (string key in new[] { "run_identity", "engine_exit_code", "engine_log_sha256" }) raw[key] = old[key]?.DeepClone();
        Save(prefix + ".json", raw); Rehash(prefix);
    }
    private static void Mutate(string path, Action<JsonObject> action) { JsonObject document = Read(path); action(document); Save(path, document); }
    private static void Rehash(string prefix)
    {
        File.WriteAllText(prefix + ".log", File.ReadAllText(prefix + ".out.log") + File.ReadAllText(prefix + ".err.log"));
        JsonObject accepted = Read(prefix + ".json"); accepted["engine_log_sha256"] = ThroughputCapture.Digest(prefix + ".log");
        foreach (string phase in new[] { "before", "after" }) Obj(accepted, "run_identity")["inputs_" + phase + "_sha256"] = ThroughputCapture.Digest(prefix + ".inputs-" + phase + ".json");
        Save(prefix + ".json", accepted);
        JsonObject receipt = Read(prefix + ".receipt.json"), artifacts = new();
        foreach (string suffix in Suffixes) artifacts[Path.GetFileName(prefix) + suffix] = ThroughputCapture.Digest(prefix + suffix);
        receipt["artifact_sha256"] = artifacts; Save(prefix + ".receipt.json", receipt);
        Mutate(OuterPrefix(prefix) + ".launcher.json", launcher => {
            launcher["receipt_sha256"] = ThroughputCapture.Digest(prefix + ".receipt.json");
            launcher["out_sha256"] = ThroughputCapture.Digest(OuterPrefix(prefix) + ".controller.out.log"); launcher["err_sha256"] = ThroughputCapture.Digest(OuterPrefix(prefix) + ".controller.err.log");
        });
    }
}
