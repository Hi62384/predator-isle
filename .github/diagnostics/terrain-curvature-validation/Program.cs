using System.Globalization;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

internal static class Program
{
    internal const string Mode="rings";
    internal const string ExpectedAssertion="Equal canonical boundary height, normal and slope retained two material curvatures";
    internal const string ExpectedException="System.InvalidOperationException: "+ExpectedAssertion;
    internal const string ExpectedDiagnostic="ERROR: "+ExpectedException;
    internal const string BaseCommit="9ac9b480a611db1ae1b27b3032d4ddb47d3fd23e";
    internal const string BaseTree="c92b4ce58e05d64e3f484956753fa3430eebed9d";
    internal const string BaselineCommit="e1a68a3a352b9c9d754aff8e626e540010baaaea";
    internal const string BaselineTree="fbae5df0b1dcc2301d580645186222c3ecb558a6";
    internal const string CandidateCommit="702c1c35814663871c520ec519ff9878a40f99c8";
    internal const string CandidateTree="60db0262af9817b905ce8c6b5f0847b29dc7996c";
    internal const string FixturePath="tools/csharp/TerrainMaterialShapeChecks.cs";
    internal const string FixtureSha256="04798aff49619cd884477a9c52a2ae0a23ea2d7bb52227b75c91ea0aafbd0447";
    internal const string BeforeRuntimeSha256="626ae49d3709db1b398d4247c8031ba86c65ab39285221056dd154c27c213939";
    internal const string AfterRuntimeSha256="e8dcda75f869774e05ff7411ea08b09bc8c749f97908bc5969233d182603e997";
    internal const string FixtureBlob="7f3f0104ffaa2d5d9ec6aacb2d28d9909623390e";
    internal const string EngineHash="2c21d9b8dbaf3427201da3ef82e70affaa9267ef670ee39c99ce7105a415d9f1";
    internal const string RuntimePath="scripts/csharp/terrain/TerrainRingTransitions.cs";
    internal static readonly (string Path,string Before,string After)[] RuntimeFiles={
        (RuntimePath,"d1c4eb9d97e3c160f6024767c27ab8184f9f5c11","60d8b69c696dcfe6625fe6fd087e19668aef578f")};
    internal static readonly (string Path,string Blob)[] FixtureFiles={
        ("tools/csharp/TerrainMaterialShapeChecks.cs",FixtureBlob),
        ("tools/csharp/MigrationChecks.cs","13bcbaa63e53fc7aeb2851d8faf870ad4225d97c"),
        ("tools/csharp/MigrationEvidence.cs","4255f0aa0950bf180a199883538959e110820016"),
        ("tools/csharp/TerrainRingChecks.cs","87f07dad59c9d2bfbd243b1340916c6833e8c72f"),
        ("tools/csharp/TerrainDistantNormalChecks.cs","f78e72a448dc01f8d8dabf6fe08674a0e0556562"),
        ("tools/csharp-runner/Program.cs","e8bde014a65e7eacbabc7061419012973e1776e9"),
        ("tools/csharp-runner/NativeCheckGuards.cs","593140ee889f9a9b4e8e3db2225707f3e86db4a4"),
        ("tools/csharp-runner/ThroughputCapture.cs","ec5f1e087aaeaeaa3e2d5f137acbcd92b98407dc"),
        ("scripts/csharp/terrain/TerrainResourceScope.cs","b84b7c2805f31928df8fc94bb04ac05712434fee"),
        ("scripts/csharp/terrain/TerrainSavedConfigurationOwner.cs","bfd0c3c0a0cb8d5630b89ca960464ecec5be6250"),
        ("tools/csharp/TerrainSavedConfigurationOwnerChecks.cs","e2ee4f6df2bb28a66cdf5eaaf4f4934e7af6cb91")};
    internal static string SourceCommit(string role)=>role=="baseline"?BaselineCommit:CandidateCommit;
    internal static string SourceTree(string role)=>role=="baseline"?BaselineTree:CandidateTree;
    internal sealed record Bundle(string Role,string Mode,JsonObject Pin,JsonObject Receipt,JsonObject Outer,
        JsonObject Semantic,JsonObject Guard,ThroughputCapture.Snapshot Before,ThroughputCapture.Snapshot After,
        string Stdout,string Stderr,string EngineLog,DateTime SemanticWriteUtc,JsonObject? Baseline);

