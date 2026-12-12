using Godot;
using System;
using System.Collections.Generic;
using D=Godot.Collections.Dictionary;
using A=Godot.Collections.Array;

namespace PredatorIsle.Blobs;

/// <summary>Seats anatomical roots on the final extracted surface, using a local triangle grid.</summary>
public partial class BlobSurfaceAttachments : RefCounted
{
    public D mesh {get;set;}=new();
    public double cell {get;set;}=.5;
    private readonly Dictionary<Vector3I,List<int>> _buckets=new();
    private readonly HashSet<int> _visited=new();
    private Vector3[] _vertices=System.Array.Empty<Vector3>(),_normals=System.Array.Empty<Vector3>();
    private int[] _indices=System.Array.Empty<int>(),_owners=System.Array.Empty<int>();
    private Color[] _colors=System.Array.Empty<Color>();
    private Vector2[] _uvs=System.Array.Empty<Vector2>(),_uvs2=System.Array.Empty<Vector2>();
    private readonly OrganicCurveGeometry Curves=new();
    private static Variant Get(D d,string key,Variant fallback)=>d.TryGetValue(key,out var v)?v:fallback;
    public void configure(D body,double size)
    {
        mesh=body;cell=Math.Max(.2,size*.35);_vertices=body["vertices"].AsVector3Array();_indices=body["indices"].AsInt32Array();_normals=body["normals"].AsVector3Array();_colors=body["colors"].AsColorArray();_uvs=body["uvs"].AsVector2Array();_uvs2=body.TryGetValue("uvs2",out var secondary)?secondary.AsVector2Array():new Vector2[_uvs.Length];_owners=body["feature_ids"].AsInt32Array();_buckets.Clear();
        for(int triangle=0;triangle<_indices.Length;triangle+=3)
        {
            var a=_vertices[_indices[triangle]];var b=_vertices[_indices[triangle+1]];var c=_vertices[_indices[triangle+2]];var low=(Vector3I)(a.Min(b).Min(c)/(float)cell).Floor();var high=(Vector3I)(a.Max(b).Max(c)/(float)cell).Floor();
            for(int z=low.Z;z<=high.Z;z++)for(int y=low.Y;y<=high.Y;y++)for(int x=low.X;x<=high.X;x++){var key=new Vector3I(x,y,z);if(!_buckets.TryGetValue(key,out var bucket))_buckets[key]=bucket=new List<int>();bucket.Add(triangle);}
        }
    }
    public D nearest(Vector3 point)=>Nearest(point,float.PositiveInfinity);
    // The collar pass needs a local hit, not the closest triangle on an
    // unrelated body across the scene. A bounded query has the same exact
    // answer when within range and can certify an empty result early.
    internal D NearestWithin(Vector3 point,float maximumDistance)
        =>Nearest(point,Math.Max(0,maximumDistance));
    private D Nearest(Vector3 point,float maximumDistance)
    {
        if(!point.IsFinite()||float.IsNaN(maximumDistance)||_indices.Length<3)return new D();
        float width=(float)cell;var key=(Vector3I)(point/width).Floor();
        _visited.Clear();float best=maximumDistance*maximumDistance;int chosen=-1;var nearest=Vector3.Zero;
        void Consider(int triangle)
        {
            if(!_visited.Add(triangle))return;
            int ia=_indices[triangle],ib=_indices[triangle+1],ic=_indices[triangle+2];
            var a=_vertices[ia];var b=_vertices[ib];var c=_vertices[ic];
            var outside=(a.Min(b).Min(c)-point).Max(point-a.Max(b).Max(c)).Max(Vector3.Zero);
            if(outside.LengthSquared()>best)return;
            var q=_closest_triangle(point,a,b,c);float distance=point.DistanceSquaredTo(q);
            if(distance<best||distance==best&&(chosen<0||triangle<chosen)){best=distance;chosen=triangle;nearest=q;}
        }
        bool certified=false;
        for(int radius=0;radius<=5;radius++)
        {
            for(int z=-radius;z<=radius;z++)for(int y=-radius;y<=radius;y++)for(int x=-radius;x<=radius;x++)
            {
                if(Math.Max(Math.Abs(x),Math.Max(Math.Abs(y),Math.Abs(z)))!=radius)continue;
                if(_buckets.TryGetValue(key+new Vector3I(x,y,z),out var bucket))foreach(int triangle in bucket)Consider(triangle);
            }
            var lower=((Vector3)key-Vector3.One*radius)*width;
            var upper=((Vector3)key+Vector3.One*(radius+1))*width;
            var d=(point-lower).Min(upper-point);
            float minimum=Math.Min(d.X,Math.Min(d.Y,d.Z));
            if(float.IsFinite(best)&&best<minimum*minimum){certified=true;break;}
        }
        // A distant or sparse candidate must not silently choose a wrong seat.
        if(!certified)for(int triangle=0;triangle<_indices.Length;triangle+=3)Consider(triangle);
        if(chosen<0)return new D();
        int ia=_indices[chosen],ib=_indices[chosen+1],ic=_indices[chosen+2];
        var w=barycentric(nearest,_vertices[ia],_vertices[ib],_vertices[ic]);
        var color=_colors[ia]*w.X+_colors[ib]*w.Y+_colors[ic]*w.Z;
        var normal=(_normals[ia]*w.X+_normals[ib]*w.Y+_normals[ic]*w.Z).Normalized();
        int dominant=w.X>=w.Y&&w.X>=w.Z?ia:w.Y>=w.Z?ib:ic;
        var material=BlobMaterialMix.Triangle(_uvs[ia],_uvs2[ia],_uvs[ib],_uvs2[ib],_uvs[ic],_uvs2[ic],w);
        return new D{["point"]=nearest,["normal"]=normal,["distance"]=Math.Sqrt(best),["color"]=color,["tissue"]=(int)_uvs[dominant].X,["owner"]=_owners[dominant],["triangle"]=chosen,["weights"]=w,["material_uv"]=material.Primary,["material_uv2"]=material.Secondary};
    }
    private float FaceOwnerWeight(D seat,int owner)
    {
        int triangle=seat["triangle"].AsInt32();var w=seat["weights"].AsVector3();
        return (_owners[_indices[triangle]]==owner?w.X:0)+(_owners[_indices[triangle+1]]==owner?w.Y:0)+(_owners[_indices[triangle+2]]==owner?w.Z:0);
    }
    public Vector3 barycentric(Vector3 p,Vector3 a,Vector3 b,Vector3 c)
    {
        var v0=b-a;var v1=c-a;var v2=p-a;double denominator=(double)v0.Dot(v0)*v1.Dot(v1)-(double)v0.Dot(v1)*v0.Dot(v1);if(Math.Abs(denominator)<.0000000001)return new Vector3(1,0,0);
        double y=((double)v1.Dot(v1)*v2.Dot(v0)-(double)v0.Dot(v1)*v2.Dot(v1))/denominator,z=((double)v0.Dot(v0)*v2.Dot(v1)-(double)v0.Dot(v1)*v2.Dot(v0))/denominator;return new Vector3((float)(1-y-z),(float)y,(float)z);
    }
    public D finalize(A features,double size)
    {
        int corrected=0;var failures=new Godot.Collections.Array<string>();
        foreach(var item in features)
        {
            var f=item.AsGodotDictionary();if(!f.ContainsKey("points")||Get(f,"sheet",false).AsBool()||Get(f,"fused_path",false).AsBool()||Get(f,"surface_graft",false).AsBool()||Get(f,"module_root",false).AsBool()&&Get(f,"module_seated",false).AsBool())continue;
            var parent=features[Math.Max(f["parent"].AsInt32(),0)].AsGodotDictionary();string type=f["feature_type"].AsString();var points=f["points"].AsGodotArray();
            if(Get(f,"surface_organ",false).AsBool())
            {
                if(Get(f,"module_seated",false).AsBool()||Get(f,"omitted",false).AsBool())continue;
                var expected=points[0].AsVector3();var organSeat=nearest(expected);var radii=f["radii"].AsVector3();var basis=f["surface_basis"].AsBasis();
                // No floating eyes or teeth when another mass covers a face.
                if(organSeat.Count==0||FaceOwnerWeight(organSeat,parent["id"].AsInt32())<.34f||
                    organSeat["distance"].AsDouble()>Math.Max(size*.085,radii.X*.95f)||
                    organSeat["normal"].AsVector3().Dot(basis.Z)<.15f)
                {
                    f["omitted"]=true;f["omission_reason"]="Facial organ is occluded or has no safe visible seat";continue;
                }
                var center=organSeat["point"].AsVector3()-basis.Z*radii.Z*.32f+
                    basis.Y*radii.Y*f["organ_direction"].AsInt32()*.45f;
                f["center"]=center;points[0]=center;points[1]=center+basis.Z*radii.Z;
                f["root_color"]=organSeat["color"];f["root_tissue"]=organSeat["tissue"];
                f["surface_attachment"]=new D{["point"]=organSeat["point"],["normal"]=organSeat["normal"],["triangle"]=organSeat["triangle"],["burial"]=radii.Z*.32f};
                corrected++;continue;
            }
            if(parent.ContainsKey("points")&&(type is "gripping_digit" or "gripping_palm" or "sensory_bulb"))
            {var parentPoints=parent["points"].AsGodotArray();var delta=parentPoints[^1].AsVector3()+Get(f,"terminal_offset",Vector3.Zero).AsVector3()-points[0].AsVector3();for(int i=0;i<points.Count;i++)points[i]=points[i].AsVector3()+delta;f["center"]=points[0];f["terminal_parent"]=parent["id"];continue;}
            if(parent.ContainsKey("points")&&(type is "vine_branch" or "attachment_fiber"))
            {
                var curve=Curves.sample(new D{["points"]=_arrays(parent["points"].AsGodotArray()),["radii"]=parent["radii_profile"]},7)["points"].AsVector3Array();var nearest=curve[0];double best=double.PositiveInfinity,along=0;
                for(int i=0;i<curve.Length;i++){double distance=curve[i].DistanceSquaredTo(points[0].AsVector3());if(distance<best){best=distance;nearest=curve[i];along=(double)i/(curve.Length-1);}}
                var delta=nearest-points[0].AsVector3();for(int i=0;i<points.Count;i++)points[i]=points[i].AsVector3()+delta*(float)(1-(double)i/points.Count);f["center"]=points[0];f["parent_along"]=along;continue;
            }
            if(type is "vascular_trunk" or "vascular_branch" or "capillary" or "anatomical_fold" or "eyelid" or "face_transition")continue;
            var seat=nearest(points[0].AsVector3());if(seat.Count==0){failures.Add("No supporting surface for feature "+f["id"].AsInt64());continue;}
            double burial=f["radii"].AsVector3().X*.84;var root=seat["point"].AsVector3()-seat["normal"].AsVector3()*(float)burial;var displacement=root-points[0].AsVector3();
            if(displacement.Length()>size*1.3){failures.Add("Feature "+f["id"].AsInt64()+" is outside its parent surface");continue;}
            for(int i=0;i<points.Count;i++){double t=(double)i/Math.Max(points.Count-1,1);points[i]=points[i].AsVector3()+displacement*(float)(1-t)*(float)(1-t);}
            if(Get(f,"body_seated_rib",false).AsBool())
            {
                var endSeat=nearest(points[^1].AsVector3());
                if(endSeat.Count==0){failures.Add("No ending surface for rib "+f["id"].AsInt64());continue;}
                var profile=f["radii_profile"].AsGodotArray();double endBurial=profile[^1].AsDouble()*.84;
                var end=endSeat["point"].AsVector3()-endSeat["normal"].AsVector3()*(float)endBurial;
                var endDisplacement=end-points[^1].AsVector3();
                if(endDisplacement.Length()>size*1.3){failures.Add("Rib "+f["id"].AsInt64()+" ends outside its parent surface");continue;}
                // Preserve the first seat while easing the other end onto the
                // extracted shell, before either the tube or its web is built.
                for(int i=0;i<points.Count;i++){float t=(float)i/Math.Max(points.Count-1,1);points[i]=points[i].AsVector3()+endDisplacement*t*t;}
                f["end_attachment"]=new D{["point"]=endSeat["point"],["normal"]=endSeat["normal"],["triangle"]=endSeat["triangle"],["burial"]=endBurial};
            }
            f["center"]=points[0];f["surface_attachment"]=new D{["point"]=seat["point"],["normal"]=seat["normal"],["triangle"]=seat["triangle"],["burial"]=burial};f["root_color"]=seat["color"];f["root_tissue"]=seat["tissue"];corrected++;
        }
        return new D{["corrected_roots"]=corrected,["failures"]=failures};
    }
    public A _arrays(A points){var result=new A();foreach(var item in points){var p=item.AsVector3();result.Add(new A{p.X,p.Y,p.Z});}return result;}
    public Vector3 _closest_triangle(Vector3 p,Vector3 a,Vector3 b,Vector3 c)
    {
        var ab=b-a;var ac=c-a;var ap=p-a;double d1=ab.Dot(ap),d2=ac.Dot(ap);if(d1<=0&&d2<=0)return a;var bp=p-b;double d3=ab.Dot(bp),d4=ac.Dot(bp);if(d3>=0&&d4<=d3)return b;
        double vc=d1*d4-d3*d2;if(vc<=0&&d1>=0&&d3<=0)return a+ab*(float)(d1/(d1-d3));var cp=p-c;double d5=ab.Dot(cp),d6=ac.Dot(cp);if(d6>=0&&d5<=d6)return c;
        double vb=d5*d2-d1*d6;if(vb<=0&&d2>=0&&d6<=0)return a+ac*(float)(d2/(d2-d6));double va=d3*d6-d5*d4;if(va<=0&&d4-d3>=0&&d5-d6>=0)return b+(c-b)*(float)((d4-d3)/((d4-d3)+(d5-d6)));
        double denominator=1/(va+vb+vc);return a+ab*(float)vb*(float)denominator+ac*(float)vc*(float)denominator;
    }
}
