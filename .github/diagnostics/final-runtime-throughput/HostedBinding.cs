using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using static Program;

// Binds the recovered offline validator to two exact, already built checkouts.
// No game process is started here. Git/dotnet metadata children are bounded;
// the unchanged strict runner remains the only owner of native captures.
internal static class HostedBinding
{
    internal const string Contract = "final-runtime-dcc1-61cd-v1";
    internal const string Baseline = "dcc1a766bb1b5d8a1c4ea173142cb38d3421c132";
    internal const string Candidate = "61cd5d89357835ddd0596136a2144a80fb0c4f85";
    internal const string BaselineTree = "6d8bc3c8b2ee32ee50c7bff14a03082234510ec1";
    internal const string CandidateTree = "7dcab0a42e7aa482ee5219b154cb2ec086d119c0";
    internal const string EngineHash = "2c21d9b8dbaf3427201da3ef82e70affaa9267ef670ee39c99ce7105a415d9f1";
    internal const string OriginalScope = "Six fresh processes, original e6 local counterpart, unchanged 420m fixture. Native/guard validation precedes all aggregation. Numerical allowances are the existing CI rules; passing them is not acceptance of every performance metric. No loaded MVID is claimed. No pooling with previous cohorts.";
    internal static readonly Dictionary<string, string> RequiredShared = new(StringComparer.Ordinal)
    {
        ["NuGet.Config"] = "1fbdbefedd43806b33be9bcda416a60f5d1df3587c5e8a76ee7a551c17b8fc6b",
        ["PredatorIsle.csproj"] = "c9eaddc7eb38bb4e4c309a351a332081901d8efcca47af83377d80302907eead",
        ["config/biomes/alien_infected_settings.tres"] = "2e2056f4657d0a8cea3fb8b8579c7afae075c3aa16150a7dc13f8bf5ef1fec90",
        ["config/biomes/badlands_settings.tres"] = "fa06f79700ec20f41e47485c80e06166f027cf133b381252ac6ef7d7c870a1cd",
        ["config/biomes/beach_settings.tres"] = "0e5672896dc859c17d2ae48270bc4d00bfc710e86fd2013f8fdc954b4f862e8b",
        ["config/biomes/crystal_wastes_settings.tres"] = "2e2056f4657d0a8cea3fb8b8579c7afae075c3aa16150a7dc13f8bf5ef1fec90",
        ["config/biomes/desert_settings.tres"] = "c4d72234d97cbed71c45f6ecd9f0dc5880dd8d6e5f6ab1eb437ca8f1a7746fd8",
        ["config/biomes/forest_settings.tres"] = "7a7c7d4d06821db4e7f728de5e06927134523a8dd2ca0541be6772e1854ce120",
        ["config/biomes/insect_colony_settings.tres"] = "2e2056f4657d0a8cea3fb8b8579c7afae075c3aa16150a7dc13f8bf5ef1fec90",
        ["config/biomes/jungle_settings.tres"] = "82cba24a81c42ff27606d460183b5e5b6f4398d2de205e5e9782cd39f2b2b8e4",
        ["config/biomes/mountain_settings.tres"] = "b46ba48253560bdc641e89c51dfd0cc80b835bbf094145625dceb432ae72b405",
        ["config/biomes/quarry_settings.tres"] = "2e2056f4657d0a8cea3fb8b8579c7afae075c3aa16150a7dc13f8bf5ef1fec90",
        ["config/biomes/radiation_wasteland_settings.tres"] = "2e2056f4657d0a8cea3fb8b8579c7afae075c3aa16150a7dc13f8bf5ef1fec90",
        ["config/biomes/rocky_coast_settings.tres"] = "36113c701d66c92bbf22b80a1ac951a94d5c9c84cbb90f99eef3fbdb567c591d",
        ["config/biomes/savanna_settings.tres"] = "63f8dafe42cabdde338564863ea7d8379d3965cac7658441acaa361f96230d04",
        ["config/biomes/snow_settings.tres"] = "cb38b5a02ba4affd74550fc266deaf0da60b0648363eab21fe7f3eb0a683caf3",
        ["config/biomes/spore_forest_settings.tres"] = "2e2056f4657d0a8cea3fb8b8579c7afae075c3aa16150a7dc13f8bf5ef1fec90",
        ["config/biomes/swamp_settings.tres"] = "c03e21e70d6cf3eeb07b55dfa049427a65d46019cd00b6a568cbda6412f7a382",
        ["config/biomes/tropical_settings.tres"] = "3c2c0622edc87334fc66c9cf6f7d80d51fa2e3e4d443fb1187c3c879f8b2f641",
        ["config/biomes/volcanic_settings.tres"] = "2e2056f4657d0a8cea3fb8b8579c7afae075c3aa16150a7dc13f8bf5ef1fec90",
        ["config/biomes/wise_mountains_settings.tres"] = "1fb9ee7c85738d508951808619bc28c22c623ec6f64ad0f38240af9462531655",
        ["config/caves/biomes/crystal_cave_definition.tres"] = "7cc307275c9623cfcf9d74c670045b9ad3a408d854d1dd81409415b73c7066d7",
        ["config/caves/biomes/default_cave_definition.tres"] = "a47a9e569d1ea72d14e0d37e0aa2ddbf17628d9d1893d25fc6a7c8f3f8f6a308",
        ["config/caves/biomes/frozen_cave_definition.tres"] = "30481f67fed8f0a975033fc50c6eb7b107c5a3b70b09a812134f3d53de64594a",
        ["config/caves/biomes/magma_cave_definition.tres"] = "47ea96a71ff2d9142274670f2cd760e96e4a673f0598fa8074ed1c3b389a6fdd",
        ["config/caves/cave_biome_regions.tres"] = "ed4f7f828d1a966e8e68b5e669b50c48dc8f5ed69aa91c45c3d43bd8e5239af0",
        ["config/caves/cave_settings.tres"] = "9f3b687b20fab4365d95543c29c3efc210b30dbd75cd4d136e9dfabb1f15962e",
        ["config/rendering/cliff_normals.tres"] = "9e4ade365457fdd4962e526b1ff2cde9ceffd622ea5ba20b3fa63444148e516b",
        ["config/rendering/ground_materials.tres"] = "ecb7d1c4886b14d4b00884aa3c7754fd6204e3fb3c41d37a1469e69ecbde793a",
        ["config/world/terrain_rings.tres"] = "3b4071b58a3d1359078ada5e5a57b126e6162669d4f59471fca383b0522e2764",
        ["config/world/terrain_settings.tres"] = "59cf521f57ec644d0ad84d8f64eaa9adfe9ebab75661bca8c4805cc9f9260d76",
        ["global.json"] = "8cc8d308b97305bc79652f4af28c9e82706638cadbb74adbf7e67cd38ce1df61",
        ["project.godot"] = "5ccc4529306969ede00bc4015df83b9285890794863f97152496c02c1683b406",
        ["scenes/main.tscn"] = "c61e96d758eed5e2d6baa51a0e7224aff0d71453bca802fa261bc702efeb5975",
        ["tools/csharp/TerrainThroughputCheck.cs"] = "17328028636535855599711b86c149f80af6aac4c2cdc367faac493e11d17b6d",
        ["tools/csharp/terrain_throughput_check.tscn"] = "6f27811bb35137a300202e11ba29e45421afd63d1771d8a3d6d53f791b9e66bd",
    };
    internal static readonly string[] RuntimePaths = {
        "scripts/csharp/terrain/TerrainIslands.cs",
        "scripts/csharp/terrain/ChunkTerrainStartup.cs",
        "scripts/csharp/terrain/ChunkTerrainMaterials.cs",
        "scripts/csharp/terrain/TerrainRingTransitions.cs",
    };
    internal static readonly Dictionary<string, string> SharedFixtures = new(StringComparer.Ordinal)
    {
        ["tools/csharp-runner/Program.cs"] = "c2dadab56c2262198e016affa0fc4b68b2ba1a84",
        ["tools/csharp-runner/NativeCheckGuards.cs"] = "593140ee889f9a9b4e8e3db2225707f3e86db4a4",
        ["tools/csharp-runner/NativeCheckGuardChecks.cs"] = "5afe75cb10db0cfb0357e286be25b3a104031193",
        ["tools/csharp/TerrainMaterialShapeChecks.cs"] = "7f3f0104ffaa2d5d9ec6aacb2d28d9909623390e",
        ["tools/csharp/TerrainStopSettlementOracle.cs"] = "a22dccb5a2cc2be579875542360916ab87fea72a",
        ["tools/csharp/TerrainStopSettlementCheck.cs"] = "28f90e87434a7079a86b59168c6b77d59492a9f7",
        ["tools/csharp/CaveEndpointSettlementOracle.cs"] = "a640d3d8f1482360f661963d0f947aaf9e0c89bc",
        ["tools/csharp/CaveEndpointSettlementCheck.cs"] = "3685cbe6a3fe83b71e704fce6a775cc89099db06",
        ["tools/csharp/TerrainIslandsD222Reference.cs"] = "05c5d02c1f754789013ebbaded40e0983be484fc",
        ["tools/csharp/TerrainIslandInvariantReferenceChecks.cs"] = "96838dafa27540095c82142f027b62f134232f09",
        ["tools/csharp/TerrainIslandInvariantChecks.cs"] = "5dc3bbfa074f330e2779e6b90cd40f08007cfff2",
        ["tools/csharp/MigrationChecks.cs"] = "18d6b0b46ca80d517d4bc547ee80b7a2a08b5055",
    };
    internal static readonly Dictionary<string, string> ProtectedOwnership = new(StringComparer.Ordinal)
    {
        ["scripts/csharp/terrain/TerrainResourceScope.cs"] = "b84b7c2805f31928df8fc94bb04ac05712434fee",
        ["scripts/csharp/terrain/TerrainSavedConfigurationOwner.cs"] = "bfd0c3c0a0cb8d5630b89ca960464ecec5be6250",
        ["tools/csharp/TerrainSavedConfigurationOwnerChecks.cs"] = "e2ee4f6df2bb28a66cdf5eaaf4f4934e7af6cb91",
    };
    internal static readonly Dictionary<string, (string? Before, string? After)> Delta = new(StringComparer.Ordinal)
    {
        [".github/workflows/terrain-frame-pacing.yml"] = ("100e3eb19f2f854aefd3b94f24d1458aa5461cf4", "1e49d69be400652068608cac433a38438f6dddef"),
        [".github/workflows/terrain-native-validation.yml"] = ("9e34ef3676acd78034be335a0e99878eef54f4fb", "3fbbeb877294efed638660b215aa7b2061605e1d"),
        [".github/workflows/terrain-vulkan-validation.yml"] = ("b20e9365a83f1b317ea270ad9db8123b8f208db3", "a6c26d8e29fc43365a221e490f265ed43da1c659"),
        ["docs/terrain-repair/recovery/primary-integration/README.md"] = (null, "26902296f6b9270d20f6051df83fafb279d3c1c8"),
        ["docs/terrain-repair/recovery/primary-integration/source-manifest.json"] = (null, "73fb87ce6a7dffe85b2eb685ccbefc0413e04b18"),
        ["scripts/csharp/terrain/ChunkTerrainMaterials.cs"] = ("cb00c2b2442b0e9b2ad6bfa4e8a089179f58e2bd", "8f78d4ad108ba206b472b4acc65ce2b2354dddaf"),
        ["scripts/csharp/terrain/ChunkTerrainStartup.cs"] = ("305eab0fae4c4683fa5bc2c11572217be51a66a0", "7af4bed9d87cf0cca2bd3d078b6ce08ede1960b7"),
        ["scripts/csharp/terrain/TerrainIslands.cs"] = ("f9a8a239638450c2cb0d91f31c95360390597200", "7a6096c2e45b6cd7f85f73c7442163fd20721c4e"),
        ["scripts/csharp/terrain/TerrainRingTransitions.cs"] = ("d1c4eb9d97e3c160f6024767c27ab8184f9f5c11", "60d8b69c696dcfe6625fe6fd087e19668aef578f"),
        ["tools/csharp-runner/NativeCheckGuardChecks.cs"] = (null, "5afe75cb10db0cfb0357e286be25b3a104031193"),
        ["tools/csharp-runner/NativeCheckGuards.cs"] = (null, "593140ee889f9a9b4e8e3db2225707f3e86db4a4"),
        ["tools/csharp-runner/Program.cs"] = ("55309f118bc20591771b7cad311d189e181ae448", "c2dadab56c2262198e016affa0fc4b68b2ba1a84"),
        ["tools/csharp/CaveEndpointSettlementCheck.cs"] = (null, "3685cbe6a3fe83b71e704fce6a775cc89099db06"),
        ["tools/csharp/CaveEndpointSettlementOracle.cs"] = (null, "a640d3d8f1482360f661963d0f947aaf9e0c89bc"),
        ["tools/csharp/MigrationChecks.cs"] = ("69f76f95ab19dbcefc274e8c90c5dd98176e42fc", "18d6b0b46ca80d517d4bc547ee80b7a2a08b5055"),
        ["tools/csharp/TerrainIslandInvariantChecks.cs"] = (null, "5dc3bbfa074f330e2779e6b90cd40f08007cfff2"),
        ["tools/csharp/TerrainIslandInvariantReferenceChecks.cs"] = (null, "96838dafa27540095c82142f027b62f134232f09"),
        ["tools/csharp/TerrainIslandsD222Reference.cs"] = (null, "05c5d02c1f754789013ebbaded40e0983be484fc"),
        ["tools/csharp/TerrainMaterialShapeChecks.cs"] = ("8eedff885c863a64f65c89954f717203d3c233e1", "7f3f0104ffaa2d5d9ec6aacb2d28d9909623390e"),
        ["tools/csharp/TerrainStopSettlementCheck.cs"] = (null, "28f90e87434a7079a86b59168c6b77d59492a9f7"),
        ["tools/csharp/TerrainStopSettlementOracle.cs"] = (null, "a22dccb5a2cc2be579875542360916ab87fea72a"),
    };
    internal static readonly string[] ProfilingEnvironment = {
        "DOTNET_EnableEventPipe", "DOTNET_EventPipeConfig", "DOTNET_DiagnosticPorts", "DOTNET_EventPipeOutputPath",
        "COMPlus_EnableEventPipe", "COMPlus_EventPipeConfig", "COMPlus_DiagnosticPorts", "CORECLR_ENABLE_PROFILING", "COR_ENABLE_PROFILING",
        "DOTNET_DbgEnableMiniDump", "COMPlus_DbgEnableMiniDump", "DOTNET_DbgMiniDumpType", "COMPlus_DbgMiniDumpType",
        "DOTNET_DbgMiniDumpName", "COMPlus_DbgMiniDumpName", "DOTNET_EnableCrashReport", "COMPlus_EnableCrashReport"
    };

