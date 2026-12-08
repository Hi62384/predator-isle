using Godot;
using System;
using System.Threading.Tasks;
using System.Threading;
using PredatorIsle.Caves;
using GArray = Godot.Collections.Array;

namespace PredatorIsle.Rendering;

public static class TerrainShaderPreparation
{
    public static async Task<Shader> Prepare(SceneTree tree, Resource settings, CancellationToken cancellation = default)
    {
        cancellation.ThrowIfCancellationRequested();
        using var variants = new TerrainShaderVariants();
        var shader = CaveSurfaceShader.SharedTerrain(variants.select(GD.Load<Shader>("res://shaders/terrain_biomes.gdshader"), settings)!);
        if (DisplayServer.GetName() == "headless") return shader;
        ulong start = Time.GetTicksUsec();
        using var material = new ShaderMaterial { Shader = shader };
        using var pixel = Image.CreateEmpty(1, 1, false, Image.Format.Rgba8);
        pixel.Fill(new Color(.5f, .5f, .5f, 1));
        var layers = new Godot.Collections.Array<Image>();
        using var layerOwner = (GArray)layers;
        for (int i = 0; i < 9; i++) layers.Add(pixel);
        using var bank = new Texture2DArray();
        if (bank.CreateFromImages(layers) != Error.Ok) throw new InvalidOperationException("Terrain preparation texture creation failed");
        foreach (string name in new[] { "palette_color", "palette_normal", "cliff_ambient_normals", "biological_colors", "mountain_colors", "mountain_normals", "savanna_colors", "savanna_normals", "jungle_colors", "jungle_normals", "forest_colors", "forest_normals", "swamp_colors", "swamp_normals", "beach_colors", "beach_normals" })
            material.SetShaderParameter(name, bank);
        using var payload = Image.CreateEmpty(8, 1, false, Image.Format.Rgba8);
        for (int i = 0; i < 8; i++) payload.SetPixel(i, 0, new Color(.125f, .04f, .06f, .03f));
        using var payloadTexture=ImageTexture.CreateFromImage(payload);
        material.SetShaderParameter("extension_payload", payloadTexture);
        material.SetShaderParameter("extension_payload_enabled", true);
        material.SetShaderParameter("extension_active_mask", variants.configured_mask(settings) >> 8);
        material.SetShaderParameter("extension_normals", new float[] { 1, 1, 1, 1, 1, 1, 1, 1 });
        material.SetShaderParameter("extension_emission", new float[8]);
        using var arrays = new GArray(); arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = new Vector3[] { Vector3.Zero, new(0, 0, 256), new(256, 0, 256), new(256, 0, 0) };
        arrays[(int)Mesh.ArrayType.Normal] = new[] { Vector3.Up, Vector3.Up, Vector3.Up, Vector3.Up };
        arrays[(int)Mesh.ArrayType.Color] = new[] { new Color(1, 0, 0, 0), new Color(1, 0, 0, 0), new Color(1, 0, 0, 0), new Color(1, 0, 0, 0) };
        arrays[(int)Mesh.ArrayType.TexUV] = new Vector2[4]; arrays[(int)Mesh.ArrayType.TexUV2] = new Vector2[4];
        arrays[(int)Mesh.ArrayType.Index] = new int[] { 0, 1, 2, 0, 2, 3 };
        Mesh.ArrayFormat flags = 0;
        int[] shifts = { (int)Mesh.ArrayFormat.FormatCustom0Shift, (int)Mesh.ArrayFormat.FormatCustom1Shift, (int)Mesh.ArrayFormat.FormatCustom2Shift, (int)Mesh.ArrayFormat.FormatCustom3Shift };
        for (int i = 0; i < 4; i++)
        {
            arrays[(int)Mesh.ArrayType.Custom0 + i] = new float[16];
            flags |= (Mesh.ArrayFormat)((ulong)Mesh.ArrayCustomFormat.RgbaFloat << shifts[i]);
        }
        using var mesh = new ArrayMesh(); mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays, flags: flags); mesh.SurfaceSetMaterial(0, material);
        // Keep the real cave shader Resource alive across startup/world handoff.
        // Tiny placeholder texture arrays exercise the same shader pipeline,
        // without loading the full cave palette just to compile it.
        var caveConfiguration=GD.Load<Resource>("res://config/caves/cave_settings.tres");
        bool cavesEnabled=caveConfiguration.Get("enabled").AsBool();
        var caveShader=cavesEnabled?GD.Load<Shader>("res://shaders/default_cave_rock.gdshader"):null;
        using var caveMaterial=new ShaderMaterial{Shader=caveShader};
        using var caveMesh=new ArrayMesh();
        using var caveArrays=new GArray();caveArrays.Resize((int)Mesh.ArrayType.Max);
        if(caveShader is not null)
        {
            caveMaterial.SetShaderParameter("cave_rock_colors",bank);
            caveMaterial.SetShaderParameter("cave_rock_normals",bank);
            caveArrays[(int)Mesh.ArrayType.Vertex]=arrays[(int)Mesh.ArrayType.Vertex];
            caveArrays[(int)Mesh.ArrayType.Normal]=arrays[(int)Mesh.ArrayType.Normal];
            caveArrays[(int)Mesh.ArrayType.Color]=arrays[(int)Mesh.ArrayType.Color];
            caveArrays[(int)Mesh.ArrayType.Index]=arrays[(int)Mesh.ArrayType.Index];
            caveMesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,caveArrays);
            caveMesh.SurfaceSetMaterial(0,caveMaterial);
        }
        var viewport = new SubViewport { Size = new Vector2I(32, 32), OwnWorld3D = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Always };
        tree.Root.AddChild(viewport);
        using var environment=new Godot.Environment
        {
            AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color(.72f, .8f, .9f), AmbientLightEnergy = .45f,
            TonemapMode = Godot.Environment.ToneMapper.Filmic, FogEnabled = true, FogLightColor = new Color(.66f, .74f, .81f), FogDensity = .000035f
        };
        try
        {
            var preview=new MeshInstance3D { Mesh = mesh };viewport.AddChild(preview);
            viewport.AddChild(new DirectionalLight3D
            {
                Transform = new Transform3D(new Vector3(.88294756f, .36994863f, -.2890356f), new Vector3(0, .6156615f, .7880107f), new Vector3(.46947157f, -.6957722f, .5435968f), Vector3.Zero),
                LightColor = new Color(1, .94f, .82f), LightEnergy = 1.15f, ShadowEnabled = true, DirectionalShadowMaxDistance = 500
            });
            viewport.AddChild(new WorldEnvironment { Environment = environment });
            var camera = new Camera3D { Position = new Vector3(128, 100, 300) }; viewport.AddChild(camera);
            camera.LookAt(new Vector3(128, 0, 128)); camera.Current = true;
            for (int i = 0; i < 8; i++)
            {
                await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
                cancellation.ThrowIfCancellationRequested();
            }
            await tree.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            cancellation.ThrowIfCancellationRequested();
            if(caveShader is not null)
            {
                // Exercise the shared terrain shader's portal uniforms and
                // both the sun and the interior light before its first
                // terrain/cave boundary is published. These placeholders
                // have the same native texture types as real cave atlases.
                using var entranceAtlas=Image.CreateEmpty(1024,1,false,Image.Format.Rgbaf);
                entranceAtlas.Fill(Colors.Transparent);
                using var entranceTexture=ImageTexture.CreateFromImage(entranceAtlas);
                material.SetShaderParameter("cave_surface_enabled",true);
                material.SetShaderParameter("cave_surface_payload",entranceTexture);
                material.SetShaderParameter("cave_surface_texels",17);
                material.SetShaderParameter("cave_surface_texel_mask",131071);
                material.SetShaderParameter("cave_entry_colors",bank);
                material.SetShaderParameter("cave_entry_normals",bank);
                preview.CastShadow=GeometryInstance3D.ShadowCastingSetting.DoubleSided;
                viewport.AddChild(new OmniLight3D{Position=new Vector3(128,15,128),OmniRange=300,LightEnergy=.5f});
                for(int frame=0;frame<3;frame++)
                {
                    await tree.ToSignal(tree,SceneTree.SignalName.ProcessFrame);
                    cancellation.ThrowIfCancellationRequested();
                }
                await tree.ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                cancellation.ThrowIfCancellationRequested();
                preview.Mesh=caveMesh;
                // Prewarm the actual visible cave mesh's shader and shadow
                // variant during the existing loading screen, not at the
                // atomic entrance publication frame.
                for(int frame=0;frame<3;frame++)
                {
                    await tree.ToSignal(tree,SceneTree.SignalName.ProcessFrame);
                    cancellation.ThrowIfCancellationRequested();
                }
                await tree.ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                cancellation.ThrowIfCancellationRequested();
            }
            tree.Root.SetMeta("terrain_shader_preparation", new Godot.Collections.Dictionary
            {
                ["shader"] = shader, ["cave_shader"]=caveShader is null?default(Variant):Variant.From(caveShader),
                ["cave_shader_prepared"]=caveShader is not null,["cave_entry_shader_prepared"]=caveShader is not null, ["configured_mask"] = variants.configured_mask(settings),
                ["seconds"] = (Time.GetTicksUsec() - start) / 1000000.0,
                ["large_image_banks_loaded_before_preparation"] = ResourceLoader.HasCached("res://materials/terrain.tres")
            });
        }
        finally { if (GodotObject.IsInstanceValid(viewport)) viewport.Free(); }
        await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        cancellation.ThrowIfCancellationRequested();
        await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        cancellation.ThrowIfCancellationRequested();
        return shader;
    }
}
