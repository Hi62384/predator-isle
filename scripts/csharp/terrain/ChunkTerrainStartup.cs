using Godot;
using System;
using System.Linq;
using PredatorIsle.Biomes;
using PredatorIsle.Rendering;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Terrain;

public partial class ChunkTerrain
{
    private static readonly string[] Natural={"grass","jungle","forest","savanna","swamp","mountain","coast","beach","tropical","badlands"};
    private bool Preview(string key)=>Get(key+"_preview").AsBool();
    private void Preset(string key,Variant value)=>_settings_snapshot.Set(key,value);
    private void DisablePrevious(string[] keys,bool clearCoast=false)
    {
        foreach(string key in keys){Set(key+"_preview",false);if(key is not ("grass" or "coast" or "beach"))Set("_"+key+"_feature_active",false);}
        if(clearCoast)_coast_feature_active=false;
    }
    private void Manifest(string biome,string feature,string? path=null)
    {
        if(feature.Length==0)return;
        var parsed=Json.ParseString(FileAccess.GetFileAsString(path??"res://data/"+biome+"_previews.json"));
        if(parsed.VariantType==Variant.Type.Dictionary)
        {
            var manifest=parsed.AsGodotDictionary();var features=Get(manifest,"features",new D()).AsGodotDictionary();
            if(features.TryGetValue(feature,out var value))
            {
                var item=value.AsGodotDictionary();string field=biome=="beach"?"coast":biome;
                Set("_"+field+"_feature_position",new Vector2((float)item["x"].AsDouble(),(float)item["z"].AsDouble()));Set("_"+field+"_feature_active",true);
                if(field=="coast")_coast_outward=new Vector2((float)item["outward_x"].AsDouble(),(float)item["outward_z"].AsDouble());world_seed=manifest["seed"].AsInt64();return;
            }
        }
        GD.PushWarning("Unknown "+biome+" preview feature: "+feature);
    }
    private void ConfigurePreviews()
    {
        RetainCurrentConfiguration();
        _settings_snapshot=settings.DuplicateDeep(Resource.DeepDuplicateMode.All);
        RetainCurrentConfiguration();
        var args=OS.GetCmdlineUserArgs();
        if(grass_preview||jungle_preview||forest_preview||args.Contains("grass-preview")||args.Contains("jungle-preview")||args.Contains("forest-preview"))Preset("savanna_coverage",0);
        grass_preview|=args.Contains("grass-preview");if(grass_preview){Preset("grass_coverage",100);Preset("jungle_coverage",0);Preset("forest_coverage",0);}
        foreach(string biome in new[]{"jungle","forest","savanna","swamp","mountain","coast","beach","tropical","badlands"})
        {
            bool enabled=Preview(biome)||args.Contains(biome+"-preview");string feature=Get(biome+"_preview_feature").AsString();
            if(biome is "jungle" or "forest" or "savanna" or "swamp" or "mountain" or "coast")if(feature=="Disabled")feature="";
            foreach(string arg in args)if(arg.StartsWith(biome+"-feature=",StringComparison.Ordinal)){feature=arg[(biome.Length+9)..];enabled=true;}
            Set(biome+"_preview",enabled);Set(biome+"_preview_feature",feature);
            int position=System.Array.IndexOf(Natural,biome);
            if(biome=="swamp"&&Natural.Take(4).Any(Preview))Preset("swamp_coverage",0);
            if(biome=="mountain"&&Natural.Take(5).Any(Preview))Preset("mountain_coverage",0);
            if(biome=="coast"&&Natural.Take(6).Any(Preview)){Preset("rocky_coast_enabled",false);Preset("beaches_enabled",false);}
            if(biome=="tropical"&&Natural.Take(8).Any(Preview))Preset("tropical_coverage",0);
            if(biome=="badlands"&&Natural.Take(9).Any(Preview))Preset("badlands_coverage",0);
            if(!enabled)continue;
            if(biome=="beach")
            {
                if(feature is "Disabled" or ""){feature="wide_beach";beach_preview_feature=feature;}
                DisablePrevious(Natural.Take(7).ToArray());Preset("rocky_coast_enabled",true);Preset("beaches_enabled",true);R("rocky_coast").Set("coverage",1);R("beach").Set("coverage",1);
                foreach(string prior in Natural.Take(6))Preset(prior+"_coverage",feature==prior+"_beach_transition"||(prior=="grass"&&!feature.EndsWith("_transition",StringComparison.Ordinal))?100:0);
            }
            else if(biome=="coast")
            {
                DisablePrevious(Natural.Take(6).ToArray());Preset("beaches_enabled",false);Preset("rocky_coast_enabled",true);R("rocky_coast").Set("coverage",1);string underlying="grass";
                foreach(string prior in Natural.Take(6)){Preset(prior+"_coverage",0);if(feature==prior+"_coast_transition")underlying=prior;}Preset(underlying+"_coverage",100);
            }
            else
            {
                DisablePrevious(Natural.Take(position).ToArray(),biome is "tropical" or "badlands");
                foreach(string prior in Natural.Take(position).Where(x=>x is not ("coast" or "beach")))Preset(prior+"_coverage",0);
                Preset(biome+"_coverage",100);
                if(biome=="jungle"){Preset("savanna_coverage",0);Preset("forest_coverage",0);Preset("temperature_enabled",false);}
                if(biome=="forest")Preset("savanna_coverage",0);
                if(biome is "tropical" or "badlands"){Preset("rocky_coast_enabled",false);Preset("beaches_enabled",false);}
                if(biome=="tropical"){foreach(string key in TerrainBiomeCatalog.ExtensionKeys)Preset(key+"_coverage",0);R("alien_infected").Set("overlay_strength",0);}
                string[] others=biome=="tropical"?new[]{"grass","forest","jungle","savanna","swamp","mountain","volcanic"}:Natural.Take(position).Where(x=>x is not ("coast" or "beach")).ToArray();
                foreach(string prior in others)
                {
                    bool transition=feature==prior+"_"+biome+"_transition"||(biome=="forest"&&feature=="forest_jungle_transition"&&prior=="jungle");if(!transition)continue;
                    Preset(prior+"_coverage",50);Preset(biome+"_coverage",50);
                    if(prior=="grass"&&biome=="forest")Preset("grass_region_size",8000);
                    if(prior=="grass"&&biome=="savanna")Preset("grass_region_size",10000);
                    if(biome is "swamp" or "mountain" or "tropical" or "badlands")Preset(prior+"_region_size",biome=="swamp"?9000:biome=="mountain"?16000:14000);
                    if(biome=="tropical"&&prior=="volcanic")Preset("tropical_region_size",14000);
                }
                // The Forest/Jungle transition names its current biome first.
                if(biome=="forest"&&feature=="forest_jungle_transition"){Preset("jungle_coverage",50);Preset("forest_coverage",50);}
                if(biome=="tropical"&&(feature is "beach_tropical_transition" or "coast_tropical_transition" or "river_mouth")){Preset("rocky_coast_enabled",true);Preset("beaches_enabled",feature=="beach_tropical_transition");}
            }
            Manifest(biome,feature,biome=="coast"?"res://data/rocky_coast_previews.json":null);
        }
        RenderingServer.SetDebugGenerateWireframes(true);if(extension_preview=="Disabled")extension_preview="";
        foreach(string arg in args)
        {
            if(arg.StartsWith("biome=",StringComparison.Ordinal))extension_preview=arg[6..];
            if(arg.StartsWith("biome-position=",StringComparison.Ordinal)){var pair=arg[15..].Split(',');if(pair.Length==2)extension_preview_position=new Vector2(pair[0].ToFloat(),pair[1].ToFloat());}
            if(arg=="all-biomes")foreach(string key in TerrainBiomeCatalog.ExtensionKeys)Preset(key+"_coverage",20);
        }
        if(extension_preview.Length>0&&TerrainBiomeCatalog.ExtensionKeys.Contains(extension_preview))
        {
            foreach(string key in Natural)Set(key+"_preview",false);
            foreach(string key in new[]{"grass","forest","savanna","swamp","jungle","mountain","tropical","badlands"}.Concat(TerrainBiomeCatalog.ExtensionKeys))Preset(key+"_coverage",0);
            Preset(extension_preview+"_coverage",100);Preset("beaches_enabled",false);Preset("rocky_coast_enabled",false);Preset("island_size",100400);Preset("island_spacing",585);
        }
    }
    private static void BindUniforms(ShaderMaterial material,Resource config){var uniforms=config.Call("uniforms").AsGodotDictionary();foreach(var key in uniforms.Keys)material.SetShaderParameter(key.AsStringName(),uniforms[key]);}
    private static void BindBank(ShaderMaterial material,string name)
    {material.SetShaderParameter(name+"_colors",GD.Load<Resource>("res://materials/"+name+"_colors.tres"));material.SetShaderParameter(name+"_normals",GD.Load<Resource>("res://materials/"+name+"_normals.tres"));}
    private void SetupMaterials(Action? advanceCpuStartup=null)
    {
        // Keep the authored material and its exact texture wrappers pinned
        // across real world restarts. Private copies still receive all of the
        // world's configured uniforms; editor previews remain uncached.
        var template=Engine.IsEditorHint()?null:
            GetTree().Root.GetNodeOrNull<RuntimeShutdownBarrier>("RuntimeShutdownBarrier")?.GetTerrainMaterialTemplate();
        _terrain_material=template?.CreateMaterial()??
            (ShaderMaterial)GD.Load<ShaderMaterial>("res://materials/terrain.tres").Duplicate();
        using var variants=new TerrainShaderVariants();
        _terrain_material.Shader=Caves.CaveSurfaceShader.SharedTerrain(variants.select(_terrain_material.Shader,_settings_snapshot,specialize_terrain_shader)!);
        if(DisplayServer.GetName()!="headless" && RenderingServer.GetCurrentRenderingMethod()!="gl_compatibility")
            _terrain_material.SetShaderParameter("cloud_weather_map",GD.Load<Texture2D>("res://assets/sky/cloud_weather.png"));
        cliffFallbackDeferred=cliff_normal_settings?.GetType()==typeof(PredatorIsle.Rendering.CliffNormalSettings);
        if(template is not null)template.BindFixedBanks(_terrain_material,!cliffFallbackDeferred);
        else foreach(var entry in new[]{("palette_color","palette_color_roughness.tres"),("palette_normal","palette_normals.tres"),("cliff_ambient_normals","cliff_ambient_normals.tres"),("grass_macro","grass_macro.res"),("meso_mask","meso_macro.res")})
            if(!cliffFallbackDeferred||entry.Item1!="cliff_ambient_normals")
                _terrain_material.SetShaderParameter(entry.Item1,GD.Load<Resource>("res://materials/"+entry.Item2));
        if(_terrain_material.GetShaderParameter("palette_color").As<Texture2DArray>().GetLayers()!=9||_terrain_material.GetShaderParameter("palette_normal").As<Texture2DArray>().GetLayers()!=9)throw new InvalidOperationException("Terrain palette must contain nine layers.");
        _terrain_material.SetShaderParameter("cliff_world_seed",(double)world_seed);_terrain_material.SetShaderParameter("water_level",water_level);_apply_material_settings();
        InitializeOceanShoreField();
        // Prime jobs can already have produced their immutable triangles.
        // Advance native collision while the remaining texture banks load.
        // No scene nodes are created and no incomplete material is published.
        advanceCpuStartup?.Invoke();
        var boundBanks=new System.Collections.Generic.HashSet<string>(StringComparer.Ordinal);
        void BindTerrainBank(string bank){if(boundBanks.Add(bank))BindBank(_terrain_material,bank);}
        bool extended=P("mountain_coverage")>0||B("rocky_coast_enabled")||B("beaches_enabled")||P("tropical_coverage")>0||P("badlands_coverage")>0;
        if(extended){BindTerrainBank("mountain");BindUniforms(_terrain_material,R("mountain"));if(P("swamp_coverage")<=0)_swamp_water_material=new ShaderMaterial{Shader=GD.Load<Shader>("res://shaders/swamp_water.gdshader")};}
        if(B("rocky_coast_enabled")||B("beaches_enabled"))BindUniforms(_terrain_material,R("rocky_coast"));
        if(B("beaches_enabled")){BindTerrainBank("beach");BindUniforms(_terrain_material,R("beach"));}
        if(P("tropical_coverage")>0)BindUniforms(_terrain_material,R("tropical"));
        if(P("badlands_coverage")>0){_terrain_material.SetShaderParameter("badlands_height_multiplier",Math.Max(P("height_multiplier"),.01));BindUniforms(_terrain_material,R("badlands"));BindTerrainBank("swamp");}
        if(P("swamp_coverage")>0)
        {
            BindTerrainBank("swamp");var c=R("swamp");BindUniforms(_terrain_material,c);_terrain_material.SetShaderParameter("swamp_flood_stage",c.Get("flood_stage"));
            _swamp_water_material=new ShaderMaterial{Shader=GD.Load<Shader>("res://shaders/swamp_water.gdshader")};
            _swamp_water_material.SetShaderParameter("swamp_water_opacity",c.Get("water_opacity"));_swamp_water_material.SetShaderParameter("swamp_ripple",c.Get("ripple_strength"));_swamp_water_material.SetShaderParameter("swamp_flood_stage",c.Get("flood_stage"));
        }
        if(P("savanna_coverage")>0||extended){BindTerrainBank("savanna");BindUniforms(_terrain_material,R("savanna"));}
        if(P("forest_coverage")>0){BindTerrainBank("forest");BindUniforms(_terrain_material,R("forest"));}
        if(P("jungle_coverage")>0||P("forest_coverage")>0||P("swamp_coverage")>0||extended){BindTerrainBank("jungle");BindUniforms(_terrain_material,R("jungle"));}
        bool enabled=false;var normals=new float[8];var emissions=new float[8];
        for(int i=0;i<8;i++){string key=TerrainBiomeCatalog.ExtensionKeys[i];var c=R(key);normals[i]=(float)Number(c,"normal_strength");emissions[i]=(float)Number(c,"emission_strength");enabled|=P(key+"_coverage")>0||(i==7&&Number(c,"overlay_strength")>0);}
        if(enabled){foreach(string bank in new[]{"mountain","savanna","jungle"})BindTerrainBank(bank);_terrain_material.SetShaderParameter("extension_normals",normals);_terrain_material.SetShaderParameter("extension_emission",emissions);_swamp_water_material??=new ShaderMaterial{Shader=GD.Load<Shader>("res://shaders/swamp_water.gdshader")};}
        bool biology=P("spore_forest_coverage")>0||P("alien_infected_coverage")>0||Number(R("alien_infected"),"overlay_strength")>0;
        if(biology){_terrain_material.SetShaderParameter("biological_colors",GD.Load<Resource>("res://materials/biological_colors_v3.tres"));_terrain_material.SetShaderParameter("alien_tissue_variation_enabled",R("alien_infected").Get("nerve_material_variation"));}
        advanceCpuStartup?.Invoke();
        _extension_materials.Clear();_feature_materials.Clear();
        for(int i=0;i<4;i++){var m=new ShaderMaterial{Shader=GD.Load<Shader>("res://shaders/terrain_features.gdshader")};m.SetShaderParameter("kind",i);_feature_materials.Add(m);}
        for(int i=0;i<3;i++)
        {
            var m=new ShaderMaterial{Shader=GD.Load<Shader>("res://shaders/biome_structures.gdshader")};m.SetShaderParameter("family",5+i);
            if(i==0)m.Shader=GD.Load<Shader>(R("crystal_wastes").Get("crystal_bulk_material").AsBool()?"res://shaders/crystal_bulk.gdshader":"res://shaders/crystal_transmission.gdshader");
            if(i==1){if(R("insect_colony").Get("nest_earth_material").AsBool())m.Shader=GD.Load<Shader>("res://shaders/insect_earth.gdshader");m.SetShaderParameter("structure_colors",GD.Load<Resource>("res://materials/savanna_colors.tres"));m.SetShaderParameter("structure_normals",GD.Load<Resource>("res://materials/savanna_normals.tres"));}
            if(i==2&&biology){m.SetShaderParameter("biological_colors",GD.Load<Resource>("res://materials/biological_colors_v3.tres"));m.SetShaderParameter("alien_tissue_variation_enabled",R("alien_infected").Get("nerve_material_variation"));}
            if(i>0)m.SetShaderParameter("normal_strength",R(TerrainBiomeCatalog.ExtensionKeys[i+5]).Get("normal_strength"));_extension_materials.Add(m);
        }
        if(nested_rings){double quality=ring_settings.shader_detail_quality==0?.7:ring_settings.shader_detail_quality==1?1:ring_settings.shader_detail_quality==2?1.5:2;_terrain_material.SetShaderParameter("detail_distance",Math.Max(32,P("detail_distance")*quality));_terrain_material.SetShaderParameter("terrain_shader_quality",ring_settings.shader_detail_quality);}
        _swamp_water_material?.SetShaderParameter("ocean_level",water_level);
        _terrain_material.SetShaderParameter("chunk_size_metres",chunk_size);_lod_materials[0]=_terrain_material;
        for(int level=1;level<=maximum_lod;level++){var m=(ShaderMaterial)_terrain_material.Duplicate();m.SetShaderParameter("chunk_lod",(double)level);m.SetShaderParameter("chunk_size_metres",TileSpan(level));if(nested_rings&&!authority_only){InitializeFlightMask();m.SetShaderParameter("flight_cell_size",chunk_size);m.SetShaderParameter("flight_coverage",flightTexture!);m.SetShaderParameter("middle_coverage",middleTexture!);}_lod_materials[level]=m;}
    }
    public void _apply_material_settings()
    {
        var v=_settings_snapshot.Get("texture_tile_metres").AsVector4();_terrain_material.SetShaderParameter("tile_metres",new Vector4(Math.Max(v.X,.1f),Math.Max(v.Y,.1f),Math.Max(v.Z,.1f),Math.Max(v.W,.1f)));
        foreach(string p in new[]{"sand_tint","normal_strength","detail_distance","texture_blend_sharpness","shore_width","shore_strength","slope_rock_start","slope_rock_end","grass_roughness_floor","grass_specular","grass_normal_scale"})_terrain_material.SetShaderParameter(p,_settings_snapshot.Get(p));
    }
    // Ocean quality is independent of which terrain biome families are enabled.
    [ExportCategory("Ocean Rendering")]
    [Export] public bool ocean_shore_detail { get; set; } = true;
    [Export] public bool ocean_wave_geometry { get; set; } = true;
    [Export] public bool ocean_refraction { get; set; } = true;
    [Export] public bool ocean_breaking_waves { get; set; } = true;
    [Export] public bool ocean_spray { get; set; } = true;
    private ShaderMaterial? oceanBaseMaterial,oceanRefractedMaterial,oceanFarMaterial;
    private OceanSpectrumPlayback? dynamicOceanSpectrum;
    private float oceanProjectionFar;
    internal int DynamicOceanPublishedFrames=>dynamicOceanSpectrum?.PublishedFrames??0;
    internal double DynamicOceanLastSolveMilliseconds=>dynamicOceanSpectrum?.LastSolveMilliseconds??0;
    [Export] public bool ocean_dynamic_spectrum { get; set; } = true;

