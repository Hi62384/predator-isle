using Godot;
using System;
using System.Diagnostics;
using System.Linq;
using PredatorIsle.Caves;
using PredatorIsle.Terrain;
using A = Godot.Collections.Array;
using D = Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

internal static class CaveWorkloadChecks
{
    internal static D Measurements { get; private set; } = new();

    // Independent brute-force exposure oracle: no early exits, no native height memo.
    private static D ReferenceExposure(D entrance,GodotObject builder)
    {
        var edge=entrance["access"].AsGodotDictionary();var points=edge["points"].AsVector3Array();
        double width=edge["half_width"].AsDouble(),room=edge["headroom"].AsDouble(),minimum=double.PositiveInfinity;
        var columns=new D();
        for(int i=0;i<points.Length-1;i++)
        {
            var a=points[i];var b=points[i+1];bool exposed=false;
            foreach(float fraction in new[]{0f,.5f,1f})
            {
                var q=a.Lerp(b,fraction);
                foreach(double dx in new[]{-width,0d,width})foreach(double dz in new[]{-width,0d,width})
                    if(builder.Call("_get_height",q.X+dx,q.Z+dz).AsDouble()<q.Y+room+4)exposed=true;
            }
            if(!exposed)continue;
            minimum=Math.Min(minimum,Math.Min(a.Y,b.Y));
            double margin=width+4;
            int firstX=(int)Math.Floor((Math.Min(a.X,b.X)-margin)/64),lastX=(int)Math.Floor((Math.Max(a.X,b.X)+margin)/64);
            int firstZ=(int)Math.Floor((Math.Min(a.Z,b.Z)-margin)/64),lastZ=(int)Math.Floor((Math.Max(a.Z,b.Z)+margin)/64);
            for(int z=firstZ;z<=lastZ;z++)for(int x=firstX;x<=lastX;x++)columns[new Vector2I(x,z)]=true;
        }
        entrance["minimum_exposed_floor"]=minimum;return columns;
    }
    internal static void Run(Action<bool, string> require)
    {
        CaveDiscoveryChecks.Run(require);
        var settings = GD.Load<Resource>("res://config/world/terrain_settings.tres").Duplicate(true);
        foreach (string name in new[] { "grass", "forest", "savanna", "swamp", "jungle", "mountain", "tropical", "badlands", "quarry", "wise_mountains", "volcanic", "spore_forest", "radiation_wasteland", "crystal_wastes", "insect_colony", "alien_infected" }) settings.Set(name + "_coverage", name == "volcanic" ? 100 : 0);
        settings.Set("beaches_enabled", false); settings.Set("rocky_coast_enabled", false);
        // This fixture already pins volcanic surface coverage. Pin magma
        // biome admission as well: a redesigned cave graph may legitimately
        // have no randomly chosen magma chamber at the old fixture anchor.
        // Keep the real provider, real heat witnesses and every payload/CPU
        // parity assertion; do not synthesize heat or annotation metadata.
        using var caves=GD.Load<Resource>("res://config/caves/cave_settings.tres").DuplicateDeep(Resource.DeepDuplicateMode.All);
        var registry=caves.Get("biome_regions").As<Resource>();
        foreach(var raw in registry.Get("definitions").AsGodotArray())
        {
            var definition=raw.As<Resource>();string id=definition.Get("biome_id").AsString();
            definition.Set("enabled",id is "default" or "magma");
            if(id!="magma")continue;
            definition.Set("spawn_chance_percent",100.0);
            definition.Set("depth_preferences",new float[]{100,100,100,100,100});
            definition.Set("surface_preferences",new D());
        }
        using var work = new CaveWorkload();
        require(work.Call("configure", settings, caves, 17, 0.0).AsBool(), "Saved cave configuration rejected");
        var network = work.Get("network").AsGodotObject(); var builder = work.Get("builder").AsGodotObject();
        require(network is CaveNetwork, "Actual worker did not instantiate the C# cave network");
        require(work._colony is CaveColonyNetwork && work._insect_guard is CaveInsectEntryGuard,"Actual worker did not bind native cave family and entrance admission modules");
        require(work._magma_heat is MagmaCaveHeat,"Actual worker did not bind native volcanic heat witnesses");
        var site = new Vector2I(-73, 138); var region = network.Call("region", site).AsGodotDictionary();
        // Compare the same current procedural world with the optimization switches
        // disabled; the legacy GDScript graph predates fractures and vaults.
        using var referenceWork = new CaveWorkload();
        require(referenceWork.configure(settings,caves,17,0.0),"Reference cave worker configuration rejected");
        referenceWork.network.OptimizeRouteJoins=false;
        var referenceField=(PortalCaveField)referenceWork.field;
        referenceField.PruneDistantFeatures=false;
        referenceField.CacheCompilationWeights=false;
        var referenceRegion=referenceWork.network.region(site);
        require(GD.VarToBytes(referenceRegion).SequenceEqual(GD.VarToBytes(region)), "Optimized volcanic region differs: " + MigrationComparison.FirstDifference(referenceRegion, region));
        require(region["valid"].AsBool(), "Known normal volcanic region was not admitted");
        using var liquid=new RetainedLiquidGeometry();var liquidReference=GD.Load<GDScript>("res://scripts/retained_liquid_geometry.gd");
        foreach(var item in region["nodes"].AsGodotArray())
        {
            var liquidPoint=item.AsGodotDictionary()["point"].AsVector3();var p=new Vector2(liquidPoint.X,liquidPoint.Z);
            foreach(double radius in new[]{3.0,24.0,100.0})require(GD.VarToBytes(liquidReference.Call("measure",builder,p,radius)).SequenceEqual(GD.VarToBytes(liquid.measure(builder,p,radius))),"Canonical retained liquid rim/level differs");
            var triangle=new[]{liquidPoint,liquidPoint+new Vector3(16,0,0),liquidPoint+new Vector3(0,0,16)};
            for(int i=0;i<3;i++)triangle[i].Y=(float)builder.Call("_get_height",triangle[i].X,triangle[i].Z).AsDouble();
            foreach(double offset in new[]{-10.0,0.0,10.0})
            {
                double level=((double)triangle[0].Y+triangle[1].Y+triangle[2].Y)/3+offset;
                require(GD.VarToBytes(liquidReference.Call("clipped_polygon",builder,triangle[0],triangle[1],triangle[2],level)).SequenceEqual(GD.VarToBytes(liquid.clipped_polygon(builder,triangle[0],triangle[1],triangle[2],level))),"Canonical retained liquid clipped footprint differs");
            }
        }
        require(!liquid.measure(builder,Vector2.Inf,4)["retained"].AsBool()&&!liquid.measure(builder,Vector2.Zero,0)["retained"].AsBool(),"Retained liquid geometry accepted invalid inputs");
        using var originalHeat=GD.Load<GDScript>("res://scripts/caves/magma_heat.gd").New().AsGodotObject();using var nativeHeat=new MagmaCaveHeat();
        foreach(var heat in new GodotObject[]{originalHeat,nativeHeat}){heat.Set("geological_intrusions",true);heat.Call("configure",builder);}
        int hotSamples=0;
        foreach(var item in region["nodes"].AsGodotArray())
        {
            var heatPoint=item.AsGodotDictionary()["point"].AsVector3();
            foreach(float rise in new[]{0f,4f,8f})
            {
                var expectedHeat=originalHeat.Call("sample",heatPoint+Vector3.Up*rise);var currentHeat=nativeHeat.sample(heatPoint+Vector3.Up*rise);
                require(GD.VarToBytes(expectedHeat).SequenceEqual(GD.VarToBytes(currentHeat)),"Witnessed volcanic heat differs: "+MigrationComparison.FirstDifference(expectedHeat,currentHeat));
                if(currentHeat["heat"].AsDouble()>.01)hotSamples++;
            }
        }
        require(hotSamples>0,"Heat fixture never reached a witnessed active source");
        // Keep exact legacy annotation parity on the unchanged legacy
        // input contract. The natural-passage extension additionally
        // samples low air and floor witnesses when the old station probes
        // miss every source, and must prove every recovered source.
        using var legacyRegion=region.Duplicate();
        legacyRegion.Remove("tunnel_first");legacyRegion.Remove("cave_thermal_sources");
        require(GD.VarToBytes(originalHeat.Call("annotate_region",legacyRegion)).SequenceEqual(
            GD.VarToBytes(nativeHeat.annotate_region(legacyRegion))),"Complete legacy cave heat annotation differs");
        using var unannotated=region.Duplicate();unannotated.Remove("cave_thermal_sources");
        var annotated=nativeHeat.annotate_region(unannotated);
        require(annotated.ContainsKey("cave_thermal_sources"),"Natural cave heat recovery found no independently witnessed source");
        require(region.TryGetValue("cave_thermal_sources",out var publishedHeat),"Configured worker did not publish recovered cave thermal sources");
        require(GD.VarToBytes(annotated["cave_thermal_sources"]).SequenceEqual(
            GD.VarToBytes(publishedHeat)),"Configured worker disagrees with independent native heat reconstruction");
        foreach(var raw in annotated["cave_thermal_sources"].AsGodotArray())
        {
            var source=raw.AsGodotDictionary();
            if(!source.TryGetValue("heat_probe",out var probe))continue;
            var witness=nativeHeat.sample(probe.AsVector3());
            require(witness["heat"].AsDouble()>.01&&witness["id"].AsString()==source["surface_source"].AsString()&&
                witness["surface_witness"].AsVector3()==source["surface_witness"].AsVector3(),
                "Recovered natural cave thermal source has no actual independent volcanic witness");
        }
        require(nativeHeat.sample(Vector3.Inf)["heat"].AsDouble()==0,"Invalid cave point received heat");
        nativeHeat.geological_intrusions=false;require(nativeHeat.cache_counts()==Vector2I.Zero,"Changing intrusion settings retained stale heat caches");
        var volcanicSampler=builder.Get("_extras").AsGodotArray()[2].AsGodotObject();
        for(int i=0;i<40;i++)nativeHeat.source_descriptor(builder,volcanicSampler,new D {["id"]="closed:"+i,["position"]=Vector2.Zero,["chance"]=2.0});
        require(nativeHeat.cache_counts().X==32,"Heat source cache did not respect its FIFO bound");
        var regions = new A { region }; var connections = new A();
        var cache=new CaveCompiledFields();work.CompiledFields=cache;
        var bundle = cache.Stamp(new D { ["cell"] = site, ["regions"] = regions, ["connections"] = connections });
        require(work.Call("use_bundle", bundle).AsBool(), "C# cave field rejected actual generated region");
        require(referenceWork.use_bundle(bundle) && cache.Compiles==1,"Uncached worker rejected actual generated region or cache did not compile");
        foreach (var edge in region["edges"].AsGodotArray())
        {
            var entrance = new D { ["access"] = edge }; var copy = entrance.Duplicate(true);
            require(GD.VarToBytes(work.exposed_columns(entrance)).SequenceEqual(GD.VarToBytes(ReferenceExposure(copy,builder))), "Worker surface exposure columns differ");
            require(GD.VarToBytes(entrance).SequenceEqual(GD.VarToBytes(copy)), "Worker minimum exposed floor differs");
        }
        require(!work.use_bundle(new D()), "Worker accepted malformed bundle");
        require(!work.portal(bundle, new D(), new A(), new D { [Vector2I.Zero] = true }, false)["valid"].AsBool(), "Worker accepted ownership outside its complete surface mask");
        var managed = work.Get("field").AsGodotObject(); require(managed is PortalCaveField, "Actual worker did not instantiate the C# field");
        var reference = referenceWork.field;
        foreach (string name in new[] { "begins", "ends", "directions", "dimensions", "endpoint_grades", "bins", "chunks", "_biome_fields", "precise_shores", "floor_relief", "thermal_sources" })
            require(GD.VarToBytes(reference.Get(name)).SequenceEqual(GD.VarToBytes(managed.Get(name))), "Actual field metadata differs: " + name);
        // Multiple entrances can be appended after the interior graph. The
        // final serialized node is no longer necessarily an underground room.
        // Retain a true cave-only, supported interior witness and still compare
        // every byte of its generated CPU/optimized/adopted mesh payload.
        var rooms=region["nodes"].AsGodotArray().Select(raw=>raw.AsGodotDictionary())
            .Where(node=>node["level"].AsInt32()>=0)
            .Select(node=>node["point"].AsVector3()+Vector3.Up*2)
            .Where(p=>((PortalCaveField)managed).cave_sample(p)<-.25)
            .OrderByDescending(p=>builder.Call("_get_height",(double)p.X,(double)p.Z).AsDouble()-p.Y)
            .ThenBy(p=>p.X).ThenBy(p=>p.Z).ToArray();
        require(rooms.Length>0,"Known volcanic region has no real interior cave witness");
        var point=rooms[0];
        var key = new Vector3I(Mathf.FloorToInt(point.X / 64), Mathf.FloorToInt(point.Y / 64), Mathf.FloorToInt(point.Z / 64));
        byte[]? expected = null;
        var rows = new A();
        foreach (var worker in new[] { referenceWork, work })
        {
            long start = Stopwatch.GetTimestamp(); var payload = worker.build_cell(key); double seconds = Stopwatch.GetElapsedTime(start).TotalSeconds;
            require(payload["valid"].AsBool() && payload["arrays"].AsGodotArray().Count > 0, "Actual cave cell did not produce valid geometry");
            var bytes = GD.VarToBytes(payload);
            if (expected == null) expected = bytes; else require(expected.SequenceEqual(bytes), "Complete actual cave worker payload differs after field migration");
            GD.Print($"Actual volcanic cave cell {key}, {(worker == work ? "optimized" : "uncached reference")} field: {seconds:F3}s; payload bytes {bytes.Length}. Ordered shared-process diagnostic, not an isolated benchmark.");
            rows.Add(new D { ["field"] = worker == work ? "optimized" : "uncached reference", ["seconds"] = seconds, ["complete_payload_bytes"] = bytes.Length });
        }
        using var adopter=new CaveWorkload();
        require(adopter.configure(settings,caves,17,0.0),"Cache adoption worker configuration rejected");
        adopter.CompiledFields=cache;
        require(adopter.use_bundle(bundle)&&cache.Hits==1&&cache.Compiles==1,"Actual workload did not reuse its compiled geometry");
        require(expected!.SequenceEqual(GD.VarToBytes(adopter.build_cell(key))),"Shared compiled geometry changed the complete cave cell");
        require(region.TryGetValue("cave_floor_relief",out var deposit)&&deposit.AsGodotDictionary().ContainsKey("magma"),
            "Configured magma worker skipped its enabled cooled deposits");
        require(region.TryGetValue("cave_thermal_sources",out var thermal)&&thermal.AsGodotArray().Count>0,
            "Configured magma worker skipped independently witnessed thermal sources");
        require(((PortalCaveField)managed).floor_relief.ContainsKey("magma")&&
            ((PortalCaveField)managed).thermal_sources.Count>0,
            "Compiled native field lost actual cooled deposits or heat annotations");
        var entryPoint = region["nodes"].AsGodotArray()[0].AsGodotDictionary()["point"].AsVector3();
        var column = new Vector2I(Mathf.FloorToInt(entryPoint.X/64),Mathf.FloorToInt(entryPoint.Z/64)); var origin = new Vector3(column.X*64,0,column.Y*64);
        var snapshot = new A(); snapshot.Resize((int)Mesh.ArrayType.Max);
        var corners = new[] { Vector3.Zero,new Vector3(64,0,0),new Vector3(0,0,64),new Vector3(64,0,64) };
        for (int i=0;i<corners.Length;i++) corners[i].Y=(float)builder.Call("_get_height",(double)origin.X+corners[i].X,(double)origin.Z+corners[i].Z).AsDouble();
        snapshot[(int)Mesh.ArrayType.Vertex]=corners; snapshot[(int)Mesh.ArrayType.Normal]=Enumerable.Repeat(Vector3.Up,4).ToArray();
        snapshot[(int)Mesh.ArrayType.Color]=Enumerable.Repeat(new Color(1,0,0,0),4).ToArray(); snapshot[(int)Mesh.ArrayType.TexUV]=new Vector2[4]; snapshot[(int)Mesh.ArrayType.TexUV2]=new Vector2[4];
        snapshot[(int)Mesh.ArrayType.Index]=new[] {0,1,2,1,3,2};
        for(int slot=(int)Mesh.ArrayType.Custom0;slot<=(int)Mesh.ArrayType.Custom3;slot++) snapshot[slot]=new float[16];
        var parents=new A {new D { ["id"]="entry",["origin"]=origin,["span"]=64.0,["resolution"]=1,["arrays"]=snapshot,["ground_faces"]=System.Array.Empty<Vector3>() }};
        var columns=new D {[column]=true};
        foreach(bool indexed in new[] {false,true})
        {
            work.configuration.Set("indexed_entry_payload",indexed); referenceWork.Get("configuration").AsGodotObject().Set("indexed_entry_payload",indexed);
            var actual=work.portal(bundle,columns,parents,new D(),true); var original=referenceWork.Call("portal",bundle,columns,parents,new D(),true);
            require(actual["valid"].AsBool(),"C# portal fixture failed: "+actual);
            // Compact textures are a lossless representation of the original
            // 17-texel vertex layout. Reconstruct that layout independently;
            // every byte, mesh, normal, index and physical face still compares.
            var expanded=CaveGpuPayloadChecks.CanonicalPayload(actual,require);
            var expandedReference=CaveGpuPayloadChecks.CanonicalPayload(original.AsGodotDictionary(),require);
            require(GD.VarToBytes(expandedReference).SequenceEqual(GD.VarToBytes(expanded)),"Complete portal worker payload differs: "+MigrationComparison.FirstDifference(expandedReference,expanded));
            require(managed.Get("surface_columns").AsGodotDictionary().Count==0 && managed.Get("surface_limits").AsGodotDictionary().Count==0 && managed.Get("top_height").AsCallable().Target==null,"Portal worker retained its surface snapshot");
        }
        Measurements = new D { ["site"] = site, ["cell"] = key, ["seed"] = 17, ["rows"] = rows,
            ["scope"] = "One normally generated volcanic cave cell; exact current procedural graph, uncached vs optimized scalar field, shared compiled cache, and independently reconstructed compact portal payload. Ordered nonisolated times, not full-world speedup." };
    }
}
