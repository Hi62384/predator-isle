using Godot;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using PredatorIsle.Caves;
using PredatorIsle.Player;
using PredatorIsle.Terrain;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

/// <summary>Actual main-scene inspection of a recorded ordinary cave eye.
/// This does not need or invent a surface entrance. All terrain, cave meshes,
/// collision, materials and streaming remain the live production pipeline.</summary>
public partial class CaveLiveInspection : Node
{
    private sealed class ViewReadiness
    {
        internal readonly HashSet<Vector3I> Required=new();
        internal readonly List<Vector3I> Missing=new(),Invalid=new(),Unplanned=new();
        internal readonly Dictionary<Vector3I,ulong> ResidentNodes=new();
        internal bool BundleComplete,PlanCurrent,TraversalReady;
        internal long Generation,BundleId=-1;
        internal Vector3 Eye;
        internal float Radius;
        internal int Resident,RayHits,Frontiers,Loaded,Pending,Jobs,MaterialMismatches;
        internal bool Ready=>BundleComplete&&PlanCurrent&&TraversalReady&&Required.Count>0&&
            Missing.Count==0&&Invalid.Count==0&&Frontiers==0&&RayHits>=3&&MaterialMismatches==0;
        internal bool SameView(ViewReadiness other)
        {
            if(Generation!=other.Generation||BundleId!=other.BundleId||
                Eye.DistanceSquaredTo(other.Eye)>=.0001f||!Required.SetEquals(other.Required)||
                ResidentNodes.Count!=other.ResidentNodes.Count)return false;
            foreach(var entry in ResidentNodes)
                if(!other.ResidentNodes.TryGetValue(entry.Key,out ulong id)||id!=entry.Value)return false;
            return true;
        }
        internal D Report()
        {
            static A Keys(IEnumerable<Vector3I> values)
            {var result=new A();foreach(var value in values)result.Add(value);return result;}
            return new D{["ready"]=Ready,["generation"]=Generation,["bundle_id"]=BundleId,["visible_radius_m"]=Radius,
                ["bundle_complete"]=BundleComplete,["plan_current"]=PlanCurrent,["traversal_ready"]=TraversalReady,
                ["required_visible_cells"]=Required.Count,["resident_visible_cells"]=Resident,
                ["missing_visible_cells"]=Keys(Missing),["invalid_visible_cells"]=Keys(Invalid),
                ["visible_cells_outside_current_plan"]=Keys(Unplanned),["cave_collision_ray_hits"]=RayHits,
                ["frontier_occluders_in_visible_radius"]=Frontiers,["material_mismatches"]=MaterialMismatches,
                ["loaded_cells"]=Loaded,["pending_cells"]=Pending,["jobs"]=Jobs};
        }
    }
    private int checks;
    private readonly D evidence=new();
    private void Require(bool value,string error){checks++;if(!value)throw new InvalidOperationException(error);}
    private static float Number(string value)=>float.Parse(value,CultureInfo.InvariantCulture);
    private static Vector3 Vector(string text)
    {var values=text.Split(',');if(values.Length!=3)throw new ArgumentException("Expected x,y,z");return new(Number(values[0]),Number(values[1]),Number(values[2]));}

