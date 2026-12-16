using Godot;
using System;
using System.Collections.Generic;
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
    internal static async Task<D> Run(Node host,Action<bool,string> require,bool reference=false)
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
        using var evolution=new OceanSpectrumPlayback();
        double initialOceanTime=1.4*oceanMaterial.GetShaderParameter("wave_speed").AsDouble();
        evolution.Seek(initialOceanTime);
        evolution.Attach(oceanMaterial);
        // A scene reset or reference capture may seek backward or forward.
        // Both interpolation endpoints must be reinitialized or the next
        // live frame blends in an unrelated pre-seek displacement field.
        evolution.Seek(initialOceanTime+3.75);
        foreach(string cascade in new[]{"swell","wind","chop"})
        {
            var first=oceanMaterial.GetShaderParameter("ocean_spectral_"+cascade).AsGodotObject() as Texture2D;
            var next=oceanMaterial.GetShaderParameter("ocean_spectral_next_"+cascade).AsGodotObject() as Texture2D;
            require(first is not null&&next is not null,
                "Seek lost the "+cascade+" FFT interpolation textures.");
            using var firstPixels=first!.GetImage();
            using var nextPixels=next!.GetImage();
            require(firstPixels.GetData().AsSpan().SequenceEqual(nextPixels.GetData()),
                "Seek retained a stale "+cascade+" FFT endpoint.");
        }
        evolution.Seek(initialOceanTime);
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
        // Keep performance fixtures at their original game scale. The
        // reference review needs actual native detail, not upscaled pixels.
        var viewport=new SubViewport{Size=reference?new Vector2I(1280,720):new Vector2I(960,540),OwnWorld3D=true,
            UseDebanding=true,RenderTargetUpdateMode=SubViewport.UpdateMode.Always};
        host.AddChild(viewport);
        try
        {
            GraphicsOptions.Default.ApplyGraphics(viewport,environment,sun,renderer);
            if(reference)viewport.Scaling3DScale=1f;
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
            string directory=reference?"res://data/ocean-reference":"res://.godot/ocean_captures";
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
                require(image is not null&&!image.IsEmpty()&&image.GetWidth()==viewport.Size.X&&image.GetHeight()==viewport.Size.Y,
                    "Ocean appearance frame was not rendered.");
                string path=directory+"/"+renderer+"-"+label+".png";
                require(image!.SavePng(path)==Error.Ok,"Could not save ocean appearance evidence: "+label);
                return path;
            }
            if(reference)
            {
                // A broad curved shoreline with the exact game sand material
                // and local terrain atlas. Unlike the coverage fixture, the
                // beach fills the view all the way to the distant horizon.
                using var beach=ShorelineRenderedChecks.CreateBeachMaterial();
                using var shoreMesh=ReferenceMesh(beach);
                var ground=new MeshInstance3D{Mesh=shoreMesh,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off};
                world.AddChild(ground);
                using var distant=new ShaderMaterial{Shader=GD.Load<Shader>("res://shaders/coastal_ocean.gdshader")};
                ChunkTerrain.ApplyOceanAppearance(distant,settings,false);
                ChunkTerrain.BindOceanDetail(distant);
                evolution.Attach(distant);
                foreach(var material in new[]{beach,oceanMaterial,distant})
                {
                    material.SetShaderParameter("ocean_shore_map",fieldTexture);
                    material.SetShaderParameter("ocean_shore_enabled",true);
                }
                distant.SetShaderParameter("ocean_shore_required",true);
                var plan=new OceanShorePlan();
                var effects=new OceanShoreRenderer(world,oceanMaterial,true,evolution);
                var film=new OceanShoreFilmRenderer(world);
                var images=new Godot.Collections.Array<string>();
                async Task Frame(string label,Vector3 eye,Vector3 target,float time,int intervals)
                {
                    camera.Position=eye;camera.LookAt(target,Vector3.Up);
                    Vector2 focus=new(eye.X,eye.Z);
                    field.Rebuild(focus,0,time,.5f,p=>ReferenceHeight(p),_=>false);
                    bool useFilm=eye.Y<22&&field.HasRunupNear(focus,38f);
                    field.SetFilmActive(useFilm);
                    fieldImage.SetData(OceanShoreField.Side,OceanShoreField.Side,false,Image.Format.Rgbaf,field.Bytes);
                    fieldTexture.Update(fieldImage);
                    beach.SetShaderParameter("ocean_shore_time_override",time);
                    var material=eye.Y<22?oceanMaterial:distant;
                    plane.Material=material;
                    plane.SubdivideWidth=plane.SubdivideDepth=Math.Max(0,intervals-1);
                    material.SetShaderParameter("ocean_span",intervals>0?32768f:0f);
                    material.SetShaderParameter("ocean_grid_intervals",intervals);
                    material.SetShaderParameter("ocean_time_override",time);
                    evolution.Seek(time*material.GetShaderParameter("wave_speed").AsDouble());
                    ocean.Position=new Vector3(MathF.Floor(eye.X*.5f)*2f,0,MathF.Floor(eye.Z*.5f)*2f);
                    if(eye.Y<22)
                    {
                        plan.Rebuild(focus,0,p=>ReferenceHeight(p),_=>false);
                        require(plan.Count>0,"Reference beach has no admissible breaker contours.");
                        effects.Publish(plan.Origin,plan.Anchors,0);effects.SetTimeOverride(time);
                    }
                    else effects.Hide();
                    if(useFilm){film.Publish(field.Origin+Vector2.One*(OceanShoreField.Span*.5f),0,fieldTexture,1f);film.SetTimeOverride(time);}
                    else film.Hide();
                    images.Add(await Capture(label));
                }
                try
                {
                    weather.PreviewTime(14);
                    var groundEye=new Vector3(-1.5f,ReferenceHeight(new Vector2(-1.5f,-12))+1.68f,-12);
                    var groundTarget=new Vector3(-32,.1f,20);
                    await Frame("reference-shore-player",groundEye,groundTarget,2.1f,256);
                    await Frame("reference-shore-advancing",groundEye,groundTarget,3.5f,256);
                    await Frame("reference-shore-backwash",groundEye,groundTarget,5.1f,256);
                    await Frame("reference-shore-135m",new Vector3(5,135,101),new Vector3(-155,0,270),3.5f,128);
                    await Frame("reference-ocean-338m",new Vector3(-51,338,35),new Vector3(-490,0,500),3.5f,128);
                    return new D{["captures"]=images,["resolution"]="1280x720",["render_scale"]=viewport.Scaling3DScale,
                        ["scope"]="Production ocean, terrain beach textures, atmosphere, direct light, sky reflection and GPU surf. Synthetic continuous curved coast at reference viewing heights; no claim of full island capture or hardware FPS."};
                }
                finally{film.Root.Free();effects.Root.Free();ground.Free();shoreMesh.SurfaceSetMaterial(0,null);plane.Material=oceanMaterial;}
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
    private static float ReferenceHeight(Vector2 p)
    {
        float coast=3.6f*MathF.Sin(p.Y*.037f)+1.4f*MathF.Sin(p.Y*.097f)+
            7.5f*MathF.Sin(p.Y*.009f);
        float d=p.X-coast;
        if(d<0)
        {
            float bed=Math.Max(-80f,d*.115f-.00032f*d*d);
            // Submerged curved shoal in the synthetic reference fixture:
            // verify offshore shallow-water breaking, not only a beach.
            if(d< -35f)
            {
                float u=(d+140f+18f*MathF.Sin(p.Y*.018f))/47f,v=(p.Y-75f)/75f;
                float shoal=-26f+24.5f*MathF.Exp(-u*u-v*v);
                bed=Mathf.Lerp(bed,Math.Max(bed,shoal),Mathf.SmoothStep(35f,70f,-d));
            }
            return bed;
        }
        float dunes=Mathf.SmoothStep(14,70,d)*(1.5f+.95f*MathF.Sin(p.Y*.063f)+.6f*MathF.Sin(p.X*.18f+p.Y*.039f));
        return Math.Min(22f,d*.115f)+dunes;
    }
    private static ArrayMesh ReferenceMesh(ShaderMaterial material)
    {
        // Sub-metre intertidal geometry, graded to a continuous distant
        // seabed and beach; no tiny square plane surrounded by a solid sky.
        var axis=new List<float>{-1800,-1200,-800,-480,-320,-160,-96,-64};
        for(int i=-80;i<=80;i++)axis.Add(i*.75f);
        axis.AddRange(new float[]{64,96,160,320,480,800,1200,1800});
        return ShorelineRenderedChecks.BuildBeachMesh(material,axis.ToArray(),ReferenceHeight);
    }

}
