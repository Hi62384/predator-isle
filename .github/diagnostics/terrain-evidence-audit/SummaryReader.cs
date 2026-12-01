using System.IO.Compression;
using System.Net.Http;
using System.Text;
using System.Text.Json;

internal static partial class Program
{
    private const int SummaryTextLimit = 64 * 1024;
    private const int SummaryReportLimit = 16 * 1024 * 1024;
    private const int SummaryConsoleByteLimit = 2 * 1024 * 1024;
    private static readonly string[] SummaryRuntimeNames =
    {
        "dotnet-info.txt", "dotnet-version.txt", "dotnet-runtime-info.json",
        "engine.sha256", "compiled.sha256", "gc-configuration.json", "gc-config.json"
    };

    private static async Task<int> RunSummaryOnly(string[] args)
    {
        if (args.Length != 4 || args[0] != "--manifest" || args[2] != "--output")
        {
            Console.Error.WriteLine("Use --summary-only --manifest REQUEST --output NEW_DIRECTORY.");
            return 2;
        }
        string output = Path.GetFullPath(args[3]);
        if (Directory.Exists(output) && Directory.EnumerateFileSystemEntries(output).Any())
        {
            Console.Error.WriteLine("Summary output directory must be new or empty.");
            return 2;
        }
        Directory.CreateDirectory(output);
        string downloadDirectory = Path.Combine(Path.GetTempPath(), "terrain-summary-source-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(downloadDirectory);
        string archivePath = Path.Combine(downloadDirectory, "existing-inspector.zip");
        var issues = new List<object>();
        var selected = new List<object>();
        var events = new List<string>();
        int? originalInspectorExit = null;
        int completedCohorts = 0;
        int requestedCohorts = 0;
        int exit = 2;
        string? verifiedArchiveSha = null;
        bool sourceUnchanged = false;
        try
        {
            byte[] requestBytes = await File.ReadAllBytesAsync(args[1]);
            using var request = JsonDocument.Parse(requestBytes);
            if (request.RootElement.GetProperty("repository").GetString() != "Hi62384/predator-isle")
                throw new InvalidDataException("Unexpected repository.");
            ArtifactSpec spec = JsonSerializer.Deserialize<ArtifactSpec>(request.RootElement.GetProperty("artifact").GetRawText(), Json)
                ?? throw new InvalidDataException("Missing source artifact.");
            if (spec.Id != 15501338901 || spec.RunId != 46673521611 || spec.ExpectedBytes != 50485579 ||
                spec.Sha256 != "b445b3b4b00db4d6e8bc87afe756fc5ba11a8b7268e627024b93e5115382e884")
                throw new InvalidDataException("This summary mode is limited to the pinned existing inspector artifact.");
            var cohorts = request.RootElement.GetProperty("cohorts").EnumerateArray().Select(c => c.Clone()).ToArray();
            requestedCohorts = cohorts.Length;
            if (cohorts.Length != 6 || cohorts.Select(c => c.GetProperty("label").GetString()).Distinct().Count() != 6)
                throw new InvalidDataException("Exactly six distinct requested cohorts are required.");
            foreach (JsonElement cohort in cohorts)
                if (!LabelPattern.IsMatch(cohort.GetProperty("label").GetString() ?? ""))
                    throw new InvalidDataException("Invalid cohort label.");
            await File.WriteAllBytesAsync(Path.Combine(output, "request.json"), requestBytes);
            secret = Environment.GetEnvironmentVariable("GH_TOKEN") ?? "";
            if (string.IsNullOrWhiteSpace(secret)) throw new InvalidDataException("GH_TOKEN is required.");
            using var handler = new HttpClientHandler { AllowAutoRedirect = false };
            using var http = new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("predator-isle-saved-evidence-summary/1");
            using var deadline = new CancellationTokenSource(TimeSpan.FromMinutes(5));
            string metadataPath = Path.Combine(output, "source-artifact-api.json");
            await Download(http, new Uri($"https://api.github.com/repos/Hi62384/predator-isle/actions/artifacts/{spec.Id}"),
                metadataPath, 1024 * 1024, deadline.Token);
            using (var metadata = JsonDocument.Parse(await File.ReadAllBytesAsync(metadataPath, deadline.Token)))
            {
                if (Number(metadata.RootElement, "id") != spec.Id || Flag(metadata.RootElement, "expired") is true ||
                    !metadata.RootElement.TryGetProperty("workflow_run", out var run) || Number(run, "id") != spec.RunId)
                    throw new InvalidDataException("Saved inspector artifact metadata differs.");
            }
            await Download(http, new Uri($"https://api.github.com/repos/Hi62384/predator-isle/actions/artifacts/{spec.Id}/zip"),
                archivePath, MaxZipBytes, deadline.Token);
            verifiedArchiveSha = HashFile(archivePath);
            VerifyDigest(verifiedArchiveSha, spec.Sha256);
            if (new FileInfo(archivePath).Length != spec.ExpectedBytes) throw new InvalidDataException("Archive size differs.");
            AddEvent("source_archive", new
            {
                spec, actual_zip_sha256 = verifiedArchiveSha, actual_zip_bytes = new FileInfo(archivePath).Length,
                digest_verified_before_open = true, source_metadata_sha256 = HashFile(metadataPath),
                no_original_six_artifact_requests = true, no_nested_zip_reads = true, no_archived_binary_execution = true
            });

            using (var zip = ZipFile.OpenRead(archivePath))
            {
                Dictionary<string, ZipArchiveEntry> entries = SummaryIndex(zip);
                Save(Path.Combine(output, "outer-member-metadata.json"), entries.Select(e => new
                {
                    path = e.Key, declared_bytes = e.Value.Length, compressed_bytes = e.Value.CompressedLength,
                    e.Value.ExternalAttributes, content_hashed = false
                }).ToArray());
                var cache = new Dictionary<string, byte[]>(StringComparer.Ordinal);
                byte[] Read(ZipArchiveEntry entry, int limit)
                {
                    string path = SafeName(entry.FullName);
                    if (path.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) ||
                        path.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) ||
                        path.EndsWith(".pdb", StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException("Summary reader refuses nested archives and binaries.");
                    if (entry.Length > limit) throw new InvalidDataException("Selected member exceeds explicit read bound.");
                    if (cache.TryGetValue(path, out byte[]? prior)) return prior;
                    using var input = entry.Open();
                    using var memory = new MemoryStream();
                    byte[] buffer = new byte[65536];
                    int count;
                    long total = 0;
                    while ((count = input.Read(buffer, 0, buffer.Length)) != 0)
                    {
                        total = checked(total + count);
                        if (total > entry.Length || total > limit) throw new InvalidDataException("Selected member expansion differs.");
                        memory.Write(buffer, 0, count);
                    }
                    if (total != entry.Length) throw new InvalidDataException("Selected member size differs.");
                    byte[] bytes = memory.ToArray();
                    cache.Add(path, bytes);
                    string destination = Path.Combine(output, "selected", path.Replace('/', Path.DirectorySeparatorChar));
                    Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                    File.WriteAllBytes(destination, bytes);
                    selected.Add(new { path, bytes = bytes.Length, sha256 = Hash(bytes) });
                    return bytes;
                }
                ZipArchiveEntry? Unique(string suffix, bool required)
                {
                    ZipArchiveEntry[] matches = entries.Where(e => ("/" + e.Key).EndsWith("/" + suffix, StringComparison.Ordinal)).Select(e => e.Value).ToArray();
                    if (matches.Length == 1) return matches[0];
                    if (required) issues.Add(new { path_suffix = suffix, reason = "Missing or ambiguous selected member.", matches = matches.Length });
                    return null;
                }
                string TextFile(ZipArchiveEntry entry) => new UTF8Encoding(false, true).GetString(Read(entry, SummaryTextLimit));

                // Small critical files are selected first; output is buffered and
                // all summaries are checked against one explicit bound, never
                // silently dropped after an earlier cohort consumes a budget.
                foreach (JsonElement wanted in request.RootElement.GetProperty("critical_files").EnumerateArray())
                {
                    string cohort = wanted.GetProperty("cohort").GetString()!;
                    string basename = wanted.GetProperty("basename").GetString()!;
                    string prefix = "inspection/" + cohort + "/members/";
                    var matches = entries.Where(e => ("/" + e.Key).Contains("/" + prefix, StringComparison.Ordinal) &&
                        Path.GetFileName(e.Key) == basename).Select(e => e.Value).ToArray();
                    if (matches.Length != 1)
                    {
                        issues.Add(new { cohort, basename, reason = "Critical capture missing or ambiguous.", matches = matches.Length });
                        continue;
                    }
                    ZipArchiveEntry entry = matches[0];
                    if (entry.Length > SummaryTextLimit)
                    {
                        issues.Add(new { cohort, basename, reason = "Critical capture exceeds64KiB; not truncated or silently substituted.", bytes = entry.Length });
                        continue;
                    }
                    byte[] bytes = Read(entry, SummaryTextLimit);
                    long? expectedBytes = Number(wanted, "expected_bytes");
                    string? expectedHash = Text(wanted, "expected_sha256");
                    if ((expectedBytes.HasValue && bytes.LongLength != expectedBytes.Value) ||
                        (expectedHash is not null && Hash(bytes) != expectedHash))
                        issues.Add(new { cohort, basename, reason = "Critical capture differs from supplied identity.", actual_bytes = bytes.Length, actual_sha256 = Hash(bytes) });
                    AddEvent("critical_capture_complete", new { cohort, path = entry.FullName, bytes = bytes.Length,
                        sha256 = Hash(bytes), text = new UTF8Encoding(false, true).GetString(bytes) });
                }

                ZipArchiveEntry? rootEntry = Unique("inspection/summary.json", true);
                if (rootEntry is not null)
                {
                    byte[] bytes = Read(rootEntry, SummaryReportLimit);
                    using var root = JsonDocument.Parse(bytes);
                    RejectDuplicateKeys(root.RootElement);
                    long? recordedExit = Number(root.RootElement, "inspector_exit_code");
                    if (recordedExit is >= 0 and <= 2) originalInspectorExit = (int)recordedExit.Value;
                    else issues.Add(new { reason = "Original inspector exit is unavailable or outside its declared protocol." });
                    AddEvent("original_inspector_summary_selected", new { path = rootEntry.FullName, bytes = bytes.Length,
                        sha256 = Hash(bytes), complete_original_json_retained = true,
                        selected_fields = SummaryRootProjection(root.RootElement),
                        omission_scope = "Explicit synthetic negative-control findings are counted, not expanded. Actual failures and incomplete evidence remain complete." });
                }

                foreach (JsonElement cohortSpec in cohorts)
                {
                    string label = cohortSpec.GetProperty("label").GetString()!;
                    string suffix = "inspection/" + label + "/inspection.json";
                    ZipArchiveEntry? entry = Unique(suffix, true);
                    if (entry is null) continue;
                    try
                    {
                        byte[] bytes = Read(entry, SummaryReportLimit);
                        using var report = JsonDocument.Parse(bytes);
                        RejectDuplicateKeys(report.RootElement);
                        if (!report.RootElement.TryGetProperty("expected", out var expected) ||
                            Number(expected, "id") != Number(cohortSpec, "id") || Text(expected, "label") != label)
                            throw new InvalidDataException("Cohort identity differs.");
                        object projection = SummaryProjection(report.RootElement);
                        Save(Path.Combine(output, label + ".selected-summary.json"), projection);
                        AddEvent("cohort_selected_inspection_complete", new
                        {
                            label, original_inspection_path = entry.FullName, original_bytes = bytes.Length,
                            original_sha256 = Hash(bytes), selected_original_fields = projection,
                            omission_scope = "The full per-file inventory and explicitly synthetic child/guard observations are retained in the raw selected inspection.json and original full summary. Actual native receipts, all non-synthetic findings, all native guard pairs, semantic metadata and managed-binary identities are complete here."
                        });
                        var synthetic = report.RootElement.TryGetProperty("declared_synthetic_scopes", out var scopes) && scopes.ValueKind == JsonValueKind.Array ?
                            scopes.EnumerateArray().Select(v => v.GetString() ?? "").Where(v => v.Length > 0).ToArray() : Array.Empty<string>();
                        string memberPrefix = "inspection/" + label + "/members/";
                        var runtimeCandidates = entries.Where(e =>
                        {
                            int start = ("/" + e.Key).IndexOf("/" + memberPrefix, StringComparison.Ordinal);
                            if (start < 0) return false;
                            string relative = ("/" + e.Key)[(start + memberPrefix.Length + 1)..];
                            if (synthetic.Any(p => relative.StartsWith(p, StringComparison.Ordinal))) return false;
                            string name = Path.GetFileName(relative);
                            return SummaryRuntimeNames.Contains(name, StringComparer.OrdinalIgnoreCase) ||
                                name.EndsWith(".runtimeconfig.json", StringComparison.OrdinalIgnoreCase) ||
                                name.EndsWith(".runtimeconfig.dev.json", StringComparison.OrdinalIgnoreCase);
                        }).ToArray();
                        bool dotnetSeen = false, gameConfigSeen = false;
                        foreach (var runtime in runtimeCandidates)
                        {
                            string name = Path.GetFileName(runtime.Key);
                            if (name.Equals("dotnet-info.txt", StringComparison.OrdinalIgnoreCase)) dotnetSeen = true;
                            if (name.Equals("PredatorIsle.runtimeconfig.json", StringComparison.OrdinalIgnoreCase)) gameConfigSeen = true;
                            if (runtime.Value.Length > SummaryTextLimit)
                            {
                                issues.Add(new { label, path = runtime.Key, reason = "Runtime/configuration member exceeds64KiB; raw archive remains authoritative.", bytes = runtime.Value.Length });
                                continue;
                            }
                            string text = TextFile(runtime.Value);
                            AddEvent("saved_runtime_information_complete", new { label, path = runtime.Key,
                                bytes = runtime.Value.Length, sha256 = Hash(Read(runtime.Value, SummaryTextLimit)), text,
                                interpretation = "Preserved installed SDK/runtime/host information or declared configuration. This does not prove the CoreCLR patch loaded by Godot or effective GC settings." });
                        }
                        AddEvent("runtime_information_availability", new
                        {
                            label, non_synthetic_matching_members = runtimeCandidates.Length, dotnet_info_member_present = dotnetSeen,
                            game_runtimeconfig_member_present = gameConfigSeen,
                            loaded_game_coreclr_patch_proven = false, effective_game_gc_configuration_proven = false,
                            absent_member_policy = "A hash in an input guard is not the file's contents and is not substituted for missing runtime/configuration evidence."
                        });
                        if ((label == "focused-baseline-d222" || label == "focused-shape-candidate-deba") && !dotnetSeen)
                            issues.Add(new { label, reason = "Required focused-cohort dotnet-info.txt was not supplied outside synthetic controls." });
                        completedCohorts++;
                    }
                    catch (Exception error)
                    { issues.Add(new { label, reason = "Saved cohort inspection could not be completely selected.", exception_type = error.GetType().Name }); }
                }
            }
            sourceUnchanged = HashFile(archivePath) == verifiedArchiveSha;
            if (!sourceUnchanged) issues.Add(new { reason = "Pinned outer archive changed during summary reading." });
            if (completedCohorts != requestedCohorts) issues.Add(new { reason = "Not all requested cohort reports were read.", completedCohorts, requestedCohorts });
            Save(Path.Combine(output, "selected-member-inventory.json"), selected);
            Save(Path.Combine(output, "summary-events.json"), events.Select(e => JsonSerializer.Deserialize<JsonElement>(e)).ToArray());
            long consoleBytes = events.Sum(e => (long)Encoding.UTF8.GetByteCount(e) + 32);
            if (consoleBytes > SummaryConsoleByteLimit)
            {
                issues.Add(new { reason = "Complete selected output exceeds the explicit2MiB console bound. Nothing is silently dropped; selected JSON remains preserved.", console_bytes = consoleBytes });
                foreach (string e in events.Where(e => e.Contains("\"kind\":\"critical_capture_complete\"", StringComparison.Ordinal)))
                    Console.WriteLine("EVIDENCE_SUMMARY " + e);
            }
            else foreach (string e in events) Console.WriteLine("EVIDENCE_SUMMARY " + e);
            exit = issues.Count != 0 ? 2 : originalInspectorExit is null ? 2 : originalInspectorExit == 0 ? 0 : 1;
        }
        catch (Exception error)
        {
            issues.Add(new { reason = "Summary reader did not finish.", exception_type = error.GetType().FullName });
            exit = 2;
        }
        finally
        {
            Save(Path.Combine(output, "summary-reader-receipt.json"), new
            {
                reader_exit_code = exit, original_inspector_exit_code = originalInspectorExit,
                source_artifact_id = 15501338901L, verified_archive_sha256 = verifiedArchiveSha,
                source_archive_unchanged = sourceUnchanged, completed_cohorts = completedCohorts, requested_cohorts = requestedCohorts,
                selected_member_count = selected.Count, issues,
                original_failures_reclassified = false, godot_or_archived_binaries_executed = false,
                original_six_artifact_downloads = 0,
                scope = "Summary-only read of one existing digest-pinned inspector artifact. No new acceptance or loaded-runtime/GC proof is inferred."
            });
            Console.WriteLine("EVIDENCE_SUMMARY_FINAL " + JsonSerializer.Serialize(new
            {
                reader_exit_code = exit, original_inspector_exit_code = originalInspectorExit,
                completed_cohorts = completedCohorts, requested_cohorts = requestedCohorts, issues
            }, Compact));
            try { Directory.Delete(downloadDirectory, true); }
            catch (Exception error) { Console.WriteLine("EVIDENCE_SUMMARY_DOWNLOAD_CLEANUP " + error.GetType().Name); }
        }
        return exit;

        void AddEvent(string kind, object value)
        {
            string text = JsonSerializer.Serialize(new { kind, value }, Compact);
            if (secret.Length != 0) text = text.Replace(secret, "[REDACTED_TOKEN]", StringComparison.Ordinal);
            text = TokenPattern.Replace(text, "[REDACTED_TOKEN]");
            text = SignedUrl.Replace(text, "[REDACTED_URL_QUERY]");
            events.Add(text);
        }
    }

    private static Dictionary<string, ZipArchiveEntry> SummaryIndex(ZipArchive archive)
    {
        if (archive.Entries.Count > MaxEntries) throw new InvalidDataException("Outer archive member limit exceeded.");
        var result = new Dictionary<string, ZipArchiveEntry>(StringComparer.Ordinal);
        var names = new HashSet<string>(StringComparer.Ordinal);
        long expanded = 0;
        foreach (ZipArchiveEntry entry in archive.Entries)
        {
            string path = SafeName(entry.FullName);
            if (!names.Add(path)) throw new InvalidDataException("Duplicate outer archive member.");
            int unixType = (entry.ExternalAttributes >> 16) & 0xf000;
            if (unixType is not (0 or 0x8000 or 0x4000)) throw new InvalidDataException("Non-regular outer member.");
            if (entry.FullName.EndsWith('/')) continue;
            if (entry.Length < 0 || entry.Length > MaxMemberBytes) throw new InvalidDataException("Outer member size bound exceeded.");
            expanded = checked(expanded + entry.Length);
            if (expanded > MaxExpandedBytes) throw new InvalidDataException("Outer archive expansion bound exceeded.");
            result.Add(path, entry);
        }
        return result;
    }

    private static Dictionary<string, object?> SummaryRootProjection(JsonElement root) =>
        root.EnumerateObject().ToDictionary(p => p.Name,
            p => p.Name == "archives" ? (object?)p.Value.EnumerateArray().Select(SummaryProjection).ToArray() : p.Value.Clone());

    private static Dictionary<string, object?> SummaryProjection(JsonElement root)
    {
        var selected = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (JsonProperty property in root.EnumerateObject())
        {
            if (property.Name == "inventory")
            {
                selected["inventory_member_count"] = property.Value.GetArrayLength();
                selected["inventory_raw_json_sha256"] = Hash(Encoding.UTF8.GetBytes(property.Value.GetRawText()));
            }
            else if (property.Name is "receipts" or "guards")
            {
                selected[property.Name] = property.Value.EnumerateArray().Where(v => Flag(v, "synthetic_control_evidence") is not true).Select(v => v.Clone()).ToArray();
                selected[property.Name + "_synthetic_observation_count"] = property.Value.EnumerateArray().Count(v => Flag(v, "synthetic_control_evidence") is true);
            }
            else if (property.Name == "findings")
            {
                selected["findings"] = property.Value.EnumerateArray().Where(v => !(Text(v, "severity") ?? "").StartsWith("synthetic_", StringComparison.Ordinal)).Select(v => v.Clone()).ToArray();
                selected["synthetic_finding_counts"] = property.Value.EnumerateArray().Where(v => (Text(v, "severity") ?? "").StartsWith("synthetic_", StringComparison.Ordinal))
                    .GroupBy(v => Text(v, "severity")!).ToDictionary(g => g.Key, g => g.Count());
            }
            else selected[property.Name] = property.Value.Clone();
        }
        return selected;
    }

    private static int SummarySelfTest()
    {
        int checks = 0;
        void Require(bool condition, string why) { checks++; if (!condition) throw new InvalidOperationException(why); }
        try
        {
            using var source = JsonDocument.Parse("""
            {"inventory":[{"path":"one"}],"receipts":[
              {"synthetic_control_evidence":false,"recorded_native_exit_code":134,"record":{"passed":false}},
              {"synthetic_control_evidence":false,"recorded_native_exit_code":1,"record":{"passed":false}},
              {"synthetic_control_evidence":true,"recorded_native_exit_code":9}],
             "guards":[{"synthetic_control_evidence":false,"comparison":{"equal":false}},{"synthetic_control_evidence":true,"comparison":{"equal":false}}],
             "findings":[{"severity":"failure","reason":"actual native134"},{"severity":"incomplete","reason":"missing runtime config"},{"severity":"synthetic_failed_observation","reason":"expected control9"}],
             "semantics":[{"mode":"shape","passed":false}],"managed_binaries":[]}
            """);
            using var projected = JsonDocument.Parse(JsonSerializer.Serialize(SummaryProjection(source.RootElement), Compact));
            var p = projected.RootElement;
            Require(p.GetProperty("receipts").GetArrayLength() == 2, "Actual native observations were omitted.");
            Require(Number(p.GetProperty("receipts")[0], "recorded_native_exit_code") == 134, "Native134 changed.");
            Require(Number(p.GetProperty("receipts")[1], "recorded_native_exit_code") == 1, "Baseline native1 changed.");
            Require(p.GetProperty("guards").GetArrayLength() == 1 && Flag(p.GetProperty("guards")[0].GetProperty("comparison"), "equal") is false, "Changed native guard disappeared.");
            Require(p.GetProperty("findings").GetArrayLength() == 2, "Actual failure/incompleteness omitted.");
            Require(p.GetProperty("semantics").GetArrayLength() == 1 && Flag(p.GetProperty("semantics")[0], "passed") is false, "Failed semantics changed.");
            Require(Number(p, "inventory_member_count") == 1 && HashPattern.IsMatch(Text(p, "inventory_raw_json_sha256") ?? ""), "Inventory identity missing.");
            Require(Number(p, "receipts_synthetic_observation_count") == 1, "Synthetic omission not explicit.");
            using var rootSummary = JsonDocument.Parse("{\"inspector_exit_code\":1,\"archives\":[{\"findings\":[{\"severity\":\"failure\"},{\"severity\":\"synthetic_failed_observation\"}]}]}");
            using var rootProjection = JsonDocument.Parse(JsonSerializer.Serialize(SummaryRootProjection(rootSummary.RootElement), Compact));
            Require(Number(rootProjection.RootElement, "inspector_exit_code") == 1 &&
                rootProjection.RootElement.GetProperty("archives")[0].GetProperty("findings").GetArrayLength() == 1,
                "Root outcome changed or synthetic negative rows were expanded.");
            Console.WriteLine($"EVIDENCE_SUMMARY_SELF_TEST passed={checks}; no network, Godot or archived binary execution.");
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine($"EVIDENCE_SUMMARY_SELF_TEST failed after{checks}: {error.GetType().Name}");
            return 1;
        }
    }
}
