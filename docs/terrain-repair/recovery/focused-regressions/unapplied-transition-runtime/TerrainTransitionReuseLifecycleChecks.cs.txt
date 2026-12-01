using Godot;
using PredatorIsle.Terrain;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;
using Data=PredatorIsle.Terrain.TerrainRingMeshGeometry.Data;

namespace PredatorIsle.Checks;

// Additive cache-lifecycle control. The original transition identity fixture
// and its full-channel/invalidation assertions remain byte-identical.
internal static class TerrainTransitionReuseLifecycleChecks
{
    internal static D Run(Action<bool,string> require)
    {
        using var owned=new OwnedProducts();
        var topology=new TerrainRingTopology();
        var fine=owned.Track(Surface(new(new Vector3I(0,0,0),32,default),2,topology));
        var neighbor=owned.Track(Surface(new(new Vector3I(-1,0,0),32,default),0,topology));
        var coarse=owned.Track(Surface(new(new Vector3I(0,0,1),160,new(0,0,1,1)),0,topology));
        var input=new[]{fine,neighbor,coarse};
        string[] inputDigests=input.Select(Digest).ToArray();
        var plan=new TerrainRingLayout.Plan(input.Select(data=>data.Patch).ToArray(),
            new Rect2(-32,0,192,160),Vector2.Zero,32,1);
        var cache=new TerrainRingTransitions.Cache();
        long witnessPeak=0;
        try
        {
            TerrainRingTransitions.Result Solve(TerrainRingLayout.Plan cut,Data[] data,bool gpu,bool useCache=true)
            {
                var result=owned.Track(TerrainRingTransitions.Stitch(cut,data,cache:useCache?cache:null,gpuPages:gpu));
                witnessPeak=Math.Max(witnessPeak,cache.ExactWitnessBytes);return result;
            }
            Data Find(TerrainRingTransitions.Result result)=>result.Meshes.Single(data=>data.Patch==fine.Patch);
            void SameCut(TerrainRingTransitions.Result actual,TerrainRingTransitions.Result expected)
            {
                require(actual.Meshes.Length==expected.Meshes.Length&&actual.StitchedVertices==expected.StitchedVertices&&
                    BitConverter.DoubleToInt64Bits(actual.MaximumHeightAdjustment)==BitConverter.DoubleToInt64Bits(expected.MaximumHeightAdjustment),
                    "Lifecycle control changed cut shape or transition metrics.");
                for(int i=0;i<actual.Meshes.Length;i++)
                {
                    var a=actual.Meshes[i];var b=expected.Meshes[i];
                    require(a.Patch==b.Patch&&Digest(a)==Digest(b)&&a.LocalWater.Count==0&&b.LocalWater.Count==0,
                        "Lifecycle control changed managed terrain products or disabled-water output.");
                    require(SamePage(a.GpuPage,b.GpuPage),"Lifecycle control changed the exact GPU page or its layout metadata.");
                    require(ReferenceEquals(a.Collision,b.Collision)&&ReferenceEquals(a.AuthoritativeGround,b.AuthoritativeGround)&&
                        ReferenceEquals(a.Structures,b.Structures)&&ReferenceEquals(a.Features,b.Features)&&
                        ReferenceEquals(a.StructureFlow,b.StructureFlow)&&a.GroundRevision==b.GroundRevision,
                        "Lifecycle control replaced borrowed canonical or sidecar owners.");
                }
            }

            var cpu=Solve(plan,input,false);var cpuFine=Find(cpu);
            require(cpu.StitchedVertices>0&&cpu.MaximumHeightAdjustment>0&&
                cache.ExactBoundaries.Count>0&&cache.ExactEntries.Count>0&&cache.ExactWitnessBytes>0,
                "Lifecycle cut did not populate both exact witness stages.");
            SameCut(cpu,Solve(plan,input,false,false));
            require(cpu.Meshes.All(data=>data.GpuPage is null),"Initial CPU cut unexpectedly contains GPU pages.");

            // Change an actual coarse interior vertex outside the child's
            // sampled boundary. This first proves the exact fallback is live.
            int row=coarse.Topology.Axis.Length,index=(row/2)*row+row/2;
            var coarseProducts=coarse.Products??throw new InvalidOperationException("Expected managed coarse control.");
            var vertices=(Vector3[])coarseProducts.Vertices.Clone();
            vertices[index]=new Vector3(vertices[index].X,vertices[index].Y+1,vertices[index].Z);
            var changedCoarse=owned.Track(coarse with
                {Products=coarseProducts with{Vertices=vertices},Arrays=null!,ProductRevision=Data.NewRevision()});
            var changedInput=new[]{fine,neighbor,changedCoarse};
            string changedDigest=Digest(changedCoarse);
            require(changedDigest!=inputDigests[2],"Lifecycle coarse control did not change a real input.");
            long hits=cache.ExactHits;
            var reused=Solve(plan,changedInput,false);var reusedFine=Find(reused);
            require(cache.ExactHits>hits&&ReferenceEquals(cpuFine,reusedFine)&&
                cpuFine.GeometryFingerprint==reusedFine.GeometryFingerprint,
                "Lifecycle control did not first exercise exact output reuse.");
            SameCut(reused,Solve(plan,changedInput,false,false));

            var gpu=Solve(plan,changedInput,true);var gpuFine=Find(gpu);
            require(!ReferenceEquals(gpuFine,reusedFine)&&gpu.Meshes.All(data=>data.GpuPage is not null),
                "CPU output escaped the GPU-mode witness guard.");
            require(Digest(gpuFine)==Digest(reusedFine),"CPU to GPU changed the managed terrain channels.");
            SameCut(gpu,Solve(plan,changedInput,true,false));
            var back=Solve(plan,changedInput,false);var backFine=Find(back);
            require(!ReferenceEquals(backFine,gpuFine)&&back.Meshes.All(data=>data.GpuPage is null),
                "GPU output escaped the return-to-CPU witness guard.");
            require(Digest(backFine)==Digest(reusedFine),"GPU to CPU changed the managed terrain channels.");
            SameCut(back,Solve(plan,changedInput,false,false));

            long beforeClearHits=cache.ExactHits+cache.ExactBoundaryHits;
            cache.Clear();
            require(cache.Entries.Count==0&&cache.Boundaries.Count==0&&cache.ExactEntries.Count==0&&
                cache.ExactBoundaries.Count==0&&cache.ExactWitnessBytes==0,
                "Clear retained a primary product or an exact witness/output graph.");
            var cold=Solve(plan,changedInput,false);var coldFine=Find(cold);
            require(!ReferenceEquals(coldFine,backFine)&&coldFine.GeometryFingerprint!=backFine.GeometryFingerprint&&
                cache.ExactHits+cache.ExactBoundaryHits==beforeClearHits,
                "A cleared cache reused its previous morphed product.");
            SameCut(cold,Solve(plan,changedInput,false,false));

            // Force a dependency-key miss while changing only the own managed
            // object identity (same revision and identical content). This is
            // deliberately conservative: an exact witness is tied to the
            // original object, not merely an equal revision or equal arrays.
            cache.Clear();
            var ownPlan=plan with{Patches=new[]{fine.Patch,coarse.Patch}};
            var ownFirst=Solve(ownPlan,new[]{fine,coarse},false);var ownFirstFine=Find(ownFirst);
            var ownCopy=owned.Track(fine with{});
            require(!ReferenceEquals(ownCopy,fine)&&ownCopy.ProductRevision==fine.ProductRevision&&Digest(ownCopy)==Digest(fine),
                "The own-identity control did not preserve its revision and numerical content.");
            long ownHits=cache.ExactHits;
            var ownChanged=Solve(ownPlan,new[]{ownCopy,changedCoarse},false);var ownChangedFine=Find(ownChanged);
            require(cache.ExactHits==ownHits&&!ReferenceEquals(ownFirstFine,ownChangedFine)&&
                ownFirstFine.GeometryFingerprint!=ownChangedFine.GeometryFingerprint&&Digest(ownFirstFine)==Digest(ownChangedFine),
                "A different own object was accepted by the exact fallback after a dependency-key miss.");
            SameCut(ownChanged,Solve(ownPlan,new[]{ownCopy,changedCoarse},false,false));

            for(int i=0;i<input.Length;i++)require(Digest(input[i])==inputDigests[i],"Lifecycle control mutated an original input.");
            require(Digest(changedCoarse)==changedDigest,"Lifecycle control mutated the changed coarse input.");
            cache.Clear();
            require(cache.ExactEntries.Count==0&&cache.ExactBoundaries.Count==0&&cache.ExactWitnessBytes==0,
                "Final clear retained exact witness payloads or output aliases.");
            require(input.All(data=>data.Collision.Count==0&&data.AuthoritativeGround.Count==0),
                "Clear disposed a borrowed fixture source wrapper.");
            return new D
            {
                ["schema"]=1,["exact_hit_before_lifecycle_checks"]=true,["cpu_gpu_cpu"]=true,
                ["post_clear_cold_rebuild"]=true,["different_own_object_same_revision_rejected"]=true,
                ["source_products_unchanged"]=true,["managed_products_sha256"]=Digest(reusedFine),
                ["gpu_managed_products_sha256"]=Digest(gpuFine),["cold_managed_products_sha256"]=Digest(coldFine),
                ["own_object_control_sha256"]=Digest(ownChangedFine),["witness_payload_peak_bytes"]=witnessPeak,
                ["scope"]="Additive lifecycle controls using actual cached and cache-free Stitch on a small cut. Same-cache CPU/GPU/CPU, both cache phases cleared, cold rebuild, and different own object with unchanged revision after a real dependency-key miss. Private fixture arrays/dictionaries only; no scene, native mesh upload, forced GC, timing threshold or whole-game performance claim. The separate unchanged four-case fixture remains the full-channel/water/invalidation oracle."
            };
        }
        finally{cache.Clear();}
    }