    internal static bool IsHosted(JsonObject plan)
    {
        if (!plan.ContainsKey("comparison_contract")) return false;
        Require(Text(plan, "comparison_contract") == Contract, "Unknown explicit comparison contract.");
        var revisions = Obj(plan, "revisions");
        Require(Text(Obj(revisions, "main"), "source_revision") == Baseline &&
            Text(Obj(revisions, "candidate"), "source_revision") == Candidate, "Hosted comparison source refs changed.");
        Require(Text(Obj(revisions, "main"), "source_tree") == BaselineTree &&
            Text(Obj(revisions, "candidate"), "source_tree") == CandidateTree, "Hosted comparison source trees changed.");
        foreach (var required in RequiredShared)
            Require(Text(Obj(plan, "shared_inputs_sha256"), required.Key) == required.Value, "Hosted fixed fixture/configuration identity changed: " + required.Key);
        var fixtures = Obj(plan, "shared_fixture_git_blobs");
        Require(fixtures.Count == SharedFixtures.Count, "Shared fixture overlay count changed.");
        foreach (var fixture in SharedFixtures)
            Require(Text(fixtures, fixture.Key) == fixture.Value, "Shared fixture identity changed: " + fixture.Key);
        return true;
    }

    internal static void ValidateOwners(JsonObject plan, string revision, JsonObject row)
    {
        // Preserve the old e6==300 rule by default. dcc1 is the repaired
        // runtime, so its actual cave-admission-driven count must not be
        // normalized to e6. Both repaired roles retain the previous candidate
        // coverage constraints and the unchanged zero-hole/420m parser gates.
        bool hosted = IsHosted(plan);
        Require(Number(row, "render_width_metres") == 60000 && Number(row, "initial_requested_tiles") >= 300 &&
            Number(row, "initial_active_tiles") == Number(row, "initial_requested_tiles") &&
            (hosted || revision != "main" || Number(row, "initial_requested_tiles") == 300),
            "Owner/width coverage differs from the preserved workload.");
    }

