using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Xml.Linq;

// Owns one unchanged benchmark invocation. This is independent of the normal
// migration-scene runner: the current controller also runs the historical tree.
internal static class ThroughputCapture
{
    internal const string AssemblyPath = ".godot/mono/temp/bin/Debug/PredatorIsle.dll";
    internal const string FixturePath = "tools/csharp/TerrainThroughputCheck.cs";
    internal const string ScenePath = "tools/csharp/terrain_throughput_check.tscn";
    internal const long MemoryLimitBytes = 2048L * 1024 * 1024;
    internal const int DeadlineSeconds = 180;
    internal const string ResultPrefix = "THROUGHPUT_RESULT ";
    internal static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
    };
    internal sealed record Options(string Project, string Label, string Output, string Engine);
    internal sealed record Limits(TimeSpan Deadline, long MemoryBytes)
    {
        internal static readonly Limits Production = new(TimeSpan.FromSeconds(DeadlineSeconds), MemoryLimitBytes);
    }
    internal sealed class Snapshot
    {
        public DateTime CapturedUtc { get; init; } = DateTime.UtcNow;
        public SortedDictionary<string, string> Files { get; } = new(StringComparer.Ordinal);
        public List<string> Errors { get; } = new();
        public string? EngineSha256 { get; set; }
        public string? ControllerSha256 { get; set; }
        public bool OverridePresent { get; set; }
        public int CompiledSourceCount { get; set; }
    }
    internal sealed class Receipt
    {
        public int SchemaVersion { get; init; } = 1;
        public string Label { get; init; } = "";
        public string Project { get; init; } = "";
        public string Prefix { get; init; } = "";
        public DateTime StartedUtc { get; init; } = DateTime.UtcNow;
        public DateTime? CompletedUtc { get; set; }
        public DateTime? NativeStartedUtc { get; set; }
        public DateTime? NativeCompletedUtc { get; set; }
        public bool Passed { get; set; }
        public int? NativePid { get; set; }
        public int? NativeExitCode { get; set; }
        public double? NativeElapsedMs { get; set; }
        public double DeadlineSeconds { get; init; }
        public long MemoryLimitBytes { get; init; }
        public int MemorySamplePeriodMs { get; init; } = 500;
        public long? SampledPeakPrivateBytes { get; set; }
        public bool KillRequested { get; set; }
        public bool NativeJoined { get; set; }
        public bool PipesDrained { get; set; }
        public bool TestProcess { get; init; }
        public bool? InputsUnchanged { get; set; }
        public string[] NativeArguments { get; set; } = Array.Empty<string>();
        public string? AttemptedExecutable { get; set; }
        public string? EngineSha256 { get; set; }
        public string? AssemblySha256 { get; set; }
        public string? FixtureSha256 { get; set; }
        public string? ControllerSha256 { get; set; }
        public int? GuardedFileCount { get; set; }
        public int ResultLineCount { get; set; }
        public int RuntimeErrorLineCount { get; set; }
        public List<string> RuntimeErrorExamples { get; } = new();
        public List<string> Failures { get; } = new();
        public SortedDictionary<string, string> ArtifactSha256 { get; } = new(StringComparer.Ordinal);
        public string Scope { get; init; } = "Actual owned native process exit, fresh captured stdout, and before/after on-disk input identity. " +
            "No loaded-module identifier is emitted by the unchanged fixture. Guarded inputs include the explicit C# compile globs, runtime scripts, " +
            "configuration, scenes, shaders, saved cave resources, root build configuration and the Debug output directory. " +
            "This is not an inventory of every art asset or imported cache. Endpoint guards do not prove absence of transient changes. " +
            "Private memory is sampled, not an absolute peak; logs preserve arrival order between streams.";
    }

    internal static async Task<int> RunAsync(string[] args)
    {
        try
        {
            var fields = new Dictionary<string, string>(StringComparer.Ordinal);
            for (int i = 0; i < args.Length; i += 2)
            {
                if (i + 1 == args.Length || args[i] is not ("--project" or "--label" or "--output") || !fields.TryAdd(args[i], args[i + 1]))
                    throw new ArgumentException("Use throughput-capture --project PATH --label LABEL --output PATH.");
            }
            string engine = Environment.GetEnvironmentVariable("GODOT_BIN") ?? throw new ArgumentException("GODOT_BIN must identify the actual Godot executable.");
            var options = new Options(Path.GetFullPath(fields["--project"]), fields["--label"], Path.GetFullPath(fields["--output"]), Path.GetFullPath(engine));
            return (await CaptureAsync(options)).Passed ? 0 : 1;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine("Throughput controller failed before it could create a receipt: " + error.Message);
            return 1;
        }
    }

    internal static ProcessStartInfo NativeStart(Options options)
    {
        var start = new ProcessStartInfo(options.Engine) { WorkingDirectory = options.Project, UseShellExecute = false,
            RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
        foreach (string argument in new[] { "--headless", "--path", options.Project, "--audio-driver", "Dummy", "--max-fps", "60",
                     "res://" + ScenePath, "--", "benchmark-label=" + options.Label }) start.ArgumentList.Add(argument);
        return start;
    }

    // The alternate start/limits are only used by the controller's owned .NET
    // child self-checks. The public capture command always uses the fixed limits
    // and original Godot arguments above; no game workload override is exposed.
    internal static async Task<Receipt> CaptureAsync(Options options, ProcessStartInfo? testStart = null, Limits? testLimits = null,
        Action<Process>? testKill = null)
    {
        if (options.Label.Length is < 1 or > 64 || !char.IsAsciiLetterOrDigit(options.Label[0]) ||
            options.Label.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('-' or '_')))
            throw new ArgumentException("Benchmark labels must be 1–64 ASCII letters, digits, underscores or hyphens.");
        if (testStart == null && (testLimits != null || testKill != null)) throw new ArgumentException("Test controls require a self-check process.");
        Directory.CreateDirectory(options.Output);
        string requestedPrefix = Path.Combine(options.Output, options.Label);
        bool stale = Directory.EnumerateFiles(options.Output, options.Label + ".*").Any();
        string prefix = stale ? requestedPrefix + ".rejected-" + Guid.NewGuid().ToString("N") : requestedPrefix;
        var limits = testLimits ?? Limits.Production;
        var receipt = new Receipt { Label = options.Label, Project = options.Project, Prefix = prefix,
            DeadlineSeconds = limits.Deadline.TotalSeconds, MemoryLimitBytes = limits.MemoryBytes, TestProcess = testStart != null };
        // Exclusive creation protects earlier evidence and reserves this label.
        using var receiptFile = new FileStream(prefix + ".receipt.json", FileMode.CreateNew, FileAccess.Write, FileShare.Read);
        WriteReceipt(receiptFile, receipt);
        Snapshot? before = null, after = null;
        JsonObject? row = null;
        using var combined = NewLog(prefix + ".log");
        using var stdout = NewLog(prefix + ".out.log");
        using var stderr = NewLog(prefix + ".err.log");
        try
        {
            before = CaptureInputs(options);
            SaveNew(prefix + ".inputs-before.json", before);
            receipt.EngineSha256 = before.EngineSha256;
            receipt.ControllerSha256 = before.ControllerSha256;
            receipt.AssemblySha256 = before.Files.GetValueOrDefault(AssemblyPath);
            receipt.FixtureSha256 = before.Files.GetValueOrDefault(FixturePath);
            receipt.GuardedFileCount = before.Files.Count;
            SaveNew(prefix + ".identity.json", new { label = options.Label, started_utc = receipt.StartedUtc,
                assembly_sha256 = receipt.AssemblySha256, fixture_sha256 = receipt.FixtureSha256,
                scene_sha256 = before.Files.GetValueOrDefault(ScenePath), engine_sha256 = before.EngineSha256,
                controller_sha256 = before.ControllerSha256, input_snapshot = prefix + ".inputs-before.json", scope = receipt.Scope });
            if (stale) receipt.Failures.Add("Label output already exists; earlier evidence was preserved and no process was launched.");
            receipt.Failures.AddRange(before.Errors.Select(error => "Before guard: " + error));
            if (receipt.Failures.Count == 0)
                await RunOwnedAsync(testStart ?? NativeStart(options), receipt, limits, stdout, stderr, combined, testKill);
        }
        catch (Exception error) { receipt.Failures.Add("Capture: " + error.GetType().Name + ": " + error.Message); }
        finally
        {
            // Run this even after launch failure, native nonzero, timeout or a
            // semantic result followed by a crash. Never gate it on native zero.
            try { after = CaptureInputs(options); SaveNew(prefix + ".inputs-after.json", after); }
            catch (Exception error) { receipt.Failures.Add("After guard could not be recorded: " + error.Message); }
            if (after != null) receipt.Failures.AddRange(after.Errors.Select(error => "After guard: " + error));
            receipt.InputsUnchanged = before != null && after != null && SameInputs(before, after);
            if (receipt.InputsUnchanged != true) receipt.Failures.Add("Guarded inputs are unavailable, invalid or changed during the invocation.");
            stdout.Flush(); stderr.Flush(); combined.Flush();
            // Close the writers before opening readers/hashing, including on
            // Windows where a reader's share flags also constrain open writers.
            stdout.Dispose(); stderr.Dispose(); combined.Dispose();
            try
            {
                var validation = ValidateOutput(File.ReadLines(prefix + ".out.log"), File.ReadLines(prefix + ".err.log"), options.Label);
                receipt.ResultLineCount = validation.ResultCount;
                receipt.RuntimeErrorLineCount = validation.ErrorCount;
                receipt.RuntimeErrorExamples.AddRange(validation.ErrorExamples);
                receipt.Failures.AddRange(validation.Failures);
                row = validation.Row;
                if (row != null) SaveNew(prefix + ".raw-result.json", row);
            }
            catch (Exception error) { receipt.Failures.Add("Output validation: " + error.Message); }
            if (!receipt.NativeJoined || receipt.NativeExitCode != 0)
                receipt.Failures.Add("Native process did not join with exit code zero (actual exit: " + receipt.NativeExitCode?.ToString() + ").");
            if (!receipt.PipesDrained) receipt.Failures.Add("Native stdout/stderr did not drain completely.");
            receipt.CompletedUtc = DateTime.UtcNow;
            foreach (string suffix in new[] { ".log", ".out.log", ".err.log", ".inputs-before.json", ".inputs-after.json", ".identity.json", ".raw-result.json" })
            {
                string path = prefix + suffix;
                try { if (File.Exists(path)) receipt.ArtifactSha256[Path.GetFileName(path)] = Digest(path); }
                catch (Exception error) { receipt.Failures.Add("Artifact hash: " + error.Message); }
            }
            receipt.Passed = receipt.Failures.Count == 0 && row != null;
            if (receipt.Passed)
            {
                row!["run_identity"] = JsonSerializer.SerializeToNode(new { label = receipt.Label, started_utc = receipt.StartedUtc,
                    completed_utc = receipt.CompletedUtc, assembly_sha256 = receipt.AssemblySha256, fixture_sha256 = receipt.FixtureSha256,
                    engine_sha256 = receipt.EngineSha256, controller_sha256 = receipt.ControllerSha256,
                    receipt = prefix + ".receipt.json", inputs_before_sha256 = receipt.ArtifactSha256[Path.GetFileName(prefix + ".inputs-before.json")],
                    inputs_after_sha256 = receipt.ArtifactSha256[Path.GetFileName(prefix + ".inputs-after.json")], scope = receipt.Scope });
                row["engine_exit_code"] = receipt.NativeExitCode;
                row["engine_log_sha256"] = receipt.ArtifactSha256[Path.GetFileName(prefix + ".log")];
                try
                {
                    SaveNew(prefix + ".json", row);
                    receipt.ArtifactSha256[Path.GetFileName(prefix + ".json")] = Digest(prefix + ".json");
                }
                catch (Exception error) { receipt.Passed = false; receipt.Failures.Add("Accepted-result write: " + error.Message); }
            }
            WriteReceipt(receiptFile, receipt);
        }
        Console.WriteLine($"throughput-capture {options.Label}: {(receipt.Passed ? "PASS" : "FAIL")}; native exit {receipt.NativeExitCode?.ToString() ?? "unavailable"}; receipt {prefix}.receipt.json");
        foreach (string failure in receipt.Failures) Console.Error.WriteLine(failure);
        return receipt;
    }

    private static async Task RunOwnedAsync(ProcessStartInfo start, Receipt receipt, Limits limits,
        StreamWriter stdout, StreamWriter stderr, StreamWriter combined, Action<Process>? testKill)
    {
        receipt.AttemptedExecutable = start.FileName;
        receipt.NativeArguments = start.ArgumentList.ToArray();
        using var process = new Process { StartInfo = start };
        Task? output = null, errors = null;
        object logLock = new();
        var timer = Stopwatch.StartNew();
        try
        {
            receipt.NativeStartedUtc = DateTime.UtcNow;
            if (!process.Start()) throw new IOException("Could not start owned native process.");
            receipt.NativePid = process.Id;
            output = PumpAsync(process.StandardOutput, stdout, combined, logLock, false);
            errors = PumpAsync(process.StandardError, stderr, combined, logLock, true);
            Task exited = process.WaitForExitAsync();
            while (!exited.IsCompleted)
            {
                if (timer.Elapsed >= limits.Deadline)
                { receipt.Failures.Add("Native process exceeded the fixed deadline."); break; }
                try
                {
                    process.Refresh();
                    if (!process.HasExited)
                    {
                        long bytes = process.PrivateMemorySize64;
                        receipt.SampledPeakPrivateBytes = Math.Max(receipt.SampledPeakPrivateBytes ?? 0, bytes);
                        if (bytes > limits.MemoryBytes) { receipt.Failures.Add("Native process exceeded the fixed private-memory bound."); break; }
                    }
                }
                catch (Exception error) when ((error is InvalidOperationException or System.ComponentModel.Win32Exception) && process.HasExited) { }
                TimeSpan remaining = limits.Deadline - timer.Elapsed;
                if (remaining > TimeSpan.Zero)
                    await Task.WhenAny(exited, Task.Delay(TimeSpan.FromMilliseconds(Math.Min(500, remaining.TotalMilliseconds))));
            }
        }
        finally
        {
            if (receipt.NativePid.HasValue)
            {
                if (!process.HasExited)
                {
                    receipt.KillRequested = true;
                    try { if (testKill != null) testKill(process); else process.Kill(entireProcessTree: true); }
                    catch (Exception error) when ((error is InvalidOperationException or System.ComponentModel.Win32Exception) && process.HasExited) { }
                    catch (Exception error) { receipt.Failures.Add("Owned native termination request failed: " + error.Message); }
                }
                try
                {
                    await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(10));
                    receipt.NativeExitCode = process.ExitCode;
                    receipt.NativeJoined = true;
                    receipt.NativeCompletedUtc = DateTime.UtcNow;
                    receipt.NativeElapsedMs = timer.Elapsed.TotalMilliseconds;
                }
                catch (Exception error) { receipt.Failures.Add("Owned native process did not join: " + error.Message); }
                if (output != null && errors != null)
                {
                    try { await Task.WhenAll(output, errors).WaitAsync(TimeSpan.FromSeconds(10)); receipt.PipesDrained = true; }
                    catch (Exception error)
                    {
                        receipt.Failures.Add("Owned native pipe drain failed: " + error.Message);
                        process.StandardOutput.Dispose(); process.StandardError.Dispose();
                        try { await Task.WhenAll(output, errors).WaitAsync(TimeSpan.FromSeconds(1)); }
                        catch (Exception) { /* The bounded drain failure above remains fatal. */ }
                    }
                }
            }
        }
    }

    private static async Task PumpAsync(StreamReader reader, StreamWriter stream, StreamWriter combined, object gate, bool error)
    {
        while (await reader.ReadLineAsync() is { } line)
        {
            stream.WriteLine(line);
            lock (gate) combined.WriteLine(line);
            if (error) Console.Error.WriteLine(line); else Console.WriteLine(line);
        }
    }

    internal sealed record OutputValidation(JsonObject? Row, int ResultCount, int ErrorCount, string[] ErrorExamples, string[] Failures);
    internal static OutputValidation ValidateOutput(IEnumerable<string> output, IEnumerable<string> errors, string label)
    {
        var resultLines = new List<string>();
        var examples = new List<string>();
        var failures = new List<string>();
        int errorCount = 0, stderrResults = 0;
        foreach (var source in new[] { (Lines: output, Error: false), (Lines: errors, Error: true) })
        foreach (string line in source.Lines)
        {
            if (IsRuntimeError(line)) { errorCount++; if (examples.Count < 32) examples.Add(line); }
            if (!line.StartsWith(ResultPrefix, StringComparison.Ordinal)) continue;
            if (source.Error) stderrResults++;
            resultLines.Add(line[ResultPrefix.Length..]);
        }
        if (errorCount != 0) failures.Add($"Native log contains {errorCount} error/fatal/leak line(s); examples and full logs are retained.");
        if (resultLines.Count != 1 || stderrResults != 0)
            failures.Add("Expected exactly one fresh throughput result on this process's stdout.");
        JsonObject? row = null;
        if (resultLines.Count == 1 && stderrResults == 0)
        {
            try
            {
                using JsonDocument document = JsonDocument.Parse(resultLines[0]);
                RejectDuplicateProperties(document.RootElement);
                var root = document.RootElement;
                if (root.ValueKind != JsonValueKind.Object) throw new JsonException("Result must be an object.");
                if (!root.TryGetProperty("label", out var value) || value.ValueKind != JsonValueKind.String || value.GetString() != label)
                    failures.Add("Benchmark label mismatch.");
                if (!root.TryGetProperty("holes", out value) || !value.TryGetInt64(out long holes) || holes != 0 ||
                    !root.TryGetProperty("coverage_samples", out value) || !value.TryGetInt64(out long samples) || samples <= 0 ||
                    !root.TryGetProperty("distance_metres", out value) || !value.TryGetDouble(out double distance) || distance != 420)
                    failures.Add("Full 420-metre route and zero-hole coverage gate failed.");
                // These are the unchanged comparison's inputs, not new timing thresholds.
                foreach (string metric in new[] { "first_visible_ms", "terrain_complete_ms", "initial_complete_ms", "cave_discovery_ms",
                             "streaming_p95_ms", "streaming_p99_ms", "settle_after_flight_ms", "headless_process_p95_ms" })
                    if (!root.TryGetProperty(metric, out value) || !value.TryGetDouble(out double number) || !double.IsFinite(number) || number < 0)
                        failures.Add("Invalid benchmark metric: " + metric);
                row = JsonNode.Parse(resultLines[0])!.AsObject();
            }
            catch (Exception error) when (error is JsonException or InvalidOperationException or FormatException)
            { failures.Add("Invalid throughput JSON: " + error.Message); }
        }
        return new(row, resultLines.Count, errorCount, examples.ToArray(), failures.ToArray());
    }

    internal static bool IsRuntimeError(string line)
    {
        foreach (string token in new[] { "ERROR:", "SCRIPT ERROR", "Assertion failed", "Parse Error", "FATAL", "Unhandled exception",
                     "Disposable not registered", "Handle is not initialized", "leaked at exit", "ObjectDB instances leaked",
                     "resources still in use", "RID allocations", "Segmentation fault", "dumped core" })
            if (line.Contains(token, StringComparison.OrdinalIgnoreCase)) return true;
        return line.Contains("WARNING", StringComparison.OrdinalIgnoreCase) &&
            (line.Contains("leak", StringComparison.OrdinalIgnoreCase) || line.Contains("still in use", StringComparison.OrdinalIgnoreCase));
    }

    private static void RejectDuplicateProperties(JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.Object)
        {
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var property in value.EnumerateObject())
            { if (!names.Add(property.Name)) throw new JsonException("Duplicate JSON property: " + property.Name); RejectDuplicateProperties(property.Value); }
        }
        else if (value.ValueKind == JsonValueKind.Array) foreach (var item in value.EnumerateArray()) RejectDuplicateProperties(item);
    }

    internal static Snapshot CaptureInputs(Options options)
    {
        var result = new Snapshot();
        var paths = new SortedSet<string>(StringComparer.Ordinal);
        string project = Path.GetFullPath(options.Project);
        result.OverridePresent = File.Exists(Path.Combine(project, "override.cfg"));
        if (result.OverridePresent) result.Errors.Add("override.cfg is not allowed during a benchmark.");
        string[] directories = { "scripts", "tools/csharp", "config", "scenes", "shaders", "data/caves", ".godot/mono/temp/bin/Debug" };
        foreach (string relative in directories)
        {
            try { foreach (string path in EnumerateRegularFiles(Path.Combine(project, relative))) paths.Add(Path.GetRelativePath(project, path).Replace('\\', '/')); }
            catch (Exception error) { result.Errors.Add("Input inventory " + relative + ": " + error.Message); }
        }
        try
        {
            foreach (string path in Directory.EnumerateFiles(project))
            {
                string name = Path.GetFileName(path);
                if (name is "project.godot" or "global.json" or "packages.lock.json" || name.Equals("NuGet.Config", StringComparison.OrdinalIgnoreCase) ||
                    new[] { ".csproj", ".props", ".targets", ".sln" }.Contains(Path.GetExtension(name), StringComparer.OrdinalIgnoreCase)) paths.Add(name);
            }
            ValidateCompileContract(Path.Combine(project, "PredatorIsle.csproj"));
        }
        catch (Exception error) { result.Errors.Add("Build input contract: " + error.Message); }
        foreach (string required in new[] { "project.godot", "PredatorIsle.csproj", "global.json", AssemblyPath, FixturePath, ScenePath }) paths.Add(required);
        foreach (string relative in paths)
        {
            try
            {
                string path = Path.Combine(project, relative);
                if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) throw new IOException("Symbolic/reparse input is outside this guard's contract.");
                result.Files.Add(relative, Digest(path));
            }
            catch (Exception error) { result.Errors.Add("Input " + relative + ": " + error.Message); }
        }
        try
        {
            string assembly = Path.Combine(project, AssemblyPath);
            DateTime built = File.GetLastWriteTimeUtc(assembly);
            string[] sources = paths.Where(path => path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) &&
                (path.StartsWith("scripts/csharp/", StringComparison.Ordinal) || path.StartsWith("tools/csharp/", StringComparison.Ordinal))).ToArray();
            result.CompiledSourceCount = sources.Length;
            if (!File.Exists(assembly) || sources.Length == 0 || sources.Any(path => File.GetLastWriteTimeUtc(Path.Combine(project, path)) > built))
                result.Errors.Add("Build the target project first: its PE is missing or older than its C# compile inputs.");
            result.EngineSha256 = Digest(options.Engine);
            result.ControllerSha256 = Digest(typeof(ThroughputCapture).Assembly.Location);
        }
        catch (Exception error) { result.Errors.Add("Executable identity: " + error.Message); }
        return result;
    }

    // Both compared revisions use this explicit contract. Fail closed if a
    // future project adds default/external compile inputs instead of claiming
    // that the same two source globs still describe the compiled program.
    private static void ValidateCompileContract(string path)
    {
        var xml = XDocument.Load(path);
        if (xml.Descendants("EnableDefaultCompileItems").SingleOrDefault()?.Value.Trim() != "false" || xml.Descendants("Import").Any())
            throw new InvalidOperationException("Unsupported default or imported C# compile contract.");
        var items = xml.Descendants("Compile").ToArray();
        var expected = new HashSet<string>(new[] { "scripts/csharp/**/*.cs", "tools/csharp/**/*.cs" }, StringComparer.Ordinal);
        if (items.Length != expected.Count || items.Any(item => item.AncestorsAndSelf().Any(parent => parent.Attribute("Condition") != null) ||
                item.Attributes().Count() != 1 || item.Attribute("Include") == null ||
                !expected.Remove(item.Attribute("Include")!.Value.Replace('\\', '/'))))
            throw new InvalidOperationException("Unsupported C# compile inputs; extend the guarded inventory explicitly.");
    }

    private static IEnumerable<string> EnumerateRegularFiles(string root)
    {
        if (!Directory.Exists(root)) throw new DirectoryNotFoundException(root);
        if ((File.GetAttributes(root) & FileAttributes.ReparsePoint) != 0) throw new IOException("Symbolic/reparse directories are not supported.");
        foreach (string path in Directory.EnumerateFileSystemEntries(root))
        {
            var attributes = File.GetAttributes(path);
            if ((attributes & FileAttributes.ReparsePoint) != 0) throw new IOException("Symbolic/reparse input: " + path);
            if ((attributes & FileAttributes.Directory) != 0) { foreach (string child in EnumerateRegularFiles(path)) yield return child; }
            else yield return path;
        }
    }

    internal static bool SameInputs(Snapshot before, Snapshot after) => before.Errors.Count == 0 && after.Errors.Count == 0 &&
        !before.OverridePresent && !after.OverridePresent && before.EngineSha256 == after.EngineSha256 && before.ControllerSha256 == after.ControllerSha256 &&
        before.Files.Count == after.Files.Count && before.Files.SequenceEqual(after.Files);
    internal static string Digest(string path) { using var stream = File.OpenRead(path); return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant(); }
    private static StreamWriter NewLog(string path) => new(new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read), new UTF8Encoding(false)) { AutoFlush = true };
    internal static void SaveNew(string path, object value)
    { using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read); JsonSerializer.Serialize(stream, value, JsonOptions); stream.Flush(true); }
    private static void WriteReceipt(FileStream stream, Receipt receipt)
    { stream.Position = 0; stream.SetLength(0); JsonSerializer.Serialize(stream, receipt, JsonOptions); stream.Flush(true); }
}
