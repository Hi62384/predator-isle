using Godot;
using System;
using System.Collections.Generic;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Blobs;

/// <summary>Numeric, worker-local field. Decode Godot variants once, not once per sample.
/// The same field drives coarse extraction, local surface projection and vertex ownership.
/// </summary>
internal sealed class BlobVisualField
{
    internal sealed class Primitive
    {
        internal readonly int Id, Tissue, Pass, Style;
        internal readonly string Kind;
        internal readonly Vector3 Center, Radii, InverseRadius, Phase, Direction;
        internal readonly Basis Inverse;
        internal readonly bool Subtract, Torus;
        internal readonly float Minimum, Blend, Frequency, Amplitude, Size;
        internal readonly Aabb Box;
        internal readonly BlobFaceShape? Face;
        private readonly Vector3[] points;
        private readonly float[] radii;

        internal Primitive(D f,D dna,string[] tissues,float cell,bool detail)
        {
            Id=f["id"].AsInt32();Kind=f["feature_type"].AsString();Tissue=Array.IndexOf(tissues,f["tissue"].AsString());
            Center=f["center"].AsVector3();Radii=f["radii"].AsVector3();Direction=f["direction"].AsVector3();
            InverseRadius=new Vector3(1/Radii.X,1/Radii.Y,1/Radii.Z);
            Minimum=Math.Min(Radii.X,Math.Min(Radii.Y,Radii.Z));
            Inverse=f.TryGetValue("inverse_basis",out var b)?b.AsBasis():Basis.Identity;
            Subtract=Flag(f,"subtract");Torus=Flag(f,"torus");
            Pass=Subtract?1:Kind=="cavity_organ"?2:0;
            Size=(float)dna["size"].AsDouble();
            var controls=dna["controls"].AsGodotDictionary();
            Blend=Math.Max(.001f,Size*(Subtract?.018f:Torus?.025f:.12f*(float)controls["fusion"].AsDouble()));
            if(!Subtract&&f["pass_created"].AsInt32()>=4)Blend=Math.Min(Blend,Minimum*.6f);
            Face=Flag(f,"face_relief")?BlobFaceShape.Read(f):null;
            points=Array.Empty<Vector3>();radii=Array.Empty<float>();
            if(Flag(f,"fused_path"))
            {
                var ps=f["points"].AsGodotArray();var rs=f["radii_profile"].AsGodotArray();
                points=new Vector3[ps.Count];radii=new float[rs.Count];
                for(int i=0;i<ps.Count;i++)points[i]=ps[i].AsVector3();
                for(int i=0;i<rs.Count;i++)radii[i]=(float)rs[i].AsDouble();
            }
            // Geometry styles respond to biological tissue, with coherent per-region variation.
            int style=dna["surface_style"].AsInt32();
            Style=Kind switch{"inflated_sac" or "satellite_sac"=>style==2?1:0,
                "porous_mantle"=>2,"cartilage_plate" or "weight_buttress"=>4,
                "growth_nodule"=>style==2?2:1,_=>(Id%5==3?(style+Id%3+1)%6:style)};
            if(!detail||Subtract||Torus||Face.HasValue||points.Length>0||
                !(Kind is "core" or "primary_mass" or "inflated_sac" or "satellite_sac" or "porous_mantle" or "growth_nodule" or "cartilage_plate" or "weight_buttress" or "belly_contact"))Style=-1;
            Phase=dna["surface_phase"].AsVector3()+new Vector3(Id*.41f,Id*.73f,Id*.29f);
            Frequency=Math.Min(15*(float)dna["surface_scale"].AsDouble(),1.12f*Size/cell);
            float intensity=Math.Clamp((float)dna["detail_intensity"].AsDouble(),0,1.6f);
            Amplitude=Style<0?0:Math.Min(Size*.042f,Minimum*.13f)*intensity*(Style==0?.48f:Kind=="belly_contact"?.35f:Style==2?.62f:1);
            Box=f["bounds"].AsAabb().Grow(Blend+cell*2+Amplitude*1.5f);
        }
        internal Vector3 Local(Vector3 p)=>(Inverse*(p-Center))*InverseRadius;
        internal float Distance(Vector3 p)
        {
            if(points.Length>0)
            {
                float best=float.PositiveInfinity;
                for(int i=0;i<points.Length-1;i++)
                {
                    var line=points[i+1]-points[i];float t=Math.Clamp((p-points[i]).Dot(line)/Math.Max(line.LengthSquared(),.000001f),0,1);
                    best=Math.Min(best,p.DistanceTo(points[i]+line*t)-(radii[i]+(radii[i+1]-radii[i])*t));
                }
                return best;
            }
            var delta=Inverse*(p-Center);
            if(Torus)
            {
                var offset=p-Center;float axial=offset.Dot(Direction);float radial=(offset-Direction*axial).Length();return new Vector2(radial-Radii.X,axial).Length()-Radii.Y;
            }
            var q=delta*InverseRadius;
            float d=(q.Length()-1)*Minimum;
            if(Face is BlobFaceShape face&&q.Z>0&&Math.Abs(d)<Minimum*.63f)
            {
                q.Z-=face.Relief(q);d=(q.Length()-1)*Minimum;
            }
            if(Amplitude>0&&Math.Abs(d)<Amplitude*4)
            {
                // Band-limited real surface displacement; no shader-only "geometry".
                var u=delta/Size+Phase;
                // Slow domain warp avoids evenly spaced checkerboard-like bumps.
                u+=new Vector3(MathF.Sin(u.Y*2.4f+u.Z*1.1f),MathF.Sin(u.Z*2.1f-u.X*1.4f),MathF.Sin(u.X*2.6f+u.Y*.9f))*.11f;
                float low=MathF.Sin(u.X*3.8f+MathF.Sin(u.Z*2.6f))*MathF.Cos(u.Y*4.3f-u.Z*1.6f);
                float a=MathF.Sin(u.X*Frequency+MathF.Sin(u.Z*Frequency*.67f)*1.8f);
                float b=MathF.Sin(u.Y*Frequency*.83f+MathF.Sin(u.X*Frequency*.49f)*1.4f);
                float c=MathF.Cos(u.Z*Frequency*.91f+MathF.Sin(u.Y*Frequency*.54f));
                float lump=a*b*c,peak=Math.Max(0,lump);
                float pattern=Style switch
                {
                    0=>low*.46f+lump*.19f, // taut, softly lobulated skin
                    1=>-peak*peak*.95f+low*.32f, // raised nodules
                    2=>peak*peak*.94f+low*.20f, // pitted, porous tissue
                    3=>MathF.Sin(u.Y*Frequency*.72f+2.1f*a+1.3f*c)*.69f+lump*.17f, // rope-like fibers
                    4=>MathF.Sin(u.Y*Frequency*.68f+u.X*Frequency*.25f+1.7f*c)*.65f+low*.26f, // layered folds
                    _=>(Math.Abs(a*.62f+b*.38f)-.38f)*.83f+low*.26f // irregular crumpled skin
                };
                float fade=1-Math.Clamp((Math.Abs(d)/Amplitude-1.5f)/2.5f,0,1);
                d+=Amplitude*pattern*fade;
            }
            return d;
        }
        internal float Combine(float current,float distance)
        {
            float a=Subtract?-current:current,h=Math.Max(Blend-Math.Abs(a-distance),0)/Blend;
            float next=Math.Min(a,distance)-h*h*Blend*.25f;
            return Subtract?-next:next;
        }
        internal float DetailScore(Vector3 p,float length,float cell)
        {
            if(!Box.HasPoint(p))return 0;
            if(Face.HasValue)
            {
                var q=Local(p);
                if(q.Z<.30f||q.Z>1.6f||Math.Abs(q.X)>1.16f||Math.Abs(q.Y)>1.16f)return 0;
                float importance=Face.Value.LandmarkWeight(q);
                float target=Math.Max(Minimum*(.095f-.055f*importance),cell*(.32f-.17f*importance));
                return length>target*1.12f?10+importance*5+length/target:0;
            }
            if(!IsDetailRegion(Kind))return 0;
            // The face still wins the subdivision budget. Other anatomical seams and
            // cavities receive detail only close to their own surface.
            if(Math.Abs(Distance(p))>cell*1.35f)return 0;
            float localTarget=cell*(Kind is "recess" or "lattice_opening" or "limb_socket"?.44f:.63f);
            return length>localTarget*1.2f?Math.Min(8,length/localTarget):0;
        }
        private static bool Flag(D d,string key)=>d.TryGetValue(key,out var v)&&v.AsBool();
    }

