using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace NativeFinalizerDiagnostic;

internal static class SyntheticRoot
{
    internal static ConcurrentDictionary<WeakReference<IDisposable>,byte> OtherInstances { get; } = new();
}

internal static class Program
{
    private const string SyntheticMessage="EXPECTED_FINALIZER_CAPTURE_CAPABILITY_EXCEPTION";
    private const long TextLimit=31L*1024*1024; // Reserve1MiB for bounded receipts/runtime/configuration text.
    private static long outputBytes;
    private static readonly JsonSerializerOptions JsonOptions=new(){WriteIndented=true};
    private sealed record Child(int? Pid,int? ExitCode,bool Joined,bool Drained,string? Limit,long PeakPrivateBytes,string Out,string Err,string Launch);
    private sealed record Analysis(bool Complete,bool ManagedComplete,bool NativeComplete,bool OwnedProcessesFinished,bool DictionaryLocated,bool TablesLocated,string? ManagedError,string? NativeError);

    private static async Task<int> Main(string[] args)
    {
        if(args.Length==1&&args[0]=="synthetic-crash")
        {
            SyntheticRoot.OtherInstances.TryAdd(new WeakReference<IDisposable>(new MemoryStream()),0);
            throw new InvalidOperationException(SyntheticMessage); // Intentional unhandled exception. No collection.
        }
        try
        {
            if(args.Length==1&&args[0]=="self-check")
            {
                Require(Address("  MT  Field Offset Type VT Attr Value Name\n 1 2 3 T 0 static 000000001234abcd OtherInstances","OtherInstances")=="0x1234abcd","Static parser");
                Require(Address(" 1 2 3 T 0 instance 0000000000000000 _tables","_tables")=="0x0","Null field parser");
                Require(Address("invalid field","_tables") is null,"Missing fields fail closed");
                Require(ClassAddress("EEClass: 00007fa912345678")=="0x7fa912345678","Class parser");
                Require(ClassAddress("EEClass: invalid") is null,"Invalid class parser");
                Console.WriteLine("Finalizer diagnostic parser checks passed:5");
                Console.WriteLine("Dump storage release policy checks passed:"+DumpStoragePolicy.SelfChecks());
                Console.WriteLine("SOS type lookup checks passed:"+TypeLookupChecks());
                Console.WriteLine("Endpoint mode dispatch checks passed:"+ModeDispatchChecks());return 0;
            }
            if(args.Length==4&&args[0]=="storage-proof")return DumpStoragePolicy.WriteProof(args[1],args[2],args[3]);
            if(args.Length==3&&args[0]=="storage-release-check")return DumpStoragePolicy.ReleaseCheck(args[1],args[2]);
            if(args.Length==2&&args[0]=="bootstrap")return Bootstrap(args[1]);
            if(args.Length==2&&args[0]=="emit")return Emit(args[1]);
            if(args.Length==4&&args[0]=="control")
                return await Capture(true,null,null,null,args[1],args[2],args[3]);
            if(args.Length==7&&(args[0]=="game"||args[0]=="game-endpoint"))
                return await Capture(false,args[1],args[2],args[3],args[4],args[5],args[6],GameMode(args[0]));
            throw new ArgumentException("self-check | storage-proof ROOT ROLE OUTPUT | storage-release-check CAPTURE_ROOT OUTPUT | bootstrap OUTPUT | emit OUTPUT_ROOT | control DOTNET_DUMP GDB OUTPUT | game|game-endpoint PROJECT ENGINE SOURCE_REF DOTNET_DUMP GDB OUTPUT");
        }
        catch(Exception error)
        {
            Console.Error.WriteLine("FINALIZER_DIAGNOSTIC_CONTROLLER_FAILURE "+error);return 1;
        }
    }



    private static string GameMode(string command)=>command switch
    {
        "game"=>"live-procedural-cave",
        "game-endpoint"=>"live-cave-stop-settlement",
        _=>throw new ArgumentException("Unknown fixed native diagnostic mode.")
    };
    private static int ModeDispatchChecks()
    {
        Require(GameMode("game")=="live-procedural-cave","Original live command changed");
        Require(GameMode("game-endpoint")=="live-cave-stop-settlement","Endpoint command mapping changed");
        bool rejected=false;
        try{_ = GameMode("live-cave-from-deep");}catch(ArgumentException){rejected=true;}
        Require(rejected,"An arbitrary native mode was accepted");return 3;
    }

    // One harmless System-only child under the same host/prlimit/environment as
    // the deliberate exception. No Godot, finalizer control or forced GC.
    private static int Bootstrap(string receipt)
    {
        var assembly=Assembly.GetExecutingAssembly();
        object image=ManagedImage(assembly,out bool imageMatches),core=ManagedImage(typeof(object).Assembly,out bool coreMatches);
        var native=new List<object>();
        using(var process=Process.GetCurrentProcess())
            foreach(ProcessModule module in process.Modules)
                if(Path.GetFileName(module.FileName)=="libcoreclr.so")native.Add(FileObservation(module.FileName));
        var report=new
        {
            schema=1,kind="harmless_bootstrap",pid=Environment.ProcessId,started_utc=DateTimeOffset.UtcNow,
            process_path=Environment.ProcessPath,executable=FileObservation(Environment.ProcessPath??""),
            arguments=Environment.GetCommandLineArgs(),working_directory=Environment.CurrentDirectory,
            framework=RuntimeInformation.FrameworkDescription,runtime_version=Environment.Version.ToString(),
            architecture=RuntimeInformation.ProcessArchitecture.ToString(),assembly=image,corelib=core,loaded_coreclr=native,
            controller_runtimeconfig=FileObservation(Path.ChangeExtension(assembly.Location,".runtimeconfig.json")),
            diagnostic_valid=imageMatches&&coreMatches,
            scope="Actual standalone bootstrap process only. This does not establish the later Godot runtime/GC configuration."
        };
        using(var file=new FileStream(receipt,FileMode.CreateNew,FileAccess.Write,FileShare.Read))
        {JsonSerializer.Serialize(file,report,JsonOptions);file.Flush(true);}
        Console.WriteLine("FINALIZER_BOOTSTRAP pid="+Environment.ProcessId+" runtime="+Environment.Version+" valid="+(imageMatches&&coreMatches));
        return imageMatches&&coreMatches?0:1;
    }