    // Hysteresis prevents reassigning the material at the altitude boundary.
    // Screen-color reads/copies do not exist in the far/headless shader.
    internal static bool UseOceanRefraction(float altitude,bool alreadyActive)
        => float.IsFinite(altitude)&&altitude>=-.5f&&altitude<=(alreadyActive?36f:24f);

    // At 3600m camera altitude even the nearest sea fragment is beyond
    // the coastal shader's depth/opacity fade, and geometric waves have
    // long since faded to zero. Use the same opaque open-water shading
    // on a single quad instead of requesting a depth copy and submitting
    // 32768 flat triangles on every distant aerial frame.
    internal static bool UseOpaqueFarOcean(float altitude,bool alreadyActive)
        =>float.IsFinite(altitude)&&altitude>=(alreadyActive?3600f:4200f);

    internal static bool ConfigureOceanGrid(PlaneMesh plane,bool geometry)
        => ConfigureOceanGrid(plane,geometry?OceanGridIntervals:0);

    internal static int OceanIntervalsForAltitude(float altitude,int current)
    {
        if(!float.IsFinite(altitude))return 0;
        if(altitude>=(current==0?820f:900f))return 0;
        if(altitude<=(current==OceanGridIntervals?38f:28f))return OceanGridIntervals;
        return OceanGridMediumIntervals;
    }

