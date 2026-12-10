using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using A=Godot.Collections.Array;

namespace PredatorIsle.Terrain;

/// <summary>Tracked Godot owner; releases private native holders before the container sweep.</summary>
internal sealed partial class TerrainSavedConfigurationOwner : RefCounted
{
    private readonly object gate=new();
    private readonly Dictionary<string,HeldGraph> slots=new(StringComparer.Ordinal);
    private bool released;
    internal int ReleaseCount{get;private set;}
    internal int SlotCount{get{lock(gate)return slots.Count;}}
    internal int RetainedReferences{get{lock(gate)return slots.Values.Sum(value=>value.Count);}}
    internal Resource[] RetainedResources{get{lock(gate)return slots.Values.SelectMany(value=>value.Resources).DistinctBy(value=>value.GetInstanceId()).ToArray();}}
    internal object SlotIdentity(string path){lock(gate)return slots[path];}
    internal static int RetainedBySlot(object slot)=>((HeldGraph)slot).Count;
    internal static bool SlotHasRoot(object slot)=>((HeldGraph)slot).Root is not null;

    internal Resource Acquire(string path)
    {
        if(!TerrainSavedConfiguration.IsFixed(path))throw new ArgumentOutOfRangeException(nameof(path),path,"Only fixed saved configuration paths may be retained.");
        lock(gate)
        {
            ObjectDisposedException.ThrowIf(released,this);
            if(slots.TryGetValue(path,out var ready))return ready.Root!;
        }
        // No owner lock is held across ResourceLoader. Nested default getters
        // can acquire other fixed slots without waiting for this load.
        var loaded=GD.Load<Resource>(path)??throw new InvalidOperationException("Saved configuration is missing: "+path);
        lock(gate)
        {
            ObjectDisposedException.ThrowIf(released,this);
            if(slots.TryGetValue(path,out var ready))return ready.Root!;
            ValidateSavedPath(path,loaded);
            var current=new HeldGraph(loaded);slots.Add(path,current);
            return loaded;
        }
    }

    internal void Refresh(string path,Resource source)
    {
        if(!TerrainSavedConfiguration.IsFixed(path))throw new ArgumentOutOfRangeException(nameof(path));
        ValidateSavedPath(path,source);
        lock(gate)
        {
            ObjectDisposedException.ThrowIf(released,this);
            // Replace can update a root in place. Always refresh its child
            // graph, retaining the successor before releasing the predecessor.
            var next=new HeldGraph(source);
            slots.Remove(path,out var previous);slots.Add(path,next);
            previous?.Dispose();
        }
    }
    private static void ValidateSavedPath(string path,Resource source)
    {
        if(source.ResourcePath!=path)
            throw new InvalidOperationException("Private snapshots or overrides cannot enter a fixed saved slot: "+path);
    }

    protected override void Dispose(bool disposing)
    {
        try
        {
            if(disposing)lock(gate)
            {
                if(!released)
                {
                    released=true;ReleaseCount++;
                    foreach(var graph in slots.Values)graph.Dispose();
                    slots.Clear();
                }
            }
        }
        finally{base.Dispose(disposing);}
    }

    private sealed class HeldGraph : IDisposable
    {
        private readonly A native=new();
        private readonly List<Resource> managed=new();
        private readonly HashSet<ulong> seen=new();
        private bool disposed;
        internal Resource? Root{get;private set;}
        internal int Count=>managed.Count;
        internal IEnumerable<Resource> Resources=>managed;
        internal HeldGraph(Resource root)
        {
            Root=root;
            try{Retain(root);}catch{Dispose();throw;}
        }
        private void Retain(Resource resource)
        {
            if(!seen.Add(resource.GetInstanceId()))return;
            managed.Add(resource);
            // Array.Add copies its argument. Dispose the owning Variant used
            // for that copy now, rather than retaining a second native ref
            // until the managed Variant disposer happens to be finalized.
            using(Variant reference=resource)native.Add(reference);
            // Only C# configuration fields lack native parent-child ownership.
            // Native textures/scripts/images are leaves: enumerating their
            // storage can create nonpersistent Image copies or GPU readbacks.
            if(resource.GetType().Assembly!=typeof(TerrainSavedConfigurationOwner).Assembly)return;
            using A properties=(A)resource.GetPropertyList();
            using Variant typeKey="type";
            using Variant usageKey="usage";
            using Variant nameKey="name";
            for(int i=0;i<properties.Count;i++)
            {
                using var raw=properties[i];
                using var property=raw.AsGodotDictionary();
                using var typeValue=property[typeKey];
                if(!TerrainResourceScope.CanContainResources((Variant.Type)typeValue.AsInt32()))continue;
                using var usageValue=property[usageKey];
                long usage=usageValue.AsInt64();
                if((usage&(long)PropertyUsageFlags.Storage)==0||
                    (usage&(long)PropertyUsageFlags.ResourceNotPersistent)!=0)continue;
                using var nameValue=property[nameKey];
                string name=nameValue.AsString();if(name=="script")continue;
                using var propertyName=new StringName(name);
                using var value=resource.Get(propertyName);Visit(value,0);
            }
        }
        private void Visit(Variant value,int depth)
        {
            if(depth>16)throw new InvalidOperationException("Saved configuration has excessive collection nesting.");
            switch(value.VariantType)
            {
                case Variant.Type.Object:
                    if(value.AsGodotObject() is Resource child)Retain(child);
                    break;
                case Variant.Type.Array:
                    using(var array=value.AsGodotArray())
                        VisitItems(array,depth);
                    break;
                case Variant.Type.Dictionary:
                    using(var dictionary=value.AsGodotDictionary())
                    using(var values=(A)dictionary.Values)
                        VisitItems(values,depth);
                    break;
            }
        }
        private void VisitItems(A items,int depth)
        {
            // The untyped indexer returns an owning Variant, not a borrowed
            // element. Keep it alive during recursive traversal and then release it.
            for(int i=0;i<items.Count;i++)
            {
                using var item=items[i];
                Visit(item,depth+1);
            }
        }
        public void Dispose()
        {
            if(disposed)return;disposed=true;
            // The tracked RefCounted owner runs in GodotObjects-first disposal,
            // before the global collection sweep. Array.Dispose itself is not
            // tracker-idempotent; no other owner or ALC handler calls it.
            try{native.Dispose();}
            finally{managed.Clear();seen.Clear();Root=null;}
        }
    }
}