    private static object ManagedImage(Assembly assembly,out bool matched)
    {
        string location=assembly.Location,loaded=assembly.ManifestModule.ModuleVersionId.ToString("D");
        string? disk=null,hash=null,error=null;long? bytes=null;
        try
        {
            using var file=File.OpenRead(location);bytes=file.Length;
            using(var pe=new PEReader(file,PEStreamOptions.LeaveOpen))
            {var metadata=pe.GetMetadataReader();disk=metadata.GetGuid(metadata.GetModuleDefinition().Mvid).ToString("D");}
            file.Position=0;hash=Convert.ToHexString(SHA256.HashData(file)).ToLowerInvariant();
        }
        catch(Exception ex){error=ex.GetType().Name;}
        matched=error is null&&loaded==disk&&hash is {Length:64};
        return new{location,loaded_mvid=loaded,disk_mvid=disk,sha256=hash,bytes,matched_disk_image=matched,error};
    }

    private static object FileObservation(string path)
    {
        try{return Identity(path);}
        catch(Exception error){return new{path,identity_unavailable=true,error=error.GetType().Name};}
    }

    // Read-only presentation, not another native acceptance path. Always-run
    // workflow relay: critical files first, <=1MiB total including metadata.
    private static int Emit(string root)
    {
        root=Path.GetFullPath(root);long contentLeft=960L*1024,metadataLeft=63L*1024;
        int files=0,omitted=0;string token="finalizer_evidence_"+Guid.NewGuid().ToString("N");
        Console.WriteLine("::stop-commands::"+token);
        try
        {
            string[] roles={"candidate","baseline","control"};
            foreach(string role in roles)
            {
                string evidence=Path.Combine(root,role,"evidence");
                Show(Path.Combine(evidence,"capture.json"),128*1024,true);
                Show(Path.Combine(evidence,"runtime","runtime.json"),128*1024,true);
                Show(Path.Combine(evidence,"runtime","runtime-error.json"),128*1024,true,false);
                string strict=Path.Combine(evidence,"strict");
                if(Directory.Exists(strict))
                {
                    string[] errors=Directory.GetFiles(strict,"*.err.log",SearchOption.AllDirectories).Order(StringComparer.Ordinal).ToArray();
                    foreach(string error in errors.Take(4))Show(error,128*1024,true);
                    if(errors.Length>4)Metadata(new{role,omitted_native_stderr_files=errors.Length-4,reason="Bounded relay; all original text remains in the artifact."});
                    // Exact new-mode semantic proof, as text only. Acceptance
                    // still belongs to the unchanged strict native guard path.
                    string[] endpoint=Directory.GetFiles(strict,"*_live-cave-stop-settlement.semantic.json",SearchOption.AllDirectories)
                        .Order(StringComparer.Ordinal).ToArray();
                    foreach(string report in endpoint.Take(1))Show(report,384*1024,true);
                    if(endpoint.Length>1)Metadata(new{role,omitted_endpoint_semantics=endpoint.Length-1,
                        reason="Only one native mode was declared; all raw files remain in the artifact."});
                }
                // These are separate workflow checks, not native acceptance.
                // Preserve their actual exits and a bounded diff even on failure.
                Show(Path.Combine(root,"administrative",role+"-exits.txt"),4096,true,false);
                Show(Path.Combine(root,"administrative",role+"-after-guards.txt"),128*1024,false,false);
                Show(Path.Combine(evidence,"launcher.launch.json"),128*1024,true,false);
                Show(Path.Combine(evidence,"launcher.err.txt"),128*1024,true,false);
                Show(Path.Combine(evidence,"launcher.out.txt"),128*1024,true,false);
                Show(Path.Combine(evidence,"dump-storage-before.json"),128*1024,true,false);
                Show(Path.Combine(evidence,"dump-storage-after.json"),128*1024,true,false);
                Show(Path.Combine(evidence,"bootstrap-request.json"),128*1024,true,false);
                Show(Path.Combine(evidence,"bootstrap.launch.json"),128*1024,true,false);
                Show(Path.Combine(evidence,"bootstrap-runtime.json"),128*1024,true,false);
                Show(Path.Combine(evidence,"bootstrap.process.json"),128*1024,true,false);
                Show(Path.Combine(evidence,"bootstrap.err.txt"),128*1024,true,false);
                Show(Path.Combine(evidence,"bootstrap.out.txt"),128*1024,true,false);
            }
            foreach(string name in new[]{"endpoint-validation.json","baseline-resumption.json","storage-control.json","storage-game.json","storage-release.json","storage-cleanup.json"})
                Show(Path.Combine(root,"administrative",name),24*1024,true,false);
            foreach(string name in new[]{"storage-prepare.log","storage-cleanup.log"})
                Show(Path.Combine(root,"administrative",name),24*1024,false,false);
            foreach(string role in roles)
                foreach(string name in new[]{"tracker-type.json","sos-01-method-table.out.txt","sos-01-method-table.err.txt",
                    "fault-context-candidates.json","sos-06-named-exceptions.out.txt",
                    "sos-02-static.out.txt","sos-03-dictionary.out.txt","sos-04-tables.out.txt","sos-05-table-owners.out.txt",
                    "sos-07-managed-ip-candidates.out.txt","sos-01-stacks.out.txt","sos-01-stacks.err.txt",
                    "gdb-postmortem.out.txt","gdb-postmortem.err.txt","createdump.txt"})
                    Show(Path.Combine(root,role,"evidence",name),24*1024,name.EndsWith(".json",StringComparison.Ordinal),false);
            Metadata(new{scope="Only explicitly selected evidence text; no private dump or raw crash report is read.",
                files_seen=files,files_omitted_or_truncated=omitted,content_budget_remaining=contentLeft,
                maximum_console_bytes=1048576,acceptance="Presentation only; existing capture/native outcomes are unchanged."});
        }
        finally{Console.WriteLine("::"+token+"::");}
        return 0;

        void Metadata(object value)
        {
            string line="FINALIZER_EVIDENCE "+JsonSerializer.Serialize(value)+"\n";
            int bytes=Encoding.UTF8.GetByteCount(line);
            if(bytes>metadataLeft)return;
            Console.Write(line);metadataLeft-=bytes;
        }
        void Show(string path,int cap,bool complete,bool reportMissing=true)
        {
            string relative=Path.GetRelativePath(root,path);
            if(!File.Exists(path)){if(reportMissing)Metadata(new{path=relative,present=false});return;}
            files++;
            try
            {
                using var stream=File.OpenRead(path);long length=stream.Length;
                string hash=Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();stream.Position=0;
                int read=(int)Math.Min(length,cap);string? reason=null;
                if(complete&&length>cap)reason="Whole-file relay exceeds128KiB (or the selected JSON cap); original retained in artifact.";
                else if(read>contentLeft)reason="OneMiB console budget; original retained in artifact.";
                string text="";
                if(reason is null)
                {
                    byte[] bytes=new byte[read];stream.ReadExactly(bytes);text=Encoding.UTF8.GetString(bytes);
                    text=Regex.Replace(text,@"(?i)(?:github_pat_[A-Za-z0-9_]+|gh[pousr]_[A-Za-z0-9]+|Bearer\s+[A-Za-z0-9_.\-]+)","[REDACTED_CREDENTIAL_PATTERN]");
                    if(Encoding.UTF8.GetByteCount(text)+1>contentLeft){reason="OneMiB console budget after text filtering; original retained in artifact.";text="";}
                }
                bool truncated=reason is not null||length>read;
                if(truncated)omitted++;
                Metadata(new{path=relative,bytes=length,sha256=hash,emitted_utf8_bytes=Encoding.UTF8.GetByteCount(text),
                    complete=reason is null&&!truncated,truncated,omission=reason??(truncated?"Prefix only; full original stack/text retained in artifact.":null)});
                if(reason is null){Console.Write(text);Console.WriteLine();contentLeft-=Encoding.UTF8.GetByteCount(text)+1;}
            }
            catch(Exception error){omitted++;Metadata(new{path=relative,relay_error=error.GetType().Name,acceptance_unchanged=true});}
        }
    }

