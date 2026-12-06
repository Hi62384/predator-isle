#if TOOLS
using Godot;
using System;
using System.IO;
using System.Linq;
using PredatorIsle.Checks;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.EditorChecks;

/// <summary>
/// Opt-in isolated-project plugin exercising the editor's real Play Main Scene
/// and Stop actions. It is not included in the normal game's compile globs.
/// </summary>
[Tool]
public partial class CaveEditorRestartProbe:EditorPlugin
{
    private enum Phase { WaitingForImport,Starting,Playing,Stopping,Finished }
    private Phase phase;
    private int cycle;
    private ulong deadline,nextAction;
    private bool enabled;
    private string folder="";
    private readonly A results=new();

    public override void _EnterTree()
    {
        enabled=OS.GetCmdlineUserArgs().Contains("cave-editor-restart-probe");
        if(!enabled)return;
        folder=ProjectSettings.GlobalizePath("res://data/editor-restart");Directory.CreateDirectory(folder);
        phase=Phase.WaitingForImport;deadline=Time.GetTicksMsec()+180000;SetProcess(true);
        GD.Print("CAVE_EDITOR_RESTART_PROBE waiting for editor import");
    }

    public override void _Process(double delta)
    {
        if(!enabled||phase==Phase.Finished)return;
        try
        {
            ulong now=Time.GetTicksMsec();
            if(now>deadline)throw new TimeoutException($"Editor restart cycle {cycle} timed out in {phase}");
            var editor=EditorInterface.Singleton;
            if(phase==Phase.WaitingForImport)
            {
                if(editor.GetResourceFilesystem().IsScanning())return;
                nextAction=now+1500;phase=Phase.Starting;
            }
            if(phase==Phase.Starting&&now>=nextAction)
            {
                string report=Path.Combine(folder,$"child-{cycle}.json"),log=Path.Combine(folder,$"child-{cycle}.log");
                if(File.Exists(report))File.Delete(report);
                if(File.Exists(log))File.Delete(log);
                // Godot 4.6.1's editor argument splitter retains quote
                // characters. Use its documented %20 path encoding instead
                // of shell quoting a value passed directly to create_instance.
                string logArgument=log.Replace(" ","%20",StringComparison.Ordinal);
                ProjectSettings.SetSetting("editor/run/main_run_args",
                    $"--rendering-method gl_compatibility --rendering-driver opengl3 --audio-driver Dummy --windowed --resolution 320x180 --max-fps 60 --log-file {logArgument} -- cave-editor-cycle={cycle} cave-generation=cpu");
                // Play/Stop pump editor frames while native build/progress
                // dialogs run. Change state before entering that reentrant API.
                phase=Phase.Playing;deadline=now+240000;editor.PlayMainScene();
                GD.Print($"CAVE_EDITOR_PLAY cycle={cycle} main_scene={ProjectSettings.GetSetting("application/run/main_scene")}");
            }
            else if(phase==Phase.Playing)
            {
                string report=Path.Combine(folder,$"child-{cycle}.json");
                if(!File.Exists(report))return;
                var row=Json.ParseString(File.ReadAllText(report)).AsGodotDictionary();
                if(!row["ready"].AsBool())throw new InvalidOperationException(row["error"].AsString());
                if(!editor.IsPlayingScene())throw new InvalidOperationException("Game exited before the requested editor Stop action");
                results.Add(row);phase=Phase.Stopping;deadline=now+60000;nextAction=now+2000;editor.StopPlayingScene();
                GD.Print($"CAVE_EDITOR_STOP cycle={cycle} phase={row["phase"]}");
            }
            else if(phase==Phase.Stopping&&!editor.IsPlayingScene()&&now>=nextAction)
            {
                string log=Path.Combine(folder,$"child-{cycle}.log");
                string output=File.Exists(log)?File.ReadAllText(log):"";
                if(output.Length==0)throw new InvalidOperationException("Editor child log was not written");
                if(output.Contains("SIGSEGV",StringComparison.Ordinal)||output.Contains("SIGABRT",StringComparison.Ordinal)||
                    output.Contains("CrashHandler",StringComparison.Ordinal)||output.Contains("ERROR:",StringComparison.Ordinal))
                    throw new InvalidOperationException("Editor child emitted an engine error; inspect "+log);
                var row=results[cycle].AsGodotDictionary();
                row["editor_stop_observed"]=true;row["shutdown_barrier_completed"]=output.Contains("RUNTIME_SHUTDOWN_BARRIER_COMPLETE",StringComparison.Ordinal);
                cycle++;
                if(cycle<3){phase=Phase.Starting;nextAction=now+1500;deadline=now+240000;}
                else Finish(true,"");
            }
        }
        catch(Exception error){Finish(false,error.ToString());}
    }

    private void Finish(bool passed,string error)
    {
        phase=Phase.Finished;
        var evidence=new D{["editor_api"]="EditorInterface.PlayMainScene / StopPlayingScene",["cycles"]=results,
            ["completed_cycles"]=cycle,["isolated_project"]=true,["physical_gpu"]=false,
            ["scope"]="Actual graphical Godot editor launches the normal startup/main scenes and stops during startup, active cave work, and a published entrance. Software OpenGL; no physical GPU or manual keyboard-input claim."};
        MigrationEvidence.Write("cave-editor-restarts",cycle,passed,evidence,error);
        GD.Print($"CAVE_EDITOR_RESTART_PROBE {(passed?"PASS":"FAIL")} cycles={cycle} {error}");
        GetTree().Quit(passed?0:1);
    }
}
#endif
