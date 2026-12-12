using Godot;
using PredatorIsle.Terrain;
using PredatorIsle.Checks;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using D=Godot.Collections.Dictionary;
using A=Godot.Collections.Array;

public partial class TerrainOwnershipRouteCheck:Node
{
    private static readonly Vector3 Origin=new(-20701,21850,8523);
    private static readonly Vector3[] Waypoints={Origin,Origin+new Vector3(12000,0,-10000),
        Origin+new Vector3(-6000,0,-2000),Origin};
    private const float Step=160;
    private ChunkTerrain terrain=null!;
    private Camera3D camera=null!;
    private ulong start,flight,stopped,nextMove,lastFrame,nextSample,settledSince;
    private int segment=1,steps,visualSamples,visualMisses,peakActive,peakRequested,peakStaged,checks;
    private int physicalSamples,physicalMisses,finalFrames;
    private long peakWorkingSet,peakPrivateBytes;
    private ulong nextRenderedLog;
    private bool rendered,finishing,physicsAudit,sampledRendering;
    private int renderedSpatialSamples;
    private readonly List<double> sampledRenderMs=new();
    private readonly long[] recentered=new long[4];
    private TerrainRingResidency.Selection? previous;
    private readonly List<double> movingFrameMs=new(),movingStreamingMs=new(),loadingFrameMs=new();
    private readonly A samples=new(),firstMisses=new(),failures=new();
    private D finalInventory=new(),meshAudit=new(),shaded=new(),wireframe=new();
    private string mode="terrain-high-altitude-route";

    public override void _Ready()
    {
        rendered=OS.GetCmdlineUserArgs().Contains("ownership-route-rendered");
        if(rendered)
        {
            mode="terrain-high-altitude-rendered";
            RenderingServer.SetDebugGenerateWireframes(true);
            RenderingServer.ViewportSetMeasureRenderTime(GetViewport().GetViewportRid(),true);
            DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
            // Mesa llvmpipe took >150 seconds to render the loading frames
            // for a cut whose simulation completes in seconds. Separate the
            // simulation and rasterization workloads, without reducing any
            // ring, terrain detail, spatial route or coverage assertion.
            sampledRendering=OS.GetEnvironment("LIBGL_ALWAYS_SOFTWARE")=="1";
            if(sampledRendering)RenderingServer.RenderLoopEnabled=false;
        }
        var world=GD.Load<PackedScene>("res://scenes/main.tscn").Instantiate();
        terrain=world.GetNode<ChunkTerrain>("Terrain");
        camera=world.GetNode<Camera3D>("FreeCamera");
        camera.Position=Origin;
        AddChild(world);
        // Production startup may choose its configured biome spawn. Request the
        // reported position through normal live camera movement, not a fake cut.
        camera.GlobalPosition=Origin;
        camera.LookAt(Origin+new Vector3(0,-21850,-1500));
        Input.MouseMode=Input.MouseModeEnum.Visible;
        start=lastFrame=Time.GetTicksUsec();
    }

    private bool Complete()=>terrain.RequestedRingPlan is { } plan&&
        terrain.committed_revision==terrain.partition_revision&&
        terrain._active_chunks.Count==plan.Patches.Length&&terrain._staged.Count==0&&
        plan.Patches.All(p=>terrain._active_chunks.ContainsKey(p.Key))&&!terrain._teleport_pending;

