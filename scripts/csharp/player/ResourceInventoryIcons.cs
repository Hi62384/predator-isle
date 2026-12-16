using Godot;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace PredatorIsle.Player;

/// <summary>
/// Dedicated authored transparent icon textures. Inventory visuals never
/// instantiate world resources, 3D viewports or dropped-item meshes.
/// Godot caches the imported textures by path across the hotbar and inventory.
/// Add future resource art as assets/inventory/icons/{kind}.svg.
/// </summary>
internal static class ResourceInventoryIcons
{
    internal const int Size=192;
    private const string Directory="res://assets/inventory/icons/";
    private static readonly Dictionary<ResourceKind,Texture2D> Cache=new();
    internal static Texture2D? Create(ResourceKind kind)
    {
        if(kind==ResourceKind.None||DisplayServer.GetName()=="headless")return null;
        if(Cache.TryGetValue(kind,out var cached)&&GodotObject.IsInstanceValid(cached))
            return cached;
        string path=Directory+kind.ToString().ToLowerInvariant()+".svg";
        if(!ResourceLoader.Exists(path))
        {
            GD.PushWarning("Missing dedicated resource icon: "+path);
            return null;
        }
        var texture=ResourceLoader.Load<Texture2D>(path);
        if(texture is not null)Cache[kind]=texture;
        return texture;
    }
    // Retained for existing HUD initialization call sites. No asynchronous
    // rendering, viewport allocation, or per-frame GPU readback.
    internal static Task<bool> Bake(Node host,IReadOnlyDictionary<ResourceKind,Texture2D?> icons)
    {
        if(DisplayServer.GetName()=="headless")return Task.FromResult(true);
        bool valid=true;
        foreach(var definition in InventoryResources.All)
            valid&=icons.TryGetValue(definition.Kind,out var icon)&&icon is not null;
        return Task.FromResult(valid);
    }
}
