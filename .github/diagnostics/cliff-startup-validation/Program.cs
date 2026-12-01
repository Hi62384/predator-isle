using System.Globalization;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

internal static class Program
{
    internal const string StartupMode="cliff-startup-fallback";
    internal const string LifetimeMode="cliff-refresh-lifetime";
    internal const string ExpectedControlError="Saved built-in startup loaded/bound the superseded fallback cliff array.";
    internal const string BaseCommit="d222ebe6b6aa3db531c5f249e13c26a6a14044e6";
    internal const string EngineHash="2c21d9b8dbaf3427201da3ef82e70affaa9267ef670ee39c99ce7105a415d9f1";
    internal static readonly string[] CaseNames={
        "saved_builtin","absent_configuration","custom_resource","derived_builtin_resource",
        "failed_builtin_restores_fallback","recovery_and_later_failure_preserve_prior",
        "source_removed_after_setup","empty_builtin_neutral_array"};
    internal static readonly (string Path,string Before,string After)[] RuntimeFiles={
        ("scripts/csharp/terrain/ChunkTerrainStartup.cs","305eab0fae4c4683fa5bc2c11572217be51a66a0","7af4bed9d87cf0cca2bd3d078b6ce08ede1960b7"),
        ("scripts/csharp/terrain/ChunkTerrainMaterials.cs","cb00c2b2442b0e9b2ad6bfa4e8a089179f58e2bd","8f78d4ad108ba206b472b4acc65ce2b2354dddaf")};
    internal static readonly (string Path,string Blob)[] FixtureFiles={
        ("tools/csharp/CliffStartupFallbackChecks.cs","bd8bff4bfa6774029a0dd5e8d697bee72ce0f629"),
        ("tools/csharp/CollisionPreparationCheck.cs","f32ea681c881066883ffd604db1f825a3969f269"),
        ("tools/csharp-runner/Program.cs","7acf2e9e2cb966648778fab927a8bdaf162f1f33")};
    internal sealed record Bundle(string Role,string Mode,JsonObject Pin,JsonObject Receipt,JsonObject Outer,
        JsonObject Semantic,JsonObject Guard,ThroughputCapture.Snapshot Before,ThroughputCapture.Snapshot After,
        string Stdout,string Stderr,string EngineLog,DateTime SemanticWriteUtc,JsonObject? Baseline);