    public static int Main(string[] args)
    {
        string? destination=args.LastOrDefault();
        try
        {
            if(args.Length==2&&args[0]=="checks")return CurvatureValidationChecks.Run(args[1]);
            if(args.Length==4&&args[0]=="pin")
            {
                var value=Pin(args[1],args[2]);
                ThroughputCapture.SaveNew(args[3],value);Console.WriteLine("CURVATURE_VALIDATION_PIN "+value.ToJsonString());return 0;
            }
            if(args.Length==4&&args[0]=="verify")
            {
                var expected=ReadObject(args[2]);
                var actual=Pin(args[1],Text(expected,"role"));
                Require(JsonNode.DeepEquals(expected["files"],actual["files"]),"Pinned input files changed.");
                foreach(string key in new[]{"game_sha256","game_mvid","runner_sha256","validator_sha256","engine_sha256","role","base_commit","required_source_commit","required_source_tree","project"})
                    Require(Text(expected,key)==Text(actual,key),"Pinned identity changed: "+key);
                var result=new{passed=true,captured_utc=DateTime.UtcNow,role=Text(expected,"role"),pin_sha256=Digest(args[2]),
                    guarded_files=actual["files"]!.AsObject().Count,scope="Exact pinned inventory and identities; no native process launched."};
                ThroughputCapture.SaveNew(args[3],result);Console.WriteLine("CURVATURE_VALIDATION_INPUTS "+JsonSerializer.Serialize(result));return 0;
            }
            if((args.Length==7||args.Length==8)&&args[0]=="audit")
            {
                // audit PROJECT PIN ROLE MODE OUTER [BASELINE_AUDIT] OUTPUT
                string project=Path.GetFullPath(args[1]),pinPath=args[2],role=args[3],mode=args[4],outerPath=args[5];
                JsonObject pin=ReadObject(pinPath),outer=ReadObject(outerPath);
                Require(Text(pin,"role")==role,"Pin belongs to another role.");
                Require(Text(pin,"project")==project,"Pin belongs to another checkout.");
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
                string originalSemantic=Path.Combine(project,"data","csharp_check_rings_latest.json");
                string archivedReceipt=Path.Combine(Path.GetDirectoryName(prefix)!,"receipt.json");
                VerifyPreservedCopies(originalSemantic,semanticPath,receiptPath,archivedReceipt);
                var before=ReadSnapshot(ReadObject(prefix+".inputs-before.json"));
                var after=ReadSnapshot(ReadObject(prefix+".inputs-after.json"));
                var bundle=new Bundle(role,mode,pin,receipt,outer,semantic,guard,before,after,
                    ReadText(prefix+".out.log"),ReadText(prefix+".err.log"),ReadText(prefix+".engine.log"),
                    File.GetLastWriteTimeUtc(semanticPath),baseline);
                JsonObject result=Evaluate(bundle);
                var artifacts=new JsonObject();
                foreach(string path in new[]{pinPath,outerPath,receiptPath,prefix+".out.log",prefix+".err.log",prefix+".engine.log",
                    prefix+".guard.json",prefix+".inputs-before.json",prefix+".inputs-after.json",semanticPath,originalSemantic,archivedReceipt})
                    artifacts[Path.GetFileName(path)]=new JsonObject{["path"]=Path.GetFullPath(path),["bytes"]=new FileInfo(path).Length,["sha256"]=Digest(path)};
                if(args.Length==8)artifacts["baseline_audit"]=new JsonObject{["path"]=Path.GetFullPath(args[6]),["sha256"]=Digest(args[6])};
                result["artifacts"]=artifacts;
                ThroughputCapture.SaveNew(args[^1],result);Console.WriteLine("CURVATURE_VALIDATION_RESULT "+result.ToJsonString());return 0;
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
        Require(string.IsNullOrEmpty(Environment.GetEnvironmentVariable("PREDATOR_ISLE_TEST_RENDER_METHOD")),
            "Headless rings must not inherit a renderer expectation.");
        string? memory=Environment.GetEnvironmentVariable("PREDATOR_ISLE_TEST_MEMORY_MIB");
        Require(string.IsNullOrEmpty(memory)||memory=="2048","Component native memory limit must remain2048MiB.");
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
        return new JsonObject{["schema_version"]=1,["role"]=role,["base_commit"]=BaseCommit,["required_source_commit"]=SourceCommit(role),["required_source_tree"]=SourceTree(role),["project"]=project,
            ["captured_utc"]=DateTime.UtcNow.ToString("O"),["engine_sha256"]=snapshot.EngineSha256,
            ["game_sha256"]=Digest(game),["game_mvid"]=Mvid(game),["runner_sha256"]=Digest(runner),
            ["validator_sha256"]=Digest(typeof(Program).Assembly.Location),["compiled_source_count"]=snapshot.CompiledSourceCount,
            ["files"]=files,["scope"]="Pinned on-disk inputs plus launcher sources/PE and executed-module association. The workflow separately proves the exact required source commit/tree and single runtime-file delta from the common owner-fixed basis. No imported-art inventory or transient-change claim."};
    }

    internal static JsonObject Evaluate(Bundle b)
    {
        Require(b.Role is "baseline" or "candidate","Invalid role.");
        Require(b.Mode==Mode,"Unexpected mode.");
        bool control=b.Role=="baseline";int expectedExit=control?1:0;
        Require(control?b.Baseline is null:b.Baseline is not null,"Baseline-audit argument does not match the role.");
        Require(Text(b.Pin,"role")==b.Role&&Text(b.Pin,"base_commit")==BaseCommit&&
            Text(b.Pin,"required_source_commit")==SourceCommit(b.Role)&&Text(b.Pin,"required_source_tree")==SourceTree(b.Role),
            "Pinned role/source contract differs.");
        JsonObject record=OnlyRecord(b.Receipt);
        Require(Bool(b.Receipt,"passed")==!control&&Bool(record,"passed")==!control,"Runner acceptance is not the expected original outcome.");
        Require(Integer(b.Receipt,"memory_limit_mib")==2048&&Integer(b.Receipt,"sample_period_ms")==500,"Original sampled-memory bound changed.");
        Require(Text(record,"mode")==Mode&&Text(record,"report_mode")==Mode&&Integer(record,"deadline_seconds")==180,"Mode or deadline changed.");
        Require(record["exit_code"] is not null&&Integer(record,"exit_code")==expectedExit&&Integer(b.Outer,"runner_exit_code")==expectedExit,"Actual native or outer exit differs.");
        Require(Integer(b.Outer,"pre_guard_exit_code")==0&&Integer(b.Outer,"post_guard_exit_code")==0&&
            Integer(b.Outer,"source_check_exit_code")==0&&Integer(b.Outer,"compiled_check_exit_code")==0,
            "Before/after source or compiled identity verification failed.");
        foreach(string name in new[]{"native_joined","pipes_drained","preflight_passed","inputs_unchanged","after_guard_after_exit_and_drain"})
            Require(Bool(record,name),"Native lifecycle/input guard failed: "+name);
        Require(record["native_pid"] is not null&&Integer(record,"native_pid")>0,"No valid native process.");
        if(record["sampled_peak_private_bytes"] is not null)
            Require(Integer(record,"sampled_peak_private_bytes")>0&&Integer(record,"sampled_peak_private_bytes")<=ThroughputCapture.MemoryLimitBytes,"Sampled memory exceeded original2GiB limit.");
        DateTime start=Utc(record,"started_utc"),nativeEnd=Utc(record,"native_completed_utc"),end=Utc(record,"completed_utc");
        Require(nativeEnd>=start&&(nativeEnd-start).TotalSeconds<=180&&end>=nativeEnd,"Native time interval invalid or exceeds unchanged180s bound.");
        Require(b.Before.CapturedUtc<=start&&b.After.CapturedUtc>=nativeEnd,"Input snapshots do not bracket the completed native process.");
        Require(Utc(b.Outer,"started_utc")<=start&&Utc(b.Outer,"completed_utc")>=end,"Outer receipt does not bracket the runner.");
        string game=Text(b.Pin,"game_sha256"),runner=Text(b.Pin,"runner_sha256");
        Require(IsSha256(game)&&IsSha256(runner)&&IsSha256(Text(b.Pin,"validator_sha256"))&&
            Guid.TryParse(Text(b.Pin,"game_mvid"),out Guid pinnedMvid)&&pinnedMvid!=Guid.Empty,"Pinned PE/module identity is malformed.");
        Require(Text(b.Pin,"engine_sha256")==EngineHash,"Pinned engine differs.");
        Require(Text(record,"assembly_sha256")==game,"Runner identifies a different game PE.");
        Require(b.Before.ControllerSha256==runner&&b.After.ControllerSha256==runner,"Native input snapshots identify a different runner PE.");
        Require(b.Before.EngineSha256==EngineHash&&b.After.EngineSha256==EngineHash,"Native snapshots identify a different engine.");
        Require(!b.Before.OverridePresent&&!b.After.OverridePresent,"Unexpected override.cfg.");
        Require(b.Before.Errors.Count==0&&b.After.Errors.Count==0,"Native input capture has errors.");
        Require(b.Before.CompiledSourceCount==Integer(b.Pin,"compiled_source_count")&&
            b.After.CompiledSourceCount==b.Before.CompiledSourceCount&&b.Before.CompiledSourceCount>0,"Compiled source count differs.");
        Require(b.Before.Files.GetValueOrDefault(RuntimePath)==(control?BeforeRuntimeSha256:AfterRuntimeSha256)&&
            b.Before.Files.GetValueOrDefault(FixturePath)==FixtureSha256,"Pinned runtime or shared fixture bytes differ.");
        var pinFiles=b.Pin["files"]!.AsObject();
        foreach(var pair in b.Before.Files)
            Require(pinFiles[pair.Key]?.GetValue<string>()==pair.Value,"Before input differs from pinned bytes: "+pair.Key);
        foreach(var pair in pinFiles.Where(pair=>!pair.Key.StartsWith("tools/csharp-runner/",StringComparison.Ordinal)))
            Require(b.Before.Files.TryGetValue(pair.Key,out string? actual)&&actual==pair.Value!.GetValue<string>(),"Before input inventory is incomplete: "+pair.Key);
        Require(Integer(record,"guarded_files_before")==b.Before.Files.Count&&Integer(record,"guarded_files_after")==b.After.Files.Count,"Input inventory count mismatch.");
        var observed=new NativeCheckGuards.Observation(expectedExit,true,true,b.Stdout,b.Stderr,b.EngineLog);
        var recomputed=NativeCheckGuards.Validate(b.Before,b.After,game,observed);
        Require(JsonNode.DeepEquals(b.Guard,JsonSerializer.SerializeToNode(recomputed,ThroughputCapture.JsonOptions)),"Saved native guard differs from independent re-evaluation.");
        Require(recomputed.InputsUnchanged,"Native guarded inputs changed.");
        Require(recomputed.EnvironmentMessages.Length==0,"Unexpected environment exception diagnostic.");
        Require(Integer(record,"runtime_error_line_count")==recomputed.RuntimeErrorCount,"Saved runtime error count differs.");
        Require(JsonNode.DeepEquals(record["environment_messages"],JsonSerializer.SerializeToNode(recomputed.EnvironmentMessages)),"Environment exception inventory differs.");
        Require(Text(b.Semantic,"mode")==Mode&&Bool(b.Semantic,"passed")==!control,"Semantic mode/result differs.");
        long checks=Integer(b.Semantic,"checks");Require(checks>=282,"The preserved assertion prefix did not complete.");
        Require(Text(b.Semantic,"display_server")=="headless","Unexpected graphical display.");
        Require(b.Semantic["measurements"] is JsonObject measurements&&measurements.Count==0,"Unexpected rings measurement payload.");
        Require(Text(b.Semantic,"assembly_sha256")==game,"Semantic game PE differs.");
        var identity=b.Semantic["assembly_identity"]!.AsObject();
        Require(Text(identity,"sha256")==game&&Text(identity,"module_version_id")==Text(b.Pin,"game_mvid")&&
            Text(identity,"hash_status")=="On-disk PE module identity matches executed assembly","No matching executed-module identity.");
        DateTime semanticUtc=Utc(b.Semantic,"utc");
        Require(semanticUtc>=start.AddSeconds(-2)&&semanticUtc<=nativeEnd.AddSeconds(2)&&
            b.SemanticWriteUtc>=start.AddSeconds(-2)&&b.SemanticWriteUtc<=nativeEnd.AddSeconds(2),"Semantic report is not fresh within the actual native invocation.");
        var sources=b.Semantic["source_sha256"]!.AsObject();VerifySemanticSources(sources,b.Before);
        string commonSources=CommonSourcesDigest(sources);
        string[] successes=b.Stdout.Split('\n').Where(line=>line.StartsWith("C# ring checks passed:",StringComparison.Ordinal)).ToArray();
        if(control)
        {
            string error=Text(b.Semantic,"error");VerifyControlException(error,Text(b.Pin,"project"));
            Require(successes.Length==0,"A failing baseline emitted a successful rings marker.");
            Require(ErrorLines(b.Stdout).Length==0&&
                ErrorLines(b.Stderr).SequenceEqual(new[]{ExpectedDiagnostic})&&
                ErrorLines(b.EngineLog).SequenceEqual(new[]{ExpectedDiagnostic}),
                "Baseline diagnostics are not exactly the single declared assertion in stderr and engine log.");
            Require(NormalizeLines(b.Stderr).Contains("ERROR: "+NormalizeLines(error),StringComparison.Ordinal)&&
                NormalizeLines(b.EngineLog).Contains("ERROR: "+NormalizeLines(error),StringComparison.Ordinal),
                "Semantic exception and complete native error text differ.");
            Require(recomputed.RuntimeErrorCount==2&&!recomputed.Passed,"Expected baseline diagnostic failure was hidden.");
            string[] failures={"Godot exit code 1.","Native runtime diagnostics: "+ExpectedDiagnostic+"\n"+ExpectedDiagnostic};
            Require(recomputed.Failures.SequenceEqual(failures),"Native guard has an unexpected failure.");
        }
        else
        {
            Require(Text(b.Semantic,"error")=="","Candidate semantic error is not empty.");
            Require(recomputed.RuntimeErrorCount==0&&recomputed.Passed&&recomputed.Failures.Length==0,"Candidate native diagnostics are not clean.");
            Require(successes.SequenceEqual(new[]{"C# ring checks passed: "+checks.ToString(CultureInfo.InvariantCulture)}),"Candidate did not emit the complete rings success marker.");
            Require(b.Baseline is not null&&Bool(b.Baseline,"passed")&&!Bool(b.Baseline,"native_passed")&&
                Text(b.Baseline,"classification")=="expected_original_assertion_rejection","No validated failing baseline precedes candidate.");
            var baseline=b.Baseline!;
            Require(Text(baseline,"role")=="baseline"&&Text(baseline,"mode")==Mode&&
                Text(baseline,"required_source_commit")==BaselineCommit&&Text(baseline,"required_source_tree")==BaselineTree&&
                Text(baseline,"base_commit")==BaseCommit&&Text(baseline,"fixture_blob")==FixtureBlob&&
                Text(baseline,"runtime_blob")==RuntimeFiles[0].Before&&
                Text(baseline,"expected_assertion")==ExpectedAssertion&&Integer(baseline,"native_exit_code")==1&&
                Integer(baseline,"outer_exit_code")==1&&Integer(baseline,"runtime_error_line_count")==2,
                "Baseline adjudication belongs to a different control.");
            Require(checks>Integer(baseline,"checks"),"Candidate did not advance beyond the original failure.");
            Require(Text(baseline,"common_semantic_sources_sha256")==commonSources,"Common semantic source bytes differ between roles.");
            Require(Text(baseline,"game_sha256")!=game&&Text(baseline,"game_mvid")!=Text(b.Pin,"game_mvid"),
                "Candidate reused the baseline game identity.");
            Require(Utc(baseline,"native_completed_utc")<=start,"Candidate ran before the baseline completed.");
        }
        Require(Text(record,"failure").Trim()==string.Join("\n",recomputed.Failures),"Runner failed for an additional or different reason.");
        return new JsonObject{
            ["schema_version"]=1,["passed"]=true,["native_passed"]=!control,
            ["classification"]=control?"expected_original_assertion_rejection":"strict_candidate_native_pass",
            ["role"]=b.Role,["mode"]=Mode,["native_exit_code"]=expectedExit,["outer_exit_code"]=expectedExit,
            ["base_commit"]=BaseCommit,["required_source_commit"]=SourceCommit(b.Role),["required_source_tree"]=SourceTree(b.Role),
            ["fixture_blob"]=FixtureBlob,["runtime_blob"]=control?RuntimeFiles[0].Before:RuntimeFiles[0].After,
            ["expected_assertion"]=ExpectedAssertion,["checks"]=checks,["game_sha256"]=game,["game_mvid"]=Text(b.Pin,"game_mvid"),
            ["runner_sha256"]=runner,["engine_sha256"]=EngineHash,["runtime_error_line_count"]=recomputed.RuntimeErrorCount,
            ["runtime_error_examples"]=JsonSerializer.SerializeToNode(recomputed.RuntimeErrorExamples),
            ["common_semantic_sources_sha256"]=commonSources,["common_semantic_sources_count"]=sources.Count-1,
            ["native_started_utc"]=start.ToString("O"),["native_completed_utc"]=nativeEnd.ToString("O"),
            ["native_elapsed_ms"]=(nativeEnd-start).TotalMilliseconds,
            ["sampled_peak_private_bytes"]=record["sampled_peak_private_bytes"]?.DeepClone(),
            ["utc"]=DateTime.UtcNow.ToString("O"),
            ["scope"]="Offline evidence adjudication only. Baseline native1/semanticfalse/strict-guard failure is retained and recognized only at the one declared curvature assertion. Candidate must complete the unchanged full rings route with native0/semantictrue/clean guards. Actual source commits/trees are separately proven by workflow checks; pin constants are required identities, not a substitute for that proof. No rendering, whole-world appearance, performance or finalizer-crash resolution claim."};
    }

    internal static void VerifyPreservedCopies(string originalSemantic,string capturedSemantic,string originalReceipt,string archivedReceipt)
    {
        Require(Digest(originalSemantic)==Digest(capturedSemantic),"Archived semantic bytes differ from the actual latest report.");
        Require(Digest(archivedReceipt)==Digest(originalReceipt),"Archived runner receipt differs from the actual latest receipt.");
    }
    internal static string NormalizeLines(string text)=>text.Replace("\r\n","\n",StringComparison.Ordinal);
    internal static string[] ErrorLines(string text)=>NormalizeLines(text).Split('\n').Where(NativeCheckGuards.IsRuntimeError).ToArray();
    internal static void VerifyControlException(string text,string project)
    {
        string[] lines=NormalizeLines(text).Split('\n');
        var frames=new (string Method,string File)[]{
            ("PredatorIsle.Checks.MigrationChecks.Require","MigrationChecks.cs"),
            ("PredatorIsle.Checks.TerrainMaterialShapeChecks.CheckCanonicalCurvatureBoundary","TerrainMaterialShapeChecks.cs"),
            ("PredatorIsle.Checks.TerrainMaterialShapeChecks.CheckCurvatureSeams","TerrainMaterialShapeChecks.cs"),
            ("PredatorIsle.Checks.TerrainMaterialShapeChecks.Run","TerrainMaterialShapeChecks.cs"),
            ("PredatorIsle.Checks.TerrainDistantNormalChecks.Run","TerrainDistantNormalChecks.cs"),
            ("PredatorIsle.Checks.TerrainRingChecks.Run","TerrainRingChecks.cs"),
            ("PredatorIsle.Checks.MigrationChecks._Ready","MigrationChecks.cs")};
        Require(lines.Length==frames.Length+1&&lines[0]==ExpectedException,"Baseline exception is not the declared assertion/call chain.");
        for(int i=0;i<frames.Length;i++)
        {
            string frame=lines[i+1].Trim(),prefix="at "+frames[i].Method+"(";
            Require(frame.StartsWith(prefix,StringComparison.Ordinal),"Baseline exception call chain differs.");
            int close=frame.IndexOf(')',prefix.Length);
            Require(close>=prefix.Length,"Malformed baseline exception frame.");
            string location=frame[(close+1)..];
            if(location.Length==0)continue; // The same pinned method may have no portable-PDB location.
            string expected=" in "+Path.Combine(project,"tools","csharp",frames[i].File)+":line ";
            Require(location.StartsWith(expected,StringComparison.Ordinal)&&
                int.TryParse(location[expected.Length..],NumberStyles.None,CultureInfo.InvariantCulture,out int line)&&line>0,
                "Baseline exception source location differs.");
        }
    }
    internal static string CommonSourcesDigest(JsonObject sources)
    {
        var common=new SortedDictionary<string,string>(StringComparer.Ordinal);
        foreach(var item in sources)
            if(item.Key!="res://"+RuntimePath)common.Add(item.Key,item.Value!.GetValue<string>());
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(common)))).ToLowerInvariant();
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
