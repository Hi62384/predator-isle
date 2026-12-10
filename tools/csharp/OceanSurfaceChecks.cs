using Godot;
using System;
using System.Threading.Tasks;
using PredatorIsle.Terrain;
using PredatorIsle.Caves;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

/// <summary>Small rendered fixture using the actual ocean shader resources and
/// mesh factory. A sloped seabed crosses sea level, with deep water beyond it.
/// Deterministic phases separate animation from lighting or frame timing.</summary>
internal static class OceanSurfaceChecks
{
    private const int Resolution=192;
    private static float Difference(Color a,Color b)=>
        Math.Max(Math.Abs(a.R-b.R),Math.Max(Math.Abs(a.G-b.G),Math.Abs(a.B-b.B)));
    private static bool WaterMask(Color c)=>c.B>.5f&&c.B>c.R+.25f&&c.B>c.G+.25f;

    // This check exercises the unchanged persistent world signature, not a
    // replacement signature or a freshly generated bake. All nine committed
    // maps must still belong to the saved world.
    internal static void VerifySavedWorld(ShaderMaterial material,Action<bool,string> require)
    {
        var settings=TerrainSavedConfiguration.Load<Resource>("res://config/world/terrain_settings.tres");
        var caves=TerrainSavedConfiguration.Load<Resource>("res://config/caves/cave_settings.tres");
        string signature=TerrainWorldIdentity.CaveLayoutSignature(73921,0,settings,caves);
        ChunkTerrain.ApplyOceanAppearance(material,settings,false);
        require(TerrainWorldIdentity.CaveLayoutSignature(73921,0,settings,caves)==signature,
            "Ocean appearance mutated canonical terrain settings.");
        for(int z=-1;z<=1;z++)for(int x=-1;x<=1;x++)
        {
            using var baked=ResourceLoader.Load<Resource>(CaveWorkload.StartupMapPath(new Vector2I(x,z)),"",ResourceLoader.CacheMode.Ignore);
            require(baked is not null&&baked.GetMeta("signature","").AsString()==signature,
                $"Ocean presentation invalidated a committed cave map at ({x},{z}).");
        }
        using var custom=settings.DuplicateDeep(Resource.DeepDuplicateMode.All);
        var customColor=new Color(.12f,.24f,.36f);
        custom.Set("shallow_color",customColor);
        custom.Set("water_roughness",.27);
        ChunkTerrain.ApplyOceanAppearance(material,custom,false);
        using var actualColor=material.GetShaderParameter("shallow_color");
        using var actualRoughness=material.GetShaderParameter("water_roughness");
        require(actualColor.AsColor()==customColor&&Math.Abs(actualRoughness.AsDouble()-.27)<.00001,
            "Ocean appearance replaced explicitly configured custom art.");
        ChunkTerrain.ApplyOceanAppearance(material,settings,false);
    }

