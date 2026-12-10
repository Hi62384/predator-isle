using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Blobs;

/// <summary>Conforming local edge subdivision: both incident triangles always use the
/// same midpoint. Projection is bounded and rejected if any child reverses or collapses.
/// No independent patches, seams or global subdivision.
/// </summary>
internal static class BlobLocalRefinement
{
    private readonly record struct Candidate(long Key,float Score);
    private readonly record struct Parent(int Start,int End,Vector3 Cross,int AB,int BC,int CA);
    private static long Key(int a,int b)=>((long)Math.Min(a,b)<<32)|(uint)Math.Max(a,b);
    private static int First(long key)=>(int)(key>>32);
    private static int Second(long key)=>(int)(uint)key;

    internal static D Refine(D mesh,BlobVisualField field,int quality,Func<bool> cancelled)
    {
        var vertices=mesh["vertices"].AsVector3Array();
        var indices=mesh["indices"].AsInt32Array();
        var normals=mesh["normals"].AsVector3Array();
        int baseTriangles=indices.Length/3;
        // Absolute and proportional limits; facial edges take precedence over minor tissue.
        int budget=Math.Min(quality==2?18000:14000,Math.Max(1800,(int)(baseTriangles*.55f)));
        var originalVertices=vertices;var originalIndices=indices;var originalNormals=normals;
        int projected=0,reverted=0,levels=0,initialBudget=budget;
        if(field.HasRegions)
        for(int level=0;level<3&&budget>=2;level++)
        {
            var candidates=new Dictionary<long,float>();
            var blocked=new HashSet<long>();
            for(int i=0;i<indices.Length;i+=3)
            {
                if((i&8191)==0&&cancelled())break;
                int a=indices[i],b=indices[i+1],c=indices[i+2];
                var cross=(vertices[b]-vertices[a]).Cross(vertices[c]-vertices[a]);
                if(cross.LengthSquared()<2e-15f){blocked.Add(Key(a,b));blocked.Add(Key(b,c));blocked.Add(Key(c,a));continue;}
                Consider(a,b);Consider(b,c);Consider(c,a);
            }
            if(cancelled())break;
            void Consider(int a,int b)
            {
                long key=Key(a,b);if(candidates.ContainsKey(key)||blocked.Contains(key))return;
                float length=vertices[a].DistanceTo(vertices[b]);
                if(length<field.Cell*.15f)return;
                float score=field.DetailScore((vertices[a]+vertices[b])*.5f,length);
                if(score>0)candidates.Add(key,score);
            }
            var selected=candidates.Where(c=>!blocked.Contains(c.Key)).Select(c=>new Candidate(c.Key,c.Value))
                .OrderByDescending(c=>c.Score).ThenBy(c=>c.Key).Take(budget/2).ToArray();
            if(selected.Length==0)break;
            var map=new Dictionary<long,int>(selected.Length);
            var output=new List<Vector3>(vertices.Length+selected.Length);output.AddRange(vertices);
            var linear=new Vector3[selected.Length];
            for(int i=0;i<selected.Length;i++)
            {
                if((i&255)==0&&cancelled())break;
                long key=selected[i].Key;int a=First(key),b=Second(key);var p=(vertices[a]+vertices[b])*.5f;
                linear[i]=p;map.Add(key,output.Count);
                output.Add(field.Project(p,(normals[a]+normals[b]).Normalized(),vertices[a].DistanceTo(vertices[b])*.36f));
            }
            if(cancelled())break;
            int Mid(int a,int b)=>map.TryGetValue(Key(a,b),out int m)?m:-1;
            var triangles=new List<int>(indices.Length+selected.Length*6);
            var parents=new List<Parent>(selected.Length*2);
            void Tri(int a,int b,int c){triangles.Add(a);triangles.Add(b);triangles.Add(c);}
            void One(int a,int b,int c,int ab){Tri(a,ab,c);Tri(ab,b,c);}
            void Two(int a,int b,int c,int ab,int bc){Tri(b,bc,ab);Tri(a,ab,c);Tri(ab,bc,c);}
            for(int i=0;i<indices.Length;i+=3)
            {
                int a=indices[i],b=indices[i+1],c=indices[i+2],ab=Mid(a,b),bc=Mid(b,c),ca=Mid(c,a);
                int mask=(ab>=0?1:0)|(bc>=0?2:0)|(ca>=0?4:0),start=triangles.Count;
                switch(mask)
                {
                    case 0:Tri(a,b,c);continue;
                    case 1:One(a,b,c,ab);break;
                    case 2:One(b,c,a,bc);break;
                    case 4:One(c,a,b,ca);break;
                    case 3:Two(a,b,c,ab,bc);break;
                    case 6:Two(b,c,a,bc,ca);break;
                    case 5:Two(c,a,b,ca,ab);break;
                    default:Tri(a,ab,ca);Tri(ab,b,bc);Tri(ca,bc,c);Tri(ab,bc,ca);break;
                }
                parents.Add(new Parent(start,triangles.Count,(vertices[b]-vertices[a]).Cross(vertices[c]-vertices[a]),ab,bc,ca));
            }
            bool Valid(Parent parent)
            {
                for(int i=parent.Start;i<parent.End;i+=3)
                {
                    var a=output[triangles[i]];var b=output[triangles[i+1]];var c=output[triangles[i+2]];
                    var cross=(b-a).Cross(c-a);
                    if(!cross.IsFinite()||cross.Dot(parent.Cross)<parent.Cross.LengthSquared()*.012f||cross.LengthSquared()<1e-16f)return false;
                }
                return true;
            }
            void Restore(int id){if(id>=vertices.Length)output[id]=linear[id-vertices.Length];}
            for(int pass=0;pass<3;pass++)
            {
                bool changed=false;
                foreach(var parent in parents)if(!Valid(parent)){Restore(parent.AB);Restore(parent.BC);Restore(parent.CA);changed=true;}
                if(!changed)break;
            }
            if(parents.Any(p=>!Valid(p)))
            {
                // Linear conforming splits are always the safe fallback; if roundoff
                // invalidates even these, retain the previous fully valid mesh.
                for(int i=0;i<linear.Length;i++)output[vertices.Length+i]=linear[i];
                if(parents.Any(p=>!Valid(p)))break;
            }
            for(int i=0;i<linear.Length;i++)
            {
                if(output[vertices.Length+i].DistanceSquaredTo(linear[i])>1e-12f)projected++;
                else reverted++;
            }
            vertices=output.ToArray();indices=triangles.ToArray();normals=Normals(vertices,indices);
            budget-=selected.Length*2;levels++;
        }
        bool rejected=false;
        if(!cancelled()&&levels>0&&!ValidateClosed(vertices,indices,normals))
        {
            // Never publish an invalid refined shell or silently repair it into another shape.
            vertices=originalVertices;indices=originalIndices;normals=originalNormals;
            budget=initialBudget;levels=projected=reverted=0;rejected=true;
        }
        mesh["vertices"]=vertices;mesh["indices"]=indices;mesh["normals"]=normals;
        // The original shell's vertex IDs are an unchanged prefix of the
        // refined shell; retain its valid closed index buffer as a safe LOD.
        if(levels>0)mesh["coarse_indices"]=originalIndices;
        return new D{["base_triangles"]=baseTriangles,["added_triangles"]=indices.Length/3-baseTriangles,
            ["projected_vertices"]=projected,["linear_vertices"]=reverted,["levels"]=levels,
            ["budget_remaining"]=budget,["triangle_budget"]=initialBudget,["fallback"]=rejected};
    }
    // Check the exact published mesh, not the pre-subdivision integrity receipt.
    internal static bool ValidateClosed(Vector3[] vertices,int[] indices,Vector3[] normals)
    {
        if(vertices.Length==0||indices.Length==0||indices.Length%3!=0||vertices.Length!=normals.Length)return false;
        for(int i=0;i<vertices.Length;i++)if(!vertices[i].IsFinite()||!normals[i].IsFinite())return false;
        var edges=new Dictionary<long,(int Count,int Balance)>(indices.Length/2);
        void Add(int a,int b)
        {
            long key=Key(a,b);edges.TryGetValue(key,out var edge);
            edges[key]=(edge.Count+1,edge.Balance+(a<b?1:-1));
        }
        for(int i=0;i<indices.Length;i+=3)
        {
            int a=indices[i],b=indices[i+1],c=indices[i+2];
            if((uint)a>=(uint)vertices.Length||(uint)b>=(uint)vertices.Length||(uint)c>=(uint)vertices.Length||a==b||b==c||c==a)return false;
            if((vertices[b]-vertices[a]).Cross(vertices[c]-vertices[a]).LengthSquared()<1e-16f)return false;
            Add(a,b);Add(b,c);Add(c,a);
        }
        foreach(var edge in edges.Values)if(edge.Count!=2||edge.Balance!=0)return false;
        return true;
    }

    private static Vector3[] Normals(Vector3[] vertices,int[] indices)
    {
        var normals=new Vector3[vertices.Length];
        for(int i=0;i<indices.Length;i+=3)
        {
            int a=indices[i],b=indices[i+1],c=indices[i+2];
            var n=-(vertices[b]-vertices[a]).Cross(vertices[c]-vertices[a]);normals[a]+=n;normals[b]+=n;normals[c]+=n;
        }
        for(int i=0;i<normals.Length;i++)normals[i]=normals[i].Normalized();
        return normals;
    }
}
