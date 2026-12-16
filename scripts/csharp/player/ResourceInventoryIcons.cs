using Godot;
using System;
using System.Collections.Generic;

namespace PredatorIsle.Player;

/// <summary>
/// Dedicated inventory art is imported once as a texture asset. Item art never
/// depends on a dropped model, a scene viewport, or on the active renderer.
/// The same texture instance is reused across hotbar, inventory and pickups.
/// </summary>
internal static class ResourceInventoryIcons
{
    private const string Root="res://assets/ui/resource_icons/";
    private static readonly Dictionary<ResourceKind,Texture2D?> Cache=new();
    private static readonly IReadOnlyDictionary<ResourceKind,string> Names=new Dictionary<ResourceKind,string>
    {
        [ResourceKind.Wood]="wood",
        [ResourceKind.Stone]="stone",
        [ResourceKind.IronOre]="iron_ore",
        [ResourceKind.Iron]="iron",
        [ResourceKind.Fiber]="fiber",
        [ResourceKind.Rope]="rope",
        [ResourceKind.Leather]="leather"
    };
    internal static Texture2D? Create(ResourceKind kind)
    {
        if(kind==ResourceKind.None||DisplayServer.GetName()=="headless")return null;
        if(Cache.TryGetValue(kind,out var image))return image;
        if(!Names.TryGetValue(kind,out var name))return null;
        string path=Root+name+".png";
        image=ResourceLoader.Exists(path)?GD.Load<Texture2D>(path):null;
        Cache[kind]=image;
        if(image is null)GD.PushWarning("Missing dedicated inventory illustration: "+path);
        return image;
    }
    internal static bool AreAllAvailable()
    {
        if(DisplayServer.GetName()=="headless")return true;
        bool available=true;
        foreach(var definition in InventoryResources.All)
            available&=Create(definition.Kind) is not null;
        return available;
    }
}
