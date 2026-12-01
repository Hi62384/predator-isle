using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using PredatorIsle.Terrain;

// Separate diagnostic binding. It does not call or change HostedBinding,
// the original93 controls, the original six allowances, or aggregation.
internal static class CharacterizationPair
{
    internal const string Contract="transition-work-characterization-v1";
    internal const string ContractSha256="bc4683a8b205749b6b4a9a524303e890f39120327349701fcb089d52ecdbb67b";
    private const string CaptureSource="tools/csharp-runner/ThroughputCapture.cs";
    private const string CaptureProgram="tools/csharp-runner/Program.cs";
    private const string BaselineProgramBlob="e8bde014a65e7eacbabc7061419012973e1776e9";
    private static JsonObject Config=>ReadExact(Path.Combine(AppContext.BaseDirectory,"source-contract.json"),ContractSha256);
    private static string OwnPath=>typeof(CharacterizationPair).Assembly.Location;
    private static readonly string[] Roles={"baseline","candidate"};
    private static readonly string[] NativeSuffixes={".log",".out.log",".err.log",".inputs-before.json",".inputs-after.json",".identity.json",".raw-result.json",".json"};

    internal static async Task<int> Main(string[] args)
    {
        await Task.CompletedTask;
        string? output=null;
        try
        {
            Require(args.Length>0,"Specify checks, apply, bind, preflight, validate-one, or finish.");
            object result;
            switch(args[0])
            {
                case "checks":
                    Require(args.Length==2,"checks REPORT");output=Path.GetFullPath(args[1]);
                    int count=CharacterizationBindingChecks.Run();
                    CharacterizationChecks.Run();
                    result=new{passed=true,binding_checks=count,measurement_checks_scope="See complete pure-check stdout",native_processes_launched=0};break;
                case "apply":
                    Require(args.Length==5,"apply OVERLAY_ROOT BASELINE CANDIDATE REPORT");output=Path.GetFullPath(args[4]);
                    result=Apply(Path.GetFullPath(args[1]),Path.GetFullPath(args[2]),Path.GetFullPath(args[3]));break;
                case "bind":
                    Require(args.Length==7,"bind APPLY_REPORT ENGINE CAPTURE_CONTROLLER DOTNET OUTPUT_DIRECTORY PLAN");output=Path.GetFullPath(args[6]);
                    result=Bind(Path.GetFullPath(args[1]),Path.GetFullPath(args[2]),Path.GetFullPath(args[3]),Path.GetFullPath(args[4]),Path.GetFullPath(args[5]));break;
                case "preflight":
                    Require(args.Length==3,"preflight PLAN REPORT");output=Path.GetFullPath(args[2]);
                    result=Preflight(ReadPlan(args[1]));break;
                case "validate-one":
                    Require(args.Length==4,"validate-one PLAN LABEL REPORT");output=Path.GetFullPath(args[3]);
                    result=ValidateOne(ReadPlan(args[1]),args[2],output+".observations.json");break;
                case "finish":
                    Require(args.Length==3,"finish PLAN REPORT");output=Path.GetFullPath(args[2]);
                    result=Finish(ReadPlan(args[1]));break;
                default:throw new ArgumentException("Unknown diagnostic command.");
            }
            ThroughputCapture.SaveNew(output!,result);
            Console.WriteLine("CHARACTERIZATION_BINDING "+JsonSerializer.Serialize(new{passed=true,command=args[0],report=output,sha256=ThroughputCapture.Digest(output!),scope="Diagnostic validation only; no performance allowance or promotion decision."}));
            return 0;
        }
        catch(Exception error)
        {
            if(output is not null&&!File.Exists(output))
                try{ThroughputCapture.SaveNew(output,new{passed=false,command=args.ElementAtOrDefault(0),error=error.ToString(),scope="No failure is converted into performance acceptance."});}
                catch(Exception save){Console.Error.WriteLine("Diagnostic failure report: "+save.Message);}
            Console.Error.WriteLine(error);return 1;
        }
    }

