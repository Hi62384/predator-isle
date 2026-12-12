using Godot;
using System;
using System.Collections.Generic;
using A=Godot.Collections.Array;

namespace PredatorIsle.Blobs;

/// <summary>Small reusable, asymmetric fluid geometry and camera-facing
/// particulate haze. No opaque primitive bead meshes.</summary>
internal static class BlobEffectMeshes
{
    internal static ArrayMesh Droplet()
    {
        const int sides=10,rings=9;
        var vertices=new List<Vector3>();var indices=new List<int>();var normals=new List<Vector3>();
        // Narrow upward tail, swollen lower meniscus, irregular longitudinal
        // curvature. A unit drop is scaled and oriented by velocity.
        vertices.Add(new Vector3(0,-.62f,0));normals.Add(Vector3.Down);
        for(int row=1;row<rings;row++)
        {
            float t=(float)row/rings,y=-.62f+t*1.62f;
            float radius=MathF.Sin(MathF.PI*t)*(.49f-.27f*t);
            for(int j=0;j<sides;j++)
            {
                float a=MathF.Tau*j/sides,r=radius*(1+.08f*MathF.Cos(a*3+t*6));
                vertices.Add(new Vector3(MathF.Cos(a)*r+.11f*t*t,y,MathF.Sin(a)*r));
                normals.Add(new Vector3(MathF.Cos(a),t-.42f,MathF.Sin(a)).Normalized());
            }
        }
        int tip=vertices.Count;vertices.Add(new Vector3(.11f,1,0));normals.Add(Vector3.Up);
        for(int j=0;j<sides;j++)
        {
            int k=(j+1)%sides;indices.AddRange(new[]{0,1+j,1+k});
            for(int r=0;r<rings-2;r++){int a=1+r*sides+j,b=1+r*sides+k,c=a+sides,d=b+sides;indices.AddRange(new[]{a,c,b,b,c,d});}
            int last=1+(rings-2)*sides;indices.AddRange(new[]{tip,last+k,last+j});
        }
        // Orient triangles against the authored outward normals (Godot CW).
        for(int i=0;i<indices.Count;i+=3)
        {
            int a=indices[i],b=indices[i+1],c=indices[i+2];
            if((vertices[b]-vertices[a]).Cross(vertices[c]-vertices[a]).Dot(normals[a]+normals[b]+normals[c])>0)(indices[i+1],indices[i+2])=(indices[i+2],indices[i+1]);
        }
        var smooth=new Vector3[vertices.Count];
        for(int i=0;i<indices.Count;i+=3)
        {int a=indices[i],b=indices[i+1],c=indices[i+2];var n=-(vertices[b]-vertices[a]).Cross(vertices[c]-vertices[a]);smooth[a]+=n;smooth[b]+=n;smooth[c]+=n;}
        for(int i=0;i<smooth.Length;i++)smooth[i]=smooth[i].Normalized();
        using var arrays=new A();arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex]=vertices.ToArray();arrays[(int)Mesh.ArrayType.Normal]=smooth;arrays[(int)Mesh.ArrayType.Index]=indices.ToArray();
        // Supply and retain optional containers as well: affected Godot
        // bindings create otherwise unrooted temporaries for null arguments.
        var blendShapes=new Godot.Collections.Array<A>();
        using var blendShapeStorage=(A)blendShapes;
        using var lods=new Godot.Collections.Dictionary();
        var mesh=new ArrayMesh();mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,arrays,blendShapes,lods);
        using var material=new ShaderMaterial{Shader=GD.Load<Shader>("res://shaders/blob_liquid_drop.gdshader")};
        mesh.SurfaceSetMaterial(0,material);return mesh;
    }
    internal static QuadMesh Mist()
    {
        using var material=new ShaderMaterial{Shader=GD.Load<Shader>("res://shaders/blob_biological_mist.gdshader")};
        return new QuadMesh{Size=new Vector2(.36f,.30f),Material=material};
    }
    internal static Basis VelocityBasis(Vector3 axis,float width,float length)
    {
        var y=axis.LengthSquared()>.0001f?axis.Normalized():Vector3.Up;
        var x=y.Cross(Vector3.Forward).Normalized();if(x.LengthSquared()<.1f)x=y.Cross(Vector3.Right).Normalized();
        var z=x.Cross(y).Normalized();
        return new Basis(x*width,y*length,z*width);
    }
}
