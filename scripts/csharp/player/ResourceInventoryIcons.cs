using Godot;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace PredatorIsle.Player;

/// <summary>
/// Authored, transparent inventory illustrations are imported once as 2D
/// textures and shared by all slots. Dropped resource meshes are deliberately
/// not referenced: no SubViewport, camera, physics mesh or runtime icon render.
/// Future kinds add an SVG or PNG and one entry to <see cref="Paths"/>.
/// </summary>
internal static class ResourceInventoryIcons
{
    internal const int Size = 192;
    private static readonly IReadOnlyDictionary<ResourceKind, string> Paths =
        new Dictionary<ResourceKind, string>
        {
            [ResourceKind.Wood] = "res://assets/ui/items/wood.svg",
            [ResourceKind.Stone] = "res://assets/ui/items/stone.svg",
            [ResourceKind.IronOre] = "res://assets/ui/items/iron_ore.svg",
            [ResourceKind.Iron] = "res://assets/ui/items/iron.svg",
            [ResourceKind.Fiber] = "res://assets/ui/items/fiber.svg",
            [ResourceKind.Rope] = "res://assets/ui/items/rope.svg",
            [ResourceKind.Leather] = "res://assets/ui/items/leather.svg"
        };

    internal static Texture2D? Create(ResourceKind kind)
    {
        if (DisplayServer.GetName() == "headless") return null;
        if (!Paths.TryGetValue(kind, out string? path))
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Missing dedicated item icon.");
        return GD.Load<Texture2D>(path) ??
            throw new InvalidOperationException("Icon not imported: " + path);
    }

    // Compatibility with the HUD's first-open readiness API. Imported textures
    // are already baked, so this cannot allocate a rendering viewport or delay
    // the first visual frame. Godot's resource cache owns the shared assets.
    internal static Task<bool> Bake(Node host, IReadOnlyDictionary<ResourceKind, Texture2D?> icons)
    {
        if (DisplayServer.GetName() == "headless") return Task.FromResult(true);
        foreach (ResourceDefinition item in InventoryResources.All)
        {
            if (!icons.TryGetValue(item.Kind, out Texture2D? icon) ||
                icon is null || icon.GetWidth() <= 0 || icon.GetHeight() <= 0)
                throw new InvalidOperationException("Dedicated inventory icon unavailable: " + item.Kind);
        }
        return Task.FromResult(true);
    }
}
