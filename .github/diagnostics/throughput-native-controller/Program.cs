using System.Diagnostics;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

internal static class Program
{
    private const string Historical="1ff1a3e442d60d494f7ef89961827d5c12ad5b9a";
    private const string Candidate="ed550658e3e44e44a0da7ded630e9eb74fcf1623";
    private const string Fixture="tools/csharp/TerrainThroughputCheck.cs";
    private const string Scene="tools/csharp/terrain_throughput_check.tscn";
    private const string FixtureHash="17328028636535855599711b86c149f80af6aac4c2cdc367faac493e11d17b6d";
    private const string SceneHash="6f27811bb35137a300202e11ba29e45421afd63d1771d8a3d6d53f791b9e66bd";
    private const string EngineHash="2c21d9b8dbaf3427201da3ef82e70affaa9267ef670ee39c99ce7105a415d9f1";
    private const string Prefix="THROUGHPUT_RESULT ";
    private static readonly string[] Labels={"baseline-1","candidate-1","candidate-2","baseline-2","baseline-3","candidate-3"};
    private static readonly Regex ErrorPattern=new(
        @"ERROR:|SCRIPT ERROR|Assertion failed|Parse Error|Unhandled exception|FATAL|Disposable not registered|Handle is not initialized|resources still in use|RID allocations?|leaked at exit|ObjectDB instances leaked|Segmentation fault|dumped core|WARNING[^\r\n]*(?:leak|still in use)",
        RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    private static readonly JsonSerializerOptions Pretty=new(){WriteIndented=true};

    private static int Main(string[] args)
    {
        Dictionary<string,string>? options=null;
        try
        {
            Require(args.Length>0,"Expected snapshot, validate or self-test.");
            options=Options(args.Skip(1).ToArray());
            JsonObject result=args[0] switch
            {
                "snapshot"=>SnapshotCommand(options),
                "validate"=>Validate(options),
                "self-test"=>SelfTest(),
                _=>throw new InvalidOperationException("Unknown controller command.")
            };
            Save(Get(options,"output"),result);
            return result["passed"]!.GetValue<bool>()?0:1;
        }
        catch(Exception error)
        {
            var failure=new JsonObject{["passed"]=false,["error"]=error.ToString()};
            if(options?.TryGetValue("output",out var output)==true)Save(output,failure);
            Console.Error.WriteLine(error);
            return 1;
        }
    }

    private static Dictionary<string,string> Options(string[] args)
    {
        Require(args.Length%2==0,"Options require explicit values.");
        var result=new Dictionary<string,string>(StringComparer.Ordinal);
        for(int i=0;i<args.Length;i+=2)
        {
            Require(args[i].StartsWith("--",StringComparison.Ordinal),"Expected named option.");
            Require(result.TryAdd(args[i][2..],args[i+1]),"Repeated option: "+args[i]);
        }
        return result;
    }
    private static string Get(IReadOnlyDictionary<string,string> options,string key)=>
        options.TryGetValue(key,out var value)?value:throw new InvalidOperationException("Missing --"+key);
    private static void Require(bool condition,string message)
    {if(!condition)throw new InvalidOperationException(message);}
    private static string Hash(string path)
    {using var file=File.OpenRead(path);return Convert.ToHexString(SHA256.HashData(file)).ToLowerInvariant();}
    private static string HashBytes(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    private static JsonObject FileIdentity(string path)=>new(){["bytes"]=new FileInfo(path).Length,["sha256"]=Hash(path)};
    private static JsonObject Read(string path)=>JsonNode.Parse(File.ReadAllText(path)) as JsonObject??
        throw new InvalidOperationException("Expected JSON object: "+path);
    private static void Save(string path,JsonObject value)
    {
        string full=Path.GetFullPath(path);Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllText(full+".tmp",value.ToJsonString(Pretty)+"\n",new UTF8Encoding(false));
        File.Move(full+".tmp",full,true);
    }
    private static string Text(JsonObject value,string key)=>value[key]?.GetValue<string>()??
        throw new InvalidOperationException("Missing string: "+key);
    private static string Git(string project,params string[] arguments)
    {
        var start=new ProcessStartInfo("git"){WorkingDirectory=project,RedirectStandardOutput=true,RedirectStandardError=true,UseShellExecute=false};
        foreach(string argument in arguments)start.ArgumentList.Add(argument);
        using var process=Process.Start(start)??throw new InvalidOperationException("Could not start git.");
        var output=process.StandardOutput.ReadToEndAsync();var error=process.StandardError.ReadToEndAsync();
        if(!process.WaitForExit(20000)){process.Kill(entireProcessTree:true);process.WaitForExit();throw new TimeoutException("Bounded git identity check timed out.");}
        string text=output.GetAwaiter().GetResult(),errors=error.GetAwaiter().GetResult();
        Require(process.ExitCode==0,"Git identity check failed: "+errors);
        return text.TrimEnd('\r','\n');
    }
    private static bool Guarded(string path)=>
        path.StartsWith("scripts/",StringComparison.Ordinal)||path.StartsWith("tools/csharp/",StringComparison.Ordinal)||
        path.StartsWith("config/",StringComparison.Ordinal)||path.StartsWith("scenes/",StringComparison.Ordinal)||
        path.StartsWith("shaders/",StringComparison.Ordinal)||path.StartsWith("data/caves/",StringComparison.Ordinal)||
        path is "project.godot" or "global.json" or "PredatorIsle.csproj" or "Directory.Build.props" or "Directory.Build.targets" or "NuGet.Config" or "nuget.config";
    private static void CheckOverlay(string role,IEnumerable<string> changed,string fixture,string scene)
    {
        Require(role is "baseline" or "candidate","Unknown exact target role.");
        Require(fixture==FixtureHash&&scene==SceneHash,"The fixed ed550 throughput fixture/scene changed.");
        foreach(string path in changed)
            Require(role=="baseline"&&(path==Fixture||path==Scene),"Unexpected tracked input modification: "+path);
    }
    private static JsonObject PeIdentity(string path)
    {
        using var stream=File.OpenRead(path);using var pe=new PEReader(stream);
        var metadata=pe.GetMetadataReader();Guid mvid=metadata.GetGuid(metadata.GetModuleDefinition().Mvid);
        Require(mvid!=Guid.Empty,"Empty PE module identity.");
        var result=FileIdentity(path);result["module_version_id"]=mvid.ToString();
        result["scope"]="On-disk PE metadata only. The unchanged throughput scene does not report a loaded managed module identity.";
        return result;
    }
    private static JsonObject Snapshot(IReadOnlyDictionary<string,string> options)
    {
        string project=Path.GetFullPath(Get(options,"project")),engine=Path.GetFullPath(Get(options,"engine")),role=Get(options,"role");
        Require(role is "baseline" or "candidate","Unknown exact target role.");
        string expected=role=="baseline"?Historical:Candidate,head=Git(project,"rev-parse","HEAD");
        Require(head==expected,"Target is not the exact approved revision.");
        Require(!File.Exists(Path.Combine(project,"override.cfg")),"Unexpected runtime override.cfg.");
        string[] changed=Git(project,"diff","--name-only","-z","HEAD","--").Split('\0',StringSplitOptions.RemoveEmptyEntries);
        CheckOverlay(role,changed,Hash(Path.Combine(project,Fixture)),Hash(Path.Combine(project,Scene)));
        string[] tracked=Git(project,"ls-files","-z").Split('\0',StringSplitOptions.RemoveEmptyEntries);
        string[] untracked=Git(project,"ls-files","--others","--exclude-standard","-z").Split('\0',StringSplitOptions.RemoveEmptyEntries);
        // Import-generated UID sidecars do not change compiled/input bytes.
        Require(!untracked.Any(p=>Guarded(p)&&!p.EndsWith(".uid",StringComparison.Ordinal)),"Unexpected untracked runtime/source input.");
        string pePath=Path.Combine(project,".godot/mono/temp/bin/Debug/PredatorIsle.dll");
        string pdbPath=Path.ChangeExtension(pePath,".pdb");
        Require(File.Exists(pePath)&&File.Exists(pdbPath),"Compile the exact target before capture.");
        var files=new SortedDictionary<string,JsonObject>(StringComparer.Ordinal);
        foreach(string path in tracked.Where(Guarded).OrderBy(p=>p,StringComparer.Ordinal))
        {
            string file=Path.Combine(project,path);Require(File.Exists(file),"Missing tracked input: "+path);
            files[path]=FileIdentity(file);
            if(path.EndsWith(".cs",StringComparison.Ordinal))
                Require(File.GetLastWriteTimeUtc(file)<=File.GetLastWriteTimeUtc(pePath),"Compiled PE is older than C# source: "+path);
        }
        Require(Hash(engine)==EngineHash,"Godot executable differs from the pinned official4.6.1 binary.");
        string compact=JsonSerializer.Serialize(files);
        return new JsonObject
        {
            ["role"]=role,["head"]=head,["tree"]=Git(project,"rev-parse","HEAD^{tree}"),
            ["permitted_fixture_overlay"]=role=="baseline",
            ["tracked_modified_paths"]=JsonSerializer.SerializeToNode(changed),
            ["assembly"]=PeIdentity(pePath),["pdb"]=FileIdentity(pdbPath),["engine"]=FileIdentity(engine),
            ["guarded_files"]=JsonSerializer.SerializeToNode(files),["guarded_file_count"]=files.Count,
            ["guarded_files_sha256"]=HashBytes(Encoding.UTF8.GetBytes(compact)),
            ["guard_scope"]="All tracked scripts, tools/csharp, config, scenes, shaders, data/caves and project/global/csproj inputs. Git rejects every other tracked change. Imported caches and unrelated untracked data outputs are not content-manifested."
        };
    }
    private static JsonObject SnapshotCommand(IReadOnlyDictionary<string,string> options)
    {
        var identity=Snapshot(options);var result=new JsonObject{["passed"]=true,["identity"]=identity};
        if(options.TryGetValue("expected",out var expectedPath))
        {
            var expected=Read(expectedPath);
            Require(expected["passed"]?.GetValue<bool>()==true&&JsonNode.DeepEquals(expected["identity"],identity),
                "Prelaunch target differs from its original compiled/input identity.");
            result["expected_file"]=FileIdentity(expectedPath);
        }
        return result;
    }

    private static JsonObject CheckResult(string text,string label)
    {
        Require(Labels.Contains(label,StringComparer.Ordinal),"Unknown six-sequence label.");
        string[] lines=text.Split('\n').Select(line=>line.TrimEnd('\r')).Where(line=>line.StartsWith(Prefix,StringComparison.Ordinal)).ToArray();
        Require(lines.Length==1,"Expected exactly one fresh THROUGHPUT_RESULT.");
        string payload=lines[0][Prefix.Length..];var row=JsonNode.Parse(payload) as JsonObject??throw new InvalidOperationException("Throughput result is not an object.");
        Require(Text(row,"label")==label,"Throughput result label mismatch.");
        Require(Number(row,"holes")==0&&Number(row,"coverage_samples")>0&&Number(row,"distance_metres")==420,
            "Existing full-route/coverage check failed.");
        foreach(string key in new[]{"first_visible_ms","terrain_complete_ms","initial_complete_ms","cave_discovery_ms","streaming_p95_ms","streaming_p99_ms"})
            Require(Number(row,key)>=0,"Invalid existing throughput metric: "+key);
        return new JsonObject{["raw_result_sha256"]=HashBytes(Encoding.UTF8.GetBytes(payload)),["result"]=row};
    }
    private static double Number(JsonObject row,string key)
    {
        Require(row[key] is JsonValue value&&value.TryGetValue<double>(out double number)&&double.IsFinite(number),"Missing/nonfinite numeric metric: "+key);
        return row[key]!.GetValue<double>();
    }
    private static void CheckNative(JsonObject capture)
    {
        Require(capture["gdb_exit_code"]?.GetValue<int>()==0,"Debugger returned nonzero or did not finish.");
        Require(capture["actual_inferior_exit_code"]?.GetValue<int>()==0&&capture["actual_inferior_exit_signal"] is null,"Inferior did not exit normally with0.");
        Require(Text(capture,"incomplete_reason")==""&&capture["cleanup_complete"]?.GetValue<bool>()==true,"Native capture is incomplete.");
        Require(capture["timed_out"]?.GetValue<bool>()==false&&capture["memory_limit_exceeded"]?.GetValue<bool>()==false,
            "Capture exceeded a diagnostic bound.");
        Require(Number(capture,"wall_seconds")>=0&&Number(capture,"wall_seconds")<=180&&
            Number(capture,"sampled_peak_tree_private_bytes")>=0&&Number(capture,"sampled_peak_tree_private_bytes")<=2048L*1024*1024,
            "Recorded elapsed/private-memory bound exceeded.");
        Require(capture["observed_godot_pids"] is JsonArray pids&&pids.Count>0,"No owned Godot inferior was observed.");
    }
    private static JsonObject Validate(IReadOnlyDictionary<string,string> options)
    {
        string beforePath=Get(options,"before"),capturePath=Get(options,"capture"),label=Get(options,"label"),role=Get(options,"role");
        var errors=new List<string>();var report=new JsonObject{["label"]=label,["before_file"]=FileIdentity(beforePath),["capture_file"]=FileIdentity(capturePath)};
        var capture=Read(capturePath);var before=Read(beforePath);
        try
        {
            Require(before["passed"]?.GetValue<bool>()==true,"Initial identity did not pass.");
            var after=Snapshot(options);report["input_identity_after"]=after;
            bool unchanged=JsonNode.DeepEquals(before["identity"],after);report["inputs_unchanged"]=unchanged;
            Require(unchanged,"A source, fixture, PE, PDB, engine or configuration input changed during capture.");
        }
        catch(Exception error){errors.Add("Post-capture input guard: "+error.Message);}
        string log=Text(capture,"gdb_and_child_log"),engineLog=Text(capture,"engine_log");
        try
        {
            Require(Labels.Contains(label,StringComparer.Ordinal)&&label.StartsWith(role+"-",StringComparison.Ordinal),"Label/target role mismatch.");
            Require(Text(capture,"label")==label&&Text(capture,"role")==role,"Capture receipt belongs to another target.");
            string text=File.ReadAllText(log);report["gdb_and_child_log"]=FileIdentity(log);
            Require(File.Exists(engineLog)&&new FileInfo(engineLog).Length>0,"No fresh engine log.");
            string engineText=File.ReadAllText(engineLog);report["engine_log"]=FileIdentity(engineLog);
            var actual=CheckResult(text,label);var engineResult=CheckResult(engineText,label);
            Require(JsonNode.DeepEquals(actual,engineResult),"Engine and debugger output disagree on the full result.");
            report["throughput"]=actual;
            // Preserve a complete raw result even when teardown subsequently
            // crashes. It never overrides the following native exit checks.
            report["semantic_result_passed"]=true;
            CheckNative(capture);
        }
        catch(Exception error){errors.Add("Native/result validation: "+error.Message);}
        var errorRows=new JsonArray();int errorCount=0;
        foreach(string path in new[]{log,engineLog})
        {
            if(!File.Exists(path)){errors.Add("Missing captured log: "+path);continue;}
            int line=0;foreach(string text in File.ReadLines(path))
            {
                line++;if(!ErrorPattern.IsMatch(text))continue;errorCount++;
                if(errorRows.Count<128)errorRows.Add(new JsonObject{["file"]=Path.GetFileName(path),["line"]=line,["text"]=text.Length<=2048?text:text[..2048]});
            }
        }
        if(errorCount>0)errors.Add("Runtime/native error or leak signatures in captured logs.");
        report["runtime_error_count"]=errorCount;report["runtime_error_rows"]=errorRows;
        report["error_rows_truncated"]=errorCount>errorRows.Count;report["errors"]=JsonSerializer.SerializeToNode(errors);
        report["passed"]=errors.Count==0;report["scope"]="Native diagnosis only. No debugger timing median, performance acceptance, loaded-managed-MVID claim, or reinterpretation of preserved failures.";
        return report;
    }

    private static JsonObject SelfTest()
    {
        int checks=0;void Check(bool ok,string message){checks++;Require(ok,message);}
        void Reject(Action action,string message){bool rejected=false;try{action();}catch(InvalidOperationException){rejected=true;}Check(rejected,message);}
        JsonObject Valid()=>new(){["label"]="baseline-1",["holes"]=0,["coverage_samples"]=1,["distance_metres"]=420,
            ["first_visible_ms"]=1,["terrain_complete_ms"]=2,["initial_complete_ms"]=3,["cave_discovery_ms"]=2,["streaming_p95_ms"]=.5,["streaming_p99_ms"]=1};
        string Line(JsonObject row)=>Prefix+row.ToJsonString()+"\n";
        CheckResult(Line(Valid()),"baseline-1");Check(true,"Valid original workload rejected.");
        Reject(()=>CheckResult("","baseline-1"),"Missing result accepted.");
        Reject(()=>CheckResult(Line(Valid())+Line(Valid()),"baseline-1"),"Two results accepted.");
        Reject(()=>CheckResult(Line(Valid()),"candidate-1"),"Cross-target result accepted.");
        foreach(var pair in new[]{("holes",1.0),("coverage_samples",0.0),("distance_metres",419.0),("first_visible_ms",-1.0)})
        {var row=Valid();row[pair.Item1]=pair.Item2;Reject(()=>CheckResult(Line(row),"baseline-1"),"Invalid route/metric accepted: "+pair.Item1);}
        var missing=Valid();missing.Remove("initial_complete_ms");Reject(()=>CheckResult(Line(missing),"baseline-1"),"Missing completion metric accepted.");
        var malformed=Valid();malformed["streaming_p99_ms"]="NaN";Reject(()=>CheckResult(Line(malformed),"baseline-1"),"Non-numeric metric accepted.");
        CheckOverlay("baseline",new[]{Fixture,Scene},FixtureHash,SceneHash);Check(true,"Exact historical overlay rejected.");
        CheckOverlay("candidate",Array.Empty<string>(),FixtureHash,SceneHash);Check(true,"Clean candidate rejected.");
        Reject(()=>CheckOverlay("baseline",new[]{"scripts/csharp/caves/CaveStreamer.cs"},FixtureHash,SceneHash),"Runtime edit accepted.");
        Reject(()=>CheckOverlay("candidate",new[]{Fixture},FixtureHash,SceneHash),"Candidate overlay accepted.");
        Reject(()=>CheckOverlay("baseline",new[]{Fixture},new string('0',64),SceneHash),"Changed fixture accepted.");
        foreach(string line in new[]{"ERROR: Failed to read the root certificate store.","WARNING: 1 RID allocation of type JoltShape3D leaked at exit.","WARNING: 1 RID of type JoltShape3D was leaked.","WARNING: Resource is still in use.","WARNING: ObjectDB instances leaked at exit.","Unhandled exception. System.InvalidOperationException", "InvalidOperationException: Handle is not initialized", "FATAL: gchandle.is_released"})
            Check(ErrorPattern.IsMatch(line),"Strict log scanner missed: "+line);
        Check(!ErrorPattern.IsMatch("THROUGHPUT_RESULT {\"holes\":0}"),"Normal result misclassified as error.");
        Check(!ErrorPattern.IsMatch("WARNING: audio device unavailable"),"Unrelated warning misclassified as native resource failure.");
        JsonObject Native()=>new(){["gdb_exit_code"]=0,["actual_inferior_exit_code"]=0,["actual_inferior_exit_signal"]=null,
            ["incomplete_reason"]="",["cleanup_complete"]=true,["timed_out"]=false,["memory_limit_exceeded"]=false,
            ["wall_seconds"]=25.0,["sampled_peak_tree_private_bytes"]=100.0,["observed_godot_pids"]=new JsonArray(123)};
        CheckNative(Native());Check(true,"Clean native result rejected.");
        var crashed=Native();crashed["actual_inferior_exit_code"]=139;Reject(()=>CheckNative(crashed),"Passed benchmark data could override native139.");
        var signaled=Native();signaled["actual_inferior_exit_signal"]=11;Reject(()=>CheckNative(signaled),"Terminal signal accepted.");
        var incomplete=Native();incomplete["cleanup_complete"]=false;Reject(()=>CheckNative(incomplete),"Incomplete owned-process cleanup accepted.");
        var late=Native();late["wall_seconds"]=180.001;Reject(()=>CheckNative(late),"Original process ceiling weakened.");
        var pe=PeIdentity(typeof(Program).Assembly.Location);Check(Text(pe,"module_version_id")==typeof(Program).Assembly.ManifestModule.ModuleVersionId.ToString(),"PE metadata mismatch.");
        Check(Text(pe,"sha256").Length==64,"Invalid PE digest.");
        return new JsonObject{["passed"]=true,["checks"]=checks,["scope"]="Pure controller route/metric, exact overlay, log-signature and PE-reader checks. No Godot engine or performance test."};
    }
}
