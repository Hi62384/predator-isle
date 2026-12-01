using System.Text.Json;
using System.Text.Json.Nodes;

internal static class CliffStartupValidationChecks
{
    internal static int Run(string output)
    {
        int checks=0;
        var rows=new JsonArray();
        void Accept(string name,Program.Bundle input)
        {
            var result=Program.Evaluate(input);Program.Require(Program.Bool(result,"passed"),name);
            rows.Add(new JsonObject{["case"]=name,["expected"]="accepted_evidence",["passed"]=true,
                ["classification"]=Program.Text(result,"classification")});checks++;
        }
        void Reject(string name,Action<Program.Bundle> mutate,bool candidate=false,string mode=Program.StartupMode,
            string? expectedReason=null,bool synchronizeObservations=false)
        {
            var input=Fixture(candidate,mode);mutate(input);input=Parsed(input);
            if(synchronizeObservations)
                input=input with{Stdout="CLIFF_STARTUP_FALLBACK_OBSERVATIONS "+input.Semantic["measurements"]!.ToJsonString()+"\n"};
            string? failure=null;try{Program.Evaluate(input);}catch(InvalidOperationException error){failure=error.Message;}
            Program.Require(failure is not null,"Invalid evidence was accepted: "+name);
            if(expectedReason is not null)Program.Require(failure!.Contains(expectedReason,StringComparison.Ordinal),
                "Control failed for a different reason: "+name+"; actual="+failure);
            rows.Add(new JsonObject{["case"]=name,["expected"]="rejected_evidence",["passed"]=true});checks++;
        }
        Accept("complete original native1 remains expected rejection",Fixture(false));
        Accept("complete candidate native0 with identical layer hashes",Fixture(true));
        Accept("unchanged candidate cliff lifetime",Fixture(true,Program.LifetimeMode));
        Reject("baseline native0 is not the expected control",b=>Program.OnlyRecord(b.Receipt)["exit_code"]=0,expectedReason:"Actual native or outer exit differs.");
        Reject("native139 cannot satisfy a complete semantic",b=>Program.OnlyRecord(b.Receipt)["exit_code"]=139,expectedReason:"Actual native or outer exit differs.");
        Reject("outer failure differs from expected native1",b=>b.Outer["runner_exit_code"]=2);
        Reject("candidate native1 cannot pass",b=>Program.OnlyRecord(b.Receipt)["exit_code"]=1,true);
        Reject("candidate outer failure",b=>b.Outer["runner_exit_code"]=1,true);
        Reject("baseline semantictrue is not expected rejection",b=>b.Semantic["passed"]=true);
        Reject("incomplete functional cases",b=>b.Semantic["measurements"]!["functional_cases_passed"]=false);
        Reject("wrong baseline deferred observation",b=>b.Semantic["measurements"]!["saved_builtin_initial_fallback_deferred"]=true);
        Reject("wrong candidate cache observation",b=>b.Semantic["measurements"]!["saved_builtin_fallback_cache_absent_after_setup"]=false,true);
        Reject("missing one native layer comparison",b=>b.Semantic["measurements"]!["native_layer_comparisons"]=12,expectedReason:"Native layer count or renderer changed.");
        Reject("different renderer",b=>b.Semantic["measurements"]!["renderer"]="forward_plus");
        Reject("headless substituted for real Compatibility",b=>b.Semantic["display_server"]="headless");
        Reject("borrowed reference retained",b=>b.Semantic["measurements"]!["borrowed_texture_references_after"]![0]=7,expectedReason:"Borrowed source texture references are not balanced.");
        Reject("zero starting source reference",b=>b.Semantic["measurements"]!["borrowed_texture_references_before"]![0]=0);
        Reject("missing functional case",b=>b.Semantic["measurements"]!["cases"]!.AsArray().RemoveAt(7));
        Reject("functional assertion false",b=>b.Semantic["measurements"]!["cases"]![1]!["passed"]=false);
        Reject("three LOD materials are not four",b=>b.Semantic["measurements"]!["cases"]![0]!["lod_materials"]=3,expectedReason:"Saved startup did not exercise all four original LOD materials.");
        Reject("candidate changes canonical bytes",b=>{
            b.Semantic["measurements"]!["canonical_layer_sha256"]![0]=new string('f',64);
        },true,expectedReason:"Candidate canonical native layers changed.",synchronizeObservations:true);
        Reject("baseline evidence is itself rejected",b=>b.Baseline!["passed"]=false,true);
        Reject("candidate assertion count differs",b=>b.Semantic["checks"]=101,true,expectedReason:"Candidate executed a different assertion count.");
        Reject("semantic PE differs",b=>b.Semantic["assembly_sha256"]=new string('a',64));
        Reject("loaded module differs",b=>b.Semantic["assembly_identity"]!["module_version_id"]=Guid.Empty.ToString());
        Reject("semantic source differs",b=>b.Semantic["source_sha256"]!["res://scripts/csharp/Example.cs"]=new string('a',64));
        Reject("missing semantic source",b=>b.Semantic["source_sha256"]!.AsObject().Clear());
        Reject("stale semantic timestamp",b=>b.Semantic["utc"]="2000-01-01T00:00:00Z");
        Reject("additional native cleanup failure",b=>Program.OnlyRecord(b.Receipt)["failure"]=" Godot exit code 1. Owned native process did not join.");
        Reject("native process not joined",b=>Program.OnlyRecord(b.Receipt)["native_joined"]=false);
        Reject("native pipes not drained",b=>Program.OnlyRecord(b.Receipt)["pipes_drained"]=false);
        Reject("before guard failure",b=>b.Outer["pre_guard_exit_code"]=1);
        Reject("after guard failure",b=>b.Outer["post_guard_exit_code"]=1);
        Reject("post-source hash failure",b=>b.Outer["source_check_exit_code"]=1);
        Reject("post-compiled hash failure",b=>b.Outer["compiled_check_exit_code"]=1);
        Reject("native elapsed exceeds180seconds",b=>Program.OnlyRecord(b.Receipt)["native_completed_utc"]=DateTime.Parse("2026-12-01T00:00:00Z").AddSeconds(181).ToString("O"));
        Reject("larger memory allowance",b=>b.Receipt["memory_limit_mib"]=5120,expectedReason:"Original sampled-memory bound changed.");
        Reject("sampled private bytes exceed2GiB",b=>Program.OnlyRecord(b.Receipt)["sampled_peak_private_bytes"]=ThroughputCapture.MemoryLimitBytes+1,expectedReason:"Sampled memory exceeded original2GiB limit.");
        Reject("different runner PE",b=>b.Before.ControllerSha256=new string('c',64));
        Reject("after input changed",b=>b.After.Files["scripts/csharp/Example.cs"]=new string('c',64));
        Reject("saved guard result forged",b=>b.Guard["passed"]=true);
        Reject("wrong report mode",b=>b.Semantic["mode"]="general");
        Reject("another runner mode appended",b=>b.Receipt["records"]!.AsArray().Add(Program.OnlyRecord(b.Receipt).DeepClone()));
        Reject("initial fallback was already cached",b=>b.Semantic["measurements"]!["fallback_cached_before"]=true);
        Reject("lifetime observation collected",b=>b.Semantic["measurements"]!["observation_without_collection"]=false,true,Program.LifetimeMode);
        Reject("lifetime private wrappers retained",b=>b.Semantic["measurements"]!["native_collection_wrappers_retained"]=1,true,Program.LifetimeMode,expectedReason:"Unchanged cliff lifetime fixture failed or its observation was inconclusive.");
        foreach(string diagnostic in new[]{
            "WARNING: 1 RID of type JoltShape3D was leaked.",
            "WARNING: ObjectDB instances leaked at exit.",
            "ERROR: RenderingServer::get_singleton() is null.",
            "Unhandled exception. System.NullReferenceException"})
        {
            var original=Fixture(false);
            var changed=original with{Stderr=diagnostic};
            bool rejected=false;try{Program.Evaluate(changed);}catch(Exception){rejected=true;}
            Program.Require(rejected,"Runtime error/leak accepted: "+diagnostic);checks++;
            rows.Add(new JsonObject{["case"]=diagnostic,["expected"]="rejected_evidence",["passed"]=true});
        }
        foreach(string benign in new[]{"observed leaked references: 0","warning=false, leaked=0",NativeCheckGuards.CertificateMessage})
        {
            var input=Fixture(false) with{Stderr=benign};input=RefreshGuard(input);
            Accept("unchanged parser policy: "+benign,input);
        }
        var withoutLog=Fixture(false) with{EngineLog=""};
        bool missingRejected=false;try{Program.Evaluate(withoutLog);}catch(Exception){missingRejected=true;}
        Program.Require(missingRejected,"Missing engine log accepted.");checks++;
        rows.Add(new JsonObject{["case"]="missing completed engine log",["expected"]="rejected_evidence",["passed"]=true});
        var badStdout=Fixture(false) with{Stdout="No observations"};
        bool stdoutRejected=false;try{Program.Evaluate(badStdout);}catch(Exception){stdoutRejected=true;}
        Program.Require(stdoutRejected,"Missing native observations accepted.");checks++;
        rows.Add(new JsonObject{["case"]="missing native observation line",["expected"]="rejected_evidence",["passed"]=true});
        var result=new JsonObject{["passed"]=true,["checks"]=checks,["cases"]=rows,
            ["scope"]="Pure C# evidence controls. These do not launch Godot or prove actual process cleanup, graphics, source binding, performance or the runtime fix."};
        ThroughputCapture.SaveNew(output,result);Console.WriteLine("CLIFF_VALIDATION_CHECKS "+result.ToJsonString());return 0;
    }

