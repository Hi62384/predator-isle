using Godot;
using System;
using System.Collections.Generic;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Blobs;

/// <summary>Conditions the sampled shell before attachment projection. Small,
/// tangential moves and bounded field projection remove lattice corners while
/// retaining its closed topology and the authored tissue volumes.</summary>
internal static class BlobShellConditioning
{
    internal static D Relax(D mesh,BlobVisualField field,Func<bool> cancelled)
    {
        var vertices=mesh["vertices"].AsVector3Array();
        var original=(Vector3[])vertices.Clone();
        var normals=mesh["normals"].AsVector3Array();
        var indices=mesh["indices"].AsInt32Array();
        var neighbors=new HashSet<int>[vertices.Length];
        for(int i=0;i<neighbors.Length;i++)neighbors[i]=new HashSet<int>();
        for(int i=0;i<indices.Length;i+=3)
        {
            int a=indices[i],b=indices[i+1],c=indices[i+2];
            neighbors[a].Add(b);neighbors[a].Add(c);
            neighbors[b].Add(a);neighbors[b].Add(c);
            neighbors[c].Add(a);neighbors[c].Add(b);
        }
        int rejected=0;
        for(int pass=0;pass<2;pass++)
        {
            var proposed=(Vector3[])vertices.Clone();
            for(int i=0;i<vertices.Length;i++)
            {
                if((i&255)==0&&cancelled())return new D{["cancelled"]=true};
                if(neighbors[i].Count<3)continue;
                var p=vertices[i];var normal=field.SurfaceNormal(p);
                if(normal.LengthSquared()<.5f||normal.Dot(normals[i])<.25f)normal=normals[i];
                var average=Vector3.Zero;
                foreach(int next in neighbors[i])average+=vertices[next];
                average/=neighbors[i].Count;
                var tangent=average-p; tangent-=normal*tangent.Dot(normal);
                var q=p+(tangent*.28f).LimitLength(field.Cell*.14f);
                q=field.Project(q,normal,field.Cell*.23f);
                q=original[i]+(q-original[i]).LimitLength(field.Cell*.28f);
                float before=Math.Abs(field.Evaluate(p)),after=Math.Abs(field.Evaluate(q));
                if(q.IsFinite()&&after<=Math.Max(before+field.Cell*.025f,field.Cell*.12f))proposed[i]=q;
            }
            bool Valid(int at)
            {
                int a=indices[at],b=indices[at+1],c=indices[at+2];
                var before=(vertices[b]-vertices[a]).Cross(vertices[c]-vertices[a]);
                var after=(proposed[b]-proposed[a]).Cross(proposed[c]-proposed[a]);
                return after.IsFinite()&&after.LengthSquared()>1e-16f&&
                    after.Dot(before)>before.LengthSquared()*.16f;
            }
            // Reject the affected one-rings together. A shared vertex is never
            // moved for one triangle and left behind by its neighbor.
            bool valid=false;
            for(int attempt=0;attempt<12;attempt++)
            {
                valid=true;
                for(int i=0;i<indices.Length;i+=3)if(!Valid(i))
                {
                    valid=false;
                    for(int j=0;j<3;j++)
                    {
                        int at=indices[i+j];
                        if(proposed[at]!=vertices[at])rejected++;
                        proposed[at]=vertices[at];
                    }
                }
                if(valid)break;
            }
            if(!valid)break;
            vertices=proposed;
        }
        int moved=0;float maximum=0;
        for(int i=0;i<vertices.Length;i++)
        {
            float distance=vertices[i].DistanceTo(original[i]);
            if(distance>1e-6f)moved++;
            maximum=Math.Max(maximum,distance);
        }
        mesh["vertices"]=vertices;
        using var integrity=new BlobMeshIntegrity();integrity.recompute_normals(mesh);
        return new D{["moved_vertices"]=moved,["rejected_moves"]=rejected,
            ["maximum_displacement"]=maximum,["displacement_limit"]=field.Cell*.28f};
    }

    internal static int Shade(D mesh,BlobVisualField field,Func<bool> cancelled)
    {
        var vertices=mesh["vertices"].AsVector3Array();
        var normals=mesh["normals"].AsVector3Array();int changed=0;
        for(int i=0;i<vertices.Length;i++)
        {
            if((i&255)==0&&cancelled())break;
            var normal=field.SurfaceNormal(vertices[i]);
            // Thin folds and repaired slivers retain their geometric normal
            // whenever the implicit derivative is ambiguous or points inward.
            if(normal.LengthSquared()<.5f||normal.Dot(normals[i])<.32f)continue;
            normals[i]=normals[i].Lerp(normal,.86f).Normalized();changed++;
        }
        mesh["normals"]=normals;return changed;
    }
}