    public static int Main(string[] args)
    {
        string? destination=args.LastOrDefault();
        try
        {
            if(args.Length==2&&args[0]=="checks")return CliffStartupValidationChecks.Run(args[1]);
            if(args.Length==4&&args[0]=="pin")
            {
                var value=Pin(args[1],args[2]);
                ThroughputCapture.SaveNew(args[3],value);Console.WriteLine("CLIFF_VALIDATION_PIN "+value.ToJsonString());return 0;
            }
            if(args.Length==4&&args[0]=="verify")
            {
                var expected=ReadObject(args[2]);
                var actual=Pin(args[1],Text(expected,"role"));
                Require(JsonNode.DeepEquals(expected["files"],actual["files"]),"Pinned input files changed.");
                foreach(string key in new[]{"game_sha256","game_mvid","runner_sha256","validator_sha256","engine_sha256","role"})
                    Require(Text(expected,key)==Text(actual,key),"Pinned identity changed: "+key);
                var result=new{passed=true,captured_utc=DateTime.UtcNow,role=Text(expected,"role"),pin_sha256=Digest(args[2]),
                    guarded_files=actual["files"]!.AsObject().Count,scope="Exact pinned inventory and identities; no native process launched."};
                ThroughputCapture.SaveNew(args[3],result);Console.WriteLine("CLIFF_VALIDATION_INPUTS "+JsonSerializer.Serialize(result));return 0;
            }
            if((args.Length==7||args.Length==8)&&args[0]=="audit")
            {
                // audit PROJECT PIN ROLE MODE OUTER [BASELINE_AUDIT] OUTPUT
                string project=Path.GetFullPath(args[1]),pinPath=args[2],role=args[3],mode=args[4],outerPath=args[5];
                JsonObject pin=ReadObject(pinPath),outer=ReadObject(outerPath);
                Require(Text(pin,"role")==role,"Pin belongs to another role.");
                JsonObject? baseline=args.Length==8?ReadObject(args[6]):null;
                string receiptPath=Path.Combine(project,"data/csharp_runner_latest.json");
                JsonObject receipt=ReadObject(receiptPath);
                var record=OnlyRecord(receipt);
                string prefix=Text(record,"log_prefix");
                string checkRoot=Path.Combine(project,".godot","csharp_checks")+Path.DirectorySeparatorChar;
                Require(Path.GetFullPath(prefix).StartsWith(checkRoot,StringComparison.Ordinal)&&
                    Path.GetFileName(prefix)=="01_"+mode,"Unexpected owned native log prefix.");
                string semanticPath=prefix+".semantic.json";
                JsonObject semantic=ReadObject(semanticPath),guard=ReadObject(prefix+".guard.json");
                var before=ReadSnapshot(ReadObject(prefix+".inputs-before.json"));
                var after=ReadSnapshot(ReadObject(prefix+".inputs-after.json"));
                var bundle=new Bundle(role,mode,pin,receipt,outer,semantic,guard,before,after,
                    ReadText(prefix+".out.log"),ReadText(prefix+".err.log"),ReadText(prefix+".engine.log"),
                    File.GetLastWriteTimeUtc(semanticPath),baseline);
                JsonObject result=Evaluate(bundle);
                var artifacts=new JsonObject();
                foreach(string path in new[]{pinPath,outerPath,receiptPath,prefix+".out.log",prefix+".err.log",prefix+".engine.log",
                    prefix+".guard.json",prefix+".inputs-before.json",prefix+".inputs-after.json",semanticPath})
                    artifacts[Path.GetFileName(path)]=new JsonObject{["path"]=Path.GetFullPath(path),["bytes"]=new FileInfo(path).Length,["sha256"]=Digest(path)};
                if(args.Length==8)artifacts["baseline_audit"]=new JsonObject{["path"]=Path.GetFullPath(args[6]),["sha256"]=Digest(args[6])};
                result["artifacts"]=artifacts;
                ThroughputCapture.SaveNew(args[^1],result);Console.WriteLine("CLIFF_VALIDATION_RESULT "+result.ToJsonString());return 0;
            }
            throw new ArgumentException("Use checks OUTPUT; pin PROJECT baseline|candidate OUTPUT; verify PROJECT PIN OUTPUT; or audit PROJECT PIN ROLE MODE OUTER [BASELINE_AUDIT] OUTPUT.");
        }
        catch(Exception error)
        {
            var failure=new{passed=false,error=error.GetType().Name+": "+error.Message,utc=DateTime.UtcNow,
                scope="Validation failure; no native failure or missing evidence is reclassified as a pass."};
            Console.Error.WriteLine(JsonSerializer.Serialize(failure));
            if(destination is not null&&!File.Exists(destination))
                try{ThroughputCapture.SaveNew(destination,failure);}catch(Exception save){Console.Error.WriteLine("Could not preserve failure: "+save.Message);}
            return 1;
        }
    }

