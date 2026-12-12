using Godot;
using System;

namespace PredatorIsle.Blobs;

/// <summary>One shared reference-lighting recipe for the interactive lab
/// and the real-render validation fixture. No world-lighting changes.</summary>
internal static class BlobReferenceStudio
{
    private static ImageTexture MakeStudioPanorama()
    {
        const int width=256,height=128;
        using var image=Image.CreateEmpty(width,height,false,Image.Format.Rgbaf);
        var key=new Vector3(-.55f,.72f,.42f).Normalized();
        var fill=new Vector3(.83f,.37f,.36f).Normalized();
        var rim=new Vector3(.16f,.52f,-.84f).Normalized();
        for(int y=0;y<height;y++)for(int x=0;x<width;x++)
        {
            float longitude=MathF.Tau*(x+.5f)/width,latitude=MathF.PI*(y+.5f)/height;
            var direction=new Vector3(MathF.Cos(longitude)*MathF.Sin(latitude),MathF.Cos(latitude),MathF.Sin(longitude)*MathF.Sin(latitude));
            float a=MathF.Pow(Math.Max(0,direction.Dot(key)),27)*3.4f;
            float b=MathF.Pow(Math.Max(0,direction.Dot(fill)),47)*1.25f;
            float c=MathF.Pow(Math.Max(0,direction.Dot(rim)),65)*3.0f;
            float floor=.015f+.025f*Math.Max(0,direction.Y);
            image.SetPixel(x,y,new Color(floor+a+b*.82f+c*.78f,floor+a*.91f+b*.89f+c*.88f,floor+a*.87f+b+c,1));
        }
        return ImageTexture.CreateFromImage(image);
    }
    internal static Sky CreateSky()
    {
        using var panorama=MakeStudioPanorama();
        using var material=new PanoramaSkyMaterial{Panorama=panorama};
        var sky=new Sky{SkyMaterial=material};
        sky.Set("radiance_size",2);sky.Set("process_mode",1);
        return sky;
    }
    internal static StandardMaterial3D CreateFloor()
        =>new(){AlbedoColor=new Color(.035f,.028f,.038f),Roughness=.24f,Metallic=0};
    internal static DirectionalLight3D CreateRim()
        =>new(){Name="ReferenceStudioRim",RotationDegrees=new Vector3(-34,165,0),LightColor=new Color(.79f,.85f,1),LightEnergy=1.6f};
    internal static void Apply(Godot.Environment environment,Sky? sky,DirectionalLight3D key,DirectionalLight3D fill)
    {
        environment.BackgroundColor=new Color(.018f,.018f,.023f);environment.Set("ambient_light_source",2);
        environment.Set("ambient_light_sky_contribution",0.0f);
        environment.AmbientLightColor=new Color(.62f,.58f,.68f);environment.AmbientLightEnergy=.26f;
        if(sky is not null){environment.Sky=sky;environment.Set("reflected_light_source",2);}
        key.LightEnergy=2.1f;fill.LightEnergy=.40f;
    }
}