    public override async void _Ready()
    {
        long seed=73921;var region=Vector2I.Zero;var eye=Vector3.Inf;var look=Vector3.Forward;
        string folder=ProjectSettings.GlobalizePath("res://.godot/cave-visual-evidence");
        Node? world=null;bool neutral=false,automatic=false,captureOnly=false;
        var captures=new A();evidence["captures"]=captures;
        var startup=new D();evidence["startup_phases_ms"]=startup;
        ulong phase=Time.GetTicksUsec();
        void Mark(string name)
        {
            ulong now=Time.GetTicksUsec();startup[name]=(now-phase)/1000.0;phase=now;
            GD.Print($"LIVE_CAVE_PHASE {name}={startup[name]}");
        }
        try
        {
            foreach(var arg in OS.GetCmdlineUserArgs())
            {
                if(arg.StartsWith("seed="))seed=long.Parse(arg[5..],CultureInfo.InvariantCulture);
                else if(arg.StartsWith("region=")){var v=arg[7..].Split(',');region=new(int.Parse(v[0]),int.Parse(v[1]));}
                else if(arg.StartsWith("eye="))eye=Vector(arg[4..]);
                else if(arg.StartsWith("look="))look=Vector(arg[5..]).Normalized();
                else if(arg.StartsWith("capture-dir="))folder=ProjectSettings.GlobalizePath(arg[12..]);
                else if(arg=="neutral")neutral=true;
                else if(arg=="automatic")automatic=true;
                else if(arg=="capture-only")captureOnly=true;
            }
            Require(DisplayServer.GetName()!="headless","Live visual inspection requires a graphical Godot environment");
            Require(eye.IsFinite()&&look.IsFinite()&&look.LengthSquared()>.5f,"A finite recorded eye and view direction are required");
            Directory.CreateDirectory(folder);
            evidence["seed"]=seed;evidence["region"]=region;evidence["recorded_eye"]=eye;
            evidence["adapter"]=RenderingServer.GetVideoAdapterName();
            evidence["scope"]="Actual main-scene flight and viewport captures at a recorded ordinary cave. Does not establish all-world morphology or hardware frame pacing.";
            GD.Print($"LIVE_CAVE_INSPECTION creating scene seed={seed} region={region} eye={eye}");
            world=GD.Load<PackedScene>("res://scenes/main.tscn").Instantiate();
            Mark("scene_resource_and_instance_ms");
            var terrain=world.GetNode<ChunkTerrain>("Terrain");terrain.world_seed=seed;
            terrain.InitialFreeCameraEye=eye;
            AddChild(world);
            Mark("world_ready_ms");
            var caves=terrain.GetNode<CaveStreamer>("CaveStreaming");
            var camera=world.GetNode<FreeCamera>("FreeCamera");
            Require(camera.GlobalPosition.DistanceSquaredTo(eye)<.0001f,
                "Inspection must prime the recorded eye, not an unrelated surface start");
            evidence["initial_streaming_eye"]=camera.GlobalPosition;
            using var work=caves.worker()??throw new InvalidOperationException("Live cave worker is unavailable");
            Mark("inspection_worker_ms");
            var map=work.BuildLocalMap(region);
            Mark("inspection_local_generation_ms");
            evidence["local_generation_profile"]=work.network.LastGenerationProfile.Duplicate();
            Require(work.use_bundle(map),"Recorded ordinary cave failed to compile");
            Mark("inspection_local_compile_ms");
            var canonical=(CaveField)work.field;
            double CaveOnly(Vector3 point)=>canonical is PortalCaveField portal?portal.cave_sample(point):canonical.sample(point);
            double scalar=CaveOnly(eye);evidence["canonical_eye_scalar"]=scalar;
            foreach(var offset in new[]{Vector3.Zero,Vector3.Up*2,Vector3.Right*2,Vector3.Left*2,look*10,look*20})
            {
                double distance=canonical.SampleWithController(eye+offset,out int controller);
                int feature=controller/2;
                if(controller>=0&&feature<canonical.Kinds.Count)
                    GD.Print($"CAVE_APERTURE {eye+offset} scalar={distance:F3} kind={canonical.Kinds[feature]} style={canonical.Styles[feature]} size={canonical.Dimensions[feature]} from={canonical.Begins[feature]} to={canonical.Ends[feature]}");
            }
            double groundAtEye=canonical.ground_height(eye);
            evidence["terrain_height_at_eye"]=groundAtEye;
            evidence["rock_cover_at_eye_m"]=groundAtEye-eye.Y;
            evidence["eye_location"]=groundAtEye-eye.Y>.25?"underground":"surface or open air";
            evidence["composite_eye_scalar"]=canonical.sample(eye);
            Require(scalar<-.25,"Recorded eye is no longer in natural air; the case must be recorded as rejected, not silently relocated");
            camera.GlobalPosition=eye;camera.LookAt(eye+look);
            camera._set_debug_overlay_visible(false);
            // Two fixed view-space lights expose the real interpolated mesh
            // normals without textures, sky tint or distance fog flattening
            // the geometry. Keep the production vertex projection and back
            // culling, so neutral inspection cannot hide reversed faces.
            using var grayShader=new Shader{Code="""
                shader_type spatial;
                render_mode unshaded, cull_back, fog_disabled;
                #include "res://shaders/cave_vertex_projection.gdshaderinc"
                void vertex(){POSITION=cave_project_vertex(VERTEX,MODEL_MATRIX,VIEW_MATRIX,INV_VIEW_MATRIX,PROJECTION_MATRIX,MODELVIEW_MATRIX);}
                void fragment(){
                    vec3 n=normalize(NORMAL);
                    float key=max(0.0,dot(n,normalize(vec3(-.45,.65,.6))));
                    float fill=max(0.0,dot(n,normalize(vec3(.7,-.25,.6))));
                    ALBEDO=vec3(.12+.62*key+.16*fill);
                }
                """};
            using var gray=new ShaderMaterial{Shader=grayShader};
            void MaterialMode()
            {
                foreach(var value in caves._cells.Values)
                {
                    var mesh=value.As<MeshInstance3D>();
                    if(GodotObject.IsInstanceValid(mesh)&&mesh!.MaterialOverride!=(neutral?gray:null))
                        mesh.MaterialOverride=neutral?gray:null;
                }
            }
            int RayHits()
            {
                int hits=0;var space=camera.GetWorld3D().DirectSpaceState;
                foreach(var direction in new[]{Vector3.Right,Vector3.Left,Vector3.Up,Vector3.Down,Vector3.Forward,Vector3.Back})
                {
                    using var query=PhysicsRayQueryParameters3D.Create(camera.GlobalPosition,camera.GlobalPosition+direction*512);
                    var hit=space.IntersectRay(query);
                    if(hit.Count>0&&hit["collider"].AsGodotObject() is StaticBody3D body&&body.Name=="CaveCollision")hits++;
                }
                return hits;
            }
            A RayEvidence()
            {
                var rays=new A();var space=camera.GetWorld3D().DirectSpaceState;var from=camera.GlobalPosition;
                foreach(var direction in new[]{Vector3.Right,Vector3.Left,Vector3.Up,Vector3.Down,Vector3.Forward,Vector3.Back,-camera.GlobalBasis.Z})
                {
                    using var query=PhysicsRayQueryParameters3D.Create(from,from+direction*512);
                    var hit=space.IntersectRay(query);var record=new D{["direction"]=direction,["hit"]=hit.Count>0};
                    if(hit.Count>0)
                    {
                        var position=hit["position"].AsVector3();record["position"]=position;
                        record["distance_m"]=from.DistanceTo(position);
                        record["collider"]=hit["collider"].AsGodotObject() is Node node?node.Name.ToString():"non-node";
                        record["cave_only_scalar_at_hit"]=CaveOnly(position);
                        record["composite_scalar_at_hit"]=canonical.sample(position);
                        record["surface_cover_at_hit_m"]=canonical.ground_height(position)-position.Y;
                    }
                    rays.Add(record);
                }
                return rays;
            }
            ViewReadiness Readiness()
            {
                var point=camera.GlobalPosition;
                var currentRegion=new Vector2I(Mathf.FloorToInt(point.X/1536),Mathf.FloorToInt(point.Z/1536));
                long bundleId=caves._bundle.TryGetValue(CaveCompiledFields.BundleId,out var stamp)?stamp.AsInt64():-1;
                var state=new ViewReadiness{Generation=caves._generation,BundleId=bundleId,Eye=point,
                    Radius=(float)caves.configuration!.Get("visible_radius_metres").AsDouble(),
                    BundleComplete=caves._region==currentRegion&&bundleId>=0&&
                        !caves._bundle.ContainsKey("local_only")&&!caves._discovery_pending,
                    PlanCurrent=caves._last_plan.IsFinite()&&caves._last_plan.DistanceTo(point)<16,
                    TraversalReady=caves.traversal_ready(point),RayHits=RayHits(),
                    Loaded=caves._cells.Count,Pending=caves._pending.Count,Jobs=caves.job_count()};
                Require(float.IsFinite(state.Radius)&&state.Radius>=96&&state.Radius<=384,
                    "Live cave visible radius is invalid");
                if(caves._bundle.TryGetValue("cells",out var indexed))
                foreach(var raw in indexed.AsGodotArray())
                {
                    var key=raw.AsVector3I();var low=(Vector3)key*64;
                    if(point.DistanceSquaredTo(point.Clamp(low,low+Vector3.One*64))>state.Radius*state.Radius||
                        !state.Required.Add(key))continue;
                    if(!caves._wanted.ContainsKey(key)&&!caves._surface_owned.ContainsKey(key))state.Unplanned.Add(key);
                    if(!caves._cells.TryGetValue(key,out var cell)){state.Missing.Add(key);continue;}
                    // Nil certifies a completed empty cell. A detached, hidden
                    // or retiring native mesh cannot certify live geometry.
                    if(cell.VariantType==Variant.Type.Nil)
                    {state.Resident++;state.ResidentNodes[key]=0;continue;}
                    if(cell.VariantType==Variant.Type.Object&&cell.AsGodotObject() is MeshInstance3D node&&
                        GodotObject.IsInstanceValid(node)&&node.IsInsideTree()&&!node.IsQueuedForDeletion()&&node.IsVisibleInTree())
                    {
                        state.Resident++;state.ResidentNodes[key]=node.GetInstanceId();
                        if(node.MaterialOverride!=(neutral?gray:null))state.MaterialMismatches++;
                    }
                    else state.Invalid.Add(key);
                }
                foreach(var value in caves._cells.Values)
                {
                    var mesh=value.As<MeshInstance3D>();
                    if(!GodotObject.IsInstanceValid(mesh)||!mesh!.IsInsideTree()||mesh.IsQueuedForDeletion())continue;
                    var root=mesh.GetNodeOrNull<Node3D>("CaveFrontiers");if(root is null)continue;
                    foreach(var child in root.GetChildren())
                    {
                        var guard=(MeshInstance3D)child;
                        bool active=guard.GetNode<StaticBody3D>("FrontierCollision").CollisionLayer!=0;
                        if(!active&&!guard.IsVisibleInTree())continue;
                        // Keep the production seals in place, but never label
                        // their flat black loading apertures a settled view.
                        if(guard.Mesh is null){state.Frontiers++;continue;}
                        var bounds=guard.GlobalTransform*guard.GetAabb();
                        if(point.DistanceSquaredTo(point.Clamp(bounds.Position,bounds.End))<=state.Radius*state.Radius)
                            state.Frontiers++;
                    }
                }
                return state;
            }
            async Task<ViewReadiness> WaitForVisibleNeighborhood()
            {
                ulong began=Time.GetTicksMsec(),lastWaitingLog=began;int stable=0;
                ViewReadiness? previous=null;int drawInvalidations=0;
                while(true)
                {
                    await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);MaterialMode();
                    Require(terrain.last_error.Length==0&&caves.last_error.Length==0,
                        "Live streaming error: "+terrain.last_error+" "+caves.last_error);
                    var state=Readiness();ulong elapsed=Time.GetTicksMsec()-began;
                    if(state.RayHits>=3&&!evidence.ContainsKey("initial_collision_ready_ms"))
                        evidence["initial_collision_ready_ms"]=(long)elapsed;
                    bool unchanged=previous is not null&&previous.SameView(state);
                    stable=state.Ready?(unchanged?stable+1:1):0;
                    if(elapsed>=120000)
                    {
                        evidence["failed_visible_neighborhood"]=state.Report();
                        throw new InvalidOperationException($"Recorded cave visible neighborhood did not settle within 120 seconds: "+
                            $"{state.Resident}/{state.Required.Count} visible cells, {state.Missing.Count} missing, "+
                            $"{state.Invalid.Count} invalid, {state.Frontiers} close frontiers; "+
                            $"bundle={state.BundleComplete} plan={state.PlanCurrent} traversal={state.TraversalReady} "+
                            $"rays={state.RayHits} materials={state.MaterialMismatches} unplanned={state.Unplanned.Count} "+
                            $"pending={state.Pending} jobs={state.Jobs}; "+caves.debug_text());
                    }
                    if(stable>=3)
                    {
                        // A surface cut can replace nodes or the canonical
                        // bundle between the physics sample and FramePostDraw.
                        // Require a stable rendered frame within the same
                        // original deadline, rather than accept an early image
                        // or restart the timeout when a publication races us.
                        MaterialMode();
                        await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                        var rendered=Readiness();
                        elapsed=Time.GetTicksMsec()-began;
                        Require(terrain.last_error.Length==0&&caves.last_error.Length==0,
                            "Live streaming error: "+terrain.last_error+" "+caves.last_error);
                        if(rendered.Ready&&state.SameView(rendered)&&elapsed<120000)
                        {
                            evidence["last_visible_neighborhood"]=rendered.Report();
                            if(!evidence.ContainsKey("initial_visible_neighborhood_ready_ms"))
                                evidence["initial_visible_neighborhood_ready_ms"]=(long)elapsed;
                            evidence["last_capture_draw_invalidations"]=drawInvalidations;
                            return rendered;
                        }
                        drawInvalidations++;
                        evidence["last_render_invalidated_neighborhood"]=rendered.Report();
                        evidence["last_capture_draw_invalidations"]=drawInvalidations;
                        stable=0;state=rendered;
                    }
                    if(Time.GetTicksMsec()-lastWaitingLog>=10000)
                    {
                        lastWaitingLog=Time.GetTicksMsec();
                        GD.Print($"LIVE_CAVE_WAIT elapsed_ms={elapsed} visible_cells={state.Resident}/{state.Required.Count} "+
                            $"missing={state.Missing.Count} invalid={state.Invalid.Count} close_frontiers={state.Frontiers} "+
                            $"bundle_complete={state.BundleComplete} plan_current={state.PlanCurrent} "+
                            $"traversal={state.TraversalReady} rays={state.RayHits} materials={state.MaterialMismatches} "+
                            $"unplanned={state.Unplanned.Count} pending={state.Pending} jobs={state.Jobs} "+caves.debug_text());
                    }
                    previous=state;
                }
            }
            async Task Capture()
            {
                // Three collision rays can all hit one resident cell. Wait for
                // the complete bounded visible neighborhood at every camera
                // stop, not unrelated forecast jobs or the infinite world.
                var readiness=await WaitForVisibleNeighborhood();
                evidence["terrain_startup_phases_ms"]=terrain.startup_timings.Duplicate();
                string file=Path.Combine(folder,$"cave-{seed}-{region.X}-{region.Y}-{captures.Count:00}-{(neutral?"neutral":"game")}.png");
                using var frame=GetViewport().GetTexture().GetImage();
                Require(frame.SavePng(file)==Error.Ok,"Could not save the actual game viewport");
                int visibleFrontiers=0,closedFrontiers=0;
                foreach(var value in caves._cells.Values)
                {
                    var mesh=value.As<MeshInstance3D>();
                    if(!GodotObject.IsInstanceValid(mesh))continue;
                    var root=mesh!.GetNodeOrNull<Node3D>("CaveFrontiers");
                    if(root is null)continue;
                    foreach(var child in root.GetChildren())
                    {
                        var guard=(MeshInstance3D)child;
                        bool active=guard.GetNode<StaticBody3D>("FrontierCollision").CollisionLayer!=0;
                        if(active)closedFrontiers++;
                        if(guard.Visible)visibleFrontiers++;
                        Require(!active||guard.Visible&&guard.Mesh is not null,"Live underground frontier collision exposes an unloaded visual aperture");
                        Require(!guard.Visible||guard.Mesh is not null&&guard.CastShadow==GeometryInstance3D.ShadowCastingSetting.Off,
                            "Live frontier has an invalid visual closure");
                    }
                }
                captures.Add(new D{["file"]=file,["position"]=camera.GlobalPosition,["view_direction"]=-camera.GlobalBasis.Z,
                    ["neutral_material"]=neutral,["diagnostic_light"]=neutral,
                    ["neutral_shading"]="two view-space directions, actual mesh normals, no texture or fog, backface culling",
                    ["cave_collision_ray_hits"]=RayHits(),
                    ["physics_rays"]=RayEvidence(),
                    ["terrain_height"]=canonical.ground_height(camera.GlobalPosition),
                    ["rock_cover_m"]=canonical.ground_height(camera.GlobalPosition)-camera.GlobalPosition.Y,
                    ["cave_only_scalar"]=CaveOnly(camera.GlobalPosition),
                    ["loaded_cells"]=caves._cells.Count,["pending_cells"]=caves._pending.Count,["jobs"]=caves.job_count(),
                    ["visible_neighborhood_readiness"]=readiness.Report(),
                    ["draw_invalidations"]=evidence["last_capture_draw_invalidations"],
                    ["visible_frontier_occluders"]=visibleFrontiers,["closed_collision_frontiers"]=closedFrontiers,
                    ["viewport_size"]=frame.GetSize()});
                GD.Print($"LIVE_CAVE_CAPTURE {file} eye={camera.GlobalPosition}");
            }
            await Capture();
            if(captureOnly)
            {
                neutral=!neutral;await Capture();
                evidence["control_mode"]="fixed validated eye, actual game and neutral viewport";
                MigrationEvidence.Write("live-inspection-"+seed,checks,true,evidence);
                world.QueueFree();world=null;
                await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);GetTree().Quit();return;
            }
            evidence["control_mode"]=automatic?"automatic canonical-air flight with live collision rays":"manual free camera";
            if(automatic)
            {
                var legs=new A();evidence["flight_legs"]=legs;
                evidence["camera_clearance_radius_m"]=.4;
                // This is a renderer/streaming inspection, not a character
                // traversal or FPS benchmark. The camera moves through actual
                // canonical air in small physics steps, with live mesh rays.
                bool Clear(Vector3 from,Vector3 to)
                {
                    var field=(CaveField)work.field;
                    var offsets=new[]{Vector3.Zero,Vector3.Right*.4f,Vector3.Left*.4f,
                        Vector3.Up*.4f,Vector3.Down*.4f,Vector3.Forward*.4f,Vector3.Back*.4f};
                    int count=Math.Max(1,(int)Math.Ceiling(from.DistanceTo(to)));
                    foreach(var offset in offsets)
                    {
                        for(int j=0;j<=count;j++)
                            if(field.sample(from.Lerp(to,(float)j/count)+offset)>=-.12)return false;
                        using var query=PhysicsRayQueryParameters3D.Create(from+offset,to+offset);
                        if(camera.GetWorld3D().DirectSpaceState.IntersectRay(query).Count>0)return false;
                    }
                    return true;
                }
                var heading=look;var start=eye;int steps=0;double travelled=0;
                ulong flightBegan=Time.GetTicksMsec();
                neutral=!neutral;await Capture();
                for(int leg=0;leg<6;leg++)
                {
                    var from=camera.GlobalPosition;var selected=Vector3.Zero;float length=0,best=float.NegativeInfinity;
                    for(int turn=0;turn<8;turn++)foreach(float climb in new[]{0f,.35f,-.35f})
                    {
                        var direction=(heading.Rotated(Vector3.Up,turn*MathF.Tau/8)+Vector3.Up*climb).Normalized();
                        float reach=0;
                        for(float distance=2;distance<=12;distance+=2)
                        {if(!Clear(from,from+direction*distance))break;reach=distance;}
                        float score=reach*(1+.3f*direction.Dot(heading))+.05f*(from+direction*reach).DistanceTo(start);
                        if(reach>=2&&score>best){best=score;selected=direction;length=Math.Min(8,reach-.5f);}
                    }
                    Require(selected.LengthSquared()>.5,"Recorded cave has no clear next flight leg; case retained without relocation");
                    int count=Math.Max(1,(int)Math.Ceiling(length/(10f/60)));
                    var previous=from;
                    for(int i=1;i<=count;i++)
                    {
                        await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                        Require(Time.GetTicksMsec()-flightBegan<240000,"Automatic live inspection timed out");
                        var next=from+selected*(length*i/count);
                        Require(Clear(previous,next),"Live collision or canonical rock entered the recorded flight sweep");
                        camera.GlobalPosition=next;camera.LookAt(next+selected);previous=next;steps++;
                        MaterialMode();
                        Require(terrain.last_error.Length==0&&caves.last_error.Length==0,"Automatic flight streaming error");
                    }
                    travelled+=length;heading=selected;
                    legs.Add(new D{["from"]=from,["to"]=camera.GlobalPosition,["length_m"]=length,
                        ["physics_steps"]=count,["collision_ray_hits_at_end"]=RayHits()});
                    neutral=false;await Capture();neutral=true;await Capture();
                }
                evidence["automatic_physics_steps"]=steps;evidence["travelled_metres"]=travelled;
                evidence["automatic_wall_ms"]=(long)(Time.GetTicksMsec()-flightBegan);
                evidence["final_position"]=camera.GlobalPosition;
                MigrationEvidence.Write("live-inspection-"+seed,checks,true,evidence);
                world.QueueFree();world=null;
                await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);GetTree().Quit();return;
            }
            GD.Print("LIVE_CAVE_READY: normal free camera; N toggles neutral cave geometry, Home captures, End finishes.");
            bool lastCapture=false,lastNeutral=false;int frames=0;
            while(!Input.IsPhysicalKeyPressed(Key.End))
            {
                await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);frames++;
                Require(terrain.last_error.Length==0&&caves.last_error.Length==0,"Manual cave flight failed: "+terrain.last_error+" "+caves.last_error);
                bool toggle=Input.IsPhysicalKeyPressed(Key.N);
                if(toggle&&!lastNeutral)neutral=!neutral;
                lastNeutral=toggle;MaterialMode();
                bool save=Input.IsPhysicalKeyPressed(Key.Home);
                if(save&&!lastCapture)await Capture();
                lastCapture=save;
            }
            evidence["manual_frames"]=frames;evidence["final_position"]=camera.GlobalPosition;
            await Capture();
            MigrationEvidence.Write("live-inspection-"+seed,checks,true,evidence);
            world.QueueFree();world=null;
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            GetTree().Quit();
        }
        catch(Exception error)
        {
            GD.PushError(error.ToString());
            try{MigrationEvidence.Write("live-inspection-"+seed,checks,false,evidence,error.ToString());}
            catch(Exception reportError){GD.PushError(reportError.ToString());}
            world?.QueueFree();GetTree().Quit(1);
        }
    }
}
