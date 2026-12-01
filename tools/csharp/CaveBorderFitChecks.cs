using Godot;
using PredatorIsle.Terrain;
using PredatorIsle.Caves;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

/// <summary>Runs unchanged before and after the optional border-classification delta.</summary>
internal static class CaveBorderFitChecks
{
    private delegate void VertexFit(ref Vector3 point,float[] profile);
    private delegate int ApplyFit(Vector3[] points,Vector3[] normals,float[] profile,int[]? candidates,bool countChanges);
    private delegate int[]? CandidateIndices(ChunkTerrain.CaveBorderMesh source,int surface);
    private delegate long RetainedBytes(ChunkTerrain.CaveBorderMesh source);

    internal static D Run(Node parent,Action<bool,string> require)
    {
        // Preserve the strong independent triangle-traversal oracle, including
        // indexed/unindexed sources, normal packing, tolerance/coordinate cases,
        // exposure masks, source replacement, append/reorder and retirement.
        CaveTerrainSeamChecks.Run(parent,require);
        const BindingFlags methods=BindingFlags.Static|BindingFlags.NonPublic;
        var fit=typeof(ChunkTerrain).GetMethod("FitCaveVertex",methods)!.CreateDelegate<VertexFit>();
        var apply=typeof(ChunkTerrain).GetMethod("ApplyCaveVertexFit",methods)?.CreateDelegate<ApplyFit>();
        var candidates=typeof(ChunkTerrain.CaveBorderMesh).GetMethod("FittingVertices",BindingFlags.Instance|BindingFlags.NonPublic)?.CreateDelegate<CandidateIndices>();
        var retained=typeof(ChunkTerrain.CaveBorderMesh).GetProperty("FittingIndexBytes",BindingFlags.Instance|BindingFlags.NonPublic)?.GetGetMethod(true)?.CreateDelegate<RetainedBytes>();
        require((apply is null)==(candidates is null)&&(apply is null)==(retained is null),
            "Partial border-fit implementation cannot supply a comparable baseline.");
        using var shader=new Shader{Code="shader_type spatial; uniform sampler2D cave_surface_payload; void fragment(){ALBEDO=vec3(0.5);}"};
        using var image=Image.CreateEmpty(1,1,false,Image.Format.Rgba8);
        using var texture=ImageTexture.CreateFromImage(image);
        using var ground=new ShaderMaterial{Shader=shader};ground.SetShaderParameter("cave_surface_payload",texture);
        using var interior=new StandardMaterial3D();
        using var mesh=BuildMesh(ground,interior);
        var node=new MeshInstance3D{Mesh=mesh,Position=new Vector3(-7744,128,3648),Visible=false};
        var terrain=new ChunkTerrain();
        var staged=new CaveBorderPreparation();
        using var cut=new CaveSurfaceTransaction();
        node.SetMeta("cave_cell",new Vector3I(-121,2,57));parent.AddChild(node);
        var profiles=Enumerable.Range(0,12).Select(Profile).ToArray();
        var sourceCopies=new List<A>();
        using var outputHash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        try
        {
            for(int surface=0;surface<mesh.GetSurfaceCount();surface++)sourceCopies.Add(mesh.SurfaceGetArrays(surface));
            cut.patches=new A{node};cut.columns=new D{[new Vector2I(-121,57)]=true};
            require(staged.Prepare(node,cut.columns),"Hidden exposed ground did not prepare its native border classifications.");
            var cache=staged.Sources[node];cut.committed=true;
            require(staged.TransferTo(terrain,cut)==1&&staged.Count==0,
                "Prepared native fitting source did not transfer once to the committed terrain cache.");
            terrain.RefreshCaveBorders(cut,32);
            require(ReferenceEquals(cache,terrain.CachedCaveBorderSources[node]),
                "Visible fitting replaced the staged compact source instead of reusing it.");
            var borders=new List<ChunkTerrain.CaveBorder>();cache.AppendBorders(node,15,32,borders);
            require(cache.SurfaceReadbacks==2,"Two immutable ground surfaces should be decoded once for border extraction.");
            long available=0,visited=0,changed=0;int normalDecodes=0;
            foreach(var profile in profiles)
            {
                using var expectedMesh=new ArrayMesh();using var actualMesh=new ArrayMesh();
                for(int surface=0;surface<mesh.GetSurfaceCount();surface++)
                {
                    using var expectedArrays=sourceCopies[surface].Duplicate();
                    using var actualArrays=sourceCopies[surface].Duplicate();
                    if(surface<2)
                    {
                        var original=sourceCopies[surface][(int)Mesh.ArrayType.Vertex].AsVector3Array();
                        var normals=sourceCopies[surface][(int)Mesh.ArrayType.Normal].AsVector3Array();
                        var expected=(Vector3[])original.Clone();var actual=(Vector3[])original.Clone();
                        var indices=candidates?.Invoke(cache,surface);
                        if(indices is not null)
                        {
                            require(indices.Length<=original.Length&&indices.SequenceEqual(indices.Distinct().OrderBy(x=>x)),
                                "Immutable fit indices must be unique, ascending and bounded by source vertices.");
                            require(indices.All(index=>index>=0&&index<original.Length),"A cached fit index escaped its raw source.");
                        }
                        FullScan(expected,normals,profile,fit);
                        int counted=apply is null?ApplyBaseline(actual,normals,profile,fit):
                            apply(actual,indices is null?normals:Array.Empty<Vector3>(),profile,indices,true);
                        int expectedChanges=Enumerable.Range(0,original.Length).Count(index=>
                            BitConverter.SingleToInt32Bits(expected[index].Y)!=BitConverter.SingleToInt32Bits(original[index].Y));
                        require(MemoryMarshal.AsBytes(expected.AsSpan()).SequenceEqual(MemoryMarshal.AsBytes(actual.AsSpan())),
                            "Cached fit candidates changed exact vertex bytes versus the previous full native-normal scan.");
                        require(counted==expectedChanges,"Diagnostic changed-vertex count is not an exact raw-original comparison.");
                        outputHash.AppendData(MemoryMarshal.AsBytes(actual.AsSpan()));
                        available+=original.Length;visited+=indices?.Length??original.Length;changed+=counted;
                        if(indices is null)normalDecodes++;
                        expectedArrays[(int)Mesh.ArrayType.Vertex]=expected;
                        actualArrays[(int)Mesh.ArrayType.Vertex]=actual;
                    }
                    expectedMesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,expectedArrays);
                    actualMesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,actualArrays);
                    var material=mesh.SurfaceGetMaterial(surface);
                    expectedMesh.SurfaceSetMaterial(surface,material);actualMesh.SurfaceSetMaterial(surface,material);
                    using var expectedNative=expectedMesh.SurfaceGetArrays(surface);using var actualNative=actualMesh.SurfaceGetArrays(surface);
                    require(expectedNative.RecursiveEqual(actualNative)&&actualMesh.SurfaceGetMaterial(surface)==material,
                        "Candidate fitting changed another uploaded surface channel or material binding.");
                    using var stillOriginal=mesh.SurfaceGetArrays(surface);
                    require(sourceCopies[surface].RecursiveEqual(stillOriginal),
                        "Fitting mutated the immutable original native mesh.");
                }
                require(node.Mesh==mesh&&cache.Original==mesh&&cache.Displayed==mesh,
                    "Numerical fit controls changed a live node, its raw source, or its displayed mesh.");
            }
            require(changed>0&&changed<available,"The profiles must exercise both actual corrections and unchanged interior vertices.");
            int[]? firstCandidates=candidates?.Invoke(cache,0);
            cache.AppendBorders(node,5,16,new List<ChunkTerrain.CaveBorder>());
            require(cache.SurfaceReadbacks==2&&(candidates is null||ReferenceEquals(firstCandidates,candidates(cache,0))),
                "Exposure/base-cell changes rebuilt immutable classifications or decoded the source again.");

