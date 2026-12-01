using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

internal static class CurvatureValidationChecks
{
    internal static int Run(string output)
    {
        int checks=0;var rows=new JsonArray();
        void Accept(string name,Program.Bundle input)
        {
            var result=Program.Evaluate(Parsed(input));
            Program.Require(Program.Bool(result,"passed")&&Program.Bool(result,"native_passed")==(input.Role=="candidate"),name);
            rows.Add(new JsonObject{["case"]=name,["expected"]="accepted_adjudication",["passed"]=true,
                ["native_passed"]=Program.Bool(result,"native_passed"),["classification"]=Program.Text(result,"classification")});checks++;
        }
        void RejectChanged(string name,Func<Program.Bundle,Program.Bundle> mutate,bool candidate,string reason)
        {
            var input=Parsed(mutate(Fixture(candidate)));string? failure=null;
            try{Program.Evaluate(input);}catch(InvalidOperationException error){failure=error.Message;}
            Program.Require(failure is not null&&failure.Contains(reason,StringComparison.Ordinal),
                "Control rejected for a different reason, or accepted: "+name+"; actual="+failure);
            rows.Add(new JsonObject{["case"]=name,["expected"]="rejected_evidence",["passed"]=true,["matched_reason"]=reason});checks++;
        }
        void Reject(string name,Action<Program.Bundle> mutate,string reason,bool candidate=false)=>
            RejectChanged(name,b=>{mutate(b);return b;},candidate,reason);

        Accept("original native1 and strict failure retained at only the declared assertion",Fixture(false));
        Accept("candidate native0 completes full rings after exact original failure",Fixture(true));
        foreach(string benign in new[]{"observed leaked references: 0","warning=false, leaked=0","WARNING: benign display observation"})
            Accept("unchanged scanner benign text: "+benign,Refresh(Fixture(false) with{Stdout=benign+"\n"}));

        Reject("baseline native0 is not an expected failing control",b=>Record(b)["exit_code"]=0,"Actual native or outer exit differs.");
        Reject("baseline native139 cannot satisfy a semantic report",b=>Record(b)["exit_code"]=139,"Actual native or outer exit differs.");
        Reject("baseline native134 cannot satisfy a semantic report",b=>Record(b)["exit_code"]=134,"Actual native or outer exit differs.");
        Reject("missing actual native exit",b=>Record(b)["exit_code"]=null,"Actual native or outer exit differs.");
        Reject("outer failure is not the expected exit1",b=>b.Outer["runner_exit_code"]=2,"Actual native or outer exit differs.");
        Reject("candidate native1 remains failure",b=>Record(b)["exit_code"]=1,"Actual native or outer exit differs.",true);
        Reject("candidate outer failure remains failure",b=>b.Outer["runner_exit_code"]=1,"Actual native or outer exit differs.",true);
        Reject("baseline runner incorrectly marked clean",b=>b.Receipt["passed"]=true,"Runner acceptance is not the expected original outcome.");
        Reject("baseline semantictrue is not the negative control",b=>b.Semantic["passed"]=true,"Semantic mode/result differs.");
        Reject("candidate failed semantic cannot pass",b=>b.Semantic["passed"]=false,"Semantic mode/result differs.",true);
        Reject("wrong semantic mode",b=>b.Semantic["mode"]="general","Semantic mode/result differs.");
        Reject("wrong report mapping",b=>Record(b)["report_mode"]="general","Mode or deadline changed.");
        Reject("longer watchdog",b=>Record(b)["deadline_seconds"]=360,"Mode or deadline changed.");
        Reject("larger memory allowance",b=>b.Receipt["memory_limit_mib"]=5120,"Original sampled-memory bound changed.");
        Reject("different sample interval",b=>b.Receipt["sample_period_ms"]=1000,"Original sampled-memory bound changed.");
        Reject("sampled private memory exceeds2GiB",b=>Record(b)["sampled_peak_private_bytes"]=ThroughputCapture.MemoryLimitBytes+1,
            "Sampled memory exceeded original2GiB limit.");
        Reject("nonpositive sampled memory",b=>Record(b)["sampled_peak_private_bytes"]=0,"Sampled memory exceeded original2GiB limit.");
        Reject("native time exceeds180seconds",b=>Record(b)["native_completed_utc"]=Start(false).AddSeconds(181).ToString("O"),
            "Native time interval invalid or exceeds unchanged180s bound.");
        Reject("native time reverses",b=>Record(b)["native_completed_utc"]=Start(false).AddSeconds(-1).ToString("O"),
            "Native time interval invalid or exceeds unchanged180s bound.");
        Reject("runner completes before native exit",b=>Record(b)["completed_utc"]=Start(false).ToString("O"),
            "Native time interval invalid or exceeds unchanged180s bound.");
        Reject("outer interval misses native/runner",b=>b.Outer["completed_utc"]=Start(false).ToString("O"),
            "Outer receipt does not bracket the runner.");
        Reject("missing native PID",b=>Record(b)["native_pid"]=null,"No valid native process.");
        foreach(string field in new[]{"native_joined","pipes_drained","preflight_passed","inputs_unchanged","after_guard_after_exit_and_drain"})
            Reject("false lifecycle/input flag: "+field,b=>Record(b)[field]=false,"Native lifecycle/input guard failed: "+field);
        foreach(string field in new[]{"pre_guard_exit_code","post_guard_exit_code","source_check_exit_code","compiled_check_exit_code"})
            Reject("failed external guard: "+field,b=>b.Outer[field]=1,"Before/after source or compiled identity verification failed.");

        Reject("semantic PE changed",b=>b.Semantic["assembly_sha256"]=new string('a',64),"Semantic game PE differs.");
        Reject("runner selected another PE",b=>Record(b)["assembly_sha256"]=new string('a',64),"Runner identifies a different game PE.");
        Reject("executed module MVID differs",b=>b.Semantic["assembly_identity"]!["module_version_id"]=Guid.Empty.ToString(),"No matching executed-module identity.");
        Reject("executed module SHA differs",b=>b.Semantic["assembly_identity"]!["sha256"]=new string('a',64),"No matching executed-module identity.");
        Reject("unmatched on-disk assembly claim",b=>b.Semantic["assembly_identity"]!["hash_status"]="unavailable","No matching executed-module identity.");
        Reject("malformed pinned module",b=>b.Pin["game_mvid"]="not-a-guid","Pinned PE/module identity is malformed.");
        Reject("empty pinned module",b=>b.Pin["game_mvid"]=Guid.Empty.ToString(),"Pinned PE/module identity is malformed.");
        Reject("wrong required role commit",b=>b.Pin["required_source_commit"]=Program.CandidateCommit,"Pinned role/source contract differs.");
        Reject("wrong common basis",b=>b.Pin["base_commit"]=new string('0',40),"Pinned role/source contract differs.");
        Reject("wrong required role tree",b=>b.Pin["required_source_tree"]=Program.CandidateTree,"Pinned role/source contract differs.");
        Reject("different engine snapshot",b=>b.After.EngineSha256=new string('e',64),"Native snapshots identify a different engine.");
        Reject("different runner snapshot",b=>b.After.ControllerSha256=new string('c',64),"Native input snapshots identify a different runner PE.");
        Reject("override appeared",b=>b.After.OverridePresent=true,"Unexpected override.cfg.");
        Reject("before capture error",b=>b.Before.Errors.Add("Unreadable input"),"Native input capture has errors.");
        Reject("after capture error",b=>b.After.Errors.Add("Unreadable input"),"Native input capture has errors.");
        Reject("compiled source count differs",b=>b.After.CompiledSourceCount++,"Compiled source count differs.");
        Reject("runtime bytes differ",b=>b.Before.Files[Program.RuntimePath]=new string('a',64),"Pinned runtime or shared fixture bytes differ.");
        Reject("fixture bytes differ",b=>b.Before.Files[Program.FixturePath]=new string('a',64),"Pinned runtime or shared fixture bytes differ.");
        Reject("before inventory loses file",b=>b.Before.Files.Remove("scripts/csharp/Example.cs"),"Before input inventory is incomplete:");
        Reject("before inventory contains unpinned file",b=>b.Before.Files.Add("scripts/csharp/Unexpected.cs",new string('c',64)),"Before input differs from pinned bytes:");
        Reject("guarded file count false",b=>Record(b)["guarded_files_after"]=0,"Input inventory count mismatch.");
        RejectChanged("actual after-input mutation",b=>{b.After.Files["scripts/csharp/Example.cs"]=new string('c',64);return Refresh(b);},false,"Native guarded inputs changed.");
        RejectChanged("actual game PE changed after native",b=>{b.After.Files[ThroughputCapture.AssemblyPath]=new string('e',64);return Refresh(b);},
            false,"Native guarded inputs changed.");
        Reject("before game PE differs from pin",b=>b.Before.Files[ThroughputCapture.AssemblyPath]=new string('e',64),"Before input differs from pinned bytes:");
        Reject("semantic source hash differs",b=>b.Semantic["source_sha256"]!["res://scripts/csharp/Example.cs"]=new string('c',64),"Semantic source hash differs:");
        Reject("semantic source inventory missing",b=>b.Semantic["source_sha256"]!.AsObject().Remove("res://scripts/csharp/Example.cs"),"Semantic source inventory count differs.");
        Reject("stale semantic UTC",b=>b.Semantic["utc"]="2000-01-01T00:00:00Z","Semantic report is not fresh");
        RejectChanged("stale archived semantic mtime",b=>b with{SemanticWriteUtc=DateTime.UnixEpoch},false,"Semantic report is not fresh");
        RejectChanged("before snapshot does not precede native",b=>b with{Before=Copy(b.Before,Start(false).AddSeconds(1))},false,"Input snapshots do not bracket");
        RejectChanged("after snapshot precedes native completion",b=>b with{After=Copy(b.After,Start(false))},false,"Input snapshots do not bracket");
        Reject("forged clean saved guard",b=>b.Guard["passed"]=true,"Saved native guard differs from independent re-evaluation.");
        Reject("saved error count differs",b=>Record(b)["runtime_error_line_count"]=0,"Saved runtime error count differs.");
        Reject("unrelated failure suffix",b=>Record(b)["failure"]=Program.Text(Record(b),"failure")+"\nCleanup failed.","Runner failed for an additional or different reason.");
        Reject("only short assertion prefix executed",b=>b.Semantic["checks"]=281,"The preserved assertion prefix did not complete.");
        Reject("graphical route instead of headless",b=>b.Semantic["display_server"]="X11","Unexpected graphical display.");
        Reject("invented rings measurements",b=>b.Semantic["measurements"]!["claimed_pass"]=true,"Unexpected rings measurement payload.");

        Reject("wrong assertion message",b=>b.Semantic["error"]=Program.Text(b.Semantic,"error").Replace(Program.ExpectedAssertion,"Another assertion",StringComparison.Ordinal),
            "Baseline exception is not the declared assertion/call chain.");
        Reject("different exception type",b=>b.Semantic["error"]=Program.Text(b.Semantic,"error").Replace("System.InvalidOperationException:","System.NullReferenceException:",StringComparison.Ordinal),
            "Baseline exception is not the declared assertion/call chain.");
        Reject("wrong failing fixture method",b=>b.Semantic["error"]=Program.Text(b.Semantic,"error").Replace(".CheckCanonicalCurvatureBoundary(",".CheckAbsentCurvature(",StringComparison.Ordinal),
            "Baseline exception call chain differs.");
        Reject("wrong source checkout in stack",b=>b.Semantic["error"]=Program.Text(b.Semantic,"error").Replace("/fixture/baseline/","/fixture/other/",StringComparison.Ordinal),
            "Baseline exception source location differs.");
        Reject("additional nested exception",b=>b.Semantic["error"]=Program.Text(b.Semantic,"error")+"\nSystem.Exception: additional",
            "Baseline exception is not the declared assertion/call chain.");
        RejectChanged("baseline includes a pass marker",b=>b with{Stdout="C# ring checks passed: 1000\n"},false,"A failing baseline emitted a successful rings marker.");
        RejectChanged("assertion appears only as narrative",b=>Refresh(b with{Stderr=Program.ExpectedException+"\n",EngineLog="Godot Engine v4.6.1\n"}),
            false,"Baseline diagnostics are not exactly");
        RejectChanged("missing stderr assertion",b=>Refresh(b with{Stderr=""}),false,"Baseline diagnostics are not exactly");
        RejectChanged("missing engine assertion",b=>Refresh(b with{EngineLog="Godot Engine v4.6.1\n"}),false,"Baseline diagnostics are not exactly");
        RejectChanged("repeated assertion is not one failure",b=>Refresh(b with{Stderr=b.Stderr+Program.ExpectedDiagnostic+"\n"}),false,"Baseline diagnostics are not exactly");
        RejectChanged("stdout error is additional",b=>Refresh(b with{Stdout=Program.ExpectedDiagnostic+"\n"}),false,"Baseline diagnostics are not exactly");
        RejectChanged("scanner header without full semantic trace",b=>Refresh(b with{Stderr=Program.ExpectedDiagnostic+"\n"}),false,"Semantic exception and complete native error text differ.");
        foreach(string diagnostic in new[]{
            "WARNING: 1 RID of type JoltShape3D was leaked.","WARNING: ObjectDB instances leaked at exit.",
            "WARNING: Resources still in use at exit.","ERROR: RenderingServer::get_singleton() is null.",
            "Unhandled exception. System.NullReferenceException","Handle is not initialized","Segmentation fault"})
            RejectChanged("additional native failure: "+diagnostic,b=>Refresh(b with{Stderr=b.Stderr+diagnostic+"\n"}),false,"Baseline diagnostics are not exactly");
        RejectChanged("certificate exception is not admitted by this finite component contract",
            b=>Refresh(b with{Stderr=b.Stderr+NativeCheckGuards.CertificateMessage+"\n"}),false,"Unexpected environment exception diagnostic.");
        RejectChanged("missing completed engine log",b=>Refresh(b with{EngineLog=""}),false,"Baseline diagnostics are not exactly");
        Reject("candidate semantic error despite passed bit",b=>b.Semantic["error"]=Program.ExpectedException,"Candidate semantic error is not empty.",true);
        RejectChanged("candidate native diagnostic despite pass bits",b=>Refresh(b with{Stderr="WARNING: 1 RID of type JoltShape3D was leaked.\n"}),
            true,"Candidate native diagnostics are not clean.");
        RejectChanged("candidate missing full-route marker",b=>b with{Stdout=""},true,"Candidate did not emit the complete rings success marker.");
        RejectChanged("candidate duplicate full-route marker",b=>b with{Stdout=b.Stdout+b.Stdout},true,"Candidate did not emit the complete rings success marker.");
        RejectChanged("candidate pass-marker count differs",b=>b with{Stdout="C# ring checks passed: 999\n"},true,"Candidate did not emit the complete rings success marker.");
        Reject("baseline audit rejected",b=>b.Baseline!["passed"]=false,"No validated failing baseline precedes candidate.",true);
        Reject("baseline audit hides original native failure",b=>b.Baseline!["native_passed"]=true,"No validated failing baseline precedes candidate.",true);
        Reject("baseline audit is for another fixture",b=>b.Baseline!["fixture_blob"]=new string('0',40),"Baseline adjudication belongs to a different control.",true);
        Reject("baseline audit loses actual exit1",b=>b.Baseline!["native_exit_code"]=0,"Baseline adjudication belongs to a different control.",true);
        Reject("baseline audit points at candidate source",b=>b.Baseline!["required_source_commit"]=Program.CandidateCommit,"Baseline adjudication belongs to a different control.",true);
        RejectChanged("candidate did not pass beyond original assertion",b=>{
            b.Semantic["checks"]=1000;return b with{Stdout="C# ring checks passed: 1000\n"};
        },true,"Candidate did not advance beyond the original failure.");
        RejectChanged("common source mutation across roles",b=>{
            const string key="scripts/csharp/Example.cs";string value=new('f',64);
            b.Before.Files[key]=value;b.After.Files[key]=value;b.Pin["files"]![key]=value;
            b.Semantic["source_sha256"]!["res://"+key]=value;return Refresh(b);
        },true,"Common semantic source bytes differ between roles.");
        Reject("candidate reuses baseline loaded identity",b=>{
            b.Baseline!["game_sha256"]=b.Pin["game_sha256"]!.DeepClone();b.Baseline!["game_mvid"]=b.Pin["game_mvid"]!.DeepClone();
        },"Candidate reused the baseline game identity.",true);
        Reject("candidate runs before baseline completion",b=>b.Baseline!["native_completed_utc"]=Start(true).AddSeconds(1).ToString("O"),
            "Candidate ran before the baseline completed.",true);
        Reject("multiple native records cannot satisfy one invocation",b=>b.Receipt["records"]!.AsArray().Add(Record(b).DeepClone()),
            "Exactly one runner mode is required per fresh process.");

        string directory=Path.Combine(Path.GetTempPath(),"curvature-evidence-checks-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            string semantic=Path.Combine(directory,"latest-semantic.json"),captured=Path.Combine(directory,"captured-semantic.json"),
                receipt=Path.Combine(directory,"latest-receipt.json"),archive=Path.Combine(directory,"archived-receipt.json");
            File.WriteAllText(semantic,"{\"passed\":false}");File.Copy(semantic,captured);
            File.WriteAllText(receipt,"{\"passed\":false,\"records\":[]}");File.Copy(receipt,archive);
            Program.VerifyPreservedCopies(semantic,captured,receipt,archive);
            rows.Add(new JsonObject{["case"]="identical original/captured file bytes",["expected"]="accepted_adjudication",["passed"]=true});checks++;
            File.WriteAllText(captured,"{\"passed\":true}");
            string? failure=null;try{Program.VerifyPreservedCopies(semantic,captured,receipt,archive);}
            catch(InvalidOperationException error){failure=error.Message;}
            Program.Require(failure=="Archived semantic bytes differ from the actual latest report.","Changed captured semantic bytes were not rejected.");
            rows.Add(new JsonObject{["case"]="changed captured semantic file bytes",["expected"]="rejected_evidence",["passed"]=true});checks++;
            File.Copy(semantic,captured,true);File.WriteAllText(archive,"{\"passed\":true,\"records\":[]}");
            failure=null;try{Program.VerifyPreservedCopies(semantic,captured,receipt,archive);}
            catch(InvalidOperationException error){failure=error.Message;}
            Program.Require(failure=="Archived runner receipt differs from the actual latest receipt.","Changed archived receipt bytes were not rejected.");
            rows.Add(new JsonObject{["case"]="changed archived native receipt bytes",["expected"]="rejected_evidence",["passed"]=true});checks++;
            File.WriteAllText(archive,"{\"passed\":false,\"passed\":true}");
            failure=null;try{Program.ReadObject(archive);}catch(InvalidOperationException error){failure=error.Message;}
            Program.Require(failure=="Duplicate JSON field: passed","Duplicate evidence keys were not rejected.");
            rows.Add(new JsonObject{["case"]="duplicate JSON evidence fields",["expected"]="rejected_evidence",["passed"]=true});checks++;
        }
        finally{Directory.Delete(directory,true);}

        var result=new JsonObject{["passed"]=true,["checks"]=checks,["cases"]=rows,
            ["scope"]="Pure C# offline evidence controls. Synthetic counts, times, hashes and exception frames do not establish a game/native pass, actual process cleanup, imported-file identity, GPU rendering, performance or the runtime fix. Every negative mutation is parsed as real JSON and must fail for its intended reason."};
        ThroughputCapture.SaveNew(output,result);Console.WriteLine("CURVATURE_VALIDATION_CHECKS "+result.ToJsonString());return 0;
    }

