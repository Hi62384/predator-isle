using System.Text.Json.Nodes;
using PredatorIsle.Terrain;
using static CharacterizationPair;

// Pure controls for the separate diagnostic role/overlay/protocol binding.
// They supplement, and do not edit or replace, the original93/74/28 controls.
internal static class CharacterizationBindingChecks
{
    internal static int Run()
    {
        int checks=0;
        void Check(bool value,string text){checks++;Require(value,"Binding control: "+text);}
        void Reject(JsonObject original,Action<JsonObject> mutate,Action<JsonObject> validate,string name)
        {
            var value=Clone(original);mutate(value);value=Clone(value);bool rejected=false;
            try{validate(value);}catch(Exception){rejected=true;}
            Check(rejected,name);
        }
        var config=Read(Path.Combine(AppContext.BaseDirectory,"source-contract.json"));
        Check(ThroughputCapture.Digest(Path.Combine(AppContext.BaseDirectory,"source-contract.json"))==ContractSha256,"Exact approved contract bytes");
        ValidateContract(config);checks++;
        Reject(config,v=>v["diagnostic_contract"]="unknown",ValidateContract,"Unknown contract");
        Reject(config,v=>Obj(Obj(v,"roles"),"baseline")["revision"]=new string('0',40),ValidateContract,"Wrong original baseline");
        Reject(config,v=>v["native_limit_seconds"]=181,ValidateContract,"No expanded deadline");
        Reject(config,v=>v["native_private_memory_limit_bytes"]=3L*1024*1024*1024,ValidateContract,"No expanded memory");
        Reject(config,v=>Obj(v,"environment")[TerrainWorkCharacterization.EnvironmentName]="off",ValidateContract,"Pinned diagnostic environment");
        Reject(config,v=>Obj(v,"shared_inputs_sha256").Remove("project.godot"),ValidateContract,"Full shared configuration set");
        Reject(config,v=>Arr(v,"order")[0]!["role"]="candidate",ValidateContract,"Fixed baseline-first order");

        var roles=new JsonObject();
        foreach(string role in new[]{"baseline","candidate"})
        {
            var spec=Obj(Obj(config,"roles"),role);
            roles[role]=new JsonObject{["project"]="/fixture/"+role,["original_revision"]=Text(spec,"revision"),
                ["original_tree"]=Text(spec,"tree"),["approved_overlay"]=spec["overlay"]!.DeepClone()};
        }
        var commands=new JsonArray();
        foreach(var node in Arr(config,"order"))
        {
            var item=node!.AsObject();string role=Text(item,"role"),label=Text(item,"label");
            commands.Add(new JsonObject{["role"]=role,["label"]=label,["argv"]=new JsonArray(new[]{"/dotnet","/capture.dll","throughput-capture","--project","/fixture/"+role,"--label",label,"--output","/captures"}.Select(x=>(JsonNode?)JsonValue.Create(x)).ToArray())});
        }
        var plan=Clone(new JsonObject{["schema_version"]=1,["diagnostic_contract"]=Contract,["source_contract_sha256"]=ContractSha256,
            ["required_environment"]=config["environment"]!.DeepClone(),["roles"]=roles,["dotnet_path"]="/dotnet",["controller_path"]="/capture.dll",["output_directory"]="/captures",
            ["protocol"]=new JsonObject{["commands"]=commands,["native_deadline_seconds"]=180,["memory_limit_bytes"]=2147483648L}});
        void Plan(JsonObject value)=>ValidatePlanContract(value,config);
        Plan(plan);checks++;
        Reject(plan,v=>v["source_contract_sha256"]=new string('0',64),Plan,"Wrong source binding hash");
        Reject(plan,v=>Obj(v,"required_environment").Remove(TerrainWorkCharacterization.EnvironmentName),Plan,"Missing enable flag");
        Reject(plan,v=>Obj(Obj(v,"roles"),"candidate")["original_tree"]=new string('1',40),Plan,"Candidate tree identity");
        string stream="scripts/csharp/terrain/TerrainRingStream.cs";
        Reject(plan,v=>Obj(Obj(Obj(v,"roles"),"candidate"),"approved_overlay")[stream]!["sha256"]=new string('2',64),Plan,"Exact role overlay bytes");
        Reject(plan,v=>Arr(Obj(v,"protocol"),"commands").Add(Arr(Obj(v,"protocol"),"commands")[0]!.DeepClone()),Plan,"No third capture");
        Reject(plan,v=>Arr(Obj(v,"protocol"),"commands")[0]!["label"]="candidate-characterization-1",Plan,"No role swapping");
        Reject(plan,v=>Arr(Arr(Obj(v,"protocol"),"commands")[0]!.AsObject(),"argv").Add("--verbose"),Plan,"No native/control argument extension");
        Reject(plan,v=>Obj(v,"protocol")["native_deadline_seconds"]=181,Plan,"Plan deadline unchanged");
        Reject(plan,v=>Obj(v,"protocol")["memory_limit_bytes"]=3L*1024*1024*1024,Plan,"Plan memory unchanged");
        Reject(plan,v=>Arr(Arr(Obj(v,"protocol"),"commands")[0]!.AsObject(),"argv")[4]="/different",Plan,"Exact target project argument");

        var delta=Obj(config,"original_delta");var before=new Dictionary<string,string>(StringComparer.Ordinal);var after=new Dictionary<string,string>(StringComparer.Ordinal);
        foreach(var pair in delta){var item=pair.Value!.AsObject();if(item["before"] is not null)before[pair.Key]=Text(item,"before");if(item["after"] is not null)after[pair.Key]=Text(item,"after");}
        before["unchanged"]="same";after["unchanged"]="same";ValidateOriginalDelta(before,after,delta);checks++;
        var wrong=new Dictionary<string,string>(after){{"extra","unexpected"}};
        bool refused=false;try{ValidateOriginalDelta(before,wrong,delta);}catch(Exception){refused=true;}Check(refused,"No extra original code delta");
        wrong=new(after);wrong[stream]=new string('3',40);refused=false;
        try{ValidateOriginalDelta(before,wrong,delta);}catch(Exception){refused=true;}Check(refused,"Exact original runtime blobs");

        var native=Parse("""
        {"passed":true,"test_process":false,"native_joined":true,"pipes_drained":true,"inputs_unchanged":true,
        "native_exit_code":0,"native_pid":123,"kill_requested":false,"failures":[],"deadline_seconds":180,
        "memory_limit_bytes":2147483648,"memory_sample_period_ms":500,"native_elapsed_ms":20000,
        "sampled_peak_private_bytes":1000000000,"result_line_count":1,"runtime_error_line_count":0,
        "label":"baseline-characterization-1","project":"/fixture/baseline","attempted_executable":"/engine",
        "native_arguments":["--headless","--path","/fixture/baseline","--audio-driver","Dummy","--max-fps","60","res://tools/csharp/terrain_throughput_check.tscn","--","benchmark-label=baseline-characterization-1"]}
        """);
        void Native(JsonObject value)=>ValidateNativeFields(value,"baseline-characterization-1","/fixture/baseline","/engine");
        Native(native);checks++;
        foreach(string field in new[]{"passed","native_joined","pipes_drained","inputs_unchanged"})
            Reject(native,v=>v[field]=false,Native,"Required clean field "+field);
        foreach(string field in new[]{"test_process","kill_requested"})
            Reject(native,v=>v[field]=true,Native,"Rejected process flag "+field);
        Reject(native,v=>v["native_exit_code"]=139,Native,"Nonzero native after semantic result");
        Reject(native,v=>v["runtime_error_line_count"]=1,Native,"Warning/error receipt remains rejection");
        Reject(native,v=>Arr(v,"failures").Add("ObjectDB instances leaked"),Native,"Zero native plus cleanup failure");
        Reject(native,v=>v["sampled_peak_private_bytes"]=2147483649L,Native,"Original memory cap");
        Reject(native,v=>v["native_elapsed_ms"]=180001,Native,"Original elapsed cap");
        Reject(native,v=>v["native_elapsed_ms"]=0,Native,"No missing duration disguised as zero");
        Reject(native,v=>v["native_pid"]=0,Native,"Real owned native PID");
        Reject(native,v=>v["result_line_count"]=2,Native,"One fresh semantic result");
        Reject(native,v=>v["memory_sample_period_ms"]=1000,Native,"No sparser original memory sampling");
        Reject(native,v=>Arr(v,"native_arguments").Add("--verbose"),Native,"Exact unchanged native argument list");
        Reject(native,v=>v["project"]="/other",Native,"Same actual project");
        var exactLimit=Clone(native);exactLimit["native_elapsed_ms"]=180000;Native(Clone(exactLimit));checks++;

        var scenario=Parse("""{"distance_metres":420,"holes":0,"coverage_samples":10,"render_width_metres":60000,"initial_requested_tiles":312,"initial_active_tiles":312,"requested_tiles":299}""");
        ValidateScenario(scenario);checks++;
        Reject(scenario,v=>v["distance_metres"]=419,ValidateScenario,"Full route unchanged");
        Reject(scenario,v=>v["holes"]=1,ValidateScenario,"No physical holes");
        Reject(scenario,v=>v["coverage_samples"]=0,ValidateScenario,"Actual physical samples");
        Reject(scenario,v=>v["render_width_metres"]=50000,ValidateScenario,"Full saved width");
        Reject(scenario,v=>{v["initial_requested_tiles"]=299;v["initial_active_tiles"]=299;},ValidateScenario,"Existing repaired-role coverage floor");
        Reject(scenario,v=>v["initial_active_tiles"]=311,ValidateScenario,"Actual full initial coverage");
        Reject(scenario,v=>v["requested_tiles"]=0,ValidateScenario,"No empty final request");

        JsonObject Row(long sequence,string phase,bool exact)=>Parse(new JsonObject{
            ["schema_version"]=1,["diagnostic"]="transition-work-v1",["pid"]=123,["stream_id"]=1,["sequence"]=sequence,
            ["phase"]=phase,["elapsed_ms"]=sequence*500,["engine_microseconds"]=sequence*500000,["requested"]=299,
            ["bounds"]=new JsonObject{["snapshot_omissions"]=0,["publication_omissions"]=0,["maximum_snapshots"]=128,["maximum_publications"]=256,["maximum_worst_terrain"]=32},
            ["phases"]=new JsonObject{
                ["numerical_synchronous"]=new JsonObject{["calls"]=1,["cpu_samples"]=1,["cpu_unavailable"]=0,["allocation_samples"]=1,["allocation_unavailable"]=0,["invalid_wall_intervals"]=0,["wall_ms"]=10,["thread_cpu_ms"]=5,["allocated_bytes"]=100},
                ["publication_task"]=new JsonObject{["calls"]=1,["cpu_samples"]=1,["cpu_unavailable"]=0,["allocation_samples"]=1,["allocation_unavailable"]=0,["invalid_wall_intervals"]=0,["wall_ms"]=10,["thread_cpu_ms"]=5,["allocated_bytes"]=100}},
            ["cache_cumulative"]=new JsonObject{["exact_cache_counters_available"]=exact},
            ["publication_rows"]=new JsonArray(),["worst_terrain_rows"]=new JsonArray()}.ToJsonString());
        JsonObject[] observations={Row(1,"progress_query",false),Row(2,"progress_query",false),Row(3,"shutdown_after_joins",false)};
        ValidateObservations(observations,123,"baseline",scenario);checks++;
        void RejectRows(Action<JsonObject[]> mutate,string name)
        {var value=observations.Select(Clone).ToArray();mutate(value);value=value.Select(Clone).ToArray();bool rejected=false;try{ValidateObservations(value,123,"baseline",scenario);}catch(Exception){rejected=true;}Check(rejected,name);}
        RejectRows(v=>v[1]["pid"]=456,"Same owned native observation PID");
        RejectRows(v=>v[2]["phase"]="progress_query","Final join flush required");
        RejectRows(v=>Obj(v[1],"bounds")["snapshot_omissions"]=1,"No silently capped essential snapshot history");
        RejectRows(v=>Obj(v[1],"bounds")["publication_omissions"]=1,"No silently omitted publication rows");
        RejectRows(v=>Obj(Obj(v[1],"phases"),"publication_task")["cpu_samples"]=2,"CPU denominator preserved");
        RejectRows(v=>Obj(Obj(v[1],"phases"),"publication_task")["invalid_wall_intervals"]=1,"No reversed intervals");
        RejectRows(v=>v[1]["sequence"]=3,"Monotonic contiguous stream sequence");
        RejectRows(v=>v[1]["requested"]=300,"Final existing query tied to actual raw request");
        RejectRows(v=>Obj(v[1],"cache_cumulative")["exact_cache_counters_available"]=true,"No baseline exact-cache invention");
        var unsupported=observations.Select(Clone).ToArray();
        foreach(var value in unsupported){Obj(Obj(value,"phases"),"publication_task")["cpu_samples"]=0;Obj(Obj(value,"phases"),"publication_task")["cpu_unavailable"]=1;Obj(Obj(value,"phases"),"publication_task")["thread_cpu_ms"]=0;}
        ValidateObservations(unsupported.Select(Clone).ToArray(),123,"baseline",scenario);checks++;
        Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(new{passed=true,binding_checks=checks,
            scope="Pure source/overlay/protocol/native-receipt/observation schema controls. No real process lifecycle or performance claim; existing74 strict-controller process controls remain separate."}));
        return checks;
    }
    private static JsonObject Clone(JsonObject value)=>Parse(value.ToJsonString());
}
