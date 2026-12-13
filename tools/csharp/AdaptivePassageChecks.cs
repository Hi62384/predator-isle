using Godot;
using System;
using System.Linq;
using System.Collections.Generic;
using PredatorIsle.Caves;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

internal static class AdaptivePassageChecks
{
    internal static D Run(Action<bool,string> require)
    {
        // Prove that every transition mask covers exactly its original face
        // and exposes only the prescribed split edges.
        Span<Vector3> triangles=stackalloc Vector3[12];
        var a=Vector3.Zero;var b=new Vector3(2,0,0);var c=new Vector3(2,2,0);
        for(int mask=0;mask<8;mask++)
        {
            int n=CaveAdaptiveRefinement.Subdivide(a,b,c,mask,triangles);
            double area=0;
            var edges=new Dictionary<(Vector3,Vector3),int>();
            for(int i=0;i<n;i++)
            {
                var p=triangles[i*3];var q=triangles[i*3+1];var r=triangles[i*3+2];
                area+=(q-p).Cross(r-p).Length()*.5;
                Edge(p,q);Edge(q,r);Edge(r,p);
            }
            require(Math.Abs(area-2)<.00001&&edges.Values.All(v=>v is 1 or 2),
                "Adaptive face transition overlaps or leaves a gap");
            require(edges.Values.Count(v=>v==1)==3+System.Numerics.BitOperations.PopCount((uint)mask),
                "Adaptive face introduced an unexpected boundary");
            void Edge(Vector3 p,Vector3 q)
            {
                if(p.X>q.X||p.X==q.X&&(p.Y>q.Y||p.Y==q.Y&&p.Z>q.Z))(p,q)=(q,p);
                var key=(p,q);edges[key]=edges.GetValueOrDefault(key)+1;
            }
        }
        using var field=new CaveField{height=Callable.From<double,double,double>((x,z)=>120),
            maximum_depth=-1000,minimum_roof=10,GeologicalSeed=CaveGeologicalSurface.FoldSeed(73921)};
        // Deliberately cross a chunk seam at a noninteger height and lateral
        // offset, so no favourable lattice alignment is assumed.
        var start=new Vector3(-45,-21.37f,21.32f);var end=new Vector3(49,-21.37f,27.71f);
        var points=Enumerable.Range(0,20).Select(i=>start.Lerp(end,i/19f)).ToArray();
        var size=new Vector2(1.45f,2.8f);
        for(int i=1;i<points.Length;i++)
            require(field.append_feature(points[i-1],points[i],size,6,CavePassageProfile.Style),
                "Tight passage feature was rejected");
        var left=new Vector3I(-1,-1,0);var right=left+Vector3I.Right;
        using var mesher=new CaveMesher{SmoothSurface=true,capture_boundary_values=true};
        using var neighbour=new CaveMesher{SmoothSurface=true,capture_boundary_values=true};
        var first=mesher.build(field,left,2);var second=neighbour.build(field,right,2);
        require(first.Count>0&&second.Count>0&&mesher.AdaptiveTetrahedra>0&&neighbour.AdaptiveTetrahedra>0,
            "Narrow passage failed to activate local fine extraction");
        require(mesher.AdaptiveFineTetrahedra>0&&neighbour.AdaptiveFineTetrahedra>0,
            "Narrow floor did not activate the second-level conforming extraction");
        using(var reference=new CaveMesher{SmoothSurface=true,capture_boundary_values=true,ReuseAdaptiveLattice=false})
        using(var referenceMesh=reference.build(field,left,2))
        {
            require(first[(int)Mesh.ArrayType.Vertex].AsVector3Array().SequenceEqual(referenceMesh[(int)Mesh.ArrayType.Vertex].AsVector3Array())&&
                first[(int)Mesh.ArrayType.Normal].AsVector3Array().SequenceEqual(referenceMesh[(int)Mesh.ArrayType.Normal].AsVector3Array()),
                "Reused CPU lattice changed adaptive vertices or normals");
            require(mesher.AdaptiveSamples<reference.AdaptiveSamples,"CPU lattice reuse did not eliminate repeated scalar samples");
        }
        var av=first[(int)Mesh.ArrayType.Vertex].AsVector3Array().Where(p=>p.X==64).Select(p=>p+(Vector3)left*64).ToHashSet();
        var bv=second[(int)Mesh.ArrayType.Vertex].AsVector3Array().Where(p=>p.X==0).Select(p=>p+(Vector3)right*64).ToHashSet();
        require(av.Count>0&&av.SetEquals(bv),"Adaptive passage opened a chunk seam");
        using var frontiers=new CaveStreamFrontiers();
        var caps=frontiers.BuildCollision(field,left,mesher.boundary_values);
        require(caps.ContainsKey(1),"Adaptive passage frontier was lost");
        var cap=caps[1].AsGodotArray()[(int)Mesh.ArrayType.Vertex].AsVector3Array().Select(p=>p+(Vector3)left*64).ToHashSet();
        require(av.All(cap.Contains),"Adaptive frontier and actual cave boundary disagree");
        var edge=new D{["from"]="tight-a",["to"]="tight-b",["points"]=points,
            ["half_width"]=size.X,["headroom"]=size.Y,["entrance"]=false};
        // Same collision tests as normal gameplay routes. Neither floor nor
        // shoulder/ceiling assertions are relaxed for the smaller passage.
        var result=CaveTraversalMeshChecks.Run(field,new[]{edge},.2,require);
        result["adaptive_tetrahedra"]=mesher.AdaptiveTetrahedra+neighbour.AdaptiveTetrahedra;
        result["second_level_floor_tetrahedra"]=mesher.AdaptiveFineTetrahedra+neighbour.AdaptiveFineTetrahedra;
        result["additional_field_samples"]=mesher.AdaptiveSamples+neighbour.AdaptiveSamples;
        result["matching_seam_vertices"]=av.Count;
        result["all_transition_masks"]=8;
        // Broad descending routes that intersect sculpted galleries must
        // use the same conforming floor refinement as narrow connectors.
        using var broad=new CaveField{maximum_depth=-1000,minimum_roof=10,
            height=Callable.From<double,double,double>((x,z)=>120),
            GeologicalSeed=CaveGeologicalSurface.FoldSeed(1747082241)};
        var firstPoint=new Vector3(-6641,-179.125f,9790);
        var lastPoint=firstPoint+new Vector3(60,-10,48);
        var route=Enumerable.Range(0,15).Select(i=>firstPoint.Lerp(lastPoint,i/14f)).ToArray();
        var broadSize=new Vector2(3.4f,4.2f);
        for(int i=1;i<route.Length;i++)
            require(broad.append_feature(route[i-1],route[i],broadSize,6,CavePassageProfile.Style),
                "Graded broad passage rejected");
        var middle=route[7];
        require(broad.append_feature(middle+Vector3.Up*8,middle+Vector3.Up*8,
            new Vector2(13,8),4,CavePassageProfile.RockStyle),"Intersecting gallery rejected");
        using var broadMesher=new CaveMesher{SmoothSurface=true};
        var key=new Vector3I(Mathf.FloorToInt(middle.X/64),Mathf.FloorToInt(middle.Y/64),Mathf.FloorToInt(middle.Z/64));
        using var broadMesh=broadMesher.build(broad,key,2);
        require(broadMesh.Count>0&&broadMesher.AdaptiveTetrahedra>0,
            "Broad graded support did not activate local floor refinement");
        using var broadEdge=new D{["from"]="graded-broad-a",["to"]="graded-broad-b",["points"]=route,
            ["half_width"]=broadSize.X,["headroom"]=broadSize.Y,["entrance"]=false};
        result["broad_gallery_collision"]=CaveTraversalMeshChecks.Run(broad,new[]{broadEdge},.2,require,diagnoseFacets:true);
        return result;
    }
}
