using Godot;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using PredatorIsle.Caves;
using PredatorIsle.Terrain;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

/// <summary>One world, sixty-four consecutive real terrain regions, cache
/// eviction, return travel and a fresh worker visiting in reverse order.
/// Retains only fingerprints of old geometry, not old workers or maps.</summary>
internal static class CaveExplorationChecks
{
    private sealed record Witness(Vector2I Region,string MapHash,string FieldHash,
        Vector3I? MeshCell,string MeshHash);

    internal static D Run(Action<bool,string> require)
    {
        const long seed=73921;
        using var sources=new TerrainBenchmarkResources();
        var terrain=sources.Retain(GD.Load<Resource>("res://config/world/terrain_settings.tres"));
        var settings=sources.Retain(GD.Load<Resource>("res://config/caves/cave_settings.tres"));
        var compiled=new CaveCompiledFields();var discoveries=new CaveDiscoveryCache();
        using var work=NewWorker();using var peer=NewWorker();
        var witnesses=new List<Witness>();var rows=new A();var memory=new A();
        int valid=0,meshWitnesses=0,peakRegions=0,peakDiscoveries=0,peakCompiled=0;
        long peakDiscoveryBytes=0,peakFieldBytes=0;
        Vector2I first=new(-4,-4),last=default;
        for(int index=0;index<64;index++)
        {
            int z=index/8,x=index%8;
            // A fixed serpentine traversal, not a selection by cave quality.
            var cell=new Vector2I((z%2==0?x:7-x)-4,z-4);last=cell;
            var clock=Stopwatch.StartNew();var map=work.BuildLocalMap(cell);
            require(work.use_bundle(map),"Long exploration failed to compile "+cell);
            double milliseconds=clock.Elapsed.TotalMilliseconds;
            var region=map["regions"].AsGodotArray()[0].AsGodotDictionary();
            bool active=region["valid"].AsBool();if(active)valid++;
            string fieldHash=FieldHash((CaveField)work.field,region);
            long fieldBytes=((CaveField)work.field).numeric_bytes();
            long discoveryBytes=TerrainPayloadMemory.Estimate(map);
            discoveries.Add(cell,map,discoveryBytes);
            require(discoveries.TryGet(cell,out var cached)&&ReferenceEquals(map,cached),
                "Current actual-world discovery was not retained within the cache budget at "+cell);
            long hits=compiled.Hits;
            require(peer.use_bundle(cached),"Independent worker could not adopt actual-world compiled geometry");
            require(compiled.Hits==hits+1&&FieldHash((CaveField)peer.field,region)==fieldHash,
                "Worker scheduling/adoption changed actual-world scalar geometry at "+cell);
            Vector3I? meshCell=null;string meshHash="";
            if(active&&meshWitnesses<4)
            {
                var walking=region["nodes"].AsGodotArray().Select(v=>v.AsGodotDictionary())
                    .FirstOrDefault(n=>n.TryGetValue("walking_anchor",out var walk)&&walk.AsBool());
                if(walking is not null)
                {
                    meshCell=(Vector3I)((walking["point"].AsVector3()+Vector3.Up*.25f)/64).Floor();
                    meshHash=MeshHash(work,meshCell.Value);
                    require(meshHash.Length>0,"Actual-world exploration witness has no production mesh");meshWitnesses++;
                }
            }
            // Early witnesses are guaranteed to leave the region/discovery
            // caches; additional ones cover the middle of the journey.
            if(index<8||index%16==0||meshCell.HasValue)
                witnesses.Add(new Witness(cell,MapHash(map),fieldHash,meshCell,meshHash));
            require(work.network._regions.Count<=32&&peer.network._regions.Count<=32,
                "Long exploration exceeded the bounded regional cache");
            require(compiled.Count<=4&&discoveries.Count<=8&&discoveries.ResidentBytes<=discoveries.BudgetBytes,
                "Long exploration exceeded a compiled/discovery cache bound");
            require(work._water_cache.Count<=8,"Long exploration exceeded the water payload cache bound");
            peakRegions=Math.Max(peakRegions,work.network._regions.Count);
            peakDiscoveries=Math.Max(peakDiscoveries,discoveries.Count);peakCompiled=Math.Max(peakCompiled,compiled.Count);
            peakDiscoveryBytes=Math.Max(peakDiscoveryBytes,discoveries.ResidentBytes);
            peakFieldBytes=Math.Max(peakFieldBytes,fieldBytes);
            rows.Add(new D{["index"]=index,["region"]=cell,["valid"]=active,
                ["reason"]=region["reason"],["generation_and_compile_ms"]=milliseconds,
                ["field_numeric_bytes"]=fieldBytes,["discovery_numeric_bytes"]=discoveryBytes});
            if(index%8==7)
            {
                // Collection stress is outside generation timings. It must
                // never invalidate the currently shared immutable field.
                GC.Collect();GC.WaitForPendingFinalizers();GC.Collect();
                require(FieldHash((CaveField)work.field,region)==fieldHash&&
                    FieldHash((CaveField)peer.field,region)==fieldHash,
                    "Collection invalidated current/shared actual-world geometry");
                memory.Add(new D{["regions_visited"]=index+1,["managed_bytes"]=GC.GetTotalMemory(false),
                    ["working_set_bytes"]=Process.GetCurrentProcess().WorkingSet64,
                    ["native_objects"]=(long)Performance.GetMonitor(Performance.Monitor.ObjectCount)});
                GD.Print($"CAVE_EXPLORATION regions={index+1} active={valid} compiled={compiled.Count} discovery_bytes={discoveries.ResidentBytes}");
            }
        }
        require(valid>=16&&meshWitnesses==4,"Fixed exploration cohort did not exercise sufficient real caves and mesh witnesses");
        require(!work.network._regions.ContainsKey(first)&&!discoveries.TryGet(first,out _),
            "Long exploration never evicted its first region");
        require(work.network._regions.ContainsKey(last)&&discoveries.TryGet(last,out _),
            "Long exploration lost its newest region");
        // Return through already evicted regions with a warm worker, then
        // reconstruct them in opposite order in an independently configured
        // worker and empty compiled cache. Compare complete maps and selected
        // production mesh/material/collision/frontier payloads exactly.
        foreach(var witness in witnesses)Verify(work,witness,"return after eviction");
        using(var restarted=new CaveWorkload())
        {
            require(restarted.configure(terrain,settings,seed,0),"Restarted exploration worker configuration failed");
            foreach(var witness in witnesses.AsEnumerable().Reverse())Verify(restarted,witness,"fresh worker in reverse order");
        }
        compiled.Clear();discoveries.Clear();
        require(compiled.Count==0&&discoveries.Count==0&&discoveries.ResidentBytes==0,
            "World teardown retained discovery or compiled cache entries");
        return new D{["seed"]=seed,["scheduled_regions"]=64,["active_regions"]=valid,
            ["return_and_restart_witnesses"]=witnesses.Count,["complete_mesh_witnesses_per_pass"]=meshWitnesses,
            ["region_cache_peak"]=peakRegions,["compiled_cache_peak"]=peakCompiled,["discovery_cache_peak"]=peakDiscoveries,
            ["discovery_cache_peak_numeric_bytes"]=peakDiscoveryBytes,["field_peak_numeric_bytes"]=peakFieldBytes,
            ["memory_samples_after_collection"]=memory,["regions"]=rows,
            ["scope"]="Fixed 8x8 production-world traversal, bounded caches, exact map/scalar/payload equality after eviction and fresh-worker reverse discovery, and collection stress. No rendered flight or real-time frame-pacing claim."};

        CaveWorkload NewWorker()
        {
            var worker=new CaveWorkload{CompiledFields=compiled};
            require(worker.configure(terrain,settings,seed,0),"Long-exploration worker configuration failed");return worker;
        }
        void Verify(CaveWorkload worker,Witness witness,string phase)
        {
            var map=worker.BuildLocalMap(witness.Region);
            require(MapHash(map)==witness.MapHash,$"Actual-world map changed during {phase} at {witness.Region}");
            require(worker.use_bundle(map),$"Actual-world field failed during {phase} at {witness.Region}");
            var region=map["regions"].AsGodotArray()[0].AsGodotDictionary();
            require(FieldHash((CaveField)worker.field,region)==witness.FieldHash,
                $"Actual-world scalar geometry changed during {phase} at {witness.Region}");
            if(witness.MeshCell.HasValue)require(MeshHash(worker,witness.MeshCell.Value)==witness.MeshHash,
                $"Actual-world mesh/material/collision/frontier payload changed during {phase} at {witness.MeshCell}");
        }
    }

