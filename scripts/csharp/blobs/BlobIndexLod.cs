using Godot;
using System;
using System.Collections.Generic;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Blobs;

/// <summary>Deterministic index-only decimation. Independent edge collapses
/// obey the manifold link condition, reject flipped/degenerate incident
/// triangles, preserve material and rig boundaries, and publish only validated
/// closed levels. Every retained index uses the original complete attributes.</summary>
internal static class BlobIndexLod
{
    private readonly record struct Candidate(int A,int B,float Cost);
    private static long Key(int a,int b)=>((long)Math.Min(a,b)<<32)|(uint)Math.Max(a,b);
    internal static void Build(D mesh,bool body,Func<bool> cancelled)
    {
        var vertices=mesh["vertices"].AsVector3Array();var normals=mesh["normals"].AsVector3Array();
        var full=mesh["indices"].AsInt32Array();var uv=mesh["uvs"].AsVector2Array();
        var bind=mesh["binds"].AsFloat32Array();var chains=mesh["chain_binds"].AsFloat32Array();
        var medium=body&&mesh.TryGetValue("coarse_indices",out var coarse)?coarse.AsInt32Array():full;
        if(medium.Length==full.Length&&full.Length>=900)medium=Simplify(full,.76f,2);
        var far=medium.Length>=900?Simplify(medium,.56f,5):medium;
        mesh.Remove("coarse_indices");
        mesh["lod_medium"]=medium.Length<full.Length&&BlobLocalRefinement.ValidateClosed(vertices,medium,normals)?medium:full;
        mesh["lod_far"]=far.Length<medium.Length&&BlobLocalRefinement.ValidateClosed(vertices,far,normals)?far:mesh["lod_medium"];
        int[] Simplify(int[] source,float ratio,int passes)
        {
            int target=(int)(source.Length*ratio);var current=source;
            for(int pass=0;pass<passes&&current.Length>target&&!cancelled();pass++)
            {
                var incident=new List<int>?[vertices.Length];
                var edges=new HashSet<long>();var candidates=new List<Candidate>();
                void Edge(int a,int b)
                {
                    if(!edges.Add(Key(a,b)))return;
                    if(Math.Abs(uv[a].X-uv[b].X)>.01f||bind[a*4]!=bind[b*4]||
                        chains[a*4]!=chains[b*4]||chains[a*4+2]!=chains[b*4+2]||
                        Math.Abs(chains[a*4+1]-chains[b*4+1])>.13f||
                        Math.Abs(chains[a*4+3]-chains[b*4+3])>.18f||
                        normals[a].Dot(normals[b])<.64f)return;
                    // Keep the very small facial organs intact; far body levels
                    // still preserve separate facial material islands.
                    float cost=vertices[a].DistanceSquaredTo(vertices[b])*(1+3*(1-normals[a].Dot(normals[b])));
                    if(body&&(uv[a].X==4||uv[a].X>=11))cost*=3;
                    candidates.Add(new Candidate(Math.Min(a,b),Math.Max(a,b),cost));
                }
                for(int i=0;i<current.Length;i+=3)
                {
                    int a=current[i],b=current[i+1],c=current[i+2];
                    (incident[a]??=new List<int>(6)).Add(i);(incident[b]??=new List<int>(6)).Add(i);(incident[c]??=new List<int>(6)).Add(i);
                    Edge(a,b);Edge(b,c);Edge(c,a);
                }
                candidates.Sort((a,b)=>{int c=a.Cost.CompareTo(b.Cost);return c!=0?c:a.A!=b.A?a.A.CompareTo(b.A):a.B.CompareTo(b.B);});
                var reserved=new bool[vertices.Length];var replace=new int[vertices.Length];Array.Fill(replace,-1);
                var na=new HashSet<int>();var nb=new HashSet<int>();
                int accepted=0;
                foreach(var e in candidates)
                {
                    if(cancelled())break;if(reserved[e.A]||reserved[e.B])continue;
                    na.Clear();nb.Clear();Neighbors(e.A,na);Neighbors(e.B,nb);
                    int common=0;bool overlaps=false;
                    foreach(int n in na){if(nb.Contains(n))common++;if(reserved[n])overlaps=true;}
                    foreach(int n in nb)if(reserved[n])overlaps=true;
                    if(overlaps||common!=2)continue;
                    // Try both original endpoints. An incident triangle's
                    // orientation must remain aligned with its original face.
                    int keep=e.A,remove=e.B;
                    if(!Safe(keep,remove)){keep=e.B;remove=e.A;if(!Safe(keep,remove))continue;}
                    replace[remove]=keep;reserved[keep]=reserved[remove]=true;
                    foreach(int n in na)reserved[n]=true;foreach(int n in nb)reserved[n]=true;
                    accepted++;
                    if(current.Length-accepted*6<=target)break;
                }
                if(accepted==0)break;
                int Map(int v)=>replace[v]<0?v:replace[v];
                var output=new List<int>(current.Length-accepted*6);
                for(int i=0;i<current.Length;i+=3)
                {
                    int a=Map(current[i]),b=Map(current[i+1]),c=Map(current[i+2]);
                    if(a==b||b==c||c==a)continue;
                    output.Add(a);output.Add(b);output.Add(c);
                }
                var next=output.ToArray();if(!BlobLocalRefinement.ValidateClosed(vertices,next,normals))break;current=next;
                void Neighbors(int v,HashSet<int> set)
                {foreach(int i in incident[v]!)for(int k=0;k<3;k++)if(current[i+k]!=v)set.Add(current[i+k]);}
                bool Safe(int keep,int remove)
                {
                    foreach(int i in incident[remove]!)
                    {
                        int a=current[i],b=current[i+1],c=current[i+2];if(a==keep||b==keep||c==keep)continue;
                        var before=(vertices[b]-vertices[a]).Cross(vertices[c]-vertices[a]);
                        var after=(vertices[b==remove?keep:b]-vertices[a==remove?keep:a]).Cross(vertices[c==remove?keep:c]-vertices[a==remove?keep:a]);
                        if(after.LengthSquared()<1e-16f||before.Dot(after)<before.LengthSquared()*.18f)return false;
                    }
                    return true;
                }
            }
            return current;
        }
    }
}
