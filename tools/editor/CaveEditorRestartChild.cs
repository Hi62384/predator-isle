using Godot;
using System;
using System.IO;
using System.Linq;
using PredatorIsle.Caves;
using PredatorIsle.Checks;
using PredatorIsle.Terrain;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.EditorChecks;

/// <summary>Test-only autoload in the isolated editor restart project.</summary>
public partial class CaveEditorRestartChild:Node
{
    private int cycle=-1,frames;
    private bool reported,moved;
    private ulong began;
    public override void _Ready()
    {
        string? argument=OS.GetCmdlineUserArgs().FirstOrDefault(value=>value.StartsWith("cave-editor-cycle=",StringComparison.Ordinal));
        if(argument is null){SetProcess(false);return;}
        cycle=int.Parse(argument["cave-editor-cycle=".Length..]);began=Time.GetTicksMsec();
    }
    public override void _Process(double delta)
    {
        if(cycle<0||reported)return;
        frames++;
        try
        {
            var scene=GetTree().CurrentScene;
            if(scene is null)return;
            if(cycle==0&&scene is WorldStartup&&frames>=2)
            {Report(true,"startup",new D());return;}
            var terrain=scene.GetNodeOrNull<ChunkTerrain>("Terrain");
            if(terrain is null)return;
            var caves=terrain.GetNode<CaveStreamer>("CaveStreaming");
            if(terrain.last_error.Length>0||caves.last_error.Length>0)throw new InvalidOperationException(terrain.last_error+" "+caves.last_error);
            if(!moved)
            {
                var camera=scene.GetNode<Camera3D>("FreeCamera");
                // Fixed production fixture used by the independent full
                // geometry/streaming checks; no alternate miniature world.
                camera.GlobalPosition=new Vector3(2660.906f,96.85639f,575.7095f);
                camera.LookAt(new Vector3(2660.906f,84.85639f,573.7095f));
                moved=true;return;
            }
            var state=new D{["cave_jobs"]=caves.job_count(),["resident_cave_cells"]=caves._cells.Count,
                ["surface_tiles"]=terrain._active_chunks.Count,["entrance_committed"]=caves._surface_transaction?.committed==true,
                ["position"]=scene.GetNode<Camera3D>("FreeCamera").GlobalPosition};
            if(cycle==1&&caves.job_count()>0)Report(true,"active-cave-workers",state);
            else if(cycle==2&&caves._surface_transaction?.committed==true&&caves._cells.Count>0)Report(true,"published-entrance",state);
            else if(Time.GetTicksMsec()-began>220000)throw new TimeoutException("Editor child never reached its required live cave phase");
        }
        catch(Exception error){Report(false,"error",new D(),error.ToString());}
    }
    private void Report(bool ready,string phase,D state,string error="")
    {
        reported=true;state["ready"]=ready;state["phase"]=phase;state["cycle"]=cycle;state["error"]=error;
        state["frames"]=frames;state["elapsed_ms"]=Time.GetTicksMsec()-began;state["process_id"]=OS.GetProcessId();
        state["assembly_identity"]=MigrationEvidence.AssemblyIdentity();
        string path=ProjectSettings.GlobalizePath($"res://data/editor-restart/child-{cycle}.json");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);File.WriteAllText(path,Json.Stringify(state,"  "));
        GD.Print($"CAVE_EDITOR_CHILD phase={phase} cycle={cycle} ready={ready}");
    }
}