    private static object Apply(string overlayRoot,string baseline,string candidate)
    {
        JsonObject config=Config;ValidateContract(config);
        var paths=new Dictionary<string,string>{{"baseline",baseline},{"candidate",candidate}};
        var trees=new Dictionary<string,Dictionary<string,string>>();
        foreach(string role in Roles)trees[role]=Tree(paths[role],Obj(Obj(config,"roles"),role),allowOverlay:false);
        ValidateOriginalDelta(trees["baseline"],trees["candidate"],Obj(config,"original_delta"));
        var result=new JsonObject{
            ["passed"]=true,["diagnostic_contract"]=Contract,["source_contract_sha256"]=ContractSha256,
            ["native_processes_launched"]=0,["roles"]=new JsonObject(),["applied_utc"]=DateTimeOffset.UtcNow.ToString("O")};
        foreach(string role in Roles)
        {
            string project=paths[role];JsonObject spec=Obj(Obj(config,"roles"),role),overlay=Obj(spec,"overlay");
            ValidateSharedFiles(project,Obj(config,"shared_inputs_sha256"));
            Require(!File.Exists(Path.Combine(project,"override.cfg")),"override.cfg is not permitted.");
            foreach(var pair in overlay)
            {
                Require(SafeRelative(pair.Key),"Unsafe overlay target.");var entry=pair.Value!.AsObject();
                string relative=Text(entry,"source");Require(SafeRelative(relative),"Unsafe overlay source.");
                string source=Path.Combine(overlayRoot,relative),target=Path.Combine(project,pair.Key);
                Require(File.Exists(source)&&Regular(source),"Overlay source is not a regular file: "+relative);
                Require(ThroughputCapture.Digest(source)==Text(entry,"sha256")&&GitBlob(source)==Text(entry,"after_blob"),"Overlay bytes differ: "+relative);
                Require(new FileInfo(source).Length==Integer(entry,"bytes"),"Overlay byte count differs.");
                string? before=NullableText(entry,"before_blob");
                Require(before is null?!File.Exists(target):File.Exists(target)&&Regular(target)&&GitBlob(target)==before,"Original overlay target differs: "+pair.Key);
            }
            // All bytes/old targets are checked before this role is changed.
            foreach(var pair in overlay)
            {
                string relative=Text(pair.Value!.AsObject(),"source"),target=Path.Combine(project,pair.Key);
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.WriteAllBytes(target,File.ReadAllBytes(Path.Combine(overlayRoot,relative)));
            }
            VerifyOverlay(project,spec);
            Obj(result,"roles")[role]=new JsonObject{
                ["project"]=project,["original_revision"]=Text(spec,"revision"),["original_tree"]=Text(spec,"tree"),
                ["approved_overlay"]=overlay.DeepClone(),["tracked_original_map_sha256"]=MapHash(trees[role])};
        }
        return result;
    }

    private static JsonObject Bind(string applyPath,string engine,string capture,string dotnet,string output)
    {
        var config=Config;ValidateContract(config);
        var applied=Read(applyPath);Require(Bool(applied,"passed")&&Text(applied,"diagnostic_contract")==Contract&&Text(applied,"source_contract_sha256")==ContractSha256,"Apply receipt is not the reviewed diagnostic overlay.");
        Require(!File.Exists(output)&&!Directory.Exists(output),"Diagnostic output must be fresh.");
        Require(ThroughputCapture.Digest(engine)==Text(config,"engine_sha256"),"Engine bytes changed.");
        Require(File.Exists(capture)&&File.Exists(dotnet),"Missing actual controller/dotnet.");
        var rolePlans=new JsonObject();
        foreach(string role in Roles)
        {
            var actual=Obj(Obj(applied,"roles"),role);string project=Text(actual,"project");
            var spec=Obj(Obj(config,"roles"),role);var tracked=Tree(project,spec,allowOverlay:true);
            Require(MapHash(tracked)==Text(actual,"tracked_original_map_sha256"),"Original tree map differs from apply receipt.");
            VerifyOverlay(project,spec);ValidateSharedFiles(project,Obj(config,"shared_inputs_sha256"));
            Require(ThroughputCapture.Digest(Path.Combine(project,CaptureSource))==Text(config,"capture_source_sha256"),"Original strict capture source changed.");
            var snapshot=ThroughputCapture.CaptureInputs(new(project,"binding",output,engine));
            ValidateSnapshot(snapshot,config);ValidateInventory(project,snapshot,WithOverlay(tracked,Obj(spec,"overlay")));
            rolePlans[role]=new JsonObject{
                ["project"]=project,["original_revision"]=Text(spec,"revision"),["original_tree"]=Text(spec,"tree"),
                ["approved_overlay"]=Obj(spec,"overlay").DeepClone(),["tracked_original_map_sha256"]=MapHash(tracked),
                ["inputs"]=JsonSerializer.SerializeToNode(snapshot,ThroughputCapture.JsonOptions)};
        }
        string baseline=Text(Obj(rolePlans,"baseline"),"project");
        Require(GitBlob(Path.Combine(baseline,CaptureProgram))==BaselineProgramBlob,"Strict launcher source changed.");
        string expectedCapture=Path.GetFullPath(Path.Combine(baseline,"tools/csharp-runner/bin/Debug/net8.0/PredatorIsle.Checks.dll"));
        Require(capture==expectedCapture,"Use the compiled original baseline strict launcher.");
        var commands=new JsonArray();var order=Arr(config,"order");
        foreach(var item in order)
        {
            var entry=item!.AsObject();string role=Text(entry,"role"),label=Text(entry,"label");
            commands.Add(new JsonObject{["role"]=role,["label"]=label,["argv"]=JsonSerializer.SerializeToNode(new[]{
                dotnet,capture,"throughput-capture","--project",Text(Obj(rolePlans,role),"project"),"--label",label,"--output",output})});
        }
        return new JsonObject{
            ["schema_version"]=1,["diagnostic_contract"]=Contract,["source_contract_sha256"]=ContractSha256,
            ["created_utc"]=DateTimeOffset.UtcNow.ToString("O"),["apply_receipt"]=applyPath,["apply_receipt_sha256"]=ThroughputCapture.Digest(applyPath),
            ["validator_path"]=OwnPath,["validator_sha256"]=ThroughputCapture.Digest(OwnPath),
            ["dotnet_path"]=dotnet,["dotnet_sha256"]=ThroughputCapture.Digest(dotnet),
            ["engine_path"]=engine,["engine_sha256"]=ThroughputCapture.Digest(engine),
            ["controller_path"]=capture,["controller_sha256"]=ThroughputCapture.Digest(capture),
            ["output_directory"]=output,["transport_working_directory"]=baseline,
            ["required_environment"]=Obj(config,"environment").DeepClone(),
            ["roles"]=rolePlans,["protocol"]=new JsonObject{["commands"]=commands,["native_deadline_seconds"]=180,["memory_limit_bytes"]=2147483648L,
                ["order"]="exactly one baseline then one candidate; stop at first unclean outcome; no retries or warmups"},
            ["scope"]=Text(config,"scope"),
            ["identity_scope"]="Original Git identities plus explicit four-file diagnostic overlays. Compiled PEs and actual guarded files are frozen after applying overlays/build/import. These are not the unmodified d222/af0 performance samples. No loaded MVID is claimed."
        };
    }