    internal static JsonObject Pin(string project,string role)
    {
        Require(role is "baseline" or "candidate","Unknown source role.");
        project=Path.GetFullPath(project);
        string engine=Environment.GetEnvironmentVariable("GODOT_BIN")??throw new InvalidOperationException("GODOT_BIN is required.");
        Require(!File.Exists(Path.Combine(project,"override.cfg")),"No override.cfg is allowed in this component validation.");
        var snapshot=NativeCheckGuards.Capture(new(project,role,project,Path.GetFullPath(engine)));
        Require(snapshot.Errors.Count==0,"Input capture failed: "+string.Join("; ",snapshot.Errors));
        Require(snapshot.EngineSha256==EngineHash,"Unexpected Godot executable.");
        foreach(var file in RuntimeFiles)Require(GitBlob(Path.Combine(project,file.Path))==(role=="baseline"?file.Before:file.After),"Runtime source differs: "+file.Path);
        foreach(var file in FixtureFiles)Require(GitBlob(Path.Combine(project,file.Path))==file.Blob,"Fixture source differs: "+file.Path);
        string game=Path.Combine(project,ThroughputCapture.AssemblyPath);
        string runner=Path.Combine(project,"tools/csharp-runner/bin/Debug/net8.0/PredatorIsle.Checks.dll");
        var files=new JsonObject();
        foreach(var pair in snapshot.Files)files.Add(pair.Key,pair.Value);
        // CaptureInputs deliberately excludes the launcher source tree. Add its
        // finite compile inputs here, excluding generated bin/obj directories.
        foreach(string path in Directory.EnumerateFiles(Path.Combine(project,"tools/csharp-runner"),"*",SearchOption.TopDirectoryOnly)
            .Where(path=>Path.GetExtension(path) is ".cs" or ".csproj").OrderBy(path=>path,StringComparer.Ordinal))
            files.Add(Path.GetRelativePath(project,path).Replace('\\','/'),Digest(path));
        return new JsonObject{["schema_version"]=1,["role"]=role,["base_commit"]=BaseCommit,["project"]=project,
            ["captured_utc"]=DateTime.UtcNow.ToString("O"),["engine_sha256"]=snapshot.EngineSha256,
            ["game_sha256"]=Digest(game),["game_mvid"]=Mvid(game),["runner_sha256"]=Digest(runner),
            ["validator_sha256"]=Digest(typeof(Program).Assembly.Location),["compiled_source_count"]=snapshot.CompiledSourceCount,
            ["files"]=files,["scope"]="Pinned on-disk inputs plus launcher sources/PE and executed-module association. The workflow separately proves the exact d222 source delta. No imported-art inventory or transient-change claim."};
    }