    private static bool ConfigureOceanGrid(PlaneMesh plane,int intervals)
    {
        int divisions=Math.Max(0,intervals-1);
        if(plane.SubdivideWidth==divisions&&plane.SubdivideDepth==divisions)return false;
        plane.SubdivideWidth=divisions;plane.SubdivideDepth=divisions;
        return true;
    }

    private void SelectOceanMaterial(PlaneMesh plane,Vector3 eye)
    {
        if(oceanBaseMaterial is null)return;
        float altitude=eye.Y-(float)water_level;
        bool farActive=oceanFarMaterial is not null&&plane.Material==oceanFarMaterial;
        bool far=oceanFarMaterial is not null&&UseOpaqueFarOcean(altitude,farActive);
        var selected=far?oceanFarMaterial!:
            ocean_refraction&&ocean_shore_detail&&oceanRefractedMaterial is not null&&
            UseOceanRefraction(altitude,plane.Material==oceanRefractedMaterial)?
                oceanRefractedMaterial:oceanBaseMaterial;
        int intervals=ocean_wave_geometry&&DisplayServer.GetName()!="headless"&&!far
            ?OceanIntervalsForAltitude(altitude,plane.SubdivideWidth==0?0:plane.SubdivideWidth+1):0;
        bool gridChanged=ConfigureOceanGrid(plane,intervals);
        if(plane.Material==selected&&!gridChanged)return;
        selected.SetShaderParameter("ocean_span",plane.SubdivideWidth>0?plane.Size.X:0f);
        selected.SetShaderParameter("ocean_grid_intervals",(float)intervals);
        // Before exchanging variants, bind the latest complete mask (or
        // clear it). All ocean materials share the current atlas.
        SetOceanExclusion(selected,oceanLandTexture,oceanLookupTexture,
            oceanPublishedCells.Count>0&&oceanLookupTexture is not null?oceanLookupTexture.GetWidth():0);
        plane.Material=selected;
    }
    // Preserve existing custom Water colors; opt into the literal old palette
    // when the configured colors are still the historical defaults.
    [Export] public bool ocean_use_legacy_palette { get; set; } = false;
    internal const int OceanGridIntervals = 256;
    internal const int OceanGridMediumIntervals = 128;
    internal const float OceanGridStep = 2f;

