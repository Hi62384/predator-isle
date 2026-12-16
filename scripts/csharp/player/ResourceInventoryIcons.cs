using Godot;
using System.Collections.Generic;
using System.Threading.Tasks;
namespace PredatorIsle.Player;

/// <summary>Original authored transparent inventory artwork, not a render of dropped meshes.
/// Each HUD owns seven small GPU textures; the source SVG is imported/cached by Godot.
/// Future resource types need only a matching lower-case SVG at this path.</summary>
internal static class ResourceInventoryIcons
{
    internal const int Size = 192;
    private const string Directory = "res://assets/ui/resource_icons/";
    internal static Texture2D? Create(ResourceKind kind)
    {
        if(!InventoryResources.IsValid(kind)) return null;
        var path = Directory + kind.ToString().ToLowerInvariant() + ".svg";
        var asset = ResourceLoader.Load<Texture2D>(path);
        if(asset is null) { GD.PushWarning("Missing authored inventory icon: " + path); return null; }
        // The HUD disposes its textures on exit. Never dispose a shared imported
        // source resource, which is also used by crafting and hotbar interfaces.
        using var pixels = asset.GetImage();
        if(pixels is null || pixels.IsEmpty()) return null;
        return ImageTexture.CreateFromImage(pixels);
    }
    internal static Task<bool> Bake(Node host, IReadOnlyDictionary<ResourceKind,Texture2D?> icons)
    {
        foreach(var definition in InventoryResources.All)
            if(!icons.TryGetValue(definition.Kind,out var icon) || icon is null)
                return Task.FromResult(false);
        return Task.FromResult(true);
    }
}
