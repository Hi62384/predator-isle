using Godot;
using System;
using System.Collections.Generic;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Blobs;

/// <summary>
/// The extracted body already subtracts architectural passages. Later opaque
/// face/cavity/graft patches must not close those openings. Reserve at least one
/// continuous inner strip in each authored passage, using actual triangles.
/// A candidate is committed atomically across every passage, before it can
/// publish child seats. All rendered index levels retain the same chosen strip.
/// </summary>
internal sealed class BlobPassageClearance
{
    private sealed class Passage
    {
        internal readonly int Id;
        internal readonly Vector3 Center,Axis,Side,Up;
        internal readonly float Width,Height,Length;
        internal float Margin;
        internal int InitialMask,OpenMask;
        internal Passage(D corridor)
        {
            Id=corridor["feature_id"].AsInt32();
            Center=corridor["center"].AsVector3();Axis=corridor["direction"].AsVector3().Normalized();
            Side=Vector3.Up.Cross(Axis).Normalized();Up=Axis.Cross(Side).Normalized();
            Width=corridor["width"].AsSingle();Height=corridor["height"].AsSingle();Length=corridor["length"].AsSingle();
        }
        internal Vector3 Local(Vector3 point)
        {
            var delta=point-Center;
            return new Vector3(delta.Dot(Side),delta.Dot(Up),delta.Dot(Axis));
        }
    }

    private readonly List<Passage> passages=new();
    private static readonly float[] Offsets={-.24f,0,.24f};
    internal int RejectedAttempts{get;private set;}
    internal int AcceptedModules{get;private set;}
    internal int LodFallbacks{get;private set;}

    internal BlobPassageClearance(D dna,D body)
    {
        if(!dna.TryGetValue("canopy_corridors",out var authored))return;
        using var corridors=authored.AsGodotArray();
        if(corridors.Count==0)return;
        var vertices=body["vertices"].AsVector3Array();var indices=body["indices"].AsInt32Array();
        foreach(var raw in corridors)
        {
            using var corridor=raw.AsGodotDictionary();
            var passage=new Passage(corridor);
            // Prefer a nonzero opening through the real shell. Exceptionally
            // narrow extracted apertures retain their actual sightline rather
            // than forcing a change to the body field or masking a body error.
            foreach(float margin in new[]{.06f,.025f,0f})
            {
                passage.Margin=margin;
                passage.InitialMask=7&~Blocked(passage,vertices,indices,7);
                if(passage.InitialMask!=0)break;
            }
            passage.OpenMask=passage.InitialMask;passages.Add(passage);
        }
    }

    internal bool TryAccept(Vector3[] vertices,int[] indices,out int conflict)
    {
        conflict=-1;
        if(passages.Count==0)return true;
        var next=new int[passages.Count];
        for(int i=0;i<passages.Count;i++)
        {
            var passage=passages[i];
            // A body with no clear probe is still a body error; do not pretend
            // that removing its local modules would repair the solid shell.
            int open=passage.OpenMask;
            next[i]=open&~Blocked(passage,vertices,indices,open);
            if(open!=0&&next[i]==0)
            {
                conflict=passage.Id;RejectedAttempts++;return false;
            }
        }
        for(int i=0;i<passages.Count;i++)passages[i].OpenMask=next[i];
        AcceptedModules++;return true;
    }

    private static int Chosen(Passage passage)
        =>(passage.OpenMask&2)!=0?2:(passage.OpenMask&1)!=0?1:passage.OpenMask&4;

    // Even with individually valid meshes, an edge collapse can bridge an
    // opening. Preserve the same strip across every visible LOD combination;
    // retain a finer level only when the proposed coarser level obstructs it.
    internal void PreserveLods(D mesh)
    {
        if(passages.Count==0)return;
        var full=mesh["indices"].AsInt32Array();
        var medium=mesh["lod_medium"].AsInt32Array();var far=mesh["lod_far"].AsInt32Array();
        if(medium.Length==full.Length&&far.Length==full.Length)return;
        var vertices=mesh["vertices"].AsVector3Array();
        bool Obstructs(int[] indices)
        {
            foreach(var passage in passages)
            {
                int chosen=Chosen(passage);
                if(chosen!=0&&Blocked(passage,vertices,indices,chosen)!=0)return true;
            }
            return false;
        }
        if(medium.Length<full.Length&&Obstructs(medium))
        {medium=full;mesh["lod_medium"]=full;LodFallbacks++;}
        if(far.Length<medium.Length&&Obstructs(far))
        {mesh["lod_far"]=medium;LodFallbacks++;}
        else if(far.Length>medium.Length)
        {mesh["lod_far"]=medium;LodFallbacks++;}
    }

