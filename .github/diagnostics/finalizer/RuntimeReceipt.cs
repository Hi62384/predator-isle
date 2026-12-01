using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Loader;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;

namespace PredatorIsle.Checks;

// Diagnostic-only source overlay. No Godot calls, resource roots, collection,
// exception interception, tracker access, or changes to the live fixture.
internal static class NativeFinalizerRuntimeReceipt
{
    private static string? directory;
    private static int eventBits;
    private static readonly string[] Knobs =
    {
        "gcServer", "gcConcurrent", "GCLargePages", "GCHeapCount", "GCRegionRange",
        "GCHeapHardLimit", "GCHeapHardLimitPercent", "GCHeapHardLimitSOH", "GCHeapHardLimitLOH",
        "GCHeapHardLimitPOH", "GCHeapHardLimitSOHPercent", "GCHeapHardLimitLOHPercent",
        "GCHeapHardLimitPOHPercent", "GCConserveMemory", "GCRetainVM", "GCLatencyMode",
        "GCDynamicAdaptationMode", "GCStress", "HeapVerify", "GCName", "GCPath",
        "GCHeapAffinitizeMask", "GCHeapAffinitizeRanges", "GCNoAffinitize"
    };
    private static readonly string[] Effective =
    {
        "ServerGC", "ConcurrentGC", "GCLargePages", "HeapCount", "GCHeapCount", "GCRegionRange",
        "GCHeapHardLimit", "GCHeapHardLimitPercent", "GCHeapHardLimitSOH", "GCHeapHardLimitLOH",
        "GCHeapHardLimitPOH", "GCHeapHardLimitSOHPercent", "GCHeapHardLimitLOHPercent",
        "GCHeapHardLimitPOHPercent", "ConserveMemory", "GCConserveMemory", "GCConserveMem", "RetainVM",
        "LatencyMode", "DynamicAdaptationMode", "GCDynamicAdaptationMode", "GCHeapAffinitizeMask",
        "GCHeapAffinitizeRanges", "NoAffinitize", "HeapVerifyLevel"
    };

