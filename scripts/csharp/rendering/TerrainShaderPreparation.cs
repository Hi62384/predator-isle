using Godot;
using System;
using System.Threading.Tasks;
using System.Threading;
using System.Runtime.CompilerServices;
using PredatorIsle.Caves;
using PredatorIsle.Terrain;
using GArray = Godot.Collections.Array;

namespace PredatorIsle.Rendering;

public static class TerrainShaderPreparation
{
    private sealed class PreparedMarker {}
    private static readonly ConditionalWeakTable<Shader,PreparedMarker> preparedEntranceShaders=new();
    internal static void MarkEntrancePrepared(Shader shader)
        =>preparedEntranceShaders.GetValue(shader,_=>new PreparedMarker());
    internal static bool IsEntrancePrepared(Shader shader)=>preparedEntranceShaders.TryGetValue(shader,out _);

    private static ImageTexture NeutralTexture(Image.Format format,int width=1)
    {
        using var image=Image.CreateEmpty(width,1,false,format);
        image.Fill(Colors.Transparent);
        return ImageTexture.CreateFromImage(image);
    }

    // A disabled uniform must still have the same sampler format it will
    // have when enabled. Otherwise a GL driver can JIT a new program when a
    // portal first installs its RF/RGBA32F/R8 texture instead of the engine's
    // default RGBA8 texture. All these one-pixel payloads are inert; the
    // original enable flags and mask semantics remain authoritative.
    internal static void BindStableTerrainSamplers(ShaderMaterial material,bool cavesEnabled)
    {
        if(DisplayServer.GetName()=="headless")return;
        var rgba=NeutralTexture(Image.Format.Rgbaf);
        var control=NeutralTexture(Image.Format.Rgba8);
        foreach(string name in new[]{"terrain_grid_payload","flight_coverage","middle_coverage","cavity_portals","alien_tissue_flow"})
            material.SetShaderParameter(name,rgba);
        material.SetShaderParameter("extension_payload",control);
        if(CaveSurfaceShader.IsSharedTerrain(material.Shader))
        {
            material.SetShaderParameter("cave_surface_payload",NeutralTexture(Image.Format.Rgbaf,1024));
            material.SetShaderParameter("cave_cut_mask",NeutralTexture(Image.Format.R8));
            if(cavesEnabled)
            {
                material.SetShaderParameter("cave_entry_colors",GD.Load<Resource>("res://materials/cave_colors.tres"));
                material.SetShaderParameter("cave_entry_normals",GD.Load<Resource>("res://materials/cave_normals.tres"));
            }
        }
    }

    internal static void BindStableOceanSamplers(ShaderMaterial material)
    {
        if(DisplayServer.GetName()=="headless")return;
        material.SetShaderParameter("cave_ground_height",NeutralTexture(Image.Format.Rf));
        material.SetShaderParameter("cave_ground_lookup",NeutralTexture(Image.Format.Rgbaf));
    }

    // Use the real texture Resources (including compressed formats and mip
    // chains), not 1x1 RGBA8 substitutes for array textures. Match the same
    // admission conditions as ChunkTerrain.SetupMaterials. The temporary
    // material holds the resources through preparation, and the startup
    // handoff pins only the banks, not an extra rendered mesh or viewport.
    private static Godot.Collections.Array<Resource> BindPreparationBanks(ShaderMaterial material,Resource settings)
    {
        var keep=new Godot.Collections.Array<Resource>();
        void Bind(string name,string file)
        {
            var resource=GD.Load<Resource>("res://materials/"+file);
            material.SetShaderParameter(name,resource);keep.Add(resource);
        }
        void Bank(string family){Bind(family+"_colors",family+"_colors.tres");Bind(family+"_normals",family+"_normals.tres");}
        bool Has(string family)=>settings.Get(family+"_coverage").AsDouble()>0;
        bool rocky=settings.Get("rocky_coast_enabled").AsBool(),beaches=settings.Get("beaches_enabled").AsBool();
        bool extended=Has("mountain")||rocky||beaches||Has("tropical")||Has("badlands");
        Bind("palette_color","palette_color_roughness.tres");Bind("palette_normal","palette_normals.tres");
        Bind("cliff_ambient_normals","cliff_ambient_normals.tres");Bind("grass_macro","grass_macro.res");Bind("meso_mask","meso_macro.res");
        if(extended)Bank("mountain");
        if(beaches)Bank("beach");
        if(Has("badlands")||Has("swamp"))Bank("swamp");
        if(Has("savanna")||extended)Bank("savanna");
        if(Has("forest"))Bank("forest");
        if(Has("jungle")||Has("forest")||Has("swamp")||extended)Bank("jungle");
        using var variants=new TerrainShaderVariants();
        int mask=variants.configured_mask(settings);
        if((mask>>8)!=0)
            foreach(string family in new[]{"mountain","savanna","jungle"})Bank(family);
        if((mask&((1<<11)|(1<<15)))!=0)Bind("biological_colors","biological_colors_v3.tres");
        return keep;
    }