    private static JsonObject ReadPlan(string path)
    {
        var plan=Read(path);ValidatePlanContract(plan,Config);
        plan["_plan_file"]=Path.GetFullPath(path);plan["_plan_sha256"]=ThroughputCapture.Digest(path);
        return plan;
    }
    internal static void ValidateContract(JsonObject config)
    {
        Require(Integer(config,"schema_version")==1&&Text(config,"diagnostic_contract")==Contract,"Unknown diagnostic contract.");
        Require(Text(Obj(Obj(config,"roles"),"baseline"),"revision")=="d222ebe6b6aa3db531c5f249e13c26a6a14044e6"&&
            Text(Obj(Obj(config,"roles"),"candidate"),"revision")=="af0afb981fc2652bcc3914bdfe13890a8fda025d","Original source roles changed.");
        Require(Integer(config,"native_limit_seconds")==180&&Integer(config,"native_private_memory_limit_bytes")==2147483648,"Native bounds changed.");
        Require(Text(Obj(config,"environment"),TerrainWorkCharacterization.EnvironmentName)==TerrainWorkCharacterization.EnvironmentValue,"Diagnostic enable value changed.");
        Require(Obj(config,"shared_inputs_sha256").Count==36&&Obj(config,"original_delta").Count==8,"Original source contract changed.");
        Require(Arr(config,"order").Count==2&&Text(Arr(config,"order")[0]!.AsObject(),"role")=="baseline"&&Text(Arr(config,"order")[1]!.AsObject(),"role")=="candidate","Diagnostic order changed.");
    }
    internal static void ValidatePlanContract(JsonObject plan,JsonObject config)
    {
        ValidateContract(config);
        Require(Integer(plan,"schema_version")==1&&Text(plan,"diagnostic_contract")==Contract&&Text(plan,"source_contract_sha256")==ContractSha256,"Plan contract differs.");
        Require(JsonNode.DeepEquals(plan["required_environment"],config["environment"]),"Diagnostic environment changed.");
        Require(Obj(plan,"roles").Count==2,"Diagnostic role count changed.");
        foreach(string role in Roles)
        {
            var actual=Obj(Obj(plan,"roles"),role);var spec=Obj(Obj(config,"roles"),role);
            Require(Text(actual,"original_revision")==Text(spec,"revision")&&Text(actual,"original_tree")==Text(spec,"tree"),"Original identity changed.");
            Require(JsonNode.DeepEquals(actual["approved_overlay"],spec["overlay"]),"Approved role overlay changed.");
        }
        Require(Integer(Obj(plan,"protocol"),"native_deadline_seconds")==180&&Integer(Obj(plan,"protocol"),"memory_limit_bytes")==2147483648,"Plan bounds changed.");
        var commands=Arr(Obj(plan,"protocol"),"commands");Require(commands.Count==2,"Only two diagnostic captures are authorized.");
        for(int i=0;i<commands.Count;i++)
        {
            var command=commands[i]!.AsObject();var intended=Arr(config,"order")[i]!.AsObject();
            string role=Text(intended,"role"),label=Text(intended,"label");
            Require(Text(command,"role")==role&&Text(command,"label")==label,"Capture role/order changed.");
            string[] expected={Text(plan,"dotnet_path"),Text(plan,"controller_path"),"throughput-capture","--project",
                Text(Obj(Obj(plan,"roles"),role),"project"),"--label",label,"--output",Text(plan,"output_directory")};
            Require(Arr(command,"argv").Select(node=>node!.GetValue<string>()).SequenceEqual(expected),"Strict controller arguments changed.");
        }
    }
    private static object Preflight(JsonObject plan)
    {
        var config=Config;ValidatePlanContract(plan,config);
        Require(ThroughputCapture.Digest(OwnPath)==Text(plan,"validator_sha256")&&OwnPath==Text(plan,"validator_path"),"Diagnostic validator changed.");
        foreach(string name in new[]{"dotnet","engine","controller"})
            Require(ThroughputCapture.Digest(Text(plan,name+"_path"))==Text(plan,name+"_sha256"),"Executable changed: "+name);
        Require(ThroughputCapture.Digest(Text(plan,"apply_receipt"))==Text(plan,"apply_receipt_sha256"),"Apply receipt changed.");
        foreach(var pair in Obj(config,"environment"))
            Require(Environment.GetEnvironmentVariable(pair.Key)==pair.Value!.GetValue<string>(),"Required diagnostic environment differs: "+pair.Key);
        foreach(var name in Arr(config,"forbidden_profiling_environment"))
            Require(string.IsNullOrEmpty(Environment.GetEnvironmentVariable(name!.GetValue<string>())),"Unapproved profiling/crash environment is present.");
        foreach(string role in Roles)
        {
            var expected=Obj(Obj(plan,"roles"),role);var spec=Obj(Obj(config,"roles"),role);string project=Text(expected,"project");
            var tracked=Tree(project,spec,allowOverlay:true);Require(MapHash(tracked)==Text(expected,"tracked_original_map_sha256"),"Pinned source tree changed.");
            VerifyOverlay(project,spec);ValidateSharedFiles(project,Obj(config,"shared_inputs_sha256"));
            var actual=ThroughputCapture.CaptureInputs(new(project,"preflight",Text(plan,"output_directory"),Text(plan,"engine_path")));
            ValidateSnapshot(actual,config);ValidateInventory(project,actual,WithOverlay(tracked,Obj(spec,"overlay")));
            Require(Map(Obj(Obj(expected,"inputs"),"files")).SequenceEqual(actual.Files),"Compiled/guarded role inputs changed: "+role);
            Require(actual.ControllerSha256==Text(plan,"validator_sha256"),"Snapshot controller identity changed.");
        }
        return new{passed=true,diagnostic_contract=Contract,plan_sha256=Text(plan,"_plan_sha256"),native_processes_launched=0,original_refs=new[]{"d222ebe6b6aa3db531c5f249e13c26a6a14044e6","af0afb981fc2652bcc3914bdfe13890a8fda025d"},observed_required_environment=Obj(config,"environment"),scope="Both instrumented trees/PEs and exact original fixture/configuration remain frozen."};
    }

