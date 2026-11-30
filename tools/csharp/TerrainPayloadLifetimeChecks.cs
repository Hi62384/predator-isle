using Godot;
using PredatorIsle.Terrain;
using System;
using System.Collections.Concurrent;
using System.Reflection;
using System.Threading.Tasks;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

internal static class TerrainPayloadLifetimeChecks
{
    internal static D Run(Action<bool,string> require)
    {
        // Diagnostic-only inspection of the pinned Godot4.6.1 binding's
        // ownership tracker. Production code never depends on this registry.
        var type=typeof(GD).Assembly.GetType("Godot.DisposablesTracker");
        var property=type?.GetProperty("OtherInstances",BindingFlags.Static|BindingFlags.NonPublic);
        var tracker=property?.GetValue(null) as ConcurrentDictionary<WeakReference<IDisposable>,byte>;
        require(tracker is not null,"The pinned Godot binding's disposable registry was unavailable.");
        var faces=new Vector3[4096];
        for(int i=0;i<faces.Length;i++)faces[i]=new Vector3(i,i*.125f,-i);
        using var first=new A{faces,7L};
        using var inner=new D{["data"]=first};
        using var aliases=new A{inner,first,inner};
        using var root=new D{["root"]=aliases};
        var original=GD.VarToBytes(root);
        long expected=TerrainPayloadMemory.Estimate(root);
        for(int i=0;i<8;i++)TerrainPayloadMemory.Estimate(root);
        // Drain pre-existing fixture temporaries before observing ownership.
        // This is a correctness fixture, never an in-game GC policy change.
        GC.Collect();GC.WaitForPendingFinalizers();GC.Collect();
        int before=tracker!.Count;long allocation=GC.GetAllocatedBytesForCurrentThread(),sum=0;
        const int reads=256;
        for(int i=0;i<reads;i++)sum+=TerrainPayloadMemory.Estimate(root);
        long allocated=GC.GetAllocatedBytesForCurrentThread()-allocation;
        int after=tracker.Count;
        require(sum==reads*expected,"Nested payload estimation changed after repeated alias reads.");
        require(GD.VarToBytes(root).AsSpan().SequenceEqual(original),
            "A temporary size view released or modified the caller's retained native collections.");
        Parallel.For(0,4,worker=>
        {
            for(int i=0;i<32;i++)if(TerrainPayloadMemory.Estimate(root)!=expected)
                throw new InvalidOperationException("Concurrent immutable native-view size reads disagreed.");
        });
        require(GD.VarToBytes(root).AsSpan().SequenceEqual(original),
            "Concurrent view disposal invalidated shared parent/child ownership.");
        using var retainedVariant=Variant.From(root);
        require(TerrainPayloadMemory.Estimate(retainedVariant)==expected&&
            GD.VarToBytes(retainedVariant).AsSpan().SequenceEqual(original),
            "Generic size inspection disposed the caller's existing owning Variant.");
        GC.KeepAlive(root);
        return new D{["reads"]=reads,["expected_payload_bytes"]=expected,
            ["managed_allocated_bytes"]=allocated,["tracked_native_wrappers_before"]=before,
            ["tracked_native_wrappers_after"]=after,["native_wrappers_retained"]=after-before,
            ["scope"]="Pinned Godot4.6.1 lifetime fixture. Repeated cache estimates over aliased native arrays/dictionaries must immediately release only their own temporary views; original containers and concurrent readers remain valid. No GC policy change in runtime."};
    }
}
