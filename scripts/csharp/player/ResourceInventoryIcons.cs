using Godot;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace PredatorIsle.Player;

/// <summary>One small offscreen studio generates transparent inventory icons
/// from the actual textured world models. Bake on first inventory open;
/// cache static images and release the viewport after the seven draws.</summary>
internal static class ResourceInventoryIcons
{
    internal const int Size=192;
    internal static Texture2D? Create(ResourceKind kind)
    {
        if(DisplayServer.GetName()=="headless")return null;
        using var blank=Image.CreateEmpty(Size,Size,false,Image.Format.Rgba8);
        blank.Fill(Colors.Transparent);
        return ImageTexture.CreateFromImage(blank);
    }
    internal static async Task<bool> Bake(Node host,IReadOnlyDictionary<ResourceKind,Texture2D?> icons)
    {
        if(DisplayServer.GetName()=="headless")return true;
        var viewport=new SubViewport{Name="ResourceIconStudio",Size=new Vector2I(Size,Size),OwnWorld3D=true,
            TransparentBg=true,UseDebanding=false,Msaa3D=Viewport.Msaa.Disabled,
            RenderTargetUpdateMode=SubViewport.UpdateMode.Disabled};
        host.AddChild(viewport);
        // Give the steel surfaces a broad reflection in the isolated icon world.
        using var skyMaterial = new ProceduralSkyMaterial
        {
            SkyTopColor = new Color(.48f, .53f, .60f),
            SkyHorizonColor = new Color(.82f, .85f, .90f),
            GroundHorizonColor = new Color(.52f, .49f, .45f),
            GroundBottomColor = new Color(.24f, .23f, .22f)
        };
        using var sky = new Sky { SkyMaterial = skyMaterial };
        using var environment=new Godot.Environment{BackgroundMode=Godot.Environment.BGMode.Color,
            BackgroundColor=Colors.Black,AmbientLightSource=Godot.Environment.AmbientSource.Color,
            AmbientLightColor=new Color(.94f,.96f,1),AmbientLightEnergy=.63f,
            Sky=sky,ReflectedLightSource=Godot.Environment.ReflectionSource.Sky,
            TonemapMode=Godot.Environment.ToneMapper.Filmic};
        bool Alive()=>GodotObject.IsInstanceValid(host)&&host.IsInsideTree()&&GodotObject.IsInstanceValid(viewport);
        try
        {
            viewport.AddChild(new WorldEnvironment{Environment=environment});
            viewport.AddChild(new DirectionalLight3D{RotationDegrees=new Vector3(-48,-40,0),
                LightColor=new Color(1,.94f,.85f),LightEnergy=1.6f,ShadowEnabled=false});
            viewport.AddChild(new DirectionalLight3D{RotationDegrees=new Vector3(-28,130,0),
                LightColor=new Color(.80f,.90f,1),LightEnergy=.70f,ShadowEnabled=false});
            var model=new MeshInstance3D{CastShadow=GeometryInstance3D.ShadowCastingSetting.Off};
            viewport.AddChild(model);
            var camera=new Camera3D{Current=true,Projection=Camera3D.ProjectionType.Orthogonal,Near=.05f,Far=10};
            viewport.AddChild(camera);
            foreach(var definition in InventoryResources.All)
            {
                if(!Alive())return false;
                if(!icons.TryGetValue(definition.Kind,out var icon)||icon is not ImageTexture target)
                    throw new InvalidOperationException("Missing resource icon target: "+definition.Kind);
                using var mesh=ResourcePileMeshes.Build(definition.Kind);
                model.Mesh=mesh;
                var aabb=mesh.GetAabb();var center=aabb.GetCenter();
                camera.Position=center+new Vector3(1.05f,.82f,1.30f);
                camera.LookAt(center,Vector3.Up);
                camera.Size=Math.Max(aabb.Size.Length()*1.18f,.28f);
                viewport.RenderTargetUpdateMode=SubViewport.UpdateMode.Always;
                for(int frame=0;frame<3;frame++)
                {
                    await host.ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                    if(!Alive())return false;
                }
                using var image=viewport.GetTexture().GetImage();
                if(image is null||image.IsEmpty()||image.GetWidth()!=Size||image.GetHeight()!=Size)
                    throw new InvalidOperationException("Resource thumbnail render was empty: "+definition.Kind);
                image.Convert(Image.Format.Rgba8);target.Update(image);
                model.Mesh=null;
                viewport.RenderTargetUpdateMode=SubViewport.UpdateMode.Disabled;
            }
            return true;
        }
        finally
        {
            if(GodotObject.IsInstanceValid(viewport))
            {viewport.RenderTargetUpdateMode=SubViewport.UpdateMode.Disabled;viewport.QueueFree();}
        }
    }
}
