using System;
using System.Collections.Generic;

namespace PredatorIsle.Terrain;

/// <summary>
/// Renderer-independent world-grid residency policy for the 5:1 terrain hierarchy.
/// A selection is immutable. The streaming owner can keep committed and requested
/// selections separately until its geometry and collision publication succeeds.
/// </summary>
internal static class TerrainRingResidency
{
    internal const int ChildAxis = 5;
    internal const int Radius = 2;
    internal const int LevelCount = 4;
    internal const uint AllCells = (1u << 25) - 1;

    internal readonly record struct Cell(int X, int Z);
    internal readonly record struct Window(Cell Anchor, int Radius)
    {
        internal int MinX => checked(Anchor.X - Radius);
        internal int MinZ => checked(Anchor.Z - Radius);
        internal int MaxX => checked(Anchor.X + Radius + 1);
        internal int MaxZ => checked(Anchor.Z + Radius + 1);
        internal bool Contains(Cell cell) => cell.X >= MinX && cell.X < MaxX &&
            cell.Z >= MinZ && cell.Z < MaxZ;
        internal IEnumerable<Cell> Cells()
        {
            for (int z = MinZ; z < MaxZ; z++)
                for (int x = MinX; x < MaxX; x++)
                    yield return new Cell(x, z);
        }
    }

    internal readonly record struct Selection(Window Fine, Window Near, Window Middle, Window Far)
    {
        internal Window At(int level) => level switch
        {
            0 => Fine, 1 => Near, 2 => Middle, 3 => Far,
            _ => throw new ArgumentOutOfRangeException(nameof(level))
        };
    }

    internal static int Size(int level) => level switch
    {
        0 => 32, 1 => 160, 2 => 800, 3 => 4000,
        _ => throw new ArgumentOutOfRangeException(nameof(level))
    };

    internal static int FloorCell(double coordinate, int size)
    {
        if (!double.IsFinite(coordinate) || size <= 0)
            throw new ArgumentOutOfRangeException(nameof(coordinate));
        double value = Math.Floor(coordinate / size);
        // Reserve room for footprint edges and signed arithmetic.
        if (value < int.MinValue + 1024d || value > int.MaxValue - 1024d)
            throw new ArgumentOutOfRangeException(nameof(coordinate));
        return checked((int)value);
    }

    internal static Cell At(double x, double z, int level)
    {
        int size = Size(level);
        return new(FloorCell(x, size), FloorCell(z, size));
    }

    internal static int FloorParent(int coordinate) =>
        coordinate / ChildAxis - (coordinate % ChildAxis < 0 ? 1 : 0);

    internal static long Offset(Cell cell, Cell anchor) =>
        Math.Max(Math.Abs((long)cell.X - anchor.X), Math.Abs((long)cell.Z - anchor.Z));

    internal static int Layer(Cell cell, Cell anchor) =>
        (int)Math.Min(3L, Offset(cell, anchor) + 1);

    // Distance layers beyond the protected three are meaningful only for the
    // render-distance-driven 4 km window; they do not introduce new LOD sizes.
    internal static int DistanceLayer(Cell cell, Cell anchor) =>
        (int)Math.Min(int.MaxValue, Offset(cell, anchor) + 1);

    // The outer tiles are all 4 km. One extra tile accounts for the retained
    // anchor's one-cell hysteresis, including the player's fractional position.
    internal static int FarRadius(double renderDistance)
    {
        if (!double.IsFinite(renderDistance) || renderDistance <= 0 ||
            renderDistance > 4000d * 100)
            throw new ArgumentOutOfRangeException(nameof(renderDistance));
        return Math.Max(Radius, checked((int)Math.Ceiling(renderDistance / Size(3)) + 1));
    }

    internal static bool NeedsUpdate(Selection? previous, double x, double z, double renderDistance)
    {
        if (previous is not { } state) return true;
        if (state.Far.Radius != FarRadius(renderDistance)) return true;
        for (int level = 0; level < LevelCount; level++)
            if (Offset(At(x, z, level), state.At(level).Anchor) >= Radius) return true;
        return false;
    }

    internal static Selection Select(Selection? previous, double x, double z, double renderDistance)
    {
        Window Next(int level, int radius)
        {
            Cell player = At(x, z, level);
            if (previous is { } state)
            {
                Window old = state.At(level);
                if (Offset(player, old.Anchor) < Radius)
                    return old with { Radius = radius };
            }
            return new Window(player, radius);
        }
        return new(Next(0, Radius), Next(1, Radius), Next(2, Radius), Next(3, FarRadius(renderDistance)));
    }

    /// <summary>Visible ownership bits in row-major immediate-child order.</summary>
    internal static uint VisibleMask(Cell parent, Window finer)
    {
        long baseX = (long)parent.X * ChildAxis, baseZ = (long)parent.Z * ChildAxis;
        int minX = (int)Math.Clamp((long)finer.MinX - baseX, 0, ChildAxis);
        int minZ = (int)Math.Clamp((long)finer.MinZ - baseZ, 0, ChildAxis);
        int maxX = (int)Math.Clamp((long)finer.MaxX - baseX, 0, ChildAxis);
        int maxZ = (int)Math.Clamp((long)finer.MaxZ - baseZ, 0, ChildAxis);
        uint visible = AllCells;
        for (int z = minZ; z < maxZ; z++)
            for (int x = minX; x < maxX; x++)
                visible &= ~(1u << (z * ChildAxis + x));
        return visible;
    }
}