    private static async Task<int> Capture(bool synthetic,string? project,string? engine,string? source,
        string dumpTool,string gdb,string root,string nativeMode="live-procedural-cave")
    {
        root=Path.GetFullPath(root);
        Require(!Directory.Exists(root),"Fresh diagnostic root required");
        string evidence=Path.Combine(root,"evidence"),runtime=Path.Combine(evidence,"runtime"),scratchDir=Path.Combine(root,"private");
        DumpStorageProof storage=DumpStoragePolicy.Verify(
            Environment.GetEnvironmentVariable("PREDATOR_FINALIZER_STORAGE_ROOT")??throw new InvalidOperationException("Dedicated dump storage is required."),
            synthetic?"control":"game");
        string privateDir=Path.Combine(storage.Mount,"capture-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(runtime);Directory.CreateDirectory(privateDir);Directory.CreateDirectory(scratchDir);
        Save(Path.Combine(evidence,"dump-storage-before.json"),storage);
        string dotnet=Environment.ProcessPath??throw new InvalidOperationException("Missing controller host path");
        var env=SafeEnvironment();
        env["DOTNET_DbgEnableMiniDump"]="1";env["DOTNET_DbgMiniDumpType"]="2";
        env["DOTNET_DbgMiniDumpName"]=Path.Combine(privateDir,"core.%p");
        env["DOTNET_EnableCrashReport"]="1";env["DOTNET_CreateDumpDiagnostics"]="1";
        env["DOTNET_CreateDumpLogToFile"]=Path.Combine(privateDir,"createdump.txt");
        env["TMPDIR"]=Path.Combine(scratchDir,"tmp");Directory.CreateDirectory(env["TMPDIR"]);
        env["PREDATOR_FINALIZER_RECEIPT_DIR"]=runtime;
        Child? bootstrap=null,child=null;Analysis? analysis=null;JsonElement? nativeRecord=null;int? nativePid=null;bool bootstrapPassed=false;
        object? dumpIdentity=null;bool runtimeValid=false,passed=false,privateCleanupSucceeded=false,nativeOwnedFinished=false;string? failure=null;
        var privateIdentities=new Dictionary<string,object>(StringComparer.Ordinal);
        var dumpInventory=new List<object>();bool dumpInventoryComplete=false;
        var began=DateTimeOffset.UtcNow;
        try
        {
            string[] launch;
            if(synthetic)launch=new[]{Assembly.GetExecutingAssembly().Location,"synthetic-crash"};
            else
            {
                Require(source is "deba1808b4559b6af25845025fb3376d9747049a" or "d222ebe6b6aa3db531c5f249e13c26a6a14044e6","Unexpected game source");
                if(nativeMode=="live-cave-stop-settlement")Require(source=="d222ebe6b6aa3db531c5f249e13c26a6a14044e6","Endpoint validation requires the exact original d222 runtime");
                project=Path.GetFullPath(project!);engine=Path.GetFullPath(engine!);
                Require(!File.Exists(Path.Combine(project,"override.cfg")),"No new override is allowed");
                env["GODOT_BIN"]=engine;env["PREDATOR_FINALIZER_SOURCE_REF"]=source!;
                env["PREDATOR_FINALIZER_GAME_PE"]=Path.Combine(project,".godot/mono/temp/bin/Debug/PredatorIsle.dll");
                launch=new[]{Path.Combine(project,"tools/csharp-runner/bin/Debug/net8.0/PredatorIsle.Checks.dll"),nativeMode};
                Require(!Directory.Exists(Path.Combine(project,".godot/csharp_checks")),"Game runner output must be fresh");
            }
            // RLIMIT_FSIZE also limits CoreCLR's anonymous 2TiB W^X memfd.
            // Bound only raw dump storage instead; keep OS core dumps disabled
            // and leave every existing time/private-memory/game bound unchanged.
            var command=new List<string>{"--core=0","--",dotnet};
            if(synthetic)
            {
                string bootstrapReceipt=Path.Combine(evidence,"bootstrap-runtime.json");
                Save(Path.Combine(evidence,"bootstrap-request.json"),new
                {
                    selected_host_source="Environment.ProcessPath",selected_host=FileObservation(dotnet),
                    controller_assembly=FileObservation(Assembly.GetExecutingAssembly().Location),
                    controller_loaded_mvid=Assembly.GetExecutingAssembly().ManifestModule.ModuleVersionId.ToString("D"),
                    controller_framework=RuntimeInformation.FrameworkDescription,
                    controller_runtime_version=Environment.Version.ToString(),
                    environment_relation="The exact same allowlisted environment, host, cwd and prlimit arguments are used for the subsequent deliberate exception.",
                    scope="Launch observation only; no host/SDK/runtime configuration is changed."
                });
                var bootstrapCommand=new List<string>(command)
                    {Assembly.GetExecutingAssembly().Location,"bootstrap",bootstrapReceipt};
                bootstrap=await Run("/usr/bin/prlimit",bootstrapCommand,root,env,Path.Combine(evidence,"bootstrap"),60,256L*1024*1024);
                Require(bootstrap is {ExitCode:0,Joined:true,Drained:true,Limit:null},"Harmless bootstrap did not finish cleanly; no intentional crash or game is permitted");
                Require(File.Exists(bootstrapReceipt),"Harmless bootstrap did not produce its fresh identity receipt");
                using var bootstrapDoc=JsonDocument.Parse(File.ReadAllText(bootstrapReceipt));
                var observed=bootstrapDoc.RootElement;
                bootstrapPassed=observed.GetProperty("kind").GetString()=="harmless_bootstrap"&&
                    observed.GetProperty("pid").GetInt32()==bootstrap.Pid&&observed.GetProperty("diagnostic_valid").GetBoolean()&&
                    observed.GetProperty("assembly").GetProperty("loaded_mvid").GetString()==Assembly.GetExecutingAssembly().ManifestModule.ModuleVersionId.ToString("D");
                Require(bootstrapPassed,"Bootstrap PID/loaded assembly identity differs; intentional crash is not permitted");
                Require(!Directory.EnumerateFiles(privateDir,"core.*",SearchOption.TopDirectoryOnly).Any(),
                    "Unexpected dump during harmless bootstrap; the declared sequence must stop");
            }
            command.AddRange(launch);
            child=await Run("/usr/bin/prlimit",command,project??root,env,Path.Combine(evidence,"launcher"),
                synthetic?60:420,synthetic?256L*1024*1024:512L*1024*1024);
            Require(child.Joined&&child.Drained,"Owned launcher did not join/drain; no follow-up child is permitted");
            if(synthetic)
            {
                nativePid=child.Pid;nativeOwnedFinished=child.Joined&&child.Drained;
                Require(child.Joined&&child.Drained&&child.Limit is null&&child.ExitCode is not null and not 0,"Synthetic child did not complete with its expected nonzero exit");
                Require(File.ReadAllText(child.Err).Contains(SyntheticMessage,StringComparison.Ordinal),"Synthetic failure marker is missing");
                runtimeValid=true;
            }
            else
            {
                string checks=Path.Combine(project!,".godot/csharp_checks");
                string[] receipts=Directory.Exists(checks)?Directory.GetFiles(checks,"receipt.json",SearchOption.AllDirectories):Array.Empty<string>();
                Require(receipts.Length==1,"Expected one fresh strict runner receipt");
                using var doc=JsonDocument.Parse(File.ReadAllText(receipts[0]));
                var rows=doc.RootElement.GetProperty("records");Require(rows.GetArrayLength()==1,"Expected only one actual live mode");
                nativeRecord=rows[0].Clone();var row=nativeRecord.Value;
                Require(row.GetProperty("mode").GetString()==nativeMode,"Unexpected mode receipt");
                Require(row.GetProperty("deadline_seconds").GetInt32()==360&&doc.RootElement.GetProperty("memory_limit_mib").GetInt32()==2048,"Existing native limits changed");
                nativePid=row.GetProperty("native_pid").ValueKind==JsonValueKind.Number?row.GetProperty("native_pid").GetInt32():null;
                nativeOwnedFinished=row.GetProperty("native_joined").GetBoolean()&&row.GetProperty("pipes_drained").GetBoolean();
                Require(nativeOwnedFinished,"Native game did not join/drain; no analyzer may launch");
                foreach(string file in Directory.GetFiles(checks,"*",SearchOption.AllDirectories))
                    if(Path.GetExtension(file) is ".json" or ".log")CopyText(file,Path.Combine(evidence,"strict",Path.GetRelativePath(checks,file)));
                string receipt=Path.Combine(runtime,"runtime.json");
                try
                {
                    using var runtimeDoc=JsonDocument.Parse(File.ReadAllText(receipt));
                    var rr=runtimeDoc.RootElement;
                    runtimeValid=rr.GetProperty("diagnostic_valid").GetBoolean()&&rr.GetProperty("pid").GetInt32()==nativePid&&
                        rr.GetProperty("source_commit").GetString()==source&&rr.GetProperty("game_assembly").GetProperty("matched_disk_image").GetBoolean();
                }
                catch(Exception error){failure="Runtime receipt unavailable:"+error.GetType().Name;}
                if(!runtimeValid)failure??="Runtime receipt identity/configuration is incomplete.";
                // Even an invalid receipt must not prevent analysis of the already
                // failed native process whose PID the unchanged strict runner recorded.
            }
            Require(nativePid is not null,"No native process identity was available");
            string dump=Path.Combine(privateDir,"core."+nativePid);
            string[] dumps=Directory.GetFiles(privateDir,"core.*",SearchOption.TopDirectoryOnly).Where(path=>!path.EndsWith(".json",StringComparison.Ordinal)).ToArray();
            Require(dumps.All(path=>path==dump),"A dump belongs to a different process; it is not attributed to the game");
            if(File.Exists(dump))
            {
                dumpIdentity=PrivateIdentity(dump);
                string crash=dump+".crashreport.json";
                if(File.Exists(crash))Save(Path.Combine(evidence,"crashreport-identity.json"),new
                {
                    file=PrivateIdentity(crash),raw_report_uploaded=false,
                    scope="Only scripted SOS/native stack output is published. The raw JSON report, like the heap, remains private."
                });
                analysis=await Analyze(dump,dumpTool,gdb,synthetic?dotnet:engine!,synthetic,evidence);
            }
            if(synthetic)
                passed=analysis is {Complete:true,DictionaryLocated:true,TablesLocated:true};
            else
                passed=child is {ExitCode:0,Joined:true,Drained:true,Limit:null}&&nativeRecord!.Value.GetProperty("passed").GetBoolean()&&runtimeValid&&dumps.Length==0;
            if(!passed)failure=synthetic?"Synthetic crash/capture/analysis capability was not proved.":"Actual game or diagnostic validation failed; the declared sequence must stop.";
        }
        catch(Exception error){failure=error.ToString();}
        finally
        {
            try{string log=Path.Combine(privateDir,"createdump.txt");if(File.Exists(log))CopyText(log,Path.Combine(evidence,"createdump.txt"));}
            catch(Exception error){failure=(failure??"")+" Dump-log publication failed: "+error.Message;passed=false;}
            // Observe private identities even if a child failed before its
            // expected marker. A null eligible dump is not a claim of absence.
            bool bootstrapFinished=bootstrap is null||bootstrap.Pid is null||bootstrap is {Joined:true,Drained:true};
            bool ownedFinished=bootstrapFinished&&(child is null||child.Pid is null||child is {Joined:true,Drained:true}&&nativeOwnedFinished)&&analysis?.OwnedProcessesFinished!=false;
            if(ownedFinished)
            {
                try
                {
                    foreach(string path in Directory.GetFiles(privateDir,"core.*",SearchOption.TopDirectoryOnly).Order(StringComparer.Ordinal))
                        dumpInventory.Add(new
                        {
                            identity=PrivateIdentity(path),raw_report=path.EndsWith(".json",StringComparison.Ordinal),
                            expected_native_pid_match=nativePid.HasValue&&Path.GetFileName(path)=="core."+nativePid.Value,
                            bootstrap_pid_match=bootstrap?.Pid is int bp&&Path.GetFileName(path)=="core."+bp,
                            uploaded=false
                        });
                    dumpInventoryComplete=true;
                }
                catch(Exception error){failure=(failure??"")+" Private dump inventory failed: "+error.GetType().Name;passed=false;}
            }
            // Raw heaps are deliberately not artifacts, including incomplete dumps.
            // A hash/length and bounded postmortem text are the durable evidence.
            if(ownedFinished)
                try
                {
                    Directory.Delete(privateDir,true);Directory.Delete(scratchDir,true);
                    Save(Path.Combine(evidence,"dump-storage-after.json"),DumpStoragePolicy.Verify(storage.Root,storage.Role));
                    privateCleanupSucceeded=true;
                }
                catch(Exception error){failure=(failure??"")+" Private cleanup failed: "+error.Message;passed=false;}
            else{failure=(failure??"")+" Private cleanup skipped because an owned process or pipe did not finish.";passed=false;}
            Save(Path.Combine(evidence,"capture.json"),new
            {
                schema=1,synthetic,native_mode=synthetic?null:nativeMode,source_commit=source,started_utc=began,completed_utc=DateTimeOffset.UtcNow,passed,
                native_pid=nativePid,bootstrap,bootstrap_passed=bootstrapPassed,launcher=child,native_record=nativeRecord,runtime_valid=runtimeValid,
                dump=dumpIdentity,private_dump_inventory=dumpInventory,private_dump_inventory_complete=dumpInventoryComplete,
                analysis,failure,owned_processes_finished=ownedFinished,private_cleanup_succeeded=privateCleanupSucceeded,
                dump_storage=storage,
                raw_dump_retained=privateCleanupSucceeded?(bool?)false:null,
                diagnostic_tools=new {dotnet_dump=Identity(dumpTool),gdb=Identity(gdb)},
                bounds=new {bootstrap_seconds=synthetic?(int?)60:null,bootstrap_sampled_private_mib=synthetic?(int?)256:null,
                    native_seconds=synthetic?60:360,native_sampled_private_mib=synthetic?256:2048,
                    launcher_seconds=synthetic?60:420,launcher_sampled_private_mib=synthetic?256:512,
                    private_dump_file_mib=synthetic?256:2048,private_dump_aggregate_filesystem_mib=synthetic?256:2048,analysis_seconds_total=120,analysis_seconds_per_process_max=60,analysis_sampled_private_mib=2048,text_mib=32},
                limits="Synthetic capability uses at most one harmless bootstrap then one deliberate exception, each under the same existing60s/256MiB process and256MiB dump maximum; bootstrap failure stops before the exception. Memory bounds sample each launched process, not an instantaneous or descendant-tree maximum; automatic createdump descendants are not included. The unchanged runner separately samples the actual game. Raw dump storage alone uses a verified fixed-size non-sparse disk filesystem; its aggregate capacity includes metadata, so usable space is slightly smaller. Every raw dump/report logical length is also checked against the unchanged maximum. TMPDIR remains outside the sink. No RLIMIT_FSIZE is applied to the managed target. Analysis has a120s running budget, with bounded10s join and10s drain cleanup per terminated child. Automatic capture can add residency or fail under unchanged limits. No collection requested. Off-line state may follow the fault; optimized/unwound locals may be absent. A clean diagnostic proves neither performance nor absence of the fault."
            });
        }
        return passed?0:1;

        object PrivateIdentity(string path)
        {
            if(privateIdentities.TryGetValue(path,out object? prior))return prior;
            Require(new FileInfo(path).Length<=storage.MaximumBytes,"Raw dump/report logical size exceeds the fixed maximum");
            object identity=Identity(path);privateIdentities.Add(path,identity);return identity;
        }
    }

    private static async Task<Analysis> Analyze(string dump,string tool,string gdb,string binary,bool synthetic,string evidence)
    {
        bool dictionaryFound=false,tablesFound=false,managedComplete=false,nativeComplete=false,mayLaunch=true;
        string? managedError=null,nativeError=null;var analysisClock=Stopwatch.StartNew();
        int Remaining(){int value=120-(int)analysisClock.Elapsed.TotalSeconds;Require(value>0,"Offline analysis total deadline");return Math.Min(value,60);}
        try
        {
            string module=synthetic?"FinalizerDiagnostic.dll":"GodotSharp.dll";
            string type=synthetic?"NativeFinalizerDiagnostic.SyntheticRoot":"Godot.DisposablesTracker";
            string first=await Sos("01-stacks",new[]{"eeversion","clrthreads","clrstack -all -a -r","pe","name2ee "+module+" "+type});
            if(synthetic)
                Require(first.Contains(SyntheticMessage,StringComparison.Ordinal)&&first.Contains("NativeFinalizerDiagnostic.Program",StringComparison.Ordinal),
                    "Synthetic SOS exception and managed-stack evidence are missing");
            TypeLookup lookup=LookupType(first,module,type)??
                throw new InvalidOperationException("SOS did not uniquely resolve the exact requested type to a nonzero MethodTable");
            // Pinned SOS name2ee emits MethodTable, not EEClass. Ask dumpmt for
            // its explicit legacy EEClass; never reinterpret either pointer.
            string methodTable=await Sos("01-method-table",new[]{"dumpmt "+lookup.MethodTable});
            string ee=ClassFromMethodTable(methodTable,lookup,type)??
                throw new InvalidOperationException("SOS dumpmt did not provide a unique nonzero EEClass for the requested Name/Module");
            string second=await Sos("02-static",new[]{"dumpclass "+ee});
            Require(StaticClassMatches(second,lookup,type),"SOS dumpclass identity differs from the requested tracker type");
            Save(Path.Combine(evidence,"tracker-type.json"),new
            {
                requested_assembly=module,requested_type=type,module=lookup.Module,method_table=lookup.MethodTable,ee_class=ee,
                resolution="Exact name2ee Assembly/Name/Module -> MethodTable -> dumpmt explicit EEClass -> dumpclass identity.",
                scope="No heap search, address-kind substitution, or fallback when EEClass is unavailable."
            });
            string? dictionary=Address(second,"<OtherInstances>k__BackingField");
            Require(dictionary is not null,"SOS did not recover the static dictionary field");
            dictionaryFound=dictionary!="0x0";
            if(dictionaryFound)
            {
                string third=await Sos("03-dictionary",new[]{"dumpobj "+dictionary});
                string? tables=Address(third,"_tables");Require(tables is not null,"SOS did not recover dictionary _tables");
                tablesFound=tables!="0x0";
                if(tablesFound)
                {
                    string fourth=await Sos("04-tables",new[]{"dumpobj "+tables});
                    var commands=new List<string>();
                    foreach(string field in new[]{"_comparer","_locks","_buckets","_countPerLock"})
                    {
                        string? address=Address(fourth,field);
                        if(address is not null&&address!="0x0")commands.Add("dumpobj "+address);
                    }
                    if(commands.Count>0)await Sos("05-table-owners",commands);
                }
            }
            // Named exception rows only, strictly parsed, at most four addresses.
            // These are postmortem candidates; an optimized or unwound frame can
            // make the original fault state unavailable. No raw heap traversal.
            var exceptions=Regex.Matches(first,@"(?m)^.*System\.(?:NullReferenceException|InvalidOperationException)\s+\(?((?:0x)?[0-9a-fA-F]{8,16})\)?(?:\s|$)")
                .Select(match=>Normalize(match.Groups[1].Value)).Where(value=>value is not null and not "0x0").Distinct().Take(4).ToArray();
            string exceptionText=exceptions.Length==0?"":await Sos("06-named-exceptions",exceptions.Select(address=>"pe "+address));
            var ips=(first+"\n"+exceptionText).Split('\n')
                .Where(line=>line.Contains("System.Collections.Concurrent.",StringComparison.Ordinal)&&line.Contains("TryRemoveInternal",StringComparison.Ordinal))
                .Select(line=>line.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries))
                .Where(parts=>parts.Length>=3&&Normalize(parts[0]) is not null&&Normalize(parts[1]) is not null)
                .Select(parts=>Normalize(parts[1])!).Where(value=>value!="0x0").Distinct().Take(4).ToArray();
            if(ips.Length>0)await Sos("07-managed-ip-candidates",ips.SelectMany(ip=>new[]{"ip2md "+ip,"clru "+ip}));
            Save(Path.Combine(evidence,"fault-context-candidates.json"),new
            {
                named_exception_addresses=exceptions,try_remove_stack_ip_candidates=ips,
                scope="At most four named exception pointers and four stack-derived TryRemoveInternal IP candidates. Missing candidates are not evidence that fields were valid. GDB's current PC below is post-abort state, not necessarily the original managed null dereference."
            });
            managedComplete=true;
        }
        catch(Exception error){managedError=error.ToString();}
        // A corrupt managed type/field must not prevent independent native
        // context, but never start another child after incomplete cleanup.
        if(mayLaunch)
        {
            try
            {
                var native=await Run(gdb,new[]{"--batch","--nx","-q","-iex","set auto-load off","-iex","set debuginfod enabled off",binary,"-c",dump,
                    "-ex","set pagination off","-ex","set print frame-arguments none","-ex","info threads",
                    "-ex","thread apply all -c bt 48","-ex","info registers","-ex","x/16i $pc-16",
                    "-ex","info sharedlibrary"},evidence,SafeEnvironment(),Path.Combine(evidence,"gdb-postmortem"),Remaining(),2L*1024*1024*1024);
                mayLaunch=native.Joined&&native.Drained;
                Require(native.ExitCode==0&&mayLaunch&&native.Limit is null,"Offline native analysis did not complete");
                Require(File.ReadAllText(native.Out).Contains("Thread",StringComparison.Ordinal),"Offline native analysis did not expose thread context");
                nativeComplete=true;
            }
            catch(Exception error){nativeError=error.ToString();}
        }
        else nativeError="Skipped because an owned SOS process or pipe did not finish.";
        return new(managedComplete&&nativeComplete,managedComplete,nativeComplete,mayLaunch,dictionaryFound,tablesFound,managedError,nativeError);

        async Task<string> Sos(string label,IEnumerable<string> commands)
        {
            Require(mayLaunch,"Prior analyzer did not join/drain");
            var args=new List<string>{"analyze",dump};foreach(string command in commands){args.Add("-c");args.Add(command);}args.Add("-c");args.Add("exit");
            var child=await Run(tool,args,evidence,SafeEnvironment(),Path.Combine(evidence,"sos-"+label),Remaining(),2L*1024*1024*1024);
            mayLaunch=child.Joined&&child.Drained;
            Require(child.ExitCode==0&&mayLaunch&&child.Limit is null,"Offline SOS command did not complete:"+label);
            return File.ReadAllText(child.Out);
        }
    }

