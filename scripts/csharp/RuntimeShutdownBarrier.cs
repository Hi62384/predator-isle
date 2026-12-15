using Godot;
using System;
using System.Diagnostics;
using System.Collections.Generic;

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
    private Terrain.TerrainSurfaceMaterialTemplate? terrainMaterialTemplate;
    private Terrain.TerrainResourceScope? terrainShaderScope;
    private Shader? terrainSourceShader;
    internal Terrain.TerrainSurfaceMaterialTemplate? CurrentTerrainMaterialTemplate=>terrainMaterialTemplate;

    // Hold the original shader across preparation, scene instantiation and
    // worker activity. The specialized shader alone is not a native lease
    // on the authored resource. Do not load large texture banks here.
    internal Shader GetTerrainSourceShader()
    {
        if(!entered||exiting||OS.GetThreadCallerId()!=OS.GetMainThreadId())
            throw new InvalidOperationException("Terrain shader preparation requires an active main-thread runtime.");
        if(terrainSourceShader is not null)return terrainSourceShader;
        terrainShaderScope??=new Terrain.TerrainResourceScope();
        return terrainSourceShader=terrainShaderScope.Retain(GD.Load<Shader>("res://shaders/terrain_biomes.gdshader")
            ??throw new InvalidOperationException("Missing authored terrain shader."));
    }

    internal Terrain.TerrainSurfaceMaterialTemplate GetTerrainMaterialTemplate()
    {
        if(!entered||exiting||OS.GetThreadCallerId()!=OS.GetMainThreadId())
            throw new InvalidOperationException("Terrain material sources require an active main-thread runtime.");
        return terrainMaterialTemplate??=new Terrain.TerrainSurfaceMaterialTemplate(GetTerrainSourceShader());
    }

    // In Godot 4.6.1's GLES3 backend, setting Sky radiance size/material queues
    // a native Sky pointer; freeing the Sky before the renderer drains that
    // queue can allocate orphaned radiance and raw-radiance cubemaps. A native
    // reference, not a delayed scene node or repeated GC, protects only the
    // short initialization interval. RD and headless need no such hold.
    private readonly List<Variant> pendingSkyReferences = new();
    internal int PendingSkyCount => pendingSkyReferences.Count;

    internal void RetainPendingSky(Sky sky)
    {
        if (DisplayServer.GetName()=="headless" ||
            RenderingServer.GetCurrentRenderingMethod()!="gl_compatibility") return;
        if (exiting) throw new InvalidOperationException("Cannot initialize a sky while the runtime is exiting.");
        if (pendingSkyReferences.Count==0)
            RenderingServer.FramePostDraw += ReleasePendingSkies;
        pendingSkyReferences.Add(Variant.From(sky));
    }

    // GDScript Item Studio's independent inspection environment shares the
    // same short renderer-lifetime guard as the existing game sky.
    public void RetainStudioSky(Sky sky) => RetainPendingSky(sky);

    private void ReleasePendingSkies()
    {
        if(pendingSkyReferences.Count==0)return;
        RenderingServer.FramePostDraw -= ReleasePendingSkies;
        foreach(var reference in pendingSkyReferences)reference.Dispose();
        pendingSkyReferences.Clear();
    }

    public override void _Ready()
    {
        if(!Engine.IsEditorHint())entered=true;
    }

    public override void _ExitTree()
    {
        if(!entered)return;
        exiting=true;
        // The ordinary frame-post-draw callback has already drained this
        // list during gameplay. If startup is cancelled before any draw,
        // let the still-live renderer service its dirty list once before
        // releasing the pending native refs. No extra draw on normal frames.
        if(pendingSkyReferences.Count>0)
        {
            RenderingServer.ForceDraw(false);
            RenderingServer.ForceSync();
            ReleasePendingSkies();
        }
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
        // The finite immutable material graph survives scene restarts, but
        // its native references must be released before renderer shutdown.
        terrainMaterialTemplate?.Dispose();terrainMaterialTemplate=null;
        terrainShaderScope?.Dispose();terrainShaderScope=null;terrainSourceShader=null;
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