            // Warm JIT/native paths outside the allocation interval. The same
            // actual source and profiles are used by the untouched baseline
            // and by the runtime helper after the patch is installed.
            for(int warm=0;warm<2;warm++)Measure(false);
            long coldBytes=0,cachedBytes=0,retainedBytes=0;
            for(int repeat=0;repeat<4;repeat++)
            {
                var measured=Measure(true);coldBytes+=measured.Cold;cachedBytes+=measured.Cached;
                retainedBytes=Math.Max(retainedBytes,measured.Retained);
            }
            var result=new D
            {
                ["optimized_runtime_available"]=apply is not null,["profiles"]=profiles.Length,["repetitions"]=4,
                ["ground_surfaces"]=2,["native_surfaces"]=3,["raw_vertex_visits"]=available,["fit_vertex_visits"]=visited,
                ["bitwise_changed_vertices"]=changed,["fit_normal_array_decodes"]=normalDecodes,
                ["output_sha256"]=Convert.ToHexString(outputHash.GetHashAndReset()),
                ["cold_border_and_fit_allocated_bytes"]=coldBytes,["cached_fit_allocated_bytes"]=cachedBytes,
                ["retained_fitting_index_payload_bytes"]=retainedBytes,
                ["scope"]="Native indexed/unindexed ground with exact previous full-scan fitting and all uploaded-channel/material parity. Allocation excludes warmup/assertions and does not claim a wall-time or whole-game improvement. Retained bytes count integer payload only, not object headers."
            };
            const string baselinePrefix="cave-fit-baseline=";
            var paths=OS.GetCmdlineUserArgs().Where(x=>x.StartsWith(baselinePrefix,StringComparison.Ordinal)).ToArray();
            if(paths.Length>0)
            {
                require(paths.Length==1,"Supply exactly one cave-fit baseline receipt.");
                byte[] bytes=File.ReadAllBytes(paths[0][baselinePrefix.Length..]);
                using var parsed=Json.ParseString(Encoding.UTF8.GetString(bytes));using var receipt=parsed.AsGodotDictionary();
                require(receipt["passed"].AsBool()&&receipt["mode"].AsString()=="cave-border-fit","Expected a passing cave-border-fit semantic baseline.");
                using var before=receipt["measurements"].AsGodotDictionary();VerifyImprovement(before,result,require);
                result["baseline_sha256"]=Convert.ToHexString(SHA256.HashData(bytes));
            }
            return result;