    internal static string Scope(JsonObject plan) => !IsHosted(plan) ? OriginalScope :
        "Six fresh processes on one hosted runner: exact dcc1 baseline versus combined 61cd, with the same twelve pinned regression/runner files and verified configuration ownership in both checkouts. The only effective production-source differences are TerrainIslands, ChunkTerrainStartup, ChunkTerrainMaterials and TerrainRingTransitions. Internal main key means pinned dcc1 plus the declared test overlays; its tree equals merged primary d9a5a5f4. Unchanged 420m fixture, native/guard validation before aggregation, all six original allowances. No regression fixture or extra warmup executes during measurement. Owner counts remain unnormalized. Three samples are descriptive; allowance passage is not simultaneous generation/frame/CPU/memory acceptance. No single-change attribution, loaded MVID or endpoint-settlement proof, and no pooling with rejected or earlier cohorts.";

    internal static void ValidateEnvironment(JsonObject plan)
    {
        if (!IsHosted(plan)) return;
        foreach (string variable in ProfilingEnvironment)
            Require(string.IsNullOrEmpty(Environment.GetEnvironmentVariable(variable)), "Profiling/crash-capture environment is outside this cohort: " + variable);
        Require(Text(plan, "validator_sha256") == ThroughputCapture.Digest(typeof(Program).Assembly.Location) &&
            Path.GetFullPath(Text(plan, "validator_path")) == Path.GetFullPath(typeof(Program).Assembly.Location), "Hosted validator PE/path changed.");
        Require(ThroughputCapture.Digest(Text(plan, "dotnet_path")) == Text(plan, "dotnet_sha256"), "Matched dotnet host changed.");
        Require(Number(plan, "outer_transport_deadline_seconds") == 240, "Outer transport bound changed.");
        var commands = Array(Obj(plan, "protocol"), "commands"); var order = Array(plan, "run_order");
        Require(commands.Count == order.Count, "Command count differs from the frozen order.");
        for (int i = 0; i < order.Count; i++)
        {
            string label = Text(order[i]!.AsObject(), "label"); var command = commands[i]!.AsObject();
            Require(Text(command, "label") == label && Strings(command, "argv").SequenceEqual(ControllerCommand(plan, label)),
                "Capture command/order differs from the unchanged strict invocation.");
        }
        foreach (string revision in new[] { "main", "candidate" })
        {
            var spec = Obj(Obj(plan, "revisions"), revision);
            Require(Metadata("git", Text(spec, "project"), "rev-parse", "HEAD").Trim() == Text(spec, "source_revision"),
                "Current checkout revision changed: " + revision);
            VerifyWorkingTree(Text(spec, "project"), revision == "main");
        }
    }