    public static async Task<Shader> Prepare(SceneTree tree, Resource settings, CancellationToken cancellation = default,
        bool prepareInspectionLight=false)
    {
        cancellation.ThrowIfCancellationRequested();
        using var variants = new TerrainShaderVariants();
        var shader = CaveSurfaceShader.SharedTerrain(variants.select(GD.Load<Shader>("res://shaders/terrain_biomes.gdshader"), settings)!);
        if (DisplayServer.GetName() == "headless") return shader;
        ulong start = Time.GetTicksUsec();
        bool cachedBefore=ResourceLoader.HasCached("res://materials/terrain.tres");
        var caveConfiguration=GD.Load<Resource>("res://config/caves/cave_settings.tres");
        bool cavesEnabled=caveConfiguration.Get("enabled").AsBool();
        using var material=(ShaderMaterial)GD.Load<ShaderMaterial>("res://materials/terrain.tres").Duplicate();
        material.Shader=shader;
        var keepBanks=BindPreparationBanks(material,settings);
        using var keepBanksOwner=(GArray)keepBanks;
        BindStableTerrainSamplers(material,cavesEnabled);
        material.SetShaderParameter("extension_payload_enabled",false);
        material.SetShaderParameter("terrain_grid_enabled",false);
        material.SetShaderParameter("cave_surface_enabled",false);
        material.SetShaderParameter("cave_cut_enabled",false);
        material.SetShaderParameter("extension_active_mask", variants.configured_mask(settings) >> 8);
        // Use the saved appearance parameters for the ordinary startup draw.
        foreach(string name in new[]{"sand_tint","normal_strength","detail_distance","texture_blend_sharpness",
            "shore_width","shore_strength","slope_rock_start","slope_rock_end","grass_roughness_floor","grass_specular","grass_normal_scale"})
            material.SetShaderParameter(name,settings.Get(name));
        material.SetShaderParameter("tile_metres",settings.Get("texture_tile_metres"));
        var ringSettings=GD.Load<TerrainRingSettings>("res://config/world/terrain_rings.tres");
        material.SetShaderParameter("terrain_shader_quality",ringSettings.shader_detail_quality);
        double detailQuality=ringSettings.shader_detail_quality==0?.7:ringSettings.shader_detail_quality==1?1:ringSettings.shader_detail_quality==2?1.5:2;
        material.SetShaderParameter("detail_distance",Math.Max(32,settings.Get("detail_distance").AsDouble()*detailQuality));
        using var arrays = new GArray(); arrays.Resize((int)Mesh.ArrayType.Max);
        // Use the same row-major positions and clockwise winding as the
        // production ring topology. The previous quad faced DOWN, so the
        // above-ground camera could never exercise its fragment pipeline.
        var topology=new TerrainRingTopology().Get(1,false,TerrainRingLayout.Mask.None);
        arrays[(int)Mesh.ArrayType.Vertex] = new Vector3[] { Vector3.Zero, new(256, 0, 0), new(0, 0, 256), new(256, 0, 256) };
        arrays[(int)Mesh.ArrayType.Normal] = new[] { Vector3.Up, Vector3.Up, Vector3.Up, Vector3.Up };
        arrays[(int)Mesh.ArrayType.Color] = new[] { new Color(1, 0, 0, 0), new Color(1, 0, 0, 0), new Color(1, 0, 0, 0), new Color(1, 0, 0, 0) };
        arrays[(int)Mesh.ArrayType.TexUV] = new Vector2[4]; arrays[(int)Mesh.ArrayType.TexUV2] = new Vector2[4];
        arrays[(int)Mesh.ArrayType.Index] = topology.Indices.ToArray();
        Mesh.ArrayFormat flags = 0;
        int[] shifts = { (int)Mesh.ArrayFormat.FormatCustom0Shift, (int)Mesh.ArrayFormat.FormatCustom1Shift, (int)Mesh.ArrayFormat.FormatCustom2Shift, (int)Mesh.ArrayFormat.FormatCustom3Shift };
        for (int i = 0; i < 4; i++)
        {
            arrays[(int)Mesh.ArrayType.Custom0 + i] = new float[16];
            flags |= (Mesh.ArrayFormat)((ulong)Mesh.ArrayCustomFormat.RgbaFloat << shifts[i]);
        }
        using var mesh = new ArrayMesh(); mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays, flags: flags); mesh.SurfaceSetMaterial(0, material);
        // The ordinary packed mesh and the position-only shared GPU grid
        // have different native vertex formats. Prepare both using the exact
        // same shader Resource and page layout as production, rather than
        // assuming the first format compiles every graphics pipeline.
        var page=TerrainGpuGridPage.Create(arrays,2);
        using var pageImage=Image.CreateFromData(page.Rows,page.Rows*page.Bands,false,Image.Format.Rgbaf,page.Bytes);
        using var pageTexture=ImageTexture.CreateFromImage(pageImage);
        using var gridMaterial=(ShaderMaterial)material.Duplicate();
        gridMaterial.SetShaderParameter("terrain_grid_enabled",true);
        gridMaterial.SetShaderParameter("terrain_grid_payload",pageTexture);
        gridMaterial.SetShaderParameter("terrain_grid_rows",page.Rows);
        gridMaterial.SetShaderParameter("terrain_grid_scale",1f);
        gridMaterial.SetShaderParameter("terrain_grid_control_mask",page.ControlMask);
        gridMaterial.SetShaderParameter("terrain_grid_color_is_constant",page.HasConstantColor);
        gridMaterial.SetShaderParameter("terrain_grid_constant_color",page.ConstantColor);
        using var gridArrays=new GArray();gridArrays.Resize((int)Mesh.ArrayType.Max);
        gridArrays[(int)Mesh.ArrayType.Vertex]=arrays[(int)Mesh.ArrayType.Vertex];
        gridArrays[(int)Mesh.ArrayType.Index]=arrays[(int)Mesh.ArrayType.Index];
        using var gridMesh=new ArrayMesh();gridMesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,gridArrays);
        gridMesh.SurfaceSetMaterial(0,gridMaterial);
        // Keep the same actual cave palette as live cell publication. A
        // different sampler format defeats first-draw preparation on GL.
        var caveShader=cavesEnabled?GD.Load<Shader>("res://shaders/default_cave_rock.gdshader"):null;
        using var caveMaterial=new ShaderMaterial{Shader=caveShader};
        using var caveMesh=new ArrayMesh();
        using var caveArrays=new GArray();caveArrays.Resize((int)Mesh.ArrayType.Max);
        if(caveShader is not null)
        {
            var colors=GD.Load<Resource>("res://materials/cave_colors.tres");
            var normals=GD.Load<Resource>("res://materials/cave_normals.tres");
            caveMaterial.SetShaderParameter("cave_rock_colors",colors);
            caveMaterial.SetShaderParameter("cave_rock_normals",normals);
            keepBanks.Add(colors);keepBanks.Add(normals);
            caveArrays[(int)Mesh.ArrayType.Vertex]=arrays[(int)Mesh.ArrayType.Vertex];
            caveArrays[(int)Mesh.ArrayType.Normal]=arrays[(int)Mesh.ArrayType.Normal];
            caveArrays[(int)Mesh.ArrayType.Color]=arrays[(int)Mesh.ArrayType.Color];
            caveArrays[(int)Mesh.ArrayType.Index]=arrays[(int)Mesh.ArrayType.Index];
            caveMesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,caveArrays);
            caveMesh.SurfaceSetMaterial(0,caveMaterial);
        }
        using var skyMaterial=new ProceduralSkyMaterial
        {
            SkyTopColor=new Color(.18f,.42f,.68f),SkyHorizonColor=new Color(.72f,.85f,.93f),
            GroundBottomColor=new Color(.3f,.38f,.43f),GroundHorizonColor=new Color(.72f,.8f,.86f)
        };
        using var sky=new Sky{SkyMaterial=skyMaterial};
        // Match the actual game environment and the production lighting
        // passes, including sky and fog. Keep the warm-up render tiny.
        var viewport = new SubViewport { Size = new Vector2I(32, 32), OwnWorld3D = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Always };
        tree.Root.AddChild(viewport);
        using var environment=new Godot.Environment
        {
            BackgroundMode=Godot.Environment.BGMode.Sky,Sky=sky,
            AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color(.72f, .8f, .9f), AmbientLightEnergy = .45f,
            TonemapMode = Godot.Environment.ToneMapper.Filmic, FogEnabled = true, FogLightColor = new Color(.66f, .74f, .81f), FogDensity = .000035f,
            FogSkyAffect=0f
        };
        var stages=new Godot.Collections.Dictionary();
        bool caveRockPrepared=false,entrancePrepared=false;
        try
        {
            var preview=new MeshInstance3D { Mesh = mesh,Visible=false };viewport.AddChild(preview);
            viewport.AddChild(new DirectionalLight3D
            {
                Transform = new Transform3D(new Vector3(.88294756f, .36994863f, -.2890356f), new Vector3(0, .6156615f, .7880107f), new Vector3(.46947157f, -.6957722f, .5435968f), Vector3.Zero),
                LightColor = new Color(1, .94f, .82f), LightEnergy = 1.15f, ShadowEnabled = true, DirectionalShadowMaxDistance = 500
            });
            viewport.AddChild(new WorldEnvironment { Environment = environment });
            var camera = new Camera3D { Position = new Vector3(128, 100, 300) }; viewport.AddChild(camera);
            camera.LookAt(new Vector3(128, 0, 128)); camera.Current = true;
            async Task Draw()
            {
                // The process frame enqueues scene state and FramePostDraw
                // establishes a completed render, rather than a mere
                // Resource load. Cancellation is checked at each boundary.
                await tree.ToSignal(tree,SceneTree.SignalName.ProcessFrame);
                cancellation.ThrowIfCancellationRequested();
                await tree.ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                cancellation.ThrowIfCancellationRequested();
            }
            await Draw();
            using var background=viewport.GetTexture().GetImage();
            async Task Warm(string name,ArrayMesh drawMesh,GeometryInstance3D.ShadowCastingSetting cast)
            {
                ulong began=Time.GetTicksUsec();
                preview.Mesh=drawMesh;preview.CastShadow=cast;preview.Visible=true;
                await Draw();
                await Draw();
                using var image=viewport.GetTexture().GetImage();
                int changed=0;
                // The fixed camera sees the interior of the quad at the
                // center. Require actual raster output: merely waiting on
                // FramePostDraw previously accepted back-face culling.
                for(int y=10;y<22;y++)for(int x=10;x<22;x++)
                {
                    Color p=image.GetPixel(x,y),q=background.GetPixel(x,y);
                    if(Math.Abs(p.R-q.R)+Math.Abs(p.G-q.G)+Math.Abs(p.B-q.B)>.03f)changed++;
                }
                stages[name]=new Godot.Collections.Dictionary
                {
                    ["milliseconds"]=(Time.GetTicksUsec()-began)/1000.0,
                    ["changed_center_pixels"]=changed,
                    ["surface_format"]=(long)drawMesh.SurfaceGetFormat(0)
                };
                // This is a warm-up, not a reason to prevent users with an
                // unusual driver from starting the game. Rendered regression
                // tests assert this evidence explicitly.
                if(changed==0)GD.Print($"Shader warm-up {name}: no visible center pixels");
                else GD.Print($"SHADER_WARMUP {name} visible_pixels={changed} ms={(Time.GetTicksUsec()-began)/1000.0:F1}");
            }
            await Warm("terrain_packed",mesh,GeometryInstance3D.ShadowCastingSetting.On);
            // Render with the cut flag active and an all-zero, correctly
            // typed mask. This is the same program and texture format used
            // for the real parent material at atomic entrance publication.
            if(cavesEnabled)
            {
                material.SetShaderParameter("cave_cut_enabled",true);
                await Warm("terrain_parent_cut",mesh,GeometryInstance3D.ShadowCastingSetting.On);
                material.SetShaderParameter("cave_cut_enabled",false);
            }
            await Warm("terrain_gpu_grid",gridMesh,GeometryInstance3D.ShadowCastingSetting.On);
            // A flight camera light changes the renderer's light-count
            // variant. Prepare that combination before revealing the cave.
            var omni=new OmniLight3D{Position=new Vector3(128,15,128),OmniRange=300,LightEnergy=2f,Visible=false};
            viewport.AddChild(omni);
            // The synthetic inspection light is opt-in, not part of normal
            // gameplay. Avoid compiling its extra variants on every startup.
            if(prepareInspectionLight)
            {
                omni.Visible=true;
                await Warm("terrain_packed_local_light",mesh,GeometryInstance3D.ShadowCastingSetting.On);
                await Warm("terrain_gpu_grid_local_light",gridMesh,GeometryInstance3D.ShadowCastingSetting.On);
                omni.Visible=false;
            }
            if(caveShader is not null)
            {
                // A real packed portal uses VERTEX_ID payloads, but no
                // terrain custom controls. Give it the actual lightweight
                // cave vertex format, not the ordinary terrain format.
                using var entranceAtlas=Image.CreateEmpty(1024,1,false,Image.Format.Rgbaf);
                entranceAtlas.Fill(Colors.Transparent);
                for(int vertex=0;vertex<4;vertex++)
                {
                    // Nonzero depth exercises the actual cave-entry rock
                    // blend; the existing payload layout stores it at p16.w.
                    entranceAtlas.SetPixel(vertex*17+15,0,new Color(0,0,0,1));
                    entranceAtlas.SetPixel(vertex*17+16,0,new Color(0,0,0,6));
                }
                using var entranceTexture=ImageTexture.CreateFromImage(entranceAtlas);
                using var entranceMaterial=(ShaderMaterial)material.Duplicate();
                entranceMaterial.SetShaderParameter("extension_payload_enabled",false);
                entranceMaterial.SetShaderParameter("cave_surface_enabled",true);
                entranceMaterial.SetShaderParameter("cave_surface_payload",entranceTexture);
                entranceMaterial.SetShaderParameter("cave_surface_texels",17);
                entranceMaterial.SetShaderParameter("cave_surface_texel_mask",131071);
                // The duplicate already carries the actual standard entry
                // palette bound by BindStableTerrainSamplers.
                using var entranceMesh=new ArrayMesh();
                entranceMesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,caveArrays);
                entranceMesh.SurfaceSetMaterial(0,entranceMaterial);
                omni.Visible=false;
                await Warm("cave_entrance_sun",entranceMesh,GeometryInstance3D.ShadowCastingSetting.DoubleSided);
                using var fullEntrance=viewport.GetTexture().GetImage();
                var grassShader=CaveSurfaceRenderer.SharedGrassAndCoastTerrain(shader);
                if(grassShader is not null)
                {
                    using var compactMaterial=(ShaderMaterial)entranceMaterial.Duplicate();
                    CaveSurfaceRenderer.ApplyEntranceShader(compactMaterial,entranceMaterial,grassShader);
                    using var compactMesh=new ArrayMesh();
                    compactMesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,caveArrays);
                    compactMesh.SurfaceSetMaterial(0,compactMaterial);
                    await Warm("cave_entrance_grass_coast_sun",compactMesh,GeometryInstance3D.ShadowCastingSetting.DoubleSided);
                    if(stages["cave_entrance_grass_coast_sun"].AsGodotDictionary()["changed_center_pixels"].AsInt32()>0)
                        MarkEntrancePrepared(grassShader);
                    using var compactImage=viewport.GetTexture().GetImage();
                    double maximum=0,sum=0;int count=0;
                    for(int y=10;y<22;y++)for(int x=10;x<22;x++)
                    {
                        var p=fullEntrance.GetPixel(x,y);var q=compactImage.GetPixel(x,y);
                        double difference=Math.Max(Math.Abs(p.R-q.R),Math.Max(Math.Abs(p.G-q.G),Math.Abs(p.B-q.B)));
                        maximum=Math.Max(maximum,difference);sum+=difference;count++;
                    }
                    stages["grass_coast_parity"]=new Godot.Collections.Dictionary
                    {
                        ["compared_pixels"]=count,["maximum_rgb_error"]=maximum,["mean_rgb_error"]=sum/count
                    };
                    preview.Mesh=null;
                }
                await Warm("cave_rock_sun",caveMesh,GeometryInstance3D.ShadowCastingSetting.DoubleSided);
                if(prepareInspectionLight)
                {
                    omni.Visible=true;
                    await Warm("cave_entrance_local_light",entranceMesh,GeometryInstance3D.ShadowCastingSetting.DoubleSided);
                    await Warm("cave_rock_local_light",caveMesh,GeometryInstance3D.ShadowCastingSetting.DoubleSided);
                    omni.Visible=false;
                }
                bool Visible(string key)=>stages[key].AsGodotDictionary()["changed_center_pixels"].AsInt32()>0;
                entrancePrepared=Visible("cave_entrance_sun")&&(!prepareInspectionLight||Visible("cave_entrance_local_light"));
                caveRockPrepared=Visible("cave_rock_sun")&&(!prepareInspectionLight||Visible("cave_rock_local_light"));
                if(entrancePrepared)MarkEntrancePrepared(shader);
                preview.Mesh=null;
            }
            // The ocean is drawn from the very first world frame, even when
            // the cave is far inland. Prepare its real depth-reading variant
            // once during loading, with opaque ground present underneath.
            if(settings.Get("water_enabled").AsBool())
            {
                bool coastal=settings.Get("rocky_coast_enabled").AsBool()||settings.Get("beaches_enabled").AsBool();
                using var oceanMaterial=new ShaderMaterial{Shader=GD.Load<Shader>(coastal?"res://shaders/coastal_ocean.gdshader":"res://shaders/ocean.gdshader")};
                BindStableOceanSamplers(oceanMaterial);
                // A two-slot empty hash table exercises the mask lookup
                // without changing the water's appearance.
                using var emptyLookup=Image.CreateEmpty(2,1,false,Image.Format.Rgbaf);
                emptyLookup.Fill(Colors.Transparent);
                using var lookup=ImageTexture.CreateFromImage(emptyLookup);
                oceanMaterial.SetShaderParameter("cave_ground_lookup",lookup);
                oceanMaterial.SetShaderParameter("cave_ground_lookup_size",2);
                using var oceanMesh=new PlaneMesh{Size=new Vector2(256,256),Material=oceanMaterial};
                var ocean=new MeshInstance3D{Mesh=oceanMesh,Position=new Vector3(128,2,128),CastShadow=GeometryInstance3D.ShadowCastingSetting.Off};
                preview.Mesh=mesh;preview.Visible=true;viewport.AddChild(ocean);
                ulong began=Time.GetTicksUsec();
                await Draw();await Draw();
                stages["ocean"]=new Godot.Collections.Dictionary{["milliseconds"]=(Time.GetTicksUsec()-began)/1000.0};
                ocean.Free();
            }
            tree.Root.SetMeta("terrain_shader_preparation", new Godot.Collections.Dictionary
            {
                ["shader"] = shader, ["cave_shader"]=caveShader is null?default(Variant):Variant.From(caveShader),
                ["cave_shader_prepared"]=caveRockPrepared,["cave_entry_shader_prepared"]=entrancePrepared, ["configured_mask"] = variants.configured_mask(settings),
                ["draw_stages"]=stages,
                ["seconds"] = (Time.GetTicksUsec() - start) / 1000000.0,
                ["large_image_banks_loaded_before_preparation"] = cachedBefore,
                ["production_texture_formats"]=true
            });
            tree.Root.SetMeta("terrain_shader_preparation_banks",keepBanksOwner);
        }
        finally { if (GodotObject.IsInstanceValid(viewport)) viewport.Free(); }
        await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        cancellation.ThrowIfCancellationRequested();
        await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        cancellation.ThrowIfCancellationRequested();
        return shader;
    }
}