            (long Cold,long Cached,long Retained) Measure(bool record)
            {
                long start=GC.GetAllocatedBytesForCurrentThread();
                var current=new ChunkTerrain.CaveBorderMesh(mesh);var extracted=new List<ChunkTerrain.CaveBorder>();
                current.AppendBorders(node,15,32,extracted);RunFits(current,profiles[1]);
                long cold=GC.GetAllocatedBytesForCurrentThread()-start;
                start=GC.GetAllocatedBytesForCurrentThread();
                foreach(var profile in profiles)RunFits(current,profile);
                long cached=GC.GetAllocatedBytesForCurrentThread()-start;
                long retainedSize=retained?.Invoke(current)??0;
                GC.KeepAlive(current);GC.KeepAlive(extracted);
                return record?(cold,cached,retainedSize):default;
            }
            void RunFits(ChunkTerrain.CaveBorderMesh current,float[] profile)
            {
                for(int surface=0;surface<2;surface++)
                {
                    using var arrays=mesh.SurfaceGetArrays(surface);
                    var points=arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                    var indices=candidates?.Invoke(current,surface);
                    var normals=indices is null?arrays[(int)Mesh.ArrayType.Normal].AsVector3Array():Array.Empty<Vector3>();
                    if(apply is null)FullScan(points,normals,profile,fit);else apply(points,normals,profile,indices,false);
                    GC.KeepAlive(points);
                }
            }
        }
        finally
        {
            staged.Clear();cut.committed=false;terrain.Free();
            node.Free();foreach(var arrays in sourceCopies)arrays.Dispose();
        }
    }
    private static void FullScan(Vector3[] points,Vector3[] normals,float[] profile,VertexFit fit)
    {
        for(int index=0;index<points.Length;index++)
        {if(normals[index].Y<=.35f)continue;fit(ref points[index],profile);}
    }
    private static int ApplyBaseline(Vector3[] points,Vector3[] normals,float[] profile,VertexFit fit)
    {
        int changed=0;
        for(int index=0;index<points.Length;index++)
        {
            if(normals[index].Y<=.35f)continue;
            int before=BitConverter.SingleToInt32Bits(points[index].Y);fit(ref points[index],profile);
            if(before!=BitConverter.SingleToInt32Bits(points[index].Y))changed++;
        }
        return changed;
    }
    internal static void VerifyImprovement(D before,D after,Action<bool,string> require)
    {
        require(!before["optimized_runtime_available"].AsBool()&&after["optimized_runtime_available"].AsBool(),
            "Comparison must use the untouched baseline and the installed runtime optimization.");
        foreach(string key in new[]{"profiles","repetitions","ground_surfaces","native_surfaces","raw_vertex_visits","bitwise_changed_vertices"})
            require(before[key].AsInt64()==after[key].AsInt64(),"Border-fit comparison changed its workload: "+key);
        require(before["output_sha256"].AsString()==after["output_sha256"].AsString(),
            "Border-fit comparison changed exact fitted vertex output.");
        require(after["fit_vertex_visits"].AsInt64()<before["fit_vertex_visits"].AsInt64()&&
            after["fit_normal_array_decodes"].AsInt64()==0,"Cached immutable fitting did not remove interior visits and repeated normal decoding.");
        require(after["cached_fit_allocated_bytes"].AsInt64()<before["cached_fit_allocated_bytes"].AsInt64()&&
            after["cold_border_and_fit_allocated_bytes"].AsInt64()<before["cold_border_and_fit_allocated_bytes"].AsInt64(),
            "Measured cold/cached border fitting allocation did not improve for the identical workload.");
        require(after["retained_fitting_index_payload_bytes"].AsInt64()>0&&
            after["retained_fitting_index_payload_bytes"].AsInt64()<=after["raw_vertex_visits"].AsInt64()/after["profiles"].AsInt64()*sizeof(int),
            "Fit-index retention exceeds the exact source vertex payload bound.");
    }
    private static float[] Profile(int variant)
    {
        var result=new float[65*4*4];
        for(int side=0;side<4;side++)for(int station=0;station<=64;station++)
        {
            int i=(side*65+station)*4;
            float delta=variant switch{0=>0,1=>.75f,2=>-.5f,3=>side%2==0?1:-1,_=>(variant-6)*.11f};
            result[i]=delta+(variant>=6?station*.002f:0);result[i+1]=delta;
            result[i+2]=variant==4&&station%7==0||variant==5&&side%2==0?0:1;
        }
        return result;
    }
    private static ArrayMesh BuildMesh(Material ground,Material interior)
    {
        var mesh=new ArrayMesh();const int row=65;
        var source=new Vector3[row*row];var normal=new Vector3[source.Length];
        for(int z=0;z<row;z++)for(int x=0;x<row;x++)
        {
            int index=z*row+x;source[index]=new Vector3(x,0,z);
            float y=((x+z)%11) switch{0=>.34f,1=>.35f,2=>.35001f,_=>1};
            normal[index]=new Vector3(Mathf.Sqrt(1-y*y),y,0);
        }
        var triangles=new List<int>();
        for(int z=0;z<64;z++)for(int x=0;x<64;x++)
        {int i=z*row+x;triangles.AddRange(new[]{i,i+row,i+1,i+1,i+row,i+row+1});}
        for(int surface=0;surface<3;surface++)
        {
            var vertices=surface==1?triangles.Select(i=>source[i]).ToArray():source;
            var normals=surface==1?triangles.Select(i=>normal[i]).ToArray():normal;
            using var arrays=new A();arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex]=vertices;arrays[(int)Mesh.ArrayType.Normal]=normals;
            arrays[(int)Mesh.ArrayType.Color]=vertices.Select(p=>new Color(p.X/64,p.Z/64,.25f)).ToArray();
            arrays[(int)Mesh.ArrayType.TexUV]=vertices.Select(p=>new Vector2(p.X/64,p.Z/64)).ToArray();
            if(surface!=1)arrays[(int)Mesh.ArrayType.Index]=triangles.ToArray();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,arrays);mesh.SurfaceSetMaterial(surface,surface==2?interior:ground);
        }
        return mesh;
    }
}