    internal static int Run(string[] args)
    {
        string? binding = null;
        try
        {
            var options = new Dictionary<string, string>(StringComparer.Ordinal);
            for (int i = 0; i < args.Length; i += 2)
            {
                Require(i + 1 < args.Length && args[i] is "--workspace" or "--evidence" or "--dotnet" or "--engine", "Use bind-hosted --workspace PATH --evidence PATH --dotnet PATH --engine PATH.");
                Require(options.TryAdd(args[i], Path.GetFullPath(args[i + 1])), "Duplicate binding argument.");
            }
            Require(options.Count == 4, "Four binding arguments are required.");
            string workspace = options["--workspace"], evidence = options["--evidence"], dotnet = options["--dotnet"], engine = options["--engine"];
            string baseline = Path.Combine(workspace, "baseline"), candidate = Path.Combine(workspace, "candidate");
            binding = Path.Combine(evidence, "binding");
            string output = Path.Combine(evidence, "captures");
            Require(!Directory.Exists(binding) && !File.Exists(binding) && !Directory.Exists(output) && !File.Exists(output), "Binding and capture destinations must be fresh.");
            Directory.CreateDirectory(binding);
            Require(File.Exists(dotnet) && File.Exists(engine), "Pinned dotnet/Godot executable is missing.");
            Require(ThroughputCapture.Digest(engine) == EngineHash, "Godot executable differs from the reviewed engine.");
            Require(Metadata(dotnet, baseline, "--version").Trim() == "8.0.428", "The matched build/runtime SDK must be 8.0.428.");
            var environment = new JsonObject();
            foreach (string variable in new[] { "DOTNET_ROOT", "DOTNET_ROLL_FORWARD", "PREDATOR_ISLE_TEST_DUMMY_AUDIO", "LP_NUM_THREADS", "GODOT_BIN" })
            {
                string value = Environment.GetEnvironmentVariable(variable) ?? "";
                Require(value.Length > 0, "Missing required environment: " + variable);
                environment[variable] = value;
            }
            Require(Text(environment, "DOTNET_ROLL_FORWARD") == "LatestMinor" &&
                Text(environment, "PREDATOR_ISLE_TEST_DUMMY_AUDIO") == "1" && Text(environment, "LP_NUM_THREADS") == "2" &&
                Path.GetFullPath(Text(environment, "GODOT_BIN")) == engine, "The preserved process environment changed.");
            foreach (string variable in ProfilingEnvironment)
                Require(string.IsNullOrEmpty(Environment.GetEnvironmentVariable(variable)), "Profiling/crash capture is not part of this comparison: " + variable);

            var baselineFiles = GitTree(baseline, Baseline, BaselineTree);
            var candidateFiles = GitTree(candidate, Candidate, CandidateTree);
            ValidateDelta(baselineFiles, candidateFiles);
            var effectiveBaseline = EffectiveFiles(baselineFiles);
            var effectiveCandidate = EffectiveFiles(candidateFiles);
            ValidateEffectiveDifference(effectiveBaseline, effectiveCandidate);
            ThroughputCapture.SaveNew(Path.Combine(binding, "shared-fixture-overlays.json"), SharedFixtures);
            ThroughputCapture.SaveNew(Path.Combine(binding, "effective-runtime-delta.json"), new {
                changes = RuntimePaths.Select(path => new { path, before = effectiveBaseline[path], after = effectiveCandidate[path] }).ToArray(),
                common_ownership = ProtectedOwnership,
                scope = "All non-administrative effective tracked files are identical except the four pinned production changes after the twelve exact shared regression/runner overlays. Generated UID sidecars and compiled outputs remain frozen per role in the full input snapshots."
            });
            ThroughputCapture.SaveNew(Path.Combine(binding, "tracked-source-delta.json"), Delta.Select(p => new { path = p.Key, before = p.Value.Before, after = p.Value.After }).ToArray());
            string controller = Path.Combine(baseline, "tools/csharp-runner/bin/Debug/net8.0/PredatorIsle.Checks.dll");
            Require(File.Exists(controller), "The shared corrected fixture runner must be built first.");
            DateTime controllerBuilt = File.GetLastWriteTimeUtc(controller);
            foreach (string path in effectiveBaseline.Keys.Where(p => p.StartsWith("tools/csharp-runner/", StringComparison.Ordinal) && (p.EndsWith(".cs", StringComparison.Ordinal) || p.EndsWith(".csproj", StringComparison.Ordinal))))
                Require(File.GetLastWriteTimeUtc(Path.Combine(baseline, path)) <= controllerBuilt, "Controller PE is older than its source: " + path);

            var revisions = new JsonObject();
            var snapshots = new Dictionary<string, ThroughputCapture.Snapshot>(StringComparer.Ordinal);
            foreach (var item in new[] { (Role: "main", Project: baseline, Ref: Baseline, Tree: BaselineTree, Files: effectiveBaseline),
                                        (Role: "candidate", Project: candidate, Ref: Candidate, Tree: CandidateTree, Files: effectiveCandidate) })
            {
                ThroughputCapture.Snapshot snapshot = ThroughputCapture.CaptureInputs(new(item.Project, "binding", output, engine));
                Require(snapshot.Errors.Count == 0 && !snapshot.OverridePresent, string.Join("; ", snapshot.Errors));
                ValidateInventory(item.Project, snapshot, item.Files);
                snapshots.Add(item.Role, snapshot);
                string inputPath = Path.Combine(binding, "expected-" + item.Role + "-inputs.json");
                ThroughputCapture.SaveNew(inputPath, snapshot);
                revisions[item.Role] = new JsonObject {
                    ["project"] = item.Project, ["source_revision"] = item.Ref, ["source_tree"] = item.Tree,
                    ["assembly_sha256"] = snapshot.Files[ThroughputCapture.AssemblyPath], ["expected_inputs_path"] = inputPath,
                    ["expected_inputs_sha256"] = ThroughputCapture.Digest(inputPath), ["guarded_file_count"] = snapshot.Files.Count,
                    ["compiled_source_count"] = snapshot.CompiledSourceCount,
                    ["identity_scope"] = "Exact recorded Git HEAD/tree with twelve pinned regression/runner files identical in both roles; baseline declares those working overlays, candidate contains them in its pinned commit. The three verified ownership files remain exact and common. Generated UID sidecars and Debug outputs are frozen separately per role in this full expected map. Snapshot controller_sha256 is this offline utility; the separately pinned shared capture controller is authoritative."
                };
            }
            var shared = new JsonObject();
            foreach (var required in RequiredShared)
            {
                Require(snapshots["main"].Files.GetValueOrDefault(required.Key) == required.Value &&
                    snapshots["candidate"].Files.GetValueOrDefault(required.Key) == required.Value,
                    "The fixed shared input differs: " + required.Key);
                shared[required.Key] = required.Value;
            }

            string[] roles = { "main", "candidate", "candidate", "main", "main", "candidate" };
            string[] labels = { "baseline-final-1", "candidate-final-1", "candidate-final-2", "baseline-final-2", "baseline-final-3", "candidate-final-3" };
            var order = new JsonArray(labels.Select((label, i) => (JsonNode)new JsonObject { ["label"] = label, ["revision"] = roles[i] }).ToArray());
            string stamp = DateTimeOffset.UtcNow.ToString("O");
            var plan = new JsonObject {
                ["schema_version"] = 1, ["created_utc"] = stamp, ["not_before_utc"] = stamp, ["comparison_contract"] = Contract,
                ["output_directory"] = output, ["launcher_directory"] = Path.Combine(output, "launcher"),
                ["transport_working_directory"] = baseline, ["dotnet_path"] = dotnet, ["dotnet_sha256"] = ThroughputCapture.Digest(dotnet), ["engine_path"] = engine,
                ["engine_sha256"] = EngineHash, ["controller_path"] = controller, ["controller_sha256"] = ThroughputCapture.Digest(controller),
                ["validator_path"] = Path.GetFullPath(typeof(Program).Assembly.Location),
                ["validator_sha256"] = ThroughputCapture.Digest(typeof(Program).Assembly.Location),
                ["renderer"] = "mobile", ["native_deadline_seconds"] = 180, ["memory_limit_bytes"] = 2147483648L,
                ["outer_transport_deadline_seconds"] = 240, ["required_environment"] = environment, ["run_order"] = order,
                ["revisions"] = revisions, ["shared_inputs_sha256"] = shared, ["shared_fixture_git_blobs"] = JsonSerializer.SerializeToNode(SharedFixtures),
                ["source_delta_sha256"] = ThroughputCapture.Digest(Path.Combine(binding, "tracked-source-delta.json")),
                ["protocol"] = new JsonObject {
                    ["workers"] = 4, ["saved_render_distance_metres"] = 23328, ["base_patch_metres"] = 32,
                    ["nearby_vertex_metres"] = 1, ["profile"] = 1, ["shader_detail_quality"] = 0, ["generation_backend"] = 0,
                    ["gpu_render_grids"] = false, ["upload_budget_ms"] = 1.5, ["cache_mebibytes"] = 128,
                    ["world_seed"] = 73921, ["flight_distance_metres"] = 420, ["flight_speed_metres_per_second"] = 35,
                    ["expected_render_width_metres"] = 60000, ["owner_contract"] = "Both repaired roles retain >=300 initial owners and active==requested; record all counts without normalization.",
                    ["cache_policy"] = "Fresh processes with the same committed/imported/baked resources; no cache flush, regeneration, extra warmup or retry.",
                    ["commands"] = new JsonArray()
                },
                ["numerical_allowances"] = new JsonArray(Gates.Select(g => (JsonNode)new JsonObject { ["metric"] = g.Metric, ["ratio"] = g.Ratio, ["margin_ms"] = g.Margin }).ToArray()),
                ["limits"] = new JsonArray(
                    "Exactly three captures per role; no old samples, retries or pooled frame percentiles.",
                    "The unchanged420m movement gate checks visible logical ground with zero holes; initial nearby readiness checks native collision shape presence. It is not a new physical-ray fixture.",
                    "The unchanged terminal revision oracle is not independent endpoint-settlement proof. Separately passed strong-stop evidence remains distinct.",
                    "The unchanged fixture does not attribute costs to individual changes; combined results cannot identify the contribution of one of the four runtime files.",
                    "Native private memory and fixture working set are different 500ms sampled values, not instantaneous maxima.",
                    "Endpoint file/PE hashes do not establish loaded MVID or exclude transient mutations.",
                    "All six allowance rules remain unchanged; passing them alone does not establish simultaneous generation/frame/CPU/memory improvement.")
            };
            var commands = Array(Obj(plan, "protocol"), "commands");
            foreach (string label in labels) commands.Add(new JsonObject { ["label"] = label, ["argv"] = JsonSerializer.SerializeToNode(ControllerCommand(plan, label)) });
            string planPath = Path.Combine(binding, "plan.json");
            ThroughputCapture.SaveNew(planPath, plan);
            JsonObject loaded = LoadPlan(planPath);
            JsonObject preflight = Preflight(loaded);
            preflight["plan_sha256"] = ThroughputCapture.Digest(planPath);
            preflight["scope"] = "Binding/preflight only; zero game processes launched.";
            ThroughputCapture.SaveNew(Path.Combine(binding, "preflight.json"), preflight);
            ThroughputCapture.SaveNew(Path.Combine(binding, "binding-receipt.json"), new {
                passed = true, comparison_contract = Contract, baseline = Baseline, candidate = Candidate,
                plan_path = planPath, plan_sha256 = ThroughputCapture.Digest(planPath),
                validator_sha256 = ThroughputCapture.Digest(typeof(Program).Assembly.Location), controller_sha256 = ThroughputCapture.Digest(controller),
                game_processes_launched = 0, expected_main = revisions["main"], expected_candidate = revisions["candidate"]
            });
            Console.WriteLine("HOSTED_COHORT_BINDING " + JsonSerializer.Serialize(new { passed = true, plan_path = planPath, plan_sha256 = ThroughputCapture.Digest(planPath), game_processes_launched = 0 }));
            return 0;
        }
        catch (Exception error)
        {
            if (binding != null && Directory.Exists(binding))
                try { ThroughputCapture.SaveNew(Path.Combine(binding, "binding-failure.json"), new { passed = false, error = error.ToString(), game_processes_launched = 0 }); }
                catch (Exception save) { Console.Error.WriteLine("Could not preserve binding failure: " + save.Message); }
            Console.Error.WriteLine(error); return 1;
        }
    }

