using Godot;
using System;
using System.Diagnostics;
using PredatorIsle.Terrain;
using PredatorIsle.Rendering;
using PredatorIsle.Player;
using PredatorIsle.Caves;
using GDictionary = Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

/// <summary>Runs the preserved planner and the C# port against identical moving cuts.</summary>
public partial class MigrationChecks : Node
{
    private int _checks;
    private string _mode = "general";
    public override async void _Ready()
    {
        Node? activeFlightWorld=null;
        try
        {
            // A renderer-specific regression must not pass on a different
            // renderer after a silent driver fallback.
            string? requestedRenderer=System.Environment.GetEnvironmentVariable("PREDATOR_ISLE_TEST_RENDER_METHOD");
            if (requestedRenderer is "gl_compatibility" or "forward_plus" or "mobile")
            {
                Require(DisplayServer.GetName()!="headless","Renderer-specific migration check requires a graphical display");
                string actualRenderer=RenderingServer.GetCurrentRenderingMethod();
                Require(actualRenderer==requestedRenderer,
                    $"Requested renderer {requestedRenderer}, but Godot initialized {actualRenderer}");
                GD.Print($"Renderer check: {actualRenderer}, adapter: {RenderingServer.GetVideoAdapterName()}");
            }
            if (Array.IndexOf(OS.GetCmdlineUserArgs(), "cave-forecast-transition") >= 0)
            {
                await CaveRegionTransitionCheck.RunForecast(this,Require);
                GD.Print($"Cave forecast transition checks passed: {_checks}");
                await Finish();return;
            }
            if (Array.IndexOf(OS.GetCmdlineUserArgs(), "cave-region-transition") >= 0)
            {
                await CaveRegionTransitionCheck.Run(this,Require);
                GD.Print($"Cave region transition checks passed: {_checks}");
                await Finish();return;
            }
            if (Array.IndexOf(OS.GetCmdlineUserArgs(), "cave-region-profile") >= 0)
            {
                CaveDiscoveryChecks.ProfileProductionRegions(Require);
                await Finish();return;
            }
            if (Array.IndexOf(OS.GetCmdlineUserArgs(), "capture-cave-layout-baseline") >= 0)
            {
                _mode="cave-layout-baseline-capture";
                var evidence=CaveLayoutBaselineCapture.Run(Require);
                MigrationEvidence.Write(_mode,_checks,true,evidence);
                GD.Print($"Cave candidate layout baseline captured with {_checks} independent determinism checks");
                await Finish();return;
            }
            if (Array.IndexOf(OS.GetCmdlineUserArgs(), "parallel-entrance-production") >= 0)
            {
                CaveDiscoveryChecks.ProductionEntrancePartParity(Require);
                GD.Print($"Production entrance part checks passed: {_checks}");
                await Finish();return;
            }
            if (Array.IndexOf(OS.GetCmdlineUserArgs(), "parallel-discovery-production") >= 0)
            {
                CaveDiscoveryChecks.ProductionImportParity(Require);
                GD.Print($"Production cave region import checks passed: {_checks}");
                await Finish();return;
            }
            if (Array.IndexOf(OS.GetCmdlineUserArgs(), "cave-native-collision-only") >= 0)
            {
                _mode="cave-native-collision";
                var fixture=new Node3D();AddChild(fixture);
                try{await CaveParentCollisionChecks.Run(fixture,Require);}
                finally{fixture.QueueFree();}
                MigrationEvidence.Write(_mode,_checks,true);
                GD.Print($"Cave native collision checks passed: {_checks}");
                await Finish();return;
            }
            if (Array.IndexOf(OS.GetCmdlineUserArgs(), "cave-entrance-admission-only") >= 0)
            {
                CaveEntranceAdmissionChecks.Run(this,Require);
                GD.Print($"Cave entrance admission checks passed: {_checks}");
                await Finish();return;
            }
            if (Array.IndexOf(OS.GetCmdlineUserArgs(), "cave-ocean-render") >= 0)
            {
                Require(DisplayServer.GetName()!="headless","Cave ocean rendering requires a graphical renderer");
                await CaveOceanPublicationChecks.RunRender(this,Require);
                GD.Print($"Cave ocean render checks passed: {_checks}");
                await Finish();return;
            }
            if (Array.IndexOf(OS.GetCmdlineUserArgs(), "cave-ocean-publication") >= 0)
            {
                CaveOceanPublicationChecks.Run(Require);
                GD.Print($"Cave ocean publication checks passed: {_checks}");
                await Finish();return;
            }
            if (Array.IndexOf(OS.GetCmdlineUserArgs(), "ocean-coverage") >= 0)
            {
                var world = GD.Load<PackedScene>("res://scenes/main.tscn").Instantiate();
                AddChild(world);
                var terrain = world.GetNode<ChunkTerrain>("Terrain");
                var oceanCamera = world.GetNode<Camera3D>("FreeCamera");
                var ocean = terrain.GetNode<MeshInstance3D>("InfiniteWater");
                for (int heading = 0; heading < 360; heading += 15)
                {
                    oceanCamera.GlobalPosition = new Vector3(3874 + heading * 250, 6151, 30059);
                    oceanCamera.RotationDegrees = new Vector3(-15, heading, 0);
                    terrain._update_water_position();
                    var bounds = ocean.GetAabb();
                    var screen = GetViewport().GetVisibleRect();
                    for (int y = 0; y <= 8; y++)
                    for (int x = 0; x <= 8; x++)
                    {
                        var pixel = screen.Position + screen.Size * new Vector2(x / 8f, y / 8f);
                        var ray = oceanCamera.ProjectPosition(pixel, oceanCamera.Far) - oceanCamera.GlobalPosition;
                        float hit = (ocean.GlobalPosition.Y - oceanCamera.GlobalPosition.Y) / ray.Y;
                        if (hit is < 0 or > 1 || !float.IsFinite(hit)) continue;
                        var local = ocean.ToLocal(oceanCamera.GlobalPosition + ray * hit);
                        Require(local.X >= bounds.Position.X && local.X <= bounds.End.X &&
                            local.Z >= bounds.Position.Z && local.Z <= bounds.End.Z, "Visible ray missed the ocean mesh");
                    }
                }
                Require(_checks > 100, "Ocean fixture did not exercise visible rays");
                GD.Print($"Ocean coverage passed for {_checks} high-altitude rays across 24 headings");
                await Finish();
                return;
            }
            if(Array.IndexOf(OS.GetCmdlineUserArgs(),"stratigraphy-only")>=0)
            {
                _mode="stratigraphy";var evidence=CaveStratigraphyChecks.Run(Require);
                CaveErosionPlanChecks.Run(Require);CaveGeologicalNavigationChecks.Run(Require);
                MigrationEvidence.Write(_mode,_checks,true,evidence);
                GD.Print($"World stratigraphy checks passed: {_checks}");
                await Finish();return;
            }
            if(Array.IndexOf(OS.GetCmdlineUserArgs(),"surface-opening-only")>=0)
            {
                _mode="surface-opening";CaveSurfaceOpeningFieldChecks.Run(Require);
                MigrationEvidence.Write(_mode,_checks,true,CaveSurfaceOpeningFieldChecks.Measurements);
                GD.Print($"Geological surface opening checks passed: {_checks}");
                await Finish();return;
            }
            if(Array.IndexOf(OS.GetCmdlineUserArgs(),"geological-field-only")>=0)
            {
                _mode="geological-field";CaveGeologicalFieldChecks.Run(Require);
                MigrationEvidence.Write(_mode,_checks,true);GD.Print($"Geological field checks passed: {_checks}");
                await Finish();return;
            }
            if(Array.IndexOf(OS.GetCmdlineUserArgs(),"geological-entrance-only")>=0)
            {
                _mode="geological-entrance";CaveGeologicalEntranceChecks.Run(Require);
                var evidence=CaveGeologicalEntranceChecks.Production(Require);
                MigrationEvidence.Write(_mode,_checks,true,evidence);
                GD.Print($"Geological entrance checks passed: {_checks}");
                await Finish();return;
            }
            if(Array.IndexOf(OS.GetCmdlineUserArgs(),"mesh-integrity-only")>=0)
            {
                _mode="mesh-integrity";CaveMeshIntegrityChecks.Run(Require);
                MigrationEvidence.Write(_mode,_checks,true,CaveMeshIntegrityChecks.Measurements);
                GD.Print($"Geological mesh integrity checks passed: {_checks}");
                await Finish();return;
            }
            if(Array.IndexOf(OS.GetCmdlineUserArgs(),"cave-integration-only")>=0)
            {
                _mode="cave-integration";
                CaveEntranceMaterialEncodingChecks.Run(Require);
                CaveSettingsChecks.Run(Require);CaveDefinitionChecks.Run(Require);
                CaveSurfaceCutChecks.Run(Require);CaveContextChecks.Run(Require);
                CaveTransactionChecks.Run(this,Require);CaveRendererChecks.Run(this,Require);
                CaveFrontierChecks.Run(this,Require);SurfaceBatchChecks.Run(Require);
                MigrationEvidence.Write(_mode,_checks,true);GD.Print($"Cave streaming integration checks passed: {_checks}");
                await Finish();return;
            }
            if(Array.IndexOf(OS.GetCmdlineUserArgs(),"cave-material-encoding-only")>=0)
            {
                _mode="cave-material-encoding";var evidence=CaveEntranceMaterialEncodingChecks.Run(Require);
                MigrationEvidence.Write(_mode,_checks,true,evidence);
                GD.Print($"Entrance material encoding checks passed: {_checks}");
                await Finish();return;
            }
            if(Array.IndexOf(OS.GetCmdlineUserArgs(),"cave-authority-only")>=0)
            {
                _mode="cave-authority";var evidence=await CaveAuthorityChecks.Run(this,Require);
                MigrationEvidence.Write(_mode,_checks,true,evidence);
                GD.Print($"Authoritative cave checks passed: {_checks}");
                await Finish();return;
            }
            if(Array.IndexOf(OS.GetCmdlineUserArgs(),"cave-lifetime-only")>=0)
            {
                _mode="cave-lifetime";var evidence=CaveLifetimeChecks.Run(Require);
                MigrationEvidence.Write(_mode,_checks,true,evidence);
                GD.Print($"Cave resource lifetime checks passed: {_checks}");
                await Finish();return;
            }
            if(Array.IndexOf(OS.GetCmdlineUserArgs(),"cave-stopped-stream-only")>=0)
            {
                _mode="cave-stopped-stream";var evidence=await CaveStoppedStreamChecks.Run(this,Require);
                MigrationEvidence.Write(_mode,_checks,true,evidence);
                GD.Print($"Stopped cave stream ownership checks passed: {_checks}");
                await Finish();return;
            }
            if(Array.IndexOf(OS.GetCmdlineUserArgs(),"cave-exploration-only")>=0)
            {
                _mode="cave-exploration";var evidence=CaveExplorationChecks.Run(Require);
                MigrationEvidence.Write(_mode,_checks,true,evidence);
                GD.Print($"Cave long exploration checks passed: {_checks}");
                await Finish();return;
            }
            if (Array.IndexOf(OS.GetCmdlineUserArgs(), "cave-fast-path-only") >= 0)
            {
                CaveFastPathChecks.Run(Require);
                GD.Print($"Cave fast path checks passed: {_checks}");
                await Finish();return;
            }
            if (Array.IndexOf(OS.GetCmdlineUserArgs(), "cave-smoothing") >= 0)
            {
                CaveMesherOptimizationChecks.RunSmoothing(Require);
                GD.Print($"Passed {_checks} cave smoothing checks");
                GetTree().Quit();
                return;
            }
            bool bakeCaves=Array.IndexOf(OS.GetCmdlineUserArgs(),"bake-startup-caves")>=0;
            bool verifyBakedCaves=Array.IndexOf(OS.GetCmdlineUserArgs(),"verify-startup-caves")>=0;
            bool probeBakedCave=Array.IndexOf(OS.GetCmdlineUserArgs(),"cave-bake-payload-probe")>=0;
            bool probeAllBakedCaves=Array.IndexOf(OS.GetCmdlineUserArgs(),"cave-bake-payload-cohort")>=0;
            if(bakeCaves||verifyBakedCaves||probeBakedCave||probeAllBakedCaves)
            {
                var world=GD.Load<PackedScene>("res://scenes/main.tscn").Instantiate();
                AddChild(world);
                var terrain=world.GetNode<ChunkTerrain>("Terrain");
                using var work=terrain.GetNode<CaveStreamer>("CaveStreaming").worker()!;
                string signature=work.MapSignature();
                if(probeBakedCave||probeAllBakedCaves)
                {
                    _mode=probeAllBakedCaves?"cave-bake-payload-cohort":"cave-bake-payload-probe";
                    string path="";
                    foreach(string argument in OS.GetCmdlineUserArgs())
                        if(argument.StartsWith("entrance-bake=",StringComparison.Ordinal))path=argument["entrance-bake=".Length..];
                    if(!probeAllBakedCaves&&path.Length==0)
                    {using var fixture=CaveSavedEntranceFixture.Load(minimumColumns:1);path=fixture.Path;}
                    var evidence=probeAllBakedCaves?CaveBakePayloadProbe.RunAll(work,signature,Require):
                        CaveBakePayloadProbe.Run(work,signature,path,Require);
                    MigrationEvidence.Write(_mode,_checks,true,evidence);
                    GD.Print($"Exact entrance payload probe passed: {_checks} checks");
                    await Finish();return;
                }
                _mode=bakeCaves?"bake-startup-caves":"verify-startup-caves";
                CavePersistentDataChecks.VerifyInvalidation(terrain._settings_snapshot,terrain.cave_settings,terrain.world_seed,terrain.water_level,Require);
                var persistentRows=new Godot.Collections.Array();
                for(int z=-1;z<=1;z++) for(int x=-1;x<=1;x++)
                {
                    var cell=new Vector2I(x,z);
                    var map=work.discover(cell);
                    Require(!map.ContainsKey("error")&&!map.ContainsKey("local_only")&&map.ContainsKey("cells"),
                        "Canonical startup discovery failed at "+cell);
                    if(bakeCaves)
                    {
                        using var resource=new Resource();
                        byte[] mapBytes=CaveWorkload.StartupMapBytes(map);
                        resource.SetMeta("map",mapBytes);
                        resource.SetMeta("map_sha256",Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(mapBytes)));
                        work.BakeEntranceGeometry(map,signature);
                        resource.SetMeta("signature",signature);
                        Require(ResourceSaver.Save(resource,CaveWorkload.StartupMapPath(cell),ResourceSaver.SaverFlags.Compress)==Error.Ok,"Saving startup cave map failed");
                    }
                    else
                    {
                        var cached=work.ReadStartupMap(cell);
                        Require(cached!=null,"Startup cave map absent or stale at "+cell);
                        Require(CaveWorkload.StartupMapBytes(map).AsSpan().SequenceEqual(CaveWorkload.StartupMapBytes(cached!)),
                            "Baked map changed the complete canonical cave graph at "+cell);
                        Require(work.use_bundle(cached!),"Baked canonical cave field failed at "+cell);
                        var loaded=work.discover_step(cell,1,0);
                        Require(!loaded.ContainsKey("local_only")&&!loaded.ContainsKey("discovery_pending")&&
                            loaded.ContainsKey("baked_signature")&&CaveWorkload.StartupMapBytes(loaded).AsSpan().SequenceEqual(CaveWorkload.StartupMapBytes(map)),
                            "Startup production discovery did not publish the verified complete halo at "+cell);
                        var row=CavePersistentDataChecks.VerifyEntrances(work,map,signature,Require);row["region"]=cell;persistentRows.Add(row);
                    }
                    GD.Print($"STARTUP_CAVE_MAP {cell}: {map["entrances"].AsGodotArray().Count} mouths; signature={signature}");
                }
                MigrationEvidence.Write(_mode,_checks,true,new GDictionary{["signature"]=signature,["regions"]=persistentRows});
                GD.Print($"Startup cave {(bakeCaves?"bake":"verification")} passed: {_checks} checks");
                await Finish();return;
            }
            if(Array.IndexOf(OS.GetCmdlineUserArgs(),"cave-graph-export")>=0)
            {
                using var work=new CaveWorkload();
                Require(work.configure(GD.Load<Resource>("res://config/world/terrain_settings.tres"),GD.Load<Resource>("res://config/caves/cave_settings.tres"),73921,0),"Cave survey configuration rejected");
                var bundle=work.discover(Vector2I.Zero);
                Require(!bundle.ContainsKey("error"),"Cave survey discovery failed");
                var report=CaveGraphDiagnostics.Build(bundle["regions"].AsGodotArray(),bundle["connections"].AsGodotArray());
                using var output=Godot.FileAccess.Open("user://cave_debug_graph.json",Godot.FileAccess.ModeFlags.Write);
                Require(output!=null,"Cannot write cave graph report");output!.StoreString(Json.Stringify(report,"  "));
                GD.Print("Cave graph report: "+ProjectSettings.GlobalizePath("user://cave_debug_graph.json"));
                await Finish();return;
            }
            if (Array.IndexOf(OS.GetCmdlineUserArgs(),"tributary-layouts") >= 0 ||
                Array.IndexOf(OS.GetCmdlineUserArgs(),"cave-quality-only") >= 0 ||
                Array.IndexOf(OS.GetCmdlineUserArgs(),"cave-mouths-only") >= 0)
            {
                _mode="cave-quality";
                CaveGenerationQualityChecks.Run(Require,Array.IndexOf(OS.GetCmdlineUserArgs(),"extended-cave-quality")>=0);
                MigrationEvidence.Write(_mode,_checks,true,CaveGenerationQualityChecks.Measurements);
                await Finish();return;
            }
            if (Array.IndexOf(OS.GetCmdlineUserArgs(),"distance-key") >= 0)
            {
                var hud = new CanvasLayer { Name = "Interface" };
                AddChild(hud);
                var label = new Label { Name = "RayDistance" };
                hud.AddChild(label);
                var probeCamera = new FreeCamera();
                AddChild(probeCamera);
                probeCamera.Rotation = Vector3.Zero;
                var wall = new StaticBody3D { Position = new Vector3(0,0,-11) };
                wall.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(4,4,2) } });
                AddChild(wall);
                async System.Threading.Tasks.Task PressV()
                {
                    var key = new InputEventKey { PhysicalKeycode = Key.V, Pressed = true };
                    probeCamera._UnhandledInput(key);
                    for(int i=0;i<3;i++) await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                }
                await PressV();
                Require(label.Text == $"Distance  {10:0.00} m","Expected 10 m wall hit, got "+label.Text);
                probeCamera.RotateY(Mathf.Pi);
                await PressV();
                Require(label.Text == "No collision in range","Miss retained the previous hit");
                GD.Print("V measured the wall at 10.00 m and reported a miss facing away");
                await Finish();return;
            }
            if(Array.IndexOf(OS.GetCmdlineUserArgs(),"airborne-entrance")>=0)
            {
                _mode="airborne-entrance";
                CaveEntranceInterestChecks.Run(Require);
                using var stream=new CaveStreamer{configuration=GD.Load<Resource>("res://config/caves/cave_settings.tres")};
                var mouth=new Vector3(380,9,935);
                var entrance=new GDictionary{["point"]=mouth};
                Require(stream.entrance_needed(entrance,mouth+Vector3.Up*1500),"Flight altitude blocked surface entrance");
                foreach(float depth in new[]{40f,100f,400f,1000f})
                    Require(stream.entrance_needed(entrance,mouth+Vector3.Down*depth),"Underground approach blocked resident terrain entrance at depth "+depth);
                Require(!stream.entrance_needed(entrance,mouth+Vector3.Right*1000),"Distant mouth requested");
                Require(!stream.entrance_needed(entrance,Vector3.Inf),"Non-finite entrance interest accepted");
                MigrationEvidence.Write("airborne-entrance",_checks,true);GD.Print($"Entrance altitude/inside interest checks passed: {_checks}");
                stream.Free();
                await Finish();return;
            }
            // Previous diagnostic names remain accepted, but all use the
            // current generated graph rather than retired beach/vault IDs.
            if(Array.Exists(OS.GetCmdlineUserArgs(),arg=>arg is "live-procedural-cave" or "live-cave-from-deep" or "live-rocky-cave" or "live-beach-mouth" or
                "fly-to-beach-mouth" or "live-underground" or "vault-flight"))
            {
                _mode=Array.IndexOf(OS.GetCmdlineUserArgs(),"live-cave-from-deep")>=0?"live-cave-from-deep":"live-procedural-cave";
                var evidence=await CaveLiveOverhaulCheck.Run(this,Require);
                MigrationEvidence.Write(_mode,_checks,true,evidence);
                await Finish();return;
            }
            var flightArg=Array.Find(OS.GetCmdlineUserArgs(),arg=>arg.StartsWith("interior-flight="));
            if(flightArg!=null){
                int seed=int.Parse(flightArg.Split('=')[1]);
                _mode="cave-flight-"+seed;
                string? captureArgument=Array.Find(OS.GetCmdlineUserArgs(),arg=>arg.StartsWith("capture-dir="));
                string captureDirectory=captureArgument is null?ProjectSettings.GlobalizePath("res://.godot/cave-visual-evidence"):
                    ProjectSettings.GlobalizePath(captureArgument[12..]);
                if(DisplayServer.GetName()!="headless")System.IO.Directory.CreateDirectory(captureDirectory);
                GD.Print($"Cave flight {seed}: creating live scene, renderer={DisplayServer.GetName()}");
                // The normal game starts maximized. In Xvfb that previously
                // overrode --windowed --resolution 320x180 and rasterized
                // 1280x1024 instead (22.76 times the intended pixel count).
                // Explicit runner sizing applies only to this test, before
                // loading any world or starting the entrance timing gate.
                string? renderSize=System.Environment.GetEnvironmentVariable("PREDATOR_ISLE_TEST_FLIGHT_RENDER_SIZE");
                Vector2I? expectedRenderSize=null;
                if(!string.IsNullOrEmpty(renderSize))
                {
                    var dimensions=renderSize.Split('x');
                    Require(DisplayServer.GetName()!="headless"&&dimensions.Length==2,
                        "Explicit flight render size requires a graphical display and WIDTHxHEIGHT");
                    if(!int.TryParse(dimensions[0],out int width)||!int.TryParse(dimensions[1],out int height)||
                        width<160||width>4096||height<90||height>2160)
                        throw new InvalidOperationException("Invalid explicit flight render size: "+renderSize);
                    var root=GetTree().Root;
                    var desired=new Vector2I(width,height);
                    root.Mode=Window.ModeEnum.Windowed;
                    root.ContentScaleMode=Window.ContentScaleModeEnum.Disabled;
                    root.Size=desired;
                    for(int frame=0;frame<3;frame++)
                        await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                    await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                    var actual=new Vector2I(root.GetTexture().GetWidth(),root.GetTexture().GetHeight());
                    Require(root.Size==desired&&actual==desired&&root.GetVisibleRect().Size==(Vector2)desired,
                        $"Requested flight render target {desired}; actual window={root.Size}, texture={actual}, viewport={root.GetVisibleRect().Size}");
                    expectedRenderSize=desired;
                    GD.Print($"FLIGHT_RENDER_TARGET window={root.Size} texture={actual} adapter={RenderingServer.GetVideoAdapterName()}");
                }
                if(Array.IndexOf(OS.GetCmdlineUserArgs(),"prepare-terrain")>=0)
                {
                    await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                    bool inspectionLight=Array.IndexOf(OS.GetCmdlineUserArgs(),"game-lighting")<0;
                    await TerrainShaderPreparation.Prepare(GetTree(),GD.Load<Resource>("res://config/world/terrain_settings.tres"),
                        prepareInspectionLight:inspectionLight);
                    if(DisplayServer.GetName()!="headless")
                    {
                        var prepared=GetTree().Root.GetMeta("terrain_shader_preparation").AsGodotDictionary();
                        Require(prepared["cave_shader_prepared"].AsBool()&&prepared["cave_entry_shader_prepared"].AsBool(),
                            "Rendered flight did not actually draw the production cave and entrance warm-up meshes");
                        var stages=prepared["draw_stages"].AsGodotDictionary();
                        Require(prepared["production_texture_formats"].AsBool(),"Warm-up did not use production sampler formats");
                        foreach(string stage in inspectionLight?
                            new[]{"terrain_packed","terrain_gpu_grid","terrain_parent_cut","terrain_packed_local_light","terrain_gpu_grid_local_light"}:
                            new[]{"terrain_packed","terrain_gpu_grid","terrain_parent_cut"})
                            Require(stages[stage].AsGodotDictionary()["changed_center_pixels"].AsInt32()>0,
                                "Shader warm-up did not render "+stage);
                        GD.Print("FLIGHT_SHADER_WARMUP "+Json.Stringify(stages));
                        Require(stages.TryGetValue("grass_coast_parity",out var parity),
                            "The grass/coast-only production entrance shader was not rendered");
                        using var compared=parity.AsGodotDictionary();
                        Require(compared["compared_pixels"].AsInt32()==144&&
                            compared["maximum_rgb_error"].AsDouble()<=.025&&compared["mean_rgb_error"].AsDouble()<=.006,
                            "Grass/coast entrance specialization changed the rendered material");
                    }
                }
                var world=GD.Load<PackedScene>("res://scenes/main.tscn").Instantiate();
                activeFlightWorld=world;
                var terrain=world.GetNode<ChunkTerrain>("Terrain");
                terrain.world_seed=seed;
                AddChild(world);
                if(DisplayServer.GetName()!="headless"&&Array.IndexOf(OS.GetCmdlineUserArgs(),"prepare-terrain")>=0)
                {
                    var prepared=GetTree().Root.GetMeta("terrain_shader_preparation").AsGodotDictionary();
                    Require(terrain._terrain_material.Shader==prepared["shader"].As<Shader>(),
                        "The world selected a different terrain shader than its startup warm-up");
                    foreach(var item in new[]{("cave_surface_payload",Image.Format.Rgbaf),("cave_cut_mask",Image.Format.R8),
                        ("flight_coverage",Image.Format.Rgbaf),("middle_coverage",Image.Format.Rgbaf),("extension_payload",Image.Format.Rgba8)})
                    {
                        using var reference=terrain._terrain_material.GetShaderParameter(item.Item1);
                        var texture=reference.AsGodotObject() as ImageTexture;
                        Require(texture is not null&&texture.GetFormat()==item.Item2,
                            "Initial terrain material lacks the live-format sampler "+item.Item1);
                    }
                }
                GD.Print($"Cave flight {seed}: live scene ready, locating generated entrance");
                var caves=terrain.GetNode<CaveStreamer>("CaveStreaming");
                var flightCamera=world.GetNode<Camera3D>("FreeCamera");
                bool gameLighting=Array.IndexOf(OS.GetCmdlineUserArgs(),"game-lighting")>=0;
                if(!gameLighting)flightCamera.AddChild(new OmniLight3D {OmniRange=35,LightEnergy=2});
                using var work=caves.worker()!;
                GDictionary map=new();
                GDictionary? entrance=null;
                for(int x=1;x<8;x++){
                    map=work.BuildLocalMap(new Vector2I(x,0));
                    foreach(var raw in map["entrances"].AsGodotArray())
                    {
                        var candidate=raw.AsGodotDictionary();
                        if(candidate.ContainsKey("access")){entrance=candidate;break;}
                    }
                    if(entrance is not null)break;
                }
                Require(entrance is not null,
                    "Fixed interior-flight region schedule contained no admitted walking entrance for seed "+seed);
                if(entrance is null)throw new InvalidOperationException("No walking entrance");
                var path=entrance["access"].AsGodotDictionary()["points"].AsVector3Array();
                // Follow the entrance through its buried junction into an adjoining passage.
                var route=new System.Collections.Generic.List<Vector3>(path);
                var region=map["regions"].AsGodotArray()[0].AsGodotDictionary();
                string destination=entrance["access"].AsGodotDictionary()["to"].AsString();
                foreach(var item in region["edges"].AsGodotArray()){
                    var next=item.AsGodotDictionary();
                    if(next["entrance"].AsBool() || next["from"].AsString()!=destination)continue;
                    var stations=next["points"].AsVector3Array();
                    if(stations.Length<2 || stations[0].DistanceTo(route[^1])>1)continue;
                    route.AddRange(stations[1..Math.Min(stations.Length,40)]);
                    break;
                }
                path=route.ToArray();
                var columns=entrance["columns"].AsGodotDictionary();
                GD.Print($"Cave flight {seed}: selected mouth {path[0]}, route stations={path.Length}");
                if (Array.IndexOf(OS.GetCmdlineUserArgs(), "exit-from-below") >= 0)
                {
                    _mode="cave-exit-"+seed;
                    // Start in the surveyed tunnel without visiting this surface or opening the cut first.
                    var underground = Array.FindIndex(path, p =>
                        path[0].DistanceTo(p) >= 30 && terrain.get_height_at(p) - p.Y >= 10);
                    Require(underground > 0, "Exit fixture has no approach below terrain");
                    flightCamera.GlobalPosition = path[underground] + Vector3.Up * 2;
                    flightCamera.LookAt(path[underground-1] + Vector3.Up * 2);
                    ulong entered = Time.GetTicksMsec();
                    if(Array.IndexOf(OS.GetCmdlineUserArgs(),"trace")>=0)GD.Print($"Underground exit timing started at {entered} ms");
                    while (caves._surface_transaction?.committed != true ||
                           !System.Linq.Enumerable.All(columns.Keys, key => caves._surface_columns.ContainsKey(key)))
                    {
                        Require(caves.underground_interest(flightCamera.GlobalPosition), "Exit test left the cave before publication");
                        Require(Time.GetTicksMsec() - entered < 15000, "Exit stayed sealed below ground: " + caves.surface_status);
                        ulong beforeFrame=Time.GetTicksMsec();
                        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                        if(Array.IndexOf(OS.GetCmdlineUserArgs(),"trace")>=0 && Time.GetTicksMsec()-beforeFrame>500)
                            GD.Print($"Exit frame interval {Time.GetTicksMsec()-beforeFrame} ms, cave status={caves.surface_status}");
                    }
                    Require(Time.GetTicksMsec()-entered<15000,
                        "Exit took too long to open from below, including the publication frame");
                    ulong openingMilliseconds=Time.GetTicksMsec()-entered;
                    GD.Print($"Seed {seed}: Exit {path[0]} opened from below in {openingMilliseconds} ms at {flightCamera.GlobalPosition}");
                    await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
                    var space = flightCamera.GetWorld3D().DirectSpaceState;
                    var interior = path[underground] + Vector3.Up * 2;
                    using var floorProbe = PhysicsRayQueryParameters3D.Create(interior, interior + Vector3.Down * 12);
                    var floorHit=space.IntersectRay(floorProbe);
                    Require(floorHit.Count > 0&&floorHit["collider"].AsGodotObject() is StaticBody3D body&&body.Name=="CaveCollision",
                        "Published exit has no actual cave collision floor");
                    Vector3 outside = path[0] + Vector3.Up * 4;
                    for (int i = underground; i >= 0; i--)
                    {
                        Vector3 target = i > 0 ? path[i - 1] + Vector3.Up * 2 : outside;
                        var from = flightCamera.GlobalPosition;
                        if (new Vector2(from.X - target.X, from.Z - target.Z).LengthSquared() > .001f)
                            flightCamera.LookAt(target);
                        for (int frame = 1; frame <= 6; frame++)
                        {
                            flightCamera.GlobalPosition = from.Lerp(target, frame / 6f);
                            Require(caves._surface_transaction?.committed == true &&
                                System.Linq.Enumerable.All(columns.Keys, key => caves._surface_columns.ContainsKey(key)),
                                "Exit closed again during ascent");
                            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                        }
                    }
                    if (DisplayServer.GetName() != "headless")
                    {
                        flightCamera.LookAt(path[underground] + Vector3.Up * 2);
                        // Let the terrain around the mouth finish its normal startup pass
                        // before capturing the surface. The timing above ends at publication.
                        await ToSignal(GetTree().CreateTimer(3), SceneTreeTimer.SignalName.Timeout);
                        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                        GetViewport().GetTexture().GetImage().SavePng(
                            System.IO.Path.Combine(captureDirectory, $"cave-exit-{seed}.png"));
                    }
                    MigrationEvidence.Write(_mode,_checks,true,new GDictionary{
                        ["seed"]=seed,["mouth"]=path[0],["cold_underground_start"]=interior,
                        ["opened_from_below_ms"]=(long)openingMilliseconds,["ascent_frames"]=(underground+1)*6,
                        ["collision_owner"]="CaveCollision",["entrance_dropouts"]=0,
                        ["scope"]="Cold underground entrance publication, actual cave floor ray and camera ascent. Headless execution does not establish visual appearance, manual fly-through or rendered frame pacing."});
                    world.QueueFree();
                    await Finish();return;
                }
                bool flyIn=Array.IndexOf(OS.GetCmdlineUserArgs(),"approach")>=0;
                flightCamera.GlobalPosition=path[0]+new Vector3(0,flyIn?65:12,flyIn?450:2);
                flightCamera.LookAt(path[0]);
                ulong start=Time.GetTicksMsec(),ground=0,lastWaitTrace=start;
                ulong startFrame=Engine.GetProcessFrames(),lastFrame=startFrame;
                var tile=terrain.world_to_chunk(path[0]);
                while(caves._surface_transaction?.committed!=true || !System.Linq.Enumerable.All(columns.Keys,key=>caves._surface_columns.ContainsKey(key))){
                    await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                    if(flyIn){
                        float remaining=Math.Max(0,450-(Time.GetTicksMsec()-start)*.035f);
                        flightCamera.GlobalPosition=path[0]+new Vector3(0,65,remaining+2);
                        flightCamera.LookAt(path[0]);
                    }
                    if(expectedRenderSize is Vector2I intended)
                    {
                        var viewport=GetViewport();
                        Require(viewport.GetVisibleRect().Size==(Vector2)intended&&
                            new Vector2I(viewport.GetTexture().GetWidth(),viewport.GetTexture().GetHeight())==intended,
                            "Rendered flight target changed after verified startup sizing");
                    }
                    if(ground==0 && terrain.HasVisibleGround(tile))ground=Time.GetTicksMsec();
                    if(Array.IndexOf(OS.GetCmdlineUserArgs(),"trace")>=0&&Time.GetTicksMsec()-lastWaitTrace>=5000)
                    {
                        lastWaitTrace=Time.GetTicksMsec();
                        var ringProgress=terrain.get_ring_progress();var ringSummary=new GDictionary();
                        foreach(string key in new[]{"complete","active","jobs","fine_preview_nodes","preview_idle_skips",
                            "preview_rebuilds","terrain_worker_demand","terrain_urgent_worker_needed","terrain_worker_allowance","publication_wait"})
                            if(ringProgress.TryGetValue(key,out var value))ringSummary[key]=value;
                        ulong frame=Engine.GetProcessFrames();
                        GD.Print("CAVE_FLIGHT_WAIT "+Json.Stringify(new GDictionary{["elapsed_ms"]=lastWaitTrace-start,
                            ["process_frames"]=frame-startFrame,["frames_since_report"]=frame-lastFrame,
                            ["render_setup_cpu_ms"]=RenderingServer.GetFrameSetupTimeCpu(),
                            ["process_elapsed_ms"]=Performance.GetMonitor(Performance.Monitor.TimeProcess)*1000,
                            ["entrance"]=caves.EntranceDiagnostics,["publication"]=caves.PartitionReadinessDiagnostics,
                            ["rim"]=terrain.CaveRimDiagnostics(columns),["terrain"]=ringSummary}));
                        lastFrame=frame;
                    }
                    if(Time.GetTicksMsec()-start>=90000)
                    {
                        caves.debug_export_graph();
                        // Keep complete failed-frame evidence with the
                        // actual CI artifacts, rather than in user:// only.
                        using var report=Godot.FileAccess.Open("res://data/cave-flight-timeout.json",Godot.FileAccess.ModeFlags.Write);
                        report?.StoreString(Json.Stringify(new GDictionary{["cave"]=caves.debug_graph(),["terrain"]=terrain.get_ring_progress(),
                            ["renderer"]=RenderingServer.GetCurrentRenderingMethod(),["device"]=RenderingServer.GetVideoAdapterName(),
                            ["directional_shadow_size"]=ProjectSettings.GetSettingWithOverride("rendering/lights_and_shadows/directional_shadow/size"),
                            ["viewport"]=GetViewport().GetVisibleRect().Size}, "  "));
                    }
                    Require(Time.GetTicksMsec()-start<90000,"Entrance timeout "+caves.surface_status+" "+caves.debug_text()+" "+caves.last_error+" "+caves.discovery_progress+" region="+caves._region+" mouth="+path[0]+" owner="+caves._surface_columns+" expected="+columns);
                }
                ulong open=Time.GetTicksMsec();
                GD.Print($"Seed {seed}, entrance {path[0]} open {open-start} ms, terrain-to-opening {(ground==0?0:open-ground)} ms");
                GD.Print($"Remaining approach distance {flightCamera.GlobalPosition.Z-path[0].Z:0} m");
                if(caves.DiagnosticsEnabled)caves.debug_export_graph();
                if(DisplayServer.GetName()!="headless")
                {
                    await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                    using var entranceFrame=GetViewport().GetTexture().GetImage();
                    Require(entranceFrame.SavePng(System.IO.Path.Combine(captureDirectory,$"cave-flight-{seed}-published.png"))==Error.Ok,
                        "Could not save the actual published entrance before its timing acceptance gate");
                }
                Require(ground==0 || open-ground<=3000,"Entrance appeared late relative to visible ground");
                _mode="cave-flight-"+seed;
                int samples=0,flightFrames=0;
                var flightEvidence=new Godot.Collections.Array();
                for(int i=1;i<path.Length;i++){
                    var from=path[i-1]+Vector3.Up*2;
                    var to=path[i]+Vector3.Up*2;
                    flightCamera.LookAt(to);
                    for(int j=1;j<=3;j++){
                        flightCamera.GlobalPosition=from.Lerp(to,j/3f);
                        await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                        flightFrames++;
                        Require(terrain.last_error.Length==0&&caves.last_error.Length==0,
                            "Interior flight streaming failed: "+terrain.last_error+" "+caves.last_error);
                    }
                    if(i<3 || (i!=path.Length/2 && i!=path.Length-1 && i!=path.Length/3))continue;
                    ulong deadline=Time.GetTicksMsec()+45000;
                    var space=flightCamera.GetWorld3D().DirectSpaceState;
                    // A junction can open onto a vault with a floor well below route height.
                    using var floorProbe=PhysicsRayQueryParameters3D.Create(to,to+Vector3.Down*32);
                    bool CaveFloorReady()
                    {
                        var hit=space.IntersectRay(floorProbe);
                        return hit.Count>0&&hit["collider"].AsGodotObject() is StaticBody3D body&&body.Name=="CaveCollision";
                    }
                    while(!CaveFloorReady()){
                        Require(Time.GetTicksMsec()<deadline,"Missing floor at "+to);
                        await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                    }
                    var sampleEvidence=new GDictionary{["position"]=to,["collision_owner"]="CaveCollision"};
                    if(DisplayServer.GetName()!="headless")
                    {
                        await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                        var file=System.IO.Path.Combine(captureDirectory,$"cave-flight-{seed}-{samples}.png");
                        using var image=GetViewport().GetTexture().GetImage();
                        Require(image.SavePng(file)==Error.Ok,"Could not save actual interior flight screenshot");
                        sampleEvidence["capture"]=file;
                    }
                    flightEvidence.Add(sampleEvidence);
                    GD.Print($"Flight sample {samples++}: {to}");
                }
                Require(samples>=2,"Flight did not traverse passage");
                int manualFrames=0,manualCaptures=0;
                if(Array.IndexOf(OS.GetCmdlineUserArgs(),"hold-flight")>=0)
                {
                    Require(DisplayServer.GetName()!="headless","Manual flight requires a graphical viewport");
                    GD.Print("Manual cave inspection: normal free-camera controls; Home captures the actual viewport, End finishes this check.");
                    bool captured=false;
                    while(!Input.IsPhysicalKeyPressed(Key.End))
                    {
                        await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);manualFrames++;
                        Require(terrain.last_error.Length==0&&caves.last_error.Length==0,
                            "Manual flight streaming failed: "+terrain.last_error+" "+caves.last_error);
                        bool capture=Input.IsPhysicalKeyPressed(Key.Home);
                        if(capture&&!captured)
                        {
                            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                            string file=System.IO.Path.Combine(captureDirectory,$"cave-flight-{seed}-manual-{manualCaptures++}.png");
                            using var frame=GetViewport().GetTexture().GetImage();
                            Require(frame.SavePng(file)==Error.Ok,"Could not save manual flight screenshot");
                            flightEvidence.Add(new GDictionary{["capture"]=file,["manual"]=true,
                                ["position"]=flightCamera.GlobalPosition,["look_direction"]=-flightCamera.GlobalBasis.Z});
                            GD.Print("Manual cave capture: "+file+" position="+flightCamera.GlobalPosition);
                        }
                        captured=capture;
                    }
                }
                MigrationEvidence.Write(_mode,_checks,true,new GDictionary{
                    ["seed"]=seed,["mouth"]=path[0],["route_stations"]=path.Length,["flight_frames"]=flightFrames,
                    ["manual_inspection_frames"]=manualFrames,["manual_captures"]=manualCaptures,
                    ["samples"]=flightEvidence,["graphical"]=DisplayServer.GetName()!="headless",
                    ["game_lighting"]=gameLighting,
                    ["renderer"]=RenderingServer.GetCurrentRenderingMethod(),
                    ["render_device"]=RenderingServer.GetVideoAdapterName(),
                    ["directional_shadow_size"]=ProjectSettings.GetSettingWithOverride("rendering/lights_and_shadows/directional_shadow/size"),
                    ["positional_shadow_atlas_size"]=ProjectSettings.GetSettingWithOverride("rendering/lights_and_shadows/positional_shadow/atlas_size"),
                    ["render_resolution"]=GetViewport().GetVisibleRect().Size,
                    ["render_target_pixels"]=new Godot.Collections.Array{GetViewport().GetTexture().GetWidth(),GetViewport().GetTexture().GetHeight()},
                    ["requested_render_resolution"]=expectedRenderSize.HasValue?Variant.From(expectedRenderSize.Value):default(Variant),
                    ["entrance_open_ms"]=open-start,["entrance_after_ground_ms"]=ground==0?0:open-ground,["diagnostics"]=caves.debug_graph(),
                    ["scope"]="Automated camera flight through a generated entrance and adjoining route with actual cave floor collision samples. Headless execution does not establish visual appearance, manual fly-through or rendered frame pacing."});
                world.QueueFree();
                await Finish();return;
            }
            if(Array.IndexOf(OS.GetCmdlineUserArgs(),"world-cave-mouths")>=0)
            {
                using var work=new PredatorIsle.Caves.CaveWorkload();
                Require(work.configure(GD.Load<Resource>("res://config/world/terrain_settings.tres"),
                    GD.Load<Resource>("res://config/caves/cave_settings.tres"),73921,0),"Game cave configuration rejected");
                var position=Vector2I.Zero;
                var region=work.network.region(position);
                for(int radius=1;radius<=2&&!region["valid"].AsBool();radius++)
                    for(int z=-radius;z<=radius&&!region["valid"].AsBool();z++)
                        for(int x=-radius;x<=radius&&!region["valid"].AsBool();x++)
                        {
                            position=new Vector2I(x,z);region=work.network.region(position);
                        }
                Require(region["valid"].AsBool(),"No generated cave network near the origin");
                var bundle=new Godot.Collections.Dictionary{["cell"]=position,["regions"]=new Godot.Collections.Array{region},["connections"]=new Godot.Collections.Array()};
                Require(work.use_bundle(bundle),"Generated network did not compile");
                int mouths=0;bool underground=false;
                foreach(var item in region["edges"].AsGodotArray())
                {
                    var edge=item.AsGodotDictionary();
                    if(!edge["entrance"].AsBool())continue;
                    var points=edge["points"].AsVector3Array();
                    var entry=new Godot.Collections.Dictionary{["point"]=points[0],["access"]=edge};
                    int columns=work.exposed_columns(entry).Count;
                    if(columns is 0 or >64)continue;
                    mouths++;
                    var inside=points[^1]+Vector3.Up*2;
                    var key=(Vector3I)(inside/64).Floor();
                    if (!underground)
                    {
                        var mesh=work.build_cell(key);
                        underground=mesh["valid"].AsBool() && mesh["arrays"].AsGodotArray().Count>0;
                    }
                    GD.Print($"Game terrain entrance {points[0]}, underground cell {key}");

                }
                GD.Print($"Streamable entrances in origin region: {mouths}");
                Require(mouths>=1 && mouths<=3 && underground,"Expected sparse exposed entrances and real underground geometry");
                await Finish();return;
            }
            if(System.Linq.Enumerable.Contains(OS.GetCmdlineUserArgs(),"blob-only")){_mode="blob";BlobRuntimeChecks.Run(this,Require);MigrationEvidence.Write(_mode,_checks,true);GD.Print($"C# blob runtime checks passed: {_checks}");await Finish();return;}
            if(System.Linq.Enumerable.Contains(OS.GetCmdlineUserArgs(),"cave-terrain-seams-only")){_mode="cave-terrain-seams";CaveTerrainSeamChecks.Run(this,Require);MigrationEvidence.Write(_mode,_checks,true);GD.Print($"Cave terrain seam checks passed: {_checks}");await Finish();return;}
            if(System.Linq.Enumerable.Contains(OS.GetCmdlineUserArgs(),"rings-only")){_mode="rings";CaveTerrainSeamChecks.Run(this,Require);TerrainRingChecks.Run(Require);MigrationEvidence.Write(_mode,_checks,true);GD.Print($"C# ring checks passed: {_checks}");await Finish();return;}
            if(System.Linq.Enumerable.Contains(OS.GetCmdlineUserArgs(),"terrain-performance-only")){_mode="terrain-performance";TerrainGenerationPerformanceChecks.Run(Require);MigrationEvidence.Write(_mode,_checks,true,TerrainGenerationPerformanceChecks.Measurements);GD.Print($"C# terrain generation performance checks passed: {_checks}");await Finish();return;}
            if(System.Linq.Enumerable.Contains(OS.GetCmdlineUserArgs(),"sampling-only")){_mode="sampling";TerrainSamplingChecks.Run(Require);TerrainFeatureOptimizationChecks.Run(Require);TerrainTrailBoundsChecks.Run(Require);TerrainHeightFilterChecks.Run(Require);
                var measurements=TerrainSamplingBenchmark.Run();measurements["height_filter"]=TerrainHeightFilterChecks.Measurements;MigrationEvidence.Write(_mode,_checks,true,measurements);GD.Print($"C# terrain sampling checks passed: {_checks}");await Finish();return;}
            if(System.Linq.Enumerable.Contains(OS.GetCmdlineUserArgs(),"sampling-benchmark-only")){_mode="sampling-benchmark";MigrationEvidence.Write(_mode,_checks,true,TerrainSamplingBenchmark.Run());GD.Print("C# terrain sampling benchmark checks passed");await Finish();return;}
            if(System.Linq.Enumerable.Contains(OS.GetCmdlineUserArgs(),"gpu-vertex-only"))
            {
                _mode="gpu-vertex";
                await TerrainGpuSamplerChecks.RunVertex(this,Require);
                MigrationEvidence.Write(_mode,_checks,true,TerrainGpuSamplerChecks.Measurements);
                GD.Print($"C# GPU vertex-bake checks passed: {_checks}");
                await Finish();return;
            }
            if(System.Linq.Enumerable.Contains(OS.GetCmdlineUserArgs(),"gpu-extension-only"))
            {
                _mode="gpu-extension";
                await TerrainGpuExtensionAtlasRenderedChecks.Run(this,Require);
                await TerrainGpuGridControlRenderedChecks.Run(this,Require);
                await TerrainGpuTrailRenderedChecks.Run(this,Require);
                var results=TerrainGpuExtensionAtlasRenderedChecks.Measurements;
                results["grid_control_mask"]=TerrainGpuGridControlRenderedChecks.Measurements;
                results["trail_bounds"]=TerrainGpuTrailRenderedChecks.Measurements;
                MigrationEvidence.Write(_mode,_checks,true,results);
                GD.Print($"C# GPU extension atlas rendered parity checks passed: {_checks}");
                await Finish();return;
            }
            if(System.Linq.Enumerable.Contains(OS.GetCmdlineUserArgs(),"gpu-materials-only"))
            {
                _mode="gpu-materials";
                await TerrainGpuMaterialSamplingChecks.Run(this,Require);
                MigrationEvidence.Write(_mode,_checks,true,TerrainGpuMaterialSamplingChecks.Measurements);
                GD.Print($"C# all-biome GPU material checks passed: {_checks}");
                await Finish();return;
            }
            if(System.Linq.Enumerable.Contains(OS.GetCmdlineUserArgs(),"gpu-cave-compute-only"))
            {
                _mode="gpu-cave-compute";
                var measurements=await CaveComputeChecks.Run(this,Require);
                MigrationEvidence.Write(_mode,_checks,true,measurements);
                GD.Print($"C# GPU cave compute checks passed: {_checks}");
                await Finish();return;
            }
            if(System.Linq.Enumerable.Contains(OS.GetCmdlineUserArgs(),"gpu-cave-lattice-only"))
            {
                _mode="gpu-cave-lattice";
                var measurements=await CaveGpuLatticeChecks.Run(this,Require);
                MigrationEvidence.Write(_mode,_checks,true,measurements);
                GD.Print($"C# GPU cave lattice checks passed: {_checks}");
                await Finish();return;
            }
            if(System.Linq.Enumerable.Contains(OS.GetCmdlineUserArgs(),"gpu-caves-only"))
            {
                _mode="gpu-caves";
                await CaveGpuPayloadRenderedChecks.Run(this,Require);
                MigrationEvidence.Write(_mode,_checks,true,CaveGpuPayloadRenderedChecks.Measurements);
                GD.Print($"C# GPU cave payload checks passed: {_checks}");
                await Finish();return;
            }
            var selectedCaveScene=System.Linq.Enumerable.FirstOrDefault(OS.GetCmdlineUserArgs(),
                arg=>arg.StartsWith("gpu-cave-scene-",StringComparison.Ordinal)&&arg.EndsWith("-only",StringComparison.Ordinal));
            if(selectedCaveScene is not null)
            {
                _mode=selectedCaveScene[..^"-only".Length];
                Require(int.TryParse(selectedCaveScene["gpu-cave-scene-".Length..^"-only".Length],out int caveSceneIndex)
                    &&caveSceneIndex is >=0 and <8,"Unknown full cave shader case");
                var measurements=await CaveGpuMaterialSceneChecks.Run(this,Require,caveSceneIndex);
                MigrationEvidence.Write(_mode,_checks,true,measurements);
                GD.Print($"C# complete cave shader scene {caveSceneIndex} checks passed: {_checks}");
                await Finish();return;
            }
            if(System.Linq.Enumerable.Contains(OS.GetCmdlineUserArgs(),"cave-payload-only"))
            {
                _mode="cave-payload";CaveGpuPayloadChecks.Run(Require);
                MigrationEvidence.Write(_mode,_checks,true,CaveGpuPayloadChecks.Measurements);
                GD.Print($"C# compact cave payload checks passed: {_checks}");
                await Finish();return;
            }
            if(System.Linq.Enumerable.Contains(OS.GetCmdlineUserArgs(),"gpu-sampler-only")){_mode="gpu-sampler";await TerrainGpuSamplerChecks.Run(this,Require);MigrationEvidence.Write(_mode,_checks,true,TerrainGpuSamplerChecks.Measurements);GD.Print($"C# GPU terrain sampler checks passed: {_checks}");await Finish();return;}
            var selectedBiome=System.Linq.Enumerable.FirstOrDefault(OS.GetCmdlineUserArgs(),
                arg=>arg.StartsWith("gpu-biome-",StringComparison.Ordinal)&&arg.EndsWith("-only",StringComparison.Ordinal));
            if(selectedBiome is not null)
            {
                string id=selectedBiome["gpu-biome-".Length..^"-only".Length];
                _mode="gpu-biome-"+id;
                TerrainGpuAllBiomeChecks.Run(Require,id);
                MigrationEvidence.Write(_mode,_checks,true,TerrainGpuAllBiomeChecks.Measurements);
                GD.Print($"C# GPU visual payload and collision check passed for {id}: {_checks}");
                await Finish();return;
            }
            if(System.Linq.Enumerable.Contains(OS.GetCmdlineUserArgs(),"gpu-all-biomes-only"))
            {
                _mode="gpu-all-biomes";TerrainGpuAllBiomeChecks.Run(Require);
                MigrationEvidence.Write(_mode,_checks,true,TerrainGpuAllBiomeChecks.Measurements);
                GD.Print($"C# GPU grid tests passed across all surface biomes: {_checks}");
                await Finish();return;
            }
            if(System.Linq.Enumerable.Contains(OS.GetCmdlineUserArgs(),"cave-biomes-only"))
            {
                _mode="cave-biomes";
                FrozenSurfaceChecks.Run(Require);
                MagmaSurfaceChecks.Run(this,Require);
                CrystalSurfaceChecks.Run(Require);
                CaveBiomeRegionChecks.Run(Require);
                CaveBiomeMaterialChecks.Run(this,Require);
                CaveFeatureDispatchChecks.Run(Require);
                CaveRendererChecks.Run(this,Require);
                MigrationEvidence.Write(_mode,_checks,true);
                GD.Print($"C# all cave biome material/feature checks passed: {_checks}");
                await Finish();return;
            }
            if(System.Linq.Enumerable.Contains(OS.GetCmdlineUserArgs(),"terrain-resource-scope-only"))
            {
                _mode="terrain-resource-scope";
                var evidence=await TerrainResourceScopeChecks.Run(Require);
                MigrationEvidence.Write(_mode,_checks,true,evidence);
                GD.Print($"C# terrain resource-scope checks passed: {_checks}");
                await Finish();return;
            }
            if(System.Linq.Enumerable.Contains(OS.GetCmdlineUserArgs(),"gpu-pipeline-only")){_mode="gpu-pipeline";TerrainGpuPipelineChecks.Run(this,Require);MigrationEvidence.Write(_mode,_checks,true);GD.Print($"C# GPU terrain pipeline checks passed: {_checks}");await Finish();return;}
            if(System.Linq.Enumerable.Contains(OS.GetCmdlineUserArgs(),"gpu-queues-only")){_mode="gpu-queues";await TerrainGpuPipelineChecks.RunQueues(this,Require);MigrationEvidence.Write(_mode,_checks,true);GD.Print($"C# GPU terrain queue checks passed: {_checks}");await Finish();return;}
            if(System.Linq.Enumerable.Contains(OS.GetCmdlineUserArgs(),"gpu-terrain-only")){_mode="gpu-terrain";await TerrainGpuPipelineChecks.RunRendered(this,Require);MigrationEvidence.Write(_mode,_checks,true,TerrainGpuPipelineChecks.Measurements);GD.Print($"C# GPU terrain collision checks passed: {_checks}");await Finish();return;}
            if(System.Linq.Enumerable.Contains(OS.GetCmdlineUserArgs(),"collision-only")){_mode="collision";CollisionChecks.Run(this,Require);MigrationEvidence.Write(_mode,_checks,true);GD.Print($"C# collision checks passed: {_checks}");await Finish();return;}
            if (System.Linq.Enumerable.Contains(OS.GetCmdlineUserArgs(), "quarry-only"))
            {
                _mode="quarry";QuarryRoadChecks.Run(Require);
                MigrationEvidence.Write(_mode,_checks,true);
                GD.Print($"C# quarry road and landscape checks passed: {_checks}");
                await Finish();return;
            }
            if (System.Linq.Enumerable.Contains(OS.GetCmdlineUserArgs(), "tropical-only"))
            {
                _mode = "tropical"; TropicalSamplerChecks.Run(Require); BadlandsFanChecks.Run(Require); MigrationEvidence.Write(_mode, _checks, true);
                GD.Print($"C# tropical checks passed: {_checks}"); await Finish(); return;
            }
            if (System.Linq.Enumerable.Contains(OS.GetCmdlineUserArgs(), "coast-only"))
            {
                _mode = "coast"; CoastSamplerChecks.Run(Require); MigrationEvidence.Write(_mode, _checks, true);
                GD.Print($"C# rocky coast checks passed: {_checks}"); await Finish(); return;
            }
            if (System.Linq.Enumerable.Contains(OS.GetCmdlineUserArgs(), "beach-only"))
            {
                _mode = "beach"; BeachSamplerChecks.Run(Require); MigrationEvidence.Write(_mode, _checks, true);
                GD.Print($"C# beach sampler checks passed: {_checks}"); await Finish(); return;
            }
            if (System.Linq.Enumerable.Contains(OS.GetCmdlineUserArgs(), "tissue-only"))
            {
                _mode = "tissue"; AlienSamplerChecks.Run(Require); MigrationEvidence.Write(_mode, _checks, true);
                GD.Print($"C# alien tissue checks passed: {_checks}"); await Finish(); return;
            }
            if (System.Linq.Enumerable.Contains(OS.GetCmdlineUserArgs(), "placement-only"))
            {
                _mode = "placement"; JunglePlacementChecks.Run(Require); MigrationEvidence.Write(_mode, _checks, true);
                GD.Print($"C# jungle placement checks passed: {_checks}"); await Finish(); return;
            }
            if (System.Linq.Enumerable.Contains(OS.GetCmdlineUserArgs(), "samplers-only"))
            {
                _mode = "samplers"; ExtensionSamplerChecks.Run(Require); MigrationEvidence.Write(_mode, _checks, true);
                GD.Print($"C# extension sampler checks passed: {_checks}"); await Finish(); return;
            }
            if (System.Linq.Enumerable.Contains(OS.GetCmdlineUserArgs(), "cave-collision-latency-only"))
            {
                _mode="cave-collision-latency";var evidence=CaveCollisionLatencyChecks.Run(this,Require);
                MigrationEvidence.Write(_mode,_checks,true,evidence);
                GD.Print($"Production cave collision latency checks passed: {_checks}");await Finish();return;
            }
            if (System.Linq.Enumerable.Contains(OS.GetCmdlineUserArgs(), "cave-entrance-proximity-only"))
            {
                _mode="cave-entrance-proximity";var evidence=CaveEntranceProximityChecks.Run(Require);
                MigrationEvidence.Write(_mode,_checks,true,evidence);
                GD.Print($"Cave entrance proximity checks passed: {_checks}");await Finish();return;
            }
            if (System.Linq.Enumerable.Contains(OS.GetCmdlineUserArgs(), "terrain-saved-configuration-owner-only"))
            {
                _mode="terrain-saved-configuration-owner";var evidence=TerrainSavedConfigurationOwnerChecks.Run(Require);
                MigrationEvidence.Write(_mode,_checks,true,evidence);
                GD.Print($"Fixed saved configuration owner checks passed: {_checks}");await Finish();return;
            }
            if (System.Linq.Enumerable.Contains(OS.GetCmdlineUserArgs(), "cave-saved-configuration-only"))
            {
                _mode="cave-saved-configuration";var evidence=CaveSavedConfigurationChecks.Run(Require);
                MigrationEvidence.Write(_mode,_checks,true,evidence);
                GD.Print($"Saved configuration ownership checks passed: {_checks}");await Finish();return;
            }
            if (System.Linq.Enumerable.Contains(OS.GetCmdlineUserArgs(), "terrain-stopped-flight-references-only"))
            {
                _mode="terrain-stopped-flight-references";var evidence=TerrainStoppedFlightReferencesChecks.Run(Require);
                MigrationEvidence.Write(_mode,_checks,true,evidence);
                GD.Print($"Stopped terrain reference checks passed: {_checks}");await Finish();return;
            }
            if (System.Linq.Enumerable.Contains(OS.GetCmdlineUserArgs(), "cave-streaming-repair-only")||
                System.Linq.Enumerable.Contains(OS.GetCmdlineUserArgs(), "cave-streaming-focused-only"))
            {
                bool focused=System.Linq.Enumerable.Contains(OS.GetCmdlineUserArgs(), "cave-streaming-focused-only");
                _mode=focused?"cave-streaming-focused":"cave-streaming-repair";
                var evidence=CaveStreamingRepairChecks.Run(this,Require,!focused);
                MigrationEvidence.Write(_mode,_checks,true,evidence);
                GD.Print($"Cave streaming repair checks passed: {_checks}");await Finish();return;
            }
            if (System.Linq.Enumerable.Contains(OS.GetCmdlineUserArgs(), "terrain-cave-admission-only"))
            {
                _mode="terrain-cave-admission";TerrainSchedulingRepairChecks.Run(Require);
                MigrationEvidence.Write(_mode,_checks,true);
                GD.Print($"Terrain and cave admission checks passed: {_checks}");await Finish();return;
            }
            if (System.Linq.Enumerable.Contains(OS.GetCmdlineUserArgs(), "discovery-only"))
            {
                _mode="discovery"; CaveDiscoveryChecks.Run(Require);
                MigrationEvidence.Write(_mode,_checks,true);
                GD.Print($"C# deterministic cave discovery checks passed: {_checks}");
                await Finish();return;
            }
            if (System.Linq.Enumerable.Contains(OS.GetCmdlineUserArgs(), "network-only"))
            {
                _mode = "network"; CaveRouteChecks.Run(Require); CaveGenerationQualityChecks.Run(Require,false); MigrationEvidence.Write(_mode, _checks, true,CaveGenerationQualityChecks.Measurements);
                GD.Print($"C# cave network checks passed: {_checks}"); await Finish(); return;
            }
            if (System.Linq.Enumerable.Contains(OS.GetCmdlineUserArgs(), "field-only"))
            {
                _mode = "field";
                CaveFieldChecks.Run(Require);
                CaveMesherOptimizationChecks.Run(Require);
                MigrationEvidence.Write(_mode, _checks, true, CaveFieldChecks.Measurements); GD.Print($"C# cave field checks passed: {_checks}"); await Finish(); return;
            }
            if (System.Linq.Enumerable.Contains(OS.GetCmdlineUserArgs(), "worker-only"))
            {
                _mode = "worker";
                CrystalHelperChecks.Run(Require); CrystalGeometryChecks.Run(Require); FrozenFeatureChecks.Run(Require); MagmaFeatureChecks.Run(Require); MagmaCascadeChecks.Run(Require); MagmaIntrusionChecks.Run(Require); MagmaLakeChecks.Run(Require); MagmaTubeChecks.Run(Require); CaveFormationChecks.Run(Require); CaveSeepageChecks.Run(Require); CaveEntryGuardChecks.Run(Require); CaveWorkloadChecks.Run(Require); MigrationEvidence.Write(_mode, _checks, true, CaveWorkloadChecks.Measurements); GD.Print($"C# actual cave worker checks passed: {_checks}"); await Finish(); return;
            }
            var diagnosticFailures = new System.Collections.Generic.List<string>();
            void GeneralSection(string name, Action run)
            {
                try { run(); GD.Print("GENERAL SECTION PASS: " + name); }
                catch (Exception error) { diagnosticFailures.Add(name + ": " + error.Message); GD.Print("GENERAL SECTION FAIL: " + name + ": " + error.ToString()); }
            }
            GeneralSection("CaveSettingsChecks", () => CaveSettingsChecks.Run(Require));
            GeneralSection("CaveDefinitionChecks", () => CaveDefinitionChecks.Run(Require));
            GeneralSection("CaveBiomeRegionChecks", () => CaveBiomeRegionChecks.Run(Require));
            GeneralSection("CaveSurfaceCutChecks", () => CaveSurfaceCutChecks.Run(Require));
            GeneralSection("CavePayloadChecks", () => CavePayloadChecks.Run(Require));
            GeneralSection("CaveContextChecks", () => CaveContextChecks.Run(Require));
            GeneralSection("CaveTransactionChecks", () => CaveTransactionChecks.Run(this, Require));
            GeneralSection("CaveRendererChecks", () => CaveRendererChecks.Run(this, Require));
            GeneralSection("CaveBiomeMaterialChecks", () => CaveBiomeMaterialChecks.Run(this, Require));
            GeneralSection("FrozenSurfaceChecks", () => FrozenSurfaceChecks.Run(Require));
            GeneralSection("MagmaSurfaceChecks", () => MagmaSurfaceChecks.Run(this, Require));
            GeneralSection("CrystalSurfaceChecks", () => CrystalSurfaceChecks.Run(Require));
            GeneralSection("CaveFeatureDispatchChecks", () => CaveFeatureDispatchChecks.Run(Require));
            GeneralSection("CaveFrontierChecks", () => CaveFrontierChecks.Run(this, Require));
            GeneralSection("ForestSamplerChecks", () => ForestSamplerChecks.Run(Require));
            GeneralSection("JungleSamplerChecks", () => JungleSamplerChecks.Run(Require));
            GeneralSection("JunglePlacementChecks", () => JunglePlacementChecks.Run(Require));
            GeneralSection("SavannaSamplerChecks", () => SavannaSamplerChecks.Run(Require));
            GeneralSection("SwampSamplerChecks", () => SwampSamplerChecks.Run(Require));
            GeneralSection("MountainSamplerChecks", () => MountainSamplerChecks.Run(Require));
            GeneralSection("ExtensionSamplerChecks", () => ExtensionSamplerChecks.Run(Require));
            GeneralSection("BeachSamplerChecks", () => BeachSamplerChecks.Run(Require));
            GeneralSection("CoastSamplerChecks", () => CoastSamplerChecks.Run(Require));
            GeneralSection("TropicalSamplerChecks", () => TropicalSamplerChecks.Run(Require));
            GeneralSection("BadlandsFanChecks", () => BadlandsFanChecks.Run(Require));
            GeneralSection("CheckPlanner", () => CheckPlanner());
            GeneralSection("CheckShaderVariants", () => CheckShaderVariants());
            GeneralSection("CheckReadyCut", () => CheckReadyCut());
            GeneralSection("CheckCaveMesher", () => CheckCaveMesher());
            GeneralSection("CheckExistingCaveField", () => CheckExistingCaveField());
            GeneralSection("CollisionChecks", () => CollisionChecks.Run(this, Require));
            GeneralSection("CaveRouteChecks", () => CaveRouteChecks.Run(Require));
            GeneralSection("SurfaceBatchChecks", () => SurfaceBatchChecks.Run(Require));
            if (diagnosticFailures.Count > 0) throw new InvalidOperationException(string.Join(" | ", diagnosticFailures));
            var camera = new FreeCamera(); AddChild(camera);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            CheckCamera(camera);
            camera.QueueFree();
            var scene = GD.Load<PackedScene>("res://scenes/main.tscn").Instantiate();
            Require(scene.GetNode<Camera3D>("FreeCamera") is FreeCamera, "Main camera is not C#");
            Require(scene.GetNode("Terrain").Get("_partition").AsGodotObject() is TerrainPartition, "Main planner is not C#");
            Require(scene.GetNode("Terrain").Get("_ready_cut").AsGodotObject() is TerrainReadyCut, "Main ready cut is not C#");
            Require(scene.GetNode("Terrain").Get("_collision").AsGodotObject() is TerrainCollision, "Main collision is not C#");
            scene.Free();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            System.GC.Collect(); System.GC.WaitForPendingFinalizers();
            GD.Print($"C# migration checks passed: {_checks}");
            MigrationEvidence.Write(_mode, _checks, true, new GDictionary { ["swamp_maximum_scalar_error_m"] = SwampSamplerChecks.MaximumScalarError,
                ["mountain_maximum_scalar_error_m"] = MountainSamplerChecks.MaximumScalarError,
                ["swamp_precision"] = "At most 1e-12 absolute scalar/state error and identical Float32 extraction values; packed terrain material values must match exactly. No Float64 byte-equality claim across native math libraries." });
            await Finish();
        }
        catch (Exception error)
        {
            GD.PushError(error.ToString());
            try{MigrationEvidence.Write(_mode, _checks, false,
                _mode=="geological-entrance"?CaveGeologicalEntranceChecks.Measurements:
                _mode=="cave-stopped-stream"?CaveStoppedStreamChecks.Measurements:
                _mode is "cave-bake-payload-probe" or "cave-bake-payload-cohort"?CaveBakePayloadProbe.Measurements:null,error: error.ToString());}
            catch(Exception evidenceError){GD.PushError("Could not record failed check: "+evidenceError);}
            if(activeFlightWorld is not null&&GodotObject.IsInstanceValid(activeFlightWorld))
            {
                // A rendered-flight assertion used to quit while the world,
                // its GPU jobs and camera were still attached. Follow the
                // normal scene shutdown path before destroying native
                // rendering/physics servers. Preserve failure evidence.
                try
                {
                    var flightTerrain=activeFlightWorld.GetNodeOrNull<ChunkTerrain>("Terrain");
                    var flightCaves=flightTerrain?.GetNodeOrNull<CaveStreamer>("CaveStreaming");
                    if(flightTerrain is not null&&flightCaves is not null)
                    {
                        using var report=Godot.FileAccess.Open("res://data/cave-flight-failure.json",Godot.FileAccess.ModeFlags.Write);
                        report?.StoreString(Json.Stringify(new GDictionary{["error"]=error.ToString(),
                            ["renderer"]=RenderingServer.GetCurrentRenderingMethod(),["device"]=RenderingServer.GetVideoAdapterName(),
                            ["cave"]=flightCaves.debug_graph(),["terrain"]=flightTerrain.get_ring_progress()},"  "));
                    }
                }
                catch(Exception evidenceError){GD.PushError("Could not capture rendered flight failure: "+evidenceError);}
                GD.Print("FLIGHT_FAILURE_CLEANUP_BEGIN");
                activeFlightWorld.QueueFree();activeFlightWorld=null;
                await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                GD.Print("FLIGHT_FAILURE_CLEANUP_COMPLETE");
                GetTree().CallDeferred(SceneTree.MethodName.Quit,1);
            }
            else GetTree().CallDeferred(SceneTree.MethodName.Quit,1);
        }
    }
    private async System.Threading.Tasks.Task Finish()
    {
        var args=OS.GetCmdlineUserArgs();
        bool lifetimeMarkers=Array.IndexOf(args,"cave-lifetime-markers")>=0||
            Array.IndexOf(args,"cave-lifetime-phases")>=0;
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        if(lifetimeMarkers){Console.WriteLine("CAVE_LIFETIME_FINISH GC_START");Console.Out.Flush();}
        System.GC.Collect(); System.GC.WaitForPendingFinalizers();
        if(lifetimeMarkers){Console.WriteLine("CAVE_LIFETIME_FINISH GC_DONE");Console.Out.Flush();}
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        // Return from the managed async continuation before engine teardown.
        // Otherwise its live camera/tree references retain the root render target.
        if(lifetimeMarkers){Console.WriteLine("CAVE_LIFETIME_FINISH QUIT_REQUEST");Console.Out.Flush();}
        GetTree().CallDeferred(SceneTree.MethodName.Quit, 0);
    }

    private void CheckExistingCaveField()
    {
        foreach (bool portal in new[] { false, true })
        {
            using var field = GD.Load<GDScript>("res://scripts/caves/portal_field.gd").New().AsGodotObject();
            field.Set("height", Callable.From<double, double, double>((x, z) => 40));
            field.Set("minimum_roof", 2.0); field.Set("include_surface_air", portal);
            Require(field.Call("append_feature", new Vector3(10, 20, 32), new Vector3(54, 22, 32), new Vector2(8, 15), 0).AsBool(), "Existing field fixture rejected");
            if (portal) field.Set("surface_columns", new GDictionary { [Vector2I.Zero] = true });
            using var candidate = portal ? (CaveMesher)new PortalCaveMesher() : new CaveMesher();
            using var reference = GD.Load<GDScript>(portal ? "res://scripts/caves/portal_mesher.gd" : "res://scripts/caves/mesher.gd").New().AsGodotObject();
            foreach (double step in new[] { 2.0, 4.0 })
            {
                var expected = reference.Call("build", field, Vector3I.Zero, step).AsGodotArray();
                var actual = candidate.build(field, Vector3I.Zero, step);
                Require(expected.Count > 0, "Existing field produced empty comparison");
                Require(System.Linq.Enumerable.SequenceEqual(GD.VarToBytes(expected), GD.VarToBytes(actual)), $"Existing field mesh differs: portal={portal}, step={step}");
            }
        }
    }

    private void CheckCaveMesher()
    {
        foreach (bool portal in new[] { false, true })
        foreach (bool shoreline in new[] { false, true })
        foreach (var key in new[] { Vector3I.Zero, new Vector3I(-1, 0, 0) })
        {
            using var volume = new MesherFixture { center = (Vector3)key * 64 + new Vector3(32, 32, 32) };
            if (shoreline) volume.precise_shores.Add(new GDictionary { ["center"] = volume.center, ["radius"] = 20.0 });
            using var candidate = portal ? (CaveMesher)new PortalCaveMesher() : new CaveMesher();
            using var reference = GD.Load<GDScript>(portal ? "res://scripts/caves/portal_mesher.gd" : "res://scripts/caves/mesher.gd").New().AsGodotObject();
            candidate.capture_boundary_values = true; reference.Set("capture_boundary_values", true);
            long start = Stopwatch.GetTimestamp();
            var expected = reference.Call("build", volume, key, 2.0).AsGodotArray();
            double originalMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            start = Stopwatch.GetTimestamp(); var actual = candidate.build(volume, key, 2);
            double managedMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            Require(System.Linq.Enumerable.SequenceEqual(GD.VarToBytes(expected), GD.VarToBytes(actual)), $"Cave mesh payload differs: portal={portal}, shore={shoreline}, key={key}");
            Require(System.Linq.Enumerable.SequenceEqual(GD.VarToBytes(reference.Get("boundary_values")), GD.VarToBytes(candidate.boundary_values)), "Captured face values differ");
            Require(expected.Count > 0, "Empty cave fixture");
            GD.Print($"Cave mesher fixture portal={portal} shore={shoreline} key={key}: GDScript {originalMs:F2} ms; C# {managedMs:F2} ms. Field is native C# for this bounded comparison.");
        }
    }

    private void CheckReadyCut()
    {
        var original = GD.Load<GDScript>("res://scripts/terrain_ready_cut.gd");
        using var cut = new TerrainReadyCut(); using var planner = new TerrainPartition();
        Godot.Collections.Array Arrays(int resolution, bool invalid = false)
        {
            var vertices = new Vector3[(resolution + 1) * (resolution + 1) + 8 * resolution];
            int main = (resolution + 1) * (resolution + 1);
            for (int i = 0; i < vertices.Length; i++) vertices[i] = new Vector3(0, i < main ? 10 : invalid ? 20 : -10, 0);
            var result = new Godot.Collections.Array(); result.Resize((int)Mesh.ArrayType.Max); result[(int)Mesh.ArrayType.Vertex] = vertices; return result;
        }
        var arrays = Arrays(8); var profile = cut.edge_profiles(arrays, 8);
        Require(System.Linq.Enumerable.SequenceEqual(GD.VarToBytes(profile), GD.VarToBytes(original.Call("edge_profiles", arrays, 8))), "Skirt extraction differs");
        var invalidProfile = cut.edge_profiles(Arrays(8, true), 8);
        foreach (int offset in new[] { -3, 0, 2 })
        for (int level = 1; level <= 6; level++)
        for (int side = 0; side < 4; side++)
        {
            int width = 1 << level, origin = offset * width;
            var fine = side switch
            {
                0 => new Vector3I(origin, origin, 0), 1 => new Vector3I(origin + width - 1, origin, 0),
                2 => new Vector3I(origin, origin, 0), _ => new Vector3I(origin, origin + width - 1, 0)
            };
            var coarse = side switch
            {
                0 => new Vector3I(offset - 1, offset, level), 1 => new Vector3I(offset + 1, offset, level),
                2 => new Vector3I(offset, offset - 1, level), _ => new Vector3I(offset, offset + 1, level)
            };
            var resolutions = new GDictionary { [fine] = 8, [coarse] = 8 };
            var profiles = new GDictionary { [fine] = profile, [coarse] = profile };
            var expected = original.Call("covered_edge", fine, coarse, resolutions, profiles, planner).AsGodotDictionary();
            var actual = cut.covered_edge(fine, coarse, resolutions, profiles, planner);
            Require(actual.Count > 0 && System.Linq.Enumerable.SequenceEqual(GD.VarToBytes(expected), GD.VarToBytes(actual)), $"Skirt coverage differs: {fine}/{coarse}");
            profiles[fine] = invalidProfile;
            Require(cut.covered_edge(fine, coarse, resolutions, profiles, planner).Count == 0
                && original.Call("covered_edge", fine, coarse, resolutions, profiles, planner).AsGodotDictionary().Count == 0, "Invalid curtain accepted");
            Require(cut.edge_id(fine, coarse) == original.Call("edge_id", fine, coarse).AsString(), "Certificate edge identity differs");
        }
        var parent = new Vector3I(-1, -1, 2);
        var active = new GDictionary { [parent] = true }; var wanted = new GDictionary(); var ready = new GDictionary();
        foreach (var child in planner.children(parent)) { wanted[child] = true; ready[child] = true; }
        var old = original.Call("choose", active, wanted, ready, planner, Vector2.Zero).AsGodotDictionary();
        var current = cut.choose(active, wanted, ready, planner, Vector2.Zero);
        Require(old.Count > 0 && GD.VarToStr(old) == GD.VarToStr(current), "Complete replacement differs");
        ready.Remove(planner.children(parent)[0]);
        Require(cut.choose(active, wanted, ready, planner, Vector2.Zero).Count == 0, "Incomplete replacement published");
        Require(cut.Call("contains", parent, new Vector3I(-3, -3, 0)).AsBool(), "Cut bridge missing");
    }

    private void CheckShaderVariants()
    {
        var original = GD.Load<GDScript>("res://scripts/terrain_shader_variants.gd");
        using var candidate = new TerrainShaderVariants();
        string source = GD.Load<Shader>("res://shaders/terrain_biomes.gdshader").Code;
        foreach (int mask in new[] { -1, 0, 1, 127, 191, 255, 256, 512, 1024, 2048, 4096, 8192, 16384, 32768, 65535, 65536, 0x5595, 0xAA6A })
        {
            string expected = original.Call("source_for", source, mask).AsString();
            Require(expected == candidate.source_for(source, mask), $"Shader source differs for mask {mask}");
        }
        // Packing family weights moved one shader loop into an include.
        // A stale two-loop assumption silently disabled *all* configured
        // biome shader specialization without producing a compiler error.
        string onlyGrass=candidate.source_for(source,0);
        Require(onlyGrass.StartsWith("// CONFIGURED_TERRAIN_OWNERS_0\n",StringComparison.Ordinal)&&
            !onlyGrass.Contains("for(int i=0;i<8;i++){",StringComparison.Ordinal),
            "Packed atlas shader accidentally disabled all biome variant pruning");
        string quarryOnly=candidate.source_for(source,1<<8);
        Require(quarryOnly.Contains("for(int i=0;i<1;i++){",StringComparison.Ordinal),
            "Packed atlas shader failed to narrow extension material dispatch");
        var unexpected=source.Replace(
            "if(extension_payload_enabled)extension_weight_banks(extension_weights_a,extension_weights_b);",
            "if(extension_payload_enabled)unrecognized_atlas_layout();");
        Require(candidate.source_for(unexpected,1<<8)==unexpected,
            "Unknown one-loop shader dispatch was unsafely specialized");
        foreach (string malformed in new[] { "", source.Replace("jungle_control.z>.999", "jungle_control.z>.998"), source + "for(int i=0;i<8;i++){" })
            Require(original.Call("source_for", malformed, 191).AsString() == candidate.source_for(malformed, 191), "Malformed dispatch handling differs");
        var settings = GD.Load<Resource>("res://config/world/terrain_settings.tres");
        Require(original.Call("configured_mask", settings).AsInt32() == candidate.configured_mask(settings), "Configured shader mask differs");
        Require(candidate.Call("configured_mask", settings).AsInt32() == candidate.configured_mask(settings), "Shader bridge unavailable");
        var shader = GD.Load<Shader>("res://shaders/terrain_biomes.gdshader");
        Require(candidate.select(shader, settings) == candidate.select(shader, settings), "Prepared shader is not reused");
        Require(candidate.select(shader, settings, false) == shader, "Disabled specialization changed shader");
    }

    private void CheckCamera(FreeCamera camera)
    {
        Require(!camera.debug_overlay_visible, "Diagnostics visible by default");
        var overlay = new CanvasLayer(); overlay.AddToGroup("terrain_debug_overlay"); AddChild(overlay);
        camera._set_debug_overlay_visible(true); Require(overlay.Visible, "Grouped hint did not show");
        camera._set_debug_overlay_visible(false); Require(!overlay.Visible, "Grouped hint did not hide"); overlay.QueueFree();
        Require(camera.Far == 50000, "Camera draw distance changed");
        Require(InputMap.HasAction("toggle_debug_overlay") && InputMap.HasAction("freecam_release_mouse"), "Input bindings missing");
        camera._UnhandledInput(new InputEventMouseButton { ButtonIndex = MouseButton.WheelUp, Pressed = true });
        Require(camera.move_speed == 42, "Wheel speed differs");
        if (DisplayServer.GetName() != "headless")
        {
            Input.MouseMode = Input.MouseModeEnum.Captured;
            var old = camera.RotationDegrees;
            camera._Input(new InputEventMouseMotion { Relative = new Vector2(20, 10) });
            Require(camera.RotationDegrees.Y < old.Y && camera.RotationDegrees.X < old.X, "Captured look did not turn");
            camera._Input(new InputEventKey { PhysicalKeycode = Key.Escape, Pressed = true });
            Require(Input.MouseMode == Input.MouseModeEnum.Visible, "Escape did not release");
            camera._UnhandledInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true });
            Require(Input.MouseMode == Input.MouseModeEnum.Captured, "Click did not recapture");
            camera._Notification((int)NotificationApplicationFocusOut);
            Require(Input.MouseMode == Input.MouseModeEnum.Visible, "Focus loss did not release");
        }
    }

    private void Require(bool condition, string message)
    {
        _checks++;
        if (!condition) throw new InvalidOperationException(message);
    }

    private void CheckPlanner()
    {
        var script = GD.Load<GDScript>("res://scripts/terrain_partition.gd");
        long originalUsec = 0, managedUsec = 0;
        foreach (double size in new[] { 64.0, 256.0, 1024.0 })
        foreach (int level in new[] { 3, 5, 6 })
        {
            using var reference = script.New().AsGodotObject();
            using var candidate = new TerrainPartition { base_size = size, maximum_level = level };
            reference.Set("base_size", size); reference.Set("maximum_level", level);
            candidate.Set("split_ratio", 1.15);
            Require(candidate.Get("base_size").AsDouble() == size, "C# properties unavailable to transitional callers");
            Require(candidate.Call("parent", new Vector3I(-3, -5, 0)).AsVector3I() == new Vector3I(-2, -3, 1), "C# methods unavailable to transitional callers");
            var oldCut = new GDictionary(); var newCut = new GDictionary();
            foreach (var point in new[]
            {
                Vector2.Zero, new Vector2(-1, -1), new Vector2(-256, 256),
                new Vector2(100, 100), new Vector2(1024, 1024), new Vector2(21000, -19000),
                new Vector2(21001, -19001), new Vector2(-50000, 64000), Vector2.Zero
            })
            {
                long begin = Stopwatch.GetTimestamp();
                oldCut = reference.Call("select", point, oldCut).AsGodotDictionary();
                originalUsec += Stopwatch.GetElapsedTime(begin).Ticks / 10;
                begin = Stopwatch.GetTimestamp();
                newCut = candidate.select(point, newCut);
                managedUsec += Stopwatch.GetElapsedTime(begin).Ticks / 10;
                Require(oldCut.Count == newCut.Count, $"Leaf count differs at {point}/{size}/{level}");
                foreach (var pair in oldCut) Require(newCut.ContainsKey(pair.Key), $"Missing leaf {pair.Key}");
                foreach (var pair in newCut)
                {
                    var key = pair.Key.AsVector3I();
                    Require(reference.Call("parent", key).AsVector3I() == candidate.parent(key), "Negative parent division");
                    Require(reference.Call("bounds", key).AsRect2() == candidate.bounds(key), "Bounds differ");
                    Require(reference.Call("distance_to", key, point).AsDouble() == candidate.distance_to(key, point), "Distance differs");
                }
            }
            var reservation = new Godot.Collections.Array<Rect2> { new(new Vector2(-513, -513), new Vector2(30, 30)) };
            reference.Set("forced_detail_regions", reservation); candidate.forced_detail_regions = reservation;
            var reservedOld = reference.Call("select", Vector2.Zero, oldCut).AsGodotDictionary();
            var reservedNew = candidate.select(Vector2.Zero, newCut);
            Require(reservedOld.Count == reservedNew.Count, "Forced detail count differs");
            foreach (var pair in reservedOld) Require(reservedNew.ContainsKey(pair.Key), "Forced detail leaf differs");
        }
        GD.Print($"Planner diagnostic: GDScript {originalUsec / 1000.0:F3} ms; C# {managedUsec / 1000.0:F3} ms. Same-process bounded fixture, not world loading time.");
    }
}