    private static JsonObject Record(Program.Bundle b)=>Program.OnlyRecord(b.Receipt);
    private static DateTime Start(bool candidate)=>DateTime.Parse("2026-12-01T00:00:00Z",CultureInfo.InvariantCulture,
        DateTimeStyles.RoundtripKind).AddSeconds(candidate?2:0);
    private static Program.Bundle Fixture(bool candidate)
    {
        string role=candidate?"candidate":"baseline",project="/fixture/"+role;
        DateTime start=Start(candidate);string game=new(candidate?'4':'1',64),runner=new('2',64),source=new('3',64);
        string mvid=candidate?"22345678-1234-5678-9abc-123456789abc":"12345678-1234-5678-9abc-123456789abc";
        var before=new ThroughputCapture.Snapshot{CapturedUtc=start.AddSeconds(-1),EngineSha256=Program.EngineHash,
            ControllerSha256=runner,OverridePresent=false,CompiledSourceCount=3};
        before.Files.Add(ThroughputCapture.AssemblyPath,game);
        before.Files.Add("scripts/csharp/Example.cs",source);
        before.Files.Add(Program.RuntimePath,candidate?Program.AfterRuntimeSha256:Program.BeforeRuntimeSha256);
        before.Files.Add(Program.FixturePath,Program.FixtureSha256);
        var after=Copy(before,start.AddSeconds(1));
        var files=new JsonObject();foreach(var pair in before.Files)files.Add(pair.Key,pair.Value);
        var pin=new JsonObject{["role"]=role,["project"]=project,["base_commit"]=Program.BaseCommit,
            ["required_source_commit"]=Program.SourceCommit(role),["required_source_tree"]=Program.SourceTree(role),
            ["game_sha256"]=game,["game_mvid"]=mvid,["runner_sha256"]=runner,["validator_sha256"]=new string('9',64),
            ["engine_sha256"]=Program.EngineHash,["compiled_source_count"]=3,["files"]=files};
        var sources=new JsonObject();foreach(var pair in before.Files.Where(pair=>pair.Key.EndsWith(".cs",StringComparison.Ordinal)))
            sources.Add("res://"+pair.Key,pair.Value);
        string error=candidate?"":ExceptionText(project);
        var semantic=new JsonObject{["mode"]=Program.Mode,["passed"]=candidate,["checks"]=candidate?2000:1000,
            ["utc"]=start.AddMilliseconds(300).ToString("O"),["assembly_sha256"]=game,
            ["assembly_identity"]=new JsonObject{["sha256"]=game,["module_version_id"]=mvid,
                ["hash_status"]="On-disk PE module identity matches executed assembly"},
            ["source_sha256"]=sources,["error"]=error,["display_server"]="headless",["measurements"]=new JsonObject()};
        var record=new JsonObject{["mode"]=Program.Mode,["report_mode"]=Program.Mode,["passed"]=candidate,["exit_code"]=candidate?0:1,
            ["deadline_seconds"]=180,["native_pid"]=candidate?124:123,["native_joined"]=true,["pipes_drained"]=true,["preflight_passed"]=true,
            ["inputs_unchanged"]=true,["after_guard_after_exit_and_drain"]=true,["runtime_error_line_count"]=candidate?0:2,
            ["sampled_peak_private_bytes"]=512L*1024*1024,["started_utc"]=start.ToString("O"),
            ["native_completed_utc"]=start.AddMilliseconds(500).ToString("O"),["completed_utc"]=start.AddSeconds(1).ToString("O"),
            ["assembly_sha256"]=game,["guarded_files_before"]=4,["guarded_files_after"]=4,
            ["failure"]="",["environment_messages"]=new JsonArray()};
        var receipt=new JsonObject{["passed"]=candidate,["memory_limit_mib"]=2048,["sample_period_ms"]=500,["records"]=new JsonArray(record)};
        var outer=new JsonObject{["runner_exit_code"]=candidate?0:1,["pre_guard_exit_code"]=0,["post_guard_exit_code"]=0,
            ["source_check_exit_code"]=0,["compiled_check_exit_code"]=0,["started_utc"]=start.AddSeconds(-2).ToString("O"),
            ["completed_utc"]=start.AddSeconds(2).ToString("O")};
        JsonObject? baseline=candidate?Program.Evaluate(Fixture(false)):null;
        return Refresh(Parsed(new Program.Bundle(role,Program.Mode,pin,receipt,outer,semantic,new JsonObject(),before,after,
            candidate?"C# ring checks passed: 2000\n":"",
            candidate?"":"ERROR: "+error+"\n   at: fixture (res://tools/csharp/MigrationChecks.cs:833)\n",
            "Godot Engine v4.6.1.stable.mono.official\n"+(candidate?"":"ERROR: "+error+"\n"),
            start.AddMilliseconds(300),baseline)));
    }
    private static string ExceptionText(string project)
    {
        var frames=new[]{
            ("PredatorIsle.Checks.MigrationChecks.Require(Boolean condition, String message)","MigrationChecks.cs",1015),
            ("PredatorIsle.Checks.TerrainMaterialShapeChecks.CheckCanonicalCurvatureBoundary(Action`2 require)","TerrainMaterialShapeChecks.cs",288),
            ("PredatorIsle.Checks.TerrainMaterialShapeChecks.CheckCurvatureSeams(Action`2 require)","TerrainMaterialShapeChecks.cs",115),
            ("PredatorIsle.Checks.TerrainMaterialShapeChecks.Run(Action`2 require)","TerrainMaterialShapeChecks.cs",66),
            ("PredatorIsle.Checks.TerrainDistantNormalChecks.Run(Action`2 require)","TerrainDistantNormalChecks.cs",13),
            ("PredatorIsle.Checks.TerrainRingChecks.Run(Action`2 require)","TerrainRingChecks.cs",38),
            ("PredatorIsle.Checks.MigrationChecks._Ready()","MigrationChecks.cs",559)};
        return Program.ExpectedException+"\n"+string.Join("\n",frames.Select(frame=>
            "   at "+frame.Item1+" in "+Path.Combine(project,"tools","csharp",frame.Item2)+":line "+frame.Item3));
    }
    private static ThroughputCapture.Snapshot Copy(ThroughputCapture.Snapshot input,DateTime utc)
    {
        var value=new ThroughputCapture.Snapshot{CapturedUtc=utc,EngineSha256=input.EngineSha256,
            ControllerSha256=input.ControllerSha256,OverridePresent=input.OverridePresent,CompiledSourceCount=input.CompiledSourceCount};
        foreach(var item in input.Files)value.Files.Add(item.Key,item.Value);value.Errors.AddRange(input.Errors);return value;
    }
    private static Program.Bundle Parsed(Program.Bundle input)
    {
        JsonObject Read(JsonObject value)=>JsonNode.Parse(value.ToJsonString())!.AsObject();
        return input with{Pin=Read(input.Pin),Receipt=Read(input.Receipt),Outer=Read(input.Outer),Semantic=Read(input.Semantic),
            Guard=Read(input.Guard),Baseline=input.Baseline is null?null:Read(input.Baseline)};
    }
    private static Program.Bundle Refresh(Program.Bundle input)
    {
        input=Parsed(input);var record=Record(input);
        var guard=NativeCheckGuards.Validate(input.Before,input.After,Program.Text(input.Pin,"game_sha256"),
            new(checked((int)Program.Integer(record,"exit_code")),Program.Bool(record,"native_joined"),Program.Bool(record,"pipes_drained"),
                input.Stdout,input.Stderr,input.EngineLog));
        record["environment_messages"]=JsonSerializer.SerializeToNode(guard.EnvironmentMessages);
        record["runtime_error_line_count"]=guard.RuntimeErrorCount;
        record["failure"]=guard.Failures.Length==0?"":" "+string.Join("\n",guard.Failures);
        return Parsed(input with{Guard=JsonNode.Parse(JsonSerializer.Serialize(guard,ThroughputCapture.JsonOptions))!.AsObject()});
    }
}
