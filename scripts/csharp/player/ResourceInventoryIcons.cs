using Godot;
using System;

namespace PredatorIsle.Player;

/// <summary>Original transparent illustrations independent of world-drop meshes.
/// Imported textures are shared and cached by ResourceLoader across inventory,
/// crafting and hotbar. Future items register one artwork filename here.</summary>
internal static class ResourceInventoryIcons
{
    internal const int Size=192;
    internal static Texture2D? Create(ResourceKind kind)
    {
        if(kind==ResourceKind.None||DisplayServer.GetName()=="headless")return null;
        string id=kind switch
        {
            ResourceKind.Wood=>"wood",ResourceKind.Stone=>"stone",
            ResourceKind.IronOre=>"iron_ore",ResourceKind.Iron=>"iron",
            ResourceKind.Fiber=>"fiber",ResourceKind.Rope=>"rope",
            ResourceKind.Leather=>"leather",
            _=>throw new ArgumentOutOfRangeException(nameof(kind))
        };
        return GD.Load<Texture2D>("res://assets/ui/resource_icons/"+id+".svg");
    }
}
