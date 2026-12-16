using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

// The standalone throughput controller operates on either compared checkout;
// its own checks use only temporary files and owned .NET child processes.
if (args.Length > 0 && args[0] == "throughput-capture") return await ThroughputCapture.RunAsync(args[1..]);
if (args.Length > 0 && args[0] == "throughput-controller-checks") return await ThroughputCaptureChecks.RunAsync(args[1..]);
if (args.Length > 0 && args[0] == "throughput-controller-child") return await ThroughputCaptureChecks.ChildAsync(args[1..]);
if (args.Length > 0 && args[0] == "native-guard-checks") return NativeCheckGuardChecks.Run(args[1..]);

var root = new DirectoryInfo(Directory.GetCurrentDirectory());
while (root != null && !File.Exists(Path.Combine(root.FullName, "project.godot"))) root = root.Parent;
if (root == null) throw new InvalidOperationException("Run from inside the Predator Isle project.");
string project = root.FullName;
string assembly = Path.Combine(project, ".godot", "mono", "temp", "bin", "Debug", "PredatorIsle.dll");
var compileSources = new[] { "scripts/csharp", "tools/csharp" }.SelectMany(folder => Directory.EnumerateFiles(Path.Combine(project, folder), "*.cs", SearchOption.AllDirectories));
if (!File.Exists(assembly) || compileSources.Any(path => File.GetLastWriteTimeUtc(path) > File.GetLastWriteTimeUtc(assembly)))
    throw new InvalidOperationException("Build PredatorIsle.csproj before running checks; the game assembly is missing or older than its C# sources.");
string? engineOverride = Environment.GetEnvironmentVariable("GODOT_BIN");
string engine = string.IsNullOrWhiteSpace(engineOverride)
    ? Path.Combine(project, ".tools", OperatingSystem.IsWindows() ? "Godot_v4.6.1-stable_mono_win64" : "Godot_v4.6.1-stable_mono_linux_x86_64",
        OperatingSystem.IsWindows() ? "Godot_v4.6.1-stable_mono_win64.exe" : "Godot_v4.6.1-stable_mono_linux.x86_64")
    : Path.GetFullPath(engineOverride);
if (!File.Exists(engine)) throw new FileNotFoundException("Godot 4.6.1 .NET is required. Set GODOT_BIN to its executable or install it in the local .tools folder.", engine);
string assemblySha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(assembly))).ToLowerInvariant();
string? testRenderer=Environment.GetEnvironmentVariable("PREDATOR_ISLE_TEST_RENDER_METHOD");
string? allocationBaseline=Environment.GetEnvironmentVariable("PREDATOR_ISLE_TEST_ALLOCATION_BASELINE");
string[] allocationArguments=string.IsNullOrWhiteSpace(allocationBaseline)
    ?new[]{"transition-allocation-only"}:new[]{"transition-allocation-only","allocation-baseline="+Path.GetFullPath(allocationBaseline)};
string? caveInterestBaseline=Environment.GetEnvironmentVariable("PREDATOR_ISLE_TEST_CAVE_INTEREST_BASELINE");
string[] caveInterestArguments=string.IsNullOrWhiteSpace(caveInterestBaseline)
    ?new[]{"cave-entrance-proximity-only"}:new[]{"cave-entrance-proximity-only","cave-interest-allocation-baseline="+Path.GetFullPath(caveInterestBaseline)};
string? caveFitBaseline=Environment.GetEnvironmentVariable("PREDATOR_ISLE_TEST_CAVE_FIT_BASELINE");
string[] caveFitArguments=string.IsNullOrWhiteSpace(caveFitBaseline)
    ?new[]{"cave-border-fit-only"}:new[]{"cave-border-fit-only","cave-fit-baseline="+Path.GetFullPath(caveFitBaseline)};
string? islandBaseline=Environment.GetEnvironmentVariable("PREDATOR_ISLE_TEST_ISLAND_BASELINE");
string[] islandArguments=string.IsNullOrWhiteSpace(islandBaseline)
    ?new[]{"terrain-island-invariants-only"}:new[]{"terrain-island-invariants-only","island-baseline="+Path.GetFullPath(islandBaseline)};
