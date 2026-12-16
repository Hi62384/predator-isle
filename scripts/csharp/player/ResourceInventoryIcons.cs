using Godot;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace PredatorIsle.Player;

/// <summary>
/// Dedicated transparent resource artwork. The Godot resource cache owns the
/// imported textures, so HUD/hotbar/crafting can all reference the same image
/// without downloading it from the GPU and allocating a duplicate texture.
/// Future resource types need a matching lowercase SVG in this directory.
/// </summary>
internal static class ResourceInventoryIcons
{
    internal const int Size = 192;
    private const string Directory = "res://assets/ui/resource_icons/";

    internal static Texture2D? Create(ResourceKind kind)
    {
        if (!InventoryResources.IsValid(kind)) return null;
        var path = Directory + kind.ToString().ToLowerInvariant() + ".svg";
        // Imported resources are cached by Godot across HUD instances.
        // Do not call GetImage or ImageTexture.CreateFromImage: those force a
        // costly GPU readback and allocate another GPU texture per HUD.
        var icon = ResourceLoader.Load<Texture2D>(path);
        if (icon is null)
            GD.PushWarning("Missing authored inventory icon: " + path);
        return icon;
    }

    internal static Task<bool> Bake(Node host, IReadOnlyDictionary<ResourceKind, Texture2D?> icons)
    {
        foreach (var definition in InventoryResources.All)
            if (!icons.TryGetValue(definition.Kind, out var icon) || icon is null)
                return Task.FromResult(false);
        return Task.FromResult(true);
    }
}
