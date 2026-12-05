using Godot;
using System.Collections.Generic;
using PredatorIsle.Terrain;
using D=Godot.Collections.Dictionary;
namespace PredatorIsle.Caves;

/// <summary>Completed immutable discovery products, scoped to one stream's world/settings snapshot.</summary>
internal sealed class CaveDiscoveryCache
{
    private sealed record Entry(D Data,long Bytes,LinkedListNode<Vector2I> Order);
    private readonly Dictionary<Vector2I,Entry> entries=new();
    private readonly LinkedList<Vector2I> order=new();
    internal long ResidentBytes{get;private set;}
    internal int Count=>entries.Count;
    internal long Hits{get;private set;}
    internal long Misses{get;private set;}
    internal long BudgetBytes{get;}=16L*1024*1024;
    internal bool TryGet(Vector2I cell,out D data)
    {
        if(entries.TryGetValue(cell,out var entry)){order.Remove(entry.Order);order.AddLast(entry.Order);Hits++;data=entry.Data;return true;}Misses++;data=new D();return false;
    }
    internal void Add(Vector2I cell,D data,long bytes)
    {
        if(bytes<=0||bytes>BudgetBytes)return;
        if(entries.Remove(cell,out var old)){order.Remove(old.Order);ResidentBytes-=old.Bytes;}
        while((entries.Count>=8||ResidentBytes+bytes>BudgetBytes)&&order.First is not null){var key=order.First.Value;order.RemoveFirst();ResidentBytes-=entries[key].Bytes;entries.Remove(key);}
        entries[cell]=new Entry(data,bytes,order.AddLast(cell));ResidentBytes+=bytes;
    }
    internal void Clear(){entries.Clear();order.Clear();ResidentBytes=0;}
}

/// <summary>Completed regional graphs reused by overlapping discovery halos.
/// A cache belongs to one stream and its immutable world/settings snapshot.</summary>
internal sealed class CaveRegionProductCache
{
    private sealed record Entry(D Data,long Bytes,LinkedListNode<Vector2I> Order);
    private readonly Dictionary<Vector2I,Entry> entries=new();
    private readonly LinkedList<Vector2I> order=new();
    internal const int MaximumRegions=32;
    internal const long BudgetBytes=16L*1024*1024;
    internal long ResidentBytes {get;private set;}
    internal int Count=>entries.Count;
    internal long Hits {get;private set;}
    internal bool Contains(Vector2I key)=>entries.ContainsKey(key);
    internal bool TryGet(Vector2I key,out D data)
    {
        if(entries.TryGetValue(key,out var found))
        {order.Remove(found.Order);order.AddLast(found.Order);Hits++;data=found.Data;return true;}
        data=new D();return false;
    }
    internal void Add(Vector2I key,D data)=>Add(key,data,TerrainPayloadMemory.Estimate(data));
    internal void Add(Vector2I key,D data,long bytes)
    {
        if(entries.ContainsKey(key))return;
        if(!data.TryGetValue("id",out var id)||id.AsVector2I()!=key)return;
        if(bytes<=0||bytes>BudgetBytes)return;
        while((entries.Count>=MaximumRegions||ResidentBytes+bytes>BudgetBytes)&&order.First is not null)
        {
            var oldest=order.First.Value;order.RemoveFirst();ResidentBytes-=entries[oldest].Bytes;entries.Remove(oldest);
        }
        entries.Add(key,new Entry(data,bytes,order.AddLast(key)));ResidentBytes+=bytes;
    }
    internal void Clear(){entries.Clear();order.Clear();ResidentBytes=0;}
}
