using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using PredatorIsle.Caves;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

/// <summary>Read-only diagnosis of canonical entrances' strict byte comparisons.</summary>
internal static class CaveBakePayloadProbe
{
    internal static D Measurements { get; private set; }=new();

    internal static D Run(CaveWorkload work,string signature,string path,Action<bool,string> require)
    {
        Measurements=new D{["path"]=path,["nonmutating"]=true,["signature"]=signature};
        CheckDiagnostic(require);
        Probe(work,signature,path,Measurements,new(),require);
        GD.Print("CAVE_BAKE_PAYLOAD "+Json.Stringify(Measurements));
        RequireExact(Measurements,require);
        return Measurements;
    }

    internal static D RunAll(CaveWorkload work,string signature,Action<bool,string> require)
    {
        string directory=CaveWorkload.StartupCacheDirectory;
        var paths=DirAccess.GetFilesAt(directory).Where(name=>name.StartsWith("entrance_",StringComparison.Ordinal)&&
            name.EndsWith(".res",StringComparison.Ordinal)).OrderBy(name=>name,StringComparer.Ordinal)
            .Select(name=>directory+"/"+name).ToArray();
        var rows=new A();var maps=new Dictionary<Vector2I,(D Map,string Hash)>();
        Measurements=new D{["nonmutating"]=true,["signature"]=signature,["inventory"]=paths,["entrances"]=rows,
            ["counterfactual_scope"]="Deep copied legacy payload; only logical material curvature component62 multiplied by0.5. Original exact-byte gate remains required."};
        CheckDiagnostic(require);require(paths.Length>0,"No saved entrance resources found for cohort probe");
        int exact=0,converted=0;
        foreach(string path in paths)
        {
            var row=new D{["path"]=path};rows.Add(row);
            Probe(work,signature,path,row,maps,require);
            if(row["exact_equal"].AsBool())exact++;
            if(row["counterfactual_curvature_halved_exact_equal"].AsBool())converted++;
            Measurements["completed"]=rows.Count;Measurements["original_exact_matches"]=exact;
            Measurements["counterfactual_exact_matches"]=converted;Measurements["verified_home_regions"]=maps.Count;
            GD.Print("CAVE_BAKE_PAYLOAD_COHORT "+Json.Stringify(new D{["path"]=path,["completed"]=rows.Count,["total"]=paths.Length,
                ["exact_equal"]=row["exact_equal"],["counterfactual_exact_equal"]=row["counterfactual_curvature_halved_exact_equal"],
                ["changed_atlas_components"]=row["comparison"].AsGodotDictionary()["changed_atlas_components"]}));
        }
        // Enumerate the entire cohort before failing, retaining all actual
        // mismatches. A successful counterfactual does not satisfy this gate.
        require(exact==paths.Length,$"Saved entrance payloads differ from fresh generation: {paths.Length-exact}/{paths.Length}; counterfactual curvature-only exact matches {converted}/{paths.Length}");
        return Measurements;
    }