    internal static void ValidateDelta(IReadOnlyDictionary<string, string> baseline, IReadOnlyDictionary<string, string> candidate)
    {
        var changed = baseline.Keys.Concat(candidate.Keys).Distinct(StringComparer.Ordinal)
            .Where(path => baseline.GetValueOrDefault(path) != candidate.GetValueOrDefault(path)).ToArray();
        Require(changed.Length == Delta.Count, "Tracked delta is not the reviewed twenty-one-path combined checkpoint.");
        foreach (string path in changed)
            Require(Delta.TryGetValue(path, out var expected) && baseline.GetValueOrDefault(path) == expected.Before &&
                candidate.GetValueOrDefault(path) == expected.After, "Unexpected changed source: " + path);
    }

    private static Dictionary<string, string> GitTree(string project, string expectedRef, string expectedTree)
    {
        Require(Metadata("git", project, "rev-parse", "HEAD").Trim() == expectedRef, "Checkout revision changed: " + project);
        Require(Metadata("git", project, "rev-parse", "HEAD^{tree}").Trim() == expectedTree, "Checkout tree changed: " + project);
        VerifyWorkingTree(project, expectedRef == Baseline);
        string text = Metadata("git", project, "ls-tree", "-r", "-z", "--full-tree", "HEAD");
        var files = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (string record in text.Split('\0', StringSplitOptions.RemoveEmptyEntries))
        {
            int tab = record.IndexOf('\t');
            Require(tab > 0, "Malformed Git tree record.");
            string[] metadata = record[..tab].Split(' ');
            Require(metadata.Length == 3 && metadata[1] == "blob", "Unexpected tracked non-blob entry.");
            string path = record[(tab + 1)..];
            Require(SafeRelative(path) && files.TryAdd(path, metadata[2]), "Unsafe/duplicate tracked path.");
        }
        return files;
    }

