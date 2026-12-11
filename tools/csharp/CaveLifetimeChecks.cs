using Godot;
using System;
using System.Diagnostics;
using System.Linq;
using PredatorIsle.Caves;
using PredatorIsle.Terrain;
using A = Godot.Collections.Array;
using D = Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

/// <summary>Repeated production workers, eviction and collection in one process.
/// The two immutable source asset graphs live for the fixture, as in the game;
/// previous workers and their generated fields are not retained.</summary>
internal static class CaveLifetimeChecks
{
    internal static D Run(Action<bool,string> require)
    {
        using var sources=new TerrainBenchmarkResources();
        var terrain=sources.Retain(GD.Load<Resource>("res://config/world/terrain_settings.tres"));
        var caves=sources.Retain(GD.Load<Resource>("res://config/caves/cave_settings.tres"));
        var counts=new A();var rows=new A();int measured=0,primaryAdmitted=0;
        for(int cycle=0;cycle<16;cycle++)
        {
            Exercise(cycle);
            // Intentional stress outside measured generation. This verifies
            // collection/reuse correctness; it is not a performance setting.
            GC.Collect();GC.WaitForPendingFinalizers();GC.Collect();
            long objects=(long)Performance.GetMonitor(Performance.Monitor.ObjectCount);
            counts.Add(objects);
            GD.Print($"CAVE_LIFETIME cycle={cycle} objects={objects} managed={GC.GetTotalMemory(false)}");
        }
        require(measured>8,"Lifetime fixture generated insufficient active geological regions");
        return new D{["cycles"]=16,["active_regions"]=measured,["primary_regions_admitted"]=primaryAdmitted,["native_object_counts_after_collection"]=counts,
            ["cases"]=rows,["managed_bytes_after_collection"]=GC.GetTotalMemory(false),
            ["working_set_bytes"]=Process.GetCurrentProcess().WorkingSet64,
            ["scope"]="One-process production worker disposal/recreation and active-field survival across forced collections. Source resources retained for fixture lifetime; no worker history retained. Collection timings are excluded from performance claims."};

        void Exercise(int cycle)
        {
            long seed=17+104729L*(cycle%8);var region=new Vector2I(cycle%3-1,cycle%5-2);
            using var work=new CaveWorkload();
            require(work.configure(terrain,caves,seed,0),"Lifetime worker configuration rejected");
            var map=work.BuildLocalMap(region);var data=map["regions"].AsGodotArray()[0].AsGodotDictionary();
            bool primary=data["valid"].AsBool();if(primary)primaryAdmitted++;
            var attempts=new A{new D{["region"]=region,["valid"]=data["valid"],["reason"]=data["reason"]}};
            // A lifetime check requires active objects to collect and retain.
            // The previous arbitrary world coordinates now include intentionally
            // rejected ocean regions. Preserve the original cohort's admission
            // evidence and exercise a bounded, fixed set of neighboring land
            // candidates, keeping the original >8 active-lifetime requirement.
            var start=region;
            for(int i=0;i<8&&!data["valid"].AsBool();i++)
            {
                region=start+new Vector2I(i%3-1,i/3-1);
                if(region==start)continue;
                map=work.BuildLocalMap(region);data=map["regions"].AsGodotArray()[0].AsGodotDictionary();
                attempts.Add(new D{["region"]=region,["valid"]=data["valid"],["reason"]=data["reason"]});
            }
            var record=new D{["cycle"]=cycle,["seed"]=seed,["region"]=region,["valid"]=data["valid"],
                ["primary_admitted"]=primary,["attempts"]=attempts};rows.Add(record);
            if(!data["valid"].AsBool())return;
            measured++;require(work.use_bundle(map),"Lifetime worker could not compile its generated region");
            var field=(PortalCaveField)work.field;field.include_surface_air=false;
            var probes=data["nodes"].AsGodotArray().Select(v=>v.AsGodotDictionary()["point"].AsVector3()+Vector3.Up*2).Take(24).ToArray();
            var values=probes.Select(field.sample).ToArray();
            GC.Collect();GC.WaitForPendingFinalizers();
            for(int i=0;i<probes.Length;i++)require(field.sample(probes[i])==values[i],"Active compiled field or terrain sampler changed after collection");
            require(GodotObject.IsInstanceValid(work.builder)&&GodotObject.IsInstanceValid(work.network)&&GodotObject.IsInstanceValid(work.field),
                "Collection invalidated an active worker dependency");
            require(work.configuration.Call("validation_errors").AsGodotArray().Count==0,"Collection lost a worker's biome/resource configuration");
            record["probes"]=probes.Length;
        }
    }
}