    private static void Probe(CaveWorkload work,string signature,string path,D row,
        Dictionary<Vector2I,(D Map,string Hash)> maps,Action<bool,string> require)
    {
        require(ResourceLoader.Exists(path),"Probe entrance resource is absent: "+path);
        string sourceHash=FileAccess.GetSha256(path);
        using var resource=ResourceLoader.Load<Resource>(path,"",ResourceLoader.CacheMode.Ignore);
        require(resource is not null&&resource.GetMeta("signature","").AsString()==signature,
            "Probe entrance signature is absent or stale: "+path);
        var scope=resource!.GetMeta("scope").AsVector2I();var point=resource.GetMeta("mouth").AsVector3();
        row["scope"]=scope;row["mouth"]=point;row["resource_sha256"]=sourceHash;
        if(!maps.TryGetValue(scope,out var prepared))
        {
            var discovered=work.discover(scope);var cachedMap=work.ReadStartupMap(scope);
            require(!discovered.ContainsKey("error")&&cachedMap is not null,"Probe canonical discovery/map load failed");
            byte[] mapBytes=CaveWorkload.StartupMapBytes(discovered);
            require(mapBytes.AsSpan().SequenceEqual(CaveWorkload.StartupMapBytes(cachedMap!)),
                "Probe stored canonical graph differs from full discovery");
            require(work.use_bundle(cachedMap!),"Probe cached canonical field failed");
            var loaded=work.discover_step(scope,1,0);
            require(loaded.ContainsKey("baked_signature")&&
                mapBytes.AsSpan().SequenceEqual(CaveWorkload.StartupMapBytes(loaded)),
                "Probe startup discovery did not publish the same complete halo");
            var full=work.discover(scope);
            require(mapBytes.AsSpan().SequenceEqual(CaveWorkload.StartupMapBytes(full)),
                "Probe repeated canonical discovery changed its graph");
            maps.Add(scope,prepared=(discovered,Hash(mapBytes)));
        }
        var map=prepared.Map;row["canonical_map_sha256"]=prepared.Hash;
        D? mouth=null;
        foreach(var item in map["entrances"].AsGodotArray())
        {
            var candidate=item.AsGodotDictionary();
            if(candidate["region"].AsVector2I()==scope&&candidate["point"].AsVector3()==point&&
                CaveWorkload.EntrancePath(candidate["point"].AsVector3())==path){mouth=candidate;break;}
        }
        require(mouth is not null,"Probe resource has no matching home-region mouth");
        var columns=mouth!["columns"].AsGodotDictionary();
        require(columns.Count is >0 and <=64&&resource.GetMeta("columns").AsGodotDictionary().RecursiveEqual(columns),
            "Probe stored canonical columns differ");
        row["columns"]=columns.Count;
        var fresh=work.BuildEntranceSurface(map,columns);
        require(fresh.TryGetValue("valid",out var valid)&&valid.AsBool(),"Probe fresh entrance is unsupported");
        var cells=fresh["cells"].AsGodotArray();var stored=CaveWorkload.ReadStoredEntranceCells(resource);
        require(stored is not null,"Probe stored entrance hash/codec validation failed");
        byte[] freshBytes=GD.VarToBytes(cells),storedBytes=GD.VarToBytes(stored!);
        require(resource.GetMeta("cells_bytes").AsByteArray().AsSpan().SequenceEqual(storedBytes),
            "Probe stored binary codec failed exact round trip");
        bool equal=freshBytes.AsSpan().SequenceEqual(storedBytes);
        row["exact_equal"]=equal;row["stored_bytes"]=storedBytes.Length;
        row["fresh_bytes"]=freshBytes.Length;row["stored_sha256"]=Hash(storedBytes);
        row["fresh_sha256"]=Hash(freshBytes);row["stored_cells"]=stored!.Count;
        row["fresh_cells"]=cells.Count;
        row["first_difference"]=CavePersistentDataChecks.FirstDifference(stored,cells,"cells");
        var comparison=new Comparison();comparison.Visit(stored,cells,"cells");
        row["comparison"]=comparison.Result();
        using var converted=stored.Duplicate(true);
        require(storedBytes.AsSpan().SequenceEqual(GD.VarToBytes(converted)),"Probe deep copy changed original payload bytes");
        row["counterfactual_curvature_values"]=HalveCurvature(converted);
        byte[] convertedBytes=GD.VarToBytes(converted);
        row["counterfactual_curvature_halved_exact_equal"]=convertedBytes.AsSpan().SequenceEqual(freshBytes);
        row["counterfactual_curvature_halved_sha256"]=Hash(convertedBytes);
        row["counterfactual_first_difference"]=CavePersistentDataChecks.FirstDifference(converted,cells,"cells");
        var runtime=CaveWorkload.ReadEntranceCells(resource);
        row["runtime_material_version"]=CaveEntranceMaterialEncoding.Current;
        row["runtime_exact_equal"]=runtime is not null&&freshBytes.AsSpan().SequenceEqual(GD.VarToBytes(runtime));
        require(storedBytes.AsSpan().SequenceEqual(GD.VarToBytes(stored)),"Probe counterfactual mutated original stored cells");
        require(sourceHash==FileAccess.GetSha256(path),"Read-only entrance probe changed its source asset");
    }

    private static void RequireExact(D row,Action<bool,string> require)
    {
        // The diagnostic has exactly the production verification's strict gate.
        // Failed comparison evidence is retained by MigrationChecks' catch path.
        require(row["exact_equal"].AsBool(),"Baked entrance mesh, material payload, frontier or collision differs from fresh generation: "+
            row["path"].AsString()+"; first difference: "+row["first_difference"].AsString());
    }