    private static object ValidateOne(JsonObject plan,string label,string observationsPath)
    {
        var config=Config;ValidatePlanContract(plan,config);
        var command=Arr(Obj(plan,"protocol"),"commands").Select(node=>node!.AsObject()).Single(item=>Text(item,"label")==label);
        string role=Text(command,"role"),output=Text(plan,"output_directory"),prefix=Path.Combine(output,label);
        var expected=Obj(Obj(plan,"roles"),role);string project=Text(expected,"project");
        var receipt=Read(prefix+".receipt.json");var launcher=Read(Path.Combine(output,"launcher",label+".launcher.json"));
        Require(Integer(launcher,"exit_code")==0&&Bool(launcher,"owned_process_joined")&&launcher["exception"] is null&&Arr(launcher,"cleanup_errors").Count==0,"Outer controller was not cleanly joined.");
        Require(Text(launcher,"label")==label&&Text(launcher,"plan_sha256")==Text(plan,"_plan_sha256")&&Text(launcher,"receipt_sha256")==ThroughputCapture.Digest(prefix+".receipt.json"),"Outer/native receipt association differs.");
        Require(JsonNode.DeepEquals(launcher["argv"],command["argv"]),"Outer invocation changed.");
        foreach(string stream in new[]{"out","err"})
            Require(Text(launcher,stream+"_sha256")==ThroughputCapture.Digest(Path.Combine(output,"launcher",label+".controller."+stream+".log")),"Outer log changed.");
        ValidateNativeFields(receipt,label,project,Text(plan,"engine_path"));
        Require(Text(receipt,"controller_sha256")==Text(plan,"controller_sha256")&&Text(receipt,"engine_sha256")==Text(plan,"engine_sha256"),"Native/controller bytes differ.");
        var expectedFiles=Map(Obj(Obj(expected,"inputs"),"files"));
        Require(Text(receipt,"assembly_sha256")==expectedFiles[ThroughputCapture.AssemblyPath]&&Text(receipt,"fixture_sha256")==expectedFiles[ThroughputCapture.FixturePath],"Native target/fixture identity differs.");
        foreach(string suffix in NativeSuffixes)
        {
            string name=label+suffix;Require(Text(Obj(receipt,"artifact_sha256"),name)==ThroughputCapture.Digest(prefix+suffix),"Native artifact differs: "+name);
        }
        var before=Read(prefix+".inputs-before.json");var after=Read(prefix+".inputs-after.json");
        foreach(var snapshot in new[]{before,after})
        {
            Require(Arr(snapshot,"errors").Count==0&&!Bool(snapshot,"override_present"),"Capture snapshot is invalid.");
            Require(Text(snapshot,"controller_sha256")==Text(plan,"controller_sha256")&&Text(snapshot,"engine_sha256")==Text(plan,"engine_sha256"),"Capture snapshot executable changed.");
            Require(Map(Obj(snapshot,"files")).SequenceEqual(expectedFiles),"Actual capture source/config/PE inputs differ from the frozen diagnostic binding.");
        }
        Require(Time(launcher,"started_utc")<=Time(receipt,"started_utc")&&Time(receipt,"started_utc")<=Time(receipt,"native_started_utc")&&
            Time(receipt,"native_started_utc")<=Time(receipt,"native_completed_utc")&&Time(receipt,"native_completed_utc")<=Time(receipt,"completed_utc")&&
            Time(receipt,"completed_utc")<=Time(launcher,"completed_utc"),"Native receipt is stale or out of lifecycle order.");
        Require(Time(before,"captured_utc")>=Time(receipt,"started_utc")&&Time(before,"captured_utc")<=Time(receipt,"native_started_utc")&&
            Time(after,"captured_utc")>=Time(receipt,"native_completed_utc")&&Time(after,"captured_utc")<=Time(receipt,"completed_utc"),"Endpoint snapshots are not fresh.");
        string[] stdout=BoundedLines(prefix+".out.log"),stderr=BoundedLines(prefix+".err.log");
        var parsed=ThroughputCapture.ValidateOutput(stdout,stderr,label);
        Require(parsed.Failures.Length==0&&parsed.Row is not null&&parsed.ResultCount==1&&parsed.ErrorCount==0,"Independent unchanged native-output validation failed.");
        var raw=Read(prefix+".raw-result.json");Require(JsonNode.DeepEquals(raw,parsed.Row),"Raw result differs from the single owned stdout result.");
        ValidateScenario(raw);
        var accepted=Read(prefix+".json");var reduced=accepted.DeepClone().AsObject();
        reduced.Remove("run_identity");reduced.Remove("engine_exit_code");reduced.Remove("engine_log_sha256");
        Require(JsonNode.DeepEquals(raw,reduced)&&Integer(accepted,"engine_exit_code")==0,"Accepted result is not the original row plus controller identity.");
        Require(Text(accepted,"engine_log_sha256")==ThroughputCapture.Digest(prefix+".log"),"Accepted log identity differs.");
        var observations=stdout.Where(line=>line.StartsWith(TerrainWorkCharacterization.Prefix,StringComparison.Ordinal))
            .Select(line=>Parse(line[TerrainWorkCharacterization.Prefix.Length..])).ToArray();
        var summary=ValidateObservations(observations,Integer(receipt,"native_pid"),role,raw);
        ThroughputCapture.SaveNew(observationsPath,new{diagnostic_contract=Contract,label,role,pid=Integer(receipt,"native_pid"),observations,
            stdout_sha256=ThroughputCapture.Digest(prefix+".out.log"),scope="All bounded diagnostic records retained verbatim as JSON objects; inclusive scopes/unsupported counts are not reclassified as performance acceptance."});
        return new{passed=true,diagnostic_contract=Contract,label,role,original_revision=Text(expected,"original_revision"),
            original_tree=Text(expected,"original_tree"),approved_overlay=Obj(expected,"approved_overlay"),
            instrumented_assembly_sha256=Text(receipt,"assembly_sha256"),native_exit_code=0,outer_exit_code=0,
            receipt_sha256=ThroughputCapture.Digest(prefix+".receipt.json"),raw_result_sha256=ThroughputCapture.Digest(prefix+".raw-result.json"),
            observations_path=observationsPath,observations_sha256=ThroughputCapture.Digest(observationsPath),summary,
            raw_metrics=new{terrain_complete_ms=Number(raw,"terrain_complete_ms"),initial_complete_ms=Number(raw,"initial_complete_ms"),
                process_cpu_ms=Number(raw,"process_cpu_ms"),managed_process_allocated_bytes=Number(raw,"managed_process_allocated_bytes"),
                initial_requested_tiles=Number(raw,"initial_requested_tiles"),initial_active_tiles=Number(raw,"initial_active_tiles"),requested_tiles=Number(raw,"requested_tiles")},
            scope="One instrumented diagnostic sample; no medians, allowance decision, optimization acceptance or loaded-MVID claim."};
    }

