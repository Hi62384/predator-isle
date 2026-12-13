using Godot;
using System;
using System.Collections.Generic;
using System.Threading;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

/// <summary>Fixture-only mitigation for Godot issue 126038. It is a FIFO
/// completion fence only when the configured pool has one low-priority slot.</summary>
internal static class WorkerExitFenceChecks
{
    internal static bool UsesTwoWorkers=>ProjectSettings.GetSetting("threading/worker_pool/max_threads",-1).AsInt32()==2;

    private static float RequireSingleLowPrioritySlot()
    {
        int threads=ProjectSettings.GetSetting("threading/worker_pool/max_threads",-1).AsInt32();
        float ratio=ProjectSettings.GetSetting("threading/worker_pool/low_priority_thread_ratio",.3f).AsSingle();
        if(threads!=2||!float.IsFinite(ratio)||ratio<0||ratio>1||
            Math.Clamp((int)(threads*ratio),1,threads-1)!=1)
            throw new InvalidOperationException("The exit fixture fence requires exactly two workers and one low-priority slot.");
        return ratio;
    }

    internal static void Drain()
    {
        RequireSingleLowPrioritySlot();
        if(OS.GetThreadCallerId()!=OS.GetMainThreadId())
            throw new InvalidOperationException("The exit fixture fence must run on the main thread.");
        // https://github.com/godotengine/godot/issues/126038
        // Godot 4.6.1 can leave workers asleep in PRE_EXIT_LANGUAGES after a
        // low-priority backlog empties. With one LP slot, a later LP task
        // cannot complete until every earlier LP task has returned. A high
        // priority task would overtake that queue and is not a valid fence.
        // Callable itself has no Dispose; this Variant owns its native ref.
        using var callback=Variant.From(Callable.From(static()=>{}));
        long task=WorkerThreadPool.AddTask(callback.AsCallable(),false,"Ocean fixture low-priority exit fence");
        Error result=WorkerThreadPool.WaitForTaskCompletion(task);
        if(result!=Error.Ok)throw new InvalidOperationException("Could not reclaim the owned exit-fence task: "+result);
    }

    internal static D Run(Action<bool,string> require)
    {
        float ratio=RequireSingleLowPrioritySlot();
        const int count=32;
        using var firstStarted=new ManualResetEventSlim();
        using var releaseFirst=new ManualResetEventSlim();
        var callbacks=new List<Variant>();
        var tasks=new List<long>();
        int completed=0;
        void Add(Action action)
        {
            var callback=Variant.From(Callable.From(action));callbacks.Add(callback);
            tasks.Add(WorkerThreadPool.AddTask(callback.AsCallable(),false,"Exit fence backlog regression"));
        }
        try
        {
            Add(()=>{firstStarted.Set();releaseFirst.Wait();Interlocked.Increment(ref completed);});
            require(firstStarted.Wait(TimeSpan.FromSeconds(5)),"The first native low-priority task did not start.");
            for(int i=1;i<count;i++)Add(()=>{Interlocked.Increment(ref completed);});
            require(Volatile.Read(ref completed)==0&&!WorkerThreadPool.IsTaskCompleted(tasks[^1]),
                "The regression did not establish a native low-priority backlog.");
            releaseFirst.Set();
            Drain();
            require(Volatile.Read(ref completed)==count,
                "The low-priority fence returned before earlier callbacks completed.");
            foreach(long task in tasks)require(WorkerThreadPool.IsTaskCompleted(task),
                "The low-priority fence left an earlier native task unfinished.");
            return new D{["queued_callbacks"]=count,["completed_callbacks"]=completed,
                ["worker_threads"]=2,["low_priority_slots"]=1,["low_priority_ratio"]=ratio,
                ["scope"]="Native low-priority FIFO completion under the exact two-worker ocean fixture; process exit is checked by the unchanged owned runner."};
        }
        finally
        {
            releaseFirst.Set();
            foreach(long task in tasks)WorkerThreadPool.WaitForTaskCompletion(task);
            foreach(var callback in callbacks)callback.Dispose();
        }
    }
}