    // The original Git tree remains the provenance anchor. Only these exact
    // regression/runner files are overlaid on dcc1; no regression test executes in the cohort.
    internal static Dictionary<string, string> EffectiveFiles(IReadOnlyDictionary<string, string> tracked)
    {
        var effective = new Dictionary<string, string>(tracked, StringComparer.Ordinal);
        foreach (var fixture in SharedFixtures) effective[fixture.Key] = fixture.Value;
        return effective;
    }

    internal static void ValidateFixtureHashes(IReadOnlyDictionary<string, string> actual)
    {
        Require(actual.Count == SharedFixtures.Count, "Shared fixture file count changed.");
        foreach (var fixture in SharedFixtures)
            Require(actual.GetValueOrDefault(fixture.Key) == fixture.Value, "Shared fixture working bytes changed: " + fixture.Key);
    }

    internal static void ValidateTrackedBoundary(bool baseline, IEnumerable<string> changed, IEnumerable<string> staged)
    {
        string[] paths = changed.ToArray();
        Require(paths.Distinct(StringComparer.Ordinal).Count() == paths.Length, "Duplicate tracked working path.");
        Require(!staged.Any(), "Staged changes are outside this cohort.");
        var expected = baseline
            ? SharedFixtures.Keys.Where(path => Delta[path].Before != null).ToHashSet(StringComparer.Ordinal)
            : new HashSet<string>(StringComparer.Ordinal);
        Require(expected.SetEquals(paths), "Tracked working delta is not the exact declared fixture overlay.");
    }

