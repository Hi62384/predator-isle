using Godot;
using System;
using System.Threading.Tasks;
using PredatorIsle.Rendering;
using PredatorIsle.Terrain;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

/// <summary>Reviewable water images with the exact production atmosphere,
/// reflections, sunlight, saved ocean settings and Balanced graphics preset.
/// The existing solid-background fixture remains the coverage regression.</summary>
internal static class OceanAppearanceChecks
{
    internal static async Task<D> Run(Node host,Action<bool,string> require)
    {
        string renderer=RenderingServer.GetCurrentRenderingMethod();
        var world=GD.Load<PackedScene>("res://scenes/main.tscn").Instantiate<Node3D>();
        foreach(var child in world.GetChildren())
        {
            if(child.Name.ToString() is "WorldEnvironment" or "Sun" or "Weather")continue;
            world.RemoveChild(child);child.Free();
        }
        var environment=world.GetNode<WorldEnvironment>("WorldEnvironment").Environment;
        var sun=world.GetNode<DirectionalLight3D>("Sun");
        var weather=world.GetNode<WorldWeather>("Weather");
        weather.weather_seed=23;
        weather.automatic_weather=false;
        weather.fixed_weather=SkyWeather.PartlyCloudy;
        weather.automatic_day_night=false;
        weather.start_hour=14;
        using var oceanMaterial=new ShaderMaterial{Shader=GD.Load<Shader>("res://shaders/coastal_ocean_refracted.gdshader")};
        var settings=TerrainSavedConfiguration.Load<Resource>("res://config/world/terrain_settings.tres");
        ChunkTerrain.ApplyOceanAppearance(oceanMaterial,settings,false);
        ChunkTerrain.BindOceanDetail(oceanMaterial);
        oceanMaterial.SetShaderParameter("ocean_span",32768f);
        oceanMaterial.SetShaderParameter("ocean_time_override",1.4f);
        // Bind the same published field used by the live scene. Every sample
        // is connected deep ocean, so the near geometry stays admitted while
        // retaining the production interpolation/geometry attenuation path.
        var field=new OceanShoreField();
        field.Rebuild(Vector2.Zero,0,1.4f,0,_=>-80f,_=>false);
        using var fieldImage=Image.CreateFromData(OceanShoreField.Side,OceanShoreField.Side,false,
            Image.Format.Rgbaf,field.Bytes);
        using var fieldTexture=ImageTexture.CreateFromImage(fieldImage);
        oceanMaterial.SetShaderParameter("ocean_shore_map",fieldTexture);
        oceanMaterial.SetShaderParameter("ocean_shore_enabled",true);
        oceanMaterial.SetShaderParameter("ocean_shore_required",true);
        using var plane=ChunkTerrain.CreateOceanPlane(oceanMaterial,true);
        plane.Size=Vector2.One*32768;
        var ocean=new MeshInstance3D{Mesh=plane,ExtraCullMargin=8,
            CastShadow=GeometryInstance3D.ShadowCastingSetting.Off};
        world.AddChild(ocean);
        var camera=new Camera3D{Current=true,Fov=72,Near=.08f,Far=14000,
            Position=new Vector3(0,2.2f,0)};
        world.AddChild(camera);
        var viewport=new SubViewport{Size=new Vector2I(960,540),OwnWorld3D=true,
            UseDebanding=true,RenderTargetUpdateMode=SubViewport.UpdateMode.Always};
        host.AddChild(viewport);
        try
        {
            GraphicsOptions.Default.ApplyGraphics(viewport,environment,sun,renderer);
            viewport.AddChild(world);
            camera.LookAt(new Vector3(100,-1,0),Vector3.Up);
            weather.SetProcess(false);
            weather.Preview(SkyWeather.PartlyCloudy);
            require(environment.Sky?.SkyMaterial is ShaderMaterial,
                "Ocean appearance fixture did not initialize the production atmospheric sky.");
            var sky=(ShaderMaterial)environment.Sky!.SkyMaterial;
            var noise=sky.GetShaderParameter("cloud_noise").AsGodotObject() as Texture2D;
            bool noiseReady=false;
            for(int i=0;i<180;i++)
            {
                using var image=noise?.GetImage();
                if(image is not null&&!image.IsEmpty()){noiseReady=true;break;}
                await host.ToSignal(host.GetTree(),SceneTree.SignalName.ProcessFrame);
            }
            require(noiseReady,"Ocean appearance sky noise was not ready.");
            const string directory="res://.godot/ocean_captures";
            require(DirAccess.MakeDirRecursiveAbsolute(ProjectSettings.GlobalizePath(directory))==Error.Ok,
                "Could not create ocean appearance evidence directory.");
            async Task<string> Capture(string label)
            {
                weather.PublishView();
                // Allow the production incremental sky reflection to settle
                // after the preview changes before retaining the real pixels.
                for(int i=0;i<8;i++)
                {
                    await host.ToSignal(host.GetTree(),SceneTree.SignalName.ProcessFrame);
                    await host.ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                }
                using var image=viewport.GetTexture().GetImage();
                require(image is not null&&!image.IsEmpty()&&image.GetWidth()==960,
                    "Ocean appearance frame was not rendered.");
                string path=directory+"/"+renderer+"-"+label+".png";
                require(image!.SavePng(path)==Error.Ok,"Could not save ocean appearance evidence: "+label);
                return path;
            }
            string eye=await Capture("production-sky-sea-level");
            camera.Position=new Vector3(0,4.5f,0);
            camera.LookAt(new Vector3(3.5f,0,1.5f),Vector3.Up);
            string close=await Capture("production-sky-close-water");
            camera.Position=new Vector3(0,2.2f,0);
            weather.PreviewTime(17);
            Vector3 solar=sun.GlobalTransform.Basis.Z.Normalized();
            Vector3 horizon=new Vector3(solar.X,0,solar.Z).Normalized();
            camera.LookAt(camera.Position+horizon+Vector3.Down*.10f,Vector3.Up);
            string glint=await Capture("production-sky-sun-glint");
            return new D{["sea_level_capture"]=eye,["close_water_capture"]=close,["sun_glint_capture"]=glint,
                ["resolution"]="960x540",["render_scale"]=viewport.Scaling3DScale,
                ["scope"]="Exact production sky, weather, light, reflection, saved ocean parameters and Balanced graphics. Connected deep-water terrain atlas; synthetic open water, without island geometry or gameplay."};
        }
        finally
        {
            viewport.Free();
            plane.Material=null;
            oceanMaterial.Shader=null;
        }
    }
}