    #pragma warning disable CA2255 // Deliberate diagnostic-only assembly-load observation.
    [ModuleInitializer]
    internal static void Initialize()
    {
        directory=Environment.GetEnvironmentVariable("PREDATOR_FINALIZER_RECEIPT_DIR");
        if(string.IsNullOrEmpty(directory))return; // Import and ordinary modes are unchanged.
        try
        {
            if(!Path.IsPathFullyQualified(directory)||!Directory.Exists(directory))
                throw new InvalidOperationException("The controller must create a private absolute receipt directory.");
            var assembly=typeof(NativeFinalizerRuntimeReceipt).Assembly;
            var context=AssemblyLoadContext.GetLoadContext(assembly);
            var errors=new List<string>();
            var game=ManagedIdentity(assembly,Environment.GetEnvironmentVariable("PREDATOR_FINALIZER_GAME_PE"),errors);
            var corelib=ManagedIdentity(typeof(object).Assembly,null,errors);
            var concurrent=ManagedIdentity(typeof(System.Collections.Concurrent.ConcurrentDictionary<,>).Assembly,null,errors);
            var plugins=AppDomain.CurrentDomain.GetAssemblies()
                .Where(value=>value.GetName().Name=="GodotPlugins").ToArray();
            object? plugin=null,hostConfig=null;
            if(plugins.Length!=1)errors.Add("Expected exactly one loaded GodotPlugins assembly.");
            else
            {
                plugin=ManagedIdentity(plugins[0],null,errors);
                string location=plugins[0].Location;
                if(string.IsNullOrEmpty(location))errors.Add("Loaded GodotPlugins has no path; host config was not guessed.");
                else
                {
                    // Pinned Godot14d gd_mono.cpp initializes the tool binary from this sibling.
                    string config=Path.Combine(Path.GetDirectoryName(location)!,"GodotPlugins.runtimeconfig.json");
                    if(new FileInfo(config).Length>64*1024)throw new InvalidOperationException("Host runtimeconfig exceeds64KiB.");
                    hostConfig=FileIdentity(config);
                    File.Copy(config,Path.Combine(directory,"GodotPlugins.runtimeconfig.json"),false);
                }
            }
            var native=new List<object>();string? runtimeDirectory=null;bool dacLoaded=false;
            using(var process=Process.GetCurrentProcess())
                foreach(ProcessModule module in process.Modules)
                {
                    using(module)
                    {
                        string name=Path.GetFileName(module.FileName);
                        if(name is not ("libcoreclr.so" or "libclrjit.so" or "libmscordaccore.so"))continue;
                        native.Add(new { name, loaded=true, file=FileIdentity(module.FileName) });
                        if(name=="libcoreclr.so")runtimeDirectory=Path.GetDirectoryName(module.FileName);
                        if(name=="libmscordaccore.so")dacLoaded=true;
                    }
                }
            object? dac=null;
            if(runtimeDirectory is null)errors.Add("No loaded libcoreclr.so module was observed.");
            else dac=new
            {
                loaded=dacLoaded,
                association="On-disk sibling of the observed loaded libcoreclr; not a claim that DAC was loaded into the game.",
                file=FileIdentity(Path.Combine(runtimeDirectory,"libmscordaccore.so"))
            };
            var requested=new SortedDictionary<string,string?>(StringComparer.Ordinal);
            foreach(string prefix in new[]{"DOTNET_","COMPlus_"})
                foreach(string knob in Knobs)requested[prefix+knob]=Environment.GetEnvironmentVariable(prefix+knob);
            var actual=GC.GetConfigurationVariables();
            var effective=new SortedDictionary<string,object?>(StringComparer.Ordinal);
            foreach(string name in Effective)effective[name]=actual.TryGetValue(name,out object? value)?value:null;
            string? source=Environment.GetEnvironmentVariable("PREDATOR_FINALIZER_SOURCE_REF");
            if(source is not ("deba1808b4559b6af25845025fb3376d9747049a" or "d222ebe6b6aa3db531c5f249e13c26a6a14044e6"))
                errors.Add("Unrecognized predeclared source ref.");
            WriteJson("runtime.json",new
            {
                schema=1,pid=Environment.ProcessId,utc=DateTimeOffset.UtcNow,monotonic_ticks=Stopwatch.GetTimestamp(),
                stopwatch_frequency=Stopwatch.Frequency,managed_thread_id=Environment.CurrentManagedThreadId,
                source_commit=source,framework=RuntimeInformation.FrameworkDescription,environment_version=Environment.Version.ToString(),
                os=RuntimeInformation.OSDescription,architecture=RuntimeInformation.ProcessArchitecture.ToString(),
                server_gc=System.Runtime.GCSettings.IsServerGC,latency_mode=System.Runtime.GCSettings.LatencyMode.ToString(),
                game_assembly=game,corelib,concurrent_dictionary_assembly=concurrent,godot_plugins=plugin,host_runtimeconfig=hostConfig,
                native_modules=native,dac,requested_gc_environment=requested,effective_gc=effective,
                reported_effective_keys=actual.Keys.OrderBy(value=>value,StringComparer.Ordinal).ToArray(),
                collections=new[]{GC.CollectionCount(0),GC.CollectionCount(1),GC.CollectionCount(2)},
                game_alc_collectible=context?.IsCollectible,
                appdomain_event_subscriptions=context?.IsCollectible==false,
                appdomain_event_scope=context?.IsCollectible==false?"Noncollectible game context.":"Skipped to avoid rooting a collectible or unknown game context; automatic crash capture is independent.",
                diagnostic_valid=errors.Count==0,errors,
                scope="Observation before the unchanged fixture. Null effective entries mean unreported, not false. No GC was requested."
            });
            // A default-context subscriber must not pin a collectible game ALC.
            // Absence of these optional markers does not invalidate a runtime receipt.
            if(context?.IsCollectible==false)
            {
                AppDomain.CurrentDomain.UnhandledException+=(_,args)=>
                    Event(1,"unhandled",args.IsTerminating,args.ExceptionObject?.GetType().FullName);
                AppDomain.CurrentDomain.ProcessExit+=(_,_)=>Event(2,"process_exit",true,null);
            }
            if(context is not null)context.Unloading+=_=>Event(4,"alc_unloading",null,null);
        }
        catch(Exception error)
        {
            try{WriteJson("runtime-error.json",new { schema=1,type=error.GetType().FullName,message=error.Message });}
            catch{Console.Error.WriteLine("FINALIZER_DIAGNOSTIC_RECEIPT_UNAVAILABLE");}
        }
    }
    #pragma warning restore CA2255
    private static object ManagedIdentity(Assembly assembly,string? supplied,List<string> errors)
    {
        string location=assembly.Location;
        string? path=string.IsNullOrEmpty(location)?supplied:location;
        Guid loaded=assembly.ManifestModule.ModuleVersionId;
        Guid? disk=null;object? file=null;
        if(!string.IsNullOrEmpty(path))
        {
            using var stream=File.OpenRead(path);
            using var pe=new PEReader(stream);
            var reader=pe.GetMetadataReader();
            disk=reader.GetGuid(reader.GetModuleDefinition().Mvid);
            file=FileIdentity(path);
        }
        if(disk!=loaded)errors.Add("Loaded/disk MVID was not matched for "+assembly.GetName().Name);
        return new
        {
            name=assembly.GetName().Name,version=assembly.GetName().Version?.ToString(),
            informational_version=assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion,
            loaded_mvid=loaded,disk_mvid=disk,loaded_path=location,supplied_path=string.IsNullOrEmpty(location)?supplied:null,
            matched_disk_image=disk==loaded,file
        };
    }
    private static object FileIdentity(string path)
    {
        using var stream=File.OpenRead(path);
        return new {path=Path.GetFullPath(path),bytes=stream.Length,sha256=Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant()};
    }
    private static void WriteJson(string name,object value)
    {
        byte[] bytes=JsonSerializer.SerializeToUtf8Bytes(value,new JsonSerializerOptions{WriteIndented=true});
        if(bytes.Length>128*1024)throw new InvalidOperationException("Diagnostic receipt exceeded128KiB.");
        using var stream=new FileStream(Path.Combine(directory!,name),FileMode.CreateNew,FileAccess.Write,FileShare.Read);
        stream.Write(bytes);stream.Flush(true);
    }
    private static void Event(int bit,string name,bool? terminating,string? type)
    {
        if((Interlocked.Or(ref eventBits,bit)&bit)!=0)return;
        // Best effort primitive text only. No exception suppression, Godot access,
        // reflection into tracker state, heap enumeration, or collection request.
        try
        {
            string text="event="+name+"\npid="+Environment.ProcessId+"\nmonotonic_ticks="+Stopwatch.GetTimestamp()+
                "\nmanaged_thread_id="+Environment.CurrentManagedThreadId+"\nterminating="+terminating+
                "\nexception_type="+type+"\n";
            File.WriteAllText(Path.Combine(directory!,name+".txt"),text,new UTF8Encoding(false));
        }
        catch{ /* The original unhandled exception still terminates the process. */ }
    }
}
