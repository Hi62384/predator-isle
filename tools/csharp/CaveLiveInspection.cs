using Godot;
using System;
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
        Node? world=null;bool neutral=false;
        var captures=new A();evidence["captures"]=captures;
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
            }
            Require(DisplayServer.GetName()!="headless","Live visual inspection requires a graphical Godot environment");
            Require(eye.IsFinite()&&look.IsFinite()&&look.LengthSquared()>.5f,"A finite recorded eye and view direction are required");
            Directory.CreateDirectory(folder);
            evidence["seed"]=seed;evidence["region"]=region;evidence["recorded_eye"]=eye;
            evidence["adapter"]=RenderingServer.GetVideoAdapterName();
            evidence["scope"]="Actual main-scene manual flight and viewport captures at a recorded ordinary cave. Does not establish all-world morphology or hardware frame pacing.";
            GD.Print($"LIVE_CAVE_INSPECTION creating scene seed={seed} region={region} eye={eye}");
            world=GD.Load<PackedScene>("res://scenes/main.tscn").Instantiate();
            var terrain=world.GetNode<ChunkTerrain>("Terrain");terrain.world_seed=seed;
            AddChild(world);
            var caves=terrain.GetNode<CaveStreamer>("CaveStreaming");
            var camera=world.GetNode<FreeCamera>("FreeCamera");
            using(var work=caves.worker()??throw new InvalidOperationException("Live cave worker is unavailable"))
            {
                var map=work.BuildLocalMap(region);
                Require(work.use_bundle(map),"Recorded ordinary cave failed to compile");
                double scalar=((CaveField)work.field).sample(eye);evidence["canonical_eye_scalar"]=scalar;
                Require(scalar<-.25,"Recorded eye is no longer in natural air; the case must be recorded as rejected, not silently relocated");
            }
            camera.GlobalPosition=eye;camera.LookAt(eye+look);
            camera._set_debug_overlay_visible(false);
            var diagnosticLight=new OmniLight3D{OmniRange=100,LightEnergy=1.6f,Visible=neutral,ShadowEnabled=false};
            camera.AddChild(diagnosticLight);
            using var gray=new StandardMaterial3D{AlbedoColor=new Color(.58f,.58f,.58f),Roughness=1,
                CullMode=BaseMaterial3D.CullModeEnum.Back};
            void MaterialMode()
            {
                foreach(var value in caves._cells.Values)
                {
                    var mesh=value.As<MeshInstance3D>();
                    if(GodotObject.IsInstanceValid(mesh))mesh.MaterialOverride=neutral?gray:null;
                }
                diagnosticLight.Visible=neutral;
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
            ulong began=Time.GetTicksMsec();int ready=0;
            while(ready<3)
            {
                await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);MaterialMode();
                Require(terrain.last_error.Length==0&&caves.last_error.Length==0,"Live streaming error: "+terrain.last_error+" "+caves.last_error);
                Require(Time.GetTicksMsec()-began<120000,"Recorded cave did not publish collision: "+caves.debug_text());
                ready=RayHits()>=3?ready+1:0;
            }
            evidence["initial_collision_ready_ms"]=(long)(Time.GetTicksMsec()-began);
            async Task Capture()
            {
                MaterialMode();await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                string file=Path.Combine(folder,$"cave-{seed}-{region.X}-{region.Y}-{captures.Count:00}-{(neutral?"neutral":"game")}.png");
                using var frame=GetViewport().GetTexture().GetImage();
                Require(frame.SavePng(file)==Error.Ok,"Could not save the actual game viewport");
                captures.Add(new D{["file"]=file,["position"]=camera.GlobalPosition,["view_direction"]=-camera.GlobalBasis.Z,
                    ["neutral_material"]=neutral,["diagnostic_light"]=neutral,["cave_collision_ray_hits"]=RayHits(),
                    ["loaded_cells"]=caves._cells.Count,["pending_cells"]=caves._pending.Count,["jobs"]=caves.job_count(),
                    ["viewport_size"]=frame.GetSize()});
                GD.Print($"LIVE_CAVE_CAPTURE {file} eye={camera.GlobalPosition}");
            }
            await Capture();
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