    internal D Report()
    {
        int count=passages.Count;var ids=new int[count];var masks=new int[count];var chosen=new int[count];var margins=new float[count];
        int unprotected=0;
        for(int i=0;i<count;i++)
        {
            var p=passages[i];ids[i]=p.Id;masks[i]=p.OpenMask;chosen[i]=Chosen(p);margins[i]=p.Margin;
            if(chosen[i]==0)unprotected++;
        }
        return new D{["corridor_ids"]=ids,["open_masks"]=masks,["chosen_masks"]=chosen,["strip_margins"]=margins,
            ["unprotected"]=unprotected,["accepted_modules"]=AcceptedModules,["rejected_attempts"]=RejectedAttempts,["lod_fallbacks"]=LodFallbacks};
    }

    private static int Blocked(Passage passage,Vector3[] vertices,int[] indices,int mask)
    {
        if(mask==0||indices.Length==0)return 0;
        int blocked=0;
        if(passage.Margin<=0)
        {
            // Exact segment fallback for a genuinely thin body aperture.
            // This also uses the authored world-space length and direction
            // used by the independent gallery regression.
            var delta=passage.Axis*passage.Length*1.80f;
            for(int lane=0;lane<Offsets.Length;lane++)
            {
                int bit=1<<lane;if((mask&bit)==0)continue;
                var start=passage.Center+passage.Side*(passage.Width*Offsets[lane])-delta*.5f;
                for(int i=0;i<indices.Length;i+=3)
                    if(SegmentHits(start,delta,vertices[indices[i]],vertices[indices[i+1]],vertices[indices[i+2]]))
                    {blocked|=bit;break;}
            }
            return blocked;
        }

        var local=new Vector3[vertices.Length];
        for(int i=0;i<vertices.Length;i++)local[i]=passage.Local(vertices[i]);
        var half=new Vector3(passage.Width*passage.Margin,passage.Height*passage.Margin,passage.Length*.90f);
        // Separating-axis triangle/prism test. Broad-phase bounds skip most
        // triangles without building any collision meshes or per-face objects.
        for(int i=0;i<indices.Length&&blocked!=mask;i+=3)
        {
            var a=local[indices[i]];var b=local[indices[i+1]];var c=local[indices[i+2]];
            var lo=a.Min(b).Min(c);var hi=a.Max(b).Max(c);
            if(lo.Y>half.Y||hi.Y<-half.Y||lo.Z>half.Z||hi.Z<-half.Z)continue;
            for(int lane=0;lane<Offsets.Length;lane++)
            {
                int bit=1<<lane;if((mask&bit)==0||(blocked&bit)!=0)continue;
                float x=passage.Width*Offsets[lane];
                if(lo.X>x+half.X||hi.X<x-half.X)continue;
                var shift=Vector3.Right*x;
                if(TriangleHitsBox(a-shift,b-shift,c-shift,half))blocked|=bit;
            }
        }
        return blocked;
    }

    private static bool SegmentHits(Vector3 from,Vector3 delta,Vector3 a,Vector3 b,Vector3 c)
    {
        var e1=b-a;var e2=c-a;var cross=delta.Cross(e2);
        double determinant=e1.Dot(cross);if(Math.Abs(determinant)<1e-10)return false;
        double inverse=1/determinant;var relative=from-a;
        double u=relative.Dot(cross)*inverse;if(u<0||u>1)return false;
        var q=relative.Cross(e1);double v=delta.Dot(q)*inverse;if(v<0||u+v>1)return false;
        double t=e2.Dot(q)*inverse;return t>0&&t<1;
    }

    internal static bool TriangleHitsBox(Vector3 a,Vector3 b,Vector3 c,Vector3 half)
    {
        var lo=a.Min(b).Min(c);var hi=a.Max(b).Max(c);
        if(lo.X>half.X||hi.X<-half.X||lo.Y>half.Y||hi.Y<-half.Y||lo.Z>half.Z||hi.Z<-half.Z)return false;
        var ab=b-a;var bc=c-b;var ca=a-c;
        bool Separates(Vector3 axis)
        {
            if(axis.LengthSquared()<1e-18f)return false;
            float p=axis.Dot(a),q=axis.Dot(b),r=axis.Dot(c);
            float radius=axis.Abs().Dot(half);
            return Math.Min(p,Math.Min(q,r))>radius||Math.Max(p,Math.Max(q,r))<-radius;
        }
        bool EdgeSeparates(Vector3 edge)
            =>Separates(edge.Cross(Vector3.Right))||Separates(edge.Cross(Vector3.Up))||Separates(edge.Cross(Vector3.Back));
        return !Separates(ab.Cross(bc))&&!EdgeSeparates(ab)&&!EdgeSeparates(bc)&&!EdgeSeparates(ca);
    }
}