    internal static void ValidateEffectiveDifference(IReadOnlyDictionary<string, string> baseline, IReadOnlyDictionary<string, string> candidate)
    {
        foreach (var fixture in SharedFixtures)
            Require(baseline.GetValueOrDefault(fixture.Key) == fixture.Value && candidate.GetValueOrDefault(fixture.Key) == fixture.Value,
                "The effective fixture inputs are not identical: " + fixture.Key);
        foreach (var owner in ProtectedOwnership)
            Require(baseline.GetValueOrDefault(owner.Key) == owner.Value && candidate.GetValueOrDefault(owner.Key) == owner.Value,
                "Verified common ownership changed: " + owner.Key);
        string[] changed = baseline.Keys.Concat(candidate.Keys).Distinct(StringComparer.Ordinal)
            .Where(path => !path.StartsWith(".github/", StringComparison.Ordinal) && !path.StartsWith("docs/", StringComparison.Ordinal))
            .Where(path => baseline.GetValueOrDefault(path) != candidate.GetValueOrDefault(path)).ToArray();
        Require(changed.Length == RuntimePaths.Length && RuntimePaths.ToHashSet(StringComparer.Ordinal).SetEquals(changed),
            "Effective runtime inputs differ beyond the exact four production paths.");
        foreach (string path in RuntimePaths)
            Require(baseline.GetValueOrDefault(path) == Delta[path].Before && candidate.GetValueOrDefault(path) == Delta[path].After,
                "Effective production source differs from its reviewed before/after blobs: " + path);
    }