    internal static PlaneMesh CreateOceanPlane(ShaderMaterial material,bool geometry)
    {
        int subdivisions=geometry?OceanGridIntervals-1:0;
        material.SetShaderParameter("ocean_grid_intervals",geometry?(float)OceanGridIntervals:0f);
        return new PlaneMesh{Material=material,SubdivideWidth=subdivisions,SubdivideDepth=subdivisions};
    }

    // The imported, original RGBA data tile is shared by both ocean
    // variants. Only rendered worlds load it; server/headless startup
    // remains on the existing flat water and cave-mask path.
    private static Texture2D[]? oceanSpectrumTextures;
    internal static void BindOceanSpectrum(ShaderMaterial material)
    {
        if(DisplayServer.GetName()=="headless")return;
        if(oceanSpectrumTextures is null)
        {
            string[] names={"swell","wind","chop"};
            var textures=new Texture2D[names.Length];
            for(int i=0;i<names.Length;i++)
            {
                var source=GD.Load<Texture2D>($"res://materials/ocean_spectral_{names[i]}.png")
                    ?? throw new InvalidOperationException("Missing baked spectral ocean cascade: "+names[i]);
                using var image=source.GetImage();
                if(image is null||image.IsEmpty())throw new InvalidOperationException("Empty spectral ocean cascade.");
                // Resolve the broad legacy wake envelope into breaking-crest
                // coverage before area filtering. RGB slopes stay unchanged.
                if(image.IsCompressed()&&image.Decompress()!=Error.Ok)
                    throw new InvalidOperationException("Cannot decompress spectral ocean cascade.");
                image.ClearMipmaps();
                image.Convert(Image.Format.Rgba8);
                byte[] rgba=image.GetData();
                var coverageLut=new byte[256];
                for(int j=0;j<coverageLut.Length;j++)
                    coverageLut[j]=(byte)Math.Round(255*OceanSpectrumSolver.ResolveWhitecapCoverage(j/255.0));
                for(int j=3;j<rgba.Length;j+=4)rgba[j]=coverageLut[rgba[j]];
                using var filtered=Image.CreateFromData(image.GetWidth(),image.GetHeight(),false,Image.Format.Rgba8,rgba);
                filtered.GenerateMipmaps(false);
                textures[i]=ImageTexture.CreateFromImage(filtered);
            }
            oceanSpectrumTextures=textures;
        }
        material.SetShaderParameter("ocean_spectral_swell",oceanSpectrumTextures[0]);
        material.SetShaderParameter("ocean_spectral_wind",oceanSpectrumTextures[1]);
        material.SetShaderParameter("ocean_spectral_chop",oceanSpectrumTextures[2]);
        material.SetShaderParameter("ocean_spectral_next_swell",oceanSpectrumTextures[0]);
        material.SetShaderParameter("ocean_spectral_next_wind",oceanSpectrumTextures[1]);
        material.SetShaderParameter("ocean_spectral_next_chop",oceanSpectrumTextures[2]);
        material.SetShaderParameter("ocean_spectrum_dynamic",false);
        material.SetShaderParameter("ocean_spectrum_enabled",true);
    }

