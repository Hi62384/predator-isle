using Godot;
using System;
using System.Diagnostics;

namespace PredatorIsle;

/// <summary>
/// Process-lifetime boundary for Godot's native-backed managed resources.
/// No collection is forced during generation, publication, or scene restarts.
/// In Godot 4.6.1 SceneTree::finalize deletes its root before ScriptServer
/// and physics-server finalization; Node's predelete frees children in reverse
/// creation order. This first autoload therefore runs after the game's worlds
/// have stopped and their scene nodes have been freed, while servers still live.
/// Godot's managed shutdown tracker uses short weak references and does not
/// drain pending CLR finalizers. Late Shape3D finalization can otherwise enter
/// a destroyed PhysicsServer3D (observed exit 139).
/// </summary>
public partial class RuntimeShutdownBarrier:Node
{
    private bool entered,exiting;
    internal int DrainCount{get;private set;}

    public override void _Ready()
    {
        if(!Engine.IsEditorHint())entered=true;
    }

    public override void _ExitTree()
    {
        if(entered)exiting=true;
    }

    public override void _Notification(int what)
    {
        if(what!=NotificationPredelete||!entered||!exiting||DrainCount!=0)return;
        // The autoload is never removed by a world transition. Run here,
        // rather than ChunkTerrain._ExitTree, to let the entire world and
        // its native scene owners release references first. Keep the final
        // exit synchronous; do not schedule work after native shutdown.
        if(OS.GetThreadCallerId()!=OS.GetMainThreadId())
            throw new InvalidOperationException("Runtime shutdown barrier must run on the main thread.");
        DrainCount++;
        var watch=Stopwatch.StartNew();
        Console.WriteLine("RUNTIME_SHUTDOWN_BARRIER_BEGIN");
        Console.Out.Flush();
        // Release the fixed saved configuration's native references while
        // the servers can still free their resources. Its private holder is
        // idempotent, including the subsequent managed unload callback.
        Terrain.TerrainSavedConfiguration.ReleaseAtProcessExit();
        // First drain unreachable wrappers and native container references.
        // Their finalizers may release the last native ref of a script object,
        // exposing another managed graph. Collect and drain that graph too.
        // Remaining reachable objects are handled by Godot's normal tracker.
        for(int pass=0;pass<2;pass++)
        {
            GC.Collect(GC.MaxGeneration,GCCollectionMode.Forced,blocking:true,compacting:false);
            GC.WaitForPendingFinalizers();
        }
        // Finalizers can enqueue rendering-resource destruction from a
        // managed thread. Complete queued renderer operations before the
        // native driver tears down; no render sync occurs during gameplay.
        if(DisplayServer.GetName()!="headless")RenderingServer.ForceSync();
        Console.WriteLine($"RUNTIME_SHUTDOWN_BARRIER_COMPLETE elapsed_ms={watch.Elapsed.TotalMilliseconds:F3}");
        Console.Out.Flush();
    }
}
