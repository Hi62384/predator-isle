using Godot;
using PredatorIsle.Rendering;
using PredatorIsle.Terrain;
using System;
using System.Collections.Generic;
using System.Linq;

public partial class TerrainFlightCheck : Node
{
    private ChunkTerrain terrain = null!;
    private Node3D camera = null!;
    private ulong start, flight, last;
    private float maximumCaveBorderCorrection;
    private float maximumCavePreviewSourceError;
    private string maximumCaveBorderCorrectionLocation="";
    private readonly HashSet<Vector3I> initialRings=new(),movingRings=new();
    private readonly HashSet<Vector3I> newVisibleRingTiles=new();
    private double firstSecond=-1,firstThird=-1;
    private double firstVisibleSecond=-1,firstVisibleThird=-1;
    private Vector3 origin;
    private int ticks, near;
    private ulong stopped;
    private long stoppedStreamingSerial=-1;
    private double firstReplacement=-1;
    private readonly Dictionary<Vector3I,ulong> atStop=new();
    private bool sprint, walk, warm, bend, capture, auditGround, cavePass;
    private int groundChecks, holes, caveChecks, caveGaps, cavePictures;
    private bool sawBeachEntrance;
    private int beachEntranceDropouts;
    private readonly double[] caveCaptureTimes={12.3,13.5,14.3,15.0,16.0};
    private Vector3 beachMouth;
    private Godot.Collections.Dictionary mouthColumns=new();
    private Vector3I? lastCell;
    private double longest;
    private Label fps=null!,speedReadout=null!;
    private int hudStep;
    private bool framePacing;
    private ulong stationaryStart,lastSetupReport;
    private int renderSample;
    private readonly List<double> renderGpu=new(),renderCpu=new(),movingGpu=new(),loadingFrames=new();
    private readonly List<double> stationaryFrames=new(),movingFrames=new(),stationaryStreaming=new(),movingStreaming=new();
    private long lastStreamingSerial=-1;
    private static string FrameStats(List<double> source)
    {
        var values=source.OrderBy(v=>v).ToArray();
        if(values.Length==0)return "no samples";
        double Q(double q)=>values[Math.Clamp((int)Math.Ceiling(q*values.Length)-1,0,values.Length-1)];
        return $"n={values.Length} mean={values.Average():F3}ms p50={Q(.5):F3}ms p95={Q(.95):F3}ms p99={Q(.99):F3}ms max={values[^1]:F3}ms";
    }
    private void RecordFrame(double delta,bool moving)
    {
        (moving?movingFrames:stationaryFrames).Add(delta*1000);
        if(!moving)
        {
            Rid viewport=GetViewport().GetViewportRid();
            renderGpu.Add(RenderingServer.ViewportGetMeasuredRenderTimeGpu(viewport));
            renderCpu.Add(RenderingServer.ViewportGetMeasuredRenderTimeCpu(viewport));
        }
        else
        {
            movingGpu.Add(RenderingServer.ViewportGetMeasuredRenderTimeGpu(GetViewport().GetViewportRid()));
            if(terrain.committed_revision!=terrain.partition_revision)loadingFrames.Add(delta*1000);
        }
        if(lastStreamingSerial==terrain.StreamingFrameSerial)return;
        lastStreamingSerial=terrain.StreamingFrameSerial;
        (moving?movingStreaming:stationaryStreaming).Add(terrain.LastTerrainStreamingMilliseconds);
    }

    private readonly HashSet<int> completedLevels = new();
    private readonly Dictionary<int,ulong> firstOuterVisible=new(),finishedOuterVisible=new();
    private bool outerDistanceStartup;
    private readonly ulong[] firstLayer=new ulong[TerrainRingResidency.LevelCount];
    private readonly bool[] triggered=new bool[TerrainRingResidency.LevelCount];
    private TerrainRingResidency.Selection? initialResidency;
    private ulong thirdComplete;
    private readonly HashSet<int> startupLevels = new();
    private readonly HashSet<Vector3I> seen = new();
    private readonly HashSet<Vector2I> startupGround=new();
    private int startupGroundChecks;

