using Godot;
using System;
using System.Collections.Generic;

namespace PredatorIsle.Player;

/// <summary>
/// Dedicated, imported transparent resource illustrations. Unlike the former
/// offscreen studio, these icons never instantiate or render dropped-item meshes.
/// Godot's resource loader caches the artwork across inventory UI instances.
/// Add an illustration for each new ResourceKind in this explicit manifest.
/// </summary>
internal static class ResourceInventoryIcons
{
    private static readonly IReadOnlyDictionary<ResourceKind,string> Paths =
        new Dictionary<ResourceKind,string>
        {
            [ResourceKind.Wood]="res://assets/items/icons/wood.svg",
            [ResourceKind.Stone]="res://assets/items/icons/stone.svg",
            [ResourceKind.IronOre]="res://assets/items/icons/iron_ore.svg",
            [ResourceKind.Iron]="res://assets/items/icons/iron.svg",
            [ResourceKind.Fiber]="res://assets/items/icons/fiber.svg",
            [ResourceKind.Rope]="res://assets/items/icons/rope.svg",
            [ResourceKind.Leather]="res://assets/items/icons/leather.svg"
        };

    internal static Texture2D? Create(ResourceKind kind)
    {
        if (DisplayServer.GetName()=="headless")return null;
        if(!Paths.TryGetValue(kind,out var path))
            throw new ArgumentOutOfRangeException(nameof(kind),"Missing dedicated item artwork for "+kind);
        var texture=GD.Load<Texture2D>(path);
        if(texture is null)
            throw new InvalidOperationException("Unable to load resource illustration: "+path);
        return texture;
    }
}
