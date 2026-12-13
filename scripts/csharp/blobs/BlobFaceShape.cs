using Godot;
using System;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Blobs;

/// <summary>Continuous, seed-authored facial relief in the host's local coordinates.
/// No detached eye spheres, overlapping lips or globally dense meshes are required.
/// </summary>
internal readonly record struct BlobFaceShape(Vector4 Proportions, Vector4 Traits, int Style,Vector2 Distortion=default,int MissingEye=0)
{
    internal static BlobFaceShape Read(D face)=>new(face["face_proportions"].AsVector4(),face["face_traits"].AsVector4(),face["face_style"].AsInt32(),face.TryGetValue("face_distortion",out var skew)?skew.AsVector2():Vector2.Zero,face.TryGetValue("missing_eye",out var missing)?missing.AsInt32():0);
    private static float G(float x,float y,float w,float h)
    {
        x/=w;y/=h;return MathF.Exp(-2*(x*x+y*y));
    }
    private static float Smooth(float a,float b,float x){float t=Math.Clamp((x-a)/(b-a),0,1);return t*t*(3-2*t);}
    internal bool IsMaw=>Style>=4;
    internal float EyeHeight=>Style==1?.145f:Style==2?.105f:Style==3?.083f:Style>=4?.092f:.115f;
    internal float MouthHeight=>Style==4?.315f:Style==5?.405f:.078f;
    internal float MouthCurve=>IsMaw?0:Style==1?.14f:Style==2?-.10f:.055f;
    internal float MouthSlope=>Distortion.Y*.28f;
    private float MouthLine(float x)=>Traits.Y+MouthCurve*Math.Clamp(x*x/(Proportions.W*Proportions.W),0,1)+x*MouthSlope;
    internal float ApertureContour(float angle)=>1+.13f*MathF.Sin(angle*3+Distortion.X*5)+.065f*MathF.Sin(angle*5+Distortion.Y*4);
    private float ApertureRadius(float x,float y)
    {
        float u=x/Math.Max(Proportions.W,.1f),v=(y-MouthLine(x))/MouthHeight;
        return MathF.Sqrt(u*u+v*v)/ApertureContour(MathF.Atan2(v,u));
    }
    private float MouthField(float x,float y)=>IsMaw?1-Smooth(.64f,1.04f,ApertureRadius(x,y)):G(x,y-MouthLine(x),Proportions.W,.073f);
    private float EyeSpacing(float side)=>Proportions.X*(1+Distortion.X*side);
    private float EyeSlope=>Style==2?.14f:Style==1?-.075f:Style==3?-.20f:.035f;
    private float EyeY(float side,float x)=>Traits.X+EyeSlope*(side*x-EyeSpacing(side))+Distortion.Y*side*.19f;
    internal bool HasEye(float side)=>MissingEye==0||Math.Sign(side)!=MissingEye;
    // Evaluate both eyes everywhere; selecting by sign(x) produces a
    // discontinuity at the centerline of strongly distorted/missing-eye faces.
    private float EyeField(float x,float y,float w,float h,float yOffset=0)
    {
        float left=HasEye(-1)?G(x+EyeSpacing(-1),y-EyeY(-1,x)-yOffset,w,h):0;
        float right=HasEye(1)?G(x-EyeSpacing(1),y-EyeY(1,x)-yOffset,w,h):0;
        return Math.Max(left,right);
    }

    internal float LandmarkWeight(Vector3 q)
    {
        float x=q.X,y=q.Y;
        float eyes=EyeField(x,y,Proportions.Y*1.7f,.24f);
        float mouth=IsMaw?1-Smooth(1.12f,1.42f,ApertureRadius(x,y)):G(x,y-MouthLine(x),Proportions.W*1.15f,.13f);
        float nose=G(x,y-Traits.X+Proportions.Z*.60f,.24f,Proportions.Z*.95f);
        return Math.Max(eyes,Math.Max(mouth,nose));
    }

    // The global field only supplies a broad seating pocket. Fine facial
    // anatomy is meshed locally; no eye/mouth-scale SDF sampling.
    internal static float Foundation(Vector3 q)
    {
        float r=MathF.Sqrt(q.X*q.X+q.Y*q.Y);
        return -.48f*(1-Smooth(.61f,.99f,r))*Smooth(.04f,.34f,q.Z);
    }

    internal float Relief(Vector3 q)
    {
        if(q.Z<=0||Math.Abs(q.X)>=1||Math.Abs(q.Y)>=1)return 0;
        float x=q.X,y=q.Y,ax=Math.Abs(x);
        float w=Proportions.Y,h=EyeHeight;
        float eye=-.29f*EyeField(x,y,w*1.45f,h*1.65f)
            +.22f*EyeField(x,y,w*.83f,h*.72f)
            +.17f*EyeField(x,y,w*1.38f,h*.65f,h*1.45f)
            +.105f*EyeField(x,y,w*1.13f,h*.38f,-h*.83f);
        float cheek=(Style==3?.24f:.16f)*G(ax-.57f,y+.04f,.29f,.31f)
            +Traits.W*.11f*G(ax-.49f,y+.41f,.35f,.37f);
        float noseWidth=Style==1?.29f:Style==2?.12f:Style==3?.23f:.18f;
        float tip=Traits.X-Proportions.Z*.85f;
        float nose=(Style==1?.15f:.27f)*G(x,y-(tip+Proportions.Z*.38f),noseWidth*.82f,Proportions.Z)
            +(Style==1?.26f:.34f)*G(x,y-tip,noseWidth,.16f)
            +.10f*G(ax-noseWidth*.75f,y-(tip-.04f),noseWidth*.72f,.095f)
            -.15f*G(ax-noseWidth*.73f,y-(tip-.085f),noseWidth*.35f,.046f);
        float my=y-MouthLine(x),mw=Proportions.W;
        float mouth=-(Style==1?.40f:.35f)*G(x,my,mw,.078f)
            +.15f*G(x,my-.065f,mw*1.03f,.072f)
            +.20f*G(x,my+.078f,mw*.90f,.09f)
            -.09f*G(ax-mw*.93f,my,.08f,.09f);
        if(IsMaw)
        {
            float r=ApertureRadius(x,y);float rim=(r-1.0f)/.19f,inner=(r-.74f)/.11f;
            float angle=MathF.Atan2((y-MouthLine(x))/MouthHeight,x/Proportions.W);
            float lobes=.72f+.28f*MathF.Cos(angle*9+Distortion.X*7);
            mouth=-.43f*(1-Smooth(.35f,.94f,r))+.20f*MathF.Exp(-rim*rim)*lobes+.055f*MathF.Exp(-inner*inner);
            nose*=.10f;cheek*=.83f;
        }
        float chin=(IsMaw?.05f:.14f)*Traits.W*G(x,y-(Traits.Y-.25f),.43f,.23f);
        float forehead=.065f*G(x,y-.64f,.73f,.33f);
        float mask=Smooth(0,.35f,q.Z)*Smooth(0,.25f,1-ax)*Smooth(0,.22f,1-Math.Abs(y));
        return Math.Clamp((eye+cheek+nose+mouth+chin+forehead)*Traits.Z*mask,IsMaw?-.42f:-.33f,.45f);
    }

    internal Vector3 EyeSite(float side)
    {
        float x=side*EyeSpacing(side);
        return SurfaceSite(x,EyeY(side,x));
    }
    internal Vector3 ToothSite(float x,bool upper)=>SurfaceSite(x,MouthLine(x)+(upper?.072f:-.080f));
    internal Vector3 MawToothSite(float angle)
    {
        float r=ApertureContour(angle)*.95f;
        float x=MathF.Cos(angle)*Proportions.W*r;
        return SurfaceSite(x,MouthLine(x)+MathF.Sin(angle)*MouthHeight*r);
    }
    private Vector3 SurfaceSite(float x,float y)
    {
        var q=new Vector3(x,y,MathF.Sqrt(Math.Max(.08f,1-x*x-y*y)));
        q.Z+=Relief(q);return q;
    }

    internal Vector2 WetOrganMasks(Vector3 q)
    {
        if(q.Z<.28f||Math.Abs(q.X)>.94f||Math.Abs(q.Y)>.94f)return Vector2.Zero;
        float x=q.X,y=q.Y;
        float h=EyeHeight;
        float eye=Smooth(.14f,.75f,EyeField(x,y,Proportions.Y*.90f,h*.85f));
        float mouth=Smooth(.08f,.62f,MouthField(x,y));
        return new Vector2(eye,mouth);
    }

    internal Color Pigment(Vector3 q,Color skin)
    {
        if(q.Z<.28f||Math.Abs(q.X)>.94f||Math.Abs(q.Y)>.94f)return skin;
        float x=q.X,y=q.Y;
        float w=Proportions.Y,h=EyeHeight;
        float socket=EyeField(x,y,w*1.33f,h*1.43f);
        var result=skin.Lerp(skin.Darkened(.52f),socket*.76f);
        float globe=EyeField(x,y,w*.89f,h*.75f);
        var iris=Style switch{0=>new Color(.17f,.10f,.19f),1=>new Color(.14f,.15f,.18f),2=>new Color(.18f,.10f,.15f),_=>new Color(.22f,.15f,.24f)};
        result=result.Lerp(iris, Smooth(.10f,.60f,globe)*.93f);
        float pupil=EyeField(x,y,w*(Style==2?.24f:.43f),h*.66f);
        result=result.Lerp(new Color(.008f,.006f,.014f),Smooth(.17f,.66f,pupil)*.96f);
        float mouth=MouthField(x,y);
        result=result.Lerp(new Color(.021f,.007f,.020f),mouth*.88f);
        float lip=IsMaw?MathF.Exp(-MathF.Pow((ApertureRadius(x,y)-1)/.24f,2)):G(x,y-MouthLine(x)+.07f,Proportions.W*.92f,.085f);
        return result.Lerp(skin.Lerp(new Color(.21f,.075f,.15f),.34f),lip*.42f);
    }
}
