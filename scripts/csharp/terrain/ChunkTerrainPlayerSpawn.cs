using Godot;
using System;
using PredatorIsle.Player;

namespace PredatorIsle.Terrain;

public partial class ChunkTerrain
{
    // Pick a dry, reasonably level patch before scheduling the initial ring.
    // This is a bounded, one-time search, not a per-frame terrain sample.
    private void PrepareInitialPlayerSpawn(FreeCamera camera)
    {
        Vector3 origin = camera.GlobalPosition;
        Vector3 best = origin;
        double bestHeight = double.NegativeInfinity;
        bool waterEnabled = B("water_enabled");
        bool TryCandidate(Vector3 p)
        {
            double h = get_height_at(p);
            if (!double.IsFinite(h)) return false;
            if (h > bestHeight)
            {
                bestHeight = h;
                best = p with { Y = (float)h + 4 };
            }
            double water = waterEnabled ? Math.Max(water_level, _sampler.get_water_surface_height(p.X, p.Z)) : double.NegativeInfinity;
            if (h < water + 1) return false;
            const float sampleDistance = 1.25f;
            foreach (Vector3 offset in new[] { Vector3.Right, Vector3.Left, Vector3.Forward, Vector3.Back })
                if (Math.Abs(get_height_at(p + offset * sampleDistance) - h) > .8 * sampleDistance)
                    return false;
            camera.GlobalPosition = p with { Y = (float)h + 4 };
            return true;
        }
        if (TryCandidate(origin)) return;
        for (float radius = 16; radius <= 8192; radius *= 2)
            for (int i = 0; i < 12; i++)
            {
                float angle = i * Mathf.Tau / 12;
                if (TryCandidate(origin + new Vector3(Mathf.Cos(angle) * radius, 0, Mathf.Sin(angle) * radius)))
                    return;
            }
        // Degenerate settings (e.g. an entirely ocean world): use the best
        // finite sample, still waiting for real physical support at launch.
        if (double.IsFinite(bestHeight)) camera.GlobalPosition = best;
    }

    internal bool HasPlayerCollisionCoverage(Vector3 eye)
    {
        if (!terrain_collision_enabled || _teleport_pending) return false;
        if (!nested_rings) return _startup_coverage_complete;
        var cell = world_to_chunk(eye);
        return CommittedPhysicalGround(cell) || flightPhysics?.Contains(cell) == true ||
            CaveOwnsTerrainCell(cell);
    }
}
