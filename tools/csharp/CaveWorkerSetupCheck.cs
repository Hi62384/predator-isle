using Godot;
using System;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using PredatorIsle.Caves;
using PredatorIsle.Terrain;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

public partial class CaveWorkerSetupCheck:Node
{
    public override async void _Ready()
    {
        int checks=0;
        void Require(bool condition,string message){checks++;if(!condition)throw new InvalidOperationException(message);}
        var report=new D();
        bool checksOnly=OS.GetCmdlineUserArgs().Contains("setup-checks");
        try
        {
            if(checksOnly)
            {
                report=await CaveWorkerPreparationChecks.Run(this,Require);
                MigrationEvidence.Write("cave-worker-preparation",checks,true,report);GetTree().Quit();return;
            }
            using var inputs=new TerrainResourceScope();
            var terrain=inputs.Retain(GD.Load<Resource>("res://config/world/terrain_settings.tres").DuplicateDeep(Resource.DeepDuplicateMode.All));
            var caves=inputs.Retain(GD.Load<Resource>("res://config/caves/cave_settings.tres").DuplicateDeep(Resource.DeepDuplicateMode.All));
            bool asynchronous=OS.GetCmdlineUserArgs().Contains("setup-async");
            bool prepared=OS.GetCmdlineUserArgs().Contains("setup-prepared");
            var records=new A();
            for(int iteration=0;iteration<6;iteration++)
            {
                D Measure()
                {
                    var stages=new A();long started=Stopwatch.GetTimestamp(),stageStart=started;
                    long initialCpu=TerrainThreadCpuClock.ReadTicks(),stageCpu=initialCpu;
                    long initialAllocation=GC.GetAllocatedBytesForCurrentThread(),stageAllocation=initialAllocation;
                    void Phase(string name)
                    {
                        long now=Stopwatch.GetTimestamp(),cpu=TerrainThreadCpuClock.ReadTicks(),allocated=GC.GetAllocatedBytesForCurrentThread();
                        stages.Add(new D{["stage"]=name,["elapsed_ms"]=Stopwatch.GetElapsedTime(stageStart,now).TotalMilliseconds,
                            ["cpu_ms"]=stageCpu>=0&&cpu>=stageCpu?(cpu-stageCpu)/(double)TimeSpan.TicksPerMillisecond:-1,
                            ["managed_allocated_bytes"]=allocated-stageAllocation});
                        stageStart=Stopwatch.GetTimestamp();stageCpu=TerrainThreadCpuClock.ReadTicks();stageAllocation=GC.GetAllocatedBytesForCurrentThread();
                    }
                    using var work=new CaveWorkload{ShareImmutableTerrainSettings=true};Phase("workload_constructor");
                    work.ConfigurationPhase=Phase;
                    Require(work.configure(terrain,caves,73921,0),"Worker setup rejected valid production settings");
                    long complete=Stopwatch.GetTimestamp(),cpuComplete=TerrainThreadCpuClock.ReadTicks();
                    return new D{["iteration"]=iteration,["asynchronous"]=asynchronous,["elapsed_ms"]=Stopwatch.GetElapsedTime(started,complete).TotalMilliseconds,
                        ["cpu_ms"]=initialCpu>=0&&cpuComplete>=initialCpu?(cpuComplete-initialCpu)/(double)TimeSpan.TicksPerMillisecond:-1,
                        ["managed_allocated_bytes"]=GC.GetAllocatedBytesForCurrentThread()-initialAllocation,["stages"]=stages};
                }
                D record;
                if(prepared)
                {
                    using var preparation=new CaveWorkerPreparation();
                    var request=new CaveWorkerPreparation.Request(terrain,caves,73921,0,CaptureDiagnostics:true);
                    long cpu=TerrainThreadCpuClock.ReadTicks(),allocated=GC.GetAllocatedBytesForCurrentThread(),dispatched=Stopwatch.GetTimestamp();
                    Require(preparation.TryStart(request),"Worker preparation was not admitted");
                    double admissionMs=Stopwatch.GetElapsedTime(dispatched).TotalMilliseconds;
                    long admissionCpu=TerrainThreadCpuClock.ReadTicks();long admissionAllocated=GC.GetAllocatedBytesForCurrentThread()-allocated;int frames=0;
                    while(preparation.RunningCount>0){await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);frames++;}
                    Require(preparation.TryTake(out var work,out string failure)&&work is not null,"Worker preparation failed: "+failure);
                    work!.Dispose();record=preparation.LastProfile.Duplicate();
                    record["iteration"]=iteration;record["bounded_preparation"]=true;record["main_admission_ms"]=admissionMs;
                    record["main_admission_cpu_ms"]=cpu>=0&&admissionCpu>=cpu?(admissionCpu-cpu)/(double)TimeSpan.TicksPerMillisecond:-1;
                    record["main_admission_managed_bytes"]=admissionAllocated;record["process_frames_during_setup"]=frames;
                }
                else if(asynchronous)
                {
                    long dispatched=Stopwatch.GetTimestamp();var task=Task.Run(Measure);
                    double admissionMs=Stopwatch.GetElapsedTime(dispatched).TotalMilliseconds;int frames=0;
                    while(!task.IsCompleted){await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);frames++;}
                    record=await task;record["main_admission_ms"]=admissionMs;record["process_frames_during_setup"]=frames;
                }
                else record=Measure();
                records.Add(record);GD.Print("CAVE_WORKER_SETUP "+Json.Stringify(record));
                await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            }
            report["workers"]=records;report["scope"]="Direct worker construction/configuration after loading and isolating input settings; six sequential workers; first and repeated timings, actual same-thread CPU and managed allocation. No generation or geometry changes.";
            report["thread_cpu_clock"]=TerrainThreadCpuClock.Source;
            MigrationEvidence.Write("cave-worker-setup",checks,true,report);GetTree().Quit();
        }
        catch(Exception error){GD.PushError(error.ToString());MigrationEvidence.Write(checksOnly?"cave-worker-preparation":"cave-worker-setup",checks,false,report,error.ToString());GetTree().Quit(1);}
    }
}
