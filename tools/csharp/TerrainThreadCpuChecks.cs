using PredatorIsle.Terrain;
using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

namespace PredatorIsle.Checks;

internal static class TerrainThreadCpuChecks
{
    internal readonly record struct Measurements(string Source,bool Available,double BusyCpuMilliseconds,
        double BusyElapsedMilliseconds,double SleepingCpuMilliseconds,double SleepingElapsedMilliseconds,
        double WorkerCpuMilliseconds);

    internal static Measurements Run(Action<bool,string> require)
    {
        long previous=TerrainThreadCpuClock.ReadTicks();
        bool supported=OperatingSystem.IsWindows()||(OperatingSystem.IsLinux()&&IntPtr.Size==8);
        require(!supported||previous>=0,"The supported host did not provide a thread CPU clock.");
        if(previous<0)return new(TerrainThreadCpuClock.Source,false,0,0,0,0,0);
        for(int i=0;i<100;i++)
        {
            long current=TerrainThreadCpuClock.ReadTicks();
            require(current>=previous,"The calling-thread CPU clock moved backwards.");previous=current;
        }
        var busyWall=Stopwatch.StartNew();
        long busyStart=TerrainThreadCpuClock.ReadTicks();
        while(busyWall.ElapsedMilliseconds<80)Thread.SpinWait(256);
        double busyCpu=(TerrainThreadCpuClock.ReadTicks()-busyStart)/(double)TimeSpan.TicksPerMillisecond;
        double busyElapsed=busyWall.Elapsed.TotalMilliseconds;
        require(busyCpu>5&&busyCpu<busyElapsed+20,
            "The CPU clock did not measure execution on the calling thread.");

        using var started=new ManualResetEventSlim();
        using var finished=new ManualResetEventSlim();
        var worker=Task.Run(()=>
        {
            long began=TerrainThreadCpuClock.ReadTicks();started.Set();
            // The main thread sleeps during this work. A process-wide CPU
            // clock would incorrectly charge the worker's CPU to that sleep.
            var bound=Stopwatch.StartNew();
            while(TerrainThreadCpuClock.ReadTicks()-began<TimeSpan.FromMilliseconds(60).Ticks&&
                bound.ElapsedMilliseconds<3000)Thread.SpinWait(256);
            double consumed=(TerrainThreadCpuClock.ReadTicks()-began)/(double)TimeSpan.TicksPerMillisecond;
            finished.Set();return consumed;
        });
        require(started.Wait(5000),"The CPU-clock worker fixture did not start.");
        long sleepStart=TerrainThreadCpuClock.ReadTicks();var sleepWall=Stopwatch.StartNew();
        Thread.Sleep(100);
        double sleepingCpu=(TerrainThreadCpuClock.ReadTicks()-sleepStart)/(double)TimeSpan.TicksPerMillisecond;
        double sleepingElapsed=sleepWall.Elapsed.TotalMilliseconds;
        require(finished.Wait(5000),"The CPU-clock worker fixture did not finish.");
        double workerCpu=worker.GetAwaiter().GetResult();
        require(workerCpu>=50,"The independent worker did not consume the requested CPU time.");
        require(sleepingCpu<20&&sleepingCpu<workerCpu*.4,
            "A sleeping thread was charged CPU consumed by the independent worker.");
        return new(TerrainThreadCpuClock.Source,true,busyCpu,busyElapsed,sleepingCpu,sleepingElapsed,workerCpu);
    }
}