    private static long HalveCurvature(A cells)
    {
        long count=0;
        foreach(var cell in cells)
        foreach(var value in cell.AsGodotDictionary()["groups"].AsGodotDictionary().Values)
        {
            var group=value.AsGodotDictionary();
            if(group.TryGetValue("payload",out var raw))
            {
                var payload=raw.AsFloat32Array();
                if(payload.Length%CaveSurfacePayload.Stride!=0)throw new InvalidOperationException("Probe payload stride is invalid");
                for(int i=62;i<payload.Length;i+=CaveSurfacePayload.Stride){payload[i]*=.5f;count++;}
                group["payload"]=payload;
            }
            if(!group.TryGetValue("atlas",out var atlasValue))continue;
            var atlas=atlasValue.AsGodotDictionary();int bit=1<<(62/4);
            int mask=atlas.TryGetValue("texel_mask",out var m)?m.AsInt32():(1<<CaveSurfacePayload.Texels)-1;
            if((mask&bit)==0)continue;
            int vertices=atlas["vertices"].AsInt32(),stride=atlas["texels_per_vertex"].AsInt32()*4;
            int offset=System.Numerics.BitOperations.PopCount((uint)(mask&(bit-1)))*4+62%4;
            byte[] bytes=atlas["bytes"].AsByteArray();var floats=MemoryMarshal.Cast<byte,float>(bytes);
            if(vertices<0||offset>=stride||(long)vertices*stride>floats.Length)throw new InvalidOperationException("Probe atlas layout is invalid");
            for(int vertex=0;vertex<vertices;vertex++){floats[vertex*stride+offset]*=.5f;count++;}
            atlas["bytes"]=bytes;
        }
        return count;
    }

    private static void CheckDiagnostic(Action<bool,string> require)
    {
        using var a=new D{["valid"]=true,["nested"]=new D{["value"]=1.0}};
        using var b=new D{["valid"]=true,["nested"]=new D{["value"]=1.0}};
        require(CavePersistentDataChecks.FirstDifference(a,b,"fixture")=="",
            "Payload diagnostic compares managed key wrapper identity");
        b["nested"].AsGodotDictionary()["value"]=2.0;
        require(CavePersistentDataChecks.FirstDifference(a,b,"fixture").StartsWith("fixture.nested.value",StringComparison.Ordinal),
            "Payload diagnostic did not reach the differing nested value");
        using var reordered=new D{["nested"]=a["nested"],["valid"]=true};
        require(CavePersistentDataChecks.FirstDifference(a,reordered,"fixture").StartsWith("fixture key[0]",StringComparison.Ordinal),
            "Payload diagnostic lost serialized key order");
        foreach(bool compact in new[]{false,true})
        {
            int stride=compact?8:CaveSurfacePayload.Stride,offset=compact?2:62;
            var source=Enumerable.Range(0,stride*2+4).Select(i=>(float)(i+1)).ToArray();
            var expected=(float[])source.Clone();expected[offset]*=.5f;expected[stride+offset]*=.5f;
            var atlas=new D{["vertices"]=2,["texels_per_vertex"]=stride/4,["bytes"]=MemoryMarshal.AsBytes(source.AsSpan()).ToArray()};
            if(compact)atlas["texel_mask"]=(1<<15)|(1<<16);
            using var fixture=new A{new D{["groups"]=new D{["test"]=new D{["atlas"]=atlas}}}};
            byte[] original=GD.VarToBytes(fixture);using var copy=fixture.Duplicate(true);
            require(HalveCurvature(copy)==2,"Counterfactual did not visit each logical curvature component");
            var changed=copy[0].AsGodotDictionary()["groups"].AsGodotDictionary()["test"].AsGodotDictionary()["atlas"].AsGodotDictionary();
            require(changed["bytes"].AsByteArray().AsSpan().SequenceEqual(MemoryMarshal.AsBytes(expected.AsSpan())),
                "Counterfactual changed non-curvature components or atlas padding");
            require(original.AsSpan().SequenceEqual(GD.VarToBytes(fixture)),"Counterfactual changed a borrowed source payload");
        }
    }