// These formerly direct CI invocations retain their scene arguments and
// workflow deadlines, while using the same error/report checks as older modes.
// The workflow's shared step deadline still bounds a sequence of modes.
const string migrationScene="res://tools/csharp/migration_checks.tscn";
var sceneModes=new Dictionary<string,(string Scene,string Report,string[] Arguments,bool Rendered,bool CapFrames,int Deadline)>(StringComparer.Ordinal)
{
    ["network-routes"]=(migrationScene,"network-routes",new[]{"network-routes-only"},false,false,360),
    ["network-known-facets"]=("res://tools/csharp/cave_generation_safety_survey.tscn","cave-generation-safety-known-facets",new[]{"known-facets"},false,false,360),
    ["network-quality"]=(migrationScene,"network-quality",new[]{"network-quality-only"},false,false,360),
    ["network-quality-synthetic"]=(migrationScene,"network-quality-synthetic",new[]{"network-quality-synthetic-only"},false,false,360),
    ["network-quality-world"]=(migrationScene,"network-quality-world",new[]{"network-quality-world-only"},false,false,360),
    ["cave-streaming-repair"]=(migrationScene,"cave-streaming-repair",new[]{"cave-streaming-repair-only"},false,false,360),
    ["cave-streaming-focused"]=(migrationScene,"cave-streaming-focused",new[]{"cave-streaming-focused-only"},false,false,360),
    ["cave-lifetime"]=(migrationScene,"cave-lifetime",new[]{"cave-lifetime-only"},false,false,180),
    ["cave-stopped-stream"]=(migrationScene,"cave-stopped-stream",new[]{"cave-stopped-stream-only"},false,false,360),
    ["cave-material-encoding"]=(migrationScene,"cave-material-encoding",new[]{"cave-material-encoding-only"},false,false,360),
    ["terrain-resource-scope"]=(migrationScene,"terrain-resource-scope",new[]{"terrain-resource-scope-only"},false,false,360),
    ["cave-entrance-proximity"]=(migrationScene,"cave-entrance-proximity",caveInterestArguments,false,false,360),
    ["cave-border-fit"]=("res://tools/csharp/collision_preparation_check.tscn","cave-border-fit",caveFitArguments,false,false,360),
    ["cliff-refresh-lifetime"]=("res://tools/csharp/collision_preparation_check.tscn","cliff-refresh-lifetime",new[]{"cliff-refresh-lifetime-only"},false,false,180),
    ["cave-saved-configuration"]=(migrationScene,"cave-saved-configuration",new[]{"cave-saved-configuration-only"},false,false,360),
    ["terrain-saved-configuration-owner"]=(migrationScene,"terrain-saved-configuration-owner",new[]{"terrain-saved-configuration-owner-only"},false,false,360),
    ["terrain-worker-settings"]=(migrationScene,"terrain-worker-settings",new[]{"terrain-worker-settings-only"},false,false,180),
    ["terrain-island-invariants"]=(migrationScene,"terrain-island-invariants",islandArguments,false,false,180),
    ["terrain-transition-allocation"]=("res://tools/csharp/collision_preparation_check.tscn","transition-allocation",allocationArguments,false,false,360),
    ["terrain-stopped-flight-references"]=(migrationScene,"terrain-stopped-flight-references",new[]{"terrain-stopped-flight-references-only"},false,false,360),
    ["cave-integration"]=(migrationScene,"cave-integration",new[]{"cave-integration-only"},false,false,360),
    ["cave-authority"]=(migrationScene,"cave-authority",new[]{"cave-authority-only"},false,false,360),
    ["live-cave-from-deep"]=(migrationScene,"live-cave-from-deep",new[]{"live-cave-from-deep"},false,true,360),
    ["cave-player-walk"]=(migrationScene,"cave-player-walk",new[]{"cave-player-walk"},false,true,360),
    ["live-procedural-cave"]=(migrationScene,"live-procedural-cave",new[]{"live-procedural-cave"},false,true,360),
    ["player-movement"]=("res://tools/csharp/player_movement_check.tscn","player-movement",Array.Empty<string>(),false,true,90),
    ["player-world-startup"]=("res://tools/csharp/player_movement_check.tscn","player-world-startup",new[]{"player-world-startup"},false,true,210),
    ["player-world-visual"]=("res://tools/csharp/player_movement_check.tscn","player-world-visual",new[]{"player-world-visual"},true,true,360),
    ["live-cave-stop-settlement"]=(migrationScene,"live-cave-stop-settlement",new[]{"live-cave-stop-settlement"},false,true,360),
    ["terrain-restart"]=("res://tools/csharp/terrain_restart_checks.tscn","terrain-restart",Array.Empty<string>(),false,true,360),
    ["terrain-restart-rendered"]=("res://tools/csharp/terrain_restart_checks.tscn","terrain-restart",Array.Empty<string>(),true,true,480),
    // Includes the production terrain/beach material and four connected-shore
    // phases as well as the original ocean optics and coverage fixture.
    ["ocean-surface"]=(migrationScene,"ocean-surface",new[]{"ocean-surface"},true,false,420),
    ["ocean-reference"]=(migrationScene,"ocean-reference",new[]{"ocean-reference"},true,false,420),
    ["worker-exit-fence"]=(migrationScene,"worker-exit-fence",new[]{"worker-exit-fence"},false,false,90),
    ["shoreline-field"]=(migrationScene,"shoreline-field",new[]{"shoreline-field"},false,false,90),
    ["terrain-material-distance"]=("res://tools/csharp/terrain_material_distance.tscn","material-distance-"+testRenderer,Array.Empty<string>(),true,false,360),
    ["terrain-flight"]=("res://tools/csharp/terrain_flight_observed.tscn","terrain-flight",new[]{"frame-pacing","frame-pacing-fixture","warm","audit-ground","flight-evidence-label=terrain-flight"},false,true,300),
    ["terrain-turn-settle"]=("res://tools/csharp/terrain_flight_observed.tscn","terrain-turn-settle",new[]{"frame-pacing","frame-pacing-fixture","warm","audit-ground","long-flight","turn","settle","flight-evidence-label=terrain-turn-settle"},false,true,300),
    ["terrain-distance-startup"]=("res://tools/csharp/terrain_flight_check.tscn","terrain-outer-distance-startup",new[]{"five-layers"},false,true,300),
    ["terrain-high-altitude-route"]=("res://tools/csharp/terrain_ownership_route_check.tscn","terrain-high-altitude-route",new[]{"terrain-streaming-history"},false,true,420),
    ["terrain-high-altitude-rendered"]=("res://tools/csharp/terrain_ownership_route_check.tscn","terrain-high-altitude-rendered",new[]{"ownership-route-rendered","terrain-streaming-history"},true,true,600)
};
// Individually measured phases retain the same default 180s/2-GiB
// limits (300s for software Vulkan) as the original GPU-materials check.
string[] oceanPhases={"coverage","refraction","breakers","appearance","shoreline"};
foreach(string phase in oceanPhases)
{
    string mode="ocean-surface-"+phase;
    sceneModes[mode]=(migrationScene,mode,new[]{"ocean-surface","ocean-phase="+phase},true,false,
        testRenderer is "forward_plus" or "mobile"?300:180);
}
string[] modes = args.Length == 0 || args.SequenceEqual(new[] { "all" }) ? new[] { "blob", "authority", "lifecycle", "rings", "sampling", "gpu-pipeline", "collision", "gpu-queues", "gpu-sampler", "gpu-terrain", "general", "field", "worker", "network", "discovery", "samplers", "placement", "tissue", "beach", "coast", "tropical", "startup" } : args;
static bool IsCaveScene(string mode) => mode.StartsWith("gpu-cave-scene-",StringComparison.Ordinal)
    &&mode.Length=="gpu-cave-scene-".Length+1&&mode[^1] is >= '0' and <= '7';
