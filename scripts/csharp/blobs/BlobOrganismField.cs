using Godot;
using System;
using System.Linq;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Blobs;

public partial class BlobOrganismPipeline
{
    private static double N(D d,string key)=>d[key].AsDouble();
    private static string S(D d,string key)=>d[key].AsString();
    private static Vector3 V(D d,string key)=>d[key].AsVector3();
    private static bool B(D d,string key)=>d.TryGetValue(key,out var v)&&v.AsBool();
    private static bool Is(string v,params string[] choices)=>Array.IndexOf(choices,v)>=0;
    private static double Smooth(double a,double b,double x){double t=Math.Clamp((x-a)/(b-a),0,1);return t*t*(3-2*t);}
    private BlobVisualField? visualField;
    private double Size=>N(dna,"size");
    private D Controls=>dna["controls"].AsGodotDictionary();
    public int _feature(string kind,int parent,int pass,Vector3 center,Vector3 radii,string tissue)=>_feature(kind,parent,pass,center,radii,tissue,false);
    public int _feature(string kind,int parent,int pass,Vector3 center,Vector3 radii,string tissue,bool subtract)
    {
        int id=features.Count;features.Add(new D{["id"]=id,["parent"]=parent,["pass_created"]=pass,["feature_type"]=kind,["center"]=center,["radii"]=radii,["bounds"]=new Aabb(center-radii,radii*2),["influence"]=new D{["shape"]="ellipsoid",["blend"]=.16*Size},["surface_mapping"]="body_vertex_feature_ids",["material_category"]=tissue,["detail_category"]=tissue,["tissue"]=tissue,["subtract"]=subtract,["direction"]=Vector3.Up,["locomotion_relevance"]=tissue=="belly"?"contact":"passive",["roll_coupling"]="coupled",["slide_coupling"]="deform"});return id;
    }
    public double _distance(Vector3 p,D f)
    {
        if(B(f,"fused_path"))
        {
            double best=double.PositiveInfinity;var points=f["points"].AsGodotArray();var radii=f["radii_profile"].AsGodotArray();for(int i=0;i<points.Count-1;i++){var a=points[i].AsVector3();var b=points[i+1].AsVector3();var line=b-a;double t=Math.Clamp((double)(p-a).Dot(line)/Math.Max(line.LengthSquared(),.000001),0,1);best=Math.Min(best,p.DistanceTo(a+line*(float)t)-(radii[i].AsDouble()+(radii[i+1].AsDouble()-radii[i].AsDouble())*t));}return best;
        }
        var delta=p-V(f,"center");var radius=V(f,"radii");
        if(B(f,"torus")){var normal=V(f,"direction");double axial=delta.Dot(normal),radial=(delta-normal*(float)axial).Length();return new Vector2((float)(radial-radius.X),(float)axial).Length()-radius.Y;}
        if(f.TryGetValue("inverse_basis",out var basis))delta=basis.AsBasis()*delta;double minimum=Math.Min(radius.X,Math.Min(radius.Y,radius.Z)),distance=(delta/radius).Length()*minimum-minimum;
        if(B(f,"face_relief")&&delta.Z>0)
        {
            var q=delta/radius;q.Z-=BlobFaceShape.Read(f).Relief(q);
            distance=q.Length()*minimum-minimum;
        }
        return distance;
    }
    public void _orient(int id,Vector3 normal)
    {
        var side=Vector3.Up.Cross(normal).Normalized();if(side.LengthSquared()<.1)side=Vector3.Right;var f=features[id].AsGodotDictionary();if(f.TryGetValue("face_roll",out var roll))side=side.Rotated(normal,roll.AsSingle());var frame=new Basis(side,normal.Cross(side).Normalized(),normal);var radii=V(f,"radii");f["inverse_basis"]=frame.Transposed();var extent=frame.X.Abs()*radii.X+frame.Y.Abs()*radii.Y+frame.Z.Abs()*radii.Z;f["bounds"]=new Aabb(V(f,"center")-extent,extent*2);
    }
    public Vector3 _surface(Vector3 normal)
    {
        double farthest=0;foreach(var value in features){var f=value.AsGodotDictionary();if(B(f,"subtract")||f.ContainsKey("points")||B(f,"torus"))continue;var frame=f.TryGetValue("inverse_basis",out var basis)?basis.AsBasis():Basis.Identity;var radius=V(f,"radii");var origin=frame*(-V(f,"center"))/radius;var ray=frame*normal/radius;double a=ray.Dot(ray),b=2.0*origin.Dot(ray),c=origin.Dot(origin)-1,discriminant=b*b-4*a*c;if(discriminant<0)continue;farthest=Math.Max(farthest,(-b+Math.Sqrt(discriminant))/(2*a));}return normal*(float)farthest;
    }
    public double _positive_field(Vector3 point)
    {
        double distance=100;foreach(var value in features){var f=value.AsGodotDictionary();if(B(f,"subtract")||(f.ContainsKey("points")&&!B(f,"fused_path")))continue;double d=_distance(point,f),k=Math.Max(.001,Size*.12*N(Controls,"fusion"));var r=V(f,"radii");if(f["pass_created"].AsInt32()>=4)k=Math.Min(k,Math.Min(r.X,Math.Min(r.Y,r.Z))*.6);double h=Math.Max(k-Math.Abs(distance-d),0)/k;distance=Math.Min(distance,d)-h*h*k*.25;}return distance;
    }
    private void FitEnvelope()
    {
        var radii=V(dna,"core_radii");var coefficients=new Vector4[9];for(int slice=0;slice<9;slice++){double x=-radii.X*.98+(radii.X*.98*2)*slice/8.0;var coefficient=Vector4.Zero;for(int ring=0;ring<20;ring++){double angle=Math.Tau*ring/20,low=0,high=2.5;for(int iteration=0;iteration<11;iteration++){double mid=(low+high)*.5;var p=new Vector3((float)x,(float)(Math.Cos(angle)*radii.Y*mid),(float)(Math.Sin(angle)*radii.Z*mid));double distance=double.PositiveInfinity;foreach(var value in features)distance=Math.Min(distance,_distance(p,value.AsGodotDictionary()));if(distance<0)low=mid;else high=mid;}coefficient+=new Vector4((float)low,(float)(2*low*Math.Cos(angle)),(float)(2*low*Math.Sin(angle)),(float)(2*low*Math.Cos(angle*2)))/20;}coefficient.X=Math.Max(coefficient.X,.12f);coefficients[slice]=coefficient;}dna["envelope"]=coefficients;
    }
    private D Extract(int quality)
    {
        var bounds=new Aabb(Vector3.Zero,Vector3.One*.001f);foreach(var value in features){var f=value.AsGodotDictionary();if((!f.ContainsKey("points")||B(f,"fused_path"))&&!B(f,"subtract"))bounds=bounds.Merge(f["bounds"].AsAabb());}bounds=bounds.Grow((float)(Size*.3));double cell=bounds.Size[(int)bounds.Size.MaxAxisIndex()]/new[]{40.0,60,84}[quality];bounds.Position+=new Vector3(.73f,.37f,.91f)*(float)cell*(float)extraction_offset;
        var dims=new Vector3I((int)Math.Ceiling(bounds.Size.X/cell)+1,(int)Math.Ceiling(bounds.Size.Y/cell)+1,(int)Math.Ceiling(bounds.Size.Z/cell)+1);var values=new float[checked(dims.X*dims.Y*dims.Z)];Array.Fill(values,100);
        visualField=new BlobVisualField(features,dna,Tissues,(float)cell,stages.Count>=6);
        static Vector3I Truncate(Vector3 v)=>new((int)v.X,(int)v.Y,(int)v.Z);
        foreach(var primitive in visualField.Ordered)
        {
            if(Cancelled())return new D{["cancelled"]=true};
            var box=primitive.Box;
            var lo=Truncate((box.Position-bounds.Position)/(float)cell).Max(Vector3I.Zero);
            var hi=(Truncate((box.End-bounds.Position)/(float)cell)+Vector3I.One).Min(dims-Vector3I.One);
            for(int z=lo.Z;z<=hi.Z;z++)
            {
                if(Cancelled())return new D{["cancelled"]=true};
                for(int y=lo.Y;y<=hi.Y;y++)for(int x=lo.X;x<=hi.X;x++)
                {
                    var p=bounds.Position+new Vector3(x,y,z)*(float)cell;
                    int index=x+dims.X*(y+dims.Y*z);
                    values[index]=primitive.Combine(values[index],primitive.Distance(p));
                }
            }
        }
        using var extractor=new BlobStableExtractor();var result=extractor.ExtractBlob(values,dims,bounds.Position,cell,controls);result["grid_samples"]=values.Length;return result;
    }
    private void Attribute(D mesh,bool materials)
    {
        var vertices=mesh["vertices"].AsVector3Array();var colors=new Color[vertices.Length];var uvs=new Vector2[vertices.Length];var uvs2=new Vector2[vertices.Length];var anchors=new float[vertices.Length*4];var mechanics=new float[vertices.Length*4];var owners=new int[vertices.Length];
        var primitives=visualField!.All;
        var palette=Tissues.Select(TissueColor).ToArray();
        var stiffness=Tissues.Select(Stiffness).ToArray();
        float wetness=(float)N(dna,"wetness");
        for(int i=0;i<vertices.Length;i++)
        {
            if((i&255)==0&&Cancelled())return;
            var p=vertices[i];float nearest=float.PositiveInfinity,second=float.PositiveInfinity;
            var owner=primitives[0];var other=owner;
            foreach(var primitive in primitives)
            {
                float distance=Math.Abs(primitive.Distance(p))*(primitive.Subtract?.88f:1);
                if(distance<nearest){second=nearest;other=owner;nearest=distance;owner=primitive;}
                else if(distance<second){second=distance;other=primitive;}
            }
            float blend=(float)Math.Clamp(.5-(second-nearest)/Math.Max(Size*.16,.001),0,.5);
            int tissue=Math.Max(0,owner.Tissue),otherTissue=Math.Max(0,other.Tissue);
            var color=palette[tissue].Lerp(palette[otherTissue],blend);
            // Facial material masks are evaluated in the same coordinates as the geometry.
            // The shader decodes categorical vertex IDs before raster interpolation.
            int surfaceTissue=tissue,underTissue=otherTissue;float surfaceBlend=blend;
            if(materials&&owner.Face is BlobFaceShape face)
            {
                var q=owner.Local(p);color=face.Pigment(q,color);
                var masks=face.WetOrganMasks(q);
                float strength=Math.Max(masks.X,masks.Y)*(1-blend);
                if(strength>.08f)
                {
                    surfaceTissue=masks.X>masks.Y?11:12;
                    underTissue=tissue;surfaceBlend=1-strength;
                }
            }
            colors[i]=materials?color:new Color(.36f,.32f,.26f);
            uvs[i]=new Vector2(surfaceTissue,wetness);uvs2[i]=new Vector2(underTissue,surfaceBlend);
            owners[i]=owner.Id;var center=owner.Center;
            anchors[i*4]=center.X;anchors[i*4+1]=center.Y;anchors[i*4+2]=center.Z;mechanics[i*4]=(float)stiffness[tissue];
        }
        mesh["colors"]=colors;mesh["uvs"]=uvs;mesh["uvs2"]=uvs2;mesh["feature_ids"]=owners;mesh["anchors"]=anchors;mesh["mechanics"]=mechanics;
    }
    private Color TissueColor(string tissue)
    {
        // Linear-space pigments, deliberately restricted to bruised violet and charcoal.
        // Tissue contrast is driven by anatomy, not by picking a single skin color.
        var baseColor=new[]{new Color(.100f,.083f,.107f),new Color(.135f,.132f,.146f),
            new Color(.085f,.075f,.108f),new Color(.144f,.096f,.140f),new Color(.093f,.067f,.113f)}
            [Math.Clamp(dna["palette"].AsInt32(),0,4)];
        float shift=(float)N(dna,"pigment_shift");
        baseColor=baseColor.Lerp(shift>0?new Color(.145f,.103f,.157f):new Color(.080f,.086f,.111f),Math.Abs(shift));
        return tissue switch
        {
            "sac"=>baseColor.Lerp(new Color(.223f,.150f,.214f),.66f),
            "sponge"=>baseColor.Lerp(new Color(.083f,.072f,.094f),.65f),
            "root"=>baseColor.Lerp(new Color(.152f,.093f,.143f),.52f),
            "cavity"=>baseColor.Lerp(new Color(.015f,.010f,.021f),.86f),
            "face"=>baseColor.Lerp(new Color(.180f,.149f,.181f),.58f),
            "membrane"=>baseColor.Lerp(new Color(.173f,.100f,.154f),.71f),
            "belly"=>baseColor.Lerp(new Color(.058f,.047f,.069f),.65f),
            "leg"=>baseColor.Lerp(new Color(.142f,.088f,.124f),.55f),
            "cartilage"=>baseColor.Lerp(new Color(.053f,.052f,.070f),.72f),
            "vein"=>baseColor.Lerp(new Color(.040f,.019f,.055f),.82f),
            "eye"=>new Color(.022f,.017f,.032f),
            "mouth"=>new Color(.034f,.013f,.026f),
            _=>baseColor
        };
    }
    private static double Stiffness(string tissue)=>tissue switch{"face"=>.85,"cartilage"=>.9,"sponge"=>.7,"leg"=>.6,"sac"=>.25,"membrane"=>.1,_=>.4};
}
