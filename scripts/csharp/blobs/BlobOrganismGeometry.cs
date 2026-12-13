using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Blobs;

public partial class BlobOrganismPipeline
{
    private sealed class MeshBuffer
    {
        public readonly List<Vector3> Vertices=new(),Normals=new();
        public readonly List<int> Indices=new(),Owners=new();
        public readonly List<Color> Colors=new();
        public readonly List<Vector2> Uvs=new(),Uvs2=new(),SheetParameters=new(),SheetOffsets=new();
        public readonly List<float> Anchors=new(),Mechanics=new();
        public D Finish()=>new(){["vertices"]=Vertices.ToArray(),["normals"]=Normals.ToArray(),["indices"]=Indices.ToArray(),["colors"]=Colors.ToArray(),["uvs"]=Uvs.ToArray(),["uvs2"]=Uvs2.ToArray(),["anchors"]=Anchors.ToArray(),["mechanics"]=Mechanics.ToArray(),["feature_ids"]=Owners.ToArray()};
        public void Tri(params int[] indices)=>Indices.AddRange(indices);
    }
    private void AppendVertex(MeshBuffer mesh,Vector3 p,Vector3 normal,D f,double t,bool materials)
    {
        string tissue=S(f,"tissue");var color=TissueColor(tissue);var root=f.TryGetValue("root_color",out var rootColor)?rootColor.AsColor():color;double blend=1-Smooth(0,.32,t);mesh.Vertices.Add(p);mesh.Normals.Add(normal);mesh.Colors.Add(materials?root.Lerp(color,(float)(1-blend)):new Color(.36f,.32f,.26f));int tissueId=Array.IndexOf(Tissues,tissue);mesh.Uvs.Add(new Vector2(tissueId,(float)N(dna,"wetness")));mesh.Uvs2.Add(new Vector2(f.TryGetValue("root_tissue",out var rt)?(float)rt.AsDouble():tissueId,(float)blend));mesh.Owners.Add(f["id"].AsInt32());var center=V(f,"center");double freedom=(f.TryGetValue("flexibility",out var flex)?flex.AsDouble():0)*Smooth(0,.8,t);mesh.Anchors.AddRange(new[]{center.X,center.Y,center.Z,(float)freedom});mesh.Mechanics.AddRange(new[]{(float)Stiffness(tissue),S(f,"slide_coupling")=="active"?1f:0,(float)((f["id"].AsInt32()%2)*Math.PI),(float)t});
    }
    private static Vector3 ToothLocalVertex(Vector3 q,float direction)
    {
        float tip=Math.Clamp((q.Y*direction+1)*.5f,0,1);
        q.X*=1-.64f*tip;q.Z=q.Z*(1-.48f*tip)+.22f*tip*tip;return q;
    }
    private D SurfaceOrgan(D f,bool materials)
    {
        var mesh=new MeshBuffer();var center=V(f,"center");var radii=V(f,"radii");var frame=f["surface_basis"].AsBasis();
        bool eye=S(f,"feature_type")=="embedded_eye";int quality=dna["quality"].AsInt32();
        int sides=eye?16+quality*8:10+quality*2,rings=eye?8+quality*4:6+quality;
        void Vertex(Vector3 q)
        {
            if(!eye)q=ToothLocalVertex(q,f["organ_direction"].AsInt32());
            var position=center+frame*(q*radii);
            var normal=(frame*(q/radii)).Normalized();
            AppendVertex(mesh,position,normal,f,1,materials);
            if(materials&&!eye)mesh.Colors[^1]=TissueColor("cartilage").Lerp(new Color(.21f,.18f,.20f),Math.Abs(q.Y)*.52f);
        }
        Vertex(Vector3.Up);
        for(int row=1;row<rings;row++)
        {
            float theta=MathF.PI*row/rings;
            for(int side=0;side<sides;side++)
            {
                float phi=MathF.Tau*side/sides;
                Vertex(new Vector3(MathF.Sin(theta)*MathF.Cos(phi),MathF.Cos(theta),MathF.Sin(theta)*MathF.Sin(phi)));
            }
        }
        int bottom=mesh.Vertices.Count;Vertex(Vector3.Down);
        for(int side=0;side<sides;side++)
        {
            int next=(side+1)%sides;mesh.Tri(0,1+side,1+next);
            for(int row=0;row<rings-2;row++)
            {
                int a=1+row*sides+side,b=1+row*sides+next,c=a+sides,d=b+sides;
                mesh.Tri(a,c,b,b,c,d);
            }
            int last=1+(rings-2)*sides;mesh.Tri(bottom,last+next,last+side);
        }
        // Correct winding against analytic ellipsoid normals and run the same
        // independent closed-manifold validation as every other appendage.
        return mesh.Finish();
    }
    private D Sheet(D f,bool materials)
    {
        var mesh=new MeshBuffer();var ids=f["support_ids"].AsGodotArray();
        var left=features[ids[0].AsInt32()].AsGodotDictionary();var right=features[ids[1].AsInt32()].AsGodotDictionary();
        if(!left.ContainsKey("binding_curve")||!right.ContainsKey("binding_curve"))return mesh.Finish();
        var aCurve=left["binding_curve"].AsVector3Array();var bCurve=right["binding_curve"].AsVector3Array();
        int rows=18,columns=14,stride=columns+1;double tMin=.075,tMax=.88,thickness=Size*.0055,sag=Size*.065;
        double notch=f.TryGetValue("web_notch",out var authored)?authored.AsDouble():.29;
        f["sheet_rows"]=rows;f["sheet_columns"]=columns;f["t_min"]=tMin;f["t_max"]=tMax;f["thickness"]=thickness;f["sag"]=sag;
        var reference=Vector3.Zero;
        for(int row=0;row<=rows;row++)
        {
            double t=tMin+(tMax-tMin)*row/rows;var a=Frames.point(aCurve,t);var b=Frames.point(bCurve,t);
            var normal=(b-a).Cross(Frames.tangent(aCurve,t)+Frames.tangent(bCurve,t)).Normalized();
            if(row==0)reference=normal;
            if(a.DistanceTo(b)>Size*1.85||a.DistanceTo(b)<Size*.06||normal.LengthSquared()<.5||normal.Dot(reference)<.34)
            {f["omitted"]=true;f["omission_reason"]="Incompatible web supports";return mesh.Finish();}
        }
        // The tension lattice is only a support for an authored contour,
        // not the final shape of the holes. Replace each cut rectangle with
        // an annulus around a curved, asymmetrical physical aperture.
        var parameters=new List<Vector2>();var faces=new List<(int A,int B,int C)>();
        for(int row=0;row<=rows;row++)for(int col=0;col<=columns;col++)
            parameters.Add(new Vector2((float)col/columns,(float)row/rows));
        bool fenestrated=B(f,"web_holes");int removed=0;
        var openings=new List<Vector2[]>();
        void AddFace(int a,int b,int c)=>faces.Add((a,b,c));
        for(int row=0;row<rows;row++)for(int col=0;col<columns;col++)
        {
            bool hole=fenestrated&&((row>=6&&row<=8&&col>=3&&col<=4)||(row>=11&&row<=12&&col>=9&&col<=10));
            if(hole){removed++;continue;}
            int a=row*stride+col,b=a+1,c=a+stride,d=c+1;
            AddFace(a,c,b);AddFace(b,c,d);
        }
        if(fenestrated)
        {
            RoundOpening(6,9,3,5,0);
            RoundOpening(11,13,9,11,1);
        }
        void RoundOpening(int loRow,int hiRow,int loCol,int hiCol,int ordinal)
        {
            var perimeter=new List<int>();
            for(int row=loRow;row<hiRow;row++)perimeter.Add(row*stride+loCol);
            for(int col=loCol;col<hiCol;col++)perimeter.Add(hiRow*stride+col);
            for(int row=hiRow;row>loRow;row--)perimeter.Add(row*stride+hiCol);
            for(int col=hiCol;col>loCol;col--)perimeter.Add(loRow*stride+col);
            int count=perimeter.Count;
            var center=new Vector2((loCol+hiCol)*.5f/columns,(loRow+hiRow)*.5f/rows);
            var radius=new Vector2((hiCol-loCol)*.5f/columns,(hiRow-loRow)*.5f/rows);
            float phase=(f["id"].AsInt32()*.618f+ordinal*2.71f);
            var ring=new Vector2[count*2];
            for(int k=0;k<count;k++)
            {
                var a=((parameters[perimeter[k]]-center)/radius).Normalized();
                var b=((parameters[perimeter[(k+1)%count]]-center)/radius).Normalized();
                for(int half=0;half<2;half++)
                {
                    var d=half==0?a:(a+b).Normalized();
                    float angle=MathF.Atan2(d.Y,d.X);
                    float edge=.77f+.085f*MathF.Sin(angle*3+phase)+.04f*MathF.Cos(angle*5-phase);
                    ring[k*2+half]=center+d*radius*edge;
                }
            }
            int first=parameters.Count;parameters.AddRange(ring);openings.Add(ring);
            for(int k=0;k<count;k++)
            {
                int next=(k+1)%count,a=perimeter[k],b=perimeter[next],u=first+k*2,mid=u+1,v=first+next*2;
                AddFace(a,b,mid);AddFace(a,mid,u);AddFace(b,v,mid);
            }
        }
        int offset=parameters.Count;
        for(int layer=0;layer<2;layer++)foreach(var parameter in parameters)
        {
            double u=parameter.X,v=parameter.Y,span=4*u*(1-u);
            double t=tMin+(tMax-tMin)*v-notch*v*span-.035*v*span*Math.Sin(u*3*Math.PI);
            var a=Frames.point(aCurve,t);var b=Frames.point(bCurve,t);
            var normal=(b-a).Cross(Frames.tangent(aCurve,t)+Frames.tangent(bCurve,t)).Normalized();
            float bend=(float)(sag*Math.Sin(v*Math.PI)*(1+.19*Math.Sin(u*8+v*5)));
            float half=(float)(thickness*(layer==0?1:-1));
            mesh.SheetParameters.Add(new Vector2((float)t,(float)u));mesh.SheetOffsets.Add(new Vector2(half,bend));
            var position=a.Lerp(b,(float)u)+normal*(half-bend*(float)span);
            AppendVertex(mesh,position,normal*(layer==0?1:-1),f,t,materials);
            // Wet, thin membrane centers; reinforced irregular rims.
            float tension=(float)(1-Math.Sin(Math.PI*u)*Math.Sin(Math.PI*v));
            mesh.Uvs[^1]=new Vector2(5,.26f+.61f*tension);
        }
        var edges=new Dictionary<long,(int A,int B,int Count)>();
        void Edge(int a,int b){long key=((long)Math.Min(a,b)<<32)|(uint)Math.Max(a,b);if(edges.TryGetValue(key,out var e))edges[key]=(e.A,e.B,e.Count+1);else edges[key]=(a,b,1);}
        foreach(var face in faces)
        {
            int a=face.A,b=face.B,c=face.C;mesh.Tri(a,b,c,a+offset,c+offset,b+offset);Edge(a,b);Edge(b,c);Edge(c,a);
        }
        foreach(var e in edges.Values)if(e.Count==1)mesh.Tri(e.B,e.A,e.A+offset,e.B,e.A+offset,e.B+offset);
        if(fenestrated)
        {
            f["organic_sheet_apertures"]=new A{openings[0],openings[1]};
            f["organic_sheet_rim_samples"]=openings.Sum(r=>r.Length);
        }
        var result=mesh.Finish();result["sheet_params"]=mesh.SheetParameters.ToArray();result["sheet_offsets"]=mesh.SheetOffsets.ToArray();f["web_hole_cells"]=removed;return result;
    }
    private static Basis Frame(Vector3 normal){var side=Vector3.Up.Cross(normal).Normalized();if(side.LengthSquared()<.1)side=Vector3.Right;return new Basis(side,normal.Cross(side).Normalized(),normal);}
    private D Bulb(D f,bool materials)
    {
        var mesh=new MeshBuffer();int rows=12,sides=24;var parent=features[f["parent"].AsInt32()].AsGodotDictionary();var parentPoints=parent["points"].AsGodotArray();var axis=(parentPoints[^1].AsVector3()-parentPoints[^2].AsVector3()).Normalized();var frame=Frame(axis);double baseRadius=parent["radii_profile"].AsGodotArray()[^1].AsDouble(),height=V(f,"bulb_radii").Y*1.8;int variety=f["id"].AsInt32()%3;f["root_tissue"]=Array.IndexOf(Tissues,S(parent,"tissue"));f["root_color"]=TissueColor(S(parent,"tissue"));
        for(int layer=0;layer<2;layer++)for(int row=0;row<=rows;row++){double t=(double)row/rows,swelling=Math.Sin(t*Math.PI*.9)*(variety==0?.65:.8),radius=baseRadius*(1+swelling*1.6);if(layer==1)radius=Math.Max(baseRadius*.45,radius-baseRadius*.3);for(int side=0;side<sides;side++){double angle=(double)side/sides*Math.Tau,ribs=1+.08*t*Math.Sin(angle*5+t*3)+.035*t*Math.Sin(angle*9-t*4);var n=frame.X*(float)Math.Cos(angle)+frame.Y*(float)Math.Sin(angle);var center=V(f,"center")+axis*(float)height*(float)t+frame.X*(float)height*(float)t*(float)t*.15f;AppendVertex(mesh,center+n*(float)radius*(float)ribs,n*(layer==0?1:-1),f,t,materials);}}
        int offset=(rows+1)*sides;for(int row=0;row<rows;row++)for(int side=0;side<sides;side++){int a=row*sides+side,b=row*sides+(side+1)%sides,c=a+sides,d=b+sides;mesh.Tri(a,b,c,b,d,c,a+offset,c+offset,b+offset,b+offset,c+offset,d+offset);}foreach(int row in new[]{0,rows})for(int side=0;side<sides;side++){int a=row*sides+side,b=row*sides+(side+1)%sides;mesh.Tri(a,a+offset,b,b,a+offset,b+offset);}return mesh.Finish();
    }
    private D Tube(D curve,D f,bool materials)
    {
        var mesh=new MeshBuffer();var points=curve["points"].AsVector3Array();var radii=curve["radii"].AsFloat32Array();string kind=S(f,"feature_type");
        if(Is(kind,"vascular_trunk","vascular_branch","capillary","anatomical_fold"))
        {
            var parent=features[f["parent"].AsInt32()].AsGodotDictionary();for(int steps=0;parent.ContainsKey("points")&&parent["parent"].AsInt32()>=0;steps++){if(steps>=features.Count)throw new ArgumentException("Anatomical parent hierarchy is cyclic.");parent=features[parent["parent"].AsInt32()].AsGodotDictionary();}var outward=V(parent,"direction");double epsilon=Size*.006;
            for(int i=0;i<points.Length;i++){var original=points[i];double shift=0;for(int iteration=0;iteration<5;iteration++){var point=original+outward*(float)shift;double distance=_positive_field(point),gradient=(_positive_field(point+outward*(float)epsilon)-_positive_field(point-outward*(float)epsilon))/(epsilon*2);if(Math.Abs(gradient)<.15)break;shift=Math.Clamp(shift-distance/gradient,-Size*.25,Size*.45);}points[i]=original+outward*(float)(shift+(double)radii[i]*.35+.008);}
        }
        int quality=dna["quality"].AsInt32();
        int sides=B(f,"surface_network")?(kind=="network_sac"?10:kind=="network_tissue_knot"||kind=="network_drape"?8:6):Is(kind,"muscular_limb","jointed_limb","vestigial_limb","gripping_digit","gripping_palm")?(quality==0?10:quality==1?14:18):quality==0?8:10;
        // Spend extra radial segments only on substantial close-range anatomy.
        // The 240-triangle network pieces and draft body are unchanged.
        if(quality>0&&!B(f,"surface_network")&&!B(f,"ribbon"))
        {
            float widest=0;foreach(float r in radii)widest=Math.Max(widest,r);
            if(widest>Size*.055)sides=Math.Max(sides,quality==1?18:24);
        }
        var previousAxis=Vector3.Zero;var bound=f.TryGetValue("binding_curve",out var binding)?binding.AsVector3Array():Array.Empty<Vector3>();var axes=bound.Length>0?Frames.normals(bound):Array.Empty<Vector3>();
        for(int i=0;i<points.Length;i++)
        {
            var tangent=(points[Math.Min(i+1,points.Length-1)]-points[Math.Max(i-1,0)]).Normalized();var axis=previousAxis-tangent*previousAxis.Dot(tangent);if(axis.LengthSquared()<.01){axis=tangent.Cross(Vector3.Up);if(axis.LengthSquared()<.01)axis=tangent.Cross(Vector3.Right);}axis=axis.Normalized();previousAxis=axis;double t=(double)i/Math.Max(points.Length-1,1);if(bound.Length>0){var frame=Frames.frame(bound,axes,t);axis=frame.X;tangent=frame.Z;}
            for(int j=0;j<sides;j++){double angle=j*Math.Tau/sides;var normal=axis.Rotated(tangent,(float)angle);double radius=radii[i];if(f.ContainsKey("surface_attachment")&&!B(f,"surface_organ"))radius*=1+.34*(1-Smooth(.02,.23,t));if(Is(kind,"major_vine","vine_branch","root_curtain","facial_drape","sensory_stalk"))radius*=1-.72*Smooth(.78,1,t)*(kind=="sensory_stalk"&&f.TryGetValue("sensory_form",out var form)&&form.AsInt32()==3?0:1);double organic=1+.055*Math.Sin(angle*3+t*8+N(f,"id"))*Math.Sin(t*Math.PI)+.035*Math.Sin(t*23+N(f,"id"))*Math.Sin(t*Math.PI);if(B(f,"surface_network"))organic+=.13*Math.Sin(angle*2+t*6+N(f,"id"))*Math.Sin(t*Math.PI)+.10*Math.Sin(t*14+N(f,"id"))*Math.Sin(t*Math.PI);if(Is(kind,"muscular_limb","jointed_limb","vestigial_limb","gripping_digit","gripping_palm")){double joint=Math.Exp(-Math.Pow((t-.5)*6,2));organic+=joint*.075*Math.Sin(t*56+Math.Sin(angle*3)*.85)+.13*Math.Sin(t*Math.PI)*Math.Cos(angle*2+N(f,"id"));if(kind is "muscular_limb" or "vestigial_limb"){double bulge=Math.Exp(-Math.Pow((t-.22)*5,2))+.62*Math.Exp(-Math.Pow((t-.73)*6,2));organic+=bulge*.31*(.54+.46*Math.Cos(angle*2+N(f,"id")));organic+=.11*Math.Cos(angle*3+t*5)*Math.Sin(t*Math.PI);}}var radial=normal*(float)radius*(float)organic;if(kind is "hanging_tissue" or "network_drape"){int style=f["fringe_style"].AsInt32();float width=style==0?2.0f:style==1?1.45f:2.4f;float thickness=style==1?.70f:.43f;var transverse=tangent.Cross(axis);float wave=(float)(.10*Math.Sin(angle*3+t*9+N(f,"id"))*Math.Sin(Math.PI*t));radial=axis*(float)(Math.Cos(angle)*radius*width*organic)+transverse*(float)(Math.Sin(angle)*radius*thickness+wave*radius); }else if(B(f,"ribbon"))radial=axis*(float)Math.Cos(angle)*radii[i]*2.2f+tangent.Cross(axis)*(float)Math.Sin(angle)*radii[i]*.3f;AppendVertex(mesh,points[i]+radial,normal,f,t,materials);if(i<points.Length-1){int a=i*sides+j,b=i*sides+(j+1)%sides;mesh.Tri(a,b,a+sides,b,b+sides,a+sides);}}
        }
        for(int end=0;end<2;end++){int ring=end==0?0:points.Length-1,center=mesh.Vertices.Count;var tangent=end==0?(points[1]-points[0]).Normalized():(points[^1]-points[^2]).Normalized();AppendVertex(mesh,points[ring],end==0?-tangent:tangent,f,end,materials);for(int j=0;j<sides;j++){int a=ring*sides+j,b=ring*sides+(j+1)%sides;if(end==0)mesh.Tri(center,b,a);else mesh.Tri(center,a,b);}}
        var result=mesh.Finish();result["centerline"]=(Vector3[])points.Clone();result["sides"]=sides;return result;
    }
    private void BlendAppendageCollar(D mesh,D feature,BlobSurfaceAttachments surface,bool materials)
    {
        if(!feature.TryGetValue("surface_attachment",out var value)||B(feature,"surface_organ"))return;
        var seat=value.AsGodotDictionary();var root=seat["point"].AsVector3();
        float radius=V(feature,"radii").X;if(radius<.008f)return;
        var vertices=mesh["vertices"].AsVector3Array();var normals=mesh["normals"].AsVector3Array();
        var colors=mesh["colors"].AsColorArray();var uv=mesh["uvs"].AsVector2Array();var uv2=mesh["uvs2"].AsVector2Array();var mechanics=mesh["mechanics"].AsFloat32Array();
        for(int i=0;i<vertices.Length;i++)
        {
            float t=mechanics[i*4+3];
            if(t>.30f||vertices[i].DistanceSquaredTo(root)>radius*radius*5.6f)continue;
            if(B(feature,"module_root")&&B(feature,"module_seated"))
            {
                float blend=(float)(1-Smooth(.03,.28,t));var n=normals[i].Lerp(seat["normal"].AsVector3(),blend*.88f).Normalized();
                if(n.IsFinite()&&n.LengthSquared()>.1f)normals[i]=n;
                continue;
            }
            using var nearest=surface.nearest(vertices[i]);if(nearest.Count==0)continue;
            float distance=nearest["distance"].AsSingle();float gain=(float)((1-Smooth(.04,.34,t))*(1-Smooth(radius*.045,radius*.45,distance)));
            if(gain<.01f)continue;
            var normal=normals[i].Lerp(nearest["normal"].AsVector3(),gain*.92f).Normalized();
            if(normal.IsFinite()&&normal.LengthSquared()>.1f)normals[i]=normal;
            if(materials){colors[i]=colors[i].Lerp(nearest["color"].AsColor(),gain);uv2[i]=new Vector2(nearest["tissue"].AsInt32(),Math.Max(uv2[i].Y,gain));}
        }
        mesh["normals"]=normals;mesh["colors"]=colors;mesh["uvs2"]=uv2;
    }
    private static void AlignWinding(D mesh)
    {
        var indices=mesh["indices"].AsInt32Array();var vertices=mesh["vertices"].AsVector3Array();var normals=mesh["normals"].AsVector3Array();for(int i=0;i<indices.Length;i+=3){int a=indices[i],b=indices[i+1],c=indices[i+2];var cross=(vertices[b]-vertices[a]).Cross(vertices[c]-vertices[a]);var normal=normals[a]+normals[b]+normals[c];if(cross.Dot(normal)>0){indices[i+1]=c;indices[i+2]=b;}}mesh["indices"]=indices;
    }
}
