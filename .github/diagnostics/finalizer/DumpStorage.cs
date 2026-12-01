using System.Globalization;
using System.Text.Json;

namespace NativeFinalizerDiagnostic;

// Diagnostic-only disk sinks. No production/fixture/GC settings are changed.
internal sealed record DumpStorageProof(
    string Root,string Role,string Mount,string BackingFile,string LoopDevice,string MajorMinor,
    long MaximumBytes,long DeviceBytes,long FilesystemBytes,long AvailableBytes,
    string Filesystem,string MountInfo,string Scope);

internal static class DumpStoragePolicy
{
    internal static DumpStorageProof Verify(string root,string role)
    {
        if(!OperatingSystem.IsLinux())throw new InvalidOperationException("Dump storage proof is Linux-only.");
        long maximum=role switch{"control"=>256L*1024*1024,"game"=>2L*1024*1024*1024,
            _=>throw new InvalidOperationException("Unexpected dump-storage role.")};
        root=Path.GetFullPath(root);
        string expected=Path.Combine(Path.GetFullPath(Environment.GetEnvironmentVariable("RUNNER_TEMP")??
            throw new InvalidOperationException("RUNNER_TEMP is required.")),"finalizer-dump-storage");
        if(root!=expected)throw new InvalidOperationException("Storage root is not the dedicated runner-temporary path.");
        string mount=Path.Combine(root,role),backing=Path.Combine(root,role+".img");
        if(new DirectoryInfo(root).LinkTarget is not null||new DirectoryInfo(mount).LinkTarget is not null||
            new FileInfo(backing).LinkTarget is not null)throw new InvalidOperationException("Storage paths must not be symlinks.");
        if(new FileInfo(backing).Length!=maximum)throw new InvalidOperationException("Backing logical size differs from the fixed dump maximum.");
        string[] lines=File.ReadLines("/proc/self/mountinfo")
            .Where(line=>{string[] parts=line.Split(' ');return parts.Length>6&&Decode(parts[4])==mount;}).ToArray();
        if(lines.Length!=1)throw new InvalidOperationException("Expected one exact dedicated dump mount.");
        string[] fields=lines[0].Split(' ');int separator=Array.IndexOf(fields,"-");
        if(separator<6||separator+3>=fields.Length||Decode(fields[3])!="/"||fields[separator+1]!="vfat")
            throw new InvalidOperationException("Expected the complete non-sparse FAT32 sink, not a bind or other filesystem.");
        string loop=Decode(fields[separator+2]);
        if(!loop.StartsWith("/dev/loop",StringComparison.Ordinal)||loop.Length<=9||!loop[9..].All(char.IsAsciiDigit))
            throw new InvalidOperationException("Dump mount is not a dedicated loop device.");
        var options=fields[5].Split(',').ToHashSet(StringComparer.Ordinal);
        if(!new[]{"rw","nosuid","nodev","noexec"}.All(options.Contains))
            throw new InvalidOperationException("Required private-mount options are missing.");
        string effectiveUid=EffectiveId("Uid:"),effectiveGid=EffectiveId("Gid:");
        var filesystemOptions=fields[separator+3].Split(',').ToHashSet(StringComparer.Ordinal);
        if(effectiveUid=="0"||!filesystemOptions.Contains("uid="+effectiveUid)||!filesystemOptions.Contains("gid="+effectiveGid))
            throw new InvalidOperationException("FAT ownership is not the current non-root runner.");
        string system=Path.Combine("/sys/dev/block",fields[2]);
        if(Path.GetFullPath(File.ReadAllText(Path.Combine(system,"loop/backing_file")).TrimEnd('\r','\n'))!=backing||
            File.ReadAllText(Path.Combine(system,"loop/offset")).Trim()!="0"||
            checked(long.Parse(File.ReadAllText(Path.Combine(system,"size")).Trim(),CultureInfo.InvariantCulture)*512)!=maximum)
            throw new InvalidOperationException("Loop/backing identity, offset or device byte capacity differs.");
        if(File.ReadAllText(Path.Combine(root,role+".loop")).Trim()!=loop)
            throw new InvalidOperationException("Prepared loop identity differs from the mounted device.");
        UnixFileMode mode=File.GetUnixFileMode(mount);
        if((mode&(UnixFileMode.GroupRead|UnixFileMode.GroupWrite|UnixFileMode.GroupExecute|
            UnixFileMode.OtherRead|UnixFileMode.OtherWrite|UnixFileMode.OtherExecute))!=0)
            throw new InvalidOperationException("Dump mount is accessible beyond its owning runner.");
        var drive=new DriveInfo(mount);
        if(drive.TotalSize<=0||drive.TotalSize>maximum||drive.AvailableFreeSpace<0||drive.AvailableFreeSpace>drive.TotalSize)
            throw new InvalidOperationException("Filesystem usable capacity does not respect the fixed byte maximum.");
        return new(root,role,mount,backing,loop,fields[2],maximum,maximum,drive.TotalSize,drive.AvailableFreeSpace,
            fields[separator+1],lines[0],
            "Dedicated fixed-size loopback FAT32 disk sink. FAT allocates/zero-fills file expansion rather than sparse holes. "+
            "The backing/device maximum bounds aggregate data plus metadata; usable space is smaller, never larger. "+
            "Raw dumps and crash reports additionally receive an explicit logical-length check. TMPDIR is outside this filesystem. "+
            "This is disk storage with reclaimable page cache, not a quota-sized tmpfs RAM reservation.");
    }