    internal static Texture2D? BindOceanDetail(ShaderMaterial material)
    {
        if(DisplayServer.GetName()=="headless")return null;
        BindOceanSpectrum(material);
        var texture=GD.Load<Texture2D>("res://materials/ocean_detail.png");
        if(texture is null)return null;
        material.SetShaderParameter("ocean_detail_map",texture);
        material.SetShaderParameter("ocean_detail_enabled",true);
        return texture;
    }

    internal static void ApplyOceanAppearance(ShaderMaterial material,Resource settings,bool useLegacyPalette)
    {
        // CaveLayoutSignature hashes every stored terrain property, even
        // presentation-only legacy fields. Never rewrite that resource to
        // adopt the new water art: keep the pre-baked canonical world valid.
        using var height=settings.Get("wave_height");
        using var speed=settings.Get("wave_speed");
        using var shallow=settings.Get("shallow_color");
        using var deep=settings.Get("deep_color");
        using var roughness=settings.Get("water_roughness");
        material.SetShaderParameter("wave_height",height);
        material.SetShaderParameter("wave_speed",speed);
        Color shallowColor=shallow.AsColor(),deepColor=deep.AsColor();
        double rough=roughness.AsDouble();
        material.SetShaderParameter("shallow_color",
            !useLegacyPalette&&shallowColor==new Color(.055f,.19f,.17f)?new Color(.105f,.37f,.35f):shallowColor);
        material.SetShaderParameter("deep_color",
            !useLegacyPalette&&deepColor==new Color(.025f,.075f,.10f)?new Color(.026f,.105f,.18f):deepColor);
        material.SetShaderParameter("water_roughness",
            !useLegacyPalette&&Math.Abs(rough-.32)<.000001?.20:rough);
    }

