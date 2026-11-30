using Godot;
using System;
using System.Linq;
using System.Collections.Generic;
using PredatorIsle.Terrain;

namespace PredatorIsle.Checks;

internal static class TerrainRingGroundChecks
{
    internal static void Run(Action<bool,string> require)
    {
        // An independent integer-area oracle verifies nondegenerate winding,
        // complete cell coverage and one-metre edge segments on every side.
        foreach(bool exact in new[]{false,true})
        {
            var topo=TerrainRingGround.Topology(32,exact);
            long doubledArea=0;
            var edges=new Dictionary<(Vector2I,Vector2I),int>();
            for(int i=0;i<topo.Indices.Length;i+=3)
            {
                var a=topo.Points[topo.Indices[i]];var b=topo.Points[topo.Indices[i+1]];var c=topo.Points[topo.Indices[i+2]];
                int area=(b.X-a.X)*(c.Y-a.Y)-(b.Y-a.Y)*(c.X-a.X);
                require(area>0,"Ground LOD emitted a degenerate or reversed triangle");doubledArea+=area;
                Edge(a,b);Edge(b,c);Edge(c,a);
            }
            require(doubledArea==2*32*32,"Ground LOD lost or overlapped coverage");
            var boundary=edges.Where(e=>e.Value==1).Select(e=>e.Key).ToArray();
            require(boundary.Length==128&&boundary.All(e=>Math.Abs(e.Item1.X-e.Item2.X)+Math.Abs(e.Item1.Y-e.Item2.Y)==1),
                "Ground LOD lost exact one-metre perimeter knots");
            require(edges.Values.All(n=>n is 1 or 2),"Ground LOD created a non-manifold edge");
            if(!exact)require(topo.Points.Length<400&&topo.Indices.Length<2200,"Coarse physics cell is not substantially cheaper");
            void Edge(Vector2I a,Vector2I b)
            {if(a.X>b.X||a.X==b.X&&a.Y>b.Y)(a,b)=(b,a);var key=(a,b);edges[key]=edges.GetValueOrDefault(key)+1;}
        }
        var cache=new TerrainRingGround.Cache();int calls=0;
        float Height(double x,double z){calls++;return (float)(Math.Sin(x*.01)*8+Math.Cos(z*.015)*6);}
        var cell=new Vector2I(-3,2);
        var coarse=cache.Get(cell,32,false,Height,null);int coarseCalls=calls;
        var exactHeights=cache.Get(cell,32,true,Height,null);
        require(calls==1089&&coarseCalls<400,"Collision promotion failed to reuse already sampled canonical points");
        var coarseAgain=cache.Get(cell,32,false,Height,null);
        require(ReferenceEquals(coarse,coarseAgain)&&calls==1089,"Retained collision cell was regenerated");
        var coarseTopo=TerrainRingGround.Topology(32,false);
        for(int i=0;i<coarse.Length;i++){var point=coarseTopo.Points[i];require(coarse[i]==exactHeights[point.Y*33+point.X],"Coarse and exact canonical sample mismatch");}

        var layout=new TerrainRingLayout(32,3,8000);
        TerrainRingLayout.Plan? previous=null;
        for(int i=0;i<140;i++)
        {
            var player=new Vector2(i*19.25f-1700,MathF.Sin(i*.1f)*900);
            var raw=layout.Select(player,previous);
            var plan=TerrainRingGround.Apply(raw,Array.Empty<Rect2>());
            var fine=plan.Residency!.Value.Fine;
            var supported=fine with{Radius=fine.Radius+TerrainRingGround.SafetyHalo};
            foreach(var p in supported.Cells())
            {
                var owner=plan.Owner(p.X*32+16,p.Z*32+16);
                require(owner is not null&&owner.Value.Key.Z<=1,"Physical safety window lacks ground ownership");
                if(owner is {} o&&o.Key.Z==1)
                    require(TerrainRingGround.ExactAt(o,p.X-o.Key.X*5,p.Z-o.Key.Y*5),"Protected collision cell lost one-metre detail");
            }
            int exactCount=plan.Patches.Where(p=>p.Key.Z==1).Sum(p=>System.Numerics.BitOperations.PopCount(p.ExactGroundCells&~p.Hole.CoveredBits));
            require(exactCount<=56,"Distant second-ring cells received unnecessary dense collision");
            previous=raw;
        }
        var mixed=new TerrainRingLayout.Patch(new Vector3I(-2,3,1),160,new TerrainRingLayout.Mask(0,0,2,2))
            {LocalGround=true,ExactGroundCells=1u<<12};
        var ground=TerrainRingGround.Build(mixed,cache,Height,null);
        var vertices=ground[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        var indices=ground[(int)Mesh.ArrayType.Index].AsInt32Array();
        double total=0;
        for(int i=0;i<indices.Length;i+=3)
        {
            var a=vertices[indices[i]];var b=vertices[indices[i+1]];var c=vertices[indices[i+2]];
            total+=((b.X-a.X)*(c.Z-a.Z)-(b.Z-a.Z)*(c.X-a.X))*.5;
            var center=(a+b+c)/3;
            require(mixed.Contains(mixed.OriginX+center.X,mixed.OriginZ+center.Z),"Collision triangle crossed into finer ownership");
        }
        require(total==21*32*32,"Mixed collision carrier did not cover its complete owned area");
        CheckRemaskRetention(require);
    }

    internal static void CheckRemaskRetention(Action<bool,string> require)
    {
        using var resources=new TerrainBenchmarkResources();
        var settings=resources.Retain(GD.Load<Resource>("res://config/world/terrain_settings.tres"));
        using var builder=new TerrainMeshBuilder
        {
            settings=resources.Retain(settings.DuplicateDeep(Resource.DeepDuplicateMode.All)),
            world_seed=73921,water_level=0
        };
        builder._configure_noise();
        var geometry=new TerrainRingMeshGeometry(new TerrainRingTopology()){GenerateShapeRefinement=false};
        var patch=new TerrainRingLayout.Patch(new Vector3I(0,0,1),160,TerrainRingLayout.Mask.None)
            {LocalGround=true,ExactGroundCells=1u<<12};
        var original=geometry.Build(builder,patch,16);
        var faces=original.Collision["ground_faces"].AsVector3Array();
        using var shape=TerrainCollision.CreateRingGroundShape(faces);
        long shapeBytes=faces.LongLength*36+4096;
        original=original with{PreparedGroundShape=shape,PreparedGroundShapeBytes=shapeBytes,
            AdditionalBytes=original.AdditionalBytes+shapeBytes};
        long evaluations=builder._native_height.CanonicalEvaluations;
        var retained=geometry.Build(builder,patch,16,sameTile:original);
        require(ReferenceEquals(retained.AuthoritativeGround,original.AuthoritativeGround)&&
            ReferenceEquals(retained.Collision,original.Collision)&&
            ReferenceEquals(retained.PreparedGroundShape,shape)&&retained.GroundRevision==original.GroundRevision,
            "Unchanged authoritative ground lost its exact collision payload, native shape or revision.");
        require(builder._native_height.CanonicalEvaluations==evaluations,
            "Unchanged authoritative ground was sampled again during a visual remask.");
        require(retained.PreparedGroundShapeBytes==shapeBytes&&retained.AdditionalBytes>=shapeBytes,
            "Retained native collision disappeared from cache memory accounting.");

        var promoted=geometry.Build(builder,patch with{ExactGroundCells=(1u<<12)|(1u<<13)},16,sameTile:retained);
        require(!ReferenceEquals(promoted.AuthoritativeGround,retained.AuthoritativeGround)&&
            promoted.PreparedGroundShape is null&&promoted.PreparedGroundShapeBytes==0&&
            promoted.GroundRevision!=retained.GroundRevision,
            "Collision detail promotion retained a stale native shape or revision.");
        require(promoted.Collision["ground_faces"].AsVector3Array().Length>faces.Length,
            "Collision detail promotion did not preserve the additional exact triangles.");
        var masked=geometry.Build(builder,patch with{Hole=new TerrainRingLayout.Mask(0,0,1,1)},16,sameTile:retained);
        require(masked.PreparedGroundShape is null&&masked.GroundRevision!=retained.GroundRevision,
            "Changed collision ownership reused a shape that fills the finer ring's hole.");
    }

    internal static Godot.Collections.Dictionary CheckAllocationAndParity(Action<bool,string> require)
    {
        var cache=new TerrainRingGround.Cache();
        float Height(double x,double z)=>(float)(Math.Sin(x*.01)*8+Math.Cos(z*.015)*6);
        var patch=new TerrainRingLayout.Patch(new Vector3I(-2,3,1),160,TerrainRingLayout.Mask.None){LocalGround=true};
        // Preserve the previous independently sized List path as a numerical
        // and allocation baseline. The production path preallocates from the
        // complete topology, so an incorrect mask/count cannot hide here.
        Godot.Collections.Array Reference(TerrainRingLayout.Patch input)
        {
            var vertices=new List<Vector3>();var indices=new List<int>();
            for(int z=0;z<5;z++)for(int x=0;x<5;x++)
            {
                if(input.Hole.Covers(x,z))continue;
                bool exact=TerrainRingGround.ExactAt(input,x,z);
                var heights=cache.Get(new Vector2I(input.Key.X*5+x,input.Key.Y*5+z),32,exact,Height,null);
                var topology=TerrainRingGround.Topology(32,exact);int offset=vertices.Count;
                for(int i=0;i<heights.Length;i++)
                {var p=topology.Points[i];vertices.Add(new Vector3(x*32+p.X,heights[i],z*32+p.Y));}
                foreach(int index in topology.Indices)indices.Add(offset+index);
            }
            var arrays=new Godot.Collections.Array();arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex]=vertices.ToArray();arrays[(int)Mesh.ArrayType.Index]=indices.ToArray();return arrays;
        }
        foreach(var hole in new[]{TerrainRingLayout.Mask.None,new TerrainRingLayout.Mask(0,0,2,2),
            new TerrainRingLayout.Mask(1,2,4,5),new TerrainRingLayout.Mask(0,0,5,5)})
        foreach(uint exact in new[]{0u,1u<<12,0x1555555u,TerrainRingResidency.AllCells})
        {
            var selected=patch with{Hole=hole,ExactGroundCells=exact};
            using var expected=Reference(selected);
            using var actual=TerrainRingGround.Build(selected,cache,Height,null);
            require(GD.VarToBytes(expected).AsSpan().SequenceEqual(GD.VarToBytes(actual)),
                "Exact-sized collision allocation changed a vertex, triangle, ordering or ownership mask.");
        }
        patch=patch with{ExactGroundCells=TerrainRingResidency.AllCells};
        using(var warm=Reference(patch)){}using(var warm=TerrainRingGround.Build(patch,cache,Height,null)){}
        long began=GC.GetAllocatedBytesForCurrentThread();
        using(var previous=Reference(patch)){}
        long referenceBytes=GC.GetAllocatedBytesForCurrentThread()-began;
        began=GC.GetAllocatedBytesForCurrentThread();
        using(var current=TerrainRingGround.Build(patch,cache,Height,null)){}
        long actualBytes=GC.GetAllocatedBytesForCurrentThread()-began;
        require(actualBytes<referenceBytes*.5,$"Collision remasking retained List growth/copy allocation ({actualBytes}/{referenceBytes} bytes).");
        bool cancelled=false;
        try{using var ignored=TerrainRingGround.Build(patch,cache,(_,_)=>throw new InvalidOperationException("Cancelled collision sampled ground"),()=>true);}
        catch(OperationCanceledException){cancelled=true;}
        require(cancelled,"Cancelled collision remasking ignored its cancellation token.");
        return new(){["reference_managed_bytes"]=referenceBytes,["preallocated_managed_bytes"]=actualBytes,
            ["triangles"]=51200,["fixture_masks"]=16,["same_ordered_arrays"]=true};
    }
}