    private static void VerifyWorkingTree(string project, bool baseline)
    {
        string[] changed = Metadata("git", project, "diff", "--no-renames", "--name-only", "-z", "HEAD", "--")
            .Split('\0', StringSplitOptions.RemoveEmptyEntries);
        string[] staged = Metadata("git", project, "diff", "--cached", "--no-renames", "--name-only", "-z", "HEAD", "--")
            .Split('\0', StringSplitOptions.RemoveEmptyEntries);
        ValidateTrackedBoundary(baseline, changed, staged);
        var actual = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var fixture in SharedFixtures)
        {
            string path = Path.Combine(project, fixture.Key);
            var info = new FileInfo(path);
            Require(info.Exists && (info.Attributes & (FileAttributes.Directory | FileAttributes.ReparsePoint)) == 0,
                "Shared fixture is missing or not a regular non-link file: " + fixture.Key);
            actual.Add(fixture.Key, GitBlob(path));
        }
        ValidateFixtureHashes(actual);
    }

    private static void ValidateInventory(string project, ThroughputCapture.Snapshot snapshot, IReadOnlyDictionary<string, string> tracked)
    {
        int compile = 0;
        foreach (var entry in snapshot.Files)
        {
            string path = entry.Key;
            if (path.StartsWith(".godot/mono/temp/bin/Debug/", StringComparison.Ordinal)) continue;
            if (!tracked.TryGetValue(path, out string? expected))
            {
                // Import may generate a sidecar for an existing tracked script.
                // It is not a compile input, and is frozen in both endpoint maps.
                Require(path.EndsWith(".cs.uid", StringComparison.Ordinal) && tracked.ContainsKey(path[..^4]), "Unexpected untracked guarded input: " + path);
                continue;
            }
            Require(GitBlob(Path.Combine(project, path)) == expected, "Guarded working file differs from its tracked blob: " + path);
            if (path.EndsWith(".cs", StringComparison.Ordinal) &&
                (path.StartsWith("scripts/csharp/", StringComparison.Ordinal) || path.StartsWith("tools/csharp/", StringComparison.Ordinal))) compile++;
        }
        Require(compile == snapshot.CompiledSourceCount, "Compiled source inventory contains an untracked input.");
    }

    internal static string GitBlob(string path)
    {
        using var input = File.OpenRead(path);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA1);
        hash.AppendData(Encoding.UTF8.GetBytes("blob " + input.Length + "\0"));
        byte[] buffer = new byte[65536];
        int count;
        while ((count = input.Read(buffer)) != 0) hash.AppendData(buffer, 0, count);
        return Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
    }

    private static string Metadata(string executable, string workingDirectory, params string[] arguments)
    {
        using var process = new Process { StartInfo = new ProcessStartInfo(executable) {
            WorkingDirectory = workingDirectory, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true } };
        foreach (string argument in arguments) process.StartInfo.ArgumentList.Add(argument);
        Require(process.Start(), "Could not launch read-only metadata command.");
        Task<string> stdout = process.StandardOutput.ReadToEndAsync(), stderr = process.StandardError.ReadToEndAsync();
        bool exited = process.WaitForExit(15000);
        if (!exited)
        {
            string killError = "";
            try { process.Kill(entireProcessTree: true); } catch (Exception error) { killError = error.GetType().Name + ": " + error.Message; }
            bool joined = process.WaitForExit(10000);
            bool drained = Task.WhenAll(stdout, stderr).Wait(10000);
            throw new TimeoutException($"Read-only metadata child exceeded 15s; joined={joined}; drained={drained}; kill={killError}");
        }
        Require(Task.WhenAll(stdout, stderr).Wait(10000), "Metadata pipes did not drain within 10s.");
        Require(stdout.Result.Length <= 8 * 1024 * 1024 && stderr.Result.Length <= 1024 * 1024, "Unexpected metadata output size.");
        Require(process.ExitCode == 0, "Metadata command failed: " + executable + ": " + stderr.Result);
        return stdout.Result;
    }
}
