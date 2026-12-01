using System.Text.RegularExpressions;

// Shared native-check guards. The throughput controller remains unchanged.
internal static class NativeCheckGuards
{
    internal const string CertificateMessage="ERROR: Failed to read the root certificate store.";
    internal sealed record Observation(int? ExitCode,bool Joined,bool PipesDrained,string Output,string Errors,string? EngineLog);
    internal sealed record Validation(bool Passed,bool InputsUnchanged,int RuntimeErrorCount,
        string[] RuntimeErrorExamples,string[] EnvironmentMessages,string[] ChangedInputs,string[] Failures,
        string[] InputPolicyObservations)
    {
        public string OverridePolicy {get;}="An existing regular override.cfg is guarded byte for byte for generic checks; additions, removals and changes fail. The standalone throughput controller still prohibits it.";
    }
    internal const string BenchmarkOverrideError="override.cfg is not allowed during a benchmark.";
    private const string OverridePath="override.cfg";

    internal static ThroughputCapture.Snapshot Capture(ThroughputCapture.Options options)
    {
        ThroughputCapture.Snapshot result;
        try{result=ThroughputCapture.CaptureInputs(options);}
        catch(Exception error)
        {
            result=new ThroughputCapture.Snapshot();
            result.Errors.Add("Input capture failed: "+error.GetType().Name+": "+error.Message);
            return result;
        }
        // Rendered check workflows already use an explicit worker-pool override.
        // Preserve the shared benchmark policy observation in Errors, but add
        // the actual file bytes to the generic check's guarded inventory.
        string path=Path.Combine(Path.GetFullPath(options.Project),OverridePath);
        FileAttributes? attributes=null;
        try{attributes=File.GetAttributes(path);}
        catch(FileNotFoundException){/* Absent is a guarded state. */}
        catch(DirectoryNotFoundException){/* Shared inventory errors remain fatal. */}
        catch(Exception error){result.Errors.Add("Override inventory: "+error.Message);}
        if(attributes is null)
        {
            if(result.OverridePresent)result.Errors.Add("override.cfg disappeared during input capture.");
            return result;
        }
        try
        {
            if(!result.OverridePresent)result.Errors.Add("override.cfg was not a regular existing file at the shared presence check.");
            if((attributes.Value&(FileAttributes.Directory|FileAttributes.ReparsePoint))!=0)
                throw new IOException("override.cfg must be a regular non-reparse file.");
            result.Files.Add(OverridePath,ThroughputCapture.Digest(path));
        }
        catch(Exception error){result.Errors.Add("Input override.cfg: "+error.Message);}
        return result;
    }

    internal static ThroughputCapture.Snapshot CaptureAndSave(ThroughputCapture.Options options,string path)
    {
        var result=Capture(options);
        try{ThroughputCapture.SaveNew(path,result);}
        catch(Exception error){result.Errors.Add("Could not preserve input snapshot: "+error.Message);}
        return result;
    }

    internal static string[] BeforeFailures(ThroughputCapture.Snapshot before,string expectedAssembly,
        ThroughputCapture.Snapshot? invocationInputs=null)
    {
        var failures=new List<string>();
        failures.AddRange(InputErrors(before).Select(error=>"Before guard: "+error));
        if(!before.Files.TryGetValue(ThroughputCapture.AssemblyPath,out string? actual)||actual!=expectedAssembly)
            failures.Add("Game PE differs from the assembly selected at launcher startup.");
        if(string.IsNullOrEmpty(before.EngineSha256)||string.IsNullOrEmpty(before.ControllerSha256))
            failures.Add("Engine or launcher identity is unavailable before native launch.");
        if(invocationInputs is not null&&!SameInputs(invocationInputs,before))
            failures.Add("Guarded inputs changed between modes in this launcher invocation.");
        return failures.ToArray();
    }

    internal static bool IsRuntimeError(string line)
    {
        if(line.Trim()==CertificateMessage)return false;
        // Keep the shared strong ERROR/fatal/RID/ObjectDB patterns. Its generic
        // warning branch must describe an actual WARNING: diagnostic, not a
        // fixture observation such as "warning=false, leaked=0".
        string candidate=line;
        if(line.Contains("WARNING",StringComparison.OrdinalIgnoreCase)&&
            !Regex.IsMatch(line,@"\bWARNING\s*:",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant))
            candidate=line.Replace("WARNING","",StringComparison.OrdinalIgnoreCase);
        return ThroughputCapture.IsRuntimeError(candidate);
    }