    private void Observe(ulong now)
    {
        if(terrain.RequestedRingPlan is { } plan)
        {
            peakRequested=Math.Max(peakRequested,plan.Patches.Length);
            if(plan.Residency is {} selection)
            {
                if(previous is {} prior)
                    for(int i=0;i<4;i++)if(prior.At(i).Anchor!=selection.At(i).Anchor)recentered[i]++;
                previous=selection;
            }
        }
        peakActive=Math.Max(peakActive,terrain._active_chunks.Count);
        peakStaged=Math.Max(peakStaged,terrain._staged.Count);
        if(now<nextSample)return;
        nextSample=now+1000000;
        using var process=Process.GetCurrentProcess();
        long bytes=process.WorkingSet64;peakWorkingSet=Math.Max(peakWorkingSet,bytes);
        long privateBytes=process.PrivateMemorySize64;peakPrivateBytes=Math.Max(peakPrivateBytes,privateBytes);
        long gpuBytes=checked((long)RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.VideoMemUsed));
        long staticBytes=(long)OS.GetStaticMemoryUsage();
        // Emit bounded progress to the owned runner's stdout. Even if the
        // memory/deadline watchdog terminates the process before a semantic
        // report, distinguish startup/compiler pressure from movement growth.
        if(rendered&&now>=nextRenderedLog)
        {
            nextRenderedLog=now+5000000;
            GD.Print($"OWNERSHIP_RENDER_PROGRESS elapsed_ms={(now-start)/1000.0:F0} phase={(flight==0?"startup":stopped==0?"movement":"settle")} steps={steps} active={terrain._active_chunks.Count} staged={terrain._staged.Count} private_mib={privateBytes/1048576.0:F1} working_mib={bytes/1048576.0:F1} static_mib={staticBytes/1048576.0:F1} managed_mib={GC.GetTotalMemory(false)/1048576.0:F1} video_mib={gpuBytes/1048576.0:F1}");
        }
        samples.Add(new D{["elapsed_ms"]=(now-start)/1000.0,["position"]=camera.GlobalPosition,
            ["active"]=terrain._active_chunks.Count,["requested"]=terrain.RequestedRingPlan?.Patches.Length??0,
            ["staged"]=terrain._staged.Count,["working_set_bytes"]=bytes,["private_bytes"]=privateBytes,
            ["static_memory_bytes"]=staticBytes,["gpu_video_memory_bytes"]=gpuBytes,["managed_bytes"]=GC.GetTotalMemory(false),
            ["streaming_ms"]=terrain.LastTerrainStreamingMilliseconds,["partition"]=terrain.partition_revision,
            ["committed"]=terrain.committed_revision,["segment"]=segment});
    }

    public override void _Process(double delta)
    {
        if(finishing)return;
        ulong now=Time.GetTicksUsec();
        double wall=(now-lastFrame)/1000.0;lastFrame=now;
        Observe(now);
        if(terrain.last_error.Length>0||!string.IsNullOrEmpty(terrain._cave_streamer?.last_error))
        {Fail("Production worker error: "+terrain.last_error+" "+terrain._cave_streamer?.last_error);return;}
        if(flight==0)
        {
            loadingFrameMs.Add(wall);
            if(Complete()&&terrain.RequestedRingPlan?.Residency is {} state)
            {
                previous=state;Array.Clear(recentered);
                flight=nextMove=now;
            }
            else if(now-start>150000000)Fail("Initial production cut did not complete");
            return;
        }
        if(stopped==0)
        {
            movingFrameMs.Add(wall);movingStreamingMs.Add(terrain.LastTerrainStreamingMilliseconds);
            if(now>=nextMove)
            {
                // Audit the position processed by the previous scene frames.
                // One fixed spatial sample per move, even on a slow renderer.
                var cell=terrain.world_to_chunk(camera.GlobalPosition);
                for(int z=-1;z<=1;z++)for(int x=-1;x<=1;x++)
                {
                    visualSamples++;
                    var point=cell+new Vector2I(x,z);
                    if(terrain.HasVisibleGround(point))continue;
                    visualMisses++;
                    if(firstMisses.Count<32)firstMisses.Add(new D{["position"]=camera.GlobalPosition,["cell"]=point,["time_ms"]=(now-flight)/1000.0});
                }
                if(sampledRendering)
                {
                    ulong drawStart=Time.GetTicksUsec();
                    RenderingServer.ForceDraw();
                    sampledRenderMs.Add((Time.GetTicksUsec()-drawStart)/1000.0);
                    renderedSpatialSamples++;
                }
                if(segment>=Waypoints.Length){stopped=Time.GetTicksUsec();return;}
                var pointTo=Waypoints[segment];var direction=pointTo-camera.GlobalPosition;
                if(direction.Length()<=Step){camera.GlobalPosition=pointTo;segment++;}
                else camera.GlobalPosition+=direction.Normalized()*Step;
                steps++;nextMove=Time.GetTicksUsec()+160000;
            }
            return;
        }
        if(!Complete())
        {settledSince=0;finalFrames=0;if(now-stopped>150000000)Fail("Final production cut did not settle");return;}
        if(settledSince==0)settledSince=now;
        finalFrames++;
        if(now-settledSince<1500000||finalFrames<3)return;
        // Physics queries belong to _PhysicsProcess. Wait for real engine
        // collision activation before taking the final inventory.
        if(!physicsAudit){physicsAudit=true;return;}
        if(physicalSamples==0)return;
        finishing=true;SetProcess(false);
        Finish();
    }

    public override void _PhysicsProcess(double delta)
    {
        if(!physicsAudit||physicalSamples>0||!Complete())return;
        var cell=terrain.world_to_chunk(camera.GlobalPosition);
        var state=terrain.GetWorld3D().DirectSpaceState;
        for(int z=-1;z<=1;z++)for(int x=-1;x<=1;x++)
        {
            var point=cell+new Vector2I(x,z);
            float px=(float)((point.X+.5)*terrain.chunk_size),pz=(float)((point.Y+.5)*terrain.chunk_size);
            using var query=PhysicsRayQueryParameters3D.Create(new Vector3(px,30000,pz),new Vector3(px,-20000,pz),1);
            query.CollideWithAreas=false;
            using var hit=state.IntersectRay(query);
            physicalSamples++;if(hit.Count==0)physicalMisses++;
        }
    }

    private void Require(bool condition,string error)
    {checks++;if(!condition)failures.Add(error);}

    private async void Finish()
    {
        try
        {
            finalInventory=terrain.get_terrain_ownership_inventory();
            meshAudit=terrain.AuditPublishedGroundIndices();
            int expected=finalInventory["requested"].AsInt32();
            Require(camera.GlobalPosition.DistanceTo(Origin)<.01f,"Route failed to return to the exact reported position");
            Require(steps>100&&visualSamples>900,"Insufficient fixed spatial movement samples");
            Require(recentered.All(n=>n>0)&&recentered[3]>=2,"Did not exercise all independent ring anchors and multiple far recenters");
            Require(visualMisses==0,"A previously warmed flight encountered an uncovered ground cell");
            Require(physicalSamples==9&&physicalMisses==0,"Settled ground collision failed actual physics rays");
            Require(Complete()&&expected>0&&finalInventory["canonical"].AsInt32()==expected,"Final scene does not match requested canonical ownership");
            foreach(string key in new[]{"retained_fallback","staged","fine_preview","middle_preview",
                "untracked_visible_terrain_nodes","retiring_scene_nodes","missing_ownership_metadata","mismatched_ownership_metadata"})
                Require(finalInventory[key].AsInt32()==0,"Settled inventory has residual "+key);
            Require(finalInventory["canonical_owned_overlap_m2"].AsDouble()<.01&&
                finalInventory["requested_uncovered_canonical_m2"].AsDouble()<.01,"Actual canonical ownership metadata has overlap or uncovered area");
            Require(meshAudit["checked_meshes"].AsInt32()==expected&&meshAudit["missing_meshes"].AsInt32()==0&&
                meshAudit["mismatched_meshes"].AsInt32()==0&&meshAudit["double_drawn_ground_meshes"].AsInt32()==0,
                "Submitted canonical ground meshes differ from their proven topology or draw twice");
            Require(peakActive<=Math.Max(expected,peakRequested)*2,"Active canonical residency exceeded its two-cut bound");
            if(rendered)
            {
                Require(terrain._water?.Mesh is PlaneMesh aerialWater&&
                    aerialWater.SubdivideWidth==0&&aerialWater.SubdivideDepth==0&&
                    aerialWater.Material is ShaderMaterial aerialMaterial&&
                    aerialMaterial.Shader.ResourcePath=="res://shaders/ocean.gdshader",
                    "Production aerial route retained dense geometry or depth-reading coastal water");
                if(sampledRendering)
                {
                    Require(renderedSpatialSamples==visualSamples/9&&renderedSpatialSamples==steps+1,
                        "Software rasterization omitted one or more fixed route positions.");
                    RenderingServer.RenderLoopEnabled=true;
                }
                // The user's actual report was wireframe at high altitude.
                // Capture identical settled geometry and camera in both modes.
                // Suppress the changing HUD only for the paired captures. Its
                // FPS counter must not be the sole difference between images.
                var ui=terrain.GetNodeOrNull<CanvasLayer>("../Interface");
                bool uiVisible=ui?.Visible??false;
                if(ui is not null)ui.Visible=false;
                GD.Print($"OWNERSHIP_RENDER_CAPTURE steps={steps} settled_owners={expected} phase=shaded");
                try
                {
                    var shadeResult=await Capture(Viewport.DebugDrawEnum.Disabled,"shaded");shaded=shadeResult.Item1;byte[] shade=shadeResult.Item2;
                    GD.Print($"OWNERSHIP_RENDER_CAPTURE steps={steps} settled_owners={expected} phase=wireframe");
                    var wireResult=await Capture(Viewport.DebugDrawEnum.Wireframe,"wireframe");wireframe=wireResult.Item1;byte[] wire=wireResult.Item2;
                    Require(shade.Length>0&&wire.Length==shade.Length&&!shade.AsSpan().SequenceEqual(wire),"Shaded and wireframe captures were absent or indistinguishable");
                    Require(shaded["width"].AsInt32()==wireframe["width"].AsInt32()&&shaded["height"].AsInt32()==wireframe["height"].AsInt32(),
                        "Shaded and wireframe viewport dimensions differ");
                    int changedPixels=0;
                    if(shade.Length==wire.Length&&shade.Length%4==0)
                        for(int i=0;i<shade.Length;i+=4)
                            if(shade[i]!=wire[i]||shade[i+1]!=wire[i+1]||shade[i+2]!=wire[i+2])changedPixels++;
                    wireframe["changed_rgb_pixels_from_shaded"]=changedPixels;
                    Require(changedPixels>0,"Wireframe capture has no differing RGB pixels");
                    Require(Complete()&&camera.GlobalPosition.DistanceTo(Origin)<.01f,"Terrain or camera changed during final captures");
                }
                finally
                {
                    GetViewport().DebugDraw=Viewport.DebugDrawEnum.Disabled;
                    if(ui is not null)ui.Visible=uiVisible;
                }
            }
            Report();
        }
        catch(Exception error){failures.Add(error.ToString());Report();}
    }

    private async System.Threading.Tasks.Task<(D,byte[])> Capture(Viewport.DebugDrawEnum debug,string name)
    {
        GetViewport().DebugDraw=debug;
        for(int i=0;i<3;i++)await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
        var wall=new List<double>();var gpu=new List<double>();var cpu=new List<double>();
        ulong last=Time.GetTicksUsec();
        for(int i=0;i<12;i++)
        {
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            ulong now=Time.GetTicksUsec();wall.Add((now-last)/1000.0);last=now;
            Rid viewport=GetViewport().GetViewportRid();
            gpu.Add(RenderingServer.ViewportGetMeasuredRenderTimeGpu(viewport));
            cpu.Add(RenderingServer.ViewportGetMeasuredRenderTimeCpu(viewport));
        }
        using var image=GetViewport().GetTexture().GetImage();
        string path="res://data/terrain-high-altitude-"+name+".png";
        var saved=image.SavePng(path);
        Require(saved==Error.Ok&&!image.IsEmpty(),"Cannot capture "+name+": "+saved);
        image.Convert(Image.Format.Rgba8);
        var pixels=image.GetData();
        return (new D{["path"]=path,["viewport_debug_mode"]=(int)debug,["width"]=image.GetWidth(),["height"]=image.GetHeight(),
            ["rgba_sha256"]=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(pixels)),["frame_wall_ms"]=Stats(wall),
            ["renderer_gpu_ms"]=Stats(gpu),["renderer_cpu_ms"]=Stats(cpu),
            ["gpu_frame_primitives"]=RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame),
            ["gpu_frame_draw_calls"]=RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame)},pixels);
    }

    private static D Stats(List<double> values)
    {
        if(values.Count==0)return new D{["samples"]=0};
        var sorted=values.OrderBy(x=>x).ToArray();
        double P(double p)=>sorted[Math.Clamp((int)Math.Ceiling(sorted.Length*p)-1,0,sorted.Length-1)];
        double mean=sorted.Average();
        return new D{["samples"]=sorted.Length,["mean"]=mean,["p50"]=P(.5),["p95"]=P(.95),["p99"]=P(.99),
            ["worst"]=sorted[^1],["reciprocal_mean_hz"]=mean>0?1000/mean:0};
    }

    private void Fail(string reason){finishing=true;SetProcess(false);failures.Add(reason);Report();}
    public override void _ExitTree()
    {
        if(sampledRendering)RenderingServer.RenderLoopEnabled=true;
    }
    private void Report()
    {
        bool passed=failures.Count==0;
        var evidence=new D
        {
            ["origin"]=Origin,["final_position"]=camera.GlobalPosition,["waypoints"]=Waypoints,["step_metres"]=Step,
            ["movement_steps"]=steps,["recenter_counts"]=recentered,["visual_samples"]=visualSamples,["visual_misses"]=visualMisses,
            ["first_visual_misses"]=firstMisses,["final_physical_samples"]=physicalSamples,["final_physical_misses"]=physicalMisses,
            ["peak_active"]=peakActive,["peak_staged"]=peakStaged,["peak_requested"]=peakRequested,
            ["peak_working_set_bytes"]=peakWorkingSet,["sampled_peak_private_bytes"]=peakPrivateBytes,["sampled_progress"]=samples,
            ["startup_ms"]=flight==0?-1:(flight-start)/1000.0,["movement_ms"]=stopped==0?-1:(stopped-flight)/1000.0,
            ["settle_ms"]=settledSince==0?-1:(settledSince-stopped)/1000.0,
            ["loading_wall_ms"]=Stats(loadingFrameMs),["moving_wall_ms"]=Stats(movingFrameMs),["moving_streaming_ms"]=Stats(movingStreamingMs),
            ["inventory"]=finalInventory,["ground_index_audit"]=meshAudit,["final_progress"]=terrain.get_ring_progress(),
            ["shaded_capture"]=shaded,["wireframe_capture"]=wireframe,["renderer"]=RenderingServer.GetCurrentRenderingMethod(),
            ["adapter"]=RenderingServer.GetVideoAdapterName(),["display"]=DisplayServer.GetName(),
            ["rendered"]=rendered,["sampled_software_rendering"]=sampledRendering,
            ["rendered_spatial_samples"]=renderedSpatialSamples,["sampled_render_call_ms"]=Stats(sampledRenderMs),
            ["failures"]=failures,
            ["scope"]="Saved main scene at reported coordinates; same fixed 160m spatial samples and production settings. For Mesa software mode, render each spatial sample explicitly and measure continuous shaded/wireframe frames after settlement. Loading and between-sample logic are not continuously rasterized. Headless and sampled simulation wall times are not rendered FPS; final continuous software frame timing is not hardware performance. Moving coverage and final actual collision/mesh index checks are separate."
        };
        MigrationEvidence.Write(mode,checks,passed,evidence,passed?"":string.Join("; ",failures.Select(v=>v.AsString())));
        GD.Print("TERRAIN_OWNERSHIP_ROUTE "+mode+" passed="+passed+" steps="+steps+" visual_misses="+visualMisses+" final_collision_misses="+physicalMisses);
        GetTree().Quit(passed?0:1);
    }
}
