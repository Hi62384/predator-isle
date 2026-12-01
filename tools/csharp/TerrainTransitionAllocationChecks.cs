using Godot;
using PredatorIsle.Terrain;
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

internal static class TerrainTransitionAllocationChecks
{
    internal static D Run(Action<bool,string> require)
    {
        var topology=new TerrainRingTopology();
        var patches=(from z in Enumerable.Range(-6,12) from x in Enumerable.Range(-6,12)
            select new TerrainRingLayout.Patch(new Vector3I(x,z,0),32,TerrainRingLayout.Mask.None)).ToArray();
        var plan=new TerrainRingLayout.Plan(patches,new Rect2(-192,-192,384,384),Vector2.Zero,32,0);
        var source=patches.Select(Surface).ToArray();
        var cache=new TerrainRingTransitions.Cache();
        var first=TerrainRingTransitions.Stitch(plan,source,cache:cache);
        long baselineBytes=0,reusedBytes=0;
        for(int repeat=0;repeat<4;repeat++)
        {
            // Isolate scratch allocation from ordinary product-cache misses:
            // both paths start with the same already published exact meshes.
            var cold=new TerrainRingTransitions.Cache{Entries=cache.Entries,Boundaries=cache.Boundaries};
            long before=GC.GetAllocatedBytesForCurrentThread();
            var allocated=TerrainRingTransitions.Stitch(plan,source,cache:cold);
            baselineBytes+=GC.GetAllocatedBytesForCurrentThread()-before;
            before=GC.GetAllocatedBytesForCurrentThread();
            var reused=TerrainRingTransitions.Stitch(plan,source.Reverse(),cache:cache);
            reusedBytes+=GC.GetAllocatedBytesForCurrentThread()-before;
            require(first.Meshes.Zip(allocated.Meshes).All(p=>ReferenceEquals(p.First,p.Second))&&
                first.Meshes.Zip(reused.Meshes).All(p=>ReferenceEquals(p.First,p.Second)),
                "Boundary scratch reuse changed exact publication products or depended on source order.");
            require(cache.BoundaryScratchCount==0,
                "A completed transition retained boundary owners between publications.");
            cold.Clear();
        }
        require(baselineBytes-reusedBytes>cache.BoundaryScratchBytes*3,
            "Repeated boundary normalization still allocates a full owner map per publication.");
        int largeCapacity=cache.BoundaryScratchCapacity;
        var one=plan with{Patches=new[]{patches[0]}};
        TerrainRingTransitions.Stitch(one,new[]{source[0]},cache:cache);
        require(cache.BoundaryScratchCapacity<largeCapacity/2&&cache.BoundaryScratchCount==0,
            "Transition scratch kept an oversized previous region after its cut shrank.");
        bool cancelled=false;int calls=0;
        try{TerrainRingTransitions.Stitch(plan,source,()=>++calls>=3,cache);}
        catch(OperationCanceledException){cancelled=true;}
        require(cancelled&&cache.BoundaryScratchCount==0,
            "Cancellation retained stale same-level boundary owners.");
        var restored=TerrainRingTransitions.Stitch(plan,source,cache:cache);
        require(restored.Meshes.Select(m=>m.Patch.Key).SequenceEqual(plan.Patches.Select(p=>p.Key)),
            "A cancelled transition changed publication order on recovery.");
        cache.Clear();
        require(cache.BoundaryScratchCapacity==0&&cache.BoundaryScratchBytes==0,
            "Transition cache shutdown retained its scratch allocation.");
        var result=new D{["patches"]=patches.Length,["repetitions"]=4,
            ["new_owner_map_allocated_bytes"]=baselineBytes,["reused_owner_map_allocated_bytes"]=reusedBytes,
            ["scope"]="Identical already-cached numerical meshes; same boundary-owner decisions and publication identity. Actual shared-boundary/CPU-GPU/collision parity remains covered by rings-only."};
        result["scheduler_hotspots"]=TerrainSchedulingAllocationChecks.Run(require);
        result["transition_hotspots"]=TerrainTransitionScratchChecks.Run(require);
        const string baselineArgument="allocation-baseline=";
        var baselines=OS.GetCmdlineUserArgs().Where(value=>value.StartsWith(baselineArgument,StringComparison.Ordinal)).ToArray();
        if(baselines.Length>0)
        {
            require(baselines.Length==1,"Supply exactly one allocation baseline receipt.");
            byte[] bytes=File.ReadAllBytes(baselines[0][baselineArgument.Length..]);
            using var parsed=Json.ParseString(Encoding.UTF8.GetString(bytes));
            using var receipt=parsed.AsGodotDictionary();
            require(receipt["passed"].AsBool()&&receipt["mode"].AsString()=="transition-allocation",
                "The allocation baseline must be a passing transition-allocation semantic receipt.");
            using var before=receipt["measurements"].AsGodotDictionary();
            using var beforeScheduling=before["scheduler_hotspots"].AsGodotDictionary();
            using var afterScheduling=result["scheduler_hotspots"].AsGodotDictionary();
            using var beforeTransitions=before["transition_hotspots"].AsGodotDictionary();
            using var afterTransitions=result["transition_hotspots"].AsGodotDictionary();
            TerrainSchedulingAllocationChecks.VerifyImprovement(beforeScheduling,afterScheduling,require);
            TerrainTransitionScratchChecks.VerifyImprovement(beforeTransitions,afterTransitions,require);
            result["comparison"]=new D{["baseline_sha256"]=Convert.ToHexString(SHA256.HashData(bytes)),
                ["same_workload_and_exact_outputs"]=true,["all_targeted_allocation_totals_lower"]=true};
        }
        return result;

        TerrainRingMeshGeometry.Data Surface(TerrainRingLayout.Patch patch)
        {
            var grid=topology.Get(16,false,patch.Hole);int row=grid.Axis.Length,count=grid.VertexCount;
            var vertices=new Vector3[count];var normals=new Vector3[count];var colors=new Color[count];
            var axis=grid.Axis.Span;
            for(int z=0;z<row;z++)for(int x=0;x<row;x++)
            {
                int index=z*row+x;float px=(float)(patch.Size*axis[x]/grid.Denominator),pz=(float)(patch.Size*axis[z]/grid.Denominator);
                vertices[index]=new Vector3(px,(float)(patch.OriginX+patch.OriginZ+px+pz),pz);
                normals[index]=Vector3.Up;colors[index]=Colors.White;
            }
            return new TerrainRingMeshGeometry.Data(patch,grid,null!,Array.Empty<byte>(),0,0,-1,Array.Empty<byte>(),0)
            {Products=new TerrainVertexProducts(vertices,normals,colors,new Vector2[count],new Vector2[count],
                new float[count*4],new float[count*4],new float[count*4],new float[count*4])};
        }
    }
}
