using Godot;
using System;
using System.Collections.Generic;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Blobs;

/// <summary>Rejects posed anatomical curves that stretch edges, collapse faces or reverse their rest hemisphere.</summary>
public partial class BlobCurveGuard : RefCounted
{
    private readonly BlobCurveFrames Frames=new();
    // The QA arrays are immutable for the lifetime of a configured chain.
    // Native Variant extraction used to copy every edge, face, normal and
    // vertex offset on every guard attempt (up to five per physics tick).
    private sealed class Prepared
    {
        internal readonly Vector3[] Offsets,Normals,Vertices,Centers;
        internal readonly int[] Slots,Edges,Indices;
        internal readonly float[] Lengths,Areas;
        internal readonly double[] Parameters;
        internal readonly Basis[] Matrices;
        internal Prepared(D qa)
        {
            var parameters=qa["parameters"].AsFloat32Array();
            Offsets=qa["offsets"].AsVector3Array();Edges=qa["edges"].AsInt32Array();Lengths=qa["lengths"].AsFloat32Array();
            Normals=qa["normals"].AsVector3Array();Areas=qa["areas"].AsFloat32Array();Indices=qa["indices"].AsInt32Array();
            Slots=new int[parameters.Length];var lookup=new Dictionary<float,int>();var unique=new List<double>();
            for(int i=0;i<parameters.Length;i++)
            {
                if(!lookup.TryGetValue(parameters[i],out int slot))
                {slot=unique.Count;unique.Add(parameters[i]);lookup.Add(parameters[i],slot);}
                Slots[i]=slot;
            }
            Parameters=unique.ToArray();Matrices=new Basis[Parameters.Length];Centers=new Vector3[Parameters.Length];
            Vertices=new Vector3[parameters.Length];
        }
    }
    private readonly Dictionary<int,Prepared> prepared=new();
    internal void ClearPrepared()=>prepared.Clear();
    internal int PreparedCount=>prepared.Count;
    public void prepare(D chain,D mesh)
    {
        var vertices=mesh["vertices"].AsVector3Array();var indices=mesh["indices"].AsInt32Array();var binds=mesh["chain_binds"].AsFloat32Array();var anchors=mesh["anchors"].AsFloat32Array();var rest=chain["rest"].AsVector3Array();
        var parameters=new float[vertices.Length];var offsets=new Vector3[vertices.Length];for(int i=0;i<vertices.Length;i++){parameters[i]=binds[i*4+1];offsets[i]=new Vector3(anchors[i*4],anchors[i*4+1],anchors[i*4+2]);}
        var edges=new HashSet<Vector2I>();var edgeIds=new List<int>();var lengths=new List<float>();int faces=indices.Length/3;
        var normals=new Vector3[faces];var areas=new float[faces];var faceParameters=new float[faces];var axes=Frames.normals(rest);
        for(int i=0;i<indices.Length;i+=3)
        {
            int a=indices[i],b=indices[i+1],c=indices[i+2];var n=(vertices[b]-vertices[a]).Cross(vertices[c]-vertices[a]);
            normals[i/3]=Frames.frame(rest,axes,parameters[a]).Transposed()*n;areas[i/3]=n.Length();faceParameters[i/3]=(float)(((double)parameters[a]+parameters[b]+parameters[c])/3);
            foreach(var edge in new[]{new Vector2I(a,b),new Vector2I(b,c),new Vector2I(c,a)})
            {var key=new Vector2I(Math.Min(edge.X,edge.Y),Math.Max(edge.X,edge.Y));if(!edges.Add(key))continue;edgeIds.Add(edge.X);edgeIds.Add(edge.Y);lengths.Add(vertices[edge.X].DistanceTo(vertices[edge.Y]));}
        }
        var qa=new D{["parameters"]=parameters,["offsets"]=offsets,["edges"]=edgeIds.ToArray(),["lengths"]=lengths.ToArray(),["normals"]=normals,["areas"]=areas,["face_parameters"]=faceParameters,["indices"]=indices};
        chain["qa"]=qa;
        if(chain.TryGetValue("feature_id",out var id))prepared[id.AsInt32()]=new Prepared(qa);
    }
    public bool valid(D chain,Vector3[] points,Vector3 seed)
    {
        // Public inspection calls may supply edited QA data. Read it as
        // authored; only the configured runtime takes the immutable path.
        if(!chain.TryGetValue("qa",out var value))return true;
        using var qa=value.AsGodotDictionary();
        return Evaluate(new Prepared(qa),points,seed);
    }
    internal bool ValidPrepared(D chain,Vector3[] points,Vector3 seed)
    {
        if(chain.TryGetValue("feature_id",out var id)&&prepared.TryGetValue(id.AsInt32(),out var data))
            return Evaluate(data,points,seed);
        return valid(chain,points,seed);
    }
    private bool Evaluate(Prepared data,Vector3[] points,Vector3 seed)
    {
        var axes=Frames.normals(points,seed);
        for(int i=0;i<data.Parameters.Length;i++)
        {
            double t=data.Parameters[i];data.Matrices[i]=Frames.frame(points,axes,t);data.Centers[i]=Frames.point(points,t);
        }
        var vertices=data.Vertices;
        for(int i=0;i<vertices.Length;i++)
        {
            int slot=data.Slots[i];var v=data.Centers[slot]+data.Matrices[slot]*data.Offsets[i];
            if(!v.IsFinite())return false;vertices[i]=v;
        }
        for(int i=0;i<data.Lengths.Length;i++)
            if(vertices[data.Edges[i*2]].DistanceTo(vertices[data.Edges[i*2+1]])>2.2*(double)data.Lengths[i])return false;
        for(int i=0;i<data.Areas.Length;i++)
        {
            int a=data.Indices[i*3],b=data.Indices[i*3+1],c=data.Indices[i*3+2];
            var current=(vertices[b]-vertices[a]).Cross(vertices[c]-vertices[a]);float magnitude=current.Length();
            double ratio=magnitude/Math.Max(data.Areas[i],1e-10);
            if(ratio<.18||ratio>3.2)return false;
            var reference=data.Matrices[data.Slots[a]]*data.Normals[i];
            if(current.Dot(reference)<.3*magnitude*reference.Length())return false;
        }
        return true;
    }
}