    internal static JsonObject Evaluate(Bundle b)
    {
        Require(b.Role is "baseline" or "candidate","Invalid role.");
        Require(b.Mode is StartupMode or LifetimeMode,"Unexpected mode.");
        bool control=b.Role=="baseline";
        Require(!control||b.Mode==StartupMode,"Only the startup fixture has an expected failing control.");
        int expectedExit=control?1:0;
        JsonObject record=OnlyRecord(b.Receipt);
        Require(Bool(b.Receipt,"passed")==!control&&Bool(record,"passed")==!control,"Runner acceptance is not the expected original outcome.");
        Require(Integer(b.Receipt,"memory_limit_mib")==2048&&Integer(b.Receipt,"sample_period_ms")==500,"Original sampled-memory bound changed.");
        Require(Text(record,"mode")==b.Mode&&Text(record,"report_mode")==b.Mode&&Integer(record,"deadline_seconds")==180,"Mode or deadline changed.");
        Require(Integer(record,"exit_code")==expectedExit&&Integer(b.Outer,"runner_exit_code")==expectedExit,"Actual native or outer exit differs.");
        Require(Integer(b.Outer,"pre_guard_exit_code")==0&&Integer(b.Outer,"post_guard_exit_code")==0&&
            Integer(b.Outer,"source_check_exit_code")==0&&Integer(b.Outer,"compiled_check_exit_code")==0,
            "Before/after source or compiled identity verification failed.");
        foreach(string name in new[]{"native_joined","pipes_drained","preflight_passed","inputs_unchanged","after_guard_after_exit_and_drain"})
            Require(Bool(record,name),"Native lifecycle/input guard failed: "+name);
        Require(Integer(record,"native_pid")>0&&Integer(record,"runtime_error_line_count")==0,"No valid native process or unclean diagnostics.");
        if(record["sampled_peak_private_bytes"] is not null)
            Require(Integer(record,"sampled_peak_private_bytes")>0&&Integer(record,"sampled_peak_private_bytes")<=ThroughputCapture.MemoryLimitBytes,"Sampled memory exceeded original2GiB limit.");
        DateTime start=Utc(record,"started_utc"),nativeEnd=Utc(record,"native_completed_utc"),end=Utc(record,"completed_utc");
        Require(nativeEnd>=start&&(nativeEnd-start).TotalSeconds<=180&&end>=nativeEnd,"Native time interval invalid or exceeds unchanged180s bound.");
        Require(b.Before.CapturedUtc<=start&&b.After.CapturedUtc>=nativeEnd,"Input snapshots do not bracket the completed native process.");
        Require(Utc(b.Outer,"started_utc")<=start&&Utc(b.Outer,"completed_utc")>=end,"Outer receipt does not bracket the runner.");
        string game=Text(b.Pin,"game_sha256"),runner=Text(b.Pin,"runner_sha256");
        Require(Text(record,"assembly_sha256")==game,"Runner identifies a different game PE.");
        Require(b.Before.ControllerSha256==runner&&b.After.ControllerSha256==runner,"Native input snapshots identify a different runner PE.");
        Require(b.Before.EngineSha256==EngineHash&&b.After.EngineSha256==EngineHash,"Native snapshots identify a different engine.");
        Require(!b.Before.OverridePresent&&!b.After.OverridePresent,"Unexpected override.cfg.");
        var pinFiles=b.Pin["files"]!.AsObject();
        foreach(var pair in b.Before.Files)
            Require(pinFiles[pair.Key]?.GetValue<string>()==pair.Value,"Before input differs from pinned bytes: "+pair.Key);
        foreach(var pair in pinFiles.Where(pair=>!pair.Key.StartsWith("tools/csharp-runner/",StringComparison.Ordinal)))
            Require(b.Before.Files.TryGetValue(pair.Key,out string? actual)&&actual==pair.Value!.GetValue<string>(),"Before input inventory is incomplete: "+pair.Key);
        Require(Integer(record,"guarded_files_before")==b.Before.Files.Count&&Integer(record,"guarded_files_after")==b.After.Files.Count,"Input inventory count mismatch.");
        var observed=new NativeCheckGuards.Observation(expectedExit,true,true,b.Stdout,b.Stderr,b.EngineLog);
        var recomputed=NativeCheckGuards.Validate(b.Before,b.After,game,observed);
        Require(JsonNode.DeepEquals(b.Guard,JsonSerializer.SerializeToNode(recomputed,ThroughputCapture.JsonOptions)),"Saved native guard differs from independent re-evaluation.");
        Require(recomputed.InputsUnchanged&&recomputed.RuntimeErrorCount==0,"Native diagnostics or guarded changes are present.");
        string[] expectedFailures=control?new[]{"Godot exit code 1."}:Array.Empty<string>();
        Require(recomputed.Failures.SequenceEqual(expectedFailures),"Native guard has an unexpected failure.");
        Require(Text(record,"failure").Trim()==(control?"Godot exit code 1.":""),"Runner failed for an additional or different reason.");
        Require(JsonNode.DeepEquals(record["environment_messages"],JsonSerializer.SerializeToNode(recomputed.EnvironmentMessages)),"Environment exception inventory differs.");
        Require(Text(b.Semantic,"mode")==b.Mode&&Bool(b.Semantic,"passed")==!control,"Semantic mode/result differs.");
        Require(Integer(b.Semantic,"checks")>0,"No semantic assertions completed.");
        Require(Text(b.Semantic,"assembly_sha256")==game,"Semantic game PE differs.");
        var identity=b.Semantic["assembly_identity"]!.AsObject();
        Require(Text(identity,"sha256")==game&&Text(identity,"module_version_id")==Text(b.Pin,"game_mvid")&&
            Text(identity,"hash_status")=="On-disk PE module identity matches executed assembly","No matching executed-module identity.");
        DateTime semanticUtc=Utc(b.Semantic,"utc");
        Require(semanticUtc>=start.AddSeconds(-2)&&semanticUtc<=nativeEnd.AddSeconds(2)&&
            b.SemanticWriteUtc>=start.AddSeconds(-2)&&b.SemanticWriteUtc<=nativeEnd.AddSeconds(2),"Semantic report is not fresh within the actual native invocation.");
        VerifySemanticSources(b.Semantic["source_sha256"]!.AsObject(),b.Before);
        var measurements=b.Semantic["measurements"]!.AsObject();
        if(b.Mode==StartupMode)
        {
            Require(Text(b.Semantic,"error")== (control?ExpectedControlError:""),"Unexpected semantic failure reason.");
            Require(!Bool(measurements,"fallback_cached_before")&&Bool(measurements,"functional_cases_passed"),"Fixture prerequisites or functional cases did not complete.");
            Require(Bool(measurements,"saved_builtin_initial_fallback_deferred")==!control&&
                Bool(measurements,"saved_builtin_fallback_cache_absent_after_setup")==!control,"Initial fallback observations differ from the predeclared control/candidate contract.");
            Require(Integer(measurements,"native_layer_comparisons")==13&&Text(measurements,"renderer")=="gl_compatibility","Native layer count or renderer changed.");
            Require(Text(b.Semantic,"display_server")=="X11","The real Compatibility fixture did not use the declared X11 display.");
            var cases=measurements["cases"]!.AsArray();
            Require(cases.Count==CaseNames.Length,"Missing or extra functional case.");
            for(int i=0;i<CaseNames.Length;i++)
            {
                var item=cases[i]!.AsObject();Require(Text(item,"case")==CaseNames[i],"Functional case order/identity changed.");
                if(i>0)Require(Bool(item,"passed"),"Functional case failed: "+CaseNames[i]);
                else Require(Integer(item,"lod_materials")==4&&Bool(item,"initial_fallback_deferred")==!control&&
                    Bool(item,"fallback_cache_absent_after_setup")==!control,"Saved startup did not exercise all four original LOD materials.");
            }
            long[] before=Longs(measurements,"borrowed_texture_references_before"),after=Longs(measurements,"borrowed_texture_references_after");
            Require(before.Length==6&&before.All(value=>value>0)&&before.SequenceEqual(after),"Borrowed source texture references are not balanced.");
            string[] hashes=Strings(measurements,"canonical_layer_sha256");
            Require(hashes.Length==6&&hashes.All(IsSha256),"Missing exact six canonical layer hashes.");
            var observations=b.Stdout.Split('\n').Where(line=>line.StartsWith("CLIFF_STARTUP_FALLBACK_OBSERVATIONS ",StringComparison.Ordinal)).ToArray();
            Require(observations.Length==1&&JsonNode.DeepEquals(JsonNode.Parse(observations[0]["CLIFF_STARTUP_FALLBACK_OBSERVATIONS ".Length..]),measurements),
                "Native stdout and complete semantic observations differ.");
            if(!control)
            {
                Require(b.Baseline is not null&&Bool(b.Baseline,"passed")&&Text(b.Baseline,"classification")=="expected_original_runtime_rejection",
                    "No validated original-runtime control precedes the candidate.");
                Require(Integer(b.Baseline!,"checks")==Integer(b.Semantic,"checks"),"Candidate executed a different assertion count.");
                Require(Strings(b.Baseline!,"canonical_layer_sha256").SequenceEqual(hashes),"Candidate canonical native layers changed.");
            }
        }
        else
        {
            Require(Text(b.Semantic,"error")==""&&Bool(measurements,"observation_without_collection")&&
                Bool(measurements,"texture_references_unchanged")&&Integer(measurements,"native_collection_wrappers_retained")==0,
                "Unchanged cliff lifetime fixture failed or its observation was inconclusive.");
        }
        return new JsonObject{
            ["schema_version"]=1,["passed"]=true,
            ["classification"]=control?"expected_original_runtime_rejection":"strict_candidate_native_pass",
            ["native_passed"]=!control,["role"]=b.Role,["mode"]=b.Mode,["native_exit_code"]=expectedExit,["outer_exit_code"]=expectedExit,
            ["checks"]=b.Semantic["checks"]!.DeepClone(),["game_sha256"]=game,["game_mvid"]=Text(b.Pin,"game_mvid"),
            ["runner_sha256"]=runner,["engine_sha256"]=EngineHash,["runtime_error_line_count"]=0,
            ["native_elapsed_ms"]=(nativeEnd-start).TotalMilliseconds,
            ["sampled_peak_private_bytes"]=record["sampled_peak_private_bytes"]?.DeepClone(),
            ["canonical_layer_sha256"]=measurements["canonical_layer_sha256"]?.DeepClone(),
            ["complete_measurements"]=measurements.DeepClone(),["utc"]=DateTime.UtcNow.ToString("O"),
            ["scope"]="Finite component evidence only. The original native1/semanticfalse remains a rejection, recognized solely as the expected control after complete functional/native-layer/reference assertions. No performance, whole-game rendered motion, finalizer-crash resolution or process-memory attribution."};
    }

