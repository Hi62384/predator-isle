using Godot;
using System;
using System.Collections.Generic;
using System.Threading;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Caves;

/// <summary>Per-stream, source-scoped cache of immutable compiled regional
/// geometry. Every worker retains its own terrain callable, height memo,
/// portal surface limits, material payloads, and numerical mesher.</summary>
internal sealed class CaveCompiledFields
{
    internal const string BundleId="__live_compiled_field_id";
    private sealed class Entry
    {
        internal CaveField.CompiledGeometry? Geometry;
    }
    private readonly object sync=new();
    private readonly Dictionary<long,Entry> entries=new();
    private readonly Queue<long> order=new();
    private long serial,hits,compiles;
    internal long Hits=>Interlocked.Read(ref hits);
    internal long Compiles=>Interlocked.Read(ref compiles);
    internal int Count { get { lock(sync)return entries.Count; } }
    internal D Stamp(D bundle)
    {
        // Called only while the producer exclusively owns a new dictionary.
        bundle[BundleId]=Interlocked.Increment(ref serial);return bundle;
    }
    internal bool Use(long id,CaveField field,Callable surface,Func<bool> compile)
    {
        Entry entry;
        lock(sync)
        {
            if(!entries.TryGetValue(id,out entry!))
            {
                while(entries.Count>=4&&order.TryDequeue(out long oldest))entries.Remove(oldest);
                entries[id]=entry=new Entry();order.Enqueue(id);
            }
        }
        lock(entry)
        {
            if(entry.Geometry is not null)
            {
                field.AdoptGeometry(entry.Geometry,surface);
                Interlocked.Increment(ref hits);return true;
            }
            if(!compile())return false;
            entry.Geometry=field.ShareGeometry();
            Interlocked.Increment(ref compiles);return true;
        }
    }
    // Interest queries run on the main thread. Never wait for compilation or
    // compile an entire geological halo just to decide which scheduler to use.
    internal bool TryAdopt(long id,CaveField field,Callable surface)
    {
        Entry? entry;
        lock(sync)entries.TryGetValue(id,out entry);
        if(entry is null||!Monitor.TryEnter(entry))return false;
        try
        {
            if(entry.Geometry is null)return false;
            field.AdoptGeometry(entry.Geometry,surface);return true;
        }
        finally {Monitor.Exit(entry);}
    }
    internal void Clear(){lock(sync){entries.Clear();order.Clear();}}
}