    public override async void _Ready()
    {
        SetProcess(false);
        // The specified physical hierarchy ends at4km. The historical
        // five-layers command measures distance layers4/5 of that far window,
        // not a fifth nested LOD or a20km terrain tile.
        outerDistanceStartup=OS.GetCmdlineUserArgs().Contains("five-layers")||
            OS.GetCmdlineUserArgs().Contains("outer-layers");
        if (Array.IndexOf(OS.GetCmdlineUserArgs(), "from-world-startup") >= 0)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            TerrainWorkerScripts.Prepare();
            await TerrainShaderPreparation.Prepare(GetTree(),
                GD.Load<Resource>("res://config/world/terrain_settings.tres"));
        }
        framePacing=OS.GetCmdlineUserArgs().Contains("frame-pacing");
        if(OS.GetCmdlineUserArgs().Contains("full-resolution"))GetViewport().Scaling3DScale=1.0f;
        GD.Print($"Flight render configuration: viewport={GetViewport().GetVisibleRect().Size}, 3d_scale={GetViewport().Scaling3DScale:F2}");
        sprint = Array.IndexOf(OS.GetCmdlineUserArgs(),"sprint")>=0;
        walk=OS.GetCmdlineUserArgs().Contains("walk");
        bool stationaryOnly=OS.GetCmdlineUserArgs().Contains("stationary-only");
        warm = stationaryOnly || OS.GetCmdlineUserArgs().Contains("lighting-check") || OS.GetCmdlineUserArgs().Contains("warm");
        if(stationaryOnly)
        {
            framePacing=true;
            DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        }
        bend=Array.IndexOf(OS.GetCmdlineUserArgs(),"turn")>=0;
        capture=Array.IndexOf(OS.GetCmdlineUserArgs(),"capture")>=0;
        if(OS.GetCmdlineUserArgs().Contains("diagnostic-wireframe"))
            GetViewport().DebugDraw=Viewport.DebugDrawEnum.Wireframe;
        cavePass=Array.IndexOf(OS.GetCmdlineUserArgs(),"cave-pass")>=0;
        auditGround=cavePass || Array.IndexOf(OS.GetCmdlineUserArgs(),"audit-ground")>=0;
        var world = GD.Load<PackedScene>("res://scenes/main.tscn").Instantiate();
        terrain = world.GetNode<ChunkTerrain>("Terrain");
        if(OS.GetCmdlineUserArgs().Contains("diagnostic-no-collision"))
        {terrain.terrain_collision_enabled=false;GD.Print("Diagnostic flight: terrain and cave collision disabled");}
        var seedArgument=OS.GetCmdlineUserArgs().FirstOrDefault(value=>value.StartsWith("flight-seed=",StringComparison.Ordinal));
        if(seedArgument is not null)
        {
            terrain.world_seed=long.Parse(seedArgument.Substring("flight-seed=".Length),System.Globalization.CultureInfo.InvariantCulture);
            GD.Print($"Flight fixture seed={terrain.world_seed}");
        }
        var workerArgument=OS.GetCmdlineUserArgs().FirstOrDefault(value=>value.StartsWith("flight-workers=",StringComparison.Ordinal));
        if(workerArgument is not null)
        {
            int workers=Math.Clamp(int.Parse(workerArgument.Substring("flight-workers=".Length),System.Globalization.CultureInfo.InvariantCulture),1,16);
            terrain.ring_settings=(TerrainRingSettings)terrain.ring_settings.Duplicate();
            terrain.ring_settings.maximum_workers=workers;terrain.worker_count=workers;
            GD.Print($"Diagnostic flight workers={workers}");
        }
        if(OS.GetCmdlineUserArgs().Contains("frame-pacing-fixture"))
        {
            terrain.ring_settings=(TerrainRingSettings)terrain.ring_settings.Duplicate();
            terrain.ring_settings.outer_rings=3;
            GD.Print("Frame pacing software fixture: 3 outer rings; production terrain settings unchanged.");
        }
        AddChild(world);
        if(framePacing)RenderingServer.ViewportSetMeasureRenderTime(GetViewport().GetViewportRid(),true);
        camera = world.GetNode<Node3D>("FreeCamera");
        fps=world.GetNode<Label>("Interface/FrameRate");
        speedReadout=world.GetNode<Label>("Interface/FlightSpeed");
        origin = camera.GlobalPosition;
        if(OS.GetCmdlineUserArgs().Contains("lighting-check"))
        {
            Vector3 eye=origin,at=origin;
            float best=0;
            for(int z=-2304;z<=2304;z+=48)
            for(int x=-2304;x<=2304;x+=48)
            {
                var basePoint=origin+new Vector3(x,0,z);
                var height=(float)terrain.get_height_at(basePoint);
                if(height<terrain.water_level+4||terrain.get_biome_name_at(basePoint with{Y=height})!="Grass")continue;
                foreach(var direction in new[]{Vector3.Right,Vector3.Left,Vector3.Forward,Vector3.Back})
                {
                    var face=basePoint+direction*38;
                    float rise=(float)terrain.get_height_at(face)-height;
                    var approach=basePoint-direction*24;
                    float approachHeight=(float)terrain.get_height_at(approach);
                    float score=rise-Math.Abs(approachHeight-height)*3;
                    if(rise<12||score<=best)continue;
                    best=score;
                    eye=approach with{Y=approachHeight+4};
                    at=face with{Y=height+2};
                }
            }
            camera.GlobalPosition=origin=eye;
            camera.LookAt(at);
            GD.Print($"Lighting fixture at {eye} looking toward {at}, slope score={best}");
        }
        if(cavePass)
        {
            using var work=terrain.GetNode<PredatorIsle.Caves.CaveStreamer>("CaveStreaming").worker()!;
            var selected=PredatorIsle.Checks.CaveLiveOverhaulCheck.SelectMouth(work,origin);
            beachMouth=selected["point"].AsVector3();mouthColumns=selected["columns"].AsGodotDictionary();
            GD.Print($"Flight cave fixture mouth={beachMouth} surface_y={terrain.get_height_at(new Vector3(beachMouth.X,0,beachMouth.Z)):F1} region={selected["region"]} columns={mouthColumns}");
            // Give the production directional entrance prewarm a real
            // approach interval, then cross the same mouth at 105 m/s.
            // Start above the terrain, then descend only after the forward
            // entrance prewarm corridor begins. This verifies the same
            // surface-to-interior transition as a real approach.
            origin=beachMouth+new Vector3(0,94,-1500);
            camera.GlobalPosition=origin;
            camera.LookAt(beachMouth);
        }
        start = Time.GetTicksMsec();
        SetProcess(true);
    }

    private async void CaptureLightingFrames()
    {
        SetProcess(false);
        var sun=terrain.GetNode<DirectionalLight3D>("../Sun");
        GD.Print($"Sun defaults bias={sun.ShadowBias} normal={sun.ShadowNormalBias} blend={sun.DirectionalShadowBlendSplits}");
        float originalSpecular=sun.LightSpecular;
        foreach(string phase in new[]{"original","no-sun-shadows","matte"})
        {
            sun.ShadowEnabled=phase!="no-sun-shadows";
            sun.LightSpecular=phase=="matte"?0:originalSpecular;
            for(int frame=0;frame<5;frame++)await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            using var image=GetViewport().GetTexture().GetImage();
            var file=ProjectSettings.GlobalizePath($"res://.godot/terrain-lighting-{phase}.png");
            GD.Print($"Lighting capture {phase}: {image.SavePng(file)}");
        }
        GetTree().Quit(0);
    }

    public override void _Process(double delta)
    {
        if(hudStep==0 && fps.Text.EndsWith(" FPS"))
        {
            camera._UnhandledInput(new InputEventMouseButton{Pressed=true,ButtonIndex=MouseButton.WheelUp});
            hudStep=1;
        }
        else if(hudStep==1 && speedReadout.IsVisibleInTree() && speedReadout.Text.Contains("42"))
        {
            camera._UnhandledInput(new InputEventMouseButton{Pressed=true,ButtonIndex=MouseButton.WheelDown});
            hudStep=2;
        }
        else if(hudStep==2 && speedReadout.Text.Contains("35"))hudStep=3;
        ulong now = Time.GetTicksMsec();
        if (outerDistanceStartup||OS.GetCmdlineUserArgs().Contains("four-layers"))
        {
            foreach (var item in terrain._active_chunks.Keys)
            {
                int level = item.AsVector3I().Z;
                if (level < firstLayer.Length && startupLevels.Add(level))
                {
                    firstLayer[level]=now;
                    GD.Print($"Published layer {level + 1} at {now - start} ms");
                }
            }
            var plan = terrain.RequestedRingPlan;
            if(outerDistanceStartup&&plan?.Residency is {} outerState)
            {
                foreach(var group in plan.Patches.Where(p=>p.Key.Z==3).GroupBy(p=>
                    TerrainRingResidency.DistanceLayer(new(p.Key.X,p.Key.Y),outerState.Far.Anchor)))
                {
                    if(group.Any(p=>terrain._active_chunks.ContainsKey(p.Key)))firstOuterVisible.TryAdd(group.Key,now);
                    if(group.All(p=>terrain._active_chunks.ContainsKey(p.Key)))finishedOuterVisible.TryAdd(group.Key,now);
                }
            }
            if (plan is not null)
            {
                for (int level = 0; level < firstLayer.Length; level++)
                {
                    var patches = plan.Patches.Where(p => p.Key.Z == level).ToArray();
                    if (patches.Length == 0) continue;
                    if (patches.All(p => terrain._active_chunks.ContainsKey(p.Key)) && completedLevels.Add(level))
                    {
                        if(level==2)thirdComplete=now;
                        GD.Print($"Finished layer {level + 1} at {now - start} ms");
                    }
                }
            }
            // Nearby chunks publish independently. Once a sample has safe
            // visible ownership, later coarse/fine publications must retain it.
            var center=terrain.world_to_chunk(camera.GlobalPosition);
            for(int dz=-2;dz<=2;dz++)for(int dx=-2;dx<=2;dx++)
            {
                var startupCell=center+new Vector2I(dx,dz);
                bool visible=terrain.HasVisibleGround(startupCell);startupGroundChecks++;
                if(!visible&&startupGround.Contains(startupCell))
                {GD.PushError($"Startup publication removed already-visible ground at {startupCell}");GetTree().Quit(1);return;}
                if(visible)startupGround.Add(startupCell);
            }
            bool complete = startupLevels.Count == firstLayer.Length && plan is not null &&
                plan.Patches.All(p => terrain._active_chunks.ContainsKey(p.Key));
            if (complete || now - start > 60000)
            {
                GD.Print($"Four physical terrain rings complete={complete} at {now - start} ms; maximum chunk4000m");
                long fourthGap=(long)firstLayer[3]-(long)thirdComplete;
                GD.Print($"From ring 3 completion to first ring 4 tiles: {fourthGap} ms");
                bool outerPassed=true;
                if(outerDistanceStartup)
                {
                    using var progress=terrain.get_ring_progress();
                    var outer=progress["profile"].AsGodotDictionary()["outer_distance_layers"].AsGodotDictionary();
                    var layers=outer["layers"].AsGodotArray().Select(v=>v.AsGodotDictionary())
                        .ToDictionary(v=>v["distance_layer"].AsInt32());
                    long coreReady=outer["inner_three_ready_usec"].AsInt64();
                    int coreStarts=outer["starts_when_inner_three_ready"].AsInt32();
                    outerPassed=plan is not null&&plan.Patches.All(p=>p.Size<=4000)&&coreReady>0;
                    foreach(int layer in new[]{4,5})
                    {
                        bool exists=layers.TryGetValue(layer,out var record);
                        long began=exists?record!["first_started_usec"].AsInt64():0;
                        int ordinal=exists?record!["first_start_ordinal"].AsInt32():0;
                        long visible=(long)firstOuterVisible.GetValueOrDefault(layer,0UL);
                        // All configured bands must finish within the unchanged
                        // workload timeout. Their admission is ordered by actual
                        // distance, not a forced turn for farther terrain.
                        outerPassed&=exists&&began>0&&ordinal>0&&visible>0&&
                            record!["ready"].AsInt32()==record["requested"].AsInt32();
                        GD.Print($"4km outer distance layer{layer}: first worker gap from inner-three readiness={(began-coreReady)/1000.0:F3}ms, start ordinal={ordinal}, inner-three start count={coreStarts}, first visible at {visible-(long)start}ms");
                    }
                    var starts=outer["starts"].AsGodotArray().Select(v=>v.AsGodotDictionary()).ToArray();
                    for(int i=1;i<starts.Length;i++)
                        outerPassed&=starts[i]["distance_metres"].AsDouble()+.001>=starts[i-1]["distance_metres"].AsDouble();
                    var measurements=new Godot.Collections.Dictionary
                    {
                        ["physical_sizes_metres"]=new[]{32,160,800,4000},["outer_distance_layers"]=outer,
                        ["ring3_finished_ms"]=(long)thirdComplete-(long)start,["first_ring4_gap_ms"]=fourthGap,
                        ["elapsed_ms"]=(long)now-(long)start,["retained_ground_checks"]=startupGroundChecks,
                        ["retained_ground_cells"]=startupGround.Count,["maximum_workers"]=terrain.ring_settings.maximum_workers,
                        ["render_distance_metres"]=terrain.ring_settings.render_distance_metres,
                        ["first_layer4_visible_ms"]=(long)firstOuterVisible.GetValueOrDefault(4)-(long)start,
                        ["first_layer5_visible_ms"]=(long)firstOuterVisible.GetValueOrDefault(5)-(long)start,
                        ["pending_work"]=progress["pending_work"],
                        ["job_stages"]=progress["job_stages"],
                        ["publication_wait"]=progress["publication_wait"],
                        ["distant_surface_deferred"]=progress["distant_surface_deferred"],
                        ["recovered_canonical_patches"]=progress["profile"].AsGodotDictionary().GetValueOrDefault("recovered_canonical_patches",0),
                        ["scope"]="Actual saved main scene. Four physical nested rings stop at4000m; outer distance layers4/5 are Chebyshev bands of the same4km tiles. Worker admission, numerical completion and visible publication are separate."
                    };
                    PredatorIsle.Checks.MigrationEvidence.Write("terrain-outer-distance-startup",firstLayer.Length+2,
                        complete&&outerPassed,measurements,
                        outerPassed?"":"Distant terrain did not complete all configured bands or violated actual nearest-first worker admission.");
                }
                GetTree().Quit(complete && outerPassed && startupGround.Count==25 ? 0 : 1);
            }
            return;
        }
        if (flight == 0)
        {
            if (terrain._active_chunks.Count == 0 || warm && terrain.committed_revision!=terrain.partition_revision ||
                auditGround && !(terrain.RequestedRingPlan?.Patches.Where(p=>p.Key.Z<=2).All(p=>terrain._active_chunks.ContainsKey(p.Key)) ?? false))
            {
                if(framePacing&&now-lastSetupReport>=5000)
                {
                    lastSetupReport=now;
                    var progress=terrain.get_ring_progress();
                    GD.Print($"Frame pacing startup: {(now-start)/1000.0:F1}s active={progress.GetValueOrDefault("active")} ready={progress.GetValueOrDefault("ready")}/{progress.GetValueOrDefault("requested")} workers={progress.GetValueOrDefault("workers")} jobs={progress.GetValueOrDefault("job_stages")} cave={terrain._cave_streamer?.debug_text()} error={terrain.last_error}");
                }
                if (now-start>(framePacing?180000UL:90000UL)){GD.PushError("Terrain did not finish test setup: "+terrain.last_error);SetProcess(false);GetTree().Quit(1);}
                return;
            }
            if(framePacing)
            {
                if(stationaryStart==0)stationaryStart=now;
                RecordFrame(delta,false);
                if(now-stationaryStart<3000)return;
                if(OS.GetCmdlineUserArgs().Contains("stationary-only"))
                {
                    GD.Print("Settled frame: "+FrameStats(stationaryFrames));
                    GD.Print("Settled streaming CPU: "+FrameStats(stationaryStreaming));
                    GD.Print("Settled render GPU: "+FrameStats(renderGpu));
                    GD.Print("Settled render CPU: "+FrameStats(renderCpu));
                    if(OS.GetCmdlineUserArgs().Contains("render-scale-ab") && renderSample<2)
                    {
                        GetViewport().Scaling3DScale=++renderSample==1?.6f:.8f;
                        GD.Print($"3D scale: {GetViewport().Scaling3DScale}");
                        stationaryFrames.Clear();
                        stationaryStreaming.Clear();
                        renderGpu.Clear(); renderCpu.Clear();
                        stationaryStart=0;
                        return;
                    }
                    bool observed=GetChildren().OfType<PredatorIsle.Checks.TerrainFlightObserver>().All(observer=>observer.AcceptancePassed);
                    GetTree().Quit(observed&&terrain.last_error.Length==0&&(terrain._cave_streamer?.last_error??"").Length==0?0:1);
                    SetProcess(false);
                    return;
                }
            }
            if(OS.GetCmdlineUserArgs().Contains("lighting-check"))
            {
                CaptureLightingFrames();
                return;
            }
            GD.Print($"Flight starts with {terrain._active_chunks.Count} published chunks");
            foreach(var item in terrain._active_chunks.Keys)initialRings.Add(item.AsVector3I());
            foreach(var item in terrain.VisibleMiddle)initialRings.Add(item);
            if(OS.GetCmdlineUserArgs().Contains("terrain-streaming-history"))GD.Print($"FLIGHT_START time_usec={now*1000}");
            initialResidency=terrain.RequestedRingPlan?.Residency;
            flight = last = now;
        }
        bool longFlight=OS.GetCmdlineUserArgs().Contains("long-flight");
        // Keep the straight long-flight route intact. The combined turn route
        // first crosses its 800m boundary, then returns for three seconds;
        // turning after six seconds never leaves the retained middle window.
        bool longTurn=longFlight&&bend;
        double duration=longTurn?30:longFlight?27:cavePass?18:12;
        double turnTime=longTurn?27:6;
        double t = (now-flight)/1000.0;
        if(framePacing)RecordFrame(delta,true);
        bool stopping=t>=duration && Array.IndexOf(OS.GetCmdlineUserArgs(),"settle")>=0;
        float speed=sprint?105:walk?6:35;
        var direction=longFlight?new Vector3(.25f,0,-1).Normalized():cavePass?Vector3.Back:bend?new Vector3(-1,0,-1).Normalized():Vector3.Right;
        double movementTime=stopping?duration:t;
        camera.GlobalPosition=origin+direction*speed*(float)Math.Min(movementTime,turnTime)+
            (bend?Vector3.Back:direction)*speed*(float)Math.Max(0,movementTime-turnTime);
        if(cavePass)
        {
            float travelled=speed*(float)movementTime;
            float descent=Mathf.Clamp((travelled-950f)/450f,0,1);
            camera.GlobalPosition=new Vector3(camera.GlobalPosition.X,
                beachMouth.Y+94f+(1.8f-94f)*descent,camera.GlobalPosition.Z);
        }
        if(stopping)
        {
            if(stopped==0)
            {
                stopped=now;
                stoppedStreamingSerial=terrain.StreamingFrameSerial;
                foreach(var pair in terrain._active_chunks)atStop[pair.Key.AsVector3I()]=pair.Value.As<MeshInstance3D>().GetInstanceId();
            }
            foreach(var pair in terrain._active_chunks)
                if(firstReplacement<0 && atStop.TryGetValue(pair.Key.AsVector3I(),out var prior) &&
                    prior!=pair.Value.As<MeshInstance3D>().GetInstanceId())firstReplacement=(now-stopped)/1000.0;
            // The terminal camera position must be processed before a settled
            // partition can certify it. Keep that position fixed while waiting.
            if(terrain.StreamingFrameSerial<=stoppedStreamingSerial ||
                terrain.partition_revision!=terrain.committed_revision)
            {
                if(now-stopped>90000){GD.PushError("Terrain failed to settle");SetProcess(false);GetTree().Quit(1);}
                return;
            }
            using var inventory=terrain.get_terrain_ownership_inventory();
            GD.Print($"Settled scene inventory: canonical={inventory["canonical"]} requested={inventory["requested"]} retained={inventory["retained_fallback"]} staged={inventory["staged"]} fine previews={inventory["fine_preview"]} middle previews={inventory["middle_preview"]} visible array indices={inventory["visible_array_indices"]}");
            if(inventory["canonical"].AsInt32()!=inventory["requested"].AsInt32()||
                inventory["retained_fallback"].AsInt32()!=0||inventory["staged"].AsInt32()!=0)
            {GD.PushError("Settled terrain still has a mismatched scene inventory.");SetProcess(false);GetTree().Quit(1);return;}
            GD.Print($"After stopping: first same-key replacement {firstReplacement:F2}s, complete {(now-stopped)/1000.0:F2}s, terrain ticks={terrain.StreamingFrameSerial-stoppedStreamingSerial}");
            now=stopped;t=duration;
        }
        // Keep the entrance in view as the camera flies past it. Stopping
        // the look-at 50 m early made the captured evidence point at the
        // horizon instead of the cave whose seam is being audited.
        if(cavePass && camera.GlobalPosition.DistanceSquaredTo(beachMouth)>25)
            camera.LookAt(beachMouth);
        if(capture && DisplayServer.GetName()!="headless")
        {
            if(cavePass && cavePictures<caveCaptureTimes.Length && t>=caveCaptureTimes[cavePictures] && t<17.5)
            {
                var frame=GetViewport().GetTexture().GetImage();
                string file=System.IO.Path.Combine(System.IO.Path.GetTempPath(),$"predator-cave-flyby-{cavePictures++}.png");
                System.Threading.Tasks.Task.Run(()=>
                {
                    using(frame)frame.SavePng(file);
                });
            }
            else if(!cavePass && t>5)
            {
                capture=false;
                using var frame=GetViewport().GetTexture().GetImage();
                frame.SavePng(System.IO.Path.Combine(System.IO.Path.GetTempPath(),"predator-flight-check.png"));
            }
        }
        if(initialResidency is {} initial)
        {
            double scale=32/terrain.chunk_size;
            for(int level=0;level<triggered.Length;level++)
            {
                var player=TerrainRingResidency.At(camera.GlobalPosition.X*scale,camera.GlobalPosition.Z*scale,level);
                triggered[level]|=TerrainRingResidency.Offset(player,initial.At(level).Anchor)>=TerrainRingResidency.Radius;
            }
        }
        var cell = terrain.world_to_chunk(camera.GlobalPosition);
        var key = new Vector3I(cell.X,cell.Y,0);
        if(auditGround)
        {
            for(int z=-1;z<=1;z++)
            for(int x=-1;x<=1;x++)
            {
                var sample=cell+new Vector2I(x,z);
                groundChecks++;
                if(!terrain.HasVisibleGround(sample))
                {
                    if(holes==0) GD.Print($"First uncovered terrain cell {sample} at {t:F2}s");
                    holes++;
                }
            }
            if (cavePass && camera.GlobalPosition.Z - beachMouth.Z is >= -420 and <= 96)
            {
                var stream=terrain.GetNode<PredatorIsle.Caves.CaveStreamer>("CaveStreaming");
                bool visible = stream._surface_transaction?.committed==true&&mouthColumns.Keys.All(key=>stream._surface_columns.ContainsKey(key));
                if(sawBeachEntrance && !visible)
                {
                    if(beachEntranceDropouts==0)GD.Print($"First published entrance dropout at {t:F2}s, offset={camera.GlobalPosition.Z-beachMouth.Z:F1}, region={stream._region}, discovery={stream._discovery_pending}, status={stream.surface_status}, columns={stream._surface_columns}, wanted={stream._detail_columns}");
                    beachEntranceDropouts++;
                }
                sawBeachEntrance |= visible;
                if (Math.Abs(camera.GlobalPosition.Z-beachMouth.Z) < 96)
                {
                    if(terrain.MaximumCaveBorderCorrection>maximumCaveBorderCorrection)
                    {maximumCaveBorderCorrection=terrain.MaximumCaveBorderCorrection;maximumCaveBorderCorrectionLocation=$"camera={camera.GlobalPosition} elapsed={t:F2}s "+terrain.MaximumCaveBorderCorrectionLocation;}
                    maximumCavePreviewSourceError=Math.Max(maximumCavePreviewSourceError,terrain.MaximumCavePreviewSourceError);
                    caveChecks++;
                    if (terrain.HasCavePreviewOverlap || !visible ||
                        terrain.CaveBorderSegments == 0 || terrain.UncoveredCaveBorderSegments > 0)
                    {
                        if(caveGaps==0)
                        {
                            GD.Print($"First unstitched entrance frame at {t:F2}s, {terrain.UncoveredCaveBorderSegments} missing of {terrain.CaveBorderSegments} segments, max_correction={terrain.MaximumCaveBorderCorrection:F2}m, overlap={terrain.HasCavePreviewOverlap}, columns={stream._surface_columns}, {stream.surface_status}");
                        if(OS.GetCmdlineUserArgs().Contains("trace")||OS.GetCmdlineUserArgs().Contains("trace-entrance"))
                        {
                            var mouths=stream._bundle.TryGetValue("entrances",out var entranceValue)?entranceValue.AsGodotArray():new Godot.Collections.Array();
                            var bundleCell=stream._bundle.TryGetValue("cell",out var cellValue)?cellValue.AsVector2I():Vector2I.Zero;
                            var nearest=mouths.Select(value=>value.AsGodotDictionary()["point"].AsVector3())
                                .OrderBy(point=>point.DistanceTo(camera.GlobalPosition)).Take(4);
                            GD.Print($"CAVE_ENTRANCE_STATE region={stream._region} bundle_cell={bundleCell} local={stream._bundle.ContainsKey("local_only")} partial={stream._bundle.ContainsKey("partial_region")} mouths={mouths.Count} nearest={string.Join(';',nearest)} columns={stream.nearby_columns(camera.GlobalPosition).Keys}");
                        }
                        if(OS.GetCmdlineUserArgs().Contains("trace")||OS.GetCmdlineUserArgs().Contains("trace-entrance"))
                                GD.Print("CAVE_FLIGHT_FAILURE "+Json.Stringify(new Godot.Collections.Dictionary
                                {
                                    ["region"]=stream._region,["entrance"]=stream.EntranceDiagnostics,
                                    ["rim"]=terrain.CaveRimDiagnostics(stream.PendingRimColumns),["ring"]=terrain.get_ring_progress()
                                }));
                        }
                        caveGaps++;
                    }
                }
            }
        }
        ticks++;
        if (terrain.HasVisibleNearDetail(cell))
        {
            near++;
            seen.Add(key);
            if (lastCell!=key) { lastCell=key; longest = Math.Max(longest,(now-last)/1000.0); last=now; }
        }
        if (ticks%60==0 && Array.IndexOf(OS.GetCmdlineUserArgs(),"trace")>=0)
        {
            var progress=terrain.get_ring_progress();
            GD.Print($"t={t:F1} cell={cell} target={terrain.get_target_chunk()} active={progress["active"]} gen={progress["generation"]} ready={progress["ready"]}/{progress["requested"]} staged={progress["staged"]} jobs={progress["job_stages"]} workers={progress["workers"]} near={near}");
        }
        foreach(var pair in terrain._active_chunks)
        {
            var tile=pair.Key.AsVector3I();
            if(tile.Z is <1 or >2 || initialRings.Contains(tile) || !pair.Value.As<MeshInstance3D>().IsVisibleInTree())continue;
            double span=terrain.chunk_size*Math.Pow(TerrainRingLayout.Nesting,tile.Z);
            if(Math.Abs(tile.X-Math.Floor(camera.GlobalPosition.X/span))<=2 &&
                Math.Abs(tile.Y-Math.Floor(camera.GlobalPosition.Z/span))<=2)
            {
                newVisibleRingTiles.Add(tile);
                if(tile.Z==1&&firstVisibleSecond<0)firstVisibleSecond=t;
                if(tile.Z==2&&firstVisibleThird<0)firstVisibleThird=t;
            }
            if(Math.Abs(tile.X-Math.Floor(camera.GlobalPosition.X/span))>1 || Math.Abs(tile.Y-Math.Floor(camera.GlobalPosition.Z/span))>1)continue;
            movingRings.Add(tile);
            if(tile.Z==1 && firstSecond<0)firstSecond=t;
            if(tile.Z==2 && firstThird<0)firstThird=t;
        }
        foreach(var tile in terrain.VisibleMiddle)
        {
            if(initialRings.Contains(tile))continue;
            double span=terrain.chunk_size*Math.Pow(TerrainRingLayout.Nesting,tile.Z);
            if(Math.Abs(tile.X-Math.Floor(camera.GlobalPosition.X/span))<=2 &&
                Math.Abs(tile.Y-Math.Floor(camera.GlobalPosition.Z/span))<=2)
            {
                newVisibleRingTiles.Add(tile);
                if(tile.Z==1&&firstVisibleSecond<0)firstVisibleSecond=t;
                if(tile.Z==2&&firstVisibleThird<0)firstVisibleThird=t;
            }
            movingRings.Add(tile);
            if(tile.Z==1 && firstSecond<0)firstSecond=t;
            if(tile.Z==2 && firstThird<0)firstThird=t;
        }
        if(t < duration) return;
        // Stop processing before optional reporting so a diagnostic exception
        // cannot restart the completed flight indefinitely every frame.
        SetProcess(false);
        if(framePacing)
        {
            GD.Print("Frame pacing stationary frame: "+FrameStats(stationaryFrames));
            GD.Print("Frame pacing moving frame: "+FrameStats(movingFrames));
            GD.Print("Frame pacing moving while loading: "+FrameStats(loadingFrames));
            GD.Print("Frame pacing stationary render GPU: "+FrameStats(renderGpu));
            GD.Print("Frame pacing moving render GPU: "+FrameStats(movingGpu));
            GD.Print("Frame pacing stationary render CPU: "+FrameStats(renderCpu));
            GD.Print("Frame pacing stationary streaming CPU: "+FrameStats(stationaryStreaming));
            GD.Print("Frame pacing moving streaming CPU: "+FrameStats(movingStreaming));
            GD.Print($"Frame pacing coverage: {near}/{ticks}, ground holes={holes}/{groundChecks}, initial={initialRings.Count}, active={terrain._active_chunks.Count}, new_cells={seen.Count}, error={terrain.last_error}");
            if(OS.GetCmdlineUserArgs().Contains("terrain-thread-cpu"))
            {
                using var timings=terrain.get_ring_progress();
                GD.Print("Flight terrain stage timings: "+Json.Stringify(timings["main_stage_timings"]));
                using var cutProfile=PredatorIsle.Caves.CaveSurfaceTransaction.CollisionProfile;
                GD.Print("Flight cave cut timings: "+Json.Stringify(cutProfile));
            }
        }
        GD.Print($"Moving ring 2/3 newly visible tiles: {System.Linq.Enumerable.Count(movingRings,p=>p.Z==1)}/{System.Linq.Enumerable.Count(movingRings,p=>p.Z==2)}; first seen at {firstSecond:F2}/{firstThird:F2} seconds");
        GD.Print($"New visible ring 2/3 tiles within five-by-five: {newVisibleRingTiles.Count(p=>p.Z==1)}/{newVisibleRingTiles.Count(p=>p.Z==2)}; first seen at {firstVisibleSecond:F2}/{firstVisibleThird:F2} seconds");
        if(OS.GetCmdlineUserArgs().Contains("terrain-streaming-history"))
        {
            using var history=terrain.RingSchedulingHistory();
            foreach(var item in history)
            {
                var row=item.AsGodotDictionary();
                if(row["key"].AsVector3I().Z==2)GD.Print("FLIGHT_RING3_EVENT "+Json.Stringify(row));
            }
        }
        if(OS.GetCmdlineUserArgs().Contains("trace-inventory"))
        {
            using var inventory=terrain.get_terrain_ownership_inventory();
            inventory.Remove("entries");
            GD.Print("FLIGHT_RENDER_INVENTORY "+Json.Stringify(inventory));
            GD.Print($"FLIGHT_RENDER_COUNTS objects={RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalObjectsInFrame)} primitives={RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame)} draws={RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame)}");
        }
        if(OS.GetCmdlineUserArgs().Contains("trace")||OS.GetCmdlineUserArgs().Contains("trace-ring"))
        {
            var visibleThird=terrain._active_chunks.Where(pair=>pair.Key.AsVector3I().Z==2&&pair.Value.As<MeshInstance3D>().IsVisibleInTree()).Select(pair=>pair.Key.AsVector3I())
                .Concat(terrain.VisibleMiddle.Where(key=>key.Z==2)).Distinct().OrderBy(key=>key.X).ThenBy(key=>key.Y);
            GD.Print($"FLIGHT_RING3_DIAGNOSTIC triggered={triggered[2]} initial={string.Join(';',initialRings.Where(key=>key.Z==2))} visible={string.Join(';',visibleThird)} camera={camera.GlobalPosition}");
            var ringCenter=(Vector2I)(new Vector2(camera.GlobalPosition.X,camera.GlobalPosition.Z)/800).Floor();
            for(int x=-1;x<=1;x++)
            {
                var ahead=new Vector3I(ringCenter.X+x,ringCenter.Y+1,2);
                GD.Print($"FLIGHT_RING3_WORK tile={ahead} state={Json.Stringify(terrain.RingFlightTileWorkState(ahead))}");
            }
        }
        longest=Math.Max(longest,(now-last)/1000.0);
        GD.Print($"FLIGHT speed={speed} cells={seen.Count} near={near}/{ticks} longest={longest:F2}s active={terrain._active_chunks.Count} error={terrain.last_error}");
        if(auditGround)GD.Print($"Coverage audit: {groundChecks} terrain samples, {holes} uncovered, {caveChecks} entrance frames, {caveGaps} unstitched, maximum cave border correction {maximumCaveBorderCorrection:F2}m");
        if(auditGround&&maximumCaveBorderCorrection>0)GD.Print($"Maximum cave border correction location: {maximumCaveBorderCorrectionLocation}");
        if(auditGround&&cavePass)GD.Print($"Maximum cave-adjacent preview morph: {maximumCavePreviewSourceError:F2}m");
        if (cavePass) GD.Print($"Beach entrance disappeared in {beachEntranceDropouts} frames after first publication");
        SetProcess(false);
        bool observersPassed=GetChildren().OfType<PredatorIsle.Checks.TerrainFlightObserver>().All(observer=>observer.AcceptancePassed);
        // Neighbor presence alone does not prove a fitted entrance is sound:
        // a coarse terrain owner can be tens of metres from the cave edge and
        // the bridge then stretches into the visible spikes seen in flight.
        // Fail this fixture when that correction is excessive as well.
        bool coveragePassed=!auditGround || groundChecks>0&&holes==0&&
            (!cavePass || caveChecks>0&&caveGaps==0&&beachEntranceDropouts==0&&maximumCaveBorderCorrection<=6f);
        if(framePacing)
        {
            bool followed= !longFlight || triggered[2] && movingRings.Any(p=>p.Z==1) && movingRings.Any(p=>p.Z==2);
            if(longFlight)
            {
                GD.Print($"Long flight route: duration={duration:F0}s, turn={(bend?turnTime:-1):F0}s, crossed800m={triggered[2]}, end={camera.GlobalPosition}");
                if(!followed)
                {
                    using var progress=terrain.get_ring_progress();
                    GD.Print("Long flight ring state: "+Json.Stringify(new Godot.Collections.Dictionary
                    {
                        ["rings"]=progress["rings"], ["publication_wait"]=progress["publication_wait"],
                        ["seconds_since_publication"]=progress["seconds_since_publication"],
                        ["pending_cell_transfers"]=progress["pending_cell_transfers"],
                        ["ready_cell_transfers"]=progress["ready_cell_transfers"],
                        ["published_cell_transfers"]=progress["published_cell_transfers"],
                        ["terrain_worker_allowance"]=progress["terrain_worker_allowance"]
                    }));
                    GD.PushError("Long flight must cross the independent 800m recenter boundary and publish new 160m and 800m tiles.");
                }
            }
            GetTree().Quit(observersPassed&&followed&&stationaryFrames.Count>0&&movingFrames.Count>0&&(walk ? triggered[0] && near>=ticks*.95 : movingRings.Count>0 && near>0)&&coveragePassed&&terrain.last_error.Length==0?0:1);
            return;
        }
        GetTree().Quit(observersPassed&&coveragePassed && (!triggered[1] || firstSecond>=0 && movingRings.Count(p=>p.Z==1)>=6) && (!triggered[2] || firstThird>=0 && movingRings.Count(p=>p.Z==2)>=3) && seen.Count>=Math.Ceiling(18*16/terrain.chunk_size) && longest<2 && near>=ticks*.8 && terrain.last_error.Length==0 && hudStep==3 && !speedReadout.Visible ? 0 : 1);
    }
}