    private static string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    private static bool Same(Variant a,Variant b)=>a.VariantType==b.VariantType&&
        GD.VarToBytes(a).AsSpan().SequenceEqual(GD.VarToBytes(b));

    private sealed class Comparison
    {
        private readonly Dictionary<string,(int Equal,int Different)> categories=new(StringComparer.Ordinal);
        private readonly Dictionary<int,Lane> lanes=new();
        private readonly A differences=new();
        private int differentLeaves,atlasPairs,atlasFormatMismatches;

        internal void Visit(Variant stored,Variant fresh,string path)
        {
            int before=differentLeaves;
            if(stored.VariantType==Variant.Type.Dictionary&&fresh.VariantType==Variant.Type.Dictionary)
            {
                var a=stored.AsGodotDictionary();var b=fresh.AsGodotDictionary();
                if(path.EndsWith(".atlas",StringComparison.Ordinal))Atlas(a,b,path);
                var ak=a.Keys.ToArray();var bk=b.Keys.ToArray();
                bool sameKeys=ak.Length==bk.Length;
                for(int i=0;i<ak.Length&&sameKeys;i++)sameKeys=Same(ak[i],bk[i]);
                if(!sameKeys)Record(stored,fresh,path+".<key-type-value-order>","structure");
                foreach(var key in ak)
                {
                    int index=System.Array.FindIndex(bk,k=>Same(key,k));
                    if(index>=0)Visit(a[key],b[bk[index]],path+"."+key);
                }
            }
            else if(stored.VariantType==Variant.Type.Array&&fresh.VariantType==Variant.Type.Array)
            {
                var a=stored.AsGodotArray();var b=fresh.AsGodotArray();
                if(a.Count!=b.Count)Record(stored,fresh,path+".<length>","structure");
                for(int i=0;i<Math.Min(a.Count,b.Count);i++)Visit(a[i],b[i],path+"["+i+"]");
            }
            else{Record(stored,fresh,path,Category(path));return;}
            // A typed-container/header difference must not disappear merely
            // because all individual child encodings happened to match.
            if(before==differentLeaves&&!Same(stored,fresh))Record(stored,fresh,path+".<encoding>","structure");
        }

        private void Record(Variant stored,Variant fresh,string path,string category)
        {
            byte[] a=GD.VarToBytes(stored),b=GD.VarToBytes(fresh);
            bool equal=a.AsSpan().SequenceEqual(b);categories.TryGetValue(category,out var count);
            categories[category]=(count.Equal+(equal?1:0),count.Different+(equal?0:1));
            if(equal)return;differentLeaves++;
            if(differences.Count>=128)return;
            differences.Add(new D{["path"]=path,["category"]=category,["stored_type"]=stored.VariantType.ToString(),
                ["fresh_type"]=fresh.VariantType.ToString(),["stored_bytes"]=a.Length,["fresh_bytes"]=b.Length,
                ["stored_sha256"]=Hash(a),["fresh_sha256"]=Hash(b),
                ["first_difference"]=CavePersistentDataChecks.FirstDifference(stored,fresh,path)});
        }

        private static string Category(string path)
        {
            if(path.Contains(".collision_faces",StringComparison.Ordinal))return "collision";
            if(path.Contains(".water",StringComparison.Ordinal))return "water";
            if(path.Contains(".frontiers",StringComparison.Ordinal))return "frontiers";
            if(path.Contains(".atlas.",StringComparison.Ordinal))return path.EndsWith(".bytes",StringComparison.Ordinal)?"material_atlas_bytes":"material_atlas_metadata";
            if(path.EndsWith(".payload",StringComparison.Ordinal))return "material_payload";
            foreach(var pair in new[]{("vertices",Mesh.ArrayType.Vertex),("normals",Mesh.ArrayType.Normal),
                ("indices",Mesh.ArrayType.Index),("colors",Mesh.ArrayType.Color)})
                if(path.EndsWith("."+pair.Item1,StringComparison.Ordinal)||path.EndsWith(".arrays["+(int)pair.Item2+"]",StringComparison.Ordinal))return "geometry_"+pair.Item1;
            if(path.Contains(".arrays[",StringComparison.Ordinal))return "other_mesh_channels";
            return "other_metadata";
        }

