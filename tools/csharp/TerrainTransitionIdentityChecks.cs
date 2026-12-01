using Godot;
using PredatorIsle.Terrain;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;
using Data=PredatorIsle.Terrain.TerrainRingMeshGeometry.Data;

namespace PredatorIsle.Checks;

// Numerical counterfactual only. This does not change production cache keys,
// publication choices, capacity, geometry, quality or coverage requirements.
internal static class TerrainTransitionIdentityChecks
{
    internal static D Run(Action<bool,string> require,bool requireExactReuse=false)
    {
        using var rows=new A();
        foreach(bool gpu in new[]{false,true})
        foreach(bool sameLevel in new[]{true,false})
        {
            using var row=One(sameLevel,gpu,requireExactReuse,require);
            rows.Add(row);
        }
        return new D
        {
            ["schema"]=1,["require_exact_reuse"]=requireExactReuse,["cases"]=rows,
            ["scope"]="Two independent dependency paths, each with CPU and GPU products. Full emitted channels and nonempty water are compared byte-for-byte, with immutable source/collision ownership, changed-owner, four changed-edge, dependency-removal, own-water and cancellation/recovery controls. Synthetic numerical proof only; no native mesh upload or whole-game performance claim."
        };
    }

    private static D One(bool sameLevel,bool gpu,bool requireReuse,Action<bool,string> require)
    {
        using var owned=new OwnedProducts();
        var topology=new TerrainRingTopology();
        var ownerPatch=sameLevel
            ?new TerrainRingLayout.Patch(new Vector3I(0,0,0),32,default)
            :new TerrainRingLayout.Patch(new Vector3I(0,0,1),160,new TerrainRingLayout.Mask(0,0,1,1));
        var dependentPatch=new TerrainRingLayout.Patch(new Vector3I(sameLevel?1:0,0,0),32,default);
        var dependent=owned.Track(Surface(dependentPatch,sameLevel?2:0,true,topology));
        var owner=owned.Track(Surface(ownerPatch,0,!sameLevel,topology));
        var source=new[]{dependent,owner};
        var plan=new TerrainRingLayout.Plan(source.Select(d=>d.Patch).ToArray(),
            new Rect2(0,0,160,160),Vector2.Zero,32,sameLevel?0:1);
        byte[][] initialInputs=Capture(source);
        var cache=new TerrainRingTransitions.Cache();
        try
        {
            var first=owned.Track(TerrainRingTransitions.Stitch(plan,source,cache:cache,gpuPages:gpu));
            require(first.StitchedVertices>0&&first.MaximumHeightAdjustment>0,
                "The counterfactual did not modify the dependent's original edge.");
            require(!sameLevel||cache.Boundaries.Count>0,
                "The same-level case did not exercise normalization cache invalidation.");
            var oldFine=Find(first,dependentPatch);
            require(oldFine.LocalWater.Count>0,
                "The dependent water control did not emit a real nonempty surface.");
            var retained=owned.Track(TerrainRingTransitions.Stitch(plan,source.Reverse(),cache:cache,gpuPages:gpu));
            require(first.Meshes.Zip(retained.Meshes).All(p=>ReferenceEquals(p.First,p.Second)),
                "Unchanged inputs did not retain their cached products.");

            // A same-level neighbor changes only its own water enablement.
            // A coarse neighbor changes an actual interior vertex well beyond
            // every child sample on x/z=32m. The dependent source is unchanged.
            Data changedOwner;
            if(sameLevel)
                changedOwner=owned.Track(owner with{ProductRevision=Data.NewRevision(),WaterEnabled=true});
            else
            {
                int row=owner.Topology.Axis.Length;
                changedOwner=owned.Track(Change(owner,(row/2)*row+row/2,0));
            }
            var changed=new[]{dependent,changedOwner};
            byte[][] changedInputs=Capture(changed);
            require(!initialInputs[1].AsSpan().SequenceEqual(changedInputs[1]),
                "The owner revision changed without an actual product or metadata change.");
            long before=GC.GetAllocatedBytesForCurrentThread();
            var actual=TerrainRingTransitions.Stitch(plan,changed,cache:cache,gpuPages:gpu);
            long allocated=GC.GetAllocatedBytesForCurrentThread()-before;
            owned.Track(actual);
            var oracle=owned.Track(TerrainRingTransitions.Stitch(plan,changed,gpuPages:gpu));
            SameCut(oracle,actual,require);
            var newFine=Find(actual,dependentPatch);
            require(SamePayload(oldFine,newFine),
                "The proposed redundant rebuild changed a dependent output channel.");
            bool retainedIdentity=ReferenceEquals(oldFine,newFine)&&
                oldFine.GeometryFingerprint==newFine.GeometryFingerprint;
            if(requireReuse)
                require(retainedIdentity,"Exact unchanged dependent output was rebuilt after a neighbor-only revision.");
            else
                require(!ReferenceEquals(oldFine,newFine)&&oldFine.GeometryFingerprint!=newFine.GeometryFingerprint,
                    "The pre-optimization counterfactual no longer reproduces a redundant dependent fingerprint change.");
            var changedOwnerOutput=Find(actual,ownerPatch);
            require(Find(first,ownerPatch).GeometryFingerprint!=changedOwnerOutput.GeometryFingerprint,
                "A changed owner's own product incorrectly retained its publication identity.");
            require(!SamePayload(Find(first,ownerPatch),changedOwnerOutput),
                "The changed owner itself did not change a real published product.");
            if(sameLevel)
                require(Find(first,ownerPatch).LocalWater.Count==0&&changedOwnerOutput.LocalWater.Count>0,
                    "The metadata control did not change the owner's actual water surface.");

            int ownerRow=changedOwner.Topology.Axis.Length;
            int edgeIndex=sameLevel?(ownerRow/2)*ownerRow+ownerRow-1:
                Array.FindIndex(changedOwner.Topology.Axis.ToArray(),
                    knot=>changedOwner.Patch.Size*knot/changedOwner.Topology.Denominator==32);
            require(edgeIndex>=0,"The parent grid did not contain the required child boundary knot.");
            using var controls=new A();
            // Each change affects a field actually consumed at the dependent
            // edge. Byte equality, not a numeric tolerance, is the oracle.
            foreach(int field in new[]{0,1,2,3})
            {
                var edgeOwner=owned.Track(Change(changedOwner,edgeIndex,field));
                var edgeSource=new[]{dependent,edgeOwner};
                byte[][] edgeInputs=Capture(edgeSource);
                var edge=owned.Track(TerrainRingTransitions.Stitch(plan,edgeSource,cache:cache,gpuPages:gpu));
                var edgeOracle=owned.Track(TerrainRingTransitions.Stitch(plan,edgeSource,gpuPages:gpu));
                SameCut(edgeOracle,edge,require);
                var edgeFine=Find(edge,dependentPatch);
                require(!SamePayload(newFine,edgeFine)&&edgeFine.GeometryFingerprint!=newFine.GeometryFingerprint,
                    "A changed sampled edge failed to invalidate the dependent's exact product.");
                Unchanged(edgeSource,edgeInputs,require);
                using var control=new D{["field"]=new[]{"height","normal","weights","material_up"}[field],
                    ["dependent_sha256"]=Digest(Snapshot(edgeFine)),["invalidated"]=true};
                controls.Add(control);
            }

            // Losing a dependency is semantically different from changing its
            // unused interior; it restores the original unstiched boundary.
            var alonePlan=plan with{Patches=new[]{dependentPatch}};
            var alone=owned.Track(TerrainRingTransitions.Stitch(alonePlan,new[]{dependent},cache:cache,gpuPages:gpu));
            var aloneOracle=owned.Track(TerrainRingTransitions.Stitch(alonePlan,new[]{dependent},gpuPages:gpu));
            SameCut(aloneOracle,alone,require);
            require(!SamePayload(newFine,alone.Meshes[0])&&
                newFine.GeometryFingerprint!=alone.Meshes[0].GeometryFingerprint,
                "Removing the edge owner incorrectly retained the previous stitch.");
            var restored=owned.Track(TerrainRingTransitions.Stitch(plan,changed,cache:cache,gpuPages:gpu));
            SameCut(oracle,restored,require);

            // Own water is deliberately independent of visual edge equality.
            var dryDependent=owned.Track(dependent with{WaterEnabled=false,ProductRevision=Data.NewRevision()});
            var drySource=new[]{dryDependent,changedOwner};
            byte[][] dryInputs=Capture(drySource);
            var dry=owned.Track(TerrainRingTransitions.Stitch(plan,drySource,cache:cache,gpuPages:gpu));
            var dryOracle=owned.Track(TerrainRingTransitions.Stitch(plan,drySource,gpuPages:gpu));
            SameCut(dryOracle,dry,require);
            require(Find(dry,dependentPatch).LocalWater.Count==0&&
                Find(dry,dependentPatch).GeometryFingerprint!=Find(restored,dependentPatch).GeometryFingerprint,
                "An own-source water change failed to invalidate the publication identity.");
            Unchanged(drySource,dryInputs,require);

            // Preserve existing atomic cache publication behavior across a
            // canceled normalization pass and a canceled final stitch pass.
            foreach(int cancelAt in new[]{source.Length+2,source.Length*3})
            {
                var interrupted=new TerrainRingTransitions.Cache();
                try
                {
                    owned.Track(TerrainRingTransitions.Stitch(plan,source,cache:interrupted,gpuPages:gpu));
                    var entries=interrupted.Entries;
                    var boundaries=interrupted.Boundaries;
                    int calls=0;bool cancelled=false;
                    try
                    {
                        owned.Track(TerrainRingTransitions.Stitch(plan,changed,
                            ()=>++calls==cancelAt,interrupted,gpu));
                    }
                    catch(OperationCanceledException){cancelled=true;}
                    require(cancelled&&calls==cancelAt&&interrupted.BoundaryScratchCount==0,
                        "Cancellation failed to stop the intended transition phase or retained boundary scratch.");
                    require(ReferenceEquals(entries,interrupted.Entries),
                        "Cancellation installed an incomplete final transition memo table.");
                    if(cancelAt<=source.Length*2)
                        require(ReferenceEquals(boundaries,interrupted.Boundaries),
                            "Canceled normalization installed an incomplete boundary memo table.");
                    var recovered=owned.Track(TerrainRingTransitions.Stitch(plan,changed,cache:interrupted,gpuPages:gpu));
                    SameCut(oracle,recovered,require);
                }
                finally{interrupted.Clear();}
            }
            Unchanged(source,initialInputs,require);
            Unchanged(changed,changedInputs,require);
            require(cache.BoundaryScratchCount==0,
                "The counterfactual retained boundary-owner scratch between publications.");
            return new D
            {
                ["kind"]=sameLevel?"same-level normalization":"coarse-to-fine sampled edge",
                ["gpu_pages"]=gpu,["input_sha256"]=Digest(initialInputs),
                ["changed_input_sha256"]=Digest(changedInputs),
                ["dependent_before_sha256"]=Digest(Snapshot(oldFine)),
                ["dependent_after_sha256"]=Digest(Snapshot(newFine)),
                ["dependent_payload_bit_exact"]=true,["nonempty_water_bit_exact"]=true,
                ["retained_dependent_identity"]=retainedIdentity,["changed_owner_invalidated"]=true,
                ["changed_edge_controls"]=controls,["dependency_removal_invalidated"]=true,
                ["own_water_invalidated"]=true,["cancellation_recovered"]=true,
                ["counterfactual_call_allocated_bytes"]=allocated,
                ["allocation_scope"]="One warmed API call including ordinary cache work; no allocation, speed or whole-game benefit is asserted."
            };
        }
        finally{cache.Clear();}
    }

