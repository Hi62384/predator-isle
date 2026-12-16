using Godot;
using System.Collections.Generic;

namespace PredatorIsle.Player;

/// <summary>Loads imported item art independently of the dropped resource meshes.</summary>
internal static class ResourceInventoryIcons
{
    private static readonly Dictionary<ResourceKind, Texture2D> Icons = new();

    internal static Texture2D Load(ResourceKind kind)
    {
        if (Icons.TryGetValue(kind, out var icon)) return icon;
        string path = $"res://assets/items/icons/{kind.ToString().ToLowerInvariant()}.png";
        icon = GD.Load<Texture2D>(path)
            ?? throw new System.InvalidOperationException($"Missing inventory icon for {kind} at {path}.");
        Icons.Add(kind, icon);
        return icon;
    }
}
