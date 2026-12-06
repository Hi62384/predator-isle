using Godot;
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using D = Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

internal static class MigrationEvidence
{
    internal static D AssemblyIdentity()
    {
        var loaded=typeof(MigrationEvidence).Assembly;
        Guid mvid=loaded.ManifestModule.ModuleVersionId;
        var identity=new D{["module_version_id"]=mvid.ToString(),["sha256"]="",
            ["hash_status"]="No matching on-disk assembly; runtime module identifier retained"};
        // Godot's reloadable AssemblyLoadContext loads PE bytes, so Location
        // can be empty. Never label an arbitrary current build as the executed
        // assembly: check its metadata identity before hashing the file.
        string[] candidates={loaded.Location,
            ProjectSettings.GlobalizePath($"res://.godot/mono/temp/bin/Debug/{loaded.GetName().Name}.dll"),
            ProjectSettings.GlobalizePath($"res://.godot/mono/temp/bin/Release/{loaded.GetName().Name}.dll")};
        foreach(string path in candidates)
        {
            if(string.IsNullOrEmpty(path)||!File.Exists(path))continue;
            using(var pe=new PEReader(File.OpenRead(path)))
            {
                var metadata=pe.GetMetadataReader();
                if(metadata.GetGuid(metadata.GetModuleDefinition().Mvid)!=mvid)continue;
            }
            using var stream=File.OpenRead(path);
            identity["sha256"]=Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
            identity["hash_status"]="On-disk PE module identity matches executed assembly";
            break;
        }
        return identity;
    }

    internal static void Write(string name, int checks, bool passed, D? measurements = null, string error = "")
    {
        var args=OS.GetCmdlineUserArgs();
        bool lifetimeMarkers=Array.IndexOf(args,"cave-lifetime-markers")>=0||
            Array.IndexOf(args,"cave-lifetime-phases")>=0;
        if(lifetimeMarkers)LifetimeMarker(name,"START");
        WriteNative(name,checks,passed,measurements,error,lifetimeMarkers);
        // Returning from the native writer means all its existing using scopes
        // have finished disposal. No marker is emitted here if cleanup throws.
        if(lifetimeMarkers)LifetimeMarker(name,"SCOPES_DISPOSED");
    }

    private static void LifetimeMarker(string name,string phase)
    {
        Console.WriteLine("CAVE_LIFETIME_EVIDENCE "+name+" "+phase);
        Console.Out.Flush();
    }

    private static void WriteNative(string name,int checks,bool passed,D? measurements,string error,bool lifetimeMarkers)
    {
        string root = ProjectSettings.GlobalizePath("res://"); using var guards = new D();
        foreach (string folder in new[] { "scripts", "tools/csharp", "config", "scenes", "shaders" })
            foreach (string path in Directory.EnumerateFiles(Path.Combine(root, folder), "*", SearchOption.AllDirectories).OrderBy(p => p, StringComparer.Ordinal))
            {
                if (!new[] { ".gd", ".cs", ".tres", ".tscn", ".gdshader", ".gdshaderinc", ".glsl" }.Contains(Path.GetExtension(path))) continue;
                string relative = "res://" + Path.GetRelativePath(root, path).Replace('\\', '/');
                guards[relative] = Godot.FileAccess.GetSha256(relative);
            }
        using var assembly=AssemblyIdentity();
        using var report = new D { ["passed"] = passed, ["checks"] = checks, ["mode"] = name, ["utc"] = DateTime.UtcNow.ToString("O"),
            ["assembly_sha256"] = assembly["sha256"],["assembly_identity"]=assembly,
            ["display_server"] = DisplayServer.GetName(), ["source_sha256"] = guards, ["measurements"] = measurements ?? new(), ["error"] = error,
            ["godot_worker_pool_max_threads"] = ProjectSettings.GetSetting("threading/worker_pool/max_threads", -1),
            ["mesa_lp_num_threads"] = OS.GetEnvironment("LP_NUM_THREADS"),
            ["scope"] = "Focused C# migration assertions against preserved GDScript references and current scene bindings. Source guards include current runtime code, configuration and shaders. Not complete migration, all-world appearance, isolated performance, or uninterrupted traversal acceptance. Sandboxed engine certificate-store errors are recorded separately in engine logs." };
        using var file = Godot.FileAccess.Open($"res://data/csharp_check_{name}_latest.json", Godot.FileAccess.ModeFlags.Write);
        if (file == null) throw new IOException("Could not save migration evidence");
        file.StoreString(Json.Stringify(report, "  "));
        if(lifetimeMarkers)LifetimeMarker(name,"SERIALIZATION_DONE");
    }
}