    internal static void ValidateNativeFields(JsonObject receipt,string label,string project,string engine)
    {
        Require(Bool(receipt,"passed")&&!Bool(receipt,"test_process")&&Bool(receipt,"native_joined")&&Bool(receipt,"pipes_drained")&&Bool(receipt,"inputs_unchanged"),"Strict native receipt is not clean.");
        Require(Integer(receipt,"native_exit_code")==0&&Integer(receipt,"native_pid")>0&&!Bool(receipt,"kill_requested")&&Arr(receipt,"failures").Count==0,"Native process failed or was killed.");
        Require(Number(receipt,"deadline_seconds")==180&&Integer(receipt,"memory_limit_bytes")==2147483648L&&Integer(receipt,"memory_sample_period_ms")==500,"Native limits changed.");
        Require(Number(receipt,"native_elapsed_ms")>0&&Number(receipt,"native_elapsed_ms")<=180000,"Native elapsed bound failed.");
        Require(Number(receipt,"sampled_peak_private_bytes")>0&&Number(receipt,"sampled_peak_private_bytes")<=2147483648L,"Native sampled private bound failed.");
        Require(Integer(receipt,"result_line_count")==1&&Integer(receipt,"runtime_error_line_count")==0,"Native semantic/error counts failed.");
        Require(Text(receipt,"label")==label&&Text(receipt,"project")==project&&Text(receipt,"attempted_executable")==engine,"Native invocation association differs.");
        string[] arguments={"--headless","--path",project,"--audio-driver","Dummy","--max-fps","60","res://"+ThroughputCapture.ScenePath,"--","benchmark-label="+label};
        Require(Arr(receipt,"native_arguments").Select(node=>node!.GetValue<string>()).SequenceEqual(arguments),"Original native arguments changed.");
    }
    internal static void ValidateScenario(JsonObject row)
    {
        Require(Number(row,"distance_metres")==420&&Number(row,"holes")==0&&Number(row,"coverage_samples")>0,"Original physical-route gate failed.");
        Require(Number(row,"render_width_metres")==60000&&Number(row,"initial_requested_tiles")>=300&&
            Number(row,"initial_active_tiles")==Number(row,"initial_requested_tiles")&&Number(row,"requested_tiles")>0,"Original repaired-role ownership/width coverage changed.");
    }
    internal static object ValidateObservations(JsonObject[] rows,long pid,string role,JsonObject raw)
    {
        Require(rows.Length>1&&rows.Length<=TerrainWorkCharacterization.MaximumSnapshots*8,"Diagnostic record count absent or outside bound.");
        foreach(var row in rows)
        {
            Require(Integer(row,"schema_version")==1&&Text(row,"diagnostic")=="transition-work-v1"&&Integer(row,"pid")==pid&&row["incomplete"] is null,"Diagnostic identity/integrity failed.");
            Require(Number(row,"elapsed_ms")>=0&&Integer(row,"engine_microseconds")>=0,"Diagnostic clock context invalid.");
            var bounds=Obj(row,"bounds");Require(Integer(bounds,"snapshot_omissions")==0&&Integer(bounds,"publication_omissions")==0,"Diagnostic essential history was omitted.");
            Require(Integer(bounds,"maximum_snapshots")==128&&Integer(bounds,"maximum_publications")==256&&Integer(bounds,"maximum_worst_terrain")==32,"Diagnostic bounds changed.");
            foreach(var item in Obj(row,"phases"))
            {
                var metric=item.Value!.AsObject();long calls=Integer(metric,"calls");
                Require(calls>=0&&Integer(metric,"cpu_samples")+Integer(metric,"cpu_unavailable")==calls&&Integer(metric,"allocation_samples")+Integer(metric,"allocation_unavailable")==calls,"Diagnostic denominator mismatch.");
                Require(Integer(metric,"invalid_wall_intervals")==0&&Number(metric,"wall_ms")>=0&&Number(metric,"thread_cpu_ms")>=0&&Number(metric,"allocated_bytes")>=0,"Diagnostic invalid counter interval.");
            }
        }
        var groups=rows.GroupBy(row=>Integer(row,"stream_id")).ToArray();
        var main=groups.Where(group=>group.Any(row=>Text(row,"phase")=="progress_query")).ToArray();Require(main.Length==1,"Expected one queried production terrain stream.");
        JsonObject[] active=main[0].ToArray();long previous=0;double previousTime=-1;
        foreach(var row in active){Require(Integer(row,"sequence")==previous+1&&Number(row,"elapsed_ms")>=previousTime,"Diagnostic sequence/time changed.");previous=Integer(row,"sequence");previousTime=Number(row,"elapsed_ms");}
        Require(Text(active[^1],"phase")=="shutdown_after_joins"&&active.Count(row=>Text(row,"phase")=="shutdown_after_joins")==1,"Missing unique post-join flush.");
        var progress=active.Where(row=>Text(row,"phase")=="progress_query").ToArray();Require(progress.Length>1,"Missing in-workload progress.");
        JsonObject final=progress[^1];Require(Number(final,"requested")==Number(raw,"requested_tiles"),"Final existing progress query differs from raw requested owners.");
        Require(Obj(final,"phases").ContainsKey("numerical_synchronous")&&Obj(final,"phases").ContainsKey("publication_task"),"Required whole-work scopes are absent.");
        Require(Bool(Obj(final,"cache_cumulative"),"exact_cache_counters_available")==(role=="candidate"),"Role-specific exact-cache availability differs.");
        var last=active[^1];Require(Arr(last,"publication_rows").Count<=256&&Arr(last,"worst_terrain_rows").Count<=32,"Retained diagnostic histories exceed bounds.");
        return new{progress_rows=progress.Length,auxiliary_unqueried_streams=groups.Length-main.Length,stream_id=Integer(final,"stream_id"),
            last_in_workload=final,terminal_phase=Text(last,"phase"),terminal_publication_rows=Arr(last,"publication_rows").Count,
            terminal_worst_terrain_rows=Arr(last,"worst_terrain_rows").Count,
            scope="last_in_workload precedes the unchanged fixture result; terminal after-join records are preserved separately. Unsupported CPU/allocation remain explicit, not invented zeros. No elapsed interval is CPU."};
    }

