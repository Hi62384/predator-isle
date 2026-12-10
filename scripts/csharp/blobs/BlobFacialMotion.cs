using Godot;
using System;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Blobs;

/// <summary>Four bounded local soft-tissue facial rigs. Shared CPU/GPU
/// deformation moves lips, lids, teeth, and eye surfaces together; it does not
/// tear open the implicit body's closed topology.</summary>
internal sealed class BlobFacialMotion
{
    private const int Maximum=4;
    private readonly Vector4[] centers=new Vector4[Maximum],rights=new Vector4[Maximum],
        ups=new Vector4[Maximum],forwards=new Vector4[Maximum],traits=new Vector4[Maximum],motion=new Vector4[Maximum],eyeSites=new Vector4[Maximum];
    private readonly Vector2[] eyeEnabled=new Vector2[Maximum];
    private readonly float[] apertureHeights=new float[Maximum];
    private int count;
    internal static A Author(A features)
    {
        var result=new A();
        foreach(var value in features)
        {
            var f=value.AsGodotDictionary();
            if(f["feature_type"].AsString()!="embedded_face"||!f.TryGetValue("face_relief",out var relief)||!relief.AsBool())continue;
            var shape=BlobFaceShape.Read(f);var frame=f["inverse_basis"].AsBasis().Transposed();
            var radii=f["radii"].AsVector3();int id=f["id"].AsInt32();
            result.Add(new D{["center"]=f["center"],["right"]=frame.X,["up"]=frame.Y,["forward"]=frame.Z,
                ["radii"]=radii,["traits"]=new Vector4(shape.MouthCurve,shape.MouthSlope,shape.Traits.Y,shape.Proportions.W),["eye_sites"]=new Vector4(shape.EyeSite(-1).X,shape.EyeSite(-1).Y,shape.EyeSite(1).X,shape.EyeSite(1).Y),
                ["eye_enabled"]=new Vector2(shape.HasEye(-1)?1:0,shape.HasEye(1)?1:0),["aperture_height"]=shape.IsMaw?shape.MouthHeight:0,["phase"]=(float)(id*.61803398875-Math.Floor(id*.61803398875))});
            if(result.Count>=Maximum)break;
        }
        return result;
    }
    private static Vector4 Packed(Vector3 v,float w)=>new(v.X,v.Y,v.Z,w);
    private static Vector3 XYZ(Vector4 v)=>new(v.X,v.Y,v.Z);
    internal void Configure(A data)
    {
        count=Math.Min(Maximum,data.Count);Array.Clear(motion,0,motion.Length);
        for(int i=0;i<count;i++)
        {
            var f=data[i].AsGodotDictionary();var radii=f["radii"].AsVector3();
            centers[i]=Packed(f["center"].AsVector3(),f["phase"].AsSingle());
            rights[i]=Packed(f["right"].AsVector3(),Math.Max(.01f,radii.X));
            ups[i]=Packed(f["up"].AsVector3(),Math.Max(.01f,radii.Y));
            forwards[i]=Packed(f["forward"].AsVector3(),Math.Max(.01f,radii.Z));
            traits[i]=f["traits"].AsVector4();eyeSites[i]=f["eye_sites"].AsVector4();eyeEnabled[i]=f["eye_enabled"].AsVector2();apertureHeights[i]=f["aperture_height"].AsSingle();
        }
    }
    private static float S(float a,float b,float x){float t=Math.Clamp((x-a)/(b-a),0,1);return t*t*(3-2*t);}
    internal static Vector2 MotionAt(double seconds,float phase)
    {
        float interval=3.1f+phase*4.2f;
        float t=(float)(seconds/interval+phase);t-=MathF.Floor(t);
        float blink=S(.88f,.94f,t)*(1-S(.96f,1,t));
        float jaw=(.5f+.5f*MathF.Sin((float)seconds*(1.30f+phase*.8f)+phase*MathF.Tau));
        jaw=jaw*jaw*(.72f+.28f*MathF.Sin((float)seconds*.49f+phase*7));
        return new Vector2(jaw,blink);
    }
    internal void Step(double seconds)
    {for(int i=0;i<count;i++){var m=MotionAt(seconds,centers[i].W);motion[i]=new Vector4(m.X,m.Y,eyeEnabled[i].X,eyeEnabled[i].Y);}}
    internal Vector3 Apply(Vector3 rest,float detail)
    {
        if(detail<=0||count==0)return rest;
        var p=rest;
        for(int i=0;i<count;i++)
        {
            var d=rest-XYZ(centers[i]);var right=XYZ(rights[i]);var up=XYZ(ups[i]);var forward=XYZ(forwards[i]);
            float x=d.Dot(right)/rights[i].W,y=d.Dot(up)/ups[i].W,z=d.Dot(forward)/forwards[i].W;
            if(Math.Abs(x)>1.24f||Math.Abs(y)>1.25f||z<=.28f||z>=1.62f)continue;
            var t=traits[i];float depth=S(.28f,.67f,z)*(1-S(1.28f,1.62f,z));
            float fade=depth*(1-S(.90f,1.24f,Math.Abs(x)))*(1-S(.98f,1.25f,Math.Abs(y)));
            float mouth=t.Z+t.X*Math.Clamp(x*x/Math.Max(.01f,t.W*t.W),0,1)+t.Y*x;
            float edge=apertureHeights[i]*MathF.Sqrt(Math.Max(0,1-MathF.Pow(x/Math.Max(.10f,t.W),2)));
            float mx=x/Math.Max(t.W*1.15f,.10f),my=(y-mouth+edge+.14f)/.29f;
            float lower=MathF.Exp(-2*(mx*mx+my*my))*S(.005f,.10f,mouth-y);
            float upper=(y-mouth-edge-.075f)/.18f;
            float lip=MathF.Exp(-2*(mx*mx+upper*upper))*S(.005f,.085f,y-mouth);
            var eyes=eyeSites[i];float dx=(x-eyes.X)/.29f,dy=(y-eyes.Y)/.22f;
            float left=MathF.Exp(-2*(dx*dx+dy*dy))*motion[i].Z;
            dx=(x-eyes.Z)/.29f;dy=(y-eyes.W)/.22f;
            float rightLid=MathF.Exp(-2*(dx*dx+dy*dy))*motion[i].W;
            float lid=Math.Max(left,rightLid);
            // A small smooth deformation keeps the local Jacobian positive;
            // separate lower teeth share exactly the same jaw field.
            float vertical=(-.085f*lower+.032f*lip)*motion[i].X-.19f*((y-eyes.Y)*left+(y-eyes.W)*rightLid)*motion[i].Y;
            float outward=.043f*lower*motion[i].X+.011f*lid*motion[i].Y;
            p+=(up*(vertical*ups[i].W)+forward*(outward*forwards[i].W))*(fade*detail);
        }
        return p;
    }
    internal void AddUniforms(D uniforms,float detail)
    {
        uniforms["face_count"]=detail>0?count:0;uniforms["face_detail"]=detail;
        uniforms["face_centers"]=centers;uniforms["face_rights"]=rights;uniforms["face_ups"]=ups;
        uniforms["face_forwards"]=forwards;uniforms["face_traits"]=traits;uniforms["face_motion"]=motion;uniforms["face_eye_sites"]=eyeSites;uniforms["face_aperture_heights"]=apertureHeights;
    }
}