    internal static Validation Validate(ThroughputCapture.Snapshot before,ThroughputCapture.Snapshot after,
        string expectedAssembly,Observation observation,ThroughputCapture.Snapshot? invocationInputs=null)
    {
        var failures=new List<string>(BeforeFailures(before,expectedAssembly,invocationInputs));
        failures.AddRange(InputErrors(after).Select(error=>"After guard: "+error));
        bool same=SameInputs(before,after);
        string[] changed=ChangedInputs(before,after);
        if(!same)failures.Add("Guarded inputs are invalid, unavailable or changed during the native invocation"+
            (changed.Length==0?".":": "+string.Join(", ",changed.Take(12))));
        if(!after.Files.TryGetValue(ThroughputCapture.AssemblyPath,out string? actual)||actual!=expectedAssembly)
            failures.Add("Game PE differs after the native invocation.");
        if(observation.ExitCode is not 0)
            failures.Add(observation.ExitCode.HasValue?"Godot exit code "+observation.ExitCode.Value+".":"No actual native exit code is available.");
        if(!observation.Joined)failures.Add("The owned native process did not join.");
        if(!observation.PipesDrained)failures.Add("The owned stdout/stderr pipes did not drain.");
        if(string.IsNullOrWhiteSpace(observation.EngineLog))failures.Add("The completed engine log is missing, unreadable or empty.");
        var lines=(observation.Output+"\n"+observation.Errors+"\n"+observation.EngineLog).Split('\n');
        var environmental=lines.Where(line=>line.Trim()==CertificateMessage).Select(line=>line.Trim()).Distinct().ToArray();
        var errors=lines.Where(IsRuntimeError).ToArray();
        if(errors.Length>0)failures.Add("Native runtime diagnostics: "+string.Join("\n",errors.Take(32)));
        return new Validation(failures.Count==0,same,errors.Length,errors.Take(32).ToArray(),
            environmental,changed,failures.ToArray(),PolicyObservations(before,"Before").Concat(PolicyObservations(after,"After")).ToArray());
    }

    private static bool HasGuardedOverride(ThroughputCapture.Snapshot input) =>
        input.OverridePresent&&input.Files.TryGetValue(OverridePath,out string? digest)&&
        digest is not null&&digest.Length==64&&digest.All(value=>(value>='0'&&value<='9')||(value>='a'&&value<='f'));

    // Only this explicit benchmark-only policy message is adapted. It stays in
    // the raw snapshot, is described in the verdict, and is never exempted when
    // the override bytes are unavailable. Every other capture error is fatal.
    private static string[] InputErrors(ThroughputCapture.Snapshot input)
    {
        bool guarded=HasGuardedOverride(input);
        var errors=input.Errors.Where(error=>!(guarded&&error==BenchmarkOverrideError)).ToList();
        if(input.OverridePresent&&!guarded)errors.Add("Existing override.cfg content identity is unavailable.");
        if(!input.OverridePresent&&input.Files.ContainsKey(OverridePath))
            errors.Add("override.cfg content is inconsistent with its observed absence.");
        return errors.ToArray();
    }

    private static string[] PolicyObservations(ThroughputCapture.Snapshot input,string phase) =>
        HasGuardedOverride(input)&&input.Errors.Contains(BenchmarkOverrideError)?
            new[]{phase+": "+BenchmarkOverrideError+" Retained as a benchmark-only policy observation; generic checks guard the existing override.cfg SHA256 "+input.Files[OverridePath]+"."}:
            Array.Empty<string>();

    internal static bool SameInputs(ThroughputCapture.Snapshot before,ThroughputCapture.Snapshot after)
    {
        if(InputErrors(before).Length!=0||InputErrors(after).Length!=0)return false;
        if(!before.OverridePresent&&!after.OverridePresent)return ThroughputCapture.SameInputs(before,after);
        return before.OverridePresent==after.OverridePresent&&before.EngineSha256==after.EngineSha256&&
            before.ControllerSha256==after.ControllerSha256&&before.Files.Count==after.Files.Count&&
            before.Files.SequenceEqual(after.Files);
    }

    private static string[] ChangedInputs(ThroughputCapture.Snapshot before,ThroughputCapture.Snapshot after)
    {
        var changed=new SortedSet<string>(StringComparer.Ordinal);
        foreach(string path in before.Files.Keys.Concat(after.Files.Keys))
            if(!before.Files.TryGetValue(path,out string? a)||!after.Files.TryGetValue(path,out string? b)||a!=b)changed.Add(path);
        if(before.EngineSha256!=after.EngineSha256)changed.Add("<engine>");
        if(before.ControllerSha256!=after.ControllerSha256)changed.Add("<launcher>");
        if(before.OverridePresent!=after.OverridePresent)changed.Add("override.cfg");
        return changed.ToArray();
    }
}
