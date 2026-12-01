using Godot;
using PredatorIsle.Terrain;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using D=Godot.Collections.Dictionary;
using Data=PredatorIsle.Terrain.TerrainRingMeshGeometry.Data;

namespace PredatorIsle.Checks;

// Supplement to TerrainTransitionAllocationChecks. Existing full rings
// checks remain the geometric oracle for masked/mixed CPU-GPU seams and water.
internal static class TerrainTransitionScratchChecks
{
    private const int Rounds=4;

    internal static D Run(Action<bool,string> require)
    {
        var topology=new TerrainRingTopology();
        var coarse=new TerrainRingLayout.Patch[4];
        var left=new TerrainRingLayout.Patch[4];var right=new TerrainRingLayout.Patch[4];
        for(int group=0;group<4;group++)
        {
            coarse[group]=new(new Vector3I(group*10,0,1),160,new TerrainRingLayout.Mask(0,0,2,1));
            left[group]=new(new Vector3I(group*50,0,0),32,default);
            right[group]=new(new Vector3I(group*50+1,0,0),32,default);
        }
        var empty=new TerrainRingLayout.Patch(new Vector3I(-100,-100,0),32,default);
        // Stable same-level iteration has a populated seam, an isolated empty
        // patch, then a cached populated seam. The other pairs add repeat growth.
        var patches=new[]{right[0],empty,right[1],left[0],left[1],right[2],left[2],right[3],left[3]}
            .Concat(coarse).ToArray();
        var plan=new TerrainRingLayout.Plan(patches,new Rect2(-3200,-3200,8160,3360),Vector2.Zero,32,1);
        var source=patches.Select(Surface).ToArray();string inputHash=Hash(source);
        var full=new TerrainRingTransitions.Cache();
        var reference=TerrainRingTransitions.Stitch(plan,source,cache:full);
        require(reference.StitchedVertices>0&&full.Boundaries.Count==4,
            "Scratch fixture did not create four differing same-level seams and coarse-edge visits.");
        var referenceByKey=reference.Meshes.ToDictionary(data=>data.Patch.Key);
        string outputHash=Hash(reference.Meshes);

        var mixed=new TerrainRingTransitions.Cache();ResetMixed(mixed,full);
        // Warm method paths and the already-existing boundary-owner map, then
        // restore only the selected immutable memo tables outside measurement.
        TerrainRingTransitions.Stitch(plan,source,cache:mixed);ResetMixed(mixed,full);
        TerrainRingTransitions.Stitch(plan,source,cache:full);
        var mixedBytes=new long[Rounds];var cachedBytes=new long[Rounds];
        long mixedHits=0,mixedMisses=0,mixedBoundaryHits=0;
        for(int round=0;round<Rounds;round++)
        {
            ResetMixed(mixed,full);
            long hits=mixed.Hits,misses=mixed.Misses,boundaryHits=mixed.BoundaryHits;
            long before=GC.GetAllocatedBytesForCurrentThread();
            var actual=TerrainRingTransitions.Stitch(plan,source,cache:mixed);
            mixedBytes[round]=GC.GetAllocatedBytesForCurrentThread()-before;
            SameProducts(reference,actual,source,require);
            require(mixed.Hits>hits&&mixed.Misses>misses&&mixed.BoundaryHits>boundaryHits,
                "Partial-cache allocation measurement missed a required branch.");
            var byKey=actual.Meshes.ToDictionary(data=>data.Patch.Key);
            require(!ReferenceEquals(byKey[right[0].Key],referenceByKey[right[0].Key])&&
                ReferenceEquals(byKey[right[1].Key],referenceByKey[right[1].Key]),
                "Populated/empty/cached sequence did not exercise a real miss followed by a retained product.");
            mixedHits+=mixed.Hits-hits;mixedMisses+=mixed.Misses-misses;
            mixedBoundaryHits+=mixed.BoundaryHits-boundaryHits;

            hits=full.Hits;before=GC.GetAllocatedBytesForCurrentThread();
            var cached=TerrainRingTransitions.Stitch(plan,source,cache:full);
            cachedBytes[round]=GC.GetAllocatedBytesForCurrentThread()-before;
            require(full.Hits-hits==patches.Length&&reference.Meshes.Zip(cached.Meshes)
                .All(pair=>ReferenceEquals(pair.First,pair.Second)),
                "All-hit scratch reuse rebuilt or replaced an immutable publication product.");
            require(mixed.BoundaryScratchCount==0&&full.BoundaryScratchCount==0,
                "A completed transition retained boundary owners.");
        }

        // Cancel after a populated normalization patch, then after a populated
        // stitching patch. These are later phases than the existing early stop.
        var cancelAt=new[]{patches.Length+2,2*patches.Length+coarse.Length+2};
        foreach(int threshold in cancelAt)
        {
            var interrupted=new TerrainRingTransitions.Cache();ResetMixed(interrupted,full);
            var entries=interrupted.Entries;var boundaries=interrupted.Boundaries;
            int calls=0;bool cancelled=false;
            try{TerrainRingTransitions.Stitch(plan,source,()=>++calls==threshold,interrupted);}
            catch(OperationCanceledException){cancelled=true;}
            require(cancelled&&calls==threshold&&interrupted.BoundaryScratchCount==0,
                "Mid-transition cancellation failed to clear boundary-owner scratch.");
            require(ReferenceEquals(entries,interrupted.Entries),
                "Cancellation published an incomplete final transition cache.");
            if(threshold<=2*patches.Length)
                require(ReferenceEquals(boundaries,interrupted.Boundaries),
                    "Incomplete normalization published a partial boundary memo table.");
            require(Hash(source)==inputHash,"Cancelled stitching mutated immutable source channels.");
            var recovered=TerrainRingTransitions.Stitch(plan,source,cache:interrupted);
            SameProducts(reference,recovered,source,require);
            require(Hash(recovered.Meshes)==outputHash,
                "Cancellation recovery changed the exact numerical result.");
            interrupted.Clear();
        }
        require(Hash(source)==inputHash,"Scratch sequence changed original numerical inputs.");
        mixed.Clear();full.Clear();
        require(mixed.BoundaryScratchCapacity==0&&full.BoundaryScratchCapacity==0,
            "Explicit cache release retained its boundary map.");
        return new D
        {
            ["schema"]=1,["patches"]=patches.Length,["rounds"]=Rounds,["input_sha256"]=inputHash,
            ["output_sha256"]=outputHash,["mixed_allocated_bytes"]=mixedBytes,["all_hit_allocated_bytes"]=cachedBytes,
            ["mixed_total_bytes"]=mixedBytes.Sum(),["all_hit_total_bytes"]=cachedBytes.Sum(),
            ["mixed_hits"]=mixedHits,["mixed_misses"]=mixedMisses,["mixed_boundary_hits"]=mixedBoundaryHits,
            ["cancellation_callback_ordinals"]=cancelAt,
            ["scope"]="Four separated masked-parent/two-child groups and one empty patch; exact managed vertex/normal/color/UV/material/control/topology channels, borrowed collision identity, input immutability and late cancellation/recovery. Per-call allocation only: fixture/cache setup and assertions excluded; owner-map capacity warmed. No wall-clock threshold. Full GPU/water/real-collision coverage remains in existing rings/native checks."
        };

        Data Surface(TerrainRingLayout.Patch patch)
        {
            var grid=topology.Get(patch.VisualResolution(32),patch.Key.Z>0,patch.Hole);
            int row=grid.Axis.Length,count=grid.VertexCount;var axis=grid.Axis.Span;
            var vertices=new Vector3[count];var normals=new Vector3[count];var colors=new Color[count];
            var uv=new Vector2[count];var material=new Vector2[count];
            var c0=new float[count*4];var c1=new float[count*4];var c2=new float[count*4];var c3=new float[count*4];
            float offset=patch.Key.Z==0&&patch.Key.Y==0&&patch.Key.X%50==1?.002f*(1+patch.Key.X/50):0;
            var normal=new Vector3(offset*.05f,1,offset*.03f).Normalized();
            for(int z=0;z<row;z++)for(int x=0;x<row;x++)
            {
                int i=z*row+x;double lx=patch.Size*axis[x]/grid.Denominator,lz=patch.Size*axis[z]/grid.Denominator;
                vertices[i]=new((float)lx,(float)(Math.Sin((patch.OriginX+lx)*.003)*3+
                    Math.Cos((patch.OriginZ+lz)*.002))+offset,(float)lz);
                normals[i]=normal;colors[i]=new Color(.2f+offset,.3f,.4f,1);
                uv[i]=new Vector2(1000,i%7);material[i]=new Vector2(.25f,TerrainMaterialShape.Encode(.25,normal.Y));
                for(int lane=0;lane<4;lane++)
                {c0[i*4+lane]=i+lane;c1[i*4+lane]=i-lane;c2[i*4+lane]=lane*.25f;c3[i*4+lane]=i%17;}
            }
            return new Data(patch,grid,null!,Array.Empty<byte>(),0,0,-1,Array.Empty<byte>(),0)
            {Products=new TerrainVertexProducts(vertices,normals,colors,uv,material,c0,c1,c2,c3)};
        }
    }

