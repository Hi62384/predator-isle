using Godot;
using System;
using System.Collections.Generic;

namespace PredatorIsle.Checks;

/// <summary>Keeps a numerical fixture's resource graph alive through native property access.</summary>
internal sealed class TerrainBenchmarkResources : IDisposable
{
    // Native references also keep C# script-instance handles strong while a workload
    // allocates and collects. This is fixture setup, outside the measured region.
    private readonly Godot.Collections.Array<Resource> _resources = new();
    private readonly List<Resource> _managed = new();
    private readonly HashSet<ulong> _seen = new();
    private bool disposed;

    internal T Retain<T>(T resource) where T : Resource
    {
        ObjectDisposedException.ThrowIf(disposed,this);
        if (!_seen.Add(resource.GetInstanceId())) return resource;
        // Keep the managed wrappers as well as native references. Reloading a
        // cached custom Resource while its old weak wrapper is being finalized
        // can hit Godot's released-GC-handle race (godotengine/godot#83762).
        // The owner retains only the bounded source graph, never old workers.
        _managed.Add(resource);
        _resources.Add(resource);
        foreach (var property in resource.GetPropertyList())
        {
            if ((property["usage"].AsInt64()&(long)PropertyUsageFlags.Storage)==0) continue;
            string name = property["name"].AsString();
            if (name == "script") continue;
            RetainValue(resource.Get(name),0);
        }
        return resource;
    }

    private void RetainValue(Variant value,int depth)
    {
        if(depth>16)throw new InvalidOperationException("Fixture resource graph contains an excessive collection nesting depth.");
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
        disposed=true;_resources.Clear();_managed.Clear();_seen.Clear();
    }
}
