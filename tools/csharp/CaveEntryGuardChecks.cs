using Godot;
using System;
using System.Linq;
using PredatorIsle.Caves;
using PredatorIsle.Terrain;
using A = Godot.Collections.Array;
using D = Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;
internal static class CaveEntryGuardChecks
{
    internal static void Run(Action<bool,string> require)
    {
        using var hive = new CaveHiveEntryGuard(); using var insect = new CaveInsectEntryGuard();
        using var oldHive = GD.Load<GDScript>("res://scripts/caves/hive_entry_guard.gd").New().AsGodotObject();
        using var oldInsect = GD.Load<GDScript>("res://scripts/caves/insect_entry_guard.gd").New().AsGodotObject();
        foreach (string family in new[] {"alien_infected","insect_colony"})
        {
            var settings=GD.Load<Resource>("res://config/world/terrain_settings.tres").DuplicateDeep(Resource.DeepDuplicateMode.All);
            foreach(string name in new[] {"grass","forest","savanna","swamp","jungle","mountain","tropical","badlands","quarry","wise_mountains","volcanic","spore_forest","radiation_wasteland","crystal_wastes","insect_colony","alien_infected"}) settings.Set(name+"_coverage",name==family?100:0);
            settings.Set("beaches_enabled",false); settings.Set("rocky_coast_enabled",false);
            using var builder=GD.Load<GDScript>("res://scripts/terrain_mesh_builder.gd").New().AsGodotObject(); builder.Set("settings",settings); builder.Set("world_seed",17); builder.Call("_configure_noise");
            hive.configure(builder); insect.configure(builder); oldHive.Call("configure",builder); oldInsect.Call("configure",builder);
            using var nativeBuilder=new TerrainMeshBuilder{settings=settings.DuplicateDeep(Resource.DeepDuplicateMode.All),world_seed=17};nativeBuilder._configure_noise();
            using var nativeHive=new CaveHiveEntryGuard();using var nativeInsect=new CaveInsectEntryGuard();
            nativeHive.configure(nativeBuilder);nativeInsect.configure(nativeBuilder);
            int familyIndex=family=="insect_colony"?6:7;var extension=nativeBuilder._native_height.NativeExtension(familyIndex);
            require(extension is not null,"Native entrance guard fixture failed to enable sampler");
            var points=Enumerable.Range(0,4).Select(probe=>new Vector3(probe*1731.125f-2500,50,probe*1277.75f-1800)).ToArray();
            var expectedHive=points.Select(p=>nativeHive.clear_point(p,4)).ToArray();var expectedInsect=points.Select(p=>nativeInsect.clear_mounds(p,4)).ToArray();
            GC.Collect();GC.WaitForPendingFinalizers();GC.Collect();
            require(ReferenceEquals(extension,nativeBuilder._native_height.NativeExtension(familyIndex)),"Native extension lifetime changed after collection");
            nativeHive.configure(nativeBuilder);nativeInsect.configure(nativeBuilder);
            require(points.Select(p=>nativeHive.clear_point(p,4)).SequenceEqual(expectedHive),"Native hive clearance changed after collection");
            require(points.Select(p=>nativeInsect.clear_mounds(p,4)).SequenceEqual(expectedInsect),"Native insect clearance changed after collection");
            require(builder.Get("_extras").AsGodotArray()[family=="insect_colony"?6:7].VariantType!=Variant.Type.Nil,"Entrance guard fixture did not enable its structure sampler");
            var caves=GD.Load<Resource>("res://config/caves/cave_settings.tres").DuplicateDeep(Resource.DeepDuplicateMode.All); caves.Set("insect_networks",true); caves.Set("hive_networks",true);
            using var graph=new CaveNetwork();graph.configure(Callable.From<double,double,double>((x,z)=>100),Callable.From<double,double,double>((x,z)=>-1000),17,400);graph.activity=1;
            using var nativeColony=new CaveColonyNetwork();using var referenceColony=GD.Load<GDScript>("res://scripts/caves/colony_network.gd").New().AsGodotObject();
            nativeColony.configure(builder,caves,graph);referenceColony.Call("configure",builder,caves,graph);
            for(int i=0;i<8;i++)
            {
                var cell=new Vector2I(i-4,i%3-1);var originalContext=referenceColony.Call("context",cell);var currentContext=nativeColony.Call("context",cell);
                require(GD.VarToBytes(originalContext).SequenceEqual(GD.VarToBytes(currentContext)),"Cave family context differs: "+MigrationComparison.FirstDifference(originalContext,currentContext));
            }
            var baseRegion=graph.region(Vector2I.Zero);require(baseRegion["valid"].AsBool(),"Cave family graph fixture not admitted");
            var description=family=="insect_colony"?new D {["family"]=6,["colony_id"]="fixture-colony",["surface_center"]=Vector2.Zero}:new D {["family"]=7,["hive_id"]="fixture-hive",["surface_center"]=Vector2.Zero,["hive_region"]=2.5};
            // Keep the independent GDScript parity oracle for its original
            // contract (first node is the mouth, and the depth is relative).
            var legacy=baseRegion.Duplicate(true);legacy.Remove("procedural_growth");
            legacy.Remove("geology_first");
            foreach(var raw in legacy["nodes"].AsGodotArray())raw.AsGodotDictionary().Remove("geological_anchor");
            legacy["nodes"]=new A(legacy["nodes"].AsGodotArray().OrderBy(n=>n.AsGodotDictionary()["level"].AsInt32()<0?0:1));
            caves.Set("use_absolute_world_floor",false);
            var expectedRegion=referenceColony.Call("decorate",legacy.Duplicate(true),description);
            var legacyActual=nativeColony.Call("decorate",legacy.Duplicate(true),description);
            require(GD.VarToBytes(expectedRegion).SequenceEqual(GD.VarToBytes(legacyActual)),"Legacy cave family chambers, lobes or secondary routes differ: "+MigrationComparison.FirstDifference(expectedRegion,legacyActual));
            // The new graph deliberately does not use the old station order.
            // Assert stronger current invariants instead of requiring it to
            // reproduce the old topology or decorate surface mouths as rooms.
            caves.Set("use_absolute_world_floor",true);
            var actualRegion=nativeColony.decorate(baseRegion.Duplicate(true),description);
            require(actualRegion["cave_family"].AsInt32()==(family=="insect_colony"?6:7),"Cave family fixture did not run its decorator");
            var nodes=actualRegion["nodes"].AsGodotArray().Select(v=>v.AsGodotDictionary()).ToDictionary(n=>n["id"].AsString());
            var role=family=="insect_colony"?"excavation_role":"hive_role";
            foreach(var value in baseRegion["nodes"].AsGodotArray())
            {
                var original=value.AsGodotDictionary();var node=nodes[original["id"].AsString()];
                require(node["point"].AsVector3()==original["point"].AsVector3(),"Biome decorator moved a mandatory graph junction");
                if(original["level"].AsInt32()<0)
                    require(!node.ContainsKey(role)&&!node.ContainsKey("chamber_radius"),"Biome decorator turned a surface mouth into a buried chamber");
                else
                    require(node.ContainsKey(role),"Procedural buried chamber was skipped by biome decoration");
            }
            // Geology can contain optional disconnected voids. Decoration must
            // retain mandatory return paths and connect every added biological
            // excavation to an existing natural landmark.
            var originalIds=baseRegion["nodes"].AsGodotArray().Select(v=>v.AsGodotDictionary()["id"].AsString()).ToArray();
            var reached=new System.Collections.Generic.HashSet<string>(originalIds);
            var routes=actualRegion["edges"].AsGodotArray().Select(v=>v.AsGodotDictionary()).ToArray();
            CaveGenerationQualityChecks.CheckMandatoryConnectivity(actualRegion,nodes,routes,require);
            foreach(var raw in baseRegion["edges"].AsGodotArray())
                require(routes.Any(route=>GD.VarToBytes(route).SequenceEqual(GD.VarToBytes(raw))),"Biome decorator changed an existing mandatory route");
            foreach(var edge in routes)
                require(nodes.ContainsKey(edge["from"].AsString())&&nodes.ContainsKey(edge["to"].AsString()),"Biome decorator created an orphan graph edge");
            for(int i=0;i<nodes.Count;i++)
                foreach(var edge in routes)
                {
                    var a=edge["from"].AsString();var b=edge["to"].AsString();
                    if(reached.Contains(a))reached.Add(b);if(reached.Contains(b))reached.Add(a);
                }
            require(nodes.Keys.All(reached.Contains),"Biome decorator left a new excavation disconnected from its parent geology");
            using var compiled=new CaveField{maximum_depth=-1000,minimum_roof=10};
            require(compiled.compile(new A{actualRegion},Callable.From<double,double,double>((x,z)=>100)),"Biological geology failed field compilation");
            foreach(var node in nodes.Values.Where(n=>n.ContainsKey("biome_excavation")))
            {
                var point=node["point"].AsVector3();
                require(compiled.Begins.Any(p=>p==point)&&compiled.sample(point+Vector3.Up*2)<0,
                    "Biological excavation remained metadata instead of actual terrain");
            }
            require(graph.half_width==4&&graph.headroom==8,"Secondary family passage leaked temporary route dimensions");
            for(int i=0;i<24;i++)
            {
                var point=new Vector3((i-12)*1741.125f,50,(i%7-3)*2197.75f); double radius=i%2==0?4:8;
                require(oldHive.Call("clear_point",point,radius).AsBool()==hive.clear_point(point,radius),"Hive point clearance differs");
                var p=new Vector2(point.X,point.Z); var expected=oldInsect.Call("roots_near",p,radius); var actual=insect.roots_near(p,radius);
                require(GD.VarToBytes(expected).SequenceEqual(GD.VarToBytes(actual)),"Insect mound descriptors differ: "+MigrationComparison.FirstDifference(expected,actual));
                require(oldInsect.Call("clear_mounds",point,radius).AsBool()==insect.clear_mounds(point,radius),"Insect mound clearance differs");
                var edge=new D {["points"]=new[] {point,point+new Vector3(16,-2,8)},["half_width"]=radius};
                require(oldHive.Call("clear_access",edge).AsBool()==hive.clear_access(edge),"Hive dry approach clearance differs");
                require(oldInsect.Call("clear_access",edge).AsBool()==insect.clear_access(edge),"Insect dry approach clearance differs");
            }
            require(!hive.clear_point(Vector3.Inf,4)&&!insect.clear_mounds(Vector3.Inf,4)&&!insect.clear_mounds(Vector3.Zero,-1)&&!insect.clear_mounds(Vector3.Zero,double.NaN),"Entrance guard accepted invalid geometry");
            var finiteCell=new Vector2I(3,-2); var finitePoint=new Vector3(200,0,-100);
            var sites=new A {new D {["position"]=new Vector2(200,-100),["half"]=300.0}};
            insect._finite[finiteCell]=sites; oldInsect.Get("_finite").AsGodotDictionary()[finiteCell]=sites;
            require(!insect.clear_finite(finitePoint,4)&&!oldInsect.Call("clear_finite",finitePoint,4).AsBool(),"Finite structure reservation did not block the aperture");
            require(insect._roots.Count<=32&&insect._finite.Count<=64&&hive._finite.Count<=64,"Entrance guard caches exceeded their bounds");
        }
    }
}
