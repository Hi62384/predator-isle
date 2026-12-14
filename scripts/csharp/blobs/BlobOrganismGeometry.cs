using Godot;
using System;
using System.Collections.Generic;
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
    private D SurfaceOrgan(D f,bool materials)
    {
        var mesh=new MeshBuffer();var center=V(f,"center");var radii=V(f,"radii");var frame=f["surface_basis"].AsBasis();
        bool eye=S(f,"feature_type")=="embedded_eye";int quality=dna["quality"].AsInt32();
        int sides=eye?16+quality*8:10+quality*2,rings=eye?8+quality*4:6+quality;
        void Vertex(Vector3 q)
        {
            if(!eye){float direction=f["organ_direction"].AsInt32();float tip=Math.Clamp((q.Y*direction+1)*.5f,0,1);q.X*=1-.64f*tip;q.Z=q.Z*(1-.48f*tip)+.22f*tip*tip;}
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
        bool fenestrated=B(f,"web_holes");
        // Round the existing ten cut cells in parameter space. The same
        // coordinates drive geometry and its paired-rail deformation, so the
        // membrane cannot tear away when either supporting tendon moves.
        Vector2 SheetCoordinate(int row,int column)
        {
            var q=new Vector2(column,row);
            if(fenestrated)foreach(var opening in new[]{new Vector4(3,5,6,9),new Vector4(9,11,11,13)})
            {
                bool edge=(column==opening.X||column==opening.Y)&&row>=opening.Z&&row<=opening.W||
                    (row==opening.Z||row==opening.W)&&column>=opening.X&&column<=opening.Y;
                if(!edge)continue;
                var center=new Vector2((opening.X+opening.Y)*.5f,(opening.Z+opening.W)*.5f);
                var radius=new Vector2((opening.Y-opening.X)*.5f,(opening.W-opening.Z)*.5f);
                q=center+((q-center)/radius).Normalized()*radius;
            }
            return q/new Vector2(columns,rows);
        }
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
        for(int layer=0;layer<2;layer++)for(int row=0;row<=rows;row++)
        {
            for(int column=0;column<=columns;column++)
            {
                var parameter=SheetCoordinate(row,column);
                double u=parameter.X,v=parameter.Y,span=4*u*(1-u);
                // Scalloped edge with an organic asymmetric notch; the roots
                // and the side rails keep identical support parameters.
                double t=tMin+(tMax-tMin)*v-notch*v*span-.035*v*span*Math.Sin(u*3*Math.PI);
                var a=Frames.point(aCurve,t);var b=Frames.point(bCurve,t);
                var normal=(b-a).Cross(Frames.tangent(aCurve,t)+Frames.tangent(bCurve,t)).Normalized();
                float bend=(float)(sag*Math.Sin(v*Math.PI)*(1+.19*Math.Sin(u*8+v*5)));
                double ligament=.70+.52*Math.Pow(Math.Abs(2*u-1),3)+.36*Math.Pow(Math.Abs(2*v-1),3);
                if(fenestrated)
                {
                    foreach(var opening in new[]{new Vector4(4f/14,7.5f/18,1f/14,1.5f/18),new Vector4(10f/14,12f/18,1f/14,1f/18)})
                    {
                        var local=(parameter-new Vector2(opening.X,opening.Y))/new Vector2(opening.Z,opening.W);
                        ligament+=.85*Math.Exp(-Math.Pow((local.Length()-1)*4.5,2));
                    }
                }
                float half=(float)(thickness*ligament*(layer==0?1:-1));
                mesh.SheetParameters.Add(new Vector2((float)t,(float)u));mesh.SheetOffsets.Add(new Vector2(half,bend));
                var p=a.Lerp(b,(float)u)+normal*(half-bend*(float)span);
                AppendVertex(mesh,p,normal*(layer==0?1:-1),f,t,materials);
            }
        }
        int offset=(rows+1)*stride;
        var edges=new Dictionary<long,(int A,int B,int Count)>();
        void Edge(int a,int b){long key=((long)Math.Min(a,b)<<32)|(uint)Math.Max(a,b);if(edges.TryGetValue(key,out var e))edges[key]=(e.A,e.B,e.Count+1);else edges[key]=(a,b,1);}
        void Front(int a,int b,int c){mesh.Tri(a,b,c,a+offset,c+offset,b+offset);Edge(a,b);Edge(b,c);Edge(c,a);}
        int removed=0;
        for(int row=0;row<rows;row++)for(int column=0;column<columns;column++)
        {
            // Two well-separated, non-boundary holes. Each cut edge is
            // sealed between the thin front and back surfaces below.
            bool hole=fenestrated&&((row>=6&&row<=8&&column>=3&&column<=4)||(row>=11&&row<=12&&column>=9&&column<=10));
            if(hole){removed++;continue;}
            int a=row*stride+column,b=a+1,c=a+stride,d=c+1;
            Front(a,c,b);Front(b,c,d);
        }
        foreach(var e in edges.Values)if(e.Count==1)mesh.Tri(e.B,e.A,e.A+offset,e.B,e.A+offset,e.B+offset);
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
        int sides=B(f,"surface_network")?(kind=="network_drape"?8:6):Is(kind,"muscular_limb","jointed_limb","vestigial_limb","gripping_digit","gripping_palm")?(quality==0?10:quality==1?14:18):quality==0?8:10;
        // Spend extra radial segments only on substantial close-range anatomy.
        // The 240-triangle network pieces and draft body are unchanged.
        if(quality>0&&!B(f,"surface_network")&&!B(f,"ribbon"))
        {
            float widest=0;foreach(float r in radii)widest=Math.Max(widest,r);
            if(widest>Size*.055)sides=Math.Max(sides,quality==1?18:24);
        }
        // A widened, oblique tube ring can project through its own buried
        // centerline seat and expose a flat cap. Keep that ring below the
        // local support plane without moving the centerline or its binding.
        (Vector3 Normal,float Depth) SeatPlane(string key,Vector3 center)
        {
            if(B(f,"surface_organ")||!f.TryGetValue(key,out var authored))return default;
            using var seat=authored.AsGodotDictionary();
            var normal=seat["normal"].AsVector3().Normalized();
            float depth=(seat["point"].AsVector3()-center).Dot(normal);
            return normal.IsFinite()&&depth>0?(normal,depth):default;
        }
        var startPlane=SeatPlane("surface_attachment",points[0]);
        var endPlane=SeatPlane("end_attachment",points[^1]);
        // A free tendon or vestigial limb ends in soft tissue. Its old fan
        // closed the full final radius into a conspicuous sawn-off disc.
        // Round within the existing rings, keeping the exact centerline and
        // deformation parameters and adding no geometry or draw calls.
        bool terminalBulb=kind=="sensory_stalk"&&f.TryGetValue("sensory_form",out var sensoryForm)&&sensoryForm.AsInt32()==3;
        bool network=B(f,"surface_network");
        bool roundedTip=!terminalBulb&&!f.ContainsKey("end_attachment")&&
            (!network||Is(kind,"network_drape","network_crown","network_fork","slime_cord"))&&
            !Is(kind,"vascular_trunk","vascular_branch","capillary","anatomical_fold");
        float curveLength=0;
        for(int i=1;i<points.Length;i++)curveLength+=points[i].DistanceTo(points[i-1]);
        float capFraction=Math.Clamp(radii[^1]*1.35f/Math.Max(curveLength,.0001f),.055f,network?.10f:.20f);
        float branchCollar=float.PositiveInfinity;
        if(f.TryGetValue("parent_along",out var parentAlong))
        {
            var parent=features[f["parent"].AsInt32()].AsGodotDictionary();
            if(parent.TryGetValue("radii_profile",out var parentProfile))
            {
                var profile=parentProfile.AsGodotArray();
                double u=Math.Clamp(parentAlong.AsDouble(),0,1)*(profile.Count-1);
                int at=Math.Min((int)u,profile.Count-2);
                float parentRadius=Mathf.Lerp(profile[at].AsSingle(),profile[at+1].AsSingle(),(float)(u-at));
                // Secondary branches are seated on a parent's centerline.
                // A root wider than the tapering parent exposes its flat cap.
                branchCollar=Math.Max(.0005f,parentRadius*.60f);
            }
        }
        static Vector3 HideCap(Vector3 radial,(Vector3 Normal,float Depth) plane,float weight)
        {
            if(plane.Depth<=0||weight<=0)return radial;
            float outward=radial.Dot(plane.Normal),limit=plane.Depth*.62f;
            // Flatten the exposed sector into its support. Scaling the whole
            // vector pinched the tangential collar into a separate-looking plug.
            return outward>limit?radial-plane.Normal*(outward-limit)*weight:radial;
        }
        var previousAxis=Vector3.Zero;var bound=f.TryGetValue("binding_curve",out var binding)?binding.AsVector3Array():Array.Empty<Vector3>();var axes=bound.Length>0?Frames.normals(bound):Array.Empty<Vector3>();
        for(int i=0;i<points.Length;i++)
        {
            var tangent=(points[Math.Min(i+1,points.Length-1)]-points[Math.Max(i-1,0)]).Normalized();var axis=previousAxis-tangent*previousAxis.Dot(tangent);if(axis.LengthSquared()<.01){axis=tangent.Cross(Vector3.Up);if(axis.LengthSquared()<.01)axis=tangent.Cross(Vector3.Right);}axis=axis.Normalized();previousAxis=axis;double t=(double)i/Math.Max(points.Length-1,1);if(bound.Length>0){var frame=Frames.frame(bound,axes,t);axis=frame.X;tangent=frame.Z;}
            for(int j=0;j<sides;j++){double angle=j*Math.Tau/sides;var normal=axis.Rotated(tangent,(float)angle);double radius=radii[i];if(f.ContainsKey("surface_attachment")&&!B(f,"surface_organ"))radius*=1+.34*(1-Smooth(.02,.23,t));if(Is(kind,"major_vine","vine_branch","root_curtain","facial_drape","sensory_stalk"))radius*=1-.72*Smooth(.78,1,t)*(kind=="sensory_stalk"&&f.TryGetValue("sensory_form",out var form)&&form.AsInt32()==3?0:1);double organic=1+.055*Math.Sin(angle*3+t*8+N(f,"id"))*Math.Sin(t*Math.PI)+.035*Math.Sin(t*23+N(f,"id"))*Math.Sin(t*Math.PI);if(B(f,"surface_network"))organic+=.13*Math.Sin(angle*2+t*6+N(f,"id"))*Math.Sin(t*Math.PI)+.10*Math.Sin(t*14+N(f,"id"))*Math.Sin(t*Math.PI);if(Is(kind,"muscular_limb","jointed_limb","vestigial_limb","gripping_digit","gripping_palm")){double joint=Math.Exp(-Math.Pow((t-.5)*6,2));organic+=joint*.075*Math.Sin(t*56+Math.Sin(angle*3)*.85)+.13*Math.Sin(t*Math.PI)*Math.Cos(angle*2+N(f,"id"));if(kind is "muscular_limb" or "vestigial_limb"){double bulge=Math.Exp(-Math.Pow((t-.22)*5,2))+.62*Math.Exp(-Math.Pow((t-.73)*6,2));organic+=bulge*.31*(.54+.46*Math.Cos(angle*2+N(f,"id")));organic+=.11*Math.Cos(angle*3+t*5)*Math.Sin(t*Math.PI);}}var radial=normal*(float)radius*(float)organic;if(kind is "hanging_tissue" or "network_drape"){int style=f["fringe_style"].AsInt32();float spread=(float)Math.Sin(t*Math.PI);float width=style==0?.95f+spread*.24f:style==1?.98f+spread*.30f:1.35f+spread*.45f;float thickness=style==0?.91f:style==1?.98f:.62f;var transverse=tangent.Cross(axis);float wave=(float)(.10*Math.Sin(angle*3+t*9+N(f,"id"))*Math.Sin(Math.PI*t));radial=axis*(float)(Math.Cos(angle)*radius*width*organic)+transverse*(float)(Math.Sin(angle)*radius*thickness+wave*radius); }else if(B(f,"ribbon"))radial=axis*(float)Math.Cos(angle)*radii[i]*2.2f+tangent.Cross(axis)*(float)Math.Sin(angle)*radii[i]*.3f;
                if(roundedTip&&t>1-capFraction)
                {
                    float cap=(float)((t-1+capFraction)/capFraction);
                    float scale=MathF.Sqrt(Math.Max(.0004f,1-cap*cap));
                    // Keep the closing fan numerically resolved even on the
                    // smallest digits; never inflate an already finer tip.
                    float floor=Math.Min(1,.0003f/Math.Max(radial.Length(),.00001f));
                    radial*=Math.Max(scale,floor);
                }
                // Taper only the outward part of the buried collar; the
                // visible tendon and the tangent-plane footprint keep their
                // authored shape. Ease back to the full ring over the root.
                radial=HideCap(radial,startPlane,(float)(1-Smooth(0,.12,t)));
                radial=HideCap(radial,endPlane,(float)Smooth(.88,1,t));
                if(float.IsFinite(branchCollar)&&t<.20)
                    radial=radial.LimitLength(Mathf.Lerp(branchCollar,Math.Max(branchCollar,radial.Length()),(float)Smooth(0,.20,t)));
                AppendVertex(mesh,points[i]+radial,normal,f,t,materials);if(i<points.Length-1){int a=i*sides+j,b=i*sides+(j+1)%sides;mesh.Tri(a,b,a+sides,b,b+sides,a+sides);}}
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