    private static object Finish(JsonObject plan)
    {
        var output=Text(plan,"output_directory");var sequence=Read(Path.Combine(output,"sequence.json"));
        Require(Bool(sequence,"complete")&&!Bool(sequence,"stopped_on_failure")&&Arr(sequence,"not_started").Count==0&&Arr(sequence,"records").Count==2,"Diagnostic pair is incomplete/failed; no combined characterization.");
        var results=new List<JsonObject>();
        for(int i=0;i<2;i++)
        {
            var command=Arr(Obj(plan,"protocol"),"commands")[i]!.AsObject();string label=Text(command,"label");
            var item=Arr(sequence,"records")[i]!.AsObject();Require(Text(item,"label")==label&&Integer(item,"outer_exit_code")==0&&Integer(item,"native_exit_code")==0&&Integer(item,"offline_validation_exit")==0,"Sequence native order/outcome changed.");
            string validation=Path.Combine(output,"validation",label+".validation.json");var report=Read(validation);
            Require(Bool(report,"passed")&&Text(report,"label")==label,"Missing successful diagnostic validation.");
            results.Add(new JsonObject{["label"]=label,["role"]=Text(command,"role"),["validation_path"]=validation,["validation_sha256"]=ThroughputCapture.Digest(validation),
                ["receipt_sha256"]=ThroughputCapture.Digest(Path.Combine(output,label+".receipt.json")),["raw_result_sha256"]=ThroughputCapture.Digest(Path.Combine(output,label+".raw-result.json"))});
        }
        return new{passed=true,diagnostic_contract=Contract,plan_sha256=Text(plan,"_plan_sha256"),samples=results,
            comparison_statistics_computed=false,performance_allowances_evaluated=false,
            scope="Exactly one fixed baseline/candidate characterization pair. Original failed uninstrumented cohort and its six allowances are unchanged. No reruns, medians, acceptance or attribution by subtraction."};
    }

