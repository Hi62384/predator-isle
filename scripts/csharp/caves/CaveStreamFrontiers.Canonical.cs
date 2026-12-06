using Godot;
using System;
using System.Collections.Generic;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Caves;

public partial class CaveStreamFrontiers
{
    private static D BuildCanonical(PortalCaveField field,Vector3I key,bool collisionOnly)
    {
        var result=new D();
        if(!field.HasChunk(key))return result;
        var origin=(Vector3)key*64;
        using var crossing=new CaveMesher();crossing.PrepareCrossings(field);
        var samples=new Dictionary<Vector3,(float Value,float Ground,int Controller)>();
        (float Value,float Ground,int Controller) Sample(Vector3 point)
        {
            if(samples.TryGetValue(point,out var cached))return cached;
            double height=field.SurfaceHeight(new Vector2(point.X,point.Z));
            float scalar=(float)field.SampleWithSurfaceHeight(point,height,out int controller);
            var value=(scalar,(float)(point.Y-height),controller);
            samples.Add(point,value);return value;
        }
        for(int face=0;face<6;face++)
        {
            var vertices=new List<Vector3>();var inward=-(Vector3)Directions[face];
            CaveMesher.VisitCanonicalPortalFace(field,origin,face,Emit);
            if(vertices.Count==0)continue;
            var arrays=new A();arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex]=vertices.ToArray();
            if(!collisionOnly)
            {
                var normals=new Vector3[vertices.Count];var colors=new Color[vertices.Count];
                Array.Fill(normals,inward);Array.Fill(colors,new Color(.38f,.35f,.3f,1));
                arrays[(int)Mesh.ArrayType.Normal]=normals;arrays[(int)Mesh.ArrayType.Color]=colors;
            }
            result[face]=arrays;

            void Emit(Vector3 a,Vector3 b,Vector3 c)
            {
                var sa=Sample(a);var sb=Sample(b);var sc=Sample(c);
                // Exterior daylight intersected with below-ground space has
                // no area. Float roots can otherwise manufacture tiny caps
                // along an ordinary terrain face, which Jolt rejects as a
                // mesh containing no viable triangles.
                if(sa.Controller is -1 or -4&&sb.Controller is -1 or -4&&sc.Controller is -1 or -4)return;
                if(sa.Value>=0&&sb.Value>=0&&sc.Value>=0)return;
                if(sa.Ground>=0&&sb.Ground>=0&&sc.Ground>=0)return;
                Span<Vector3> points=stackalloc Vector3[3]{a,b,c};
                Span<float> values=stackalloc float[3]{sa.Value,sb.Value,sc.Value};
                Span<Vector3> opening=stackalloc Vector3[6];int count=0;
                // First retain the exact portal outline, including its
                // daylight fillet, using the mesher's canonical edge cuts.
                for(int i=0;i<3;i++)
                {
                    int next=(i+1)%3;
                    if(values[i]<0)opening[count++]=points[i];
                    if((values[i]<0)!=(values[next]<0))
                        opening[count++]=crossing.crossing(points[i],points[next],values[i],values[next]);
                }
                // Then clip that polygon to the authoritative ground plane.
                // Clipping the combined sign at the original corners loses
                // the separate wall/ground intersections near an entrance.
                Span<Vector3> below=stackalloc Vector3[8];int retained=0;
                for(int i=0;i<count;i++)
                {
                    var first=opening[i];var next=opening[(i+1)%count];
                    float from=Sample(first).Ground,to=Sample(next).Ground;
                    if(from<=0)below[retained++]=first;
                    if((from<0)!=(to<0))
                    {
                        float t=from/(from-to);
                        if(t>0&&t<1)below[retained++]=first.Lerp(next,t);
                    }
                }
                for(int i=1;i<retained-1;i++)
                {
                    var p=below[0];var q=below[i];var r=below[i+1];
                    var normal=(r-p).Cross(q-p);
                    if(normal.LengthSquared()==0)continue;
                    // A far solid cave sample may own one corner while the
                    // entire clipped triangle is still only the zero-volume
                    // daylight/ground intersection. Check its actual owner
                    // before creating a native face for that numerical sliver.
                    var center=origin+((p-origin)+(q-origin)+(r-origin))/3;
                    if(Sample(center).Controller is -1 or -4)continue;
                    if(normal.Dot(inward)<0)(q,r)=(r,q);
                    vertices.Add(p-origin);vertices.Add(q-origin);vertices.Add(r-origin);
                }
            }
        }
        return result;
    }
}