    private static Data Find(TerrainRingTransitions.Result result,TerrainRingLayout.Patch patch)=>
        result.Meshes.Single(d=>d.Patch==patch);

    private static Data Change(Data source,int index,int field)
    {
        var p=source.Products??throw new InvalidOperationException("Expected managed numerical input.");
        TerrainVertexProducts next;
        if(field==0)
        {
            var v=(Vector3[])p.Vertices.Clone();
            v[index]=new Vector3(v[index].X,v[index].Y+1,v[index].Z);next=p with{Vertices=v};
        }
        else if(field==1)
        {
            var v=(Vector3[])p.Normals.Clone();
            v[index]=new Vector3(.3f,.8f,.5f).Normalized();next=p with{Normals=v};
        }
        else if(field==2)
        {
            var v=(Color[])p.Colors.Clone();
            v[index]=new Color(.75f,.1f,.05f,.1f);next=p with{Colors=v};
        }
        else
        {
            var v=(Vector2[])p.Surface.Clone();
            v[index]=new Vector2(v[index].X,TerrainMaterialShape.Encode(.25,.5));next=p with{Surface=v};
        }
        return source with{Products=next,Arrays=null!,ProductRevision=Data.NewRevision()};
    }

    private static Data Surface(TerrainRingLayout.Patch patch,float offset,bool water,TerrainRingTopology topology)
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
            normals[i]=new Vector3((float)(-wx*.002),1,(float)(-wz*.004)).Normalized();
            colors[i]=new Color(.2f,.3f,.4f,1);uv[i]=new Vector2(5,i%7);
            surface[i]=new Vector2(.25f,TerrainMaterialShape.Encode(.25,normals[i].Y));
            for(int lane=0;lane<4;lane++)
            {c0[i*4+lane]=i+lane;c1[i*4+lane]=i+lane;c2[i*4+lane]=lane*.25f;}
            c3[i*4]=65536*64;c3[i*4+1]=80+(120<<8)+(64<<16);
            c3[i*4+2]=i%17;c3[i*4+3]=64+(100<<8)+(60<<16);
        }
        var data=new Data(patch,grid,null!,Array.Empty<byte>(),0,0,-1,Array.Empty<byte>(),0)
        {
            Products=new TerrainVertexProducts(vertices,normals,colors,uv,surface,c0,c1,c2,c3),
            WaterEnabled=water,BeachesEnabled=true,WaterLevel=5
        };
        // A separate native canonical array proves that visual transition
        // editing never mutates the original collision representation.
        var ground=data.AuthoritativeGround;ground.Resize((int)Mesh.ArrayType.Max);
        ground[(int)Mesh.ArrayType.Vertex]=vertices;ground[(int)Mesh.ArrayType.Normal]=normals;
        ground[(int)Mesh.ArrayType.Color]=colors;ground[(int)Mesh.ArrayType.TexUV]=uv;
        ground[(int)Mesh.ArrayType.TexUV2]=surface;ground[(int)Mesh.ArrayType.Custom0]=c0;
        ground[(int)Mesh.ArrayType.Custom1]=c1;ground[(int)Mesh.ArrayType.Custom2]=c2;
        ground[(int)Mesh.ArrayType.Custom3]=c3;ground[(int)Mesh.ArrayType.Index]=grid.Indices.ToArray();
        data.Collision["ground_faces"]=new[]{vertices[0],vertices[1],vertices[row]};
        return data;
    }

    private static void SameCut(TerrainRingTransitions.Result expected,TerrainRingTransitions.Result actual,
        Action<bool,string> require)
    {
        require(expected.StitchedVertices==actual.StitchedVertices&&
            BitConverter.DoubleToInt64Bits(expected.MaximumHeightAdjustment)==BitConverter.DoubleToInt64Bits(actual.MaximumHeightAdjustment),
            "The cache changed the current call's stitching diagnostics.");
        require(expected.Meshes.Length==actual.Meshes.Length&&expected.Meshes.Zip(actual.Meshes).All(p=>SamePayload(p.First,p.Second)),
            "The cache changed exact output channels, ownership, order or borrowed collision products.");
    }

    private static bool SamePayload(Data a,Data b)=>
        Snapshot(a).AsSpan().SequenceEqual(Snapshot(b))&&a.GroundRevision==b.GroundRevision&&
        ReferenceEquals(a.AuthoritativeGround,b.AuthoritativeGround)&&ReferenceEquals(a.Collision,b.Collision)&&
        ReferenceEquals(a.PreparedGroundShape,b.PreparedGroundShape)&&ReferenceEquals(a.Features,b.Features)&&
        ReferenceEquals(a.Structures,b.Structures)&&ReferenceEquals(a.StructureFlow,b.StructureFlow)&&
        ReferenceEquals(a.Sidecars,b.Sidecars);

    private static byte[][] Capture(Data[] source)=>source.Select(Snapshot).ToArray();

    private static void Unchanged(Data[] source,byte[][] before,Action<bool,string> require)
    {
        require(source.Length==before.Length&&source.Select((d,i)=>Snapshot(d).AsSpan().SequenceEqual(before[i])).All(x=>x),
            "Transition evaluation changed an immutable original channel or collision product.");
    }

    private static byte[] Snapshot(Data d)
    {
        using var stream=new MemoryStream();using var writer=new BinaryWriter(stream);
        writer.Write(d.Patch.Key.X);writer.Write(d.Patch.Key.Y);writer.Write(d.Patch.Key.Z);writer.Write(d.Patch.Size);
        writer.Write(d.Patch.Hole.CoveredBits);writer.Write(d.Patch.DetailDivisor);writer.Write(d.Patch.LocalGround);
        writer.Write(d.Patch.ExactGroundCells);writer.Write(d.Topology.Denominator);
        Raw(d.Topology.Axis.ToArray());Raw(d.Topology.Indices.ToArray());
        var v=d.Products??throw new InvalidOperationException("Expected managed numerical product.");
        Raw(v.Vertices);Raw(v.Normals);Raw(v.Colors);Raw(v.Uv);Raw(v.Surface);Raw(v.C0);Raw(v.C1);Raw(v.C2);Raw(v.C3);
        writer.Write(d.ExtensionRows);writer.Write(d.ExtensionMask);writer.Write(d.BadlandsSlot);
        Bytes(d.ExtensionData);writer.Write(d.AlienFlowRows);Bytes(d.AlienFlow);
        writer.Write(d.WaterEnabled);writer.Write(d.BeachesEnabled);writer.Write(d.WaterLevel);
        writer.Write(d.HasMountain);writer.Write(d.HasStructureCollision);writer.Write(d.AdditionalBytes);
        writer.Write(d.PreparedGroundShapeBytes);Raw(d.RefinementRegions);
        Bytes(Native(d.AuthoritativeGround));Bytes(Native(d.Collision));Bytes(Native(d.LocalWater));
        Bytes(Native(d.Structures));Bytes(Native(d.Features));Bytes(Native(d.StructureFlow));
        writer.Write(d.GpuPage is not null);
        if(d.GpuPage is {} page)
        {
            writer.Write(page.Rows);writer.Write(page.ControlMask);writer.Write(page.Bands);writer.Write(page.HasConstantColor);
            Raw(new[]{page.ConstantColor});Raw(new[]{page.Bounds});Bytes(page.Bytes);
        }
        writer.Flush();return stream.ToArray();
        void Raw<T>(T[] a) where T:unmanaged
        {
            var bytes=MemoryMarshal.AsBytes(a.AsSpan());writer.Write(bytes.Length);writer.Write(bytes);
        }
        void Bytes(byte[] a){writer.Write(a.Length);writer.Write(a);}
    }

    private static byte[] Native(A input){using Variant value=input;return GD.VarToBytes(value);}
    private static byte[] Native(D input){using Variant value=input;return GD.VarToBytes(value);}
    private static string Digest(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes));
    private static string Digest(byte[][] rows)
    {
        using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach(var row in rows)hash.AppendData(row);
        return Convert.ToHexString(hash.GetHashAndReset());
    }

    // All tracked containers were created by this isolated fixture or its
    // numerical output. Reference identity prevents disposal of a shared
    // wrapper twice. No scene, material, shape or host resource is borrowed.
    private sealed class OwnedProducts:IDisposable
    {
        private readonly HashSet<IDisposable> values=new(ReferenceEqualityComparer.Instance);
        internal Data Track(Data data)
        {
            values.Add(data.Structures);values.Add(data.Features);values.Add(data.StructureFlow);
            values.Add(data.Collision);values.Add(data.AuthoritativeGround);values.Add(data.LocalWater);
            if(data.CpuArraysMaterialized)values.Add(data.Arrays);
            return data;
        }
        internal TerrainRingTransitions.Result Track(TerrainRingTransitions.Result result)
        {foreach(var data in result.Meshes)Track(data);return result;}
        public void Dispose(){foreach(var value in values)value.Dispose();values.Clear();}
    }
}