if (modes.Any(mode => !sceneModes.ContainsKey(mode)&&!IsCaveScene(mode)&&!(mode.StartsWith("gpu-biome-",StringComparison.Ordinal)&&
    new[] {"grass","forest","savanna","swamp","jungle","mountain","tropical","badlands","quarry",
        "wise_mountains","volcanic","spore_forest","radiation_wasteland","crystal_wastes",
        "insect_colony","alien_infected"}.Contains(mode["gpu-biome-".Length..])) && !new[] { "blob", "authority", "lifecycle", "rings", "sampling", "sampling-benchmark", "terrain-performance", "quarry", "runner-race", "gpu-sampler", "gpu-vertex", "gpu-extension", "gpu-materials", "gpu-caves", "cave-payload", "gpu-all-biomes", "cave-biomes", "gpu-pipeline", "gpu-queues", "gpu-terrain", "collision", "general", "field", "worker", "startup-reference", "startup-grid", "startup-shared", "startup-path", "startup-vulkan", "startup-vulkan-grid", "startup", "network", "discovery", "samplers", "placement", "tissue", "beach", "coast", "tropical" }.Contains(mode))) throw new ArgumentException("Modes: blob, authority, lifecycle, rings, sampling, sampling-benchmark, terrain-performance, gpu-sampler, gpu-pipeline, gpu-queues, gpu-terrain, gpu-caves, gpu-cave-scene-0..7, collision, general, field, worker, startup, network, samplers, placement, tissue, beach, coast, tropical, or all.");
var records = new List<object>();
string logDirectory = Path.Combine(project, ".godot", "csharp_checks", DateTime.UtcNow.ToString("yyyyMMddTHHmmssfff")); Directory.CreateDirectory(logDirectory);
bool passed = true;
// The usual 2-GiB bound protects game checks. Mesa's software Vulkan backend
// can allocate multiple GiB during renderer initialization, so CI may request
// a larger *bounded* limit without changing the default gameplay acceptance.
long memoryLimitMiB=2048;
if(long.TryParse(Environment.GetEnvironmentVariable("PREDATOR_ISLE_TEST_MEMORY_MIB"),out long requestedMiB)
    && requestedMiB is >=2048 and <=6144)
    memoryLimitMiB=requestedMiB;