    internal static void VerifySemanticSources(JsonObject sources,ThroughputCapture.Snapshot snapshot)
    {
        var expected=snapshot.Files.Where(pair=>new[]{"scripts/","tools/csharp/","config/","scenes/","shaders/"}.Any(root=>pair.Key.StartsWith(root,StringComparison.Ordinal))&&
            new[]{".gd",".cs",".tres",".tscn",".gdshader",".gdshaderinc"}.Contains(Path.GetExtension(pair.Key),StringComparer.Ordinal)).ToArray();
        Require(sources.Count==expected.Length,"Semantic source inventory count differs.");
        foreach(var pair in expected)Require(sources["res://"+pair.Key]?.GetValue<string>()==pair.Value,"Semantic source hash differs: "+pair.Key);
    }
    internal static ThroughputCapture.Snapshot ReadSnapshot(JsonObject node)
    {
        var value=new ThroughputCapture.Snapshot{CapturedUtc=Utc(node,"captured_utc"),EngineSha256=Text(node,"engine_sha256"),
            ControllerSha256=Text(node,"controller_sha256"),OverridePresent=Bool(node,"override_present"),
            CompiledSourceCount=checked((int)Integer(node,"compiled_source_count"))};
        foreach(var pair in node["files"]!.AsObject())value.Files.Add(pair.Key,pair.Value!.GetValue<string>());
        value.Errors.AddRange(Strings(node,"errors"));return value;
    }
    internal static JsonObject OnlyRecord(JsonObject receipt)
    {var rows=receipt["records"]!.AsArray();Require(rows.Count==1,"Exactly one runner mode is required per fresh process.");return rows[0]!.AsObject();}
    internal static string Text(JsonObject node,string key)=>node[key]!.GetValue<string>();
    internal static long Integer(JsonObject node,string key)=>node[key]!.GetValue<long>();
    internal static bool Bool(JsonObject node,string key)=>node[key]!.GetValue<bool>();
    internal static DateTime Utc(JsonObject node,string key)=>DateTime.Parse(Text(node,key),CultureInfo.InvariantCulture,DateTimeStyles.RoundtripKind).ToUniversalTime();
    internal static string[] Strings(JsonObject node,string key)=>node[key]!.AsArray().Select(value=>value!.GetValue<string>()).ToArray();
    internal static long[] Longs(JsonObject node,string key)=>node[key]!.AsArray().Select(value=>value!.GetValue<long>()).ToArray();
    internal static bool IsSha256(string value)=>value.Length==64&&value.All(character=>character is >= '0' and <= '9' or >= 'a' and <= 'f');
    internal static void Require(bool value,string message){if(!value)throw new InvalidOperationException(message);}
    internal static string Digest(string path)=>ThroughputCapture.Digest(path);
    internal static string ReadText(string path)
    {var file=new FileInfo(path);Require(file.Exists&&file.Length<=16*1024*1024,"Required evidence missing or exceeds16MiB: "+path);return File.ReadAllText(path,new UTF8Encoding(false,true));}
    internal static JsonObject ReadObject(string path)
    {
        string text=ReadText(path);
        using var document=JsonDocument.Parse(text);
        CheckUnique(document.RootElement);
        return JsonNode.Parse(text)!.AsObject();
    }
    private static void CheckUnique(JsonElement value)
    {
        if(value.ValueKind==JsonValueKind.Object)
        {var names=new HashSet<string>(StringComparer.Ordinal);foreach(var p in value.EnumerateObject()){Require(names.Add(p.Name),"Duplicate JSON field: "+p.Name);CheckUnique(p.Value);}}
        else if(value.ValueKind==JsonValueKind.Array)foreach(var item in value.EnumerateArray())CheckUnique(item);
    }
    internal static string GitBlob(string path)
    {
        byte[] bytes=File.ReadAllBytes(path),prefix=Encoding.UTF8.GetBytes("blob "+bytes.Length.ToString(CultureInfo.InvariantCulture)+"\0");
        using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA1);hash.AppendData(prefix);hash.AppendData(bytes);
        return Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
    }
    internal static string Mvid(string path)
    {using var reader=new PEReader(File.OpenRead(path));var metadata=reader.GetMetadataReader();return metadata.GetGuid(metadata.GetModuleDefinition().Mvid).ToString();}
}
