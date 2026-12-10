using Godot;
using System;
using System.Collections.Generic;
using A=Godot.Collections.Array;

namespace PredatorIsle.Terrain;

/// <summary>
/// Retains the current configuration graph through native script-property reads.
/// The owner releases its references after consumers finish; borrowed resources
/// are never disposed by this scope.
/// </summary>
internal sealed class TerrainResourceScope : IDisposable
{
    // Managed fields alone do not keep a RefCounted script's native GC handle
    // strong. Keep both kinds of reference while workers share immutable data.
    private readonly Godot.Collections.Array native = new();
    private readonly List<Resource> managed = new();
    private readonly HashSet<ulong> seen = new();
    private bool disposed;
    internal int Count => managed.Count;

    // Numeric, string, vector and packed-array properties cannot retain a
    // Resource. Read their values only in the numerical settings snapshot,
    // not while constructing each ownership graph. Nil also covers Variant.
    internal static bool CanContainResources(Variant.Type type)=>type is
        Variant.Type.Nil or Variant.Type.Object or Variant.Type.Array or Variant.Type.Dictionary;

    internal T Retain<T>(T resource) where T : Resource
    {
        ObjectDisposedException.ThrowIf(disposed,this);
        if(!seen.Add(resource.GetInstanceId()))return resource;
        managed.Add(resource);
        // Keep only the native Array's reference, not the implicit owning
        // Variant created to add the Resource to that Array.
        using(Variant reference=resource)native.Add(reference);
        // Native rendering resources own their dependencies already. Walking
        // their storage properties can materialize temporary CPU Image views
        // (and GPU readbacks), which do not belong to a configuration graph.
        // Retain the actual texture/material, not those transient views.
        if(resource.GetType().Assembly!=typeof(TerrainResourceScope).Assembly&&
            resource is (Texture2D or TextureLayered or Texture3D or Image or Material or Shader or Script))return resource;
        using A properties=(A)resource.GetPropertyList();
        using Variant typeKey="type";
        using Variant usageKey="usage";
        using Variant nameKey="name";
        for(int i=0;i<properties.Count;i++)
        {
            using var raw=properties[i];
            using var property=raw.AsGodotDictionary();
            using var typeValue=property[typeKey];
            if(!CanContainResources((Variant.Type)typeValue.AsInt32()))continue;
            using var usageValue=property[usageKey];
            long usage=usageValue.AsInt64();
            if((usage&(long)PropertyUsageFlags.Storage)==0||
                (usage&(long)PropertyUsageFlags.ResourceNotPersistent)!=0)continue;
            using var nameValue=property[nameKey];
            string name=nameValue.AsString();
            if(name=="script")continue;
            using var propertyName=new StringName(name);
            using var value=resource.Get(propertyName);
            RetainValue(value,0);
        }
        return resource;
    }

    private void RetainValue(Variant value,int depth)
    {
        if(depth>16)throw new InvalidOperationException("Terrain configuration has excessive collection nesting.");
        switch(value.VariantType)
        {
            case Variant.Type.Object:
                if(value.AsGodotObject() is Resource child)Retain(child);
                break;
            case Variant.Type.Array:
                using(var array=value.AsGodotArray())
                    RetainItems(array,depth);
                break;
            case Variant.Type.Dictionary:
                using(var dictionary=value.AsGodotDictionary())
                using(var values=(A)dictionary.Values)
                    RetainItems(values,depth);
                break;
        }
    }

    private void RetainItems(A items,int depth)
    {
        for(int i=0;i<items.Count;i++)
        {
            using var item=items[i];
            RetainValue(item,depth+1);
        }
    }

    public void Dispose()
    {
        if(disposed)return;
        disposed=true;
        // Release native references while managed wrappers are still alive.
        native.Clear();native.Dispose();
        managed.Clear();seen.Clear();
    }
}
