using System.Diagnostics;
using System.Text.Json;

// No Godot is launched. These checks exercise the production validator/guard
// and the real owning-process path using short-lived children of this runner.
internal static class ThroughputCaptureChecks
{
    private static int checks;
    private static void Require(bool condition, string message)
    { checks++; if (!condition) throw new InvalidOperationException(message); }

    internal static async Task<int> RunAsync(string[] args)
    {
        if (args.Length != 2 || args[0] != "--output")
            throw new ArgumentException("Use throughput-controller-checks --output PATH.");
        string output = Path.GetFullPath(args[1]);
        Directory.CreateDirectory(output);
        string root = Path.Combine(output, "controller-checks-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        checks = 0;
        var results = new List<object>();
        string? failure = null;
        DateTime started = DateTime.UtcNow;
        try
        {
            ValidatePureCases();
            string project = MakeProject(Path.Combine(root, "project"));
            string self = Environment.ProcessPath ?? throw new InvalidOperationException("Current process executable is unknown.");
            var options = new ThroughputCapture.Options(project, "clean", Path.Combine(root, "captures"), self);
            var guard = ThroughputCapture.CaptureInputs(options);
            Require(guard.Errors.Count == 0, "Synthetic explicit compile inventory should be valid: " + string.Join("; ", guard.Errors));
            Require(ThroughputCapture.SameInputs(guard, ThroughputCapture.CaptureInputs(options)), "Unchanged endpoint guards must match.");
            Require(guard.CompiledSourceCount == 2, "Both explicit C# compile globs must be inventoried.");
            foreach (string relative in new[] { "scripts/csharp/Fake.cs", "config/input.tres", "scenes/main.tscn", "shaders/test.gdshader",
                         "data/caves/baked.res", "project.godot", "global.json", "NuGet.Config", "Directory.Build.props", ThroughputCapture.AssemblyPath })
            {
                string path = Path.Combine(project, relative);
                byte[] original = File.ReadAllBytes(path);
                DateTime originalTime = File.GetLastWriteTimeUtc(path);
                byte[] changed = (byte[])original.Clone(); changed[0] ^= 1;
                File.WriteAllBytes(path, changed); File.SetLastWriteTimeUtc(path, originalTime);
                Require(!ThroughputCapture.SameInputs(guard, ThroughputCapture.CaptureInputs(options)), "Same-size, same-timestamp mutation was missed: " + relative);
                File.WriteAllBytes(path, original); File.SetLastWriteTimeUtc(path, originalTime);
            }
            string added = Path.Combine(project, "scripts/csharp/Added.cs");
            File.WriteAllText(added, "// additional compiled input");
            Require(!ThroughputCapture.SameInputs(guard, ThroughputCapture.CaptureInputs(options)), "Added source must change inventory.");
            File.Delete(added);
            string removed = Path.Combine(project, "config/input.tres"); byte[] saved = File.ReadAllBytes(removed);
            File.Delete(removed);
            Require(!ThroughputCapture.SameInputs(guard, ThroughputCapture.CaptureInputs(options)), "Removed input must change inventory.");
            File.WriteAllBytes(removed, saved);
            string forbidden = Path.Combine(project, "override.cfg"); File.WriteAllText(forbidden, "[rendering]\n");
            Require(!ThroughputCapture.SameInputs(guard, ThroughputCapture.CaptureInputs(options)), "An override must fail closed.");
            File.Delete(forbidden);
            Require(ThroughputCapture.SameInputs(guard, ThroughputCapture.CaptureInputs(options)), "Restored byte-identical inputs should recover.");
            string projectFile = Path.Combine(project, "PredatorIsle.csproj"); string projectText = File.ReadAllText(projectFile);
            File.WriteAllText(projectFile, projectText.Replace("</ItemGroup>", "<Compile Include=\"../external.cs\"/></ItemGroup>", StringComparison.Ordinal));
            Require(ThroughputCapture.CaptureInputs(options).Errors.Any(x => x.Contains("compile", StringComparison.OrdinalIgnoreCase)), "Unknown compile inputs must fail closed.");
            File.WriteAllText(projectFile, projectText);
            string assembly = Path.Combine(project, ThroughputCapture.AssemblyPath); DateTime assemblyTime = File.GetLastWriteTimeUtc(assembly);
            File.SetLastWriteTimeUtc(assembly, DateTime.UtcNow.AddDays(-1));
            Require(ThroughputCapture.CaptureInputs(options).Errors.Any(x => x.Contains("older", StringComparison.Ordinal)), "Stale target PE must be rejected before launch.");
            File.SetLastWriteTimeUtc(assembly, assemblyTime);

            async Task<ThroughputCapture.Receipt> Capture(string mode, int? deadlineMs = null, long? memory = null)
            {
                var request = options with { Label = mode };
                var limits = new ThroughputCapture.Limits(TimeSpan.FromMilliseconds(deadlineMs ?? 10000), memory ?? ThroughputCapture.MemoryLimitBytes);
                var receipt = await ThroughputCapture.CaptureAsync(request, ChildStart(request, mode), limits);
                results.Add(new { mode, receipt = receipt.Prefix + ".receipt.json", receipt.Passed, receipt.NativeExitCode });
                Require(File.Exists(receipt.Prefix + ".inputs-before.json") && File.Exists(receipt.Prefix + ".inputs-after.json"), mode + ": both endpoint guards must survive every outcome.");
                Require(receipt.NativePid > 0 && receipt.NativeJoined && receipt.PipesDrained, mode + ": actual child must be owned, joined and drained.");
                return receipt;
            }
            var clean = await Capture("clean");
            Require(clean.Passed && clean.NativeExitCode == 0 && clean.InputsUnchanged == true, "Clean child result must be accepted.");
            Require(File.Exists(clean.Prefix + ".json"), "Accepted result must be written for the unchanged aggregate.");
            string cleanHash = ThroughputCapture.Digest(clean.Prefix + ".json");
            string receiptHash = ThroughputCapture.Digest(clean.Prefix + ".receipt.json");
            var stale = await ThroughputCapture.CaptureAsync(options, ChildStart(options, "clean"));
            Require(!stale.Passed && stale.NativePid == null && stale.Prefix != clean.Prefix && stale.InputsUnchanged == true, "Stale label must be rejected before launch in a separate receipt.");
            Require(ThroughputCapture.Digest(clean.Prefix + ".json") == cleanHash && ThroughputCapture.Digest(clean.Prefix + ".receipt.json") == receiptHash, "Stale rejection must not replace earlier evidence.");
            foreach (string mode in new[] { "leak", "nonzero", "duplicate", "mutation" })
            {
                var receipt = await Capture(mode);
                Require(!receipt.Passed && !File.Exists(receipt.Prefix + ".json"), mode + ": rejected process must never produce an accepted aggregate input.");
                if (mode == "leak") Require(receipt.NativeExitCode == 0 && receipt.RuntimeErrorLineCount == 1 && receipt.InputsUnchanged == true, "Zero exit plus ObjectDB leak must fail independently of unchanged inputs.");
                if (mode == "nonzero") Require(receipt.NativeExitCode == 9 && receipt.ResultLineCount == 1 && receipt.InputsUnchanged == true, "Semantic success cannot override the actual nonzero exit.");
                if (mode == "duplicate") Require(receipt.ResultLineCount == 2, "Both result rows must be retained and rejected.");
                if (mode == "mutation") Require(receipt.NativeExitCode == 0 && receipt.InputsUnchanged == false, "Clean result cannot override changed configuration.");
            }
            var timeout = await Capture("timeout", deadlineMs: 150);
            Require(!timeout.Passed && timeout.KillRequested && timeout.Failures.Any(x => x.Contains("deadline", StringComparison.Ordinal)), "Deadline must stop and join only the owned child.");
            var limited = await Capture("memory", memory: 1);
            Require(!limited.Passed && limited.KillRequested && limited.SampledPeakPrivateBytes > 1 && limited.Failures.Any(x => x.Contains("private-memory", StringComparison.Ordinal)), "Sampled private-memory limit must stop the owned child.");
            var killOptions = options with { Label = "kill-failure" };
            var killFailure = await ThroughputCapture.CaptureAsync(killOptions, ChildStart(killOptions, "kill-failure"),
                new ThroughputCapture.Limits(TimeSpan.FromMilliseconds(1), ThroughputCapture.MemoryLimitBytes),
                _ => throw new IOException("Injected termination request failure"));
            Require(!killFailure.Passed && killFailure.KillRequested && killFailure.NativeJoined && killFailure.PipesDrained && killFailure.NativeExitCode == 0 &&
                killFailure.Failures.Any(x => x.Contains("termination request failed", StringComparison.Ordinal)),
                "Termination errors must remain failures and must not bypass the bounded join/drain of a naturally exiting owned child.");
            var launch = options with { Label = "launch-failure" };
            var start = ChildStart(launch, "clean"); start.FileName = Path.Combine(root, "missing-executable");
            var failed = await ThroughputCapture.CaptureAsync(launch, start);
            Require(!failed.Passed && failed.NativePid == null && failed.NativeExitCode == null && failed.InputsUnchanged == true && File.Exists(failed.Prefix + ".inputs-after.json"), "Launch failure still requires an after guard and explicit unavailable native exit.");
            using var recorded = JsonDocument.Parse(File.ReadAllText(failed.Prefix + ".receipt.json"));
            Require(!recorded.RootElement.GetProperty("passed").GetBoolean() && recorded.RootElement.GetProperty("native_exit_code").ValueKind == JsonValueKind.Null, "Failure receipt must agree with actual process outcome.");
        }
        catch (Exception error) { failure = error.ToString(); }
        ThroughputCapture.SaveNew(Path.Combine(root, "receipt.json"), new { passed = failure == null, checks, started_utc = started,
            completed_utc = DateTime.UtcNow, failure, results, controller_sha256 = ThroughputCapture.Digest(typeof(ThroughputCaptureChecks).Assembly.Location),
            scope = "Pure validation, temporary input guards and owned lightweight .NET children only. No Godot, game correctness, timing or performance acceptance claim." });
        Console.WriteLine($"throughput-controller-checks: {(failure == null ? "PASS" : "FAIL")} ({checks} checks); {root}/receipt.json");
        if (failure != null) Console.Error.WriteLine(failure);
        return failure == null ? 0 : 1;
    }

    private static void ValidatePureCases()
    {
        string good = ThroughputCapture.ResultPrefix + Semantic("probe");
        Require(ThroughputCapture.ValidateOutput(new[] { good }, Array.Empty<string>(), "probe").Failures.Length == 0, "Valid unchanged comparison inputs must pass.");
        foreach (string error in new[] { "ERROR: ordinary engine failure", "SCRIPT ERROR: failure", "Assertion failed", "Parse Error", "FATAL crash",
                     "Unhandled exception", "WARNING: ObjectDB instances leaked at exit", "WARNING: 1 RID of type JoltShape3D was leaked.",
                     "ERROR: 2 resources still in use at exit", "InvalidOperationException: Disposable not registered", "InvalidOperationException: Handle is not initialized" })
            Require(ThroughputCapture.ValidateOutput(new[] { good }, new[] { error }, "probe").Failures.Length != 0, "Runtime error was incorrectly accepted: " + error);
        Require(!ThroughputCapture.IsRuntimeError("WARNING: audio device unavailable"), "Unrelated warnings are not invented failure conditions.");
        foreach (string[] rows in new[] { Array.Empty<string>(), new[] { good, good }, new[] { "THROUGHPUT_RESULT not-json" },
                     new[] { good.Replace("\"label\":\"probe\"", "\"label\":\"other\"", StringComparison.Ordinal) },
                     new[] { good.Replace("\"holes\":0", "\"holes\":1", StringComparison.Ordinal) },
                     new[] { good.Replace("\"distance_metres\":420", "\"distance_metres\":419", StringComparison.Ordinal) },
                     new[] { good.Replace("\"coverage_samples\":1", "\"coverage_samples\":0", StringComparison.Ordinal) },
                     new[] { good.Replace("\"streaming_p95_ms\":1", "\"streaming_p95_ms\":-1", StringComparison.Ordinal) },
                     new[] { good.Replace("\"streaming_p95_ms\":1", "\"streaming_p95_ms\":1e999", StringComparison.Ordinal) },
                     new[] { good.Replace("\"holes\":0", "\"holes\":0,\"holes\":0", StringComparison.Ordinal) } })
            Require(ThroughputCapture.ValidateOutput(rows, Array.Empty<string>(), "probe").Failures.Length != 0, "Malformed, stale, incomplete or duplicate result was accepted.");
        Require(ThroughputCapture.ValidateOutput(Array.Empty<string>(), new[] { good }, "probe").Failures.Length != 0, "A stderr result cannot substitute for the fixture's stdout.");
    }

    private static string Semantic(string label) => JsonSerializer.Serialize(new { label, holes = 0, coverage_samples = 1, distance_metres = 420,
        first_visible_ms = 1, terrain_complete_ms = 1, initial_complete_ms = 1, cave_discovery_ms = 1,
        streaming_p95_ms = 1, streaming_p99_ms = 1, settle_after_flight_ms = 0, headless_process_p95_ms = 1 });

    internal static async Task<int> ChildAsync(string[] args)
    {
        if (args.Length != 3) return 2;
        string mode = args[0], label = args[1], project = args[2];
        if (mode is "timeout" or "memory") { await Task.Delay(TimeSpan.FromSeconds(30)); return 0; }
        if (mode == "kill-failure") await Task.Delay(TimeSpan.FromMilliseconds(150));
        Console.WriteLine(ThroughputCapture.ResultPrefix + Semantic(label));
        if (mode == "duplicate") Console.WriteLine(ThroughputCapture.ResultPrefix + Semantic(label));
        if (mode == "leak") Console.Error.WriteLine("WARNING: ObjectDB instances leaked at exit (run with --verbose for details).");
        if (mode == "mutation") File.AppendAllText(Path.Combine(project, "config/input.tres"), "\n# changed by owned controller self-check\n");
        return mode == "nonzero" ? 9 : 0;
    }

    private static ProcessStartInfo ChildStart(ThroughputCapture.Options options, string mode)
    {
        string self = Environment.ProcessPath ?? throw new InvalidOperationException("Current executable is unknown.");
        var start = new ProcessStartInfo(self) { WorkingDirectory = options.Project, UseShellExecute = false,
            RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
        if (Path.GetFileNameWithoutExtension(self).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
            start.ArgumentList.Add(typeof(ThroughputCaptureChecks).Assembly.Location);
        foreach (string argument in new[] { "throughput-controller-child", mode, options.Label, options.Project }) start.ArgumentList.Add(argument);
        return start;
    }

    private static string MakeProject(string root)
    {
        void Put(string relative, string text)
        { string path = Path.Combine(root, relative); Directory.CreateDirectory(Path.GetDirectoryName(path)!); File.WriteAllText(path, text); }
        Put("project.godot", "; synthetic controller-only input\n");
        Put("global.json", "{}\n"); Put("NuGet.Config", "<configuration/>\n");
        Put("Directory.Build.props", "<Project/>\n");
        Put("PredatorIsle.csproj", "<Project><PropertyGroup><EnableDefaultCompileItems>false</EnableDefaultCompileItems></PropertyGroup><ItemGroup><Compile Include=\"scripts/csharp/**/*.cs\"/><Compile Include=\"tools/csharp/**/*.cs\"/></ItemGroup></Project>");
        Put("scripts/csharp/Fake.cs", "// controller-only source\n");
        Put(ThroughputCapture.FixturePath, "// controller-only copied fixture\n"); Put(ThroughputCapture.ScenePath, "; controller-only scene\n");
        Put("config/input.tres", "; controller-only configuration\n"); Put("scenes/main.tscn", "; controller-only scene\n");
        Put("shaders/test.gdshader", "// controller-only shader\n"); Put("data/caves/baked.res", "controller-only binary stand-in\n");
        Put(ThroughputCapture.AssemblyPath, "controller-only PE identity stand-in\n");
        File.SetLastWriteTimeUtc(Path.Combine(root, ThroughputCapture.AssemblyPath), DateTime.UtcNow.AddSeconds(2));
        return root;
    }
}
