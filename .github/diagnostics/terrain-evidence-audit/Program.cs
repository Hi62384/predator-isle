using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

internal static partial class Program
{
    private const long MaxZipBytes = 256L * 1024 * 1024;
    private const long MaxExpandedBytes = 1024L * 1024 * 1024;
    private const long MaxMemberBytes = 256L * 1024 * 1024;
    private const long MaxJsonBytes = 32L * 1024 * 1024;
    private const int MaxEntries = 20000;
    private const int ConsoleLimit = 750000;
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower, PropertyNameCaseInsensitive = true };
    private static readonly JsonSerializerOptions Compact = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };
    private static readonly Regex HashPattern = new("^[0-9a-fA-F]{64}$", RegexOptions.CultureInvariant);
    private static readonly Regex LabelPattern = new("^[a-z0-9][a-z0-9_-]{0,95}$", RegexOptions.CultureInvariant);
    private static readonly Regex NativeError = new(@"(^|\s)(?:SCRIPT ERROR|ERROR|FATAL)\s*:|Unhandled exception|Disposable not registered|ObjectDB instances leaked|resources still in use at exit|RID allocations.*leaked|leaked.*RID allocations|[A-Za-z0-9_]+(?:Shape3D|Texture|Mesh|Material|Shader).*(?:leaked at exit)|Segmentation fault|core dumped|Assertion failed|Parse Error|Handle is not initialized", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex Warning = new(@"\bWARNING\s*:", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex WarningLeak = new(@"\bleak(?:ed|s|ing)?\b|\bstill\s+in\s+use\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static bool IsNativeError(string line) => NativeError.IsMatch(line) || (Warning.IsMatch(line) && WarningLeak.IsMatch(line));
    private static readonly Regex TokenPattern = new(@"\b(?:gh[pousr]_[A-Za-z0-9]{20,}|github_pat_[A-Za-z0-9_]{20,}|AKIA[0-9A-Z]{16}|ASIA[0-9A-Z]{16}|xox[baprs]-[A-Za-z0-9-]{12,})\b", RegexOptions.CultureInvariant);
    private static readonly Regex SignedUrl = new(@"https?://[^\s""<>\\]*\?[^\s""<>]*", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly HashSet<string> ConsoleJsonHashes = new(StringComparer.Ordinal);
    private static int consoleChars;
    private static int consoleOmitted;
    private static string secret = "";

    internal sealed record ArtifactSpec(long Id, string Label, string Sha256, long? RunId, long? ExpectedBytes);
    internal sealed record Member(string Path, long Bytes, long CompressedBytes, string Sha256, int ExternalAttributes);
    internal sealed record Finding(string Severity, string Source, string Reason, object? Details = null);
    internal sealed record GuardComparison(bool Comparable, bool Equal, int BeforeCount, int AfterCount,
        string? BeforeMapSha256, string? AfterMapSha256, string[] Changed, string[] Errors);
    internal sealed class Audit
    {
        public required ArtifactSpec Expected { get; init; }
        public string? ActualZipSha256 { get; set; }
        public long? ActualZipBytes { get; set; }
        public bool DigestVerifiedBeforeOpeningZip { get; set; }
        public bool InspectionCompleted { get; set; }
        public string? MetadataSha256 { get; set; }
        public JsonElement? Metadata { get; set; }
        public List<Member> Inventory { get; } = new();
        public List<Finding> Findings { get; } = new();
        public List<object> Receipts { get; } = new();
        public List<object> Guards { get; } = new();
        public List<object> Semantics { get; } = new();
        public List<object> ManagedBinaries { get; } = new();
        public Dictionary<string, int> NativeDiagnosticCounts { get; } = new(StringComparer.Ordinal);
        public int NativeReceiptRecordOccurrences { get; set; }
        public int SyntheticReceiptRecordOccurrences { get; set; }
        public List<string> DeclaredSyntheticScopes { get; } = new();
        public HashSet<string> ResolvedNativeLogMembers { get; } = new(StringComparer.Ordinal);
        public int SemanticCount { get; set; }
        public int GuardPairCount { get; set; }
        public string Scope { get; } = "An evidence inspection, not new runtime acceptance. Raw archive digest and member inventory are verified; recorded endpoint identities are compared where available. No Godot or game build is run. Missing artifacts/receipts/logs/guards remain incomplete; nonzero native exits, recorded failures and native error/leak diagnostics remain failures, including expected baseline controls. Artifact contents do not prove transient input immutability.";
    }

    public static async Task<int> Main(string[] args)
    {
        if (args.Length > 0 && args[0] == "--summary-only") return await RunSummaryOnly(args[1..]);
        if (args.Length == 1 && args[0] == "--summary-self-test") return SummarySelfTest();
        if (args.Length == 1 && args[0] == "--self-test") return SelfTest();
        if (args.Length != 4 || args[0] != "--manifest" || args[2] != "--output")
        {
            Console.Error.WriteLine("Use --manifest FILE --output NEW_DIRECTORY, or --self-test.");
            return 2;
        }
        string output = Path.GetFullPath(args[3]);
        if (Directory.Exists(output) && Directory.EnumerateFileSystemEntries(output).Any())
        {
            Console.Error.WriteLine("Evidence output directory must be new or empty.");
            return 2;
        }
        Directory.CreateDirectory(output);
        var audits = new List<Audit>();
        int exit = 2;
        try
        {
            byte[] manifestBytes = await File.ReadAllBytesAsync(args[1]);
            using var manifest = JsonDocument.Parse(manifestBytes);
            string repository = manifest.RootElement.GetProperty("repository").GetString() ?? "";
            if (repository != "Hi62384/predator-isle") throw new InvalidDataException("Unexpected repository.");
            ArtifactSpec[] specs = JsonSerializer.Deserialize<ArtifactSpec[]>(manifest.RootElement.GetProperty("artifacts").GetRawText(), Json)
                ?? throw new InvalidDataException("Missing artifact list.");
            if (specs.Length is < 1 or > 16 || specs.Select(s => s.Id).Distinct().Count() != specs.Length ||
                specs.Select(s => s.Label).Distinct(StringComparer.Ordinal).Count() != specs.Length ||
                specs.Any(s => s.Id <= 0 || !LabelPattern.IsMatch(s.Label) || !HashPattern.IsMatch(s.Sha256)))
                throw new InvalidDataException("Invalid artifact manifest.");
            await File.WriteAllBytesAsync(Path.Combine(output, "requested-artifacts.json"), manifestBytes);
            secret = Environment.GetEnvironmentVariable("GH_TOKEN") ?? "";
            if (string.IsNullOrWhiteSpace(secret)) throw new InvalidDataException("GH_TOKEN is required for artifact reads.");
            Save(Path.Combine(output, "inspector-identity.json"), new
            {
                source_commit = Environment.GetEnvironmentVariable("GITHUB_SHA"),
                controller_run_id = Environment.GetEnvironmentVariable("GITHUB_RUN_ID"),
                requested_manifest_sha256 = Hash(manifestBytes),
                inspector_assembly_sha256 = HashFile(typeof(Program).Assembly.Location),
                runtime = System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription,
                sdk_scope = "Standalone net8.0 inspector. No game assembly is loaded or executed.",
                console_character_limit = ConsoleLimit
            });
            using var handler = new HttpClientHandler { AllowAutoRedirect = false };
            using var http = new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("predator-isle-evidence-inspector/1");
            foreach (ArtifactSpec spec in specs.OrderBy(s => s.Label == "focused-shape-candidate-deba" ? 0 : s.Label.StartsWith("focused-", StringComparison.Ordinal) ? 1 : 2))
            {
                var audit = new Audit { Expected = spec };
                audits.Add(audit);
                string folder = Path.Combine(output, spec.Label);
                Directory.CreateDirectory(folder);
                string stage = "metadata";
                try
                {
                    using var deadline = new CancellationTokenSource(TimeSpan.FromMinutes(5));
                    string metadataPath = Path.Combine(folder, "artifact-api.json");
                    await Download(http, new Uri($"https://api.github.com/repos/{repository}/actions/artifacts/{spec.Id}"),
                        metadataPath, 1024 * 1024, deadline.Token);
                    audit.MetadataSha256 = HashFile(metadataPath);
                    using (var metadata = JsonDocument.Parse(await File.ReadAllBytesAsync(metadataPath, deadline.Token)))
                    {
                        audit.Metadata = metadata.RootElement.Clone();
                        if (metadata.RootElement.GetProperty("id").GetInt64() != spec.Id ||
                            (metadata.RootElement.TryGetProperty("expired", out var expired) && expired.ValueKind == JsonValueKind.True))
                            throw new InvalidDataException("Artifact metadata does not identify an available expected artifact.");
                        if (spec.RunId.HasValue && (!metadata.RootElement.TryGetProperty("workflow_run", out var run) ||
                            !run.TryGetProperty("id", out var runId) || runId.GetInt64() != spec.RunId.Value))
                            throw new InvalidDataException("Artifact workflow-run identity differs.");
                    }
                    Emit("artifact_metadata", new { spec, audit.MetadataSha256, metadata = audit.Metadata });
                    stage = "archive download";
                    string zipPath = Path.Combine(folder, "original.zip");
                    await Download(http, new Uri($"https://api.github.com/repos/{repository}/actions/artifacts/{spec.Id}/zip"),
                        zipPath, MaxZipBytes, deadline.Token);
                    audit.ActualZipBytes = new FileInfo(zipPath).Length;
                    audit.ActualZipSha256 = HashFile(zipPath);
                    VerifyDigest(audit.ActualZipSha256, spec.Sha256);
                    if (spec.ExpectedBytes.HasValue && audit.ActualZipBytes != spec.ExpectedBytes.Value)
                        throw new InvalidDataException("Archive byte count differs.");
                    audit.DigestVerifiedBeforeOpeningZip = true;
                    Emit("verified_archive", new { spec.Id, spec.Label, audit.ActualZipBytes, audit.ActualZipSha256 });
                    stage = "archive inventory";
                    string extracted = Path.Combine(folder, "members");
                    Extract(zipPath, extracted, audit);
                    Save(Path.Combine(folder, "member-inventory.json"), audit.Inventory);
                    Emit("inventory_summary", new
                    {
                        spec.Label, members = audit.Inventory.Count, expanded_bytes = audit.Inventory.Sum(m => m.Bytes),
                        inventory_sha256 = HashFile(Path.Combine(folder, "member-inventory.json"))
                    });
                    stage = "evidence inspection";
                    Inspect(extracted, folder, audit);
                    foreach (Member[] members in audit.Inventory.Chunk(100))
                        Emit("inventory_members", new { spec.Label, files = members }, 35000);
                    audit.InspectionCompleted = true;
                }
                catch (Exception error)
                {
                    // Exception messages may contain a redirect URL; preserve type/stage only.
                    Add(audit, "incomplete", stage, "Inspector operation did not complete.",
                        new { exception_type = error.GetType().FullName });
                }
                Save(Path.Combine(folder, "inspection.json"), audit);
                Emit("artifact_summary", new
                {
                    spec.Label, audit.DigestVerifiedBeforeOpeningZip, audit.InspectionCompleted,
                    audit.NativeReceiptRecordOccurrences, audit.SemanticCount, audit.GuardPairCount,
                    failures = audit.Findings.Count(f => f.Severity == "failure"),
                    incomplete = audit.Findings.Count(f => f.Severity == "incomplete"),
                    warnings = audit.Findings.Count(f => f.Severity == "warning"),
                    audit.NativeDiagnosticCounts
                });
            }
            bool failed = audits.Any(a => a.Findings.Any(f => f.Severity == "failure"));
            bool incomplete = audits.Any(a => !a.InspectionCompleted || a.Findings.Any(f => f.Severity == "incomplete"));
            exit = failed ? 1 : incomplete ? 2 : 0;
        }
        catch (Exception error)
        {
            Emit("inspector_failure", new { exception_type = error.GetType().FullName });
            exit = 2;
        }
        finally
        {
            Save(Path.Combine(output, "summary.json"), new
            {
                inspector_exit_code = exit,
                inspection_completed_for_every_requested_archive = audits.Count > 0 && audits.All(a => a.InspectionCompleted),
                native_acceptance_established = false,
                interpretation = "Exit0 means inspection completed without observed failures or listed incompleteness under this inspector; it is not a new whole-game or performance acceptance. Exit1 retains observed failed evidence. Exit2 retains missing/invalid evidence or an incomplete inspection. Expected failed baseline outcomes are not exempted.",
                console_omitted_events = consoleOmitted,
                archives = audits.Select(a => new
                {
                    a.Expected, a.ActualZipSha256, a.ActualZipBytes, a.DigestVerifiedBeforeOpeningZip, a.InspectionCompleted,
                    a.NativeReceiptRecordOccurrences, a.SemanticCount, a.GuardPairCount,
                    findings = a.Findings, a.NativeDiagnosticCounts
                }).ToArray()
            });
            await File.WriteAllTextAsync(Path.Combine(output, "inspector-exit.txt"), exit.ToString() + "\n");
            Console.WriteLine($"EVIDENCE_AUDIT_FINAL exit={exit} artifacts={audits.Count} omitted_console_events={consoleOmitted}; original ZIPs and complete per-artifact reports retained.");
        }
        return exit;
    }

    private static async Task Download(HttpClient http, Uri initial, string destination, long limit, CancellationToken token)
    {
        Uri current = initial;
        for (int redirects = 0; redirects <= 4; redirects++)
        {
            if (current.Scheme != Uri.UriSchemeHttps || !string.IsNullOrEmpty(current.UserInfo) || current.Port != 443)
                throw new InvalidDataException("Non-HTTPS artifact redirect refused.");
            using var request = new HttpRequestMessage(HttpMethod.Get, current);
            if (redirects == 0)
            {
                if (current.Host != "api.github.com") throw new InvalidDataException("Unexpected API origin.");
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", secret);
                request.Headers.Add("X-GitHub-Api-Version", "2022-11-28");
                request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
            }
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
            if ((int)response.StatusCode is 301 or 302 or 303 or 307 or 308)
            {
                Uri location = response.Headers.Location ?? throw new InvalidDataException("Missing artifact redirect.");
                current = location.IsAbsoluteUri ? location : new Uri(current, location);
                continue; // The bearer token is never sent on a redirect request.
            }
            if (response.StatusCode != HttpStatusCode.OK) throw new InvalidDataException("Artifact API or download returned a non-200 status.");
            if (response.Content.Headers.ContentLength is long declared && declared > limit)
                throw new InvalidDataException("Artifact response exceeds the inspection byte bound.");
            await using var source = await response.Content.ReadAsStreamAsync(token);
            await using var target = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            byte[] buffer = new byte[131072];
            long count = 0;
            int read;
            while ((read = await source.ReadAsync(buffer.AsMemory(), token)) != 0)
            {
                count = checked(count + read);
                if (count > limit) throw new InvalidDataException("Artifact download exceeds the inspection byte bound.");
                await target.WriteAsync(buffer.AsMemory(0, read), token);
            }
            if (count == 0) throw new InvalidDataException("Empty artifact response.");
            await target.FlushAsync(token);
            return;
        }
        throw new InvalidDataException("Artifact redirect bound exceeded.");
    }

    private static void VerifyDigest(string actual, string expected)
    {
        if (!HashPattern.IsMatch(actual) || !HashPattern.IsMatch(expected) ||
            !actual.Equals(expected, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Archive SHA256 differs. Archive will not be opened.");
    }

    private static string SafeName(string name)
    {
        if (string.IsNullOrEmpty(name) || name.StartsWith('/') || name.Contains('\\') || name.Contains(':') || name.Contains('\0'))
            throw new InvalidDataException("Unsafe archive member path.");
        string value = name.TrimEnd('/');
        if (value.Split('/').Any(p => p is "" or "." or "..")) throw new InvalidDataException("Unsafe archive member component.");
        return value;
    }

    private static void Extract(string zipPath, string destination, Audit audit)
    {
        if (!audit.DigestVerifiedBeforeOpeningZip) throw new InvalidDataException("ZIP open requires verified exact digest.");
        Directory.CreateDirectory(destination);
        using var archive = ZipFile.OpenRead(zipPath);
        if (archive.Entries.Count > MaxEntries) throw new InvalidDataException("Archive member bound exceeded.");
        var names = new HashSet<string>(StringComparer.Ordinal);
        long declaredTotal = 0;
        foreach (ZipArchiveEntry entry in archive.Entries)
        {
            string relative = SafeName(entry.FullName);
            if (!names.Add(relative)) throw new InvalidDataException("Duplicate archive member.");
            int unixType = (entry.ExternalAttributes >> 16) & 0xf000;
            if (unixType is not (0 or 0x8000 or 0x4000)) throw new InvalidDataException("Non-regular archive member refused.");
            if (entry.FullName.EndsWith('/')) continue;
            if (entry.Length < 0 || entry.Length > MaxMemberBytes) throw new InvalidDataException("Member size bound exceeded.");
            declaredTotal = checked(declaredTotal + entry.Length);
            if (declaredTotal > MaxExpandedBytes) throw new InvalidDataException("Expanded archive byte bound exceeded.");
            string path = Path.Combine(destination, relative.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            using var input = entry.Open();
            using var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            using var digest = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            byte[] buffer = new byte[131072];
            long actual = 0;
            int read;
            while ((read = input.Read(buffer, 0, buffer.Length)) != 0)
            {
                actual = checked(actual + read);
                if (actual > entry.Length || actual > MaxMemberBytes) throw new InvalidDataException("Expanded member size differs.");
                digest.AppendData(buffer, 0, read);
                output.Write(buffer, 0, read);
            }
            if (actual != entry.Length) throw new InvalidDataException("Member ended before declared size.");
            audit.Inventory.Add(new Member(relative, actual, entry.CompressedLength,
                Convert.ToHexString(digest.GetHashAndReset()).ToLowerInvariant(), entry.ExternalAttributes));
        }
    }

    private static void Inspect(string extracted, string folder, Audit audit)
    {
        // Print complete small stderr before routine inventories/summaries so
        // the fatal managed/native stack cannot be hidden by a console budget.
        foreach (Member stderr in audit.Inventory.Where(m => m.Path.EndsWith(".err.log", StringComparison.OrdinalIgnoreCase) && m.Bytes is > 0 and <= 131072))
            Emit("complete_stderr", new { artifact = audit.Expected.Label, stderr.Path, stderr.Bytes, stderr.Sha256,
                text = File.ReadAllText(Local(extracted, stderr.Path)), exact_original_bytes_in_archive = true }, 900000);
        var jsons = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        var parseProblems = new List<(string Path, string Reason, string? Type)>();
        foreach (Member member in audit.Inventory.Where(m => m.Path.EndsWith(".json", StringComparison.OrdinalIgnoreCase)))
        {
            if (member.Bytes > MaxJsonBytes)
            {
                parseProblems.Add((member.Path, "JSON exceeds bounded inspection size; original member remains preserved.", null));
                continue;
            }
            try
            {
                using var document = JsonDocument.Parse(File.ReadAllBytes(Local(extracted, member.Path)), new JsonDocumentOptions { MaxDepth = 128 });
                RejectDuplicateKeys(document.RootElement);
                jsons.Add(member.Path, document.RootElement.Clone());
            }
            catch (Exception error)
            {
                parseProblems.Add((member.Path, "JSON could not be unambiguously inspected.", error.GetType().Name));
            }
        }
        foreach (var item in jsons.Where(p => IsReceipt(p.Key, p.Value)))
        {
            string? scope = Text(item.Value, "scope");
            if (scope is not null && (scope.StartsWith("Pure production guard/parser checks", StringComparison.Ordinal) ||
                scope.StartsWith("Pure validation, temporary input guards and owned lightweight .NET children only.", StringComparison.Ordinal)))
            {
                string directory = item.Key.Contains('/') ? item.Key[..item.Key.LastIndexOf('/')] + "/" : "";
                if (directory.Length == 0) Add(audit, "incomplete", item.Key, "Synthetic suite declaration is at archive root; refusing to classify the entire archive as synthetic.");
                else
                {
                    audit.DeclaredSyntheticScopes.Add(directory);
                    EmitUniqueJson("synthetic_suite_receipt", item.Key, item.Value, 45000);
                    if (Flag(item.Value, "passed") is false)
                        Add(audit, "failure", item.Key, "The self-test suite itself failed; child counterexamples remain separately classified.");
                }
            }
        }
        foreach (var problem in parseProblems)
            Add(audit, IsSynthetic(audit, problem.Path) ? "synthetic_incomplete_observation" : "incomplete", problem.Path, problem.Reason, new { exception_type = problem.Type });
        foreach (var item in jsons.Where(p => IsReceipt(p.Key, p.Value)))
            InspectReceipt(item.Key, item.Value, extracted, audit);
        foreach (var item in jsons.Where(p => p.Key.EndsWith(".inputs-before.json", StringComparison.Ordinal)))
        {
            string afterPath = item.Key[..^".inputs-before.json".Length] + ".inputs-after.json";
            if (!jsons.TryGetValue(afterPath, out var after))
            {
                Add(audit, IsSynthetic(audit, item.Key) ? "synthetic_incomplete_observation" : "incomplete", item.Key, "Input guard is missing its after snapshot.");
                continue;
            }
            GuardComparison comparison = CompareGuards(item.Value, after);
            bool synthetic = IsSynthetic(audit, item.Key);
            if (!synthetic) audit.GuardPairCount++;
            var observation = new
            {
                before_path = item.Key, after_path = afterPath, synthetic_control_evidence = synthetic,
                before_file_sha256 = Find(audit, item.Key)?.Sha256,
                after_file_sha256 = Find(audit, afterPath)?.Sha256, comparison,
                before_metadata = Omit(item.Value, "files"), after_metadata = Omit(after, "files")
            };
            audit.Guards.Add(observation);
            Emit("input_guard", observation);
            if (!comparison.Comparable) Add(audit, synthetic ? "synthetic_incomplete_observation" : "incomplete", item.Key, "Guard inventory is missing or malformed.", comparison);
            if (!comparison.Equal) Add(audit, synthetic ? "synthetic_failed_observation" : "failure", item.Key, "Before/after guarded identity differs or snapshot reports capture errors.", comparison);
        }
        foreach (var item in jsons.Where(p => p.Key.EndsWith(".inputs-after.json", StringComparison.Ordinal)))
        {
            string before = item.Key[..^".inputs-after.json".Length] + ".inputs-before.json";
            if (!jsons.ContainsKey(before)) Add(audit, IsSynthetic(audit, item.Key) ? "synthetic_incomplete_observation" : "incomplete", item.Key, "After snapshot has no before snapshot.");
        }
        foreach (var item in jsons.Where(p => IsSemantic(p.Key)))
        {
            audit.SemanticCount++;
            var observation = new
            {
                member = item.Key, sha256 = Find(audit, item.Key)?.Sha256,
                top_level = Outline(item.Value), identity_fields = IdentityFields(item.Value)
            };
            audit.Semantics.Add(observation);
            Emit("semantic_metadata", observation, 12000);
            if (Flag(item.Value, "passed") is false) Add(audit, "failure", item.Key, "Semantic report records passed=false.");
            else if (!Flag(item.Value, "passed").HasValue) Add(audit, "incomplete", item.Key, "Semantic filename has no explicit boolean passed field.");
            if (Targeted(item.Key))
                EmitUniqueJson("focused_semantic_complete", item.Key, item.Value, 220000);
        }
        foreach (var item in jsons.Where(p => p.Key.EndsWith(".guard.json", StringComparison.Ordinal)))
        {
            EmitUniqueJson("recorded_guard_verdict", item.Key, item.Value, 24000);
            if (Flag(item.Value, "passed") is false || Flag(item.Value, "inputs_unchanged") is false)
                Add(audit, IsSynthetic(audit, item.Key) ? "synthetic_failed_observation" : "failure", item.Key, "Recorded native/input guard verdict failed.");
        }
        InspectManagedBinaries(extracted, audit);
        foreach (Member member in audit.Inventory.Where(m => m.Path.EndsWith(".log", StringComparison.OrdinalIgnoreCase) || m.Path.EndsWith(".txt", StringComparison.OrdinalIgnoreCase) || m.Path.EndsWith(".sha256", StringComparison.OrdinalIgnoreCase)))
            InspectText(member, extracted, folder, audit);
        if (audit.NativeReceiptRecordOccurrences == 0) Add(audit, "incomplete", "archive", "No recognized native-process receipt records were supplied.");
        if (audit.SemanticCount == 0) Add(audit, "incomplete", "archive", "No semantic JSON reports were supplied.");
        if (audit.GuardPairCount == 0) Add(audit, "incomplete", "archive", "No before/after input-guard pairs were supplied. Job/PASS lines cannot replace them.");
        if (audit.ManagedBinaries.Count == 0) Add(audit, "incomplete", "archive", "No preserved game or launcher PE was supplied; recorded PE/MVID values cannot be recomputed here.");
    }

    private static bool IsReceipt(string path, JsonElement root) =>
        root.ValueKind == JsonValueKind.Object &&
        (path.EndsWith("receipt.json", StringComparison.OrdinalIgnoreCase) ||
         path.EndsWith("csharp_runner_latest.json", StringComparison.OrdinalIgnoreCase) ||
         (root.TryGetProperty("native_exit_code", out _) && root.TryGetProperty("native_joined", out _)));

    private static bool IsSemantic(string path) =>
        path.EndsWith(".semantic.json", StringComparison.OrdinalIgnoreCase) ||
        (Path.GetFileName(path).StartsWith("csharp_check_", StringComparison.Ordinal) && path.EndsWith(".json", StringComparison.OrdinalIgnoreCase));

    private static bool Targeted(string path) =>
        path.Contains("shape-metadata", StringComparison.OrdinalIgnoreCase) ||
        path.Contains("transition-identity", StringComparison.OrdinalIgnoreCase) ||
        path.Contains("stop-settlement", StringComparison.OrdinalIgnoreCase);

    private static void InspectReceipt(string path, JsonElement root, string extracted, Audit audit)
    {
        bool declaredSynthetic = IsSynthetic(audit, path) || Flag(root, "test_process") is true;
        if (root.TryGetProperty("records", out _))
            Emit("receipt_header", new { member = path, raw_header = Omit(root, "records"), synthetic_control_evidence = declaredSynthetic });
        else if (!root.TryGetProperty("native_exit_code", out _) && !root.TryGetProperty("exit_code", out _))
            EmitUniqueJson("raw_receipt", path, root, 45000);
        if (Flag(root, "passed") is false) Add(audit, declaredSynthetic ? "synthetic_failed_observation" : "failure", path, "Receipt records passed=false.");
        var rows = new List<JsonElement>();
        if (root.TryGetProperty("records", out var records) && records.ValueKind == JsonValueKind.Array)
            rows.AddRange(records.EnumerateArray().Select(r => r.Clone()));
        else if (root.TryGetProperty("native_exit_code", out _) || root.TryGetProperty("exit_code", out _))
            rows.Add(root);
        foreach (JsonElement row in rows)
        {
            if (row.ValueKind != JsonValueKind.Object) { Add(audit, "incomplete", path, "Receipt record is not an object."); continue; }
            bool synthetic = declaredSynthetic || Flag(row, "test_process") is true;
            if (synthetic) audit.SyntheticReceiptRecordOccurrences++; else audit.NativeReceiptRecordOccurrences++;
            string failureSeverity = synthetic ? "synthetic_failed_observation" : "failure";
            string incompleteSeverity = synthetic ? "synthetic_incomplete_observation" : "incomplete";
            string label = Text(row, "mode") ?? Text(row, "label") ?? "<unlabelled>";
            string source = path + "#" + label;
            long? actualExit = Number(row, "native_exit_code") ?? Number(row, "exit_code");
            if (!actualExit.HasValue) Add(audit, incompleteSeverity, source, "Actual native exit is unavailable.");
            else if (actualExit.Value != 0) Add(audit, failureSeverity, source, "Recorded native exit is nonzero; expected controls are not exempted.", new { native_exit_code = actualExit });
            if (Flag(row, "passed") is false) Add(audit, failureSeverity, source, "Native receipt record failed.");
            foreach (string key in new[] { "native_joined", "pipes_drained", "inputs_unchanged" })
            {
                bool? flag = Flag(row, key);
                if (flag is false) Add(audit, failureSeverity, source, "Recorded ownership/guard flag is false.", new { key });
                else if (!flag.HasValue) Add(audit, incompleteSeverity, source, "Receipt does not record this ownership/guard fact.", new { key });
            }
            if (Number(row, "runtime_error_line_count") is long count && count > 0)
                Add(audit, failureSeverity, source, "Receipt records native runtime diagnostics.", new { count });
            string? prefix = Text(row, "log_prefix") ?? Text(row, "prefix");
            var files = new Dictionary<string, object?>(StringComparer.Ordinal);
            foreach (string suffix in new[] { ".out.log", ".err.log", ".engine.log", ".inputs-before.json", ".inputs-after.json" })
            {
                Member? member = prefix is null ? null : Resolve(audit, path, prefix + suffix);
                if (member is null && suffix == ".engine.log" && prefix is not null && row.TryGetProperty("native_arguments", out _))
                    member = Resolve(audit, path, prefix + ".log");
                files[suffix] = member is null ? null : new { member.Path, member.Bytes, member.Sha256 };
                if (member is not null && suffix.EndsWith(".log", StringComparison.Ordinal) && !synthetic)
                    audit.ResolvedNativeLogMembers.Add(member.Path);
                if (member is null) Add(audit, incompleteSeverity, source, "Referenced native capture member is missing or ambiguous.", new { suffix });
                else if (suffix == ".engine.log" && member.Bytes == 0) Add(audit, incompleteSeverity, source, "Completed engine log is empty.");
            }
            if (row.TryGetProperty("artifact_sha256", out var hashes) && hashes.ValueKind == JsonValueKind.Object)
                foreach (JsonProperty declared in hashes.EnumerateObject())
                {
                    Member? actual = Resolve(audit, path, declared.Name);
                    string? expected = declared.Value.ValueKind == JsonValueKind.String ? declared.Value.GetString() : null;
                    if (actual is null) Add(audit, incompleteSeverity, source, "A receipt-hashed artifact is missing or ambiguous.", new { member = declared.Name });
                    else if (expected is null || !HashPattern.IsMatch(expected) || !actual.Sha256.Equals(expected, StringComparison.OrdinalIgnoreCase))
                        Add(audit, failureSeverity, source, "Receipt artifact SHA256 mismatch.", new { member = actual.Path, recorded = expected, actual = actual.Sha256 });
                }
            var observation = new { receipt = path, label, synthetic_control_evidence = synthetic, recorded_native_exit_code = actualExit, record = row.Clone(), resolved_files = files };
            audit.Receipts.Add(observation);
            Emit("native_process_record", observation, 26000);
        }
    }

    private static Member? Resolve(Audit audit, string context, string declared)
    {
        string normalized = declared.Replace('\\', '/');
        string filename = normalized.Split('/').Last();
        string directory = context.Contains('/') ? context[..context.LastIndexOf('/')] : "";
        string sibling = string.IsNullOrEmpty(directory) ? filename : directory + "/" + filename;
        Member? adjacent = Find(audit, sibling);
        if (adjacent is not null) return adjacent;
        Member? exact = Find(audit, normalized.TrimStart('/'));
        if (exact is not null) return exact;
        string[] wanted = normalized.Split('/', StringSplitOptions.RemoveEmptyEntries);
        int best = 0;
        var matches = new List<Member>();
        foreach (Member member in audit.Inventory)
        {
            string[] actual = member.Path.Split('/');
            int common = 0;
            while (common < wanted.Length && common < actual.Length &&
                wanted[^(common + 1)].Equals(actual[^(common + 1)], StringComparison.Ordinal)) common++;
            if (common > best) { best = common; matches.Clear(); }
            if (common == best && common > 0) matches.Add(member);
        }
        return best > 0 && matches.Count == 1 ? matches[0] : null;
    }

    private static GuardComparison CompareGuards(JsonElement before, JsonElement after)
    {
        var errors = new List<string>();
        var changed = new SortedSet<string>(StringComparer.Ordinal);
        Dictionary<string, string>? a = ReadMap(before, errors, "before");
        Dictionary<string, string>? b = ReadMap(after, errors, "after");
        foreach (string key in new[] { "engine_sha256", "controller_sha256" })
        {
            string? av = Text(before, key), bv = Text(after, key);
            if (av is null || bv is null || !HashPattern.IsMatch(av) || !HashPattern.IsMatch(bv)) errors.Add("Missing or invalid " + key);
            if (av != bv) changed.Add("<" + key + ">");
        }
        if (!Flag(before, "override_present").HasValue || !Flag(after, "override_present").HasValue)
            errors.Add("Missing override presence observation.");
        if (Flag(before, "override_present") != Flag(after, "override_present")) changed.Add("override.cfg<presence>");
        foreach (var pair in new[] { (Root: before, Phase: "before"), (Root: after, Phase: "after") })
            if (pair.Root.ValueKind != JsonValueKind.Object || !pair.Root.TryGetProperty("errors", out var captureErrors) || captureErrors.ValueKind != JsonValueKind.Array)
                errors.Add(pair.Phase + " snapshot capture-error inventory is missing.");
            else foreach (JsonElement error in captureErrors.EnumerateArray()) errors.Add(pair.Phase + ": " + error.GetRawText());
        if (a is not null && b is not null)
            foreach (string key in a.Keys.Concat(b.Keys).Distinct(StringComparer.Ordinal))
                if (!a.TryGetValue(key, out string? av) || !b.TryGetValue(key, out string? bv) || av != bv) changed.Add(key);
        if (Number(before, "compiled_source_count") != Number(after, "compiled_source_count")) changed.Add("<compiled_source_count>");
        bool comparable = a is not null && b is not null;
        return new GuardComparison(comparable, comparable && changed.Count == 0 && errors.Count == 0,
            a?.Count ?? 0, b?.Count ?? 0, a is null ? null : MapHash(a), b is null ? null : MapHash(b),
            changed.ToArray(), errors.ToArray());
    }

    private static Dictionary<string, string>? ReadMap(JsonElement root, List<string> errors, string phase)
    {
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("files", out var files) || files.ValueKind != JsonValueKind.Object)
        { errors.Add(phase + " files map missing."); return null; }
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (JsonProperty file in files.EnumerateObject())
        {
            string? value = file.Value.ValueKind == JsonValueKind.String ? file.Value.GetString() : null;
            if (value is null || !HashPattern.IsMatch(value)) { errors.Add(phase + " invalid digest: " + file.Name); return null; }
            if (!result.TryAdd(file.Name, value)) { errors.Add(phase + " duplicate file: " + file.Name); return null; }
        }
        if (result.Count == 0) { errors.Add(phase + " files map empty."); return null; }
        return result;
    }

    private static string MapHash(Dictionary<string, string> map) =>
        Hash(JsonSerializer.SerializeToUtf8Bytes(map.OrderBy(p => p.Key, StringComparer.Ordinal).ToDictionary(p => p.Key, p => p.Value), Compact));

    private static void InspectManagedBinaries(string extracted, Audit audit)
    {
        foreach (Member member in audit.Inventory.Where(m => !IsSynthetic(audit, m.Path) && (Path.GetFileName(m.Path) is "PredatorIsle.dll" or "PredatorIsle.Checks.dll")))
        {
            try
            {
                using var file = File.OpenRead(Local(extracted, member.Path));
                using var pe = new PEReader(file);
                if (!pe.HasMetadata) throw new InvalidDataException("PE has no managed metadata.");
                MetadataReader metadata = pe.GetMetadataReader();
                var evidence = new
                {
                    member = member.Path, member.Bytes, member.Sha256,
                    module_version_id = metadata.GetGuid(metadata.GetModuleDefinition().Mvid).ToString("D"),
                    assembly_name = metadata.IsAssembly ? metadata.GetString(metadata.GetAssemblyDefinition().Name) : null
                };
                audit.ManagedBinaries.Add(evidence);
                Emit("managed_pe_identity", evidence);
            }
            catch (Exception error)
            { Add(audit, "incomplete", member.Path, "Preserved PE metadata could not be inspected.", new { exception_type = error.GetType().Name }); }
        }
    }

    private static void InspectText(Member member, string extracted, string folder, Audit audit)
    {
        string filename = Path.GetFileName(member.Path);
        bool synthetic = IsSynthetic(audit, member.Path);
        bool native = !synthetic && (filename.EndsWith(".out.log", StringComparison.OrdinalIgnoreCase) ||
            filename.EndsWith(".err.log", StringComparison.OrdinalIgnoreCase) ||
            filename.EndsWith(".engine.log", StringComparison.OrdinalIgnoreCase) ||
            audit.ResolvedNativeLogMembers.Contains(member.Path));
        bool identities = filename is "commit.txt" or "tree.txt" or "compiled.sha256" or "engine.sha256" or "launcher-exits.txt" or "compiled-after-check.log";
        using var reader = new StreamReader(Local(extracted, member.Path), Encoding.UTF8, true);
        using var findings = new StreamWriter(Path.Combine(folder, "native-diagnostics.ndjson"), append: true, new UTF8Encoding(false));
        string? line;
        int number = 0;
        int following = 0;
        var preceding = new Queue<(int Line, string Text)>();
        while ((line = reader.ReadLine()) is not null)
        {
            number++;
            string? kind = IsNativeError(line) ? "error_or_leak" : Warning.IsMatch(line) ? "warning" : null;
            if (kind is not null)
            {
                string key = (synthetic ? "synthetic_" : native ? "native_" : "unclassified_") + kind;
                audit.NativeDiagnosticCounts[key] = audit.NativeDiagnosticCounts.GetValueOrDefault(key) + 1;
                var item = new { file = member.Path, line = number, kind, native_capture_member = native, synthetic_control_evidence = synthetic, text = line };
                foreach (var context in preceding)
                {
                    var prior = new { file = member.Path, line = context.Line, kind = "preceding_context", text = context.Text };
                    findings.WriteLine(JsonSerializer.Serialize(prior, Compact));
                    Emit("native_diagnostic_context", prior, 10000);
                }
                findings.WriteLine(JsonSerializer.Serialize(item, Compact));
                Emit("native_diagnostic", item, 14000);
                following = 40;
                if (synthetic)
                    Add(audit, "synthetic_diagnostic_observation", member.Path + ":" + number, "Synthetic controller/guard evidence; preserved without attribution to a Godot process.", new { text = Short(line, 1600) });
                else if (native && kind == "error_or_leak")
                    Add(audit, "failure", member.Path + ":" + number, "Native capture contains an actual error/leak diagnostic.", new { text = Short(line, 1600) });
                else if (kind == "warning") Add(audit, "warning", member.Path + ":" + number, "Warning preserved; no clean-native claim inferred.", new { text = Short(line, 1600) });
                else Add(audit, "incomplete", member.Path + ":" + number, "Error diagnostic occurs in an unclassified log; requires manual attribution.", new { text = Short(line, 1600) });
            }
            else if (following-- > 0)
            {
                var item = new { file = member.Path, line = number, kind = "following_context", text = line };
                findings.WriteLine(JsonSerializer.Serialize(item, Compact));
                Emit("native_diagnostic_context", item, 6000);
            }
            if (line.StartsWith("SHAPE_METADATA_OBSERVATIONS ", StringComparison.Ordinal) ||
                line.StartsWith("TRANSITION_IDENTITY_OBSERVATIONS ", StringComparison.Ordinal) ||
                line.StartsWith("STOP_SETTLEMENT ", StringComparison.Ordinal))
                Emit("focused_stdout_complete", new { member = member.Path, line_number = number, text = line }, 220000);
            if (identities) Emit("identity_or_outer_exit_line", new { member = member.Path, line_number = number, text = line }, 12000);
            preceding.Enqueue((number, line));
            while (preceding.Count > 40) preceding.Dequeue();
        }
    }

    private static object Outline(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object) return new { kind = root.ValueKind.ToString() };
        var result = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (JsonProperty property in root.EnumerateObject())
        {
            JsonElement value = property.Value;
            result[property.Name] = value.ValueKind switch
            {
                JsonValueKind.Object => new { kind = "object", keys = value.EnumerateObject().Select(p => p.Name).ToArray(), sha256 = Hash(Encoding.UTF8.GetBytes(value.GetRawText())) },
                JsonValueKind.Array => new { kind = "array", count = value.GetArrayLength(), sha256 = Hash(Encoding.UTF8.GetBytes(value.GetRawText())) },
                JsonValueKind.String => Short(value.GetString() ?? "", 3000),
                _ => value.Clone()
            };
        }
        return result;
    }

    private static object[] IdentityFields(JsonElement root)
    {
        var result = new List<object>();
        Visit(root, "$", 0);
        return result.ToArray();
        void Visit(JsonElement value, string path, int depth)
        {
            if (depth > 12) return;
            if (value.ValueKind == JsonValueKind.Object)
                foreach (JsonProperty property in value.EnumerateObject())
                {
                    string key = property.Name;
                    if (key.Contains("assembly", StringComparison.OrdinalIgnoreCase) || key.Contains("mvid", StringComparison.OrdinalIgnoreCase) ||
                        key.Contains("module_version", StringComparison.OrdinalIgnoreCase) || key.Contains("source", StringComparison.OrdinalIgnoreCase) ||
                        key.Contains("fixture", StringComparison.OrdinalIgnoreCase) || key.Contains("revision", StringComparison.OrdinalIgnoreCase))
                        if (property.Value.GetRawText().Length <= 12000) result.Add(new { path = path + "." + key, value = property.Value.Clone() });
                    if (property.Value.ValueKind == JsonValueKind.Object) Visit(property.Value, path + "." + key, depth + 1);
                }
        }
    }

    private static object Omit(JsonElement root, string omitted) =>
        root.ValueKind == JsonValueKind.Object ?
        root.EnumerateObject().Where(p => p.Name != omitted).ToDictionary(p => p.Name, p => p.Value.Clone()) :
        new { malformed_object = root.Clone() };

    private static void RejectDuplicateKeys(JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.Object)
        {
            var keys = new HashSet<string>(StringComparer.Ordinal);
            foreach (JsonProperty item in value.EnumerateObject())
            { if (!keys.Add(item.Name)) throw new InvalidDataException("Duplicate JSON key."); RejectDuplicateKeys(item.Value); }
        }
        else if (value.ValueKind == JsonValueKind.Array)
            foreach (JsonElement child in value.EnumerateArray()) RejectDuplicateKeys(child);
    }

    private static void EmitUniqueJson(string kind, string path, JsonElement value, int limit)
    {
        string raw = value.GetRawText();
        string hash = Hash(Encoding.UTF8.GetBytes(raw));
        if (ConsoleJsonHashes.Add(hash)) Emit(kind, new { member = path, raw_json_sha256 = hash, payload = value.Clone() }, limit);
        else Emit("duplicate_json_reference", new { member = path, raw_json_sha256 = hash });
    }

    private static bool IsSynthetic(Audit audit, string path) =>
        audit.DeclaredSyntheticScopes.Any(prefix => path.StartsWith(prefix, StringComparison.Ordinal));

    private static bool? Flag(JsonElement root, string key) =>
        root.ValueKind == JsonValueKind.Object && root.TryGetProperty(key, out var value) ?
        value.ValueKind == JsonValueKind.True ? true : value.ValueKind == JsonValueKind.False ? false : null : null;
    private static long? Number(JsonElement root, string key) =>
        root.ValueKind == JsonValueKind.Object && root.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out long number) ? number : null;
    private static string? Text(JsonElement root, string key) =>
        root.ValueKind == JsonValueKind.Object && root.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
    private static string Local(string root, string relative) => Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));
    private static Member? Find(Audit audit, string path) => audit.Inventory.FirstOrDefault(m => m.Path == path);
    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    private static string HashFile(string path) { using var stream = File.OpenRead(path); return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant(); }
    private static string Short(string value, int limit) => value.Length <= limit ? value : value[..limit] + " [console excerpt; original retained]";
    private static void Save(string path, object value) => File.WriteAllText(path, JsonSerializer.Serialize(value, Json) + "\n", new UTF8Encoding(false));
    private static void Add(Audit audit, string severity, string source, string reason, object? details = null)
    {
        var finding = new Finding(severity, source, reason, details);
        audit.Findings.Add(finding);
        Emit("finding", new { artifact = audit.Expected.Label, finding }, 22000);
    }
    private static void Emit(string kind, object value, int perEventLimit = 18000)
    {
        string serialized = JsonSerializer.Serialize(new { kind, value }, Compact);
        if (!string.IsNullOrEmpty(secret)) serialized = serialized.Replace(secret, "[REDACTED_TOKEN]", StringComparison.Ordinal);
        serialized = TokenPattern.Replace(serialized, "[REDACTED_TOKEN]");
        serialized = SignedUrl.Replace(serialized, "[REDACTED_SIGNED_URL]");
        if (serialized.Length > perEventLimit)
            serialized = JsonSerializer.Serialize(new { kind, console_omitted = true, original_characters = serialized.Length,
                reason = "Per-event console bound. Complete raw member and inspection report remain in the artifact." }, Compact);
        int budget = kind is "complete_stderr" or "native_diagnostic" or "native_diagnostic_context" ? ConsoleLimit + 900000 : ConsoleLimit;
        if (consoleChars + serialized.Length > budget) { consoleOmitted++; return; }
        consoleChars += serialized.Length;
        Console.WriteLine("EVIDENCE_AUDIT " + serialized);
    }

    private static int SelfTest()
    {
        int checks = 0;
        void Require(bool condition, string message) { checks++; if (!condition) throw new InvalidOperationException(message); }
        void Refuses(Action action, string message)
        {
            bool refused = false;
            try { action(); } catch (InvalidDataException) { refused = true; }
            Require(refused, message);
        }
        try
        {
            Require(SafeName("capture/a.inputs-before.json") == "capture/a.inputs-before.json", "Safe member changed.");
            foreach (string bad in new[] { "../escape", "/absolute", "C:/escape", "a\\b", "a/./b", "a//b", "a/../b", "\0bad" })
                Refuses(() => SafeName(bad), "Unsafe ZIP member accepted.");
            string digest = new('a', 64), other = new('b', 64);
            VerifyDigest(digest, digest);
            Refuses(() => VerifyDigest(digest, other), "Mismatched archive opened.");
            string Snapshot(string fileDigest, string time, string engine) => JsonSerializer.Serialize(new
            {
                captured_utc = time, files = new Dictionary<string, string> { ["game.dll"] = fileDigest },
                errors = Array.Empty<string>(), engine_sha256 = engine, controller_sha256 = digest, override_present = false, compiled_source_count = 1
            });
            using var a = JsonDocument.Parse(Snapshot(digest, "first", digest));
            using var same = JsonDocument.Parse(Snapshot(digest, "second", digest));
            using var changed = JsonDocument.Parse(Snapshot(other, "second", digest));
            using var engineChanged = JsonDocument.Parse(Snapshot(digest, "second", other));
            using var missing = JsonDocument.Parse("{}");
            Require(CompareGuards(a.RootElement, same.RootElement).Equal, "Timestamp alone changed guarded identity.");
            Require(!CompareGuards(a.RootElement, changed.RootElement).Equal, "Input mutation accepted.");
            Require(!CompareGuards(a.RootElement, engineChanged.RootElement).Equal, "Engine mutation accepted.");
            Require(!CompareGuards(a.RootElement, missing.RootElement).Comparable, "Missing inventory accepted.");
            foreach (string error in new[] { "ERROR: Failed to read the root certificate store.", "ERROR: leak", "WARNING: ObjectDB instances leaked at exit.",
                "2 RID allocations of type 'JoltShape3D' were leaked at exit.", "Unhandled exception. System.ArgumentException: Disposable not registered",
                "WARNING: 1 RID of type JoltShape3D was leaked.", "WARNING: 1 resource is still in use.",
                "Assertion failed: native input", "Parse Error: invalid shader", "Handle is not initialized" })
                Require(IsNativeError(error), "Actual native diagnostic was lost.");
            Require(!IsNativeError("warning=false, leaked=0, error_count=0"), "Fixture counters treated as actual diagnostics.");
            Require(!IsNativeError("Object lifetime observation: warning=false; leaked=0"), "Narrative counters treated as actual diagnostics.");
            Require(Warning.IsMatch("WARNING: Could not set V-Sync mode") && !IsNativeError("WARNING: Could not set V-Sync mode"), "Benign warning classification changed.");
            using var baseline = JsonDocument.Parse("{\"passed\":false,\"exit_code\":1}");
            Require(Number(baseline.RootElement, "exit_code") == 1 && Flag(baseline.RootElement, "passed") is false, "Baseline outcome rewritten.");
            using var unavailable = JsonDocument.Parse("{\"native_exit_code\":null}");
            Require(Number(unavailable.RootElement, "native_exit_code") is null, "Unavailable exit was invented or failed inspection.");
            using var duplicate = JsonDocument.Parse("{\"files\":{\"game.dll\":\"a\",\"game.dll\":\"b\"}}");
            Refuses(() => RejectDuplicateKeys(duplicate.RootElement), "Duplicate JSON guard accepted.");
            Require(Targeted("data/csharp_check_shape-metadata-lifetime_latest.json") &&
                Targeted("01_terrain-transition-identity.semantic.json") && Targeted("02_terrain-stop-settlement.semantic.json"), "Focused proof omitted.");
            string temporary = Path.Combine(Path.GetTempPath(), "terrain-evidence-inspector-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(temporary);
            try
            {
                string validZip = Path.Combine(temporary, "valid.zip");
                using (var zip = ZipFile.Open(validZip, ZipArchiveMode.Create))
                using (var writer = new StreamWriter(zip.CreateEntry("owned/value.txt").Open(), new UTF8Encoding(false)))
                    writer.Write("exact bytes");
                var spec = new ArtifactSpec(1, "self-test", HashFile(validZip), null, null);
                var blocked = new Audit { Expected = spec };
                Refuses(() => Extract(validZip, Path.Combine(temporary, "blocked"), blocked), "Unverified ZIP was opened.");
                var valid = new Audit { Expected = spec, DigestVerifiedBeforeOpeningZip = true };
                Extract(validZip, Path.Combine(temporary, "valid"), valid);
                Require(valid.Inventory.Count == 1 && valid.Inventory[0].Sha256 == Hash(Encoding.UTF8.GetBytes("exact bytes")), "Extracted member digest differs.");
                foreach (bool duplicateName in new[] { false, true })
                {
                    string badZip = Path.Combine(temporary, duplicateName ? "duplicate.zip" : "escape.zip");
                    using (var zip = ZipFile.Open(badZip, ZipArchiveMode.Create))
                    {
                        zip.CreateEntry(duplicateName ? "same.txt" : "../outside.txt");
                        if (duplicateName) zip.CreateEntry("same.txt");
                    }
                    var bad = new Audit { Expected = spec, DigestVerifiedBeforeOpeningZip = true };
                    Refuses(() => Extract(badZip, Path.Combine(temporary, duplicateName ? "duplicate" : "escape"), bad), "Unsafe/duplicate real ZIP accepted.");
                }
            }
            finally { Directory.Delete(temporary, true); }
            Console.WriteLine($"EVIDENCE_INSPECTOR_SELF_TEST passed={checks}; no network, Godot or game assembly execution.");
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine($"EVIDENCE_INSPECTOR_SELF_TEST failed after {checks}: {error.GetType().Name}");
            return 1;
        }
    }
}
