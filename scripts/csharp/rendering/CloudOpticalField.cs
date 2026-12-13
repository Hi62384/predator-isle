using Godot;
using System;

namespace PredatorIsle.Rendering;

/// <summary>CPU sampling of the exact baked weather and periodic density
/// atlas used by the sky, for local cloud immersion fog only.</summary>
internal sealed class CloudOpticalField
{
    private readonly byte[] weather,atlas;
    private const float Base=1.15f,Radius=6360f;
    private CloudOpticalField(byte[] weather,byte[] atlas)
    {
        this.weather=weather;this.atlas=atlas;
    }

    internal static CloudOpticalField? FromMaterial(ShaderMaterial material)
    {
        static byte[]? Pixels(ShaderMaterial m,string name,int width,int height)
        {
            var texture=m.GetShaderParameter(name).AsGodotObject() as Texture2D;
            if(texture is null)return null;
            using var image=texture.GetImage();
            if(image is null || image.IsEmpty() || image.GetWidth()!=width || image.GetHeight()!=height)return null;
            if(image.IsCompressed() && image.Decompress()!=Error.Ok)return null;
            image.Convert(Image.Format.Rgba8);
            return image.GetData();
        }
        var map=Pixels(material,"cloud_weather_map",256,256);
        var volume=Pixels(material,"cloud_volume_atlas",272,136);
        return map is null||volume is null?null:new CloudOpticalField(map,volume);
    }

    private static float Mix(float a,float b,float t)=>a+(b-a)*t;
    private static float Fract(float x)=>x-MathF.Floor(x);
    private static float Smooth(float a,float b,float x)=>DayNightClock.Smooth(a,b,x);
    private static int Index(int x,int n,bool wrap)=>wrap?(x%n+n)%n:Math.Clamp(x,0,n-1);

    private static Vector4 Sample(byte[] data,int width,int height,float x,float y,bool wrap)
    {
        int x0=(int)MathF.Floor(x),y0=(int)MathF.Floor(y);
        float fx=Fract(x),fy=Fract(y);
        Vector4 Pixel(int ix,int iy)
        {
            int i=(Index(iy,height,wrap)*width+Index(ix,width,wrap))*4;
            return new Vector4(data[i],data[i+1],data[i+2],data[i+3])/255f;
        }
        var a=Pixel(x0,y0)*(1-fx)+Pixel(x0+1,y0)*fx;
        var b=Pixel(x0,y0+1)*(1-fx)+Pixel(x0+1,y0+1)*fx;
        return a*(1-fy)+b*fy;
    }

    private Vector4 Weather(Vector3 p,Vector2 drift)
    {
        float x=(p.X/16f+drift.X)*256-.5f,y=(p.Z/16f+drift.Y)*256-.5f;
        return Sample(weather,256,256,x,y,true);
    }

    private Vector4 Volume(Vector3 uvw)
    {
        float x=Fract(uvw.X)*32,y=Fract(uvw.Y)*32,z=Fract(uvw.Z)*32;
        int z0=(int)MathF.Floor(z),z1=(z0+1)%32;
        Vector4 Slice(int s)=>Sample(atlas,272,136,(s%8)*34+x+1,(s/8)*34+y+1,false);
        return Slice(z0)*(1-Fract(z))+Slice(z1)*Fract(z);
    }

    internal static float AltitudeKm(Vector3 worldMetres)
    {
        var p=worldMetres*.001f;
        float d=p.LengthSquared()+2*Radius*p.Y;
        return d/(MathF.Sqrt(Math.Max(Radius*Radius+d,1))+Radius);
    }

    internal float ProjectedTransmission(Vector3 worldMetres,Vector3 light,Vector2 drift,SkyWeatherSample sample)
    {
        if(sample.Coverage<=.001f || light.Y<=.045f || AltitudeKm(worldMetres)>Base+.55f)return 1;
        Vector3 p=worldMetres*.001f;
        double b=p.Dot(light)+Radius*light.Y;
        double h=Base+.55f;
        double c=p.LengthSquared()+2*Radius*(p.Y-h)-h*h;
        double disc=b*b-c;
        if(disc<0)return 1;
        double root=Math.Sqrt(disc),q=-b-(b>=0?root:-root);
        double far=Math.Abs(q)<.00001?(-b+root):Math.Max(q,c/q);
        if(far<=0)return 1;
        var field=Weather(p+light*(float)far,drift);
        float threshold=Mix(.78f,.26f,MathF.Pow(Math.Clamp(sample.Coverage,0,1),.68f))+(1-sample.CloudDensity)*.13f;
        float mask=Smooth(threshold-.10f,threshold+.12f,field.X);
        float depth=mask*sample.CloudDensity*Mix(1.7f,5.4f,field.Y)*Smooth(0,.35f,sample.Coverage);
        return Mix(1,MathF.Exp(-depth/Math.Max(light.Y,.14f)),Smooth(.045f,.16f,light.Y));
    }

    internal float DensityAt(Vector3 worldMetres,Vector2 drift,SkyWeatherSample sample)
    {
        if(sample.Coverage<=.001f)return 0;
        var p=worldMetres*.001f;
        float altitude=AltitudeKm(worldMetres);
        if(altitude<Base||altitude>6.05f)return 0;
        var field=Weather(p,drift);
        float threshold=Mix(.78f,.26f,MathF.Pow(Math.Clamp(sample.Coverage,0,1),.68f))+(1-sample.CloudDensity)*.13f;
        float mask=Smooth(threshold-.09f,threshold+.13f,field.X);
        if(mask<.006f)return 0;
        float storm=Smooth(.66f,.98f,sample.Coverage),tower=Smooth(.30f,.74f,field.Y);
        float thickness=Mix(Mix(.72f,2.75f,tower)*Mix(.58f,1f,mask),Mix(1.3f,4.9f,tower),storm);
        var uvw=p/2+new Vector3(drift.X*8+(field.Z-.5f)*.28f,0,drift.Y*8+(field.W-.5f)*.28f);
        var noise=Volume(uvw);
        float baseLift=.20f*(1-mask)+.24f*(1-noise.Y)+.08f*field.Y;
        float h=(altitude-Base-baseLift)/Math.Max(thickness-baseLift,.18f);
        if(h<=0||h>=1)return 0;
        float strat=Smooth(.62f,.97f,sample.Coverage)*(1-Smooth(.32f,.72f,field.Y));
        float profile=Smooth(0,Mix(.28f,.17f,strat),h)*(1-Smooth(Mix(.46f,.70f,strat),1,h));
        if(profile<.004f)return 0;
        float shape=(noise.X-.5f)*1.6f+.5f+(mask-.5f)*.32f-(1-profile)*.25f;
        var erosion=Volume(uvw*3+new Vector3(.31f,.17f,.57f));
        shape-=(1-erosion.Y)*.10f*(1-Smooth(.62f,.94f,shape));
        shape+=(erosion.Z-.5f)*.035f;
        return Smooth(.29f,.78f,shape)*profile*mask*sample.CloudDensity;
    }
}
