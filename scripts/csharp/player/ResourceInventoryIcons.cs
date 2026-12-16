using Godot;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace PredatorIsle.Player;

/// <summary>
/// Dedicated artist-authored resource illustrations, independent of dropped
/// meshes. Godot imports each transparent SVG once and caches the Texture2D.
/// Every inventory, hotbar and preview consumer shares the same texture.
/// </summary>
internal static class ResourceInventoryIcons
{
    internal const int Size=192;
    private static string Asset(ResourceKind kind)=>kind switch
    {
        ResourceKind.Wood=>"wood",
        ResourceKind.Stone=>"stone",
        ResourceKind.IronOre=>"iron_ore",
        ResourceKind.Iron=>"iron",
        ResourceKind.Fiber=>"fiber",
        ResourceKind.Rope=>"rope",
        ResourceKind.Leather=>"leather",
        _=>throw new ArgumentOutOfRangeException(nameof(kind),kind,"Unregistered item icon")
    };

    internal static Texture2D? Create(ResourceKind kind)
    {
        if(DisplayServer.GetName()=="headless")return null;
        return ResourceLoader.Load<Texture2D>("res://assets/ui/resource_icons/"+Asset(kind)+".svg")
            ?? throw new InvalidOperationException("Missing dedicated resource illustration: "+kind);
    }

    // Kept as an asynchronous-compatible entry point for the existing HUD.
    // There is no viewport, lighting scene, draw loop or generated 3D model.
    internal static Task<bool> Bake(Node host,IReadOnlyDictionary<ResourceKind,Texture2D?> icons)
    {
        if(DisplayServer.GetName()=="headless")return Task.FromResult(true);
        foreach(var resource in InventoryResources.All)
            if(!icons.TryGetValue(resource.Kind,out var texture)||texture is null)
                throw new InvalidOperationException("Missing imported icon: "+resource.Kind);
        return Task.FromResult(true);
    }
}
