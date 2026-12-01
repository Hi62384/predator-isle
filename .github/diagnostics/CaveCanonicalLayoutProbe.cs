using Godot;
using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using PredatorIsle.Caves;
using PredatorIsle.Terrain;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

/// <summary>Identical test-only payload dump for original e6 and candidate checkouts.</summary>
public partial class CaveCanonicalLayoutProbe : Node
{
    public override void _Ready()
    {
        var rows=new A();var report=new D{["schema_version"]=2,["passed"]=false,
            ["runtime"]=RuntimeInformation.FrameworkDescription,["runtime_version"]=System.Environment.Version.ToString(),
            ["os"]=RuntimeInformation.OSDescription,["process_architecture"]=RuntimeInformation.ProcessArchitecture.ToString(),
            ["godot"]=Engine.GetVersionInfo(),["regions"]=rows};
        string output="";int exit=0;
        try
        {
            string Arg(string prefix,bool required=false)
            {
                var values=OS.GetCmdlineUserArgs().Where(value=>value.StartsWith(prefix,StringComparison.Ordinal)).ToArray();
                if(values.Length>1||required&&values.Length!=1)throw new InvalidOperationException("Expected one "+prefix+" argument");
                return values.Length==0?"":values[0][prefix.Length..];
            }
            output=Path.GetFullPath(Arg("layout-output=",true));
            string reference=Arg("layout-reference=");
            if(reference.Length>0)reference=Path.GetFullPath(reference);
            if(Directory.Exists(output)&&Directory.EnumerateFileSystemEntries(output).Any())
                throw new InvalidOperationException("Layout output directory must be new or empty");
            Directory.CreateDirectory(output);
            report["revision"]=Arg("layout-revision=",true);
            var assembly=typeof(CaveCanonicalLayoutProbe).Assembly;
            if(!ReferenceEquals(assembly,typeof(MigrationEvidence).Assembly))
                throw new InvalidOperationException("Probe identity helper must execute in the probe assembly");
            using var identity=MigrationEvidence.AssemblyIdentity();
            string executedHash=identity["sha256"].AsString();
            if(executedHash.Length!=64||!executedHash.All(Uri.IsHexDigit)||
                !Guid.TryParse(identity["module_version_id"].AsString(),out var executedMvid)||
                executedMvid!=assembly.ManifestModule.ModuleVersionId||
                identity["hash_status"].AsString()!="On-disk PE module identity matches executed assembly")
                throw new InvalidOperationException("No SHA-256-identified PE matches the executed probe module");
            report["assembly_identity"]=identity;
            report["assembly_sha256"]=executedHash;
            report["module_version_id"]=executedMvid.ToString();
            report["assembly_location_was_empty"]=string.IsNullOrEmpty(assembly.Location);
            report["probe_sha256"]=Hash(File.ReadAllBytes(ProjectSettings.GlobalizePath("res://tools/csharp/CaveCanonicalLayoutProbe.cs")));
            report["terrain_settings_sha256"]=Hash(File.ReadAllBytes(ProjectSettings.GlobalizePath("res://config/world/terrain_settings.tres")));
            report["cave_settings_sha256"]=Hash(File.ReadAllBytes(ProjectSettings.GlobalizePath("res://config/caves/cave_settings.tres")));
            report["comparison_requested"]=reference.Length>0;

            // Same order and public entry points as the independently measured
            // original baseline. No new runtime helper is injected into e6.
            using var ground=new CaveDiscoveryFixture();
            using var graph=new CaveNetwork{activity=1};
            graph.configure(new Callable(ground,"_get_height"),new Callable(ground,"water"),17);
            Dump("synthetic_17_-1_1",graph.region(new(-1,1)),output,reference,rows);
            var terrain=GD.Load<Resource>("res://config/world/terrain_settings.tres");
            var caves=GD.Load<Resource>("res://config/caves/cave_settings.tres");
            using(var work=new CaveWorkload())
            {
                if(!work.configure(terrain,caves,73921,0))throw new InvalidOperationException("Production cave configuration failed");
                var cells=new[]{Vector2I.Zero,new Vector2I(-1,0),new Vector2I(-1,1)};
                foreach(var cell in cells)
                    Dump($"production_73921_{cell.X}_{cell.Y}",work.network.region(cell),output,reference,rows);
                // Capture input diagnostics only after all region payloads have
                // been produced, so diagnostic sampling does not warm the plan.
                report["layout_signature"]=TerrainWorldIdentity.CaveLayoutSignature(73921,0,terrain,caves);
                var samples=new A();var builder=(TerrainMeshBuilder)work.builder;
                foreach(var cell in cells)for(int z=0;z<=4;z++)for(int x=0;x<=4;x++)
                {
                    double px=cell.X*1536d+x*384d,pz=cell.Y*1536d+z*384d;
                    samples.Add(new D{["x"]=px,["z"]=pz,
                        ["normal_height"]=builder._sample_normal_height(px,pz),
                        ["water_height"]=builder.get_water_surface_height(px,pz),
                        ["continent_noise"]=builder._continent_noise.GetNoise2D((float)px,(float)pz),
                        ["grass_region_noise"]=builder._grass_region.GetNoise2D((float)px,(float)pz),
                        ["grass_macro_noise"]=builder._grass_macro.GetNoise2D((float)px,(float)pz),
                        ["warp_large_noise"]=builder._warp_large.GetNoise2D((float)px,(float)pz)});
                }
                byte[] sampleBytes=GD.VarToBytes(samples);
                File.WriteAllBytes(Path.Combine(output,"terrain-samples.bin"),sampleBytes);
                report["terrain_sample_count"]=samples.Count;report["terrain_samples_sha256"]=Hash(sampleBytes);
                report["terrain_samples"]=samples;
            }
            // Loaded defaults are borrowed Resources. Keep them alive for this
            // probe and leave their disposal to their existing runtime owners.
            GC.KeepAlive(terrain);GC.KeepAlive(caves);
            bool identical=true;
            foreach(var raw in rows)
            {
                var row=raw.AsGodotDictionary();
                identical&=row["valid"].AsBool()&&row["codec_roundtrip_exact"].AsBool();
                if(reference.Length>0)identical&=row["reference_bytes_equal"].AsBool();
            }
            report["passed"]=identical;
            if(!identical)throw new InvalidOperationException("A canonical layout is invalid, fails its exact codec round trip, or differs from the supplied original payload");
        }
        catch(Exception error)
        {
            report["passed"]=false;report["error"]=error.ToString();exit=1;GD.PushError(error.ToString());
        }
        finally
        {
            if(output.Length>0&&Directory.Exists(output))
                File.WriteAllText(Path.Combine(output,"report.json"),Json.Stringify(report,"  ",false,true));
            GetTree().Quit(exit);
        }
    }

