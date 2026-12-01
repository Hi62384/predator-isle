using Godot;
using System;
using System.Collections.Generic;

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

    internal T Retain<T>(T resource) where T : Resource
    {
        ObjectDisposedException.ThrowIf(disposed,this);
        if(!seen.Add(resource.GetInstanceId()))return resource;
        managed.Add(resource);
        native.Add(resource);
        foreach(var property in resource.GetPropertyList())
        {
            if((property["usage"].AsInt64()&(long)PropertyUsageFlags.Storage)==0)continue;
            string name=property["name"].AsString();
            if(name=="script")continue;
            RetainValue(resource.Get(name),0);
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
                foreach(var item in value.AsGodotArray())RetainValue(item,depth+1);
                break;
            case Variant.Type.Dictionary:
                foreach(var item in value.AsGodotDictionary().Values)RetainValue(item,depth+1);
                break;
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
