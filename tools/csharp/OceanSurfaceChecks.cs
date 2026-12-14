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

    private static void CheckShorePlanner(Action<bool,string> require)
    {
        ShorelineFieldChecks.Run(require);
        // Exercise the exact planner used by the live streamed ocean.
        var plan=new OceanShorePlan();
        static float? Slope(Vector2 p)=>-1.8f-p.X*.21255656f;
        plan.Rebuild(Vector2.Zero,0,Slope,_=>false);
        require(plan.Count>=3&&plan.Count<=OceanShorePlan.MaximumSegments&&
            plan.Samples<=OceanShorePlan.GridSide*OceanShorePlan.GridSide+
                (OceanShorePlan.GridSide-1)*(OceanShorePlan.GridSide-1)*9,
            "Nearshore contour plan escaped its fixed segment/sample bounds.");
        foreach(var anchor in plan.Anchors)
            require(anchor.Shoreward.Dot(Vector2.Left)>=.7070f&&Math.Abs(Slope(anchor.Position)!.Value+1.25f)<.02f,
                "Breaker anchor did not follow the shallow contour toward land.");
        plan.Rebuild(Vector2.Zero,0,Slope,p=>Math.Abs(p.Y)<64);
        require(plan.Count==0,"Cave-excluded contour emitted breakers.");
        plan.Rebuild(Vector2.Zero,0,_=>-15,_=>false);
        require(plan.Count==0,"Deep open ocean emitted shoreline breakers.");
        plan.Rebuild(Vector2.Zero,0,_=>3,_=>false);
        require(plan.Count==0,"Dry land emitted shoreline breakers.");
        plan.Rebuild(Vector2.Zero,0,_=>null,_=>false);
        require(plan.Count==0,"Unpublished terrain emitted shoreline breakers.");
        require(OceanShoreRenderer.MaxSheetTriangles==40960&&OceanShoreRenderer.MaxSprayTriangles==2048,
            "Breaker/spray geometry exceeded its fixed visual budget.");
        // Exact triangular interpolation on a nonplanar quad is not the
        // same as bilinear interpolation. Shore effects must use the actual
        // published surface rather than invent a smoother seabed.
        var topology=new TerrainRingTopology();
        var grid=topology.Get(1,false,TerrainRingLayout.Mask.None);
        var patch=new TerrainRingLayout.Patch(new Vector3I(-1,0,0),4,TerrainRingLayout.Mask.None);
        using var arrays=new Godot.Collections.Array();
        var data=new TerrainRingMeshGeometry.Data(patch,grid,arrays,Array.Empty<byte>(),0,0,0,Array.Empty<byte>(),0)
        {
            Products=new TerrainVertexProducts(new[]{new Vector3(0,0,0),new Vector3(4,2,0),
                new Vector3(0,4,4),new Vector3(4,10,4)},
                Array.Empty<Vector3>(),Array.Empty<Color>(),Array.Empty<Vector2>(),Array.Empty<Vector2>(),
                Array.Empty<float>(),Array.Empty<float>(),Array.Empty<float>(),Array.Empty<float>())
        };
        require(OceanShorePlan.TryHeight(data,new Vector2(-3,1),out float lower)&&Math.Abs(lower-1.5f)<.0001f&&
            OceanShorePlan.TryHeight(data,new Vector2(-1,3),out float upper)&&Math.Abs(upper-6.5f)<.0001f&&
            !OceanShorePlan.TryHeight(data,new Vector2(0,2),out _),
            "Shore planner did not follow the exact published ground triangles or tile bounds.");
    }

    internal static async Task<D> Run(Node host,Action<bool,string> require,string phase="all")
    {
        require(DisplayServer.GetName()!="headless","Ocean surface check needs rendered pixels.");
        if(phase is not ("all" or "coverage" or "refraction" or "breakers" or "appearance" or "shoreline"))
            throw new ArgumentException("Unknown ocean surface phase: "+phase);
        // The atmospheric and terrain-aware shore fixtures do not require
        // the synthetic optical fixture. Do not retain its textures or scene
        // while loading their larger production shader sets.
        var result=phase is "appearance" or "shoreline"?new D():await RunFixture(host,require,phase);
        if(phase is "all" or "appearance")
            result["production_sky_water"]=await OceanAppearanceChecks.Run(host,require);
        if(phase is "all" or "shoreline")
            result["terrain_aware_shore"]=await ShorelineRenderedChecks.Run(host,require);
        return result;
    }

    private static async Task<D> RunFixture(Node host,Action<bool,string> require,string phase)
    {
        CheckShorePlanner(require);
        using var coastShader=GD.Load<Shader>("res://shaders/coastal_ocean.gdshader");
        using var openShader=GD.Load<Shader>("res://shaders/ocean.gdshader");
        using var coast=new ShaderMaterial{Shader=coastShader};
        using var open=new ShaderMaterial{Shader=openShader};
        VerifySavedWorld(coast,require);
        require(ChunkTerrain.UseOceanRefraction(2,false)&&ChunkTerrain.UseOceanRefraction(30,true)&&
            !ChunkTerrain.UseOceanRefraction(30,false)&&!ChunkTerrain.UseOceanRefraction(82,true)&&
            !ChunkTerrain.UseOceanRefraction(-4,true),
            "Ocean refraction altitude hysteresis admitted distant/underground rendering.");
        require(ChunkTerrain.UseOpaqueFarOcean(21850,false)&&ChunkTerrain.UseOpaqueFarOcean(3900,true)&&
            !ChunkTerrain.UseOpaqueFarOcean(3900,false)&&!ChunkTerrain.UseOpaqueFarOcean(3599,true)&&
            !ChunkTerrain.UseOpaqueFarOcean(300,false)&&!ChunkTerrain.UseOpaqueFarOcean(float.NaN,true),
            "Opaque aerial ocean did not respect the coastal depth fade and altitude hysteresis.");
        require(ChunkTerrain.OceanIntervalsForAltitude(2,0)==256&&ChunkTerrain.OceanIntervalsForAltitude(35,256)==256&&
            ChunkTerrain.OceanIntervalsForAltitude(35,128)==128&&ChunkTerrain.OceanIntervalsForAltitude(135,256)==128&&
            ChunkTerrain.OceanIntervalsForAltitude(338,128)==128&&ChunkTerrain.OceanIntervalsForAltitude(260,0)==128&&
            ChunkTerrain.OceanIntervalsForAltitude(910,128)==0&&ChunkTerrain.OceanIntervalsForAltitude(850,0)==0,
            "Near-player ocean mesh tier/altitude hysteresis failed.");
        var coastDetail=ChunkTerrain.BindOceanDetail(coast);
        foreach(string name in new[]{"swell","wind","chop"})
        {
            var spectrum=coast.GetShaderParameter("ocean_spectral_"+name).AsGodotObject() as Texture2D;
            require(spectrum is not null&&spectrum.GetWidth()==512&&spectrum.GetHeight()==512,
                "Directional spectral cascade missing: "+name);
            using var image=spectrum!.GetImage();
            require(image.HasMipmaps(),"Spectral cascade has no filtered coverage mip chain: "+name);
            image.ClearMipmaps();
            image.Convert(Image.Format.Rgba8);
            byte[] channels=image.GetData();
            int positive=0;double coverageSum=0;
            for(int j=3;j<channels.Length;j+=4)
            {
                if(channels[j]>6)positive++;
                coverageSum+=channels[j]/255.0;
            }
            int texels=image.GetWidth()*image.GetHeight();
            require(positive>0&&positive<texels*.14&&coverageSum/texels<.055,
                "Baked whitecap source still contains broad, weak coverage: "+name);
        }
        var openDetail=ChunkTerrain.BindOceanDetail(open);
        require(coastDetail is not null&&openDetail==coastDetail,
            "Ocean shaders did not share the imported packed detail texture.");
        using(var image=coastDetail!.GetImage())
        {
            require(image.GetWidth()==512&&image.GetHeight()==512&&image.HasMipmaps(),
                "Ocean detail texture lost its bounded size or mip filtering.");
            double foam=0,foamSquared=0,red=0,redSquared=0,green=0,greenSquared=0,macro=0,macroSquared=0;
            int count=0;
            for(int y=0;y<image.GetHeight();y+=4)for(int x=0;x<image.GetWidth();x+=4)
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
                "Packed foam coverage or wave-group variation is missing.");
            double adjacentEnergy=0,seamEnergy=0;
            int gradientSamples=0;
            for(int y=0;y<512;y++)for(int x=0;x<512;x++)
            {
                var a=image.GetPixel(x,y);var b=image.GetPixel((x+1)%512,y);var c=image.GetPixel(x,(y+1)%512);
                adjacentEnergy+=Math.Pow(a.R-b.R,2)+Math.Pow(a.G-b.G,2)+Math.Pow(a.R-c.R,2)+Math.Pow(a.G-c.G,2);
                gradientSamples+=4;
                if(x==511)seamEnergy+=Math.Pow(a.R-b.R,2)+Math.Pow(a.G-b.G,2);
                if(y==511)seamEnergy+=Math.Pow(a.R-c.R,2)+Math.Pow(a.G-c.G,2);
            }
            double adjacentRms=Math.Sqrt(adjacentEnergy/gradientSamples);
            double seamRms=Math.Sqrt(seamEnergy/(512*4));
            require(adjacentRms<.06&&seamRms<adjacentRms*1.65,
                $"Ocean slopes contain pixel-scale noise or a wrapping seam: texel={adjacentRms},seam={seamRms}.");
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
        require(ChunkTerrain.ConfigureOceanGrid(cheapPlane,true)&&
            cheapPlane.SubdivideWidth==ChunkTerrain.OceanGridIntervals-1&&
            cheapPlane.SubdivideDepth==ChunkTerrain.OceanGridIntervals-1&&
            !ChunkTerrain.ConfigureOceanGrid(cheapPlane,true),
            "Returning to the shore did not restore the dense wave grid exactly once.");
        require(ChunkTerrain.ConfigureOceanGrid(cheapPlane,false)&&
            !ChunkTerrain.ConfigureOceanGrid(cheapPlane,false),
            "Aerial grid transition rebuilt an unchanged mesh or retained subdivisions.");
        using(var flatArrays=cheapPlane.GetMeshArrays())
            require(flatArrays[(int)Mesh.ArrayType.Index].AsInt32Array().Length==6,
                "Aerial water must contain exactly two triangles.");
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
        // Godot 4.6 Mobile chooses a different tonemap/render-pass path
        // when a visible material reads the depth buffer. A hidden ocean
        // must not switch that path in a pixel-exact A/B comparison.
        // This independent reference shader declares a real depth read
        // but discards every fragment under its fixed runtime uniform.
        // It cannot write color or depth, even where the ground is absent.
        using var referenceDepthShader=new Shader{Code="""
            shader_type spatial;
            render_mode unshaded,depth_draw_never,cull_disabled;
            uniform sampler2D reference_depth : hint_depth_texture,filter_nearest,repeat_disable;
            uniform bool suppress_fragments=true;
            void fragment(){
                if(suppress_fragments)discard;
                float raw_depth=textureLod(reference_depth,SCREEN_UV,0.0).r;
                ALBEDO=vec3(raw_depth);
                ALPHA=raw_depth;
            }
            """};
        using var referenceDepthMaterial=new ShaderMaterial{Shader=referenceDepthShader};
        referenceDepthMaterial.SetShaderParameter("suppress_fragments",true);
        using var referenceDepthPlane=new PlaneMesh{Size=Vector2.One*4,Material=referenceDepthMaterial};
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
            // Keep the same depth-copy/separate post-process pipeline
            // across all five Mobile captures, including bare ground.
            // Forward+ and Compatibility keep their existing fixture.
            bool mobile=RenderingServer.GetCurrentRenderingMethod()=="mobile";
            MeshInstance3D? depthReference=null;
            if(mobile&&(phase is "all" or "coverage"))
            {
                depthReference=new MeshInstance3D{Mesh=referenceDepthPlane,
                    Position=new Vector3(0,4,0),CastShadow=GeometryInstance3D.ShadowCastingSetting.Off};
                viewport.AddChild(depthReference);
            }
            var camera=new Camera3D{Projection=Camera3D.ProjectionType.Orthogonal,Size=60,Far=200,Current=true,
                Position=new Vector3(0,55,0)};
            viewport.AddChild(camera);camera.LookAt(Vector3.Zero,Vector3.Forward);
            async Task<Image> Capture()
            {
                for(int i=0;i<3;i++)
                    await host.ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                return viewport.GetTexture().GetImage();
            }
            string renderer=RenderingServer.GetCurrentRenderingMethod().ToString();
            string captures=ProjectSettings.GlobalizePath("res://.godot/ocean_captures");
            System.IO.Directory.CreateDirectory(captures);
            string SaveCapture(Image image,string view)
            {
                string path=System.IO.Path.Combine(captures,renderer+"-"+view+".png");
                require(image.SavePng(path)==Error.Ok,"Could not retain rendered ocean evidence: "+view);
                return System.IO.Path.GetFileName(path);
            }
            Rid viewportRid=viewport.GetViewportRid();
            RenderingServer.ViewportSetMeasureRenderTime(viewportRid,true);
            async Task<D> Timings(bool visible)
            {
                ocean.Visible=visible;
                // Warm the changed draw state, then record six consecutive
                // completed frames. Software timings are evidence only.
                for(int i=0;i<3;i++)await host.ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                var gpu=new double[6];var cpu=new double[6];
                for(int i=0;i<gpu.Length;i++)
                {
                    await host.ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                    gpu[i]=RenderingServer.ViewportGetMeasuredRenderTimeGpu(viewportRid);
                    cpu[i]=RenderingServer.ViewportGetMeasuredRenderTimeCpu(viewportRid);
                }
                Array.Sort(gpu);Array.Sort(cpu);
                return new D{["gpu_median_ms"]=(gpu[2]+gpu[3])*.5,["cpu_median_ms"]=(cpu[2]+cpu[3])*.5,
                    ["gpu_max_ms"]=gpu[^1],["cpu_max_ms"]=cpu[^1],["samples"]=gpu.Length};
            }
            Vector3 groundNormal=ground.GlobalTransform.Basis.Y.Normalized();

            async Task<D> CheckCoverageAndSwells()
            {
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
                // Repeat the independent bare reference after the ocean has
                // drawn several passes. Detect stale targets or reference
                // instability rather than attributing those to surf.
                ocean.Visible=false;
                using var bareGroundAgain=await Capture();
                ocean.Visible=true;
                int unstableReference=0;
                for(int y=0;y<Resolution;y++)for(int x=0;x<Resolution;x++)
                    if(Difference(bareGround.GetPixel(x,y),bareGroundAgain.GetPixel(x,y))>.025f)unstableReference++;
                require(unstableReference<=16,$"Bare-ground depth-path reference is unstable: {unstableReference} pixels.");
                int water=0,land=0,changed=0,animated=0,dryChanged=0,maskMismatch=0,edgePixels=0;
                float largestDryDelta=0;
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
                // The extra reference is needed only for the opaque-ground A/B.
                // Remove it before profiling water-off and the depth-free ocean;
                // those measurements must not include an artificial depth copy.
                depthReference?.Free();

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

                // The original coverage fixture deliberately uses native pixels
                // and a small orthographic view. Also exercise the real 0.8x
                // game scale and perspective views that exposed the art defects.
                // These images are actual shader output, not concept art.
                plane.Material=coast;plane.Size=Vector2.One*2048;
                coast.SetShaderParameter("ocean_span",2048f);
                coast.SetShaderParameter("wave_height",1f);
                coast.SetShaderParameter("coast_foam_strength",.9f);
                coast.SetShaderParameter("ocean_time_override",1.4f);
                viewport.Size=new Vector2I(512,288);
                viewport.Scaling3DScale=.8f;
                camera.Far=750;
                ground.Visible=true;
                camera.Projection=Camera3D.ProjectionType.Perspective;
                camera.Fov=72;
                camera.Position=new Vector3(-10.5f,2.2f,0);
                camera.LookAt(new Vector3(22,0,0),Vector3.Up);
                using var shore=await Capture();
                string shoreFile=SaveCapture(shore,"shore-eye-height");
                using var shoreBase=await Timings(false);
                using var shoreWater=await Timings(true);
                camera.Position=new Vector3(-45,82,0);
                camera.LookAt(new Vector3(52,0,0),Vector3.Up);
                using var aerial=await Capture();
                string aerialFile=SaveCapture(aerial,"aerial-coast");
                using var aerialBase=await Timings(false);
                using var aerialWater=await Timings(true);
                RenderingServer.ViewportSetMeasureRenderTime(viewportRid,false);

                // At 300m geometry is flat. Wind detail must remain subordinate
                // to continuous animated swell normals, without a tiled lattice.
                ground.Visible=false;
                camera.Projection=Camera3D.ProjectionType.Orthogonal;
                camera.Size=160;
                camera.Position=new Vector3(0,300,0);
                camera.LookAt(Vector3.Zero,Vector3.Forward);
                using var aerialDetail=await Capture();
                string farFile=SaveCapture(aerialDetail,"high-altitude-open");
                // Isolate the actual rendered contribution of offshore foam,
                // not an albedo guess based on the total bright sky reflection.
                coast.SetShaderParameter("ocean_whitecaps_enabled",false);
                using var noWhitecaps=await Capture();
                coast.SetShaderParameter("ocean_whitecaps_enabled",true);
                int capPixels=0,capSamples=0;
                for(int y=8;y<aerialDetail.GetHeight()-8;y+=2)for(int x=8;x<aerialDetail.GetWidth()-8;x+=2)
                {
                    var cap=aerialDetail.GetPixel(x,y);var clear=noWhitecaps.GetPixel(x,y);
                    float bright=(cap.R+cap.G+cap.B-clear.R-clear.G-clear.B)/3f;
                    if(bright>.012f)capPixels++;
                    capSamples++;
                }
                GD.Print($"OCEAN_WHITECAP_COVERAGE {capPixels}/{capSamples}");
                SaveCapture(noWhitecaps,"high-altitude-without-whitecaps");
                // Freeze time and move the actual presentation mesh. The
                // coverage debug view isolates foam from specular/reflection.
                coast.SetShaderParameter("ocean_debug_foam",true);
                using var foamBefore=await Capture();
                var oldOceanPosition=ocean.Position;
                ocean.Position+=new Vector3(2,0,-2);
                using var foamAfter=await Capture();
                ocean.Position=oldOceanPosition;
                coast.SetShaderParameter("ocean_debug_foam",false);
                double foamError=0;int foamCount=0;
                for(int y=12;y<foamBefore.GetHeight()-12;y+=3)for(int x=12;x<foamBefore.GetWidth()-12;x+=3){
                    foamError+=Math.Abs(foamBefore.GetPixel(x,y).R-foamAfter.GetPixel(x,y).R);foamCount++;
                }
                double meanFoamError=foamError/Math.Max(1,foamCount);
                GD.Print($"OCEAN_FOAM_RECENTER_MAE {meanFoamError:F6}");
                require(meanFoamError<.035,$"Frozen-time foam shifts with the mesh origin: {meanFoamError:F6}.");
                require(capPixels>0&&capPixels<capSamples*.28,
                    $"Offshore whitewater is absent or spreads over too much of the surface: {capPixels}/{capSamples}.");
                // Apply the same native image gate to the evolving FFT.
                using(var evolution=new OceanSpectrumPlayback())
                {
                    try
                    {
                        evolution.Seek(1.4);evolution.Attach(coast);
                        using var liveCaps=await Capture();
                        coast.SetShaderParameter("ocean_whitecaps_enabled",false);
                        using var liveClear=await Capture();
                        coast.SetShaderParameter("ocean_whitecaps_enabled",true);
                        int livePixels=0;
                        for(int y=8;y<liveCaps.GetHeight()-8;y+=2)for(int x=8;x<liveCaps.GetWidth()-8;x+=2)
                        {
                            var cap=liveCaps.GetPixel(x,y);var clear=liveClear.GetPixel(x,y);
                            if((cap.R+cap.G+cap.B-clear.R-clear.G-clear.B)/3f>.012f)livePixels++;
                        }
                        SaveCapture(liveCaps,"fft-high-altitude-open");
                        SaveCapture(liveClear,"fft-high-altitude-without-whitecaps");
                        GD.Print($"OCEAN_FFT_WHITECAP_COVERAGE {livePixels}/{capSamples}");
                        require(livePixels>0&&livePixels<capSamples*.28,
                            $"FFT offshore foam is absent or excessive: {livePixels}/{capSamples}.");
                        evolution.Seek(2.15);
                        using var next=await Capture();
                        int moving=0;
                        for(int y=8;y<next.GetHeight()-8;y+=2)for(int x=8;x<next.GetWidth()-8;x+=2)
                            if(Difference(liveCaps.GetPixel(x,y),next.GetPixel(x,y))>.003f)moving++;
                        require(moving>capSamples/20,"The rendered FFT snapshot did not evolve.");
                    }
                    finally
                    {
                        coast.SetShaderParameter("ocean_whitecaps_enabled",true);
                        ChunkTerrain.BindOceanSpectrum(coast);
                    }
                }
                coast.SetShaderParameter("ocean_detail_enabled",false);
                using var aerialFlat=await Capture();
                coast.SetShaderParameter("ocean_detail_enabled",true);
                int detailPixels=0,detailSamples=0,repeated=0,repeatSamples=0;
                int width=aerialDetail.GetWidth(),height=aerialDetail.GetHeight();
                int shift=Mathf.RoundToInt(23.9f/160f*height);
                for(int y=8;y<height-8;y+=2)for(int x=8;x<width-8;x+=2)
                {
                    var pixel=aerialDetail.GetPixel(x,y);
                    if(Difference(pixel,aerialFlat.GetPixel(x,y))>.008f)detailPixels++;
                    detailSamples++;
                    if(x+shift<width-8)
                    {
                        if(Difference(pixel,aerialDetail.GetPixel(x+shift,y))<=.008f)repeated++;
                        repeatSamples++;
                    }
                }
                require(detailPixels>detailSamples/100,
                    $"Aerial ocean lost visible detail at the real rendering scale: {detailPixels}/{detailSamples}.");
                GD.Print($"OCEAN_AERIAL_DIAGNOSTICS detail={detailPixels}/{detailSamples},similar_at_primary_period={repeated}/{repeatSamples}");
                coast.SetShaderParameter("ocean_detail_enabled",false);
                coast.SetShaderParameter("ocean_time_override",4.8f);
                using var farSwellNext=await Capture();
                int farSwellAnimated=0,farSwellSamples=0;
                for(int y=8;y<height-8;y+=2)for(int x=8;x<width-8;x+=2)
                {
                    if(Difference(aerialFlat.GetPixel(x,y),farSwellNext.GetPixel(x,y))>.003f)farSwellAnimated++;
                    farSwellSamples++;
                }
                require(farSwellAnimated>farSwellSamples/6,
                    $"Ocean beyond the geometry fade lost resolved moving swells: {farSwellAnimated}/{farSwellSamples}.");
                coast.SetShaderParameter("ocean_detail_enabled",true);
                coast.SetShaderParameter("ocean_time_override",1.4f);
                return new D
                {
                    ["renderer"]=RenderingServer.GetCurrentRenderingMethod(),["water_pixels"]=water,
                    ["dry_pixels"]=land,["surf_pixels"]=changed,["animated_surf_pixels"]=animated,
                    ["changed_dry_pixels"]=dryChanged,["largest_dry_delta"]=largestDryDelta,
                    ["reference_instability_pixels"]=unstableReference,["mobile_depth_path_pinned"]=mobile,
                    ["analytic_mask_mismatch_pixels"]=maskMismatch,["raster_edge_pixels"]=edgePixels,
                    ["moving_waterline_pixels"]=movingEdge,
                    ["recentered_waterline_pixels"]=recenteredEdge,["excluded_cave_pixels"]=removed,
                    ["clear_depth_false_surf_pixels"]=falseSurf,["opaque_animated_pixels"]=openAnimated,
                    ["mesh_vertices"]=(ChunkTerrain.OceanGridIntervals+1)*(ChunkTerrain.OceanGridIntervals+1),
                    ["mesh_triangles"]=ChunkTerrain.OceanGridIntervals*ChunkTerrain.OceanGridIntervals*2,
                    ["detail_asset_sha256"]=Godot.FileAccess.GetSha256("res://materials/ocean_detail.png"),
                    ["detail_texture_bytes_with_mips"]=1398100,
                    ["far_swell_animated_samples"]=farSwellAnimated,["far_swell_total_samples"]=farSwellSamples,
                    ["aerial_visible_detail_samples"]=detailPixels,["aerial_total_samples"]=detailSamples,
                    ["aerial_similar_at_primary_tile_period"]=repeated,["aerial_period_samples"]=repeatSamples,
                    ["shore_capture"]=shoreFile,["aerial_capture"]=aerialFile,["high_altitude_capture"]=farFile,
                    ["shore_without_water"]=shoreBase,["shore_with_water"]=shoreWater,
                    ["aerial_without_water"]=aerialBase,["aerial_with_water"]=aerialWater,
                    ["scope"]="Native coverage and real-scale eye/aerial shader captures, with isolated viewport timings. Synthetic seabed and software renderer are not full-world art approval or hardware GPU performance evidence."
                };
            }

            async Task<D> CheckRefraction()
            {
                plane.Size=Vector2.One*2048;
                ocean.Position=Vector3.Zero;
                // Exercise the real screen-color variant using a visibly marked
                // opaque bed. A strength toggle isolates the refractive composite
                // from wave geometry, foam and lighting changes.
                var refractionMeasurements=new D();
                using var refractedShader=GD.Load<Shader>("res://shaders/coastal_ocean_refracted.gdshader");
                using var refracted=new ShaderMaterial{Shader=refractedShader};
                var detailTexture=ChunkTerrain.BindOceanDetail(refracted);
                require(detailTexture==coastDetail,"Refraction did not share the ocean detail map.");
                using var markedShader=new Shader{Code="""
                    shader_type spatial;
                    render_mode unshaded;
                    void fragment(){
                        vec2 p=UV*100.0;
                        float pattern=smoothstep(-.3,.3,sin(p.x*5.7+sin(p.y*1.3))+.65*sin(p.y*4.1));
                        ALBEDO=mix(vec3(.19,.10,.045),vec3(.72,.53,.28),pattern);
                    }
                    """};
                using var markedBed=new ShaderMaterial{Shader=markedShader};
                try
                {
                    bottom.Material=markedBed;
                    ground.Visible=true;
                    plane.Material=refracted;
                    viewport.Size=new Vector2I(Resolution,Resolution);
                    viewport.Scaling3DScale=1f;
                    camera.Projection=Camera3D.ProjectionType.Orthogonal;
                    camera.Size=60;camera.Far=200;
                    camera.Position=new Vector3(0,55,0);
                    camera.LookAt(Vector3.Zero,Vector3.Forward);
                    refracted.SetShaderParameter("ocean_span",2048f);
                    refracted.SetShaderParameter("wave_height",1f);
                    refracted.SetShaderParameter("wave_speed",1f);
                    refracted.SetShaderParameter("ocean_time_override",1.4f);
                    refracted.SetShaderParameter("coast_foam_strength",0f);
                    refracted.SetShaderParameter("coast_refraction_strength",0f);
                    using var noRefraction=await Capture();
                    refracted.SetShaderParameter("coast_refraction_strength",1f);
                    refracted.SetShaderParameter("coast_refractive_index",1f);
                    using var noBending=await Capture();
                    refracted.SetShaderParameter("coast_refractive_index",1.333f);
                    using var withRefraction=await Capture();
                    int refractionPixels=0,dryRefractionPixels=0,bendingPixels=0;
                    for(int y=0;y<Resolution;y++)for(int x=0;x<Resolution;x++)
                    {
                        var ray=camera.ProjectRayOrigin(new Vector2(x+.5f,y+.5f));
                        var offset=ray-ground.GlobalPosition;
                        float heightAt=ground.GlobalPosition.Y-
                            (groundNormal.X*offset.X+groundNormal.Z*offset.Z)/groundNormal.Y;
                        if(heightAt<-.18f&&Difference(noBending.GetPixel(x,y),withRefraction.GetPixel(x,y))>.012f)
                            bendingPixels++;
                        if(Difference(noRefraction.GetPixel(x,y),withRefraction.GetPixel(x,y))>.012f)
                        {
                            if(heightAt<-.18f)refractionPixels++;
                            // Beyond the maximum wave crest no water can cover land.
                            if(heightAt>1.3f)dryRefractionPixels++;
                        }
                    }
                    require(refractionPixels>100&&dryRefractionPixels<=16,
                        $"Refraction did not reveal a distorted submerged bed or changed dry land: wet={refractionPixels},dry={dryRefractionPixels}.");
                    require(bendingPixels>40,
                        $"Changing the refractive index did not visibly bend the marked seabed ({bendingPixels} pixels).");
                    string refractionFile=SaveCapture(withRefraction,"refraction-submerged-bed");
                    ground.Visible=false;
                    using var clearRefract=await Capture();
                    refracted.SetShaderParameter("coast_refraction_strength",0f);
                    using var clearUnrefract=await Capture();
                    int falseRefraction=0;
                    for(int y=0;y<Resolution;y++)for(int x=0;x<Resolution;x++)
                        if(Difference(clearRefract.GetPixel(x,y),clearUnrefract.GetPixel(x,y))>.012f)falseRefraction++;
                    require(falseRefraction<=16,"Clear depth caused false background refraction.");
                    refractionMeasurements["wet_changed_pixels"]=refractionPixels;
                    refractionMeasurements["index_bending_changed_pixels"]=bendingPixels;
                    refractionMeasurements["dry_changed_pixels"]=dryRefractionPixels;
                    refractionMeasurements["clear_depth_changed_pixels"]=falseRefraction;
                    refractionMeasurements["capture"]=refractionFile;
                }
                finally
                {
                    plane.Material=coast;
                    bottom.Material=sand;
                    refracted.Shader=null;
                    markedBed.Shader=null;
                }
                return refractionMeasurements;
            }

            async Task<D> CheckBreakers()
            {
                plane.Size=Vector2.One*2048;
                ocean.Position=Vector3.Zero;
                coast.SetShaderParameter("ocean_span",2048f);
                coast.SetShaderParameter("wave_speed",1f);
                coast.SetShaderParameter("ocean_detail_enabled",true);
                coast.SetShaderParameter("ocean_whitecaps_enabled",true);
                coast.SetShaderParameter("coast_foam_debug",false);
                coast.SetShaderParameter("cave_ground_lookup_size",0);
                // Render the actual instanced curling sheet and synchronized
                // spray at eye height, not a numerical or concept-art proxy.
                ground.Visible=true;plane.Material=coast;
                viewport.Size=new Vector2I(512,288);viewport.Scaling3DScale=.8f;
                camera.Projection=Camera3D.ProjectionType.Perspective;camera.Fov=72;camera.Far=750;
                camera.Position=new Vector3(-10.5f,2.2f,0);
                camera.LookAt(new Vector3(22,0,0),Vector3.Up);
                coast.SetShaderParameter("ocean_time_override",1.35f);
                coast.SetShaderParameter("wave_height",1f);
                coast.SetShaderParameter("coast_foam_strength",.9f);
                using var flatShore=await Capture();
                var effects=new OceanShoreRenderer(viewport,coast,true);
                var breakerMeasurements=new D();
                try
                {
                    var anchors=new[]{new OceanShorePlan.Anchor(new Vector2(-2.6f,-5.4f),Vector2.Left,7.3f,.9f,0),
                        new OceanShorePlan.Anchor(new Vector2(-2.6f,0),Vector2.Left,7.3f,.9f,0),
                        new OceanShorePlan.Anchor(new Vector2(-2.6f,5.4f),Vector2.Left,7.3f,.9f,0)};
                    effects.Publish(Vector2.Zero,anchors,0);
                    effects.SetTimeOverride(1.35f);
                    effects.SetSprayVisible(false);
                    require(effects.ActiveSegments==anchors.Length&&effects.ActiveSpraySprites==0,
                        "Breaker instance count or spray disable failed.");
                    using var curled=await Capture();
                    effects.SetSprayVisible(true);
                    require(effects.ActiveSpraySprites==anchors.Length*OceanShoreRenderer.DropletsPerSegment,
                        "Spray pool did not match the active breakers.");
                    using var sprayed=await Capture();
                    int sheetPixels=0,sprayPixels=0;
                    for(int y=0;y<sprayed.GetHeight();y++)for(int x=0;x<sprayed.GetWidth();x++)
                    {
                        if(Difference(flatShore.GetPixel(x,y),curled.GetPixel(x,y))>.018f)sheetPixels++;
                        if(Difference(curled.GetPixel(x,y),sprayed.GetPixel(x,y))>.018f)sprayPixels++;
                    }
                    require(sheetPixels>100&&sprayPixels>3,
                        $"Curl or spray did not contribute visible rendered pixels: sheet={sheetPixels}, spray={sprayPixels}.");
                    string curlFile=SaveCapture(curled,"curling-breaker");
                    string sprayFile=SaveCapture(sprayed,"breaking-wave-spray");
                    RenderingServer.ViewportSetMeasureRenderTime(viewportRid,true);
                    using var effectsTiming=await Timings(true);
                    RenderingServer.ViewportSetMeasureRenderTime(viewportRid,false);
                    breakerMeasurements["sheet_changed_pixels"]=sheetPixels;
                    breakerMeasurements["spray_changed_pixels"]=sprayPixels;
                    breakerMeasurements["sheet_capture"]=curlFile;
                    breakerMeasurements["spray_capture"]=sprayFile;
                    breakerMeasurements["with_breakers_and_spray"]=effectsTiming;
                    breakerMeasurements["max_sheet_triangles"]=OceanShoreRenderer.MaxSheetTriangles;
                    breakerMeasurements["max_spray_triangles"]=OceanShoreRenderer.MaxSprayTriangles;
                    effects.Hide();
                    require(effects.ActiveSegments==0&&effects.ActiveSpraySprites==0&&!effects.Root.Visible,
                        "Invalidated nearshore effects retained a live draw.");
                }
                finally{effects.Root.Free();}
                return breakerMeasurements;
            }

            // Each independently selectable phase uses the same production
            // shaders and fixture parameters. A fresh process releases
            // llvmpipe's native shader compiler allocations between phases.
            var result=phase is "all" or "coverage"?await CheckCoverageAndSwells():new D();
            if(phase is "all" or "refraction")result["refraction"]=await CheckRefraction();
            if(phase is "all" or "breakers")result["nearshore_breakers"]=await CheckBreakers();
            return result;
        }
        finally
        {
            // Release node-owned references before disposing the fixture's
            // unique material/mesh wrappers. Never dispose the saved world.
            viewport.Free();
            plane.Material=null;
            cheapPlane.Material=null;
            bottom.Material=null;
            referenceDepthPlane.Material=null;
            referenceDepthMaterial.Shader=null;
            coast.Shader=null;
            open.Shader=null;
        }
    }
}