    private static string MapHash(D map)
    {
        using var canonical=map.Duplicate();canonical.Remove(CaveCompiledFields.BundleId);
        return Convert.ToHexString(SHA256.HashData(GD.VarToBytes(canonical)));
    }
    private static string MeshHash(CaveWorkload work,Vector3I cell)
    {
        var payload=work.build_cell(cell);
        return !payload.TryGetValue("arrays",out var arrays)||arrays.AsGodotArray().Count==0?"":
            Convert.ToHexString(SHA256.HashData(GD.VarToBytes(payload)));
    }
    private static string FieldHash(CaveField field,D region)
    {
        bool portal=field is PortalCaveField{include_surface_air:true};
        double cover=field.opening_rock_cover;field.opening_rock_cover=0;
        if(field is PortalCaveField p)p.include_surface_air=false;
        try
        {
            using var stream=new MemoryStream();using var writer=new BinaryWriter(stream);
            writer.Write(field.Begins.Count);writer.Write(field.numeric_bytes());
            if(region.TryGetValue("geological_volumes",out var raw))
            {
                var volumes=raw.AsGodotArray();int count=Math.Min(32,volumes.Count);
                for(int i=0;i<count;i++)
                {
                    var volume=volumes[i*volumes.Count/count].AsGodotDictionary();
                    var center=(volume["a"].AsVector3()+volume["b"].AsVector3())*.5f;
                    float radius=volume["radius"].AsSingle(),height=volume["height"].AsSingle();
                    foreach(var offset in new[]{Vector3.Zero,new Vector3(radius,.2f*height,0),
                        new Vector3(-.7f*radius,-height,.35f*radius)})
                        writer.Write(field.sample(center+offset));
                }
            }
            return Convert.ToHexString(SHA256.HashData(stream.ToArray()));
        }
        finally { field.opening_rock_cover=cover;if(field is PortalCaveField restored)restored.include_surface_air=portal; }
    }
}
