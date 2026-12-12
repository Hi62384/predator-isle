using Godot;
using System;
using System.Collections.Generic;

namespace PredatorIsle.Player;

internal readonly record struct InventoryDropRequest(InventoryAddress? Address, ResourceKind Kind, int Quantity, int Revision);

/// <summary>Static, spatially indexed world stacks. One shared mesh instance per pile, never a rigid body per unit.</summary>
public partial class WorldResourcePiles : Node3D
{
    internal const float MergeRadius = 2.25f, PickupRange = 3.5f;
    internal const int MaximumPiles = 512;
    private const float CellSize = 2.5f;
    private readonly Dictionary<Vector3I, List<Pile>> cells = new();
    private readonly Dictionary<ResourceKind, ArrayMesh> meshes = new();
    internal int PileCount { get; private set; }

    internal sealed class Pile
    {
        internal readonly ResourceKind Kind;
        internal readonly Vector3 Position;
        internal readonly MeshInstance3D Visual;
        internal int Quantity;
        internal Pile(ResourceKind kind, Vector3 position, MeshInstance3D visual, int quantity)
        { Kind = kind; Position = position; Visual = visual; Quantity = quantity; }
        internal Vector3 AimPoint => Position + Vector3.Up * (.17f * Visual.Scale.Y);
    }

    private static Vector3I Cell(Vector3 p) => new(
        Mathf.FloorToInt(p.X / CellSize), Mathf.FloorToInt(p.Y / CellSize), Mathf.FloorToInt(p.Z / CellSize));

    private IEnumerable<Pile> Nearby(Vector3 p, float range)
    {
        var min = Cell(p - Vector3.One * range);
        var max = Cell(p + Vector3.One * range);
        for (int x = min.X; x <= max.X; x++)
            for (int y = min.Y; y <= max.Y; y++)
                for (int z = min.Z; z <= max.Z; z++)
                    if (cells.TryGetValue(new Vector3I(x, y, z), out var list))
                        foreach (var pile in list) yield return pile;
    }

    internal bool TryDrop(SpaceInventory inventory, InventoryDropRequest request, Vector3 position)
    {
        if (!InventoryResources.IsValid(request.Kind) || request.Quantity <= 0 ||
            request.Revision != inventory.Revision || !position.IsFinite()) return false;
        var stack = request.Address.HasValue ? inventory.At(request.Address.Value) : default;
        if (request.Address.HasValue
            ? stack.Kind != request.Kind || stack.Quantity < request.Quantity
            : inventory.Count(request.Kind) < request.Quantity) return false;

        var nearest = MergeTarget(request.Kind, position, request.Quantity);
        if (nearest is null && PileCount >= MaximumPiles) return false;
        // Prepare shared render data before taking anything from the player.
        if (nearest is null && !meshes.ContainsKey(request.Kind))
        {
            var mesh = ResourcePileMeshes.Build(request.Kind);
            if (mesh.GetSurfaceCount() == 0) { mesh.Dispose(); return false; }
            meshes.Add(request.Kind, mesh);
        }

        // Validate before committing. No asynchronous yield between debit and placement.
        bool removed = request.Address.HasValue
            ? inventory.Remove(request.Address.Value, request.Kind, request.Quantity)
            : inventory.RemoveResource(request.Kind, request.Quantity);
        if (!removed) return false;
        if (nearest is not null)
        {
            nearest.Quantity += request.Quantity;
            UpdateScale(nearest);
        }
        else CreatePile(request.Kind, position, request.Quantity);
        return true;
    }

    private Pile? MergeTarget(ResourceKind kind, Vector3 position, int quantity)
    {
        // Keep different floors and opposite sides of cave walls apart.
        Pile? nearest = null;
        float best = MergeRadius * MergeRadius;
        foreach (var pile in Nearby(position, MergeRadius))
        {
            if (pile.Kind != kind || Math.Abs(pile.Position.Y - position.Y) > .65f ||
                pile.Quantity > int.MaxValue - quantity) continue;
            float distance = pile.Position.DistanceSquaredTo(position);
            if (distance > best || !VisibleBetween(position + Vector3.Up*.18f, pile.AimPoint)) continue;
            nearest = pile; best = distance;
        }
        return nearest;
    }

    private void CreatePile(ResourceKind kind, Vector3 position, int quantity)
    {
        var mesh = meshes[kind];
        var visual = new MeshInstance3D
        {
            Name = kind + "Pile", Mesh = mesh,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            VisibilityRangeEnd = 75f, VisibilityRangeEndMargin = 8f,
            Rotation = new Vector3(0, Mathf.Sin(position.X * 12.3f + position.Z * 4.7f) * Mathf.Pi, 0)
        };
        AddChild(visual);
        visual.GlobalPosition = position + Vector3.Up*.018f;
        var pile = new Pile(kind, position, visual, quantity);
        UpdateScale(pile);
        var key = Cell(position);
        if (!cells.TryGetValue(key, out var list)) { list = new List<Pile>(); cells.Add(key, list); }
        list.Add(pile);
        PileCount++;
    }

