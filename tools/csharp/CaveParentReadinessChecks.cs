using Godot;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using PredatorIsle.Caves;
using PredatorIsle.Terrain;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

/// <summary>Exact parent-set parity and repeated readiness allocation evidence.</summary>
internal static class CaveParentReadinessChecks
{
    internal static D Run(Node owner,Action<bool,string> require)
    {
        using var renderer=new CaveSurfaceRenderer();
        using var mesh=new ArrayMesh();using var alternate=new ArrayMesh();
        using var arrays=new A();arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex]=new[]{Vector3.Zero,Vector3.Right*64,Vector3.Back*64};
        arrays[(int)Mesh.ArrayType.Index]=new[]{0,1,2};
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,arrays);
        alternate.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,arrays);
        var nodes=new List<MeshInstance3D>();
        MeshInstance3D Node(float x,bool owned=false)
        {
            var node=new MeshInstance3D{Mesh=mesh,Position=Vector3.Right*x,Visible=false};
            node.SetMeta("tile",new Vector3I((int)(x/64),0,0));
            if(owned)
            {
                using var regions=new A{new Rect2(Vector2.Zero,Vector2.One*64)};
                node.SetMeta("terrain_owned_regions",regions);
            }
            owner.AddChild(node);nodes.Add(node);return node;
        }
        int comparisons=0;
        void Compare(string label,A current,A proposed,D columns,bool? expected=null)
        {
            bool reference=Exhaustive(current,proposed,columns);
            bool actual=renderer.SameParents(current,proposed,columns);
            require(actual==reference&&(!expected.HasValue||actual==expected.Value),
                "Parent readiness changed exhaustive semantics: "+label);
            comparisons++;
        }
        void Case(string label,D columns,bool expected,MeshInstance3D[] current,MeshInstance3D[] proposed)
        {
            using var before=new A();using var after=new A();
            foreach(var node in current)before.Add(node);
            foreach(var node in proposed)after.Add(node);
            Compare(label,before,after,columns,expected);
        }
        using var local=new D{[Vector2I.Zero]=true};
        using var distantColumns=new D{[new Vector2I(4,0)]=true};
        using var empty=new D();
        try
        {
            var a=Node(0);var b=Node(0);var far=Node(256);var otherFar=Node(256,true);
            var owned=Node(0,true);var noMesh=Node(0);noMesh.Mesh=null;
            Case("unchanged",local,true,new[]{a,far},new[]{a,far});
            Case("disjoint replacement",local,true,new[]{a,far},new[]{a,otherFar});
            Case("affected replacement",local,false,new[]{a,far},new[]{b,far});
            Case("affected removal",local,false,new[]{a,far},new[]{far});
            Case("affected addition",local,false,new[]{far},new[]{owned,far});
            Case("missing mesh",local,true,new[]{noMesh,far},new[]{far});
            Case("empty columns",empty,true,new[]{a,a},new[]{b,b,b});
            Case("duplicate current affected",local,true,new[]{a,a,far},new[]{a,far});
            Case("duplicate proposed affected",local,false,new[]{a,far},new[]{a,a,far});
            Case("duplicate proposed distant",local,true,new[]{a,far},new[]{a,far,far});
            Case("changed columns",distantColumns,false,new[]{a,far},new[]{a,otherFar});
            Case("fresh columns after false result",local,true,new[]{a,far},new[]{a,otherFar});
            using(var keyedCurrent=new D{[Vector3I.Zero]=a,[new Vector3I(4,0,0)]=far})
            using(var keyedProposed=new D{[Vector3I.Zero]=a,[new Vector3I(4,0,0)]=otherFar})
            {
                var changedKeys=new[]{new Vector3I(4,0,0)};
                require(renderer.SameChangedKeyedParents(keyedCurrent,keyedProposed,changedKeys,local)&&
                    !renderer.SameChangedKeyedParents(keyedCurrent,keyedProposed,changedKeys,distantColumns),
                    "Changed-key comparison missed a disjoint or affected replacement");
                otherFar.GlobalPosition=Vector3.Zero;
                require(!renderer.SameChangedKeyedParents(keyedCurrent,keyedProposed,changedKeys,local),
                    "Changed-key comparison reused a stale native transform");
                otherFar.GlobalPosition=Vector3.Right*256;
                require(renderer.SameKeyedParents(keyedCurrent,keyedProposed,local)&&
                    !renderer.SameKeyedParents(keyedCurrent,keyedProposed,distantColumns),
                    "Tile-keyed publication misclassified a disjoint or affected replacement");
                keyedProposed[Vector3I.Zero]=b;
                require(!renderer.SameKeyedParents(keyedCurrent,keyedProposed,local),
                    "Tile-keyed publication missed an affected parent replacement");
                require(!renderer.SameChangedKeyedParents(keyedCurrent,keyedProposed,new[]{Vector3I.Zero,changedKeys[0]},local),
                    "Changed-key comparison missed an affected replacement");
                keyedProposed.Remove(Vector3I.Zero);
                require(!renderer.SameChangedKeyedParents(keyedCurrent,keyedProposed,new[]{Vector3I.Zero,changedKeys[0]},local),
                    "Changed-key comparison missed an affected removal");
                require(!renderer.SameKeyedParents(keyedCurrent,keyedProposed,local),
                    "Tile-keyed publication missed an affected parent removal");
                keyedProposed[Vector3I.Zero]=a;
                require(renderer.SameKeyedParents(keyedCurrent,keyedProposed,local),
                    "Restoring the exact keyed parent did not clear the dependency");
            }

            // The same proposed array is rechecked after real node mutations.
            // No readiness answer or native ownership metadata is memoized.
            using var fixedCurrent=new A{a,far};using var fixedProposed=new A{a,otherFar};
            otherFar.GlobalPosition=Vector3.Zero;
            Compare("moved proposed parent",fixedCurrent,fixedProposed,local,false);
            otherFar.GlobalPosition=Vector3.Right*256;
            Compare("moved parent restored",fixedCurrent,fixedProposed,local,true);
            far.Mesh=null;
            Compare("missing former parent mesh",fixedCurrent,fixedProposed,distantColumns,false);
            otherFar.Mesh=null;
            Compare("both distant meshes removed",fixedCurrent,fixedProposed,distantColumns,true);
            far.Mesh=mesh;otherFar.Mesh=mesh;
            using var shiftedOwned=new A{new Rect2(Vector2.Right*256,Vector2.One*64)};
            owned.SetMeta("terrain_owned_regions",shiftedOwned);
            Case("changed owned mask",local,true,new[]{a},new[]{a,owned});
            owned.RemoveMeta("terrain_owned_regions");
            Case("removed owned mask uses mesh bounds",local,false,new[]{a},new[]{a,owned});
            a.Mesh=alternate;a.Basis=Basis.FromEuler(new Vector3(0,.25f,0));
            Case("common current mesh and transform",local,true,new[]{a,far},new[]{a,otherFar});
            a.Mesh=mesh;a.Basis=Basis.Identity;

            using var snapshotSource=new D{["node"]=a,["mesh"]=mesh,["origin"]=a.GlobalPosition};
            using var sources=new D{[Vector3I.Zero.ToString()]=snapshotSource};
            using var snapshot=new D{["sources"]=sources};using var oneParent=new A{a};
            require(renderer.matches(snapshot,oneParent,local),"Parent snapshot fixture does not match its original geometry");
            a.Mesh=alternate;
            require(!renderer.matches(snapshot,oneParent,local),"Parent readiness bypassed actual prepared mesh invalidation");
            a.Mesh=mesh;a.GlobalPosition=Vector3.Right;
            require(!renderer.matches(snapshot,oneParent,local),"Parent readiness bypassed actual prepared origin invalidation");
            a.GlobalPosition=Vector3.Zero;a.Basis=Basis.FromEuler(new Vector3(0,.25f,0));
            require(!renderer.matches(snapshot,oneParent,local),"Parent readiness bypassed actual prepared basis invalidation");
            a.Basis=Basis.Identity;

            var retired=Node(0,true);using var retiredArray=new A{retired};retired.Free();
            using var noParents=new A();
            Compare("retired current node",retiredArray,noParents,local,true);
            Compare("retired proposed node",noParents,retiredArray,local,true);
            using var nullable=new A{default(Variant),a};
            Compare("null parent entries",nullable,oneParent,local,true);

            // Exercise all pairs of bounded multisets, including changed masks,
            // duplicate identities, parent order, empty lists and nil entries.
            var variants=new List<A>();
            try
            {
                variants.Add(new A());
                foreach(var first in new MeshInstance3D?[]{a,b,far,owned,noMesh,null})
                {
                    variants.Add(new A{first is null?default(Variant):Variant.From(first)});
                    foreach(var second in new MeshInstance3D?[]{a,far,owned,null})
                        variants.Add(new A{first is null?default(Variant):Variant.From(first),
                            second is null?default(Variant):Variant.From(second)});
                }
                foreach(var before in variants)foreach(var after in variants)
                {
                    Compare("bounded multiset/local",before,after,local);
                    Compare("bounded multiset/distant",before,after,distantColumns);
                }
            }
            finally {foreach(var variant in variants)variant.Dispose();}

            // Match the production 300-owner partition and repeat unchanged
            // readiness after warmup. Timing is evidence, not a machine-speed
            // assertion; allocation is measured on this same calling thread.
            const int parentCount=300,retries=32;
            using var current=new A();using var proposed=new A();
            for(int index=0;index<parentCount;index++)
            {
                var node=Node(index*256,true);current.Add(node);proposed.Add(node);
            }
            for(int warm=0;warm<3;warm++)
            {require(Exhaustive(current,proposed,local)&&renderer.SameParents(current,proposed,local),"Readiness allocation fixture changed its parent set");}
            var watch=Stopwatch.StartNew();long start=GC.GetAllocatedBytesForCurrentThread();bool allReference=true;
            for(int retry=0;retry<retries;retry++)allReference&=Exhaustive(current,proposed,local);
            long referenceBytes=GC.GetAllocatedBytesForCurrentThread()-start;double referenceMs=watch.Elapsed.TotalMilliseconds;
            watch.Restart();start=GC.GetAllocatedBytesForCurrentThread();bool allOptimized=true;
            for(int retry=0;retry<retries;retry++)allOptimized&=renderer.SameParents(current,proposed,local);
            long optimizedBytes=GC.GetAllocatedBytesForCurrentThread()-start;double optimizedMs=watch.Elapsed.TotalMilliseconds;
            require(allReference&&allOptimized&&optimizedBytes<referenceBytes,
                "Repeated exact parent comparison failed or retained its exhaustive native metadata allocation cost");
            var broadPhase=VerifyOwnershipBroadPhase(owner,require);
            return new D{["oracle_comparisons"]=comparisons,["partition_owners"]=parentCount,["repeated_readiness_checks"]=retries,
                ["exhaustive_main_thread_allocated_bytes"]=referenceBytes,["optimized_main_thread_allocated_bytes"]=optimizedBytes,
                ["exhaustive_elapsed_ms"]=referenceMs,["optimized_elapsed_ms"]=optimizedMs,
                ["ownership_broad_phase"]=broadPhase,
                ["persistent_readiness_cache"]=false,
                ["scope"]="Exhaustive same-call parent-set parity, duplicate/nil/retired nodes, changed footprints, live mesh/origin/basis invalidation, and repeated native ownership allocation evidence. Timing is diagnostic, not a hardware threshold."};
        }
        finally {foreach(var node in nodes)if(GodotObject.IsInstanceValid(node))node.Free();}
    }

    private static D VerifyOwnershipBroadPhase(Node owner,Action<bool,string> require)
    {
        using var renderer=new CaveSurfaceRenderer();using var carrier=new ArrayMesh();
        using var template=new ArrayMesh();carrier.SetMeta("terrain_gpu_template",template);
        var nodes=new List<MeshInstance3D>();
        var probe=new MeshInstance3D{Mesh=carrier,Position=new Vector3(-513,7,-195),Visible=false};
        owner.AddChild(probe);nodes.Add(probe);
        var masks=new HashSet<uint>{0,TerrainRingResidency.AllCells};
        // Every rectangular hole, every single owned/removed child, and
        // irregular deterministic masks exercise the actual rectangle merger.
        for(int z0=0;z0<5;z0++)for(int x0=0;x0<5;x0++)
        for(int z1=z0+1;z1<=5;z1++)for(int x1=x0+1;x1<=5;x1++)
            masks.Add(new TerrainRingLayout.Mask(x0,z0,x1,z1).CoveredBits);
        for(int bit=0;bit<25;bit++){masks.Add(1u<<bit);masks.Add(TerrainRingResidency.AllCells^(1u<<bit));}
        uint random=0x73921u;
        for(int sample=0;sample<96;sample++)
        {random=unchecked(random*1664525u+1013904223u);masks.Add(random&TerrainRingResidency.AllCells);}
        var spans=new[]{.1,3.7,16.0,32.0,160.0,800.0,4000.0,60000.0};
        int rectangles=0,comparisons=0,producerCases=0,roundingCases=0;
        try
        {
            foreach(double span in spans)foreach(uint bits in masks)
            {
                var patch=new TerrainRingLayout.Patch(new Vector3I(-3,2,2),span,
                    TerrainRingLayout.Mask.FromVisible(TerrainRingResidency.AllCells&~bits));
                ChunkTerrain.AttachRingOwnership(carrier,patch);
                using var emitted=carrier.GetMeta("terrain_owned_regions").AsGodotArray();
                var exact=patch.OwnedRegions();var bound=carrier.GetMeta("terrain_owned_bounds").AsRect2();
                require(emitted.Count==exact.Length,"Ownership broad-phase changed the actual producer rectangles");
                for(int index=0;index<exact.Length;index++)
                {
                    var region=emitted[index].AsRect2();
                    require(region==exact[index]&&region.Position.X>=bound.Position.X&&region.Position.Y>=bound.Position.Y&&
                        region.End.X<=bound.End.X&&region.End.Y<=bound.End.Y,
                        "A producer ownership rectangle escaped its conservative mesh bound");
                    rectangles++;
                }
                probe.SetMeta("terrain_owned_regions",emitted);
                var offset=new Vector2(probe.GlobalPosition.X,probe.GlobalPosition.Z);
                float size=(float)span,side=Math.Min(64,size/10);
                foreach(var local in new[]{new Rect2(new Vector2(-65,-65),Vector2.One*64),
                    new Rect2(new Vector2(-.25f,-.25f),Vector2.One*side),
                    new Rect2(Vector2.One*(size*.45f),Vector2.One*side),
                    new Rect2(Vector2.One*(size-side*.5f),Vector2.One*side),
                    new Rect2(Vector2.One*(size+1),Vector2.One*64)})
                {
                    var column=local;column.Position+=offset;var bounds=new[]{column};
                    require(renderer.Touches(probe,bounds)==Touches(probe,bounds),
                        "Ownership broad-phase disagreed with exhaustive masked/empty-carrier geometry");
                    comparisons++;
                }
                var worldBound=bound;worldBound.Position+=offset;
                foreach(var local in exact)
                {
                    var world=local;world.Position+=offset;
                    // A rounded local AABB translated once can miss the last
                    // ULP of an actual region translated before its size add.
                    // Demand that sliver explicitly; broad-phase may only
                    // reject when the original exact predicate rejects too.
                    if(world.End.X>worldBound.End.X)
                    {
                        var column=new[]{new Rect2(new Vector2(worldBound.End.X,world.Position.Y),Vector2.One*64)};
                        require(Touches(probe,column)&&renderer.Touches(probe,column),
                            "Translated ownership broad-phase lost a float-rounding boundary sliver");
                        roundingCases++;
                    }
                    if(world.End.Y>worldBound.End.Y)
                    {
                        var column=new[]{new Rect2(new Vector2(world.Position.X,worldBound.End.Y),Vector2.One*64)};
                        require(Touches(probe,column)&&renderer.Touches(probe,column),
                            "Translated ownership broad-phase lost a float-rounding boundary sliver");
                        roundingCases++;
                    }
                }
                producerCases++;
            }
            require(carrier.GetSurfaceCount()==0&&roundingCases>0,
                "Ownership broad-phase fixture lost its empty-carrier or fractional-rounding coverage");

            // Repeated successful snapshot validation still checks all live
            // identities/transforms, but distant ownership arrays stay native.
            const int parentCount=300,retries=32;
            ChunkTerrain.AttachRingOwnership(carrier,new TerrainRingLayout.Patch(Vector3I.Zero,32,default));
            using var owned=carrier.GetMeta("terrain_owned_regions").AsGodotArray();
            using var proposed=new A();MeshInstance3D? first=null;
            for(int index=0;index<parentCount;index++)
            {
                var node=new MeshInstance3D{Mesh=carrier,Position=Vector3.Right*(index*256),Visible=false};
                node.SetMeta("tile",new Vector3I(index*8,0,0));node.SetMeta("terrain_owned_regions",owned);
                owner.AddChild(node);nodes.Add(node);proposed.Add(node);first??=node;
            }
            using var columns=new D{[Vector2I.Zero]=true};
            var initial=first??throw new InvalidOperationException("Missing broad-phase fixture parent");
            using var source=new D{["node"]=initial,["mesh"]=carrier,["origin"]=initial.GlobalPosition,
                ["owned_regions"]=owned.Duplicate(true)};
            using var sources=new D{[Vector3I.Zero.ToString()]=source};using var snapshot=new D{["sources"]=sources};
            void SnapshotParity(string label,bool expected)
            {require(renderer.matches(snapshot,proposed,columns)==expected&&ExhaustiveMatches(snapshot,proposed,columns)==expected,
                "Broad-phase snapshot validation changed after "+label);}
            initial.GlobalPosition=Vector3.Right;SnapshotParity("origin change",false);
            initial.GlobalPosition=Vector3.Zero;initial.Basis=Basis.FromEuler(Vector3.Up*.25f);SnapshotParity("basis change",false);
            initial.Basis=Basis.Identity;
            using(var changedOwnership=new A{new Rect2(Vector2.Zero,Vector2.One*16)})
            {
                initial.SetMeta("terrain_owned_regions",changedOwnership);
                SnapshotParity("ownership changed with identical mesh and transform",false);
                initial.SetMeta("terrain_owned_regions",owned);
                SnapshotParity("ownership restored",true);
            }
            using var outside=new A{new Rect2(new Vector2(256,0),Vector2.One*64)};
            initial.SetMeta("terrain_owned_regions",outside);
            var outsideColumns=new[]{new Rect2(new Vector2(256,0),Vector2.One*64)};
            require(Touches(initial,outsideColumns)&&renderer.Touches(initial,outsideColumns),
                "Changed node ownership outside its current mesh's producer bound was rejected");
            initial.SetMeta("terrain_owned_regions",owned);SnapshotParity("changed ownership restored",true);
            var distant=proposed[1].As<MeshInstance3D>();
            using(var changedOwnership=new A{new Rect2(new Vector2(-256,0),Vector2.One*32)})
            {
                distant.SetMeta("terrain_owned_regions",changedOwnership);
                SnapshotParity("distant owner moved into the snapshot footprint without changing its mesh",false);
                changedOwnership[0]=new Rect2(Vector2.Zero,Vector2.One*32);
                SnapshotParity("mutable ownership became equal to the producer",true);
                changedOwnership[0]=new Rect2(new Vector2(-256,0),Vector2.One*32);
                SnapshotParity("equal ownership mutated back into the snapshot footprint",false);
                distant.SetMeta("terrain_owned_regions",owned);
                SnapshotParity("distant producer restored",true);
            }
            using(var mutableMesh=new ArrayMesh())
            using(var mutableOwnership=new A{new Rect2(Vector2.Zero,Vector2.One*32)})
            {
                mutableMesh.SetMeta("terrain_owned_bounds",new Rect2(Vector2.Zero,Vector2.One*32));
                mutableMesh.SetMeta("terrain_owned_regions",mutableOwnership);
                initial.Mesh=mutableMesh;initial.SetMeta("terrain_owned_regions",mutableOwnership);
                mutableOwnership[0]=outside[0];
                require(Touches(initial,outsideColumns)&&renderer.Touches(initial,outsideColumns),
                    "Mutable mesh ownership bypassed the exhaustive fallback after an in-place change");
                initial.Mesh=carrier;initial.SetMeta("terrain_owned_regions",owned);
            }
            using var unknown=new ArrayMesh();initial.Mesh=unknown;SnapshotParity("unknown mesh replacement",false);
            initial.SetMeta("terrain_owned_regions",outside);
            require(renderer.Touches(initial,outsideColumns)&&Touches(initial,outsideColumns),
                "Unknown mesh ownership outside its empty AABB lost the exhaustive fallback");
            initial.Mesh=carrier;initial.SetMeta("terrain_owned_regions",owned);SnapshotParity("current producer restored",true);
            initial.Mesh=null;SnapshotParity("null mesh",false);initial.Mesh=carrier;
            columns[new Vector2I(4,0)]=true;SnapshotParity("new affected column",false);columns.Remove(new Vector2I(4,0));
            SnapshotParity("original columns restored",true);
            require(owned.IsReadOnly,"Producer ownership can mutate without rebuilding its conservative bound");
            for(int warm=0;warm<3;warm++)
                require(ExhaustiveMatches(snapshot,proposed,columns)&&renderer.matches(snapshot,proposed,columns),
                    "Broad-phase snapshot allocation fixture has mismatched parents");
            var watch=Stopwatch.StartNew();long start=GC.GetAllocatedBytesForCurrentThread();bool reference=true;
            for(int retry=0;retry<retries;retry++)reference&=ExhaustiveMatches(snapshot,proposed,columns);
            long referenceBytes=GC.GetAllocatedBytesForCurrentThread()-start;double referenceMs=watch.Elapsed.TotalMilliseconds;
            watch.Restart();start=GC.GetAllocatedBytesForCurrentThread();bool optimized=true;
            for(int retry=0;retry<retries;retry++)optimized&=renderer.matches(snapshot,proposed,columns);
            long optimizedBytes=GC.GetAllocatedBytesForCurrentThread()-start;double optimizedMs=watch.Elapsed.TotalMilliseconds;
            require(reference&&optimized&&optimizedBytes<referenceBytes,
                $"Snapshot broad-phase retained exhaustive distant ownership-array allocation (reference={reference}, optimized={optimized}, exhaustive_bytes={referenceBytes}, optimized_bytes={optimizedBytes})");
            VerifyPooledOwnership(owner,require,renderer);
            VerifyCpuOwnership(owner,require,renderer);
            return new D{["producer_mask_size_cases"]=producerCases,["actual_owned_rectangles"]=rectangles,
                ["exhaustive_intersection_comparisons"]=comparisons,["float_rounding_boundary_cases"]=roundingCases,
                ["partition_owners"]=parentCount,["repeated_matches"]=retries,
                ["exhaustive_main_thread_allocated_bytes"]=referenceBytes,["optimized_main_thread_allocated_bytes"]=optimizedBytes,
                ["exhaustive_elapsed_ms"]=referenceMs,["optimized_elapsed_ms"]=optimizedMs,
                ["pooled_restage_and_unknown_mesh"]=true,["gpu_empty_carrier_and_cpu_conversion"]=true,
                ["independent_node_ownership_and_mutable_producer"]=true,
                ["scope"]="Actual producer metadata and exhaustive intersection/snapshot parity across rectangular, irregular, full/empty and fractional-span ownership; independent node masks, mutable producers, current mesh/origin/basis/columns, pooled restage and real GPU-to-CPU metadata conversion. No persistent readiness answers."};
        }
        finally {foreach(var node in nodes)if(GodotObject.IsInstanceValid(node))node.Free();}
    }

    private static void VerifyPooledOwnership(Node owner,Action<bool,string> require,CaveSurfaceRenderer renderer)
    {
        using var host=new ChunkTerrain{nested_rings=true,terrain_collision_enabled=false,terrain_shadows=false};
        using var small=new ArrayMesh();using var large=new ArrayMesh();using var unknown=new ArrayMesh();
        using var arrays=new A();arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex]=new[]{Vector3.Zero,Vector3.Right*160,Vector3.Back*160};
        foreach(var mesh in new[]{small,large,unknown})mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,arrays);
        ChunkTerrain.AttachRingOwnership(small,new TerrainRingLayout.Patch(Vector3I.Zero,32,default));
        ChunkTerrain.AttachRingOwnership(large,new TerrainRingLayout.Patch(Vector3I.Zero,160,new(1,1,4,4)));
        MeshInstance3D? node=null;
        try
        {
            var firstKey=new Vector3I(-2,1,0);host._stage_chunk(firstKey,1,small);
            node=host._staged[firstKey].As<MeshInstance3D>();host.RemoveChild(node);owner.AddChild(node);
            require(node.GetMeta("terrain_owned_regions").AsGodotArray().RecursiveEqual(small.GetMeta("terrain_owned_regions").AsGodotArray()),
                "Actual initial staging lost the ownership producer association");
            host._staged.Clear();host._release_node(node);
            require(!renderer.Touches(node,new[]{new Rect2(new Vector2(-64,32),Vector2.One*64)}),
                "A released pooled owner retained readiness geometry");
            var nextKey=new Vector3I(3,-2,1);host._stage_chunk(nextKey,1,large);
            require(host._staged[nextKey].As<MeshInstance3D>()==node&&node.Mesh==large&&
                node.GetMeta("terrain_owned_regions").AsGodotArray().RecursiveEqual(large.GetMeta("terrain_owned_regions").AsGodotArray()),
                "Actual pooled restage retained the prior mesh's ownership metadata");
            var columns=new[]{new Rect2(new Vector2(480,-320),Vector2.One*64)};
            require(renderer.Touches(node,columns)&&Touches(node,columns),
                "Pooled restage retained the old small-mesh broad-phase bound or origin");
            host._staged.Clear();host._release_node(node);host._stage_chunk(Vector3I.Zero,1,unknown);
            require(!node.HasMeta("terrain_owned_regions")&&!node.Mesh.HasMeta("terrain_owned_bounds")&&
                renderer.Touches(node,new[]{new Rect2(new Vector2(64,0),Vector2.One*64)})==
                Touches(node,new[]{new Rect2(new Vector2(64,0),Vector2.One*64)}),
                "Legacy pooled restage retained an old producer's owned bound or mask");
        }
        finally
        {
            host._staged.Clear();host._chunk_pool.Clear();
            if(GodotObject.IsInstanceValid(node))node!.Free();host.Free();
        }
    }

    private static void VerifyCpuOwnership(Node owner,Action<bool,string> require,CaveSurfaceRenderer renderer)
    {
        var topology=new TerrainRingTopology().Get(1,false,default);
        var products=new TerrainVertexProducts(new[]{Vector3.Zero,Vector3.Right*32,Vector3.Back*32,new Vector3(32,0,32)},
            new[]{Vector3.Up,Vector3.Up,Vector3.Up,Vector3.Up},new Color[4],new Vector2[4],new Vector2[4],
            new float[16],new float[16],new float[16],new float[16]);
        using var arrays=products.ToArrays(topology);
        var page=TerrainGpuGridPage.Create(products,2);
        var data=new TerrainRingMeshGeometry.Data(new(Vector3I.Zero,32,default),topology,arrays,Array.Empty<byte>(),0,0,-1,Array.Empty<byte>(),0)
            {GpuPage=page};
        using var shader=new Shader{Code="shader_type spatial; uniform bool terrain_grid_enabled=false; uniform sampler2D terrain_grid_payload; uniform int terrain_grid_rows=2; uniform float terrain_grid_scale=1.0; uniform int terrain_grid_control_mask=0; uniform bool terrain_grid_color_is_constant=false; uniform vec4 terrain_grid_constant_color=vec4(0.0);"};
        using var material=new ShaderMaterial{Shader=shader};using var carrier=new ArrayMesh();using var carrierArrays=new A();
        carrierArrays.Resize((int)Mesh.ArrayType.Max);
        carrierArrays[(int)Mesh.ArrayType.Vertex]=new[]{page.Bounds.Position,page.Bounds.End,page.Bounds.Position};
        carrier.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,carrierArrays);carrier.SurfaceSetMaterial(0,material);
        ChunkTerrain.AttachRingOwnership(carrier,data.Patch);
        var grids=new TerrainGpuGrids();grids.AttachPayload(carrier,data);
        var node=new MeshInstance3D{Mesh=carrier,Position=new Vector3(-64,0,128),Visible=false};
        node.SetMeta("terrain_owned_regions",carrier.GetMeta("terrain_owned_regions"));owner.AddChild(node);
        Mesh? converted=null;
        try
        {
            TerrainGpuGrids.Stage(node);
            var columns=new[]{new Rect2(new Vector2(-64,128),Vector2.One*64)};
            require(renderer.Touches(node,columns)&&Touches(node,columns),"Real GPU carrier lost its ownership coverage");
            TerrainGpuGrids.EnsureCpuSurface(node);converted=node.Mesh;
            require(converted is not null&&converted!=carrier&&converted.HasMeta("terrain_owned_bounds")&&
                converted.GetMeta("terrain_owned_bounds").AsRect2()==carrier.GetMeta("terrain_owned_bounds").AsRect2()&&
                converted.GetMeta("terrain_owned_regions").AsGodotArray().RecursiveEqual(carrier.GetMeta("terrain_owned_regions").AsGodotArray())&&
                renderer.Touches(node,columns)&&Touches(node,columns),
                "Equivalent GPU-to-CPU conversion lost producer metadata or changed exact ownership");
        }
        finally {node.Free();grids.Clear();converted?.Dispose();}
    }

    private static bool ExhaustiveMatches(D snapshot,A nodes,D columns)
    {
        var seen=new HashSet<string>();var sources=snapshot["sources"].AsGodotDictionary();
        var bounds=CaveSurfaceRenderer.ColumnBounds(columns);
        foreach(var raw in nodes)
        {
            var node=raw.As<MeshInstance3D>();if(!Touches(node,bounds))continue;
            string id=node.GetMeta("tile",Vector3I.Zero).AsVector3I().ToString();
            if(!sources.ContainsKey(id))return false;
            var source=sources[id].AsGodotDictionary();
            if(source["node"].AsGodotObject()!=node||source["mesh"].As<Mesh>()!=node.Mesh||
                source["origin"].AsVector3()!=node.GlobalPosition||!node.GlobalBasis.IsEqualApprox(Basis.Identity))return false;
            // Independent exhaustive oracle must validate the ownership
            // rectangles as well as mesh identity and transform.
            if(source.ContainsKey("owned_regions")!=node.HasMeta("terrain_owned_regions"))return false;
            if(source.ContainsKey("owned_regions"))
            {
                var expected=source["owned_regions"].AsGodotArray();
                var actual=node.GetMeta("terrain_owned_regions").AsGodotArray();
                if(expected.Count!=actual.Count)return false;
                for(int index=0;index<expected.Count;index++)
                    if(expected[index].AsRect2()!=actual[index].AsRect2())return false;
            }
            seen.Add(id);
        }
        return seen.Count==sources.Count;
    }

    // Retain the original complete comparison as an independent semantic oracle.
    private static bool Exhaustive(A current,A proposed,D columns)
    {
        var bounds=CaveSurfaceRenderer.ColumnBounds(columns);
        if(bounds.Length==0)return true;
        var existing=new Dictionary<ulong,(Mesh Mesh,Vector3 Origin,Basis Basis)>();
        foreach(var raw in current)
        {
            var node=raw.As<MeshInstance3D>();if(!Touches(node,bounds))continue;
            existing[node.GetInstanceId()]=(node.Mesh,node.GlobalPosition,node.GlobalBasis);
        }
        foreach(var raw in proposed)
        {
            var node=raw.As<MeshInstance3D>();if(!Touches(node,bounds))continue;
            if(!existing.Remove(node.GetInstanceId(),out var previous)||previous.Mesh!=node.Mesh||
                previous.Origin!=node.GlobalPosition||previous.Basis!=node.GlobalBasis)return false;
        }
        return existing.Count==0;
    }
    private static bool Touches(MeshInstance3D node,ReadOnlySpan<Rect2> columns)
    {
        if(columns.IsEmpty||!GodotObject.IsInstanceValid(node)||node.Mesh==null)return false;
        var position=node.GlobalPosition;var offset=new Vector2(position.X,position.Z);
        if(node.HasMeta("terrain_owned_regions"))
        {
            foreach(var value in node.GetMeta("terrain_owned_regions").AsGodotArray())
            {
                var owned=value.AsRect2();owned.Position+=offset;
                foreach(var column in columns)if(owned.Intersects(column))return true;
            }
            return false;
        }
        var box=node.GetAabb();var bounds=new Rect2(offset+new Vector2(box.Position.X,box.Position.Z),new Vector2(box.Size.X,box.Size.Z));
        foreach(var column in columns)if(bounds.Intersects(column))return true;
        return false;
    }
}
