using Godot;
using System;
using System.Collections.Generic;
using System.Diagnostics.Tracing;
using System.Linq;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

/// <summary>Optional diagnostic instrumentation; never enabled by the live game.</summary>
internal sealed class TerrainGcEvents : EventListener
{
    private readonly object gate=new();
    private readonly List<(string Name,double Time,Dictionary<string,long> Values)> events=new();
    private readonly Dictionary<string,(long Samples,long Bytes)> allocations=new();
    private readonly Dictionary<string,(long Samples,long Bytes)> pinned=new();
    private DateTime epoch;
    private double initialTicks;
    private bool ready;
    private bool allocationTicks;
    private long dropped,errors;

    internal TerrainGcEvents(bool sampleAllocations=false)
    {
        allocationTicks=sampleAllocations;
        epoch=DateTime.UtcNow;initialTicks=Time.GetTicksMsec();ready=true;
        foreach(var source in EventSource.GetSources())OnEventSourceCreated(source);
    }

    protected override void OnEventSourceCreated(EventSource source)
    {
        if(ready&&source.Name=="Microsoft-Windows-DotNETRuntime")
            EnableEvents(source,allocationTicks?EventLevel.Verbose:EventLevel.Informational,(EventKeywords)1);
    }

    protected override void OnEventWritten(EventWrittenEventArgs data)
    {
        if(!ready)return;
        try
        {
            object? Get(string key)
            {
                if(data.PayloadNames is not {} names||data.Payload is not {} values)return null;
                for(int i=0;i<names.Count;i++)if(names[i]==key)return values[i];
                return null;
            }
            long Number(string key)=>Get(key) is {} value?Convert.ToInt64(value):0;
            lock(gate)
            {
                if(data.EventId is 10 or 33)
                {
                    string type=Get("TypeName")?.ToString()??"(unknown)";
                    var target=data.EventId==10?allocations:pinned;
                    if(target.Count>=4096&&!target.ContainsKey(type)){dropped++;return;}
                    long bytes=data.EventId==10?(Get("AllocationAmount64") is {} amount?Convert.ToInt64(amount):Number("AllocationAmount")):Number("ObjectSize");
                    var prior=target.GetValueOrDefault(type);target[type]=(prior.Samples+1,prior.Bytes+bytes);
                    return;
                }
                if(data.EventId is not (1 or 2 or 3 or 4 or 7 or 8 or 9 or 13 or 14))return;
                if(events.Count>=20000){dropped++;return;}
                var values=new Dictionary<string,long>();
                foreach(string name in new[]{"Count","Depth","Reason","Type","GenerationSize0","GenerationSize1",
                    "GenerationSize2","GenerationSize3","GenerationSize4","TotalPromotedSize0","TotalPromotedSize1",
                    "TotalPromotedSize2","TotalPromotedSize3","FinalizationPromotedSize","FinalizationPromotedCount",
                    "PinnedObjectCount","SinkBlockCount","GCHandleCount"})
                    if(Get(name) is {} value)values[name]=Convert.ToInt64(value);
                // Runtime GC events are buffered while execution is suspended.
                // The callback wall time is therefore not the event timestamp:
                // use EventWrittenEventArgs.TimeStamp, as documented by .NET.
                events.Add((data.EventName??data.EventId.ToString(),initialTicks+(data.TimeStamp-epoch).TotalMilliseconds,values));
            }
        }
        catch{System.Threading.Interlocked.Increment(ref errors);}
    }

    internal D Snapshot()
    {
        (string Name,double Time,Dictionary<string,long> Values)[] captured;
        KeyValuePair<string,(long Samples,long Bytes)>[] types,pins;
        lock(gate){captured=events.ToArray();types=allocations.ToArray();pins=pinned.ToArray();}
        var rows=new A();
        foreach(var item in captured)
        {
            var values=new D();foreach(var pair in item.Values)values[pair.Key]=pair.Value;
            rows.Add(new D{["event"]=item.Name,["ticks_ms"]=item.Time,["values"]=values});
        }
        A Counts(KeyValuePair<string,(long Samples,long Bytes)>[] source)
        {
            var result=new A();foreach(var pair in source.OrderByDescending(pair=>pair.Value.Bytes))
                result.Add(new D{["type"]=pair.Key,["samples"]=pair.Value.Samples,["bytes"]=pair.Value.Bytes});
            return result;
        }
        return new D{["runtime_events"]=rows,["allocation_tick_types"]=Counts(types),["pinned_types"]=Counts(pins),
            ["dropped_events"]=dropped,["decode_errors"]=errors,["events_observed"]=captured.Length,
            ["allocation_ticks_enabled"]=allocationTicks,
            ["scope"]="Diagnostic EventListener enabled only by gc-events or gc-allocation-events. Timestamps are native runtime event times. Verbose allocation sampling is opt-in because event delivery itself allocates. Allocation ticks sample roughly each100KB and attribute a tick to its triggering type; these are not exact allocations by type. This instrumentation has overhead and is excluded from final uninstrumented timing."};
    }
}
