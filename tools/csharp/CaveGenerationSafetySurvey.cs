using Godot;
using System;
using System.Linq;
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
        var elapsed=System.Diagnostics.Stopwatch.StartNew();
        using var process=System.Diagnostics.Process.GetCurrentProcess();
        var processCpu=process.TotalProcessorTime;double threadCpu=CaveCheckCpuClock.Milliseconds();
        int checks=0,failed=0,routeChecks=0;bool completed=false,routeChecksCompleted=false;
        var arguments=OS.GetCmdlineUserArgs();
        bool extended=Array.IndexOf(arguments,"extended")>=0;
        bool focused=Array.IndexOf(arguments,"known-facets")>=0;
        int shardIndex=0,shardCount=1;
        var errors=new A();
        void Check(bool success,string message)
        {
            checks++;if(success)return;failed++;
            if(errors.Count<256)errors.Add(message);
            if(failed<=16)GD.Print("CAVE_SAFETY_FAILURE "+message);
        }
        try
        {
            string? option=Array.Find(arguments,a=>a.StartsWith("cohort-shard=",StringComparison.Ordinal));
            if(option is not null)
            {
                var pair=option[13..].Split('/');
                if(pair.Length!=2||!int.TryParse(pair[0],out int index)||!int.TryParse(pair[1],out int count)||
                    index<0||count<1||count>16||index>=count||focused)throw new ArgumentException("Use cohort-shard=K/N with 0 <= K < N <=16, without known-facets");
                shardIndex=index;shardCount=count;
            }
            if(!focused&&shardIndex==0)
            {
                int before=checks;CaveRouteChecks.Run(Check);routeChecks=checks-before;routeChecksCompleted=true;
            }
            CaveGenerationQualityChecks.Run(Check,extended,focused,shardIndex,shardCount);completed=true;
        }
        catch(Exception error)
        {failed++;errors.Add(error.ToString());GD.PrintErr(error.ToString());}
        int synthetic=extended?128:32;
        double finalThreadCpu=CaveCheckCpuClock.Milliseconds();
        var evidence=new D{["completed_cohort"]=completed&&!focused&&shardCount==1,["completed_focused_cases"]=completed&&focused,
            ["completed_shard"]=completed&&!focused&&shardCount>1,["shard_index"]=shardIndex,["shard_count"]=shardCount,
            ["requested_synthetic_cases"]=focused?1:Enumerable.Range(0,synthetic).Count(i=>i%shardCount==shardIndex),
            ["requested_actual_world_cases"]=focused?1:Enumerable.Range(synthetic,8).Count(i=>i%shardCount==shardIndex),["failure_count"]=failed,["failures"]=errors,
            ["failure_examples_truncated"]=failed>errors.Count,["route_checks_completed"]=routeChecksCompleted,
            ["route_checks"]=routeChecks,["quality"]=CaveGenerationQualityChecks.Measurements};
        evidence["elapsed_ms"]=elapsed.Elapsed.TotalMilliseconds;evidence["process_cpu_ms"]=(process.TotalProcessorTime-processCpu).TotalMilliseconds;
        evidence["main_thread_cpu_available"]=threadCpu>=0&&finalThreadCpu>=threadCpu;
        evidence["main_thread_cpu_ms"]=threadCpu>=0&&finalThreadCpu>=threadCpu?finalThreadCpu-threadCpu:0;
        string mode=focused?"cave-generation-safety-known-facets":shardCount>1?$"cave-generation-safety-shard-{shardIndex}-of-{shardCount}":"cave-generation-safety";
        MigrationEvidence.Write(mode,checks,completed&&failed==0,evidence);
        GD.Print($"CAVE_GENERATION_SAFETY focused={focused} completed={completed} shard={shardIndex}/{shardCount} checks={checks} failures={failed}");
        GetTree().Quit(completed&&failed==0?0:1);
    }
}