    private static string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes));

    private static void Dump(string id,D region,string output,string reference,A rows)
    {
        byte[] bytes=GD.VarToBytes(region);
        File.WriteAllBytes(Path.Combine(output,id+".bin"),bytes);
        var fields=new A();
        foreach(var entry in region)
        {
            byte[] value=GD.VarToBytes(entry.Value);
            fields.Add(new D{["key"]=entry.Key.AsString(),["key_type"]=entry.Key.VariantType.ToString(),
                ["value_type"]=entry.Value.VariantType.ToString(),["bytes"]=value.Length,["sha256"]=Hash(value)});
        }
        var row=new D{["id"]=id,["valid"]=region["valid"],["bytes"]=bytes.Length,["sha256"]=Hash(bytes),
            ["codec_roundtrip_exact"]=bytes.AsSpan().SequenceEqual(GD.VarToBytes(GD.BytesToVar(bytes))),["fields"]=fields};
        rows.Add(row);
        if(reference.Length>0)
        {
            byte[] prior=File.ReadAllBytes(Path.Combine(reference,id+".bin"));
            row["reference_sha256"]=Hash(prior);row["reference_bytes"]=prior.Length;
            row["reference_bytes_equal"]=bytes.AsSpan().SequenceEqual(prior);
            int first=-1,count=0;
            for(int i=0;i<Math.Min(prior.Length,bytes.Length);i++)
                if(prior[i]!=bytes[i]){if(first<0)first=i;count++;}
            count+=Math.Abs(prior.Length-bytes.Length);
            if(first<0&&prior.Length!=bytes.Length)first=Math.Min(prior.Length,bytes.Length);
            row["first_different_byte"]=first;row["different_byte_count"]=count;
            var previous=GD.BytesToVar(prior).AsGodotDictionary();var differences=new A();
            foreach(var entry in region)
            {
                bool existed=previous.TryGetValue(entry.Key,out var old);
                byte[] currentBytes=GD.VarToBytes(entry.Value),oldBytes=existed?GD.VarToBytes(old):Array.Empty<byte>();
                if(existed&&currentBytes.AsSpan().SequenceEqual(oldBytes))continue;
                differences.Add(new D{["key"]=entry.Key.AsString(),["original_present"]=existed,
                    ["original_type"]=old.VariantType.ToString(),["candidate_type"]=entry.Value.VariantType.ToString(),
                    ["original_bytes"]=oldBytes.Length,["candidate_bytes"]=currentBytes.Length,
                    ["original_sha256"]=Hash(oldBytes),["candidate_sha256"]=Hash(currentBytes)});
            }
            foreach(var entry in previous)
                if(!region.ContainsKey(entry.Key))differences.Add(new D{["key"]=entry.Key.AsString(),["candidate_present"]=false});
            row["different_fields"]=differences;
        }
        GD.Print($"CANONICAL_LAYOUT_PROBE {id} sha256={Hash(bytes)} bytes={bytes.Length} valid={region["valid"]}");
    }
}