    internal static int WriteProof(string root,string role,string output)
    {
        Save(output,Verify(root,role));return 0;
    }

    internal static int ReleaseCheck(string captureRoot,string output)
    {
        ReleaseProof result=AssessRelease(captureRoot);Save(output,result);
        Console.WriteLine("FINALIZER_STORAGE_RELEASE safe="+result.safe_to_release);
        return result.safe_to_release?0:1;
    }

    private sealed record ReleaseProof(bool safe_to_release,List<object> rows,string scope);

    private static ReleaseProof AssessRelease(string captureRoot)
    {
        captureRoot=Path.GetFullPath(captureRoot);var rows=new List<object>();bool safe=true;
        foreach(string role in new[]{"control","candidate","baseline"})
        {
            string evidence=Path.Combine(captureRoot,role,"evidence"),receipt=Path.Combine(evidence,"capture.json");
            if(File.Exists(receipt))
            {
                try
                {
                    using var document=JsonDocument.Parse(File.ReadAllText(receipt));
                    var value=document.RootElement;
                    bool owned=value.GetProperty("owned_processes_finished").GetBoolean();
                    bool cleaned=value.GetProperty("private_cleanup_succeeded").GetBoolean();
                    bool rowSafe=owned&&cleaned;safe&=rowSafe;
                    rows.Add(new{role,capture_present=true,owned_processes_finished=owned,private_cleanup_succeeded=cleaned,safe_to_release=rowSafe});
                }
                catch(Exception error){safe=false;rows.Add(new{role,capture_present=true,safe_to_release=false,error=error.GetType().Name});}
            }
            else
            {
                bool attempted=Directory.Exists(evidence)&&Directory.EnumerateFiles(evidence,"*.launch.json",SearchOption.TopDirectoryOnly).Any();
                safe&=!attempted;rows.Add(new{role,capture_present=false,launch_attempt_recorded=attempted,safe_to_release=!attempted,
                    scope="Every owned process records its launch before Start. Missing capture after an attempt is unresolved ownership."});
            }
        }
        return new(safe,rows,"Storage cleanup permission only; this never changes a failed native/capability outcome.");
    }

    internal static int SelfChecks()
    {
        string root=Path.Combine(Path.GetTempPath(),"finalizer-storage-check-"+Guid.NewGuid().ToString("N"));
        int checks=0;
        try
        {
            Directory.CreateDirectory(root);
            Check(AssessRelease(root).safe_to_release,"No attempted capture");
            string evidence=Path.Combine(root,"control","evidence");Directory.CreateDirectory(evidence);
            string launch=Path.Combine(evidence,"bootstrap.launch.json"),receipt=Path.Combine(evidence,"capture.json");
            File.WriteAllText(launch,"{}");
            Check(!AssessRelease(root).safe_to_release,"Attempt without final receipt");
            Write(false,true);Check(!AssessRelease(root).safe_to_release,"Unfinished native ownership");
            Write(true,false);Check(!AssessRelease(root).safe_to_release,"Private cleanup not complete");
            Write(true,true);Check(AssessRelease(root).safe_to_release,"Completed ownership and cleanup");
            File.WriteAllText(receipt,"{}");Check(!AssessRelease(root).safe_to_release,"Missing receipt fields");
            Write(true,true);
            foreach(string role in new[]{"candidate","baseline"})
            {
                string path=Path.Combine(root,role,"evidence");Directory.CreateDirectory(path);
                File.WriteAllText(Path.Combine(path,"capture.json"),JsonSerializer.Serialize(new{owned_processes_finished=true,private_cleanup_succeeded=true}));
            }
            Check(AssessRelease(root).safe_to_release,"All declared captures complete");
            File.WriteAllText(Path.Combine(root,"baseline","evidence","capture.json"),
                JsonSerializer.Serialize(new{owned_processes_finished=false,private_cleanup_succeeded=true}));
            Check(!AssessRelease(root).safe_to_release,"Later unresolved owner prevents all release");
            return checks;
            void Write(bool owned,bool cleaned)=>File.WriteAllText(receipt,
                JsonSerializer.Serialize(new{owned_processes_finished=owned,private_cleanup_succeeded=cleaned}));
            void Check(bool condition,string name){if(!condition)throw new InvalidOperationException("Storage release check: "+name);checks++;}
        }
        finally{if(Directory.Exists(root))Directory.Delete(root,true);}
    }

    private static string EffectiveId(string key)
    {
        string line=File.ReadLines("/proc/self/status").Single(value=>value.StartsWith(key,StringComparison.Ordinal));
        string[] fields=line.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries);
        if(fields.Length!=5||!fields[2].All(char.IsAsciiDigit))
            throw new InvalidOperationException("Effective runner identity is unavailable.");
        return fields[2];
    }

    private static string Decode(string text)=>text.Replace("\\040"," ",StringComparison.Ordinal)
        .Replace("\\011","\t",StringComparison.Ordinal).Replace("\\012","\n",StringComparison.Ordinal)
        .Replace("\\134","\\",StringComparison.Ordinal);
    private static void Save(string output,object value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);
        using var file=new FileStream(output,FileMode.CreateNew,FileAccess.Write,FileShare.Read);
        JsonSerializer.Serialize(file,value,new JsonSerializerOptions{WriteIndented=true});file.Flush(true);
    }
}
