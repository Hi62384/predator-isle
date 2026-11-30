using Godot;
using System;
using System.Diagnostics;
using System.Threading;

namespace PredatorIsle.Terrain;

/// <summary>
/// Builds the engine's lazy collision acceleration data before a prepared shape
/// reaches the live world. The space is created on the main thread, is never
/// activated or populated, and has exactly one query at a time. Workers never
/// call PhysicsServer3D (whose commands would be queued back to its server
/// thread) and never access the world's direct state.
/// </summary>
internal sealed class TerrainPhysicsPreparation : IDisposable
{
    private readonly object gate = new();
    private readonly Rid space;
    private readonly PhysicsDirectSpaceState3D state;
    private bool disposed;
    private bool preparing;
    private long completed, elapsedTicks;

    // The project's Jolt/default-thread mode has a worker-safe, inactive direct
    // space. Other modes keep the pre-existing exact-shape path: Godot rejects
    // direct-state acquisition outside physics notification in threaded mode.
    internal static bool IsSupported =>
        ProjectSettings.GetSetting("physics/3d/physics_engine", "DEFAULT").AsString() == "Jolt Physics" &&
        !ProjectSettings.GetSetting("physics/3d/run_on_separate_thread", false).AsBool();

    internal long Completed => Interlocked.Read(ref completed);
    internal double Milliseconds => Interlocked.Read(ref elapsedTicks) * 1000.0 / Stopwatch.Frequency;
    internal bool IsPreparing => Volatile.Read(ref preparing);

    // Construct on the physics/main thread before handing the service to a job.
    internal TerrainPhysicsPreparation()
    {
        RequireMainThread();
        if (!IsSupported)
            throw new NotSupportedException("Native terrain collision preparation requires Jolt with the default physics-server thread mode.");
        space = PhysicsServer3D.SpaceCreate();
        PhysicsServer3D.SpaceSetActive(space, false);
        try
        {
            state = PhysicsServer3D.SpaceGetDirectState(space)
                ?? throw new InvalidOperationException("Could not create the inactive collision preparation space.");
        }
        catch
        {
            PhysicsServer3D.FreeRid(space);
            throw;
        }
    }

    internal static void InitializeShape(Shape3D shape)
    {
        RequireMainThread();
        // In debug Godot builds the first CollisionShape3D assignment inherits
        // its debug color/fill into Shape3D. For concave shapes that setter also
        // invalidates the native BVH. Perform that one-time initialization here,
        // before background compilation, on an unparented main-thread node.
        if (OS.IsDebugBuild())
        {
            var detached = new CollisionShape3D();
            try { detached.Shape = shape; }
            finally { detached.Free(); }
        }
        // Publish every face assignment before a worker reads the shape. Only
        // cheap shape data/AABB work is submitted here; no body is attached.
        _ = PhysicsServer3D.ShapeGetType(shape.GetRid());
    }

    private static void RequireMainThread()
    {
        if (OS.GetThreadCallerId() != OS.GetMainThreadId())
            throw new InvalidOperationException("Collision preparation resources must be initialized on the main thread.");
    }

    /// <summary>
    /// The immutable shape's faces must already have been assigned on the main
    /// thread. On Jolt, IntersectShape calls try_build before applying the zero
    /// collision mask, compiling the exact MeshShape/BVH under its shape mutex.
    /// The private space cannot be stepping and has no bodies to enumerate.
    /// </summary>
    internal void Prepare(Shape3D shape, CancellationToken cancellation = default)
    {
        lock (gate)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            cancellation.ThrowIfCancellationRequested();
            long begin = Stopwatch.GetTimestamp();
            Volatile.Write(ref preparing, true);
            try
            {
                using var query = new PhysicsShapeQueryParameters3D
                {
                    Shape = shape,
                    CollisionMask = 0,
                    CollideWithAreas = false,
                    CollideWithBodies = true,
                    Transform = Transform3D.Identity,
                    Margin = 0
                };
                // Array<T>'s explicit untyped conversion returns its owning
                // Array wrapper, which implements IDisposable. Release this
                // empty native result immediately instead of waiting for GC.
                using var hits = (Godot.Collections.Array)state.IntersectShape(query, 1);
                if (hits.Count != 0)
                    throw new InvalidOperationException("The private collision preparation space unexpectedly contained a body.");
                Interlocked.Add(ref elapsedTicks, Stopwatch.GetTimestamp() - begin);
                Interlocked.Increment(ref completed);
                cancellation.ThrowIfCancellationRequested();
            }
            finally { Volatile.Write(ref preparing, false); }
        }
    }

    public void Dispose()
    {
        RequireMainThread();
        lock (gate)
        {
            if (disposed) return;
            disposed = true;
            // Called by the owning stream after its jobs have been joined. Do
            // not Dispose the borrowed direct state: the server owns that object.
            PhysicsServer3D.FreeRid(space);
        }
    }
}
