using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using PredatorIsle.Terrain;

internal static class TerrainRingResidencyChecks
{
    internal static void Run(Action<bool,string> require)
    {
        const double distance = 8000;
        var initial = TerrainRingResidency.Select(null, 1, 1, distance);
        require(Enumerable.Range(0, 4).Select(TerrainRingResidency.Size)
            .SequenceEqual(new[] { 32, 160, 800, 4000 }), "Nested terrain dimensions");
        for (int z = -1; z <= 1; z++)
            for (int x = -1; x <= 1; x++)
                require(!TerrainRingResidency.NeedsUpdate(initial, x*32+1, z*32+1, distance),
                    "Movement in the protected inner layers requested generation");
        var shift = TerrainRingResidency.Select(initial, 64, 1, distance);
        require(shift.Fine.Anchor.X == 2 && shift.Near == initial.Near &&
            shift.Middle == initial.Middle && shift.Far == initial.Far,
            "Fine ring triggered another ring or failed to recenter");
        require(!TerrainRingResidency.NeedsUpdate(shift, 64, 1, distance),
            "Pending selection was requested twice");
        require(initial.Fine.Cells().Intersect(shift.Fine.Cells()).Count() == 15 &&
            shift.Fine.Cells().Except(initial.Fine.Cells()).Count() == 10,
            "Horizontal footprint delta was not 15 retained / 10 incoming");
        var diagonal = TerrainRingResidency.Select(initial, 64, 64, distance);
        require(initial.Fine.Cells().Intersect(diagonal.Fine.Cells()).Count() == 9 &&
            diagonal.Fine.Cells().Except(initial.Fine.Cells()).Count() == 16,
            "Diagonal footprint delta was not 9 retained / 16 incoming");
        require(TerrainRingResidency.At(-.001, -32.001, 0) == new TerrainRingResidency.Cell(-1,-2) &&
            TerrainRingResidency.FloorParent(-1) == -1 &&
            TerrainRingResidency.FloorParent(-5) == -1 &&
            TerrainRingResidency.FloorParent(-6) == -2, "Negative world alignment");
        for (int overlap = 0; overlap <= 5; overlap++)
        {
            var finer = new TerrainRingResidency.Window(new(7-overlap,2),2);
            uint bits = TerrainRingResidency.VisibleMask(new(0,0), finer);
            require(BitOperations.PopCount(bits) == 25-overlap*5, "Partial ownership strip area");
        }
        // A deterministic walk spanning many differently aligned parent cells.
        // Verify exact ownership with an independent child-cell oracle.
        var state = initial;
        int[] updates = new int[4];
        for (int i = 1; i <= 1800; i++)
        {
            double x = i * 11.125 - 9000, z = Math.Sin(i*.031)*1800;
            var next = TerrainRingResidency.Select(state, x, z, distance);
            for (int level = 0; level < 4; level++)
            {
                var window = next.At(level);
                var cell = TerrainRingResidency.At(x,z,level);
                require(TerrainRingResidency.Offset(cell,window.Anchor) <= 1, "Updated anchor did not protect player");
                bool changed = state.At(level).Anchor != window.Anchor;
                if (changed) updates[level]++;
                require(changed == (TerrainRingResidency.Offset(cell,state.At(level).Anchor)>=2),
                    "Ring recentered without entering its third layer");
                if (level == 0) continue;
                var fine = next.At(level-1);
                foreach (var child in fine.Cells())
                    require(window.Contains(new(TerrainRingResidency.FloorParent(child.X),
                        TerrainRingResidency.FloorParent(child.Z))), "Nested footprint escaped its parent");
                foreach (var parent in window.Cells())
                {
                    uint mask = TerrainRingResidency.VisibleMask(parent,fine);
                    for (int dz=0; dz<5; dz++)
                        for (int dx=0; dx<5; dx++)
                        {
                            var child = new TerrainRingResidency.Cell(parent.X*5+dx,parent.Z*5+dz);
                            require(((mask & (1u << (dz*5+dx))) != 0) == !fine.Contains(child),
                                "Coarse ownership mask disagreed with world grid");
                        }
                }
            }
            state=next;
        }
        require(updates[0] > updates[1] && updates[1] > updates[2] && updates[2] > updates[3],
            "Ring trigger rates did not follow the nesting scale");
    }
}