if(modes.Any(mode=>sceneModes.TryGetValue(mode,out var scene)&&scene.Rendered)&&
    testRenderer is not ("gl_compatibility" or "forward_plus" or "mobile"))
    throw new ArgumentException("Rendered scene modes require PREDATOR_ISLE_TEST_RENDER_METHOD=gl_compatibility, forward_plus, or mobile.");
// Preserve the complete 32+8 survey while running its two independent
// cohorts in separate owned processes with the unchanged 360s/2GiB bounds.
// Both must pass; the world cohort retains its multiple-network requirement,
// and synthetic retains all aggregate depth, coverage and admission gates.
modes=modes.SelectMany(mode=>mode=="network-quality"?
    new[]{"network-quality-synthetic","network-quality-world"}:new[]{mode}).ToArray();
// Preserve the comprehensive legacy command without accumulating unrelated
// shader compiler allocations within one native renderer process.
modes = modes.SelectMany(mode => mode == "gpu-materials"
    ? new[]{"gpu-materials"}.Concat(oceanPhases.Select(phase=>"ocean-surface-"+phase)).ToArray()
    : new[]{mode}).ToArray();
// Godot workers often exit between WaitForExit(500) and a memory probe.
// A process lifetime race is not a failed terrain assertion; the runner must
// still collect the child exit code and its semantic report.
static bool TrySampleRunningMemory(Process process,out long sampledBytes)
{
    sampledBytes=0;
    try
    {
        process.Refresh();
        if(process.HasExited)return false;
        sampledBytes=process.PrivateMemorySize64;
        return true;
    }
    catch(InvalidOperationException) when(process.HasExited){return false;}
}
static void StopOwnedProcess(Process process)
{
    try{if(!process.HasExited)process.Kill(entireProcessTree:true);}
    catch(InvalidOperationException) when(process.HasExited){}
}
static bool HasPassedOwnedReport(string path,string mode,string assemblyHash,DateTime started)
{
    try
    {
        // Diagnose post-test exit stalls only. Do not interrupt a slow render
        // or attach during the ordinary few seconds of native teardown.
        DateTime written=File.GetLastWriteTimeUtc(path);
        if(written<started.AddSeconds(-2)||written>DateTime.UtcNow.AddSeconds(-10))return false;
        using var report=JsonDocument.Parse(File.ReadAllText(path));
        var reportRoot=report.RootElement;
        return reportRoot.GetProperty("passed").GetBoolean()&&reportRoot.GetProperty("mode").GetString()==mode&&
            reportRoot.GetProperty("assembly_sha256").GetString()==assemblyHash;
    }
    catch(Exception error) when(error is IOException or UnauthorizedAccessException or JsonException or
        InvalidOperationException or KeyNotFoundException){return false;}
}
static async Task CaptureOwnedNativeStacks(Process target,string enginePath,string capturePrefix)
{
    var clock=Stopwatch.StartNew();
    var log=new StringBuilder($"Native stack snapshot UTC={DateTime.UtcNow:O}\nOwned Godot PID={target.Id}\nEngine={enginePath}\n");
    Process? debugger=null;
    Task<string>? stdout=null,stderr=null;
    try
    {
        if(target.HasExited){log.AppendLine("Owned process exited before debugger attachment.");return;}
        // sudo is noninteractive and scoped to this debugger. A root-owned
        // timeout can clean up GDB even when Linux restricts sibling ptrace.
        // Seven seconds plus a one-second hard-kill grace fits within the
        // nine-second observer budget; the Godot watchdog keeps running.
        var start=new ProcessStartInfo("/usr/bin/sudo")
        {UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(string argument in new[]{"-n","/usr/bin/timeout","--signal=TERM","--kill-after=1s","7s",
            "/usr/bin/gdb","--nx","--batch","--quiet","-iex","set debuginfod enabled off",
            "-ex","set pagination off","-ex","set print frame-arguments none",
            "-ex",$"attach {target.Id}","-ex","info threads","-ex","thread apply all bt 40",
            "-ex","info sharedlibrary","-ex","detach","-ex","quit"})start.ArgumentList.Add(argument);
        debugger=Process.Start(start)??throw new IOException("Could not start owned stack observer.");
        stdout=debugger.StandardOutput.ReadToEndAsync();stderr=debugger.StandardError.ReadToEndAsync();
        await Task.WhenAll(debugger.WaitForExitAsync(),stdout,stderr).WaitAsync(
            TimeSpan.FromSeconds(Math.Max(.001,9-clock.Elapsed.TotalSeconds)));
        log.AppendLine($"Debugger exit={debugger.ExitCode}; elapsed_ms={clock.Elapsed.TotalMilliseconds:F1}");
    }
    catch(Exception error){log.AppendLine("Stack observer unavailable: "+error.Message);}
    finally
    {
        if(debugger is not null)
        {
            try{StopOwnedProcess(debugger);}
            catch(Exception error){log.AppendLine("Observer cleanup: "+error.Message);}
            if(stdout?.IsCompletedSuccessfully==true)log.Append(stdout.Result);
            if(stderr?.IsCompletedSuccessfully==true)log.Append(stderr.Result);
            debugger.Dispose();
        }
        // This is separate diagnostic evidence. It cannot replace or suppress
        // the owned engine's timeout, exit code, errors or semantic gates.
        try{await File.WriteAllTextAsync(capturePrefix+".native-stacks.log",log.ToString());}
        catch(Exception error){Console.Error.WriteLine("Could not retain native stack snapshot: "+error.Message);}
    }
}
// This standalone probe validates that a short-lived child can exit before
// or during memory collection without crashing the entire check launcher.
if (modes.SequenceEqual(new[] { "runner-race" }))
{
    for(int attempt=0;attempt<24;attempt++)
    {
        var info=new ProcessStartInfo("dotnet")
        {
            RedirectStandardOutput=true,RedirectStandardError=true,
            UseShellExecute=false,CreateNoWindow=true
        };
        info.ArgumentList.Add("--version");
        using var quick=Process.Start(info)??throw new IOException("Could not launch short-lived runtime probe.");
        while(!quick.WaitForExit(1))
            if(!TrySampleRunningMemory(quick,out _))break;
        quick.WaitForExit();
        if(TrySampleRunningMemory(quick,out _)||quick.ExitCode!=0)
            throw new InvalidOperationException("Short-lived process exit/memory probe failed.");
    }
    Console.WriteLine("runner-race: PASS (24 short-lived child processes)");
    return 0;
}
int modeIndex = 0;
ThroughputCapture.Snapshot? invocationInputs=null;
foreach (string mode in modes)
{
    string prefix = Path.Combine(logDirectory, $"{++modeIndex:00}_{mode}");
    bool explicitScene=sceneModes.TryGetValue(mode,out var sceneMode);
    string reportName=explicitScene?sceneMode.Report:mode.StartsWith("startup",StringComparison.Ordinal)?"startup":mode;
    string reportPath=Path.Combine(project,"data","csharp_check_"+reportName+"_latest.json");
    // A checked-in report or an earlier renderer's report must never satisfy
    // this invocation. Completed reports are archived per mode below.
    File.Delete(reportPath);
    var start = new ProcessStartInfo(engine) { WorkingDirectory = project, UseShellExecute = false, CreateNoWindow = true,
        WindowStyle = ProcessWindowStyle.Hidden, RedirectStandardOutput = true, RedirectStandardError = true };
    foreach (string argument in new[] { "--path", project, "--log-file", prefix + ".engine.log" }) start.ArgumentList.Add(argument);
    // The virtual X runner lacks an ALSA device. The test may select
    // Godot's Dummy audio driver rather than masking any other engine error.
    if (explicitScene||Environment.GetEnvironmentVariable("PREDATOR_ISLE_TEST_DUMMY_AUDIO") == "1")
    { start.ArgumentList.Add("--audio-driver"); start.ArgumentList.Add("Dummy"); }
    if (explicitScene?sceneMode.Rendered:mode is "general" or "lifecycle" or "gpu-sampler" or "gpu-vertex" or "gpu-extension" or "gpu-materials" or "gpu-caves" or "gpu-queues" or "gpu-terrain" || mode.StartsWith("startup",StringComparison.Ordinal)||IsCaveScene(mode)) { start.ArgumentList.Add("--windowed"); start.ArgumentList.Add("--resolution"); start.ArgumentList.Add(mode=="player-world-visual"?"1280x720":explicitScene?"320x180":"640x360"); }
    else
    {
        start.ArgumentList.Add("--headless");
        // A renderer matrix may also run numerical and movement checks.
        // Keep its renderer assertion on rendered suites only; inheriting it
        // here incorrectly rejects a deliberately headless engine instance.
        start.Environment.Remove("PREDATOR_ISLE_TEST_RENDER_METHOD");
    }
    if(explicitScene&&sceneMode.CapFrames){start.ArgumentList.Add("--max-fps");start.ArgumentList.Add("60");}
    // Explicitly select the renderer for renderer-specific migration suites.
    // The project setting is not the test contract and can change independently.
    // Without a test override, preserve the user's saved renderer.
    bool renderedMigration=explicitScene?sceneMode.Rendered:IsCaveScene(mode)||mode is "general" or "gpu-sampler" or "gpu-vertex" or "gpu-extension" or "gpu-materials" or "gpu-caves" or "gpu-terrain" or "gpu-queues";
    if(renderedMigration && (testRenderer is "gl_compatibility" or "forward_plus" or "mobile"))
    {
        start.ArgumentList.Add("--rendering-method"); start.ArgumentList.Add(testRenderer);
        start.ArgumentList.Add("--rendering-driver"); start.ArgumentList.Add(testRenderer=="gl_compatibility"?"opengl3":"vulkan");
    }
    if(mode is "startup" or "lifecycle")start.ArgumentList.Add("--verbose");
    if(mode.StartsWith("startup-vulkan",StringComparison.Ordinal)){start.ArgumentList.Add("--rendering-method");start.ArgumentList.Add("forward_plus");start.ArgumentList.Add("--rendering-driver");start.ArgumentList.Add("vulkan");}
    start.ArgumentList.Add(explicitScene?sceneMode.Scene:mode == "authority" ? "res://tools/csharp/authority_runtime_check.tscn" : mode == "lifecycle" ? "res://tools/csharp/render_lifecycle_check.tscn" : mode.StartsWith("startup",StringComparison.Ordinal) ? "res://tools/csharp/startup_check.tscn" : migrationScene);
    if(explicitScene&&sceneMode.Arguments.Length>0)
    {start.ArgumentList.Add("--");foreach(string argument in sceneMode.Arguments)start.ArgumentList.Add(argument);}
    if (mode is "blob" or "rings" or "sampling" or "sampling-benchmark" or "terrain-performance" or "quarry" or "gpu-sampler" or "gpu-vertex" or "gpu-extension" or "gpu-materials" or "gpu-caves" or "gpu-all-biomes" or "cave-biomes" or "cave-payload" or "gpu-pipeline" or "gpu-queues" or "gpu-terrain" or "collision" or "field" or "worker" or "network" or "discovery" or "samplers" or "placement" or "tissue" or "beach" or "coast" or "tropical" || mode.StartsWith("gpu-biome-",StringComparison.Ordinal)||IsCaveScene(mode)) { start.ArgumentList.Add("--"); start.ArgumentList.Add(mode + "-only"); }
    if(mode=="gpu-materials")start.ArgumentList.Add("terrain-materials-only");
    if(mode=="startup-reference"){start.ArgumentList.Add("--");start.ArgumentList.Add("terrain-render=cpu");start.ArgumentList.Add("terrain-generation=cpu");start.ArgumentList.Add("terrain-shared-samples=off");}
    if(mode is "startup-grid" or "startup-vulkan-grid"){start.ArgumentList.Add("--");start.ArgumentList.Add("terrain-render=grid");}
    if(mode=="startup-path"){start.ArgumentList.Add("--");start.ArgumentList.Add("terrain-path-check");}
    if(mode=="startup-shared"){start.ArgumentList.Add("--");start.ArgumentList.Add("terrain-render=cpu");start.ArgumentList.Add("terrain-shared-samples=on");}
    // The complete fixed cave cohort performs collision extraction for 40
    // generated regions, in addition to the route parity fixtures. Its
    // semantic watchdog is separate from the terrain performance assertions.
    // The full material comparison also needs extra time on software Vulkan.
    // All memory limits and individual semantic assertions remain unchanged.
    int deadlineSeconds=explicitScene?sceneMode.Deadline:mode=="network" ? 360 :
        mode=="gpu-materials" && (testRenderer is "forward_plus" or "mobile") ? 300 :
        mode=="gpu-sampler" && (testRenderer is "forward_plus" or "mobile") ? 240 : 180;
    DateTime started = DateTime.UtcNow; long peak = 0; string failure = "";
    int? nativePid=null,nativeExitCode=null;bool nativeJoined=false,pipesDrained=false;
    DateTime? nativeCompletedUtc=null;
    string output="",errors="";string? engineLog=null;
    var guardOptions=new ThroughputCapture.Options(project,mode,logDirectory,engine);
    var before=NativeCheckGuards.CaptureAndSave(guardOptions,prefix+".inputs-before.json");
    var preflight=NativeCheckGuards.BeforeFailures(before,assemblySha256,invocationInputs);
    ThroughputCapture.Snapshot after;
    try
    {
        if(preflight.Length>0)failure=string.Join("\n",preflight);
        else
        {
            invocationInputs??=before;
            using var process=new Process{StartInfo=start};
            Task<string>? stdout=null,stderr=null;
            bool nativeStacksEnabled=OperatingSystem.IsLinux()&&
                Environment.GetEnvironmentVariable("PREDATOR_ISLE_TEST_NATIVE_STACKS")=="1";
            Task? nativeStacks=null;
            try
            {
                started=DateTime.UtcNow;
                if(!process.Start())throw new IOException("Could not start owned Godot check.");
                nativePid=process.Id;
                stdout=process.StandardOutput.ReadToEndAsync();stderr=process.StandardError.ReadToEndAsync();
                while(!process.WaitForExit(500))
                {
                    if(!TrySampleRunningMemory(process,out long usedBytes))break;
                    peak=Math.Max(peak,usedBytes);
                    double elapsed=(DateTime.UtcNow-started).TotalSeconds;
                    if(nativeStacksEnabled&&nativeStacks is null&&elapsed>=deadlineSeconds-15&&elapsed<deadlineSeconds-11&&
                        HasPassedOwnedReport(reportPath,reportName,assemblySha256,started))
                        nativeStacks=CaptureOwnedNativeStacks(process,engine,prefix);
                    if((DateTime.UtcNow-started).TotalSeconds>deadlineSeconds||usedBytes>memoryLimitMiB*1024L*1024)
                    {
                        failure=$"Owned check exceeded its {deadlineSeconds}-second/{memoryLimitMiB}MiB bound.";
                        break;
                    }
                }
            }
            finally
            {
                if(nativePid.HasValue)
                {
                    // A failed kill request must not skip the subsequent join
                    // and drain. These cleanup bounds add no native work time.
                    try{StopOwnedProcess(process);}
                    catch(Exception error){failure+=" Owned termination request failed: "+error.Message;}
                    try
                    {
                        await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(10));
                        nativeExitCode=process.ExitCode;nativeJoined=true;nativeCompletedUtc=DateTime.UtcNow;
                    }
                    catch(Exception error){failure+=" Owned native process did not join: "+error.Message;}
                    if(nativeStacks is not null)
                    {
                        try{await nativeStacks.WaitAsync(TimeSpan.FromSeconds(10));}
                        catch(Exception error){failure+=" Native stack observer did not finish: "+error.Message;}
                    }
                    if(stdout is not null&&stderr is not null)
                    {
                        try
                        {
                            string[] captured=await Task.WhenAll(stdout,stderr).WaitAsync(TimeSpan.FromSeconds(10));
                            output=captured[0];errors=captured[1];pipesDrained=true;
                        }
                        catch(Exception error)
                        {
                            failure+=" Owned native pipe drain failed: "+error.Message;
                            if(stdout.IsCompletedSuccessfully)output=stdout.Result;
                            if(stderr.IsCompletedSuccessfully)errors=stderr.Result;
                            process.StandardOutput.Dispose();process.StandardError.Dispose();
                            try{await Task.WhenAll(stdout,stderr).WaitAsync(TimeSpan.FromSeconds(1));}
                            catch(Exception){/* The bounded drain failure remains fatal. */}
                        }
                    }
                }
            }
        }
    }
    catch(Exception error){failure+=" Native invocation failed: "+error.GetType().Name+": "+error.Message;}
    finally
    {
        // Normal and nonzero exits reach this only after join/drain. Failed
        // launch/cleanup is explicit and cannot turn an observational snapshot
        // into evidence of a completed native process.
        after=NativeCheckGuards.CaptureAndSave(guardOptions,prefix+".inputs-after.json");
    }
    try{engineLog=await File.ReadAllTextAsync(prefix+".engine.log");}
    catch(Exception error){failure+=" Engine log could not be read: "+error.Message;}
    try
    {
        await File.WriteAllTextAsync(prefix+".out.log",output);
        await File.WriteAllTextAsync(prefix+".err.log",errors);
    }
    catch(Exception error){failure+=" Could not preserve native output: "+error.Message;}
    var guard=NativeCheckGuards.Validate(before,after,assemblySha256,
        new NativeCheckGuards.Observation(nativeExitCode,nativeJoined,pipesDrained,output,errors,engineLog),invocationInputs);
    var environmentMessages=guard.EnvironmentMessages;
    if(guard.Failures.Length>0)failure+=" "+string.Join("\n",guard.Failures);
    try{ThroughputCapture.SaveNew(prefix+".guard.json",guard);}
    catch(Exception error){failure+=" Could not preserve guard verdict: "+error.Message;}
    // Use stdout/stderr only for barrier cardinality; the engine log can
    // duplicate these same markers and is independently scanned by the guard.
    string[] lines=(output+"\n"+errors).Split('\n');
    // An assertion report before process exit is insufficient. Require proof
    // that the actual production autoload completed its terminal barrier
    // exactly once, in addition to the existing native exit/error gates.
    bool requiresShutdownBarrier=mode is "terrain-flight" or "terrain-turn-settle" or
        "terrain-distance-startup" or "terrain-high-altitude-route" or "terrain-high-altitude-rendered" or
        "terrain-restart" or "terrain-restart-rendered";
    int shutdownBegins=lines.Count(line=>line.Trim()=="RUNTIME_SHUTDOWN_BARRIER_BEGIN");
    int shutdownCompletes=lines.Count(line=>line.Trim().StartsWith("RUNTIME_SHUTDOWN_BARRIER_COMPLETE elapsed_ms=",StringComparison.Ordinal));
    if(requiresShutdownBarrier&&(shutdownBegins!=1||shutdownCompletes!=1))
        failure+=$" Production shutdown barrier did not complete exactly once (begins={shutdownBegins}, completes={shutdownCompletes}).";
    if (failure.Length == 0)
    {
        if (!File.Exists(reportPath) || File.GetLastWriteTimeUtc(reportPath) < started.AddSeconds(-2)) failure = "No fresh semantic report was produced.";
        else
        {
            try
            {
                using var report = JsonDocument.Parse(await File.ReadAllTextAsync(reportPath));
                if (!report.RootElement.GetProperty("passed").GetBoolean()) failure = "Semantic report failed.";
                if(!report.RootElement.TryGetProperty("mode",out var recordedMode)||recordedMode.GetString()!=reportName)
                    failure+=" Semantic report belongs to a different check.";
                if(!report.RootElement.TryGetProperty("assembly_sha256",out var recordedAssembly)||recordedAssembly.GetString()!=assemblySha256)
                    failure+=" Semantic report does not identify the tested assembly.";
            }
            catch(Exception error) when(error is JsonException or KeyNotFoundException or InvalidOperationException)
            {failure+=" Invalid semantic report: "+error.Message;}
        }
    }
    try{if(File.Exists(reportPath))File.Copy(reportPath,prefix+".semantic.json",true);}
    catch(Exception error){failure+=" Could not preserve semantic report: "+error.Message;}
    string capture=Path.Combine(project,"data","startup_verified_render.png");if(mode.StartsWith("startup",StringComparison.Ordinal)&&File.Exists(capture)&&File.GetLastWriteTimeUtc(capture)>=started.AddSeconds(-2))File.Copy(capture,prefix+".png",true);
    bool ok = failure.Length == 0;
    records.Add(new { mode, passed = ok, started_utc = started, completed_utc = DateTime.UtcNow, exit_code = nativeExitCode,
        native_pid=nativePid,native_joined=nativeJoined,pipes_drained=pipesDrained,native_completed_utc=nativeCompletedUtc,
        preflight_passed=preflight.Length==0,inputs_unchanged=guard.InputsUnchanged,
        after_guard_after_exit_and_drain=nativeJoined&&pipesDrained,
        guarded_files_before=before.Files.Count,guarded_files_after=after.Files.Count,
        inputs_before=prefix+".inputs-before.json",inputs_after=prefix+".inputs-after.json",guard_verdict=prefix+".guard.json",
        runtime_error_line_count=guard.RuntimeErrorCount,
        deadline_seconds=deadlineSeconds, assembly_sha256=assemblySha256, report_mode=reportName,
        sampled_peak_private_bytes = peak > 0 ? (long?)peak : null, environment_messages = environmentMessages, log_prefix = prefix,
        shutdown_barrier_required=requiresShutdownBarrier,shutdown_barrier_begins=shutdownBegins,shutdown_barrier_completes=shutdownCompletes,failure });
    Console.WriteLine($"{mode}: {(ok ? "PASS" : "FAIL")}; sampled private peak {(peak > 0 ? (peak / 1048576.0).ToString("F1") + " MiB" : "unsampled")}");
    foreach (string line in output.Split('\n').Where(line => line.Contains("checks passed") || line.Contains("startup check passed") || line.Contains("Actual volcanic cave cell"))) Console.WriteLine(line.Trim());
    if (!ok) { Console.Error.WriteLine(failure); passed = false; }
    if(nativePid.HasValue&&!nativeJoined)break; // Never launch beside an unjoined owned process.
}
var receipt = new { passed, memory_limit_mib = memoryLimitMiB, deadline_seconds_per_mode = 180, network_deadline_seconds=360, software_vulkan_material_deadline_seconds=300,
    explicit_scene_deadline_seconds=sceneModes.ToDictionary(pair=>pair.Key,pair=>pair.Value.Deadline),sample_period_ms = 500, records,
    scope = "Only processes started by this runner are managed. Private memory is sampled, not an absolute peak. Existing project sessions are untouched. Before/after on-disk guards cover the shared throughput input inventory, actual pre-existing override bytes and engine/launcher identities; they do not prove absence of transient between-snapshot changes or guard imported/art assets. Stdout, stderr and the completed engine log are scanned. The exact trimmed certificate-store message remains an explicit recorded exception; other runtime errors and leak warnings fail. Failed launch/cleanup cannot pass. Required production shutdown markers must complete exactly once. No isolated or full-world performance claim." };
string receiptJson = JsonSerializer.Serialize(receipt, new JsonSerializerOptions { WriteIndented = true });
await File.WriteAllTextAsync(Path.Combine(logDirectory, "receipt.json"), receiptJson);
await File.WriteAllTextAsync(Path.Combine(project, "data", "csharp_runner_latest.json"), receiptJson);
return passed ? 0 : 1;