    private static bool SamePage(TerrainGpuGridPage? a,TerrainGpuGridPage? b)
    {
        if(a is null||b is null)return a is null&&b is null;
        return a.Rows==b.Rows&&a.Bands==b.Bands&&a.ControlMask==b.ControlMask&&
            a.HasConstantColor==b.HasConstantColor&&a.ConstantColor==b.ConstantColor&&
            a.Bounds==b.Bounds&&a.Bytes.AsSpan().SequenceEqual(b.Bytes);
    }

    private static string Digest(Data data)
    {
        var products=data.Products??throw new InvalidOperationException("Expected managed lifecycle fixture products.");
        using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        void Add<T>(T[] values) where T:unmanaged => hash.AppendData(MemoryMarshal.AsBytes(values.AsSpan()));
        Add(products.Vertices);Add(products.Normals);Add(products.Colors);Add(products.Uv);Add(products.Surface);
        Add(products.C0);Add(products.C1);Add(products.C2);Add(products.C3);
        hash.AppendData(MemoryMarshal.AsBytes(data.Topology.Axis.Span));
        hash.AppendData(MemoryMarshal.AsBytes(data.Topology.Indices.Span));
        return Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
    }

    private static Data Surface(TerrainRingLayout.Patch patch,float offset,TerrainRingTopology topology)
    {
        var grid=topology.Get(patch.VisualResolution(32),patch.Key.Z>0,patch.Hole);
        int row=grid.Axis.Length,count=grid.VertexCount;var axis=grid.Axis.Span;
        var vertices=new Vector3[count];var normals=new Vector3[count];var colors=new Color[count];
        var uv=new Vector2[count];var surface=new Vector2[count];
        var c0=new float[count*4];var c1=new float[count*4];var c2=new float[count*4];var c3=new float[count*4];
        for(int z=0;z<row;z++)for(int x=0;x<row;x++)
        {
            int i=z*row+x;double lx=patch.Size*axis[x]/grid.Denominator,lz=patch.Size*axis[z]/grid.Denominator;
            double wx=patch.OriginX+lx,wz=patch.OriginZ+lz;
            vertices[i]=new Vector3((float)lx,(float)(-12+wx*wx*.001+wz*wz*.002)+offset,(float)lz);
            normals[i]=Vector3.Up;colors[i]=new Color(.2f,.3f,.4f,.1f);uv[i]=new Vector2(5,i%7);
            surface[i]=new Vector2(.25f,TerrainMaterialShape.Encode(.25,1));c0[i*4]=(i%5)*.1f;
        }
        return new Data(patch,grid,null!,Array.Empty<byte>(),0,0,-1,Array.Empty<byte>(),0)
            {Products=new(vertices,normals,colors,uv,surface,c0,c1,c2,c3),WaterEnabled=false};
    }

    private sealed class OwnedProducts:IDisposable
    {
        private readonly HashSet<A> arrays=new(ReferenceEqualityComparer.Instance);
        private readonly HashSet<D> dictionaries=new(ReferenceEqualityComparer.Instance);
        internal Data Track(Data data)
        {
            if(data.CpuArraysMaterialized)arrays.Add(data.Arrays);
            arrays.Add(data.Structures);arrays.Add(data.AuthoritativeGround);arrays.Add(data.LocalWater);
            dictionaries.Add(data.Features);dictionaries.Add(data.StructureFlow);dictionaries.Add(data.Collision);
            return data;
        }
        internal TerrainRingTransitions.Result Track(TerrainRingTransitions.Result result)
        {foreach(var data in result.Meshes)Track(data);return result;}
        public void Dispose()
        {
            foreach(var array in arrays)array.Dispose();
            foreach(var dictionary in dictionaries)dictionary.Dispose();
        }
    }
}