        private void Atlas(D stored,D fresh,string path)
        {
            atlasPairs++;
            if(!stored.ContainsKey("bytes")||!fresh.ContainsKey("bytes")||
                !stored.ContainsKey("vertices")||!fresh.ContainsKey("vertices")){atlasFormatMismatches++;return;}
            int vertices=stored["vertices"].AsInt32(),freshVertices=fresh["vertices"].AsInt32();
            int stride=stored["texels_per_vertex"].AsInt32()*4,freshStride=fresh["texels_per_vertex"].AsInt32()*4;
            int mask=stored.TryGetValue("texel_mask",out var s)?s.AsInt32():(1<<CaveSurfacePayload.Texels)-1;
            int freshMask=fresh.TryGetValue("texel_mask",out var f)?f.AsInt32():(1<<CaveSurfacePayload.Texels)-1;
            var a=MemoryMarshal.Cast<byte,float>(stored["bytes"].AsByteArray());
            var b=MemoryMarshal.Cast<byte,float>(fresh["bytes"].AsByteArray());
            if(vertices!=freshVertices||vertices<0||stride<0||freshStride<0||
                (long)vertices*stride>a.Length||(long)vertices*freshStride>b.Length){atlasFormatMismatches++;return;}
            for(int component=0;component<CaveSurfacePayload.Stride;component++)
            {
                int bit=1<<(component/4);
                int offset=System.Numerics.BitOperations.PopCount((uint)(mask&(bit-1)))*4+component%4;
                int freshOffset=System.Numerics.BitOperations.PopCount((uint)(freshMask&(bit-1)))*4+component%4;
                if(((mask&bit)!=0&&offset>=stride)||((freshMask&bit)!=0&&freshOffset>=freshStride)){atlasFormatMismatches++;return;}
                for(int vertex=0;vertex<vertices;vertex++)
                {
                    float x=(mask&bit)==0?0:a[vertex*stride+offset],y=(freshMask&bit)==0?0:b[vertex*freshStride+freshOffset];
                    if(BitConverter.SingleToInt32Bits(x)==BitConverter.SingleToInt32Bits(y))continue;
                    if(!lanes.TryGetValue(component,out var lane))lanes[component]=lane=new Lane(path,vertex,x,y);
                    lane.Count++;lane.MaximumAbsoluteDifference=Math.Max(lane.MaximumAbsoluteDifference,Math.Abs((double)x-y));
                }
            }
        }

        internal D Result()
        {
            var counts=new D();foreach(var pair in categories.OrderBy(p=>p.Key,StringComparer.Ordinal))
                counts[pair.Key]=new D{["equal_leaves"]=pair.Value.Equal,["different_leaves"]=pair.Value.Different};
            var material=new A();foreach(var pair in lanes.OrderBy(p=>p.Key))
                material.Add(new D{["component"]=pair.Key,["changed_values"]=pair.Value.Count,
                    ["maximum_absolute_difference"]=pair.Value.MaximumAbsoluteDifference,["first_path"]=pair.Value.Path,
                    ["first_vertex"]=pair.Value.Vertex,["stored"]=pair.Value.Stored,["fresh"]=pair.Value.Fresh,
                    ["stored_float_bits"]=BitConverter.SingleToInt32Bits(pair.Value.Stored).ToString("X8"),
                    ["fresh_float_bits"]=BitConverter.SingleToInt32Bits(pair.Value.Fresh).ToString("X8")});
            return new D{["categories"]=counts,["different_leaves"]=differentLeaves,["differences"]=differences,
                ["difference_rows_truncated"]=differentLeaves>differences.Count,["atlas_pairs"]=atlasPairs,
                ["atlas_format_mismatches"]=atlasFormatMismatches,["changed_atlas_components"]=material,
                ["scope"]="All nested keys/order, fields and mesh channels compared by exact Variant bytes. Atlas components cover all logical vertices; padding remains covered by exact raw-byte comparison."};
        }

        private sealed class Lane(string path,int vertex,float stored,float fresh)
        {
            internal readonly string Path=path;
            internal readonly int Vertex=vertex;
            internal readonly float Stored=stored,Fresh=fresh;
            internal int Count;
            internal double MaximumAbsoluteDifference;
        }
    }
}