    private static Program.Bundle Fixture(bool candidate,string mode=Program.StartupMode)
    {
        const string time="2026-12-01T00:00:00.0000000Z";
        DateTime start=DateTime.Parse(time,System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.RoundtripKind);
        string game=new('1',64),runner=new('2',64),source=new('3',64);
        string mvid="12345678-1234-5678-9abc-123456789abc";
        var before=new ThroughputCapture.Snapshot{CapturedUtc=start.AddSeconds(-1),EngineSha256=Program.EngineHash,
            ControllerSha256=runner,OverridePresent=false,CompiledSourceCount=1};
        before.Files.Add(ThroughputCapture.AssemblyPath,game);before.Files.Add("scripts/csharp/Example.cs",source);
        var after=new ThroughputCapture.Snapshot{CapturedUtc=start.AddSeconds(1),EngineSha256=Program.EngineHash,
            ControllerSha256=runner,OverridePresent=false,CompiledSourceCount=1};
        foreach(var pair in before.Files)after.Files.Add(pair.Key,pair.Value);
        var files=new JsonObject();foreach(var pair in before.Files)files.Add(pair.Key,pair.Value);
        var pin=new JsonObject{["role"]=candidate?"candidate":"baseline",["game_sha256"]=game,["game_mvid"]=mvid,["runner_sha256"]=runner,["files"]=files};
        var cases=new JsonArray();
        for(int i=0;i<Program.CaseNames.Length;i++)
            cases.Add(i==0?new JsonObject{["case"]=Program.CaseNames[i],["lod_materials"]=4,
                ["initial_fallback_deferred"]=candidate,["fallback_cache_absent_after_setup"]=candidate}:
                new JsonObject{["case"]=Program.CaseNames[i],["passed"]=true});
        var hashes=new JsonArray();for(int i=0;i<6;i++)hashes.Add(new string((char)('a'+i),64));
        var refs=new JsonArray();for(int i=0;i<6;i++)refs.Add(6L);
        JsonObject measurements=mode==Program.StartupMode?new(){
            ["fallback_cached_before"]=false,["functional_cases_passed"]=true,
            ["saved_builtin_initial_fallback_deferred"]=candidate,["saved_builtin_fallback_cache_absent_after_setup"]=candidate,
            ["native_layer_comparisons"]=13,["renderer"]="gl_compatibility",["cases"]=cases,["canonical_layer_sha256"]=hashes,
            ["borrowed_texture_references_before"]=refs,["borrowed_texture_references_after"]=refs.DeepClone()}:
            new(){["observation_without_collection"]=true,["texture_references_unchanged"]=true,["native_collection_wrappers_retained"]=0};
        string stdout=mode==Program.StartupMode?"CLIFF_STARTUP_FALLBACK_OBSERVATIONS "+measurements.ToJsonString()+"\n":"Cliff refresh lifetime passed=True.";
        var semantic=new JsonObject{
            ["mode"]=mode,["passed"]=candidate,["checks"]=100,["utc"]=start.AddMilliseconds(300).ToString("O"),
            ["assembly_sha256"]=game,["assembly_identity"]=new JsonObject{["sha256"]=game,["module_version_id"]=mvid,
                ["hash_status"]="On-disk PE module identity matches executed assembly"},
            ["source_sha256"]=new JsonObject{["res://scripts/csharp/Example.cs"]=source},
            ["error"]=candidate?"":Program.ExpectedControlError,["display_server"]="X11",["measurements"]=measurements};
        var record=new JsonObject{["mode"]=mode,["report_mode"]=mode,["passed"]=candidate,["exit_code"]=candidate?0:1,
            ["deadline_seconds"]=180,["native_pid"]=123,["native_joined"]=true,["pipes_drained"]=true,["preflight_passed"]=true,
            ["inputs_unchanged"]=true,["after_guard_after_exit_and_drain"]=true,["runtime_error_line_count"]=0,
            ["sampled_peak_private_bytes"]=512L*1024*1024,["started_utc"]=start.ToString("O"),
            ["native_completed_utc"]=start.AddMilliseconds(500).ToString("O"),["completed_utc"]=start.AddSeconds(1).ToString("O"),
            ["assembly_sha256"]=game,["guarded_files_before"]=2,["guarded_files_after"]=2,
            ["failure"]=candidate?"":" Godot exit code 1.",["environment_messages"]=new JsonArray()};
        var receipt=new JsonObject{["passed"]=candidate,["memory_limit_mib"]=2048,["sample_period_ms"]=500,["records"]=new JsonArray(record)};
        var outer=new JsonObject{["runner_exit_code"]=candidate?0:1,["pre_guard_exit_code"]=0,["post_guard_exit_code"]=0,
            ["source_check_exit_code"]=0,["compiled_check_exit_code"]=0,["started_utc"]=start.AddSeconds(-2).ToString("O"),
            ["completed_utc"]=start.AddSeconds(2).ToString("O")};
        JsonObject? baseline=candidate&&mode==Program.StartupMode?Program.Evaluate(Fixture(false)):null;
        // Parse a round trip just as the real reader does; synthetic JsonValues
        // should not introduce int-versus-long API differences.
        JsonObject Parsed(JsonObject value)=>JsonNode.Parse(value.ToJsonString())!.AsObject();
        var input=new Program.Bundle(candidate?"candidate":"baseline",mode,Parsed(pin),Parsed(receipt),Parsed(outer),Parsed(semantic),
            new JsonObject(),before,after,stdout,"","Godot Engine v4.6.1.stable.mono.official",start.AddMilliseconds(300),baseline is null?null:Parsed(baseline));
        return RefreshGuard(input);
    }
    private static Program.Bundle Parsed(Program.Bundle input)
    {
        JsonObject Read(JsonObject value)=>JsonNode.Parse(value.ToJsonString())!.AsObject();
        return input with{Pin=Read(input.Pin),Receipt=Read(input.Receipt),Outer=Read(input.Outer),
            Semantic=Read(input.Semantic),Guard=Read(input.Guard),
            Baseline=input.Baseline is null?null:Read(input.Baseline)};
    }
    private static Program.Bundle RefreshGuard(Program.Bundle input)
    {
        int code=input.Role=="baseline"?1:0;
        var guard=NativeCheckGuards.Validate(input.Before,input.After,Program.Text(input.Pin,"game_sha256"),
            new(code,true,true,input.Stdout,input.Stderr,input.EngineLog));
        var parsed=JsonNode.Parse(JsonSerializer.Serialize(guard,ThroughputCapture.JsonOptions))!.AsObject();
        Program.OnlyRecord(input.Receipt)["environment_messages"]=JsonSerializer.SerializeToNode(guard.EnvironmentMessages);
        return input with{Guard=parsed};
    }
}
