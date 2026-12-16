using Godot;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace PredatorIsle.Player;

/// <summary>
/// Dedicated authored item artwork shared by every inventory surface.
/// Godot's resource cache owns the imported texture; do not duplicate
/// ImageTexture allocations per HUD instance or render dropped meshes.
/// </summary>
internal static class ResourceInventoryIcons
{
    internal const int Size = 192;
    private const string Directory = "res://assets/ui/resource_icons/";
    private static readonly Dictionary<ResourceKind, Texture2D> Cache = new();
    private static readonly HashSet<ResourceKind> Missing = new();

    internal static Texture2D? Create(ResourceKind kind)
    {
        if (!InventoryResources.IsValid(kind)) return null;
        if (Cache.TryGetValue(kind, out var cached)) return cached;
        if (Missing.Contains(kind)) return null;

        string path = Directory + kind.ToString().ToLowerInvariant() + ".svg";
        var texture = ResourceLoader.Load<Texture2D>(path, cacheMode: ResourceLoader.CacheMode.Reuse);
        if (texture is null)
        {
            Missing.Add(kind);
            GD.PushWarning("Missing authored inventory icon: " + path);
            return null;
        }
        Cache[kind] = texture;
        return texture;
    }

    internal static Task<bool> Bake(Node host, IReadOnlyDictionary<ResourceKind, Texture2D?> icons)
    {
        foreach (var definition in InventoryResources.All)
            if (!icons.TryGetValue(definition.Kind, out var icon) || icon is null)
                return Task.FromResult(false);
        return Task.FromResult(true);
    }
}
