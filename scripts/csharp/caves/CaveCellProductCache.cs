using Godot;
using System;
using System.Collections.Generic;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Caves;

/// <summary>Immutable completed numerical products, scoped to the exact compiled field and bounded by bytes and count.</summary>
internal sealed class CaveCellProductCache
{
    private readonly record struct Key(long Scope,Vector3I Cell);
    private sealed record Entry(D Product,long Bytes,LinkedListNode<Key> Order);
    private readonly Dictionary<Key,Entry> entries=new();
    private readonly LinkedList<Key> lru=new();
    internal long BudgetBytes {get;}
    internal int MaximumEntries {get;}
    internal long ResidentBytes {get;private set;}
    internal long Hits {get;private set;}
    internal long Misses {get;private set;}
    internal long Evictions {get;private set;}
    internal int Count=>entries.Count;

    internal CaveCellProductCache(long budgetBytes=64L*1024*1024,int maximumEntries=96)
    {
        if(budgetBytes<1||maximumEntries<1)throw new ArgumentOutOfRangeException(nameof(budgetBytes));
        BudgetBytes=budgetBytes;MaximumEntries=maximumEntries;
    }
    internal bool TryGet(long scope,Vector3I cell,out D product)
    {
        if(scope>=0&&entries.TryGetValue(new(scope,cell),out var entry))
        {
            lru.Remove(entry.Order);lru.AddLast(entry.Order);Hits++;
            product=entry.Product;return true;
        }
        Misses++;product=new();return false;
    }
    internal void Add(long scope,Vector3I cell,D product,long bytes)
    {
        if(scope<0||bytes<=0||bytes>BudgetBytes||!product.TryGetValue("valid",out var valid)||!valid.AsBool())return;
        var key=new Key(scope,cell);
        if(entries.Remove(key,out var old)){lru.Remove(old.Order);ResidentBytes-=old.Bytes;}
        while((entries.Count>=MaximumEntries||ResidentBytes+bytes>BudgetBytes)&&lru.First is {} first)
        {
            var retired=entries[first.Value];entries.Remove(first.Value);lru.RemoveFirst();ResidentBytes-=retired.Bytes;Evictions++;
        }
        // Neither this cache nor a publisher mutates the mesh products. A
        // retained native packed array is shared, never serialized on a frame.
        entries[key]=new(product,bytes,lru.AddLast(key));ResidentBytes+=bytes;
    }
    internal D Diagnostics()=>new(){["entries"]=Count,["bytes"]=ResidentBytes,["budget_bytes"]=BudgetBytes,
        ["hits"]=Hits,["misses"]=Misses,["evictions"]=Evictions};
    internal void Clear(){entries.Clear();lru.Clear();ResidentBytes=0;}
}