    private static bool Retained(TerrainRingLayout.Patch patch)
    {
        if(patch.Key.Y!=0)return false;
        int group=patch.Key.Z==1?patch.Key.X/10:patch.Key.X/50;
        return group%2==1;
    }
    private static void ResetMixed(TerrainRingTransitions.Cache target,TerrainRingTransitions.Cache source)
    {
        target.Entries=source.Entries.Where(pair=>Retained(pair.Value.Data.Patch))
            .ToDictionary(pair=>pair.Key,pair=>pair.Value);
        target.Boundaries=source.Boundaries.Where(pair=>Retained(pair.Value.Data.Patch))
            .ToDictionary(pair=>pair.Key,pair=>pair.Value);
    }
    private static void SameProducts(TerrainRingTransitions.Result expected,TerrainRingTransitions.Result actual,
        Data[] original,Action<bool,string> require)
    {
        require(expected.StitchedVertices==actual.StitchedVertices&&
            expected.MaximumHeightAdjustment==actual.MaximumHeightAdjustment,
            "Scratch sequence changed stitching counts or numerical adjustment.");
        require(expected.Meshes.Length==actual.Meshes.Length&&Hash(expected.Meshes)==Hash(actual.Meshes),
            "Scratch sequence changed an emitted numerical channel or output order.");
        for(int i=0;i<original.Length;i++)
            require(actual.Meshes[i].Patch==original[i].Patch&&
                ReferenceEquals(actual.Meshes[i].AuthoritativeGround,original[i].AuthoritativeGround)&&
                ReferenceEquals(actual.Meshes[i].Collision,original[i].Collision)&&
                actual.Meshes[i].LocalWater.Count==expected.Meshes[i].LocalWater.Count,
                "Transition scratch changed canonical collision ownership, water or plan order.");
    }