    private static async Task<Child> Run(string exe,IEnumerable<string> args,string cwd,Dictionary<string,string> env,string prefix,int seconds,long memory)
    {
        var start=new ProcessStartInfo(exe){WorkingDirectory=cwd,UseShellExecute=false,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(string arg in args)start.ArgumentList.Add(arg);start.Environment.Clear();foreach(var item in env)start.Environment[item.Key]=item.Value;
        using var process=new Process{StartInfo=start};int? pid=null,exit=null;bool joined=false,drained=false;string? limit=null;long peak=0;
        Task? output=null,error=null;var clock=Stopwatch.StartNew();Directory.CreateDirectory(Path.GetDirectoryName(prefix)!);
        try
        {
            Save(prefix+".launch.json",new
            {
                attempted_utc=DateTimeOffset.UtcNow,executable=FileObservation(exe),
                exact_executable_argument=exe,arguments=start.ArgumentList.ToArray(),working_directory=start.WorkingDirectory,
                deadline_seconds=seconds,sampled_private_memory_bytes=memory,
                scope="Recorded before Process.Start. Exact command and requested limits, not a claim that a child started or that this is its loaded runtime."
            });
            Require(process.Start(),"Child failed to start");pid=process.Id;
            output=Drain(process.StandardOutput.BaseStream,prefix+".out.txt");error=Drain(process.StandardError.BaseStream,prefix+".err.txt");
            while(!process.HasExited)
            {
                try{process.Refresh();peak=Math.Max(peak,process.PrivateMemorySize64);}catch(InvalidOperationException){}
                if(clock.Elapsed.TotalSeconds>seconds||peak>memory||Interlocked.Read(ref outputBytes)>TextLimit)
                {limit=clock.Elapsed.TotalSeconds>seconds?"deadline":peak>memory?"sampled-private-memory":"text";break;}
                await Task.Delay(100);
            }
        }
        catch(Exception exception){limit="launch-or-monitor:"+exception.GetType().Name;}
        finally
        {
            if(pid.HasValue)
            {
                try{if(!process.HasExited)process.Kill(entireProcessTree:true);}catch(Exception exception){limit??="kill:"+exception.GetType().Name;}
                try{await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(10));joined=true;exit=process.ExitCode;}
                catch(Exception exception){limit??="join:"+exception.GetType().Name;}
                if(output is not null&&error is not null)
                    try{await Task.WhenAll(output,error).WaitAsync(TimeSpan.FromSeconds(10));drained=true;}
                    catch(Exception exception){limit??="drain:"+exception.GetType().Name;}
            }
        }
        if(Interlocked.Read(ref outputBytes)>TextLimit)limit??="text"; // Also reject a fast-exit truncation after drain.
        var result=new Child(pid,exit,joined,drained,limit,peak,prefix+".out.txt",prefix+".err.txt",prefix+".launch.json");
        Save(prefix+".process.json",result);return result;

        static async Task Drain(Stream input,string path)
        {
            await using var file=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.Read);
            byte[] buffer=new byte[8192];int read;
            while((read=await input.ReadAsync(buffer))>0)
                if(Interlocked.Add(ref outputBytes,read)<=TextLimit)await file.WriteAsync(buffer.AsMemory(0,read));
        }
    }
    private static Dictionary<string,string> SafeEnvironment()
    {
        var result=new Dictionary<string,string>(StringComparer.Ordinal);
        foreach(string name in new[]{"PATH","HOME","DOTNET_ROOT","DOTNET_ROOT_X64","LANG","LC_ALL"})
            if(Environment.GetEnvironmentVariable(name) is { } value)result[name]=value;
        result["DOTNET_ROLL_FORWARD"]="LatestMinor";result["DOTNET_CLI_TELEMETRY_OPTOUT"]="1";
        result["DOTNET_NOLOGO"]="1";result["PREDATOR_ISLE_TEST_DUMMY_AUDIO"]="1";result["LP_NUM_THREADS"]="2";
        foreach(System.Collections.DictionaryEntry item in Environment.GetEnvironmentVariables())
        {
            string name=(string)item.Key;string value=(string?)item.Value??"";
            if(name.StartsWith("DOTNET_GC",StringComparison.OrdinalIgnoreCase)||name.StartsWith("COMPlus_GC",StringComparison.OrdinalIgnoreCase)||
                name is "DOTNET_HeapVerify" or "COMPlus_HeapVerify")
            {
                Require(Regex.IsMatch(value,@"\A(?:[0-9a-fA-FxX,;:\-\s]+|true|false)\z",RegexOptions.CultureInvariant),"Non-numeric inherited GC configuration cannot be silently changed or exposed:"+name);
                result[name]=value;
            }
            if(name is "DOTNET_STARTUP_HOOKS" or "CORECLR_ENABLE_PROFILING" or "CORECLR_PROFILER" or "CORECLR_PROFILER_PATH" or "LD_PRELOAD" or "LD_AUDIT" or "LD_LIBRARY_PATH")
                Require(string.IsNullOrEmpty(value)||value=="0","Unexpected inherited code injection/profiler configuration:"+name);
        }
        return result;
    }
    private sealed record TypeLookup(string Module,string MethodTable);
    private static TypeLookup? LookupType(string text,string assembly,string type)
    {
        if(UniqueLabel(text,"Assembly")!=assembly||UniqueLabel(text,"Name")!=type)return null;
        string? module=NonzeroLabelAddress(text,"Module"),methodTable=NonzeroLabelAddress(text,"MethodTable");
        return module is null||methodTable is null?null:new(module,methodTable);
    }
    private static string? ClassFromMethodTable(string text,TypeLookup lookup,string type)=>
        UniqueLabel(text,"Name")==type&&NonzeroLabelAddress(text,"Module")==lookup.Module?ClassAddress(text):null;
    private static bool StaticClassMatches(string text,TypeLookup lookup,string type)=>
        UniqueLabel(text,"Class Name")==type&&NonzeroLabelAddress(text,"Module")==lookup.Module&&
        NonzeroLabelAddress(text,"Method Table")==lookup.MethodTable;
    private static string? ClassAddress(string text)=>NonzeroLabelAddress(text,"EEClass");
    private static string? NonzeroLabelAddress(string text,string label)
    {
        string? value=UniqueLabel(text,label);
        if(value is null||!Regex.IsMatch(value,@"\A(?:0[xX])?[0-9a-fA-F]{1,16}\z",RegexOptions.CultureInvariant))return null;
        string? address=Normalize(value);return address is null or "0x0"?null:address;
    }
    private static string? UniqueLabel(string text,string label)
    {
        // Count all label rows before parsing; a second malformed row is still
        // ambiguous and must not be discarded in favour of one valid address.
        var matches=Regex.Matches(text,@"(?m)^[ \t]*"+Regex.Escape(label)+@":[ \t]*([^\r\n]*)\r?$");
        return matches.Count==1?matches[0].Groups[1].Value.Trim():null;
    }
    private static int TypeLookupChecks()
    {
        const string assembly="FinalizerDiagnostic.dll",type="NativeFinalizerDiagnostic.SyntheticRoot";
        // Exact type-result block in the complete7540-byte SOS output from
        // run46704510477. Its original SHA256 is714bd6e0b23784bb429539c8202018f484b79a8c17be156c03025ecfd07a583c.
        const string observed="Module:      00007faa89aacec8\nAssembly:    FinalizerDiagnostic.dll\n"+
            "Token:       0000000002000017\nMethodTable: 00007faa89b04ce8\nName:        NativeFinalizerDiagnostic.SyntheticRoot\n";
        int checks=0;TypeLookup? actual=LookupType(observed,assembly,type);
        Check(actual is {Module:"0x7faa89aacec8",MethodTable:"0x7faa89b04ce8"},"Observed name2ee resolves exact method table");
        Check(ClassAddress(observed) is null,"Observed method table is not an EEClass result");
        Check(LookupType(observed.Replace("\n","\r\n",StringComparison.Ordinal),assembly,type)==actual,"CRLF result");
        Check(LookupType(observed.Replace("MethodTable: 00007faa89b04ce8\n","",StringComparison.Ordinal),assembly,type) is null,"Missing method table");
        Check(LookupType(observed.Replace("00007faa89b04ce8","0000000000000000",StringComparison.Ordinal),assembly,type) is null,"Zero method table");
        Check(LookupType(observed.Replace("00007faa89b04ce8","<not loaded yet>",StringComparison.Ordinal),assembly,type) is null,"Malformed method table");
        Check(LookupType(observed.Replace("00007faa89b04ce8","10000000000000000",StringComparison.Ordinal),assembly,type) is null,"Overflow method table");
        Check(LookupType(observed+"MethodTable: 00007faa89b04ce8\n",assembly,type) is null,"Duplicate method table");
        Check(LookupType(observed+"MethodTable: invalid\n",assembly,type) is null,"Malformed duplicate is ambiguous");
        Check(LookupType(observed+observed,assembly,type) is null,"Multiple type matches");
        Check(LookupType(observed,assembly,type+"Suffix") is null,"Exact type name required");
        Check(LookupType(observed,"Other.dll",type) is null,"Exact assembly required");
        Check(LookupType(observed.Replace("00007faa89aacec8","0000000000000000",StringComparison.Ordinal),assembly,type) is null,"Zero module");
        var lookup=new TypeLookup("0x7faa89aacec8","0x7faa89b04ce8");
        // Constructed fixtures from the pinned native DumpMT/DumpClass output
        // schema; these EEClass bytes are test data, not a captured dump value.
        const string table="Parent: 00007faa88e05ad0\nEEClass: 00007faa89aec8b0\n"+
            "Module: 00007faa89aacec8\nName: NativeFinalizerDiagnostic.SyntheticRoot\n";
        Check(ClassFromMethodTable(table,lookup,type)=="0x7faa89aec8b0","Explicit dumpmt EEClass");
        Check(ClassFromMethodTable(table.Replace("00007faa89aacec8","00007faa89aacec9",StringComparison.Ordinal),lookup,type) is null,"Dumpmt module binding");
        Check(ClassFromMethodTable(table,lookup,type+"Suffix") is null,"Dumpmt type binding");
        Check(ClassFromMethodTable(table.Replace("EEClass:","MethodTable:",StringComparison.Ordinal),lookup,type) is null,"Never substitute method table for EEClass");
        Check(ClassAddress("EEClass: 0x0\n") is null,"Zero EEClass");
        Check(ClassAddress("EEClass: 1234\nEEClass: 1234\n") is null,"Duplicate EEClass");
        Check(ClassAddress("EEClass: 1234\nEEClass: invalid\n") is null,"Malformed duplicate EEClass");
        Check(ClassAddress("EEClass: 10000000000000000\n") is null,"Overflow EEClass");
        const string fields="Class Name: NativeFinalizerDiagnostic.SyntheticRoot\nModule: 00007faa89aacec8\nMethod Table: 00007faa89b04ce8\n";
        Check(StaticClassMatches(fields,lookup,type),"Dumpclass identity binding");
        Check(!StaticClassMatches(fields.Replace("00007faa89b04ce8","00007faa89b04ce9",StringComparison.Ordinal),lookup,type),"Dumpclass rejects different method table");
        Check(!StaticClassMatches(fields,lookup,type+"Suffix"),"Dumpclass rejects different type");
        Check(!StaticClassMatches(fields.Replace("00007faa89aacec8","00007faa89aacec9",StringComparison.Ordinal),lookup,type),"Dumpclass rejects different module");
        return checks;
        void Check(bool condition,string name){Require(condition,"SOS lookup check: "+name);checks++;}
    }
    private static string? Address(string text,string field)
    {
        var lines=text.Split('\n').Where(line=>line.TrimEnd().EndsWith(" "+field,StringComparison.Ordinal)).ToArray();
        if(lines.Length!=1)return null;
        var parts=lines[0].Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries);
        return parts.Length>=2?Normalize(parts[^2]):null;
    }
    private static string? Normalize(string text)=>ulong.TryParse(text.StartsWith("0x",StringComparison.OrdinalIgnoreCase)?text[2..]:text,
        NumberStyles.AllowHexSpecifier,CultureInfo.InvariantCulture,out ulong value)?"0x"+value.ToString("x",CultureInfo.InvariantCulture):null;
    private static object Identity(string path){using var file=File.OpenRead(path);return new{path=Path.GetFullPath(path),bytes=file.Length,sha256=Convert.ToHexString(SHA256.HashData(file)).ToLowerInvariant()};}
    private static void CopyText(string source,string target)
    {
        Require(new FileInfo(source).Length<=TextLimit,"Text input exceeds the capture limit");
        string text=File.ReadAllText(source);
        // Child environment is allowlisted. This is an additional publication filter, not an engine-error exemption.
        text=Regex.Replace(text,@"(?i)(?:github_pat_[A-Za-z0-9_]+|gh[pousr]_[A-Za-z0-9]+|Bearer\s+[A-Za-z0-9_.\-]+)","[REDACTED_CREDENTIAL_PATTERN]");
        Require(Interlocked.Add(ref outputBytes,Encoding.UTF8.GetByteCount(text))<=TextLimit,"Combined diagnostic text limit");
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);File.WriteAllText(target,text,new UTF8Encoding(false));
    }
    private static void Save(string path,object value){Directory.CreateDirectory(Path.GetDirectoryName(path)!);File.WriteAllText(path,JsonSerializer.Serialize(value,JsonOptions),new UTF8Encoding(false));}
    private static void Require(bool value,string message){if(!value)throw new InvalidOperationException(message);}
}
