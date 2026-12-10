using Godot;
using System;

namespace PredatorIsle.Rendering;

/// <summary>CPU counterpart of the baked spherical atmosphere used for the
/// directional light and distance haze. No texture readbacks or allocation
/// in the weather update. Distances in kilometres, linear RGB coefficients.</summary>
internal static class AtmosphereLightModel
{
    private const double Radius=6360, Outer=6460;
    private static readonly Vector3 Rayleigh=new(.005802f,.013558f,.0331f);
    private static readonly Vector3 MieExtinction=new(.003f,.003f,.003f);
    private static readonly Vector3 Ozone=new(.00065f,.001881f,.000085f);

    internal static Vector3 Transmission(float altitudeKm,float cosine)
    {
        double r=Radius+Math.Clamp(altitudeKm,0,99.99f);
        double mu=Math.Clamp(cosine,-1f,1f);
        double b=r*mu;
        double ground=b*b+Radius*Radius-r*r;
        if(mu<0&&ground>=0)return Vector3.Zero;
        double length=Math.Max(0,-b+Math.Sqrt(Math.Max(0,b*b+Outer*Outer-r*r)));
        double ray=0,mie=0,ozone=0;
        for(int i=0;i<32;i++)
        {
            double a=length*i*i/1024.0,z=length*(i+1)*(i+1)/1024.0;
            double t=(a+z)*.5,ds=z-a;
            double h=Math.Max(0,Math.Sqrt(r*r+t*t+2*r*t*mu)-Radius);
            ray+=Math.Exp(-h/8)*ds;
            mie+=Math.Exp(-h/1.2)*ds;
            ozone+=Math.Max(0,1-Math.Abs(h-25)/15)*ds;
        }
        var tau=Rayleigh*(float)ray+MieExtinction*(float)mie+Ozone*(float)ozone;
        return new(MathF.Exp(-tau.X),MathF.Exp(-tau.Y),MathF.Exp(-tau.Z));
    }

    internal static Color HorizonTint(float altitudeKm,float sunElevation)
    {
        // Integrate a representative horizontal line of sight with the
        // same atmospheric density and solar extinction as the sky bake.
        // The engine's exponential distance fog is a low-cost approximation
        // to aerial perspective, not a full per-pixel 3D scattering volume.
        double r=Radius+Math.Clamp(altitudeKm,0,99.99f);
        double length=Math.Min(180,Math.Sqrt(Math.Max(0,Outer*Outer-r*r)));
        Vector3 accumulated=Vector3.Zero,view=Vector3.One;
        const int n=16;
        for(int i=0;i<n;i++)
        {
            double a=length*i*i/(n*n),b=length*(i+1)*(i+1)/(n*n),t=(a+b)*.5;
            float ds=(float)(b-a);
            float h=(float)Math.Max(0,Math.Sqrt(r*r+t*t)-Radius);
            float rd=MathF.Exp(-h/8),md=MathF.Exp(-h/1.2f);
            float od=Math.Max(0,1-Math.Abs(h-25)/15);
            var ext=Rayleigh*rd+MieExtinction*md+Ozone*od;
            var light=Transmission(h,sunElevation);
            var scatter=Rayleigh*rd*.75f+Vector3.One*(.0021f*md*.8f);
            accumulated+=view*light*scatter*(ds*1.1f);
            view*=new Vector3(MathF.Exp(-ext.X*ds),MathF.Exp(-ext.Y*ds),MathF.Exp(-ext.Z*ds));
        }
        static float Encode(float c)=>Math.Clamp(1.055f*MathF.Pow(Math.Max(c,0),1/2.4f)-.055f,.02f,.90f);
        return new Color(Encode(accumulated.X),Encode(accumulated.Y),Encode(accumulated.Z));
    }
}