    internal static async Task<D> Run(Node host,Action<bool,string> require)
    {
        require(DisplayServer.GetName()!="headless","Ocean surface check needs rendered pixels.");
        using var coastShader=GD.Load<Shader>("res://shaders/coastal_ocean.gdshader");
        using var openShader=GD.Load<Shader>("res://shaders/ocean.gdshader");
        using var coast=new ShaderMaterial{Shader=coastShader};
        using var open=new ShaderMaterial{Shader=openShader};
        VerifySavedWorld(coast,require);
        var coastDetail=ChunkTerrain.BindOceanDetail(coast);
        var openDetail=ChunkTerrain.BindOceanDetail(open);
        require(coastDetail is not null&&openDetail==coastDetail,
            "Ocean shaders did not share the imported packed detail texture.");
        using(var image=coastDetail!.GetImage())
        {
            require(image.GetWidth()==256&&image.GetHeight()==256&&image.HasMipmaps(),
                "Ocean detail texture lost its bounded size or mip filtering.");
            double foam=0,foamSquared=0,red=0,redSquared=0,green=0,greenSquared=0,macro=0,macroSquared=0;
            int count=0;
            for(int y=0;y<256;y+=2)for(int x=0;x<256;x+=2)
            {
                var sample=image.GetPixel(x,y);
                red+=sample.R;redSquared+=sample.R*sample.R;
                green+=sample.G;greenSquared+=sample.G*sample.G;
                foam+=sample.B;foamSquared+=sample.B*sample.B;
                macro+=sample.A;macroSquared+=sample.A*sample.A;
                count++;
            }
            double Variance(double sum,double squares)=>squares/count-Math.Pow(sum/count,2);
            require(Math.Abs(red/count-.5)<.06&&Math.Abs(green/count-.5)<.06&&
                Variance(red,redSquared)>.006&&Variance(green,greenSquared)>.006,
                "Packed ocean slopes are biased, constant or missing.");
            require(Variance(foam,foamSquared)>.012&&Variance(macro,macroSquared)>.006,
                "Packed foam veins or wave-group variation are missing.");
        }
        using var plane=ChunkTerrain.CreateOceanPlane(coast,true);
        using var cheapPlane=ChunkTerrain.CreateOceanPlane(open,false);
        using(var arrays=plane.GetMeshArrays())
        {
            var vertices=arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            var indices=arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
            int n=ChunkTerrain.OceanGridIntervals;
            require(vertices.Length==(n+1)*(n+1)&&indices.Length==n*n*6,
                "Production ocean exceeded its fixed mesh budget or lost grid cells.");
        }
        require(cheapPlane.SubdivideWidth==0&&cheapPlane.SubdivideDepth==0,
            "Cheap ocean mode still allocates the dense grid.");
        plane.Size=Vector2.One*512;
        foreach(var material in new[]{coast,open})
        {
            material.SetShaderParameter("ocean_span",512f);
            material.SetShaderParameter("ocean_time_override",0f);
            material.SetShaderParameter("wave_height",0f);
            material.SetShaderParameter("wave_speed",1f);
        }
        coast.SetShaderParameter("coast_foam_strength",1f);
        using var sand=new StandardMaterial3D{AlbedoColor=new Color(.54f,.39f,.22f),Roughness=1f};
        using var bottom=new PlaneMesh{Size=Vector2.One*100,Material=sand};
        using var environment=new Godot.Environment
        {
            BackgroundMode=Godot.Environment.BGMode.Color,BackgroundColor=new Color(.12f,.16f,.2f),
            AmbientLightSource=Godot.Environment.AmbientSource.Color,AmbientLightColor=Colors.White,
            AmbientLightEnergy=.7f,TonemapMode=Godot.Environment.ToneMapper.Linear
        };
        // The game defaults to 0.8x 3D rendering. Comparing an upscaled blue
        // coverage mask with a color-difference image misclassifies blended
        // coastline edge pixels. Use native-resolution, non-MSAA readback.
        var viewport=new SubViewport{Size=new Vector2I(Resolution,Resolution),OwnWorld3D=true,
            Scaling3DScale=1f,Msaa3D=Viewport.Msaa.Disabled,UseDebanding=false,
            RenderTargetUpdateMode=SubViewport.UpdateMode.Always};
        host.AddChild(viewport);
        try
        {
            viewport.AddChild(new WorldEnvironment{Environment=environment});
            viewport.AddChild(new DirectionalLight3D{RotationDegrees=new Vector3(-55,-32,0),LightEnergy=1.1f});
            var ground=new MeshInstance3D{Mesh=bottom,Position=new Vector3(0,-1.8f,0),
                RotationDegrees=new Vector3(0,0,-12)};
            var ocean=new MeshInstance3D{Mesh=plane,ExtraCullMargin=5,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off};
            viewport.AddChild(ground);viewport.AddChild(ocean);
            var camera=new Camera3D{Projection=Camera3D.ProjectionType.Orthogonal,Size=60,Far=200,Current=true,
                Position=new Vector3(0,55,0)};
            viewport.AddChild(camera);camera.LookAt(Vector3.Zero,Vector3.Forward);
            async Task<Image> Capture()
            {
                for(int i=0;i<3;i++)
                    await host.ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                return viewport.GetTexture().GetImage();
            }
            // Independent opaque-ground reference. Establish which pixels
            // should be dry analytically, not by thresholding the very shader
            // we are trying to test. Keep the blue mask as a second check.
            ocean.Visible=false;
            using var bareGround=await Capture();
            ocean.Visible=true;
            using var withFoam=await Capture();
            coast.SetShaderParameter("coast_foam_strength",0f);
            using var withoutFoam=await Capture();
            coast.SetShaderParameter("coast_foam_debug",true);
            using var mask=await Capture();
            coast.SetShaderParameter("coast_foam_debug",false);
            coast.SetShaderParameter("coast_foam_strength",1f);
            coast.SetShaderParameter("ocean_time_override",2.3f);
            using var nextWave=await Capture();
            int water=0,land=0,changed=0,animated=0,dryChanged=0,maskMismatch=0,edgePixels=0;
            float largestDryDelta=0;
            Vector3 groundNormal=ground.GlobalTransform.Basis.Y.Normalized();
            // At 60m / 192px, the slope changes height by about 0.066m per
            // pixel. Exclude only the analytic ~1.5-pixel raster boundary.
            const float edgeTolerance=.10f;
            for(int y=0;y<Resolution;y++)for(int x=0;x<Resolution;x++)
            {
                var rayOrigin=camera.ProjectRayOrigin(new Vector2(x+.5f,y+.5f));
                var offset=rayOrigin-ground.GlobalPosition;
                float groundY=ground.GlobalPosition.Y-
                    (groundNormal.X*offset.X+groundNormal.Z*offset.Z)/groundNormal.Y;
                bool maskWet=WaterMask(mask.GetPixel(x,y));
                var foamOn=withFoam.GetPixel(x,y);var foamOff=withoutFoam.GetPixel(x,y);
                float foamDelta=Difference(foamOn,foamOff);
                if(groundY < -edgeTolerance)
                {
                    water++;if(!maskWet)maskMismatch++;
                    if(foamDelta>.025f)changed++;
                    if(Difference(foamOn,nextWave.GetPixel(x,y))>.025f)animated++;
                }
                else if(groundY > edgeTolerance)
                {
                    land++;if(maskWet)maskMismatch++;
                    var bare=bareGround.GetPixel(x,y);
                    float delta=Math.Max(foamDelta,Math.Max(Difference(foamOn,bare),Difference(foamOff,bare)));
                    largestDryDelta=Math.Max(largestDryDelta,delta);
                    if(delta>.025f)dryChanged++;
                }
                else edgePixels++;
            }
            GD.Print($"OCEAN_SHORE_DIAGNOSTICS water={water},land={land},changed={changed},animated={animated},dry_changed={dryChanged},dry_max={largestDryDelta},mask_mismatch={maskMismatch},raster_edge={edgePixels}");
            require(water>5000&&land>2000,"Coast fixture did not show both the seabed/shore and the ocean.");
            require(edgePixels<=Resolution*4,"Dry-ground regression excluded more than the expected raster boundary.");
            require(maskMismatch<=16,$"Rendered coverage differs from the analytic shore: {maskMismatch} interior pixels.");
            require(changed>water/30&&animated>water/30,
                $"No visible animated surf in production shader: foam={changed}, animated={animated}, water={water}.");
            require(dryChanged<=16,$"Ocean or foam changed dry opaque terrain: {dryChanged} pixels, largest delta {largestDryDelta}.");

            // A change in a solid blue coverage mask cannot be explained by
            // just normals, lighting or color animation: waves really move the
            // water/terrain intersection. Recenter on the same 2m grid.
            coast.SetShaderParameter("coast_foam_debug",true);
            coast.SetShaderParameter("wave_height",1f);
            coast.SetShaderParameter("ocean_time_override",0f);
            using var swell0=await Capture();
            coast.SetShaderParameter("ocean_time_override",2.3f);
            using var swell1=await Capture();
            ocean.Position=new Vector3(2,0,-2);
            using var recentered=await Capture();
            int movingEdge=0,recenteredEdge=0;
            for(int y=0;y<Resolution;y++)for(int x=0;x<Resolution;x++)
            {
                if(WaterMask(swell0.GetPixel(x,y))!=WaterMask(swell1.GetPixel(x,y)))movingEdge++;
                if(WaterMask(swell1.GetPixel(x,y))!=WaterMask(recentered.GetPixel(x,y)))recenteredEdge++;
            }
            require(movingEdge>30,$"Vertex waves did not move the waterline ({movingEdge} pixels).");
            require(recenteredEdge<=16,$"Snapping ocean origin introduced a visible wave jump ({recenteredEdge} pixels).");
            ocean.Position=Vector3.Zero;

            // Actual ocean material must honor the canonical cave mask even
            // with the wave surface enabled. Slot zero covers the positive
            // X/Z cell; its ground samples are safely above sea level.
            using var heights=Image.CreateEmpty(8,8,false,Image.Format.Rf);
            heights.Fill(new Color(4,0,0));
            using var lookup=Image.CreateEmpty(2,1,false,Image.Format.Rgbaf);
            lookup.Fill(Colors.Transparent);lookup.SetPixel(0,0,new Color(0,0,0,1));
            using var heightTexture=ImageTexture.CreateFromImage(heights);
            using var lookupTexture=ImageTexture.CreateFromImage(lookup);
            coast.SetShaderParameter("cave_ground_height",heightTexture);
            coast.SetShaderParameter("cave_ground_lookup",lookupTexture);
            coast.SetShaderParameter("cave_ground_lookup_size",2);
            using var excluded=await Capture();
            int removed=0,retained=0,added=0;
            for(int y=0;y<Resolution;y++)for(int x=0;x<Resolution;x++)
            {
                bool before=WaterMask(swell1.GetPixel(x,y)),after=WaterMask(excluded.GetPixel(x,y));
                if(before&&!after)removed++;if(before&&after)retained++;if(!before&&after)added++;
            }
            require(removed>2000&&retained>2000&&added<=16,
                $"Wave geometry bypassed cave exclusions: removed={removed}, retained={retained}, added={added}.");
            coast.SetShaderParameter("cave_ground_lookup_size",0);
            coast.SetShaderParameter("coast_foam_debug",false);

            // No opaque ground: the clear depth buffer is deep ocean, never
            // a fake shoreline. Disable whitecaps to isolate the depth path.
            ground.Visible=false;
            coast.SetShaderParameter("wave_height",0f);
            coast.SetShaderParameter("coast_foam_strength",1f);
            using var clearOn=await Capture();
            coast.SetShaderParameter("coast_foam_strength",0f);
            using var clearOff=await Capture();
            int falseSurf=0;
            for(int y=0;y<Resolution;y++)for(int x=0;x<Resolution;x++)
                if(Difference(clearOn.GetPixel(x,y),clearOff.GetPixel(x,y))>.025f)falseSurf++;
            require(falseSurf<=16,"Clear depth generated false surf in open ocean.");

            // Compile and draw the depth-free fallback, not just inspect source.
            plane.Material=open;
            open.SetShaderParameter("wave_height",1f);
            open.SetShaderParameter("ocean_time_override",0f);
            using var open0=await Capture();
            open.SetShaderParameter("ocean_time_override",2.3f);
            using var open1=await Capture();
            int openAnimated=0;
            for(int y=0;y<Resolution;y++)for(int x=0;x<Resolution;x++)
                if(Difference(open0.GetPixel(x,y),open1.GetPixel(x,y))>.01f)openAnimated++;
            require(openAnimated>500,"Depth-free ocean shader did not render animated waves.");
            return new D
            {
                ["renderer"]=RenderingServer.GetCurrentRenderingMethod(),["water_pixels"]=water,
                ["dry_pixels"]=land,["surf_pixels"]=changed,["animated_surf_pixels"]=animated,
                ["changed_dry_pixels"]=dryChanged,["largest_dry_delta"]=largestDryDelta,
                ["analytic_mask_mismatch_pixels"]=maskMismatch,["raster_edge_pixels"]=edgePixels,
                ["moving_waterline_pixels"]=movingEdge,
                ["recentered_waterline_pixels"]=recenteredEdge,["excluded_cave_pixels"]=removed,
                ["clear_depth_false_surf_pixels"]=falseSurf,["opaque_animated_pixels"]=openAnimated,
                ["mesh_vertices"]=(ChunkTerrain.OceanGridIntervals+1)*(ChunkTerrain.OceanGridIntervals+1),
                ["mesh_triangles"]=ChunkTerrain.OceanGridIntervals*ChunkTerrain.OceanGridIntervals*2,
                ["scope"]="Deterministic rendered slope, shore, depth clear, geometry recenter, cave exclusion and opaque fallback. Not a full-world art review or hardware GPU benchmark."
            };
        }
        finally
        {
            // Release node-owned references before disposing the fixture's
            // unique material/mesh wrappers. Never dispose the saved world.
            viewport.Free();
            plane.Material=null;
            cheapPlane.Material=null;
            bottom.Material=null;
            coast.Shader=null;
            open.Shader=null;
        }
    }
}
