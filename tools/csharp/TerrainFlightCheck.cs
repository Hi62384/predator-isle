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
    private readonly HashSet<Vector3I> initialRings=new(),movingRings=new();
    private double firstSecond=-1,firstThird=-1;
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
    private readonly double[] caveCaptureTimes={3.88,4.18,4.48};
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
        cavePass=Array.IndexOf(OS.GetCmdlineUserArgs(),"cave-pass")>=0;
        auditGround=cavePass || Array.IndexOf(OS.GetCmdlineUserArgs(),"audit-ground")>=0;
        var world = GD.Load<PackedScene>("res://scenes/main.tscn").Instantiate();
        terrain = world.GetNode<ChunkTerrain>("Terrain");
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
            origin=beachMouth+new Vector3(0,94,-450);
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
            initialResidency=terrain.RequestedRingPlan?.Residency;
            flight = last = now;
        }
        bool longFlight=OS.GetCmdlineUserArgs().Contains("long-flight");
        // Keep the straight long-flight route intact. The combined turn route
        // first crosses its 800m boundary, then returns for three seconds;
        // turning after six seconds never leaves the retained middle window.
        bool longTurn=longFlight&&bend;
        double duration=longTurn?30:longFlight?27:12;
        double turnTime=longTurn?27:6;
        double t = (now-flight)/1000.0;
        if(framePacing)RecordFrame(delta,true);
        bool stopping=t>=duration && Array.IndexOf(OS.GetCmdlineUserArgs(),"settle")>=0;
        float speed=sprint?105:walk?6:35;
        var direction=longFlight?new Vector3(.25f,0,-1).Normalized():cavePass?Vector3.Back:bend?new Vector3(-1,0,-1).Normalized():Vector3.Right;
        double movementTime=stopping?duration:t;
        camera.GlobalPosition=origin+direction*speed*(float)Math.Min(movementTime,turnTime)+
            (bend?Vector3.Back:direction)*speed*(float)Math.Max(0,movementTime-turnTime);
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
        if(cavePass && t*speed<445)camera.LookAt(beachMouth);
        if(capture && DisplayServer.GetName()!="headless")
        {
            if(cavePass && cavePictures<caveCaptureTimes.Length && t>=caveCaptureTimes[cavePictures] && t<4.85)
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
                    caveChecks++;
                    if (terrain.HasCavePreviewOverlap || !visible ||
                        terrain.CaveBorderSegments == 0 || terrain.UncoveredCaveBorderSegments > 0)
                    {
                        if(caveGaps==0)GD.Print($"First unstitched entrance frame at {t:F2}s, {terrain.UncoveredCaveBorderSegments} missing of {terrain.CaveBorderSegments} segments, overlap={terrain.HasCavePreviewOverlap}, columns={stream._surface_columns}, {stream.surface_status}");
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
            if(Math.Abs(tile.X-Math.Floor(camera.GlobalPosition.X/span))>1 || Math.Abs(tile.Y-Math.Floor(camera.GlobalPosition.Z/span))>1)continue;
            movingRings.Add(tile);
            if(tile.Z==1 && firstSecond<0)firstSecond=t;
            if(tile.Z==2 && firstThird<0)firstThird=t;
        }
        foreach(var tile in terrain.VisibleMiddle)
        {
            if(initialRings.Contains(tile))continue;
            movingRings.Add(tile);
            if(tile.Z==1 && firstSecond<0)firstSecond=t;
            if(tile.Z==2 && firstThird<0)firstThird=t;
        }
        if(t < duration) return;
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
        }
        GD.Print($"Moving ring 2/3 newly visible tiles: {System.Linq.Enumerable.Count(movingRings,p=>p.Z==1)}/{System.Linq.Enumerable.Count(movingRings,p=>p.Z==2)}; first seen at {firstSecond:F2}/{firstThird:F2} seconds");
        longest=Math.Max(longest,(now-last)/1000.0);
        GD.Print($"FLIGHT speed={speed} cells={seen.Count} near={near}/{ticks} longest={longest:F2}s active={terrain._active_chunks.Count} error={terrain.last_error}");
        if(auditGround)GD.Print($"Coverage audit: {groundChecks} terrain samples, {holes} uncovered, {caveChecks} entrance frames, {caveGaps} unstitched");
        if (cavePass) GD.Print($"Beach entrance disappeared in {beachEntranceDropouts} frames after first publication");
        SetProcess(false);
        bool observersPassed=GetChildren().OfType<PredatorIsle.Checks.TerrainFlightObserver>().All(observer=>observer.AcceptancePassed);
        bool coveragePassed=!auditGround || groundChecks>0&&holes==0&&
            (!cavePass || caveChecks>0&&caveGaps==0&&beachEntranceDropouts==0);
        if(framePacing)
        {
            bool followed= !longFlight || triggered[2] && movingRings.Any(p=>p.Z==1) && movingRings.Any(p=>p.Z==2);
            if(longFlight)
            {
                GD.Print($"Long flight route: duration={duration:F0}s, turn={(bend?turnTime:-1):F0}s, crossed800m={triggered[2]}, end={camera.GlobalPosition}");
                if(!followed)GD.PushError("Long flight must cross the independent 800m recenter boundary and publish new 160m and 800m tiles.");
            }
            GetTree().Quit(observersPassed&&followed&&stationaryFrames.Count>0&&movingFrames.Count>0&&(walk ? triggered[0] && near>=ticks*.95 : movingRings.Count>0 && near>0)&&coveragePassed&&terrain.last_error.Length==0?0:1);
            return;
        }
        GetTree().Quit(observersPassed&&coveragePassed && (!triggered[1] || firstSecond>=0 && movingRings.Count(p=>p.Z==1)>=6) && (!triggered[2] || firstThird>=0 && movingRings.Count(p=>p.Z==2)>=3) && seen.Count>=Math.Ceiling(18*16/terrain.chunk_size) && longest<2 && near>=ticks*.8 && terrain.last_error.Length==0 && hudStep==3 && !speedReadout.Visible ? 0 : 1);
    }
}

