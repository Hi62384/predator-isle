using Godot;
using System;
using System.Linq;
using PredatorIsle.Caves;
using PredatorIsle.Terrain;
using D=Godot.Collections.Dictionary;
namespace PredatorIsle.Checks;
internal static class CaveDiscoveryChecks
{
    internal static void ProfileProductionRegions(Action<bool,string> require)
    {
        var terrain=GD.Load<Resource>("res://config/world/terrain_settings.tres");
        var caves=GD.Load<Resource>("res://config/caves/cave_settings.tres");
        using var work=new CaveWorkload();
        require(work.configure(terrain,caves,73921,0),"Region profiling fixture failed configuration");
        var center=new Vector2I(-4,0);
        for(int z=-1;z<=1;z++)for(int x=-1;x<=1;x++)
        {
            var key=center+new Vector2I(x,z);var clock=System.Diagnostics.Stopwatch.StartNew();
            if(OS.GetCmdlineUserArgs().Contains("profile-slow-cave-region")&&key!=new Vector2I(-5,1))continue;
            var region=work.network.region(key);clock.Stop();
            GD.Print("CAVE_REGION_PROFILE "+Json.Stringify(new Godot.Collections.Dictionary
            {
                ["region"]=key,["elapsed_ms"]=clock.Elapsed.TotalMilliseconds,
                ["valid"]=region["valid"],["profile"]=work.network.LastGenerationProfile,
                ["sha256"]=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(GD.VarToBytes(region)))
            }));
        }
    }

    internal static void ProductionEntrancePartParity(Action<bool,string> require)
    {
        var terrain=GD.Load<Resource>("res://config/world/terrain_settings.tres");
        var caves=GD.Load<Resource>("res://config/caves/cave_settings.tres");
        using var reference=new CaveWorkload{IndexLiveMeshes=true};
        require(reference.configure(terrain,caves,73921,0),"Entrance parity configuration failed");
        var map=reference.discover(new Vector2I(-4,0));
        var mouth=map["entrances"].AsGodotArray().Select(v=>v.AsGodotDictionary())
            .OrderBy(v=>v["point"].AsVector3().DistanceSquaredTo(new Vector3(-5768,35,485))).First();
        var columns=CaveWorkload.FootprintColumns(mouth,map["regions"].AsGodotArray());
        require(columns.Count>1&&columns.Count<=64,"Entrance parity fixture needs multiple bounded columns");
        var clock=System.Diagnostics.Stopwatch.StartNew();
        var expected=reference.BuildEntranceSurface(map,columns);
        double serialMs=clock.Elapsed.TotalMilliseconds;
        require(expected["valid"].AsBool(),"Serial entrance extraction failed");
        var subset=new Godot.Collections.Dictionary();
        foreach(var key in columns.Keys.Take(Math.Max(1,columns.Count/2)))subset[key]=true;
        var partial=reference.BuildEntranceSurfacePart(map,columns,subset,true);
        require(partial["valid"].AsBool(),"Append subset extraction failed");
        var fullCells=expected["cells"].AsGodotArray().Select(v=>v.AsGodotDictionary())
            .Where(cell=>{var key=cell["key"].AsVector3I();return subset.ContainsKey(new Vector2I(key.X,key.Z));})
            .ToDictionary(cell=>cell["key"].AsVector3I());
        var partialCells=partial["cells"].AsGodotArray().Select(v=>v.AsGodotDictionary()).ToArray();
        require(partialCells.Length==fullCells.Count&&partialCells.All(cell=>
            fullCells.TryGetValue(cell["key"].AsVector3I(),out var full)&&GD.VarToBytes(full).SequenceEqual(GD.VarToBytes(cell))),
            "Append subset changed or regenerated entrance geometry outside its owned columns");
        // The live canonical path does not need a duplicate canonical
        // ground cut: compare one complete production column against the
        // serial oracle, preserving its geometry, water and frontier data.
        var singleColumn=subset.Keys.First().AsVector2I();
        var liveColumn=reference.BuildEntranceSurfacePart(map,columns,new D{[singleColumn]=true},false);
        var oracleColumn=fullCells.Values.Where(cell=>{var key=cell["key"].AsVector3I();
            return key.X==singleColumn.X&&key.Z==singleColumn.Y;}).ToDictionary(cell=>cell["key"].AsVector3I());
        require(liveColumn["valid"].AsBool()&&liveColumn["ground"].AsGodotDictionary().Count==0&&
            liveColumn["cells"].AsGodotArray().Count==oracleColumn.Count&&oracleColumn.Count>0&&
            liveColumn["cells"].AsGodotArray().All(raw=>{var cell=raw.AsGodotDictionary();return
                oracleColumn.TryGetValue(cell["key"].AsVector3I(),out var originalCell)&&
                GD.VarToBytes(originalCell).SequenceEqual(GD.VarToBytes(cell));}),
            "Independent live extraction changed geometry while omitting redundant canonical ground clipping.");
        if(OS.GetCmdlineUserArgs().Contains("local-entrance-probe"))
        {
            var mouthPoint=mouth["point"].AsVector3();
            var closest=columns.Keys.Select(value=>value.AsVector2I())
                .OrderBy(value=>((Vector2)value*64+Vector2.One*32-new Vector2(mouthPoint.X,mouthPoint.Z)).LengthSquared()).First();
            var localColumns=new D{[closest]=true};
            var local=reference.BuildEntranceSurface(map,localColumns);
            var expectedLocal=expected["cells"].AsGodotArray().Select(value=>value.AsGodotDictionary())
                .Where(value=>{var key=value["key"].AsVector3I();return key.X==closest.X&&key.Z==closest.Y;})
                .ToDictionary(value=>value["key"].AsVector3I());
            var localCells=local.TryGetValue("cells",out var values)?values.AsGodotArray().Select(value=>value.AsGodotDictionary()).ToArray():Array.Empty<D>();
            int exact=localCells.Count(value=>expectedLocal.TryGetValue(value["key"].AsVector3I(),out var full)&&
                GD.VarToBytes(full).SequenceEqual(GD.VarToBytes(value)));
            GD.Print($"LOCAL_ENTRANCE_PROBE column={closest} valid={local.TryGetValue("valid",out var valid)&&valid.AsBool()} local_cells={localCells.Length} full_cells={expectedLocal.Count} identical_cells={exact}");
        }
        using var batch=new SurfaceBatch();
        var batchRequest=new Godot.Collections.Dictionary{["columns"]=columns,["source_columns"]=columns.Duplicate(),["bundle"]=map};
        if(OS.GetCmdlineUserArgs().Contains("eight-entrance-parts"))
        {
            batchRequest["max_parts"]=8;
            // Exercise the production proximity ordering against the serial
            // geometry and water-mask oracle, not only the legacy ordering.
            batchRequest["focus"]=new Vector3(-5768,35,485);
        }
        require(batch.configure(1,1,batchRequest),"Entrance batch rejected fixture");
        var parts=new Godot.Collections.Dictionary[batch.groups.Count];
        var workers=new CaveWorkload[parts.Length];
        var results=new Godot.Collections.Dictionary[parts.Length];
        try
        {
            for(int i=0;i<parts.Length;i++)
            {
                parts[i]=batch.take();workers[i]=new CaveWorkload{IndexLiveMeshes=true};
                require(workers[i].configure(terrain,caves,73921,0),"Entrance part worker configuration failed");
            }
            clock.Restart();
            var sharedParents=new CaveEntranceParentSnapshot();
            System.Threading.Tasks.Parallel.For(0,parts.Length,i=>
                results[i]=workers[i].BuildEntranceSurfacePart(map,columns,parts[i]["columns"].AsGodotDictionary(),i==0,sharedParents));
            double parallelMs=clock.Elapsed.TotalMilliseconds;
            var expectedOcean=expected["ocean_ground_columns"].AsGodotDictionary();
            var receivedOcean=new Godot.Collections.Dictionary();
            foreach(var part in results)
                foreach(var entry in part["ocean_ground_columns"].AsGodotDictionary())
                {
                    require(!receivedOcean.ContainsKey(entry.Key),"Two entrance jobs produced the same ocean column.");
                    receivedOcean[entry.Key]=entry.Value;
                }
            require(receivedOcean.Count==columns.Count&&expectedOcean.Count==columns.Count,
                "Entrance workers omitted ocean exclusion samples for owned columns.");
            foreach(var key in columns.Keys)
                require(receivedOcean.ContainsKey(key)&&expectedOcean[key].AsFloat32Array().SequenceEqual(receivedOcean[key].AsFloat32Array()),
                    "Parallel entrance ocean samples differ from the canonical serial extraction.");
            // Consume real production products out of order. Before the
            // complete batch can assemble, each ready column must preserve
            // its measured vertical interval and byte-exact geometry.
            var fullByColumn=expected["cells"].AsGodotArray().Select(raw=>raw.AsGodotDictionary())
                .GroupBy(cell=>{var key=cell["key"].AsVector3I();return new Vector2I(key.X,key.Z);})
                .ToDictionary(group=>group.Key,group=>group.ToDictionary(cell=>cell["key"].AsVector3I()));
            int verifiedSections=0;
            for(int i=parts.Length-1;i>=0;i--)
            {
                require(batch.accept(1,1,i,results[i]),"Canonical entrance part failed or changed ownership");
                if(batch.ExtractionComplete)continue;
                foreach(var column in parts[i]["columns"].AsGodotDictionary().Keys)
                {
                    var key=column.AsVector2I();var full=fullByColumn[key];
                    // A complete void column is not a candidate for a terrain
                    // cut. Check only columns with actual replacement geometry.
                    if(!full.Values.Any(cell=>cell["groups"].AsGodotDictionary().Count>0))continue;
                    require(batch.TrySection(new D{[key]=true},out var section)&&section.Count==full.Count&&
                        section.All(raw=>{var cell=raw.AsGodotDictionary();return full.TryGetValue(cell["key"].AsVector3I(),out var originalCell)&&
                            GD.VarToBytes(originalCell).SequenceEqual(GD.VarToBytes(cell));}),
                        "Ready production column could not be consumed independently with exact geometry: "+key);
                    verifiedSections++;
                }
            }
            require(verifiedSections>0,"Production parity did not exercise an independently ready column.");
            var actual=batch.assemble();require(actual["valid"].AsBool(),"Canonical entrance batch failed assembly");
            var original=expected["cells"].AsGodotArray().Select(v=>v.AsGodotDictionary()).ToDictionary(v=>v["key"].AsVector3I());
            var combined=actual["cells"].AsGodotArray().Select(v=>v.AsGodotDictionary()).ToDictionary(v=>v["key"].AsVector3I());
            require(original.Count==combined.Count,"Canonical entrance part count differs from serial extraction");
            foreach(var pair in original)
                require(combined.TryGetValue(pair.Key,out var value)&&GD.VarToBytes(pair.Value).SequenceEqual(GD.VarToBytes(value)),
                    "Canonical entrance part differs at "+pair.Key);
            require(GD.VarToBytes(expected["ground"]).SequenceEqual(GD.VarToBytes(actual["ground"])),
                "Canonical entrance part ground differs from serial extraction");
            GD.Print($"ENTRANCE_PART_PARITY columns={columns.Count} parts={parts.Length} cells={original.Count} serial_ms={serialMs:F1} parallel_ms={parallelMs:F1}");
        }
        finally { foreach(var worker in workers)worker?.Dispose(); }
    }

    internal static void ProductionImportParity(Action<bool,string> require)
    {
        var terrain=GD.Load<Resource>("res://config/world/terrain_settings.tres");
        var caves=GD.Load<Resource>("res://config/caves/cave_settings.tres");
        var args=OS.GetCmdlineUserArgs();
        var seedArg=args.FirstOrDefault(value=>value.StartsWith("production-seed=",StringComparison.Ordinal));
        var regionArg=args.FirstOrDefault(value=>value.StartsWith("production-region=",StringComparison.Ordinal));
        long seed=seedArg is null?73921:long.Parse(seedArg.Substring("production-seed=".Length),System.Globalization.CultureInfo.InvariantCulture);
        Vector2I cell=new(-4,0);
        if(regionArg is not null)
        {
            var parts=regionArg.Substring("production-region=".Length).Split(',');
            if(parts.Length!=2)throw new ArgumentException("production-region must contain x,z");
            cell=new Vector2I(int.Parse(parts[0],System.Globalization.CultureInfo.InvariantCulture),
                int.Parse(parts[1],System.Globalization.CultureInfo.InvariantCulture));
        }
        using var reference=new CaveWorkload();using var imported=new CaveWorkload();
        require(reference.configure(terrain,caves,seed,0)&&imported.configure(terrain,caves,seed,0),
            "Production cave discovery fixture failed configuration");
        var expected=reference.discover(cell);
        require(!expected.ContainsKey("error"),"Reference production cave bundle failed");
        for(int z=1;z>=-1;z--)for(int x=1;x>=-1;x--)
        {
            var key=cell+new Vector2I(x,z);using var worker=new CaveWorkload();
            require(worker.configure(terrain,caves,seed,0),"Production cave region worker failed configuration");
            var result=worker.network.region(key);
            require(imported.network.ImportCompletedRegion(key,result),"Production cave region import failed");
        }
        var actual=imported.discover(cell);
        require(!actual.ContainsKey("error")&&GD.VarToBytes(expected).SequenceEqual(GD.VarToBytes(actual)),
            "Independent production cave regions changed the canonical bundle");
        // Match the live streamer's concurrent producers as well as its
        // out-of-order import. Separate workers own their mutable networks;
        // only completed products cross to the coordinator.
        var workers=new CaveWorkload[9];var products=new Godot.Collections.Dictionary[9];
        try
        {
            for(int i=0;i<workers.Length;i++)
            {
                workers[i]=new CaveWorkload();
                require(workers[i].configure(terrain,caves,seed,0),"Concurrent cave worker failed configuration");
            }
            System.Threading.Tasks.Parallel.For(0,workers.Length,
                new System.Threading.Tasks.ParallelOptions{MaxDegreeOfParallelism=3},i=>
                {
                    var key=cell+new Vector2I(i%3-1,i/3-1);
                    products[i]=workers[i].network.region(key);
                });
            using var concurrent=new CaveWorkload();
            require(concurrent.configure(terrain,caves,seed,0),"Concurrent cave coordinator failed configuration");
            for(int i=products.Length-1;i>=0;i--)
            {
                var key=cell+new Vector2I(i%3-1,i/3-1);
                require(concurrent.network.ImportCompletedRegion(key,products[i]),"Concurrent cave region import failed");
            }
            var concurrentResult=concurrent.discover(cell);
            require(!concurrentResult.ContainsKey("error")&&GD.VarToBytes(expected).SequenceEqual(GD.VarToBytes(concurrentResult)),
                "Concurrent regional preparation changed the canonical cave bundle");
            GD.Print($"CAVE_PRODUCTION_PARITY seed={seed} region={cell} concurrent_regions={workers.Length}");
        }
        finally
        {
            foreach(var worker in workers)worker?.Dispose();
        }
    }

    internal static void Run(Action<bool,string> require)
    {
        var portalCells=new Godot.Collections.Array
        {
            new Godot.Collections.Dictionary{["key"]=new Vector3I(0,0,0),["frontiers"]=new Godot.Collections.Dictionary{[2]=true}},
            new Godot.Collections.Dictionary{["key"]=new Vector3I(0,-1,0),["frontiers"]=new Godot.Collections.Dictionary{[2]=true}},
            new Godot.Collections.Dictionary{["key"]=new Vector3I(5,0,0),["frontiers"]=new Godot.Collections.Dictionary{[2]=true}},
            new Godot.Collections.Dictionary{["key"]=new Vector3I(1,0,0),["frontiers"]=new Godot.Collections.Dictionary()}
        };
        var neighbors=CaveStreamer.EntranceInteriorPriority(portalCells,new Vector3(20,100,20));
        require(neighbors.Count==1&&neighbors.Contains(new Vector3I(0,-2,0)),
            "Entrance preloading failed to prioritize only nearby, uncovered downward frontier cells");
        using var ground=new CaveDiscoveryFixture();
        // These fixture workers borrow an immutable configuration. Keep its
        // entire native/managed graph alive through all serial/imported
        // cohorts rather than repeatedly duplicating unanchored script
        // resources under heavy allocation/finalizer pressure.
        using var configurationScope=new TerrainResourceScope();
        var saved=configurationScope.Retain(TerrainSavedConfiguration.Load<SharedCaveSettings>("res://config/caves/cave_settings.tres"));
        var config=configurationScope.Retain((SharedCaveSettings)saved.DuplicateDeep(Resource.DeepDuplicateMode.All));
        var registry=config.biome_regions??throw new InvalidOperationException("Discovery fixture lost its duplicated cave registry");
        require(!ReferenceEquals(registry,saved.biome_regions),"Discovery fixture must not modify the saved biome registry");
        registry.Set("enabled",false);
        CaveWorkload Make()
        {
            var network=new CaveNetwork{activity=1};network.configure(new Callable(ground,"_get_height"),new Callable(ground,"water"),17);
            return new CaveWorkload{builder=ground,configuration=config,network=network,field=new PortalCaveField()};
        }
        using var reference=Make();using var incremental=Make();reference.network.TrackRegionPayloadBytes=true;
        var cell=new Vector2I(-1,1);var expected=reference.discover(cell);var actual=new Godot.Collections.Dictionary();int steps=0,regions=0;
        do
        {
            actual=incremental.discover_step(cell);steps++;
            if(actual.ContainsKey("discovery_pending"))
            {
                int next=actual["regions_ready"].AsInt32();require(next>=regions&&next-regions<=1,"Incremental cave discovery skipped or combined region work");regions=next;
                require(!actual.ContainsKey("regions")&&!actual.ContainsKey("cells"),"Partial cave discovery was exposed as a complete solid-ground proof");
            }
            require(!actual.ContainsKey("error")&&steps<1024,"Incremental cave discovery failed to finish its bounded graph");
        }while(actual.ContainsKey("discovery_pending")&&steps<1024);
        require(GD.VarToBytes(expected).SequenceEqual(GD.VarToBytes(actual)),
            "Single-operation discovery changed canonical serialization order");
        foreach(bool live in new[]{false,true})
        foreach(int completed in new[]{0,1,8})
            require(CaveWorkload.DiscoveryRegionBudget(live,completed,25)==(live&&completed==0?0:25),
                "Cold-center worker lease changed the bounded halo budget.");
        // A bounded batch must produce the exact original graph and never
        // publish a partial bundle, regardless of where the budget yields.
        using var batched=Make();
        var batchedResult=new Godot.Collections.Dictionary();int batchCount=0;
        do
        {
            batchedResult=batched.discover_step(cell,8,100);batchCount++;
            require(!batchedResult.ContainsKey("error")&&batchCount<1024,
                "Batched cave discovery failed to finish");
            if(batchedResult.ContainsKey("discovery_pending"))
                require(!batchedResult.ContainsKey("cells")&&!batchedResult.ContainsKey("regions"),
                    "Partial batched cave discovery exposed an incomplete network");
        }while(batchedResult.ContainsKey("discovery_pending")&&batchCount<1024);
        require(GD.VarToBytes(expected).SequenceEqual(GD.VarToBytes(batchedResult)),
            "Bounded batches changed the cave graph, entrance exposure or compiled cells");
        // The coordinator must wait for a region already owned by another
        // worker instead of spending another worker on the identical graph.
        using(var coordinated=Make())using(var producer=Make())
        {
            var first=cell; // Center-first acquisition; canonical output remains row-major.
            var waiting=coordinated.DiscoverStep(cell,16,100,new System.Collections.Generic.HashSet<Vector2I>{first});
            require(waiting.ContainsKey("awaiting_region")&&waiting["awaiting_region"].AsVector2I()==first&&
                !coordinated.network._regions.ContainsKey(first),"Coordinator duplicated an in-flight region");
            require(coordinated.network.ImportCompletedRegion(first,producer.network.region(first)),
                "Could not import a completed in-flight region");
            Godot.Collections.Dictionary finished;
            do { finished=coordinated.DiscoverStep(cell,16,100,new System.Collections.Generic.HashSet<Vector2I>{first}); }
            while(finished.ContainsKey("discovery_pending"));
            require(GD.VarToBytes(expected).SequenceEqual(GD.VarToBytes(finished)),
                "Coordinated regional work changed the canonical cave bundle");
        }
        // Regions independently generated on separate configured workers are
        // imported out of order but consumed by the canonical coordinator.
        using var imported=Make();
        for(int z=1;z>=-1;z--)for(int x=1;x>=-1;x--)
        {
            var key=cell+new Vector2I(x,z);using var producer=Make();
            var region=producer.network.region(key);
            require(imported.network.ImportCompletedRegion(key,region),"Independent cave region import failed");
        }
        var importedResult=new Godot.Collections.Dictionary();int importedSteps=0;
        do
        {
            importedResult=imported.discover_step(cell,8,100);
            require(!importedResult.ContainsKey("error")&&++importedSteps<1024,"Imported discovery failed");
        }while(importedResult.ContainsKey("discovery_pending"));
        require(GD.VarToBytes(expected).SequenceEqual(GD.VarToBytes(importedResult)),
            "Out-of-order regional preparation changed the canonical cave bundle");
        // Adjacent scope halos overlap by six regions. Transfer only complete
        // products into a different worker and compare the full next bundle
        // with a fresh, serially generated reference.
        var regionalCache=new CaveRegionProductCache();
        foreach(var entry in reference.network._regions)
            regionalCache.Add(entry.Key.AsVector2I(),entry.Value.AsGodotDictionary());
        using(var moved=Make())using(var fresh=Make())
        {
            var next=cell+Vector2I.Right;int reusedRegions=0;
            for(int z=-1;z<=1;z++)for(int x=-1;x<=1;x++)
            {
                var key=next+new Vector2I(x,z);
                if(regionalCache.TryGet(key,out var region)&&moved.network.ImportCompletedRegion(key,region))reusedRegions++;
            }
            var freshBundle=fresh.discover(next);var movedBundle=moved.discover(next);
            require(reusedRegions==6&&regionalCache.Hits>=6&&
                GD.VarToBytes(freshBundle).SequenceEqual(GD.VarToBytes(movedBundle)),
                "Moving between neighboring discovery scopes lost or changed completed regional products");
        }
        var boundedRegions=new CaveRegionProductCache();
        for(int i=0;i<40;i++)
        {
            var key=new Vector2I(i,0);
            boundedRegions.Add(key,new Godot.Collections.Dictionary{["id"]=key,["payload"]=new byte[1024]});
        }
        require(boundedRegions.Count<=CaveRegionProductCache.MaximumRegions&&
            boundedRegions.ResidentBytes<=CaveRegionProductCache.BudgetBytes&&
            !boundedRegions.TryGet(Vector2I.Zero,out _)&&boundedRegions.TryGet(new Vector2I(39,0),out _)&&
            !new CaveRegionProductCache().TryGet(new Vector2I(39,0),out _),
            "Regional discovery cache exceeded its bound, lost the newest entry, or crossed stream scopes");
        boundedRegions.Clear();regionalCache.Clear();
        using(var active=Make())
        {
            active.network.TryRegion(cell,.01,out _);
            using var producer=Make();var region=producer.network.region(cell);
            require(!active.network.ImportCompletedRegion(cell,region),"Import replaced an active regional cursor");
        }
        require(expected["entrances"].AsGodotArray().Count>0,"Cave discovery fixture did not exercise admitted entrances");
        require(steps>regions&&GD.VarToBytes(expected).SequenceEqual(GD.VarToBytes(actual)),"Yielding cave discovery changed the deterministic graph, exposure columns, or compiled cells");
        var cache=new CaveDiscoveryCache();cache.Add(cell,actual,incremental.DiscoveryBytes);require(cache.TryGet(cell,out var reused)&&ReferenceEquals(reused,actual),"Completed cave discovery was not reused across worker consumers");
        for(int i=0;i<32;i++)cache.Add(new Vector2I(i,0),new Godot.Collections.Dictionary(),cache.BudgetBytes/3);
        require(cache.ResidentBytes<=cache.BudgetBytes&&!cache.TryGet(cell,out _)&&cache.TryGet(new Vector2I(31,0),out _),"Cave discovery cache eviction lost its bound or newest result");
        require(!new CaveDiscoveryCache().TryGet(cell,out _),"Different cave world scopes reused stale discovery");
        // A changed interest discards partial cursor state while retaining valid region memoization.
        incremental.discover_step(new Vector2I(3,4));var restarted=incremental.discover_step(new Vector2I(-5,-6));require(restarted["regions_ready"].AsInt32()==1,"A stale regional cursor crossed destination changes");
        var streamConfiguration=configurationScope.Retain((SharedCaveSettings)config.DuplicateDeep(Resource.DeepDuplicateMode.All));
        streamConfiguration.seal_stream_frontiers=false;
        var stream=new CaveStreamer{configuration=streamConfiguration,_surface_transaction=new CaveSurfaceTransaction{committed=true}};
        var point=new Vector3(10,20,10);stream._cells[Vector3I.Zero]=default(Variant);
        try
        {
        // The actual forecast admission path must consume completed overlap,
        // not just the normal region-transition path tested above.
        stream.RetainRegionalProducts(reference);
        using(var forecast=Make())using(var fresh=Make())
        {
            var next=cell+Vector2I.Right;
            stream.ImportCachedRegions(forecast,next);
            require(forecast.network._regions.Count==6,"Forecast missed the six cached overlapping regions");
            require(GD.VarToBytes(forecast.discover(next)).SequenceEqual(GD.VarToBytes(fresh.discover(next))),
                "Forecast cache reuse changed the complete canonical cave network");
        }
        var forecastField=typeof(CaveStreamer).GetField("forecastSurface",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!;
        var incomplete=new Godot.Collections.Dictionary{["cell"]=cell,["local_only"]=true};
        forecastField.SetValue(stream,new Godot.Collections.Dictionary{["valid"]=true,["map"]=incomplete});
        stream._discovery_pending=true;
        require(!stream.AdoptCompletedForecast(cell)&&stream._discovery_pending&&stream._bundle.Count==0,
            "An incomplete forecast replaced the canonical cave graph");
        using(var partial=expected.Duplicate())
        {
            partial["partial_region"]=true;
            forecastField.SetValue(stream,new D{["valid"]=true,["map"]=partial});
            require(!stream.AdoptCompletedForecast(cell)&&stream._discovery_pending&&stream._bundle.Count==0,
                "A provisional center map was accepted as a complete forecast.");
        }
        forecastField.SetValue(stream,new Godot.Collections.Dictionary{["valid"]=true,["map"]=expected,
            ["map_bytes"]=TerrainPayloadMemory.Estimate(expected)});
        require(!stream.AdoptCompletedForecast(cell+Vector2I.Right)&&stream._discovery_pending&&
            stream.AdoptCompletedForecast(cell)&&!stream._discovery_pending&&stream._bundle.RecursiveEqual(expected),
            "A matching completed forecast did not replace redundant discovery safely");
        stream._bundle=new Godot.Collections.Dictionary();stream._discovery_pending=false;
        forecastField.SetValue(stream,null);
        
        require(!stream.CanRetireSurface,"Empty discovery could retire a published cut");
        stream._bundle["local_only"]=true;require(!stream.CanRetireSurface,"Local preview could retire a published cut");
        stream._bundle.Remove("local_only");stream._bundle["regions"]=new Godot.Collections.Array();
        stream._bundle["partial_region"]=true;
        require(!stream.CanRetireSurface,"A partial regional graph could retire a published cut");
        stream._bundle.Remove("partial_region");
        stream._discovery_pending=true;require(!stream.CanRetireSurface,"Pending graph could retire a published cut");
        stream._discovery_pending=false;require(stream.CanRetireSurface,"Completed graph could not retire an obsolete cut");
        stream._bundle["entrances"]=new Godot.Collections.Array{new Godot.Collections.Dictionary{["point"]=point,["columns"]=new Godot.Collections.Dictionary{[Vector2I.Zero]=true}}};
        require(!stream.traversal_ready(point),"Cave traversal accepted an unpublished entrance column");stream._surface_columns[Vector2I.Zero]=true;require(stream.traversal_ready(point),"Cave traversal did not read exposure dictionary keys");
        }
        finally {stream.shutdown();stream.Free();}
    }
}