    private static void UpdateScale(Pile pile)
    {
        // A slightly larger bundle communicates quantity without adding draw calls.
        float scale = 1f + Math.Min(.55f, Mathf.Log(Math.Max(1, pile.Quantity)) * .115f);
        pile.Visual.Scale = new Vector3(scale, scale, scale);
    }

    internal int Pickup(SpaceInventory inventory, Pile pile)
    {
        var key = Cell(pile.Position);
        if (!cells.TryGetValue(key, out var list) || !list.Contains(pile)) return 0;
        int accepted = inventory.Add(pile.Kind, pile.Quantity);
        if (accepted == 0) return 0;
        pile.Quantity -= accepted;
        if (pile.Quantity == 0)
        {
            list.Remove(pile);
            if (list.Count == 0) cells.Remove(key);
            pile.Visual.Hide();
            pile.Visual.QueueFree();
            PileCount--;
        }
        else UpdateScale(pile);
        return accepted;
    }

    internal Pile? Target(Vector3 eye, Vector3 direction)
    {
        if (PileCount == 0 || !eye.IsFinite() || !direction.IsFinite() || direction.LengthSquared() < .001f) return null;
        direction = direction.Normalized();
        Pile? result = null;
        float best = float.PositiveInfinity;
        foreach (var pile in Nearby(eye, PickupRange))
        {
            var offset = pile.AimPoint - eye;
            float distance = offset.Length();
            if (distance > PickupRange || distance < .01f) continue;
            float along = direction.Dot(offset);
            if (along <= 0) continue;
            float offAxis = (offset - direction * along).Length();
            if (offAxis > .32f * pile.Visual.Scale.X + .035f * distance) continue;
            float score = offAxis * 3 + distance * .18f;
            if (score >= best || !VisibleBetween(eye, pile.AimPoint)) continue;
            best = score; result = pile;
        }
        return result;
    }

    private bool VisibleBetween(Vector3 from, Vector3 to)
    {
        if (from.DistanceSquaredTo(to) < .0025f) return true;
        using var query = PhysicsRayQueryParameters3D.Create(from, to, 1);
        var hit = GetWorld3D().DirectSpaceState.IntersectRay(query);
        return hit.Count == 0;
    }

    private static readonly (float Forward, float Side)[] PlacementOffsets =
    {
        (1.15f, 0), (1.15f, .82f), (1.15f, -.82f), (1.85f, 0),
        (1.85f, .82f), (1.85f, -.82f), (.45f, .82f), (.45f, -.82f),
        (1.15f, 1.50f), (1.15f, -1.50f), (.45f, 0)
    };

    internal bool FindDropPosition(Vector3 eye, Basis view, out Vector3 position, ResourceKind kind = ResourceKind.None)
    {
        var forward = -view.Z;
        forward.Y = 0;
        forward = forward.Normalized();
        var right = forward.Cross(Vector3.Up);
        var feet = eye - Vector3.Up * GroundPlayer.EyeHeight;
        // Place on published collision, not on a terrain heightmap or inside a cave wall.
        foreach (var offset in PlacementOffsets)
        {
            var target = feet + forward * offset.Forward + right * offset.Side;
            if (!VisibleBetween(feet + Vector3.Up*.65f, target + Vector3.Up*.65f)) continue;
            using var query = PhysicsRayQueryParameters3D.Create(target + Vector3.Up*.65f, target - Vector3.Up*1.6f, 1);
            var hit = GetWorld3D().DirectSpaceState.IntersectRay(query);
            if (hit.Count == 0 || hit["normal"].AsVector3().Y < .45f) continue;
            position = hit["position"].AsVector3();
            if (!VisibleBetween(eye, position + Vector3.Up*.20f)) continue;
            if (kind == ResourceKind.None || MergeTarget(kind, position, 1) is not null) return true;
            bool crowded = false;
            foreach (var pile in Nearby(position, .72f))
                if (pile.Position.DistanceSquaredTo(position) < .72f * .72f) { crowded = true; break; }
            if (!crowded) return true;
        }
        position = default;
        return false;
    }

    public override void _ExitTree()
    {
        foreach (var mesh in meshes.Values) mesh.Dispose();
        meshes.Clear();
        cells.Clear();
        PileCount = 0;
    }
}
