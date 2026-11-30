using Godot;
using System;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

/// <summary>Complete fixed-cohort safety diagnostic. Failed assertions remain
/// failures while subsequent cases run; an unexpected exception records an
/// incomplete cohort instead of claiming that unvisited cases passed.</summary>
public partial class CaveGenerationSafetySurvey:Node
{
    public override void _Ready()
    {
        int checks=0,failed=0;bool completed=false;
        var arguments=OS.GetCmdlineUserArgs();
        bool extended=Array.IndexOf(arguments,"extended")>=0;
        bool focused=Array.IndexOf(arguments,"known-facets")>=0;
        var errors=new A();
        void Check(bool success,string message)
        {
            checks++;if(success)return;failed++;
            if(errors.Count<256)errors.Add(message);
            if(failed<=16)GD.Print("CAVE_SAFETY_FAILURE "+message);
        }
        try{CaveGenerationQualityChecks.Run(Check,extended,focused);completed=true;}
        catch(Exception error)
        {failed++;errors.Add(error.ToString());GD.PrintErr(error.ToString());}
        var evidence=new D{["completed_cohort"]=completed&&!focused,["completed_focused_cases"]=completed&&focused,
            ["requested_synthetic_cases"]=focused?1:extended?128:32,
            ["requested_actual_world_cases"]=focused?1:8,["failure_count"]=failed,["failures"]=errors,
            ["failure_examples_truncated"]=failed>errors.Count,["quality"]=CaveGenerationQualityChecks.Measurements};
        MigrationEvidence.Write(focused?"cave-generation-safety-known-facets":"cave-generation-safety",checks,completed&&failed==0,evidence);
        GD.Print($"CAVE_GENERATION_SAFETY focused={focused} completed={completed} checks={checks} failures={failed}");
        GetTree().Quit(completed&&failed==0?0:1);
    }
}