    internal static void VerifyImprovement(D before,D after,Action<bool,string> require)
    {
        foreach(string field in new[]{"schema","patches","rounds","mixed_hits","mixed_misses","mixed_boundary_hits"})
            require(before[field].AsInt64()==after[field].AsInt64(),"Seam allocation comparison changed workload: "+field);
        foreach(string field in new[]{"input_sha256","output_sha256"})
            require(before[field].AsString()==after[field].AsString(),"Seam optimization changed exact channels: "+field);
        require(after["mixed_total_bytes"].AsInt64()<before["mixed_total_bytes"].AsInt64(),
            "Mixed seam scratch did not reduce calling-thread allocation.");
        require(after["all_hit_total_bytes"].AsInt64()<before["all_hit_total_bytes"].AsInt64(),
            "All-hit seam scratch did not reduce calling-thread allocation.");
    }

    private static string Hash(IEnumerable<Data> source)
    {
        using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach(var data in source)
        {
            using var header=new MemoryStream();using var writer=new BinaryWriter(header);
            var patch=data.Patch;writer.Write(patch.Key.X);writer.Write(patch.Key.Y);writer.Write(patch.Key.Z);
            writer.Write(patch.Size);writer.Write(patch.Hole.CoveredBits);writer.Write(patch.DetailDivisor);
            writer.Write(patch.LocalGround);writer.Write(patch.ExactGroundCells);writer.Flush();hash.AppendData(header.ToArray());
            var p=data.Products??throw new InvalidOperationException("Numerical scratch fixture materialized an unexpected carrier.");
            hash.AppendData(MemoryMarshal.AsBytes(p.Vertices.AsSpan()));hash.AppendData(MemoryMarshal.AsBytes(p.Normals.AsSpan()));
            hash.AppendData(MemoryMarshal.AsBytes(p.Colors.AsSpan()));hash.AppendData(MemoryMarshal.AsBytes(p.Uv.AsSpan()));
            hash.AppendData(MemoryMarshal.AsBytes(p.Surface.AsSpan()));hash.AppendData(MemoryMarshal.AsBytes(p.C0.AsSpan()));
            hash.AppendData(MemoryMarshal.AsBytes(p.C1.AsSpan()));hash.AppendData(MemoryMarshal.AsBytes(p.C2.AsSpan()));
            hash.AppendData(MemoryMarshal.AsBytes(p.C3.AsSpan()));hash.AppendData(MemoryMarshal.AsBytes(data.Topology.Axis.Span));
            hash.AppendData(MemoryMarshal.AsBytes(data.Topology.Indices.Span));
        }
        return Convert.ToHexString(hash.GetHashAndReset());
    }
}
