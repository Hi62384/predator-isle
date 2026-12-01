using Godot;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using PredatorIsle.Caves;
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
            return new D{["oracle_comparisons"]=comparisons,["partition_owners"]=parentCount,["repeated_readiness_checks"]=retries,
                ["exhaustive_main_thread_allocated_bytes"]=referenceBytes,["optimized_main_thread_allocated_bytes"]=optimizedBytes,
                ["exhaustive_elapsed_ms"]=referenceMs,["optimized_elapsed_ms"]=optimizedMs,
                ["persistent_readiness_cache"]=false,
                ["scope"]="Exhaustive same-call parent-set parity, duplicate/nil/retired nodes, changed footprints, live mesh/origin/basis invalidation, and repeated native ownership allocation evidence. Timing is diagnostic, not a hardware threshold."};
        }
        finally {foreach(var node in nodes)if(GodotObject.IsInstanceValid(node))node.Free();}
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
