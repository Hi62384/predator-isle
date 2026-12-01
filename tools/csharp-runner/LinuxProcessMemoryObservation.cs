using System.Buffers;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

// Observation only. The existing Process.PrivateMemorySize64 value, watchdog,
// memory comparison and native acceptance remain owned by Program.cs.
internal static class LinuxProcessMemoryObservation
{
    internal const int MaximumStatusBytes=64*1024;
    private static readonly string[] Names={"VmData","VmRSS","VmSize","RssAnon","RssFile","RssShmem"};
    private static readonly UTF8Encoding StrictUtf8=new(false,true);

    internal sealed record Fields(long VmData,long VmRSS,long VmSize,long RssAnon,long RssFile,long RssShmem);
    internal sealed record Parsed(bool Valid,string? Issue,int BytesRead,Fields? Values);
    internal sealed record Observation(bool valid,string availability,string? issue,int? bytes_read,
        DateTimeOffset started_utc,double capture_ms,Fields? fields_bytes);

    internal static Observation Capture(Process owned)
    {
        var started=DateTimeOffset.UtcNow;long clock=Stopwatch.GetTimestamp();
        Observation Result(bool valid,string availability,string? issue,int? count,Fields? values)=>
            new(valid,availability,issue,count,started,Stopwatch.GetElapsedTime(clock).TotalMilliseconds,values);
        if(!OperatingSystem.IsLinux())return Result(false,"unavailable","not-linux",0,null);
        try
        {
            if(owned.HasExited)return Result(false,"unavailable","owned-process-already-exited",0,null);
            string path="/proc/"+owned.Id.ToString(CultureInfo.InvariantCulture)+"/status";
            Parsed result;
            using(var input=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
                result=ReadBounded(input);
            // Discard a racing observation after the owned process has exited.
            // This does not replace the runner's independent join/exit receipt.
            if(owned.HasExited)return Result(false,"unavailable","owned-process-exited-during-status-read",result.BytesRead,null);
            return Result(result.Valid,result.Valid?"valid":"invalid",result.Issue,result.BytesRead,result.Values);
        }
        catch(Exception error) when(error is IOException or UnauthorizedAccessException or InvalidOperationException or System.Security.SecurityException)
        {
            return Result(false,"unavailable","status-read-"+error.GetType().Name,null,null);
        }
    }

    // Read at most64KiB, including the completeness check. Reaching the bound
    // is explicitly incomplete; do not read a65,537th byte or parse a prefix.
    internal static Parsed ReadBounded(Stream input)
    {
        byte[] bytes=ArrayPool<byte>.Shared.Rent(MaximumStatusBytes);
        int count=0;
        try
        {
            while(count<MaximumStatusBytes)
            {
                int read=input.Read(bytes,count,MaximumStatusBytes-count);
                if(read==0)
                {
                    try{return Parse(StrictUtf8.GetString(bytes,0,count),count);}
                    catch(DecoderFallbackException){return new(false,"invalid-utf8",count,null);}
                }
                count+=read;
            }
            return new(false,"status-byte-bound-reached",count,null);
        }
        finally{ArrayPool<byte>.Shared.Return(bytes);}
    }

    private static Parsed Parse(string text,int bytesRead)
    {
        var found=new Dictionary<string,long>(StringComparer.Ordinal);
        foreach(string raw in text.Split('\n'))
        {
            string line=raw.EndsWith('\r')?raw[..^1]:raw;
            int colon=line.IndexOf(':');
            if(colon<0)continue;
            string name=line[..colon];
            if(Array.IndexOf(Names,name)<0)continue;
            if(found.ContainsKey(name))return new(false,"duplicate-"+name,bytesRead,null);
            string[] value=line[(colon+1)..].Split(new[]{' ','\t'},StringSplitOptions.RemoveEmptyEntries);
            if(value.Length!=2||value[1]!="kB")return new(false,"invalid-units-or-shape-"+name,bytesRead,null);
            if(!long.TryParse(value[0],NumberStyles.None,CultureInfo.InvariantCulture,out long kib))
                return new(false,"invalid-integer-"+name,bytesRead,null);
            long size;
            try{size=checked(kib*1024);}
            catch(OverflowException){return new(false,"byte-overflow-"+name,bytesRead,null);}
            found.Add(name,size);
        }
        foreach(string name in Names)if(!found.ContainsKey(name))return new(false,"missing-"+name,bytesRead,null);
        return new(true,null,bytesRead,new(found["VmData"],found["VmRSS"],found["VmSize"],
            found["RssAnon"],found["RssFile"],found["RssShmem"]));
    }

    internal sealed record AssemblyIdentity(string name,string? version,string? informational_version,
        string loaded_mvid,string path,string? disk_mvid,string? sha256,long? file_bytes,bool matched_disk_image,string? issue);

    internal static object CollectorIdentity()
    {
        AssemblyIdentity core=Identify(typeof(object).Assembly),process=Identify(typeof(Process).Assembly);
        return new
        {
            schema=1,captured_utc=DateTimeOffset.UtcNow,collector_pid=Environment.ProcessId,
            environment_version=Environment.Version.ToString(),framework_description=RuntimeInformation.FrameworkDescription,
            process_architecture=RuntimeInformation.ProcessArchitecture.ToString(),os_description=RuntimeInformation.OSDescription,
            corelib=core,system_diagnostics_process=process,
            implementation_identity_complete=core.matched_disk_image&&process.matched_disk_image,
            scope="These are the standalone collector's loaded managed runtime/Process assembly identities, observed once before the owned game launch. "+
                "Disk hashes identify the MVID-matched PE at capture time. They do not establish Godot's loaded CoreCLR, GC configuration or effective runtime implementation. "+
                "The reviewed .NET8 Linux parser obtains Process.PrivateMemorySize64 from VmData plus VmStk before byte conversion. "+
                "This six-field status observation records VmData but not VmStk; the sequential reads do not reconstruct the original value atomically."
        };
    }

    private static AssemblyIdentity Identify(Assembly assembly)
    {
        string name=assembly.GetName().Name??"",version=assembly.GetName().Version?.ToString()??"";
        string? informational=assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        string loaded=assembly.ManifestModule.ModuleVersionId.ToString("D"),path=assembly.Location;
        string? disk=null,hash=null,error=null;long? size=null;bool matched=false;
        try
        {
            if(path.Length==0)throw new InvalidOperationException("Assembly location is unavailable.");
            using var file=File.OpenRead(path);long length=file.Length;size=length;
            if(length<=0||length>64L*1024*1024)throw new InvalidOperationException("Assembly file exceeds the identity-read bound.");
            hash=Convert.ToHexString(SHA256.HashData(file)).ToLowerInvariant();file.Position=0;
            using var pe=new PEReader(file,PEStreamOptions.LeaveOpen);
            var metadata=pe.GetMetadataReader();
            disk=metadata.GetGuid(metadata.GetModuleDefinition().Mvid).ToString("D");
            matched=string.Equals(loaded,disk,StringComparison.OrdinalIgnoreCase);
            if(!matched)error="loaded-disk-mvid-mismatch";
        }
        catch(Exception failure) when(failure is IOException or UnauthorizedAccessException or InvalidOperationException or BadImageFormatException or System.Security.SecurityException)
        {error="assembly-identity-"+failure.GetType().Name;}
        return new(name,version,informational,loaded,path,disk,hash,size,matched,error);
    }
}