    private static void ValidateSnapshot(ThroughputCapture.Snapshot snapshot,JsonObject config)
    {Require(snapshot.Errors.Count==0&&!snapshot.OverridePresent,"Input snapshot invalid: "+string.Join("; ",snapshot.Errors));Require(snapshot.EngineSha256==Text(config,"engine_sha256"),"Snapshot engine differs.");}
    private static void ValidateSharedFiles(string project,JsonObject shared)
    {foreach(var pair in shared)Require(ThroughputCapture.Digest(Path.Combine(project,pair.Key))==pair.Value!.GetValue<string>(),"Shared fixture/configuration differs: "+pair.Key);}
    private static void VerifyOverlay(string project,JsonObject spec)
    {
        foreach(var pair in Obj(spec,"overlay")){var entry=pair.Value!.AsObject();string path=Path.Combine(project,pair.Key);Require(File.Exists(path)&&Regular(path)&&ThroughputCapture.Digest(path)==Text(entry,"sha256")&&GitBlob(path)==Text(entry,"after_blob"),"Approved overlay changed: "+pair.Key);}
    }
    private static Dictionary<string,string> WithOverlay(Dictionary<string,string> original,JsonObject overlay)
    {var result=new Dictionary<string,string>(original,StringComparer.Ordinal);foreach(var pair in overlay)result[pair.Key]=Text(pair.Value!.AsObject(),"after_blob");return result;}
    internal static void ValidateOriginalDelta(IReadOnlyDictionary<string,string> baseline,IReadOnlyDictionary<string,string> candidate,JsonObject expected)
    {
        var changed=baseline.Keys.Concat(candidate.Keys).Distinct(StringComparer.Ordinal).Where(path=>baseline.GetValueOrDefault(path)!=candidate.GetValueOrDefault(path)).ToArray();
        Require(changed.Length==expected.Count,"Original tracked delta changed.");
        foreach(string path in changed){Require(expected[path] is JsonObject,"Unexpected original changed path.");var entry=Obj(expected,path);Require(baseline.GetValueOrDefault(path)==NullableText(entry,"before")&&candidate.GetValueOrDefault(path)==NullableText(entry,"after"),"Original tracked blob delta differs: "+path);}
    }
    private static Dictionary<string,string> Tree(string project,JsonObject spec,bool allowOverlay)
    {
        Require(Metadata("git",project,"rev-parse","HEAD").Trim()==Text(spec,"revision")&&Metadata("git",project,"rev-parse","HEAD^{tree}").Trim()==Text(spec,"tree"),"Original Git identity changed.");
        string[] changed=Metadata("git",project,"diff","--name-only","HEAD","--").Split('\n',StringSplitOptions.RemoveEmptyEntries);
        string[] allowed=allowOverlay?Obj(spec,"overlay").Where(pair=>pair.Value!["before_blob"] is not null).Select(pair=>pair.Key).ToArray():Array.Empty<string>();
        Require(changed.OrderBy(x=>x,StringComparer.Ordinal).SequenceEqual(allowed.OrderBy(x=>x,StringComparer.Ordinal)),"Tracked edits differ from the approved overlay.");
        var result=new Dictionary<string,string>(StringComparer.Ordinal);
        foreach(string row in Metadata("git",project,"ls-tree","-r","-z","--full-tree","HEAD").Split('\0',StringSplitOptions.RemoveEmptyEntries))
        {
            int tab=row.IndexOf('\t');Require(tab>0,"Malformed tree record.");string[] fields=row[..tab].Split(' ');string path=row[(tab+1)..];
            Require(fields.Length==3&&fields[1]=="blob"&&SafeRelative(path)&&result.TryAdd(path,fields[2]),"Unsafe/duplicate/non-blob tracked entry.");
        }
        return result;
    }
    private static void ValidateInventory(string project,ThroughputCapture.Snapshot snapshot,IReadOnlyDictionary<string,string> expected)
    {
        int compile=0;
        foreach(var entry in snapshot.Files)
        {
            string path=entry.Key;if(path.StartsWith(".godot/mono/temp/bin/Debug/",StringComparison.Ordinal))continue;
            if(!expected.TryGetValue(path,out string? blob))
            {Require(path.EndsWith(".cs.uid",StringComparison.Ordinal)&&expected.ContainsKey(path[..^4]),"Unexpected untracked guarded file: "+path);continue;}
            Require(GitBlob(Path.Combine(project,path))==blob,"Guarded bytes differ from original+approved overlay: "+path);
            if(path.EndsWith(".cs",StringComparison.Ordinal)&&(path.StartsWith("scripts/csharp/",StringComparison.Ordinal)||path.StartsWith("tools/csharp/",StringComparison.Ordinal)))compile++;
        }
        Require(compile==snapshot.CompiledSourceCount,"Compile inventory contains an unapproved input.");
    }