    private static bool IsDetailRegion(string kind)=>kind is "porous_mantle" or "recess" or "lattice_opening" or "cavity_organ" or "limb_socket" or "muscle_shoulder" or "vine_socket" or "cartilage_plate" or "anatomical_fold" or "vascular_trunk" or "vascular_branch";

    internal readonly Primitive[] All;
    internal readonly Primitive[] Ordered;
    private readonly Primitive[] regions;
    internal readonly float Cell;
    internal BlobVisualField(A features,D dna,string[] tissues,float cell,bool detail)
    {
        Cell=cell;var all=new List<Primitive>();var ordered=new List<Primitive>();var local=new List<Primitive>();
        foreach(var item in features)
        {
            var f=item.AsGodotDictionary();
            if(f.ContainsKey("points")&&(!f.TryGetValue("fused_path",out var fused)||!fused.AsBool()))continue;
            var p=new Primitive(f,dna,tissues,cell,detail);all.Add(p);
            if(p.Face.HasValue||detail&&IsDetailRegion(p.Kind))local.Add(p);
        }
        for(int pass=0;pass<3;pass++)foreach(var p in all)if(p.Pass==pass)ordered.Add(p);
        All=all.ToArray();Ordered=ordered.ToArray();regions=local.ToArray();
    }
    internal bool HasRegions=>regions.Length>0;
    internal float Evaluate(Vector3 p)
    {
        float d=100;
        foreach(var primitive in Ordered)if(primitive.Box.HasPoint(p))d=primitive.Combine(d,primitive.Distance(p));
        return d;
    }
    internal float DetailScore(Vector3 p,float edgeLength)
    {
        float score=0;foreach(var region in regions)score=Math.Max(score,region.DetailScore(p,edgeLength,Cell));return score;
    }
    internal Vector3 Project(Vector3 p,Vector3 normal,float limit)
    {
        if(normal.LengthSquared()<.2f)return p;
        float epsilon=Math.Max(Cell*.035f,.00025f),shift=0;
        for(int i=0;i<2;i++)
        {
            var at=p+normal*shift;float d=Evaluate(at);
            float derivative=(Evaluate(at+normal*epsilon)-Evaluate(at-normal*epsilon))/(epsilon*2);
            if(!float.IsFinite(d)||!float.IsFinite(derivative)||Math.Abs(derivative)<.13f)break;
            shift=Math.Clamp(shift-d/derivative,-limit,limit);
        }
        return p+normal*shift;
    }
}
