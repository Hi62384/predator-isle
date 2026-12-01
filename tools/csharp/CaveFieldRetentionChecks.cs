using Godot;
using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using PredatorIsle.Caves;
using D = Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

/// <summary>Disposal releases worker-local packed views while shared compiled
/// geometry and independently retained native values remain usable.</summary>
internal static class CaveFieldRetentionChecks
{
    internal static D Run(Action<bool,string> require)
    {
        var cache=new CaveCompiledFields();
        var surface=Callable.From<double,double,double>((x,z)=>200);
        using var original=new CaveField{height=surface,maximum_depth=-1000};
        using var survivor=new CaveField{maximum_depth=-1000};
        using var fresh=new CaveField{maximum_depth=-1000};
        // Keep the native object referenced while explicitly disposing its
        // managed owner. Predelete notification cannot supply this cleanup.
        using var nativeOwner=new Godot.Collections.Array();
        var center=new Vector3(-65,-160,-63);
        require(cache.Use(1,original,surface,()=>
            original.append_feature(center,center,new Vector2(125,85),2)),
            "Retention fixture could not compile its shared large cavern");
        require(cache.Use(1,survivor,surface,()=>throw new InvalidOperationException("Shared field unexpectedly recompiled")),
            "Retention fixture could not adopt cached geometry");

        var probes=Enumerable.Range(0,48).Select(i=>center+new Vector3(
            (i%8-4)*31,(i/8-2)*20,(i*7%9-4)*27)).ToArray();
        probes[0]=center+new Vector3(49,30,-40);
        probes[1]=center+new Vector3(150,30,0);
        var values=probes.Select(original.sample).ToArray();
        var normals=probes.Select(original.normal).ToArray();
        require(values.Any(value=>value<0)&&values.Any(value=>value>=0),
            "Retention probes did not cross the cavern boundary");

        string[] names={"begins","ends","directions","dimensions","span_squared","span_length",
            "arch_height","arch_center","arch_scale","endpoint_grades","kinds","styles",
            "bins","thermal_bins","_biome_fields"};
        var retained=new Variant[names.Length];
        var bytes=new byte[names.Length][];
        try
        {
            for(int i=0;i<names.Length;i++)
            {
                // Get() returns an independent native Variant reference. The
                // field's packed cache may retire without invalidating this value.
                retained[i]=original.Get(names[i]);
                bytes[i]=GD.VarToBytes(retained[i]);
            }
            int packedBefore=CacheCount(original,"_packed");
            int resolvedBefore=CacheCount(original,"resolvedBins");
            require(packedBefore==names.Length&&resolvedBefore>0,
                "Retention fixture did not populate packed and resolved-bin caches");
            nativeOwner.Add(original);
            original.Dispose();
            require(CacheCount(original,"_packed")==0&&CacheCount(original,"resolvedBins")==0,
                "Explicit field disposal retained worker-local native snapshots or resolved bins");
            original.Dispose();
            require(CacheCount(original,"_packed")==0&&nativeOwner.Count==1,
                "Repeated field disposal changed its retained native owner or recreated snapshots");
            nativeOwner.Clear();

            Verify(survivor,"surviving field");
            require(cache.Use(1,fresh,surface,()=>throw new InvalidOperationException("Disposed producer lost cached geometry")),
                "A fresh field could not adopt geometry after its producer was disposed");
            Verify(fresh,"fresh adoption");
            cache.Clear();
            GC.Collect();GC.WaitForPendingFinalizers();GC.Collect();
            Verify(survivor,"surviving field after eviction and collection");
            Verify(fresh,"fresh field after eviction and collection");
            for(int i=0;i<names.Length;i++)
                require(bytes[i].AsSpan().SequenceEqual(GD.VarToBytes(retained[i])),
                    "Disposing a packed-view owner invalidated retained native value "+names[i]);
            return new D{["packed_views_released"]=packedBefore,["resolved_bins_released"]=resolvedBefore,
                ["probe_positions"]=probes.Length,["survivor_phases"]=4,["cache_compiles"]=cache.Compiles,
                ["cache_hits"]=cache.Hits,["native_owner_retained_during_dispose"]=true,
                ["scope"]="Explicit and repeated field disposal, independent packed-value retention, shared compiled geometry adoption, cache eviction and forced collection."};
        }
        finally
        {
            foreach(var value in retained)value.Dispose();
            nativeOwner.Clear();cache.Clear();
        }

        void Verify(CaveField field,string phase)
        {
            for(int i=0;i<probes.Length;i++)
                require(field.sample(probes[i])==values[i]&&field.normal(probes[i])==normals[i],
                    "Field scalar or normal changed during "+phase);
            for(int i=0;i<names.Length;i++)
            {
                using var value=field.Get(names[i]);
                require(bytes[i].AsSpan().SequenceEqual(GD.VarToBytes(value)),
                    "Shared compiled payload changed during "+phase+": "+names[i]);
            }
        }
    }

    private static int CacheCount(CaveField field,string name)
    {
        var info=typeof(CaveField).GetField(name,BindingFlags.Instance|BindingFlags.NonPublic)
            ??throw new InvalidOperationException("Missing field-owned cache "+name);
        return (info.GetValue(field) as IDictionary)?.Count
            ??throw new InvalidOperationException("Unexpected field-owned cache type "+name);
    }
}