    private static string Metadata(string executable,string directory,params string[] arguments)
    {
        using var process=new Process{StartInfo=new ProcessStartInfo(executable){WorkingDirectory=directory,UseShellExecute=false,RedirectStandardOutput=true,RedirectStandardError=true,CreateNoWindow=true}};
        foreach(string arg in arguments)process.StartInfo.ArgumentList.Add(arg);
        Require(process.Start(),"Metadata process did not start.");
        Task<string> stdout=process.StandardOutput.ReadToEndAsync(),stderr=process.StandardError.ReadToEndAsync();
        if(!process.WaitForExit(15000))
        {
            string failure="";try{process.Kill(entireProcessTree:true);}catch(Exception error){failure=error.Message;}
            bool joined=process.WaitForExit(10000),drained=Task.WhenAll(stdout,stderr).Wait(10000);
            throw new TimeoutException($"Metadata exceeded15s; joined={joined}; drained={drained}; kill={failure}");
        }
        Require(Task.WhenAll(stdout,stderr).Wait(10000),"Metadata pipes did not drain.");
        Require(stdout.Result.Length<=8*1024*1024&&stderr.Result.Length<=1024*1024,"Metadata output exceeds bound.");
        Require(process.ExitCode==0,"Metadata command failed: "+stderr.Result);return stdout.Result;
    }
    private static bool Regular(string path)=>(File.GetAttributes(path)&(FileAttributes.ReparsePoint|FileAttributes.Directory))==0;
    private static string GitBlob(string path)
    {
        using var file=File.OpenRead(path);using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA1);
        hash.AppendData(Encoding.UTF8.GetBytes("blob "+file.Length+"\0"));byte[] bytes=new byte[65536];int count;
        while((count=file.Read(bytes))!=0)hash.AppendData(bytes,0,count);return Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
    }
    private static string MapHash(IReadOnlyDictionary<string,string> map)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(map.OrderBy(pair=>pair.Key,StringComparer.Ordinal).ToDictionary(pair=>pair.Key,pair=>pair.Value))))).ToLowerInvariant();
    private static SortedDictionary<string,string> Map(JsonObject map){var result=new SortedDictionary<string,string>(StringComparer.Ordinal);foreach(var pair in map)result.Add(pair.Key,pair.Value!.GetValue<string>());return result;}
    internal static JsonObject Read(string path)
    {Require(File.Exists(path)&&Regular(path)&&new FileInfo(path).Length<=16L*1024*1024,"Missing/unsafe/oversized JSON: "+path);return Parse(File.ReadAllText(path));}
    private static JsonObject ReadExact(string path,string sha){Require(ThroughputCapture.Digest(path)==sha,"Pinned diagnostic source contract changed.");return Read(path);}
    internal static JsonObject Parse(string text)
    {using var doc=JsonDocument.Parse(text);Duplicates(doc.RootElement);return JsonNode.Parse(text)!.AsObject();}
    private static void Duplicates(JsonElement value)
    {if(value.ValueKind==JsonValueKind.Object){var names=new HashSet<string>(StringComparer.Ordinal);foreach(var item in value.EnumerateObject()){Require(names.Add(item.Name),"Duplicate JSON property.");Duplicates(item.Value);}}else if(value.ValueKind==JsonValueKind.Array)foreach(var item in value.EnumerateArray())Duplicates(item);}
    private static string[] BoundedLines(string path){Require(new FileInfo(path).Length<=64L*1024*1024,"Native log exceeds offline read bound; preserve it without accepting incomplete observations.");return File.ReadAllLines(path);}
    private static DateTimeOffset Time(JsonObject obj,string key)=>DateTimeOffset.Parse(Text(obj,key),CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal);
    private static bool SafeRelative(string value)=>value.Length>0&&!Path.IsPathRooted(value)&&!value.Contains('\\')&&value.Split('/').All(part=>part.Length>0&&part is not "." and not "..");
    internal static JsonObject Obj(JsonObject obj,string key)=>obj[key]!.AsObject();
    internal static JsonArray Arr(JsonObject obj,string key)=>obj[key]!.AsArray();
    internal static string Text(JsonObject obj,string key)=>obj[key]!.GetValue<string>();
    private static string? NullableText(JsonObject obj,string key)=>obj[key] is null?null:Text(obj,key);
    internal static long Integer(JsonObject obj,string key)=>obj[key]!.GetValue<long>();
    internal static double Number(JsonObject obj,string key){double value=obj[key]!.GetValue<double>();Require(double.IsFinite(value),"Nonfinite field: "+key);return value;}
    internal static bool Bool(JsonObject obj,string key)=>obj[key]!.GetValue<bool>();
    internal static void Require(bool value,string message){if(!value)throw new InvalidOperationException(message);}
}
