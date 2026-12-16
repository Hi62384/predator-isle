using Godot;
using System;
using System.Collections.Generic;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Blobs;

/// <summary>Orthographic local ray index of the actual extracted shell.
/// Modules sample the exact rendered triangles, not a guessed ellipsoid or
/// independently noisy surface. The same sampler supplies collar pigment,
/// normal and tissue interpolation at the seam.</summary>
internal sealed class BlobModuleProjection
{
    internal sealed class Source
    {
        internal readonly Vector3[] Vertices,Normals;
        internal readonly int[] Indices,Owners;
        internal readonly Color[] Colors;
        internal readonly Vector2[] Uv,Uv2;
        internal Source(IEnumerable<Source> parts)
        {
            var vertices=new List<Vector3>();var normals=new List<Vector3>();var indices=new List<int>();var owners=new List<int>();
            var colors=new List<Color>();var uv=new List<Vector2>();var uv2=new List<Vector2>();
            foreach(var part in parts)
            {
                int offset=vertices.Count;vertices.AddRange(part.Vertices);normals.AddRange(part.Normals);
                owners.AddRange(part.Owners);colors.AddRange(part.Colors);uv.AddRange(part.Uv);uv2.AddRange(part.Uv2);
                foreach(int index in part.Indices)indices.Add(index+offset);
            }
            Vertices=vertices.ToArray();Normals=normals.ToArray();Indices=indices.ToArray();Owners=owners.ToArray();
            Colors=colors.ToArray();Uv=uv.ToArray();Uv2=uv2.ToArray();
        }
        internal Source(D mesh)
        {
            Vertices=mesh["vertices"].AsVector3Array();Normals=mesh["normals"].AsVector3Array();
            Indices=mesh["indices"].AsInt32Array();Owners=mesh["feature_ids"].AsInt32Array();
            Colors=mesh["colors"].AsColorArray();Uv=mesh["uvs"].AsVector2Array();Uv2=mesh["uvs2"].AsVector2Array();
        }
    }
    internal readonly record struct Seat(float Z,Vector3 Normal,Color Color,int Tissue,int Owner,int Triangle,Vector2 MaterialUv=default,Vector2 MaterialUv2=default);
    private const int Cells=28;
    private const float Extent=1.60f;
    private readonly Source source;
    private readonly Vector3[] local;
    private readonly List<int>?[] bins=new List<int>?[Cells*Cells];
    internal readonly Vector3 Center,Radii;
    internal readonly Basis Frame;
    internal BlobModuleProjection(Source input,Vector3 center,Vector3 radii,Basis frame)
    {
        source=input;Center=center;Radii=radii;Frame=frame;local=new Vector3[input.Vertices.Length];
        var inverse=frame.Transposed();
        for(int i=0;i<local.Length;i++)local[i]=(inverse*(input.Vertices[i]-center))/radii;
        for(int i=0;i<input.Indices.Length;i+=3)
        {
            var a=local[input.Indices[i]];var b=local[input.Indices[i+1]];var c=local[input.Indices[i+2]];
            var lo=a.Min(b).Min(c);var hi=a.Max(b).Max(c);
            // Rear triangles are needed to bound a genuinely buried module
            // closure. Sample() still applies its original visible-hit range.
            if(lo.X>Extent||hi.X<-Extent||lo.Y>Extent||hi.Y<-Extent)continue;
            for(int y=Cell(lo.Y);y<=Cell(hi.Y);y++)for(int x=Cell(lo.X);x<=Cell(hi.X);x++)
                (bins[y*Cells+x]??=new List<int>()).Add(i);
        }
    }
    private static int Cell(float x)=>Math.Clamp((int)((x+Extent)*(Cells/(2*Extent))),0,Cells-1);
    internal Vector3 World(Vector3 q)=>Center+Frame*(q*Radii);
    internal Vector3 Local(Vector3 p)=>(Frame.Transposed()*(p-Center))/Radii;
    internal bool Interior(Vector2 q,out Seat surface,out float rear)
    {
        rear=float.NegativeInfinity;
        if(!Sample(q,out surface))return false;
        var candidates=bins[Cell(q.Y)*Cells+Cell(q.X)];
        if(candidates is null)return false;
        // In the closed rendered body the next distinct ray intersection
        // below the foremost hit ends that occupied interval. Do not bury a
        // cap past it into a hollow chamber or through the opposite skin.
        foreach(int t in candidates)
        {
            var a=local[source.Indices[t]];var b=local[source.Indices[t+1]];var c=local[source.Indices[t+2]];
            float x=b.X-a.X,y=b.Y-a.Y,u=c.X-a.X,v=c.Y-a.Y,det=x*v-y*u;
            // Godot's clockwise faces have a positive projected determinant
            // on a rear-facing exit. Adjacent front triangles at a shared
            // edge must not be mistaken for an extremely thin second wall.
            if(det<=1e-9f)continue;
            float px=q.X-a.X,py=q.Y-a.Y;
            float wb=(px*v-py*u)/det,wc=(x*py-y*px)/det,wa=1-wb-wc;
            if(wa<-.0001f||wb<-.0001f||wc<-.0001f)continue;
            float z=wa*a.Z+wb*b.Z+wc*c.Z;
            if(z<surface.Z-.00015f&&z>rear)rear=z;
        }
        return float.IsFinite(rear)&&surface.Z-rear>.0003f;
    }
    internal bool Sample(Vector2 q,out Seat result)
    {
        result=default;
        if(Math.Abs(q.X)>Extent||Math.Abs(q.Y)>Extent)return false;
        var candidates=bins[Cell(q.Y)*Cells+Cell(q.X)];
        if(candidates is null)return false;
        float best=float.NegativeInfinity;
        foreach(int t in candidates)
        {
            int ia=source.Indices[t],ib=source.Indices[t+1],ic=source.Indices[t+2];
            var a=local[ia];var b=local[ib];var c=local[ic];
            float x=b.X-a.X,y=b.Y-a.Y,u=c.X-a.X,v=c.Y-a.Y,det=x*v-y*u;
            if(Math.Abs(det)<1e-9f)continue;
            float px=q.X-a.X,py=q.Y-a.Y;
            float wb=(px*v-py*u)/det,wc=(x*py-y*px)/det,wa=1-wb-wc;
            if(wa<-.0001f||wb<-.0001f||wc<-.0001f)continue;
            float z=wa*a.Z+wb*b.Z+wc*c.Z;
            if(z<=best||z<-.95f)continue;
            int dominant=wa>wb&&wa>wc?ia:wb>wc?ib:ic;
            var normal=(source.Normals[ia]*wa+source.Normals[ib]*wb+source.Normals[ic]*wc).Normalized();
            if(!normal.IsFinite()||normal.LengthSquared()<.1f)normal=Frame.Z;
            var color=source.Colors[ia]*wa+source.Colors[ib]*wb+source.Colors[ic]*wc;
            var material=BlobMaterialMix.Triangle(source.Uv[ia],source.Uv2[ia],source.Uv[ib],source.Uv2[ib],source.Uv[ic],source.Uv2[ic],new Vector3(wa,wb,wc));
            best=z;result=new Seat(z,normal,color,(int)source.Uv[dominant].X,source.Owners[dominant],t,material.Primary,material.Secondary);
        }
        return float.IsFinite(best);
    }
}
