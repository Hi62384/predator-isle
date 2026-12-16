using Godot;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace PredatorIsle.Player;

/// <summary>
/// Loads original transparent illustration assets, independently of world-drop
/// meshes and offscreen renderers. One shared texture per resource kind is
/// retained by Godot's resource cache; HUD, hotbar and crafting reuse it.
/// </summary>
internal static class ResourceInventoryIcons
{
    internal const int Size=192;
    private static readonly Dictionary<ResourceKind,Texture2D> Cache=new();
    private static string Path(ResourceKind kind)=>kind switch
    {
        ResourceKind.Wood=>"wood",
        ResourceKind.Stone=>"stone",
        ResourceKind.IronOre=>"iron_ore",
        ResourceKind.Iron=>"iron",
        ResourceKind.Fiber=>"fiber",
        ResourceKind.Rope=>"rope",
        ResourceKind.Leather=>"leather",
        _=>throw new ArgumentOutOfRangeException(nameof(kind))
    };
    internal static Texture2D? Create(ResourceKind kind)
    {
        if(!InventoryResources.IsValid(kind))return null;
        if(Cache.TryGetValue(kind,out var cached)&&GodotObject.IsInstanceValid(cached))return cached;
        var resourcePath="res://assets/ui/resource_icons/"+Path(kind)+".png";
        if(!ResourceLoader.Exists(resourcePath))
        {
            GD.PushWarning("Missing dedicated inventory illustration: "+resourcePath);
            return null;
        }
        var image=ResourceLoader.Load<Texture2D>(resourcePath);
        if(image is not null)Cache[kind]=image;
        return image;
    }
    // Retained signature for existing HUD callers. All illustrations are
    // imported/cached assets; no per-inventory-open 3D render is performed.
    internal static Task<bool> Bake(Node host,IReadOnlyDictionary<ResourceKind,Texture2D?> icons)
    {
        foreach(var definition in InventoryResources.All)
            if(!icons.TryGetValue(definition.Kind,out var image)||image is null)return Task.FromResult(false);
        return Task.FromResult(true);
    }
}