    public void _create_water()
    {
        if(authority_only||!B("water_enabled"))return;
        var material=new ShaderMaterial{Shader=GD.Load<Shader>(ocean_shore_detail?"res://shaders/coastal_ocean.gdshader":"res://shaders/ocean.gdshader")};
        ApplyOceanAppearance(material,_settings_snapshot,ocean_use_legacy_palette);
        BindOceanDetail(material);
        oceanBaseMaterial=material;
        oceanProjectionFar=0f;
        if(ocean_shore_detail&&DisplayServer.GetName()!="headless")
        {
            oceanFarMaterial=new ShaderMaterial{Shader=GD.Load<Shader>("res://shaders/ocean.gdshader")};
            ApplyOceanAppearance(oceanFarMaterial,_settings_snapshot,ocean_use_legacy_palette);
            BindOceanDetail(oceanFarMaterial);
        }
        if(ocean_shore_detail&&ocean_refraction&&DisplayServer.GetName()!="headless")
        {
            oceanRefractedMaterial=new ShaderMaterial{Shader=GD.Load<Shader>("res://shaders/coastal_ocean_refracted.gdshader")};
            ApplyOceanAppearance(oceanRefractedMaterial,_settings_snapshot,ocean_use_legacy_palette);
            BindOceanDetail(oceanRefractedMaterial);
        }
        // Initialize a single shared portable spectral worker lazily, after
        // startup. Static imported textures remain the disabled/headless
        // fallback, and never depend on GPU compute availability.
        if(ocean_dynamic_spectrum&&DisplayServer.GetName()!="headless"&&
            ocean_wave_geometry&&(float)P("wave_height")>0)
        {
            dynamicOceanSpectrum=new OceanSpectrumPlayback();
            dynamicOceanSpectrum.StartUpstream(this);
            foreach(var consumer in new[]{oceanBaseMaterial,oceanRefractedMaterial,oceanFarMaterial})
                if(consumer is not null)dynamicOceanSpectrum.Attach(consumer);
        }
        // Headless streaming and server-side checks need the canonical plane
        // and cave mask bindings, not 32,768 invisible render triangles.
        bool geometry=ocean_wave_geometry&&DisplayServer.GetName()!="headless";
        _water=new MeshInstance3D
        {
            Name="InfiniteWater",
            CastShadow=GeometryInstance3D.ShadowCastingSetting.Off,
            ExtraCullMargin=5f,
            Mesh=CreateOceanPlane(material,geometry)
        };
        if(dynamicOceanSpectrum?.HasUpstream == true)
        {
            const string assets = "res://thirdparty/godot_ocean_waves/";
            var surface = (ShaderMaterial)GD.Load<ShaderMaterial>(assets+"mat_water.tres").Duplicate();
            _water.Mesh = GD.Load<ArrayMesh>(assets+"clipmap_high.obj");
            // Match water.gdshader's expanded outer ring. At altitude the
            // camera can see the horizon while missing the entire source mesh.
            const float extent = 256f + 65536f;
            _water.CustomAabb = new Aabb(new Vector3(-extent, -32, -extent),
                new Vector3(2 * extent, 64, 2 * extent));
            surface.SetShaderParameter("ocean_shore_required", nested_rings);
            _water.MaterialOverride = surface;
            _water.SortingOffset = 999f;
            dynamicOceanSpectrum.Attach(surface);
        }
        AddChild(_water);
        _update_water_position();
    }
    public void _update_water_position()
    {
        if (_water is null) return;
        var camera = GetViewport().GetCamera3D();
        var center = camera?.GlobalPosition ?? target?.GlobalPosition ?? GlobalPosition;
        if (_water.Mesh is not PlaneMesh plane)
        {
            _water.GlobalPosition = new Vector3(Mathf.Ceil(center.X),(float)water_level,Mathf.Ceil(center.Z));
            UpdateOceanShoreEffects(center);
            return;
        }
        float radius = (float)(TileSpan(maximum_lod) * 2.5);
        if (camera is not null)
        {
            // A far-plane corner can be farther away than the camera's
            // axial far distance, especially on a wide viewport.
            var viewport = GetViewport().GetVisibleRect();
            var corner = camera.ProjectPosition(viewport.End, camera.Far);
            var opposite = camera.ProjectPosition(viewport.Position, camera.Far);
            radius = Mathf.Max(radius, Mathf.Max(center.DistanceTo(corner), center.DistanceTo(opposite)));
        }
        // Quantized sizing avoids rebuilding the subdivided mesh from minor
        // far-corner roundoff. The extra padding covers the snapped center.
        float span = Mathf.Max(256f, Mathf.Ceil((radius * 2 + 8f) / 64f) * 64f);
        if (!Mathf.IsEqualApprox(plane.Size.X, span))
        {
            plane.Size = new Vector2(span, span);
            if(plane.Material is ShaderMaterial material)
                material.SetShaderParameter("ocean_span",plane.SubdivideWidth>0?span:0f);
        }
        SelectOceanMaterial(plane,center);
        if(ocean_shore_detail&&camera is not null&&oceanProjectionFar!=camera.Far)
        {
            oceanProjectionFar=camera.Far;
            oceanBaseMaterial?.SetShaderParameter("ocean_camera_far",oceanProjectionFar);
            oceanRefractedMaterial?.SetShaderParameter("ocean_camera_far",oceanProjectionFar);
        }
        // Both one- and two-metre near grids remain world-aligned when
        // snapping on the two-metre lattice. Phase is always world anchored.
        float x=Mathf.Floor(center.X/OceanGridStep)*OceanGridStep;
        float z=Mathf.Floor(center.Z/OceanGridStep)*OceanGridStep;
        var snapped=new Vector3(x,(float)water_level,z);
        if(_water.GlobalPosition!=snapped)_water.GlobalPosition=snapped;
        UpdateOceanShoreEffects(center);
    }
}
