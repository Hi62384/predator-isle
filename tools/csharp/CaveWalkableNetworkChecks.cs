using Godot;
using System;
using System.Linq;
using PredatorIsle.Caves;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

/// <summary>Regression for the live tunnel-first topology and actual walking
/// geometry, independent of the legacy erosion counterfactual survey.</summary>
internal static class CaveWalkableNetworkChecks
{
    internal static D Run(Action<bool,string> require)
    {
        int admitted=0,flat=0,sloped=0,walkable=0,collapses=0,branches=0,scalarSamples=0;
        int sculptedRooms=0,reliefSegments=0;
        double maxGrade=0;
        bool meshChecked=false;
        var evidence=new A();
        // Fixed seed cohort, not search-until-pass. Include both calm and
        // mountainous surfaces and explicitly exercise fully flooded terrain.
        for(int i=0;i<16;i++)
        {
            int landscape=i<10?0:i<14?1:2;
            long seed=73921+i*7919;
            double H(double x,double z)=>landscape switch
            {
                0=>120,
                1=>280+22*Math.Sin(x*.003)+16*Math.Cos(z*.003),
                _=>800+120*Math.Sin(x*.002)+90*Math.Cos(z*.002)
            };
            var surface=Callable.From<double,double,double>(H);
            var water=Callable.From<double,double,double>((x,z)=>0);
            using var network=new CaveNetwork{WalkableTunnelNetworks=true,activity=1,EntrancesPerRegion=3,
                chamber_variety=true,geological_morphology=true};
            network.configure(surface,water,seed,-1000);
            var cell=new Vector2I(i%3-1,i%5-2);
            var region=network.region(cell);
            void Verify(bool ok,string message)=>require(ok,$"Walkable caves {seed}/{cell}: {message}");
            if(!region["valid"].AsBool())
            {
                Verify(region["entrances"].AsGodotArray().Count==0,"Rejected region still publishes an entrance");
                Verify(landscape!=0,"Dry flat terrain lost all walkable caves");
                continue;
            }
            admitted++;if(landscape==0)flat++;else sloped++;
            Verify(region["tunnel_first"].AsBool()&&!region["geology_first"].AsBool(),"Wrong generation mode");
            var nodes=region["nodes"].AsGodotArray().Select(v=>v.AsGodotDictionary()).ToDictionary(n=>n["id"].AsString());
            var edges=region["edges"].AsGodotArray().Select(v=>v.AsGodotDictionary()).ToArray();
            var mouths=edges.Where(e=>e["entrance"].AsBool()).ToArray();
            var ordinary=edges.Where(e=>!e["entrance"].AsBool()).ToArray();
            var pits=region["natural_surface_openings"].AsGodotArray();
            Verify(mouths.Length>=1&&mouths.Length<=network.EntrancesPerRegion,"Missing or excessive walkable mouths");
            Verify(mouths.Length==region["entrances"].AsGodotArray().Count,"Entrance graph inconsistent");
            Verify(ordinary.Length>=1,"Entrance leads nowhere");
            Verify(pits.Count<=1,"Region has multiple collapse openings");
            Verify(mouths.Length+pits.Count<=network.EntrancesPerRegion,"Total entrance cap exceeded");
            CaveGenerationQualityChecks.CheckMandatoryConnectivity(region,nodes,edges,Verify);
            walkable+=mouths.Length;collapses+=pits.Count;branches+=ordinary.Length;
            using var field=new CaveField{maximum_depth=-1000,minimum_roof=network.minimum_roof};
            Verify(field.compile(new A{region},surface),"Native scalar compilation failed");
            // The previous tunnel-first graph was navigable but silently
            // omitted the natural room and wall geometry. Assert that the
            // production-shaped inputs actually select the scalar features.
            var interiorNodes=nodes.Values.Where(n=>n["level"].AsInt32()>=0).ToArray();
            Verify(interiorNodes.All(n=>n.ContainsKey("geological_seed")&&
                n["chamber_radius"].AsDouble()<=24&&n["chamber_height"].AsDouble()<=18),
                "Walking chambers lost their bounded irregular erosion profiles");
            sculptedRooms+=interiorNodes.Length;
            bool expectsRelief=ordinary.Any(e=>e["walkable_relief"].AsBool());
            int actualRelief=Enumerable.Range(0,field.Kinds.Count).Count(k=>field.Kinds[k]==6&&field.Styles[k]==9);
            Verify((actualRelief>0)==expectsRelief,"Protected interior wall relief missing from compiled scalar");
            reliefSegments+=actualRelief;
            Verify(mouths.All(e=>!e["walkable_relief"].AsBool()),"Surface mouth incorrectly expanded by interior relief");
            using var traversal=new CaveTraversalSurface(field,edges,Verify);
            foreach(var edge in edges)
            {
                Verify(edge["geological_path"].AsBool(),"Unprotected mandatory walking route");
                var points=edge["points"].AsVector3Array();
                Verify(points.Length>=2,"Empty walking route");
                for(int j=1;j<points.Length;j++)
                {
                    var a=points[j-1];var b=points[j];var delta=b-a;
                    double horizontal=new Vector2(delta.X,delta.Z).Length();
                    Verify(horizontal>.01,"Vertical-only walking route");
                    double grade=Math.Abs(delta.Y)/Math.Max(horizontal,.001);
                    maxGrade=Math.Max(maxGrade,grade);
                    Verify(grade<=network.maximum_grade+.001,"Route cannot be traversed in both directions");
                    int steps=Math.Max(1,(int)Math.Ceiling(delta.Length()/4));
                    var side=new Vector3(-delta.Z,0,delta.X).Normalized();
                    for(int k=0;k<=steps;k++)
                    {
                        var p=a.Lerp(b,(float)k/steps);
                        foreach(float lane in new[]{-.4f,0f,.4f})
                        {
                            var foot=p+side*lane;
                            // Test actual player-size air and floor, not just
                            // whether the graph contains a slope-limited line.
                            Verify(traversal.Field.sample(foot+Vector3.Up*.6f)<0&&
                                traversal.Field.sample(foot+Vector3.Up*1.9f)<0,"Blocked walking capsule");
                            Verify(traversal.Field.sample(foot-Vector3.Up*.75f)>=0,"No floor under walking route");
                            scalarSamples++;
                        }
                    }
                }
            }
            foreach(var raw in pits)
            {
                var pit=raw.AsGodotDictionary().Duplicate();pit["region"]=region["id"];
                Verify(nodes.ContainsKey(pit["return_anchor"].AsString()),"Collapse does not reach a walking anchor");
                Verify(CaveOpeningFootprint.TryVolumes(pit,new A{region},out var volumes)&&volumes.Length==2,
                    "Collapse cannot publish its native surface geometry");
                var p=pit["point"].AsVector3();var floor=nodes[pit["return_anchor"].AsString()]["point"].AsVector3();
                Verify(field.sample(p-Vector3.Up*2)<0,"Collapse lip is blocked after deformation");
                Verify(field.sample(floor+Vector3.Up*2)<0,"Collapse chamber is blocked");
            }
            if(!meshChecked&&landscape==0)
            {
                var selected=new[]{mouths[0],ordinary[0]};
                evidence.Add(CaveTraversalMeshChecks.Run(traversal.Field,selected,network.maximum_grade,Verify));
                meshChecked=true;
            }
            if(i==0)
            {
                // Regeneration after cache loss and unrelated discovery must
                // produce exactly the same serializable graph.
                using var reverse=new CaveNetwork{WalkableTunnelNetworks=true,activity=1,EntrancesPerRegion=3,
                    chamber_variety=true,geological_morphology=true};
                reverse.configure(surface,water,seed,-1000);
                reverse.region(cell+Vector2I.Right);
                Verify(GD.VarToBytes(region).AsSpan().SequenceEqual(GD.VarToBytes(reverse.region(cell))),
                    "Walking network depends on region discovery order");
            }
        }
        require(flat==10&&sloped>0&&admitted>=11,"Walkable networks disappeared from dry landscapes");
        // A tunnel with no dissolved-volume primitive must still refine its
        // finite support crossings. Verify the actual collision and exercise
        // the code path even when the regional collapse lottery is false.
        using(var onlyTunnel=new CaveField{maximum_depth=-1000,minimum_roof=10,
            height=Callable.From<double,double,double>((x,z)=>120)})
        {
            var a=new Vector3(11304,-16.125f,-3960);var b=a+new Vector3(26,3.7f,22);
            require(onlyTunnel.append_feature(a,b,new Vector2(4,8),6,1),"Ordinary walking support fixture rejected");
            var edge=new D{["from"]="ordinary-support-a",["to"]="ordinary-support-b",["points"]=new[]{a,b},
                ["half_width"]=4,["headroom"]=8,["entrance"]=false};
            using var mesher=new CaveMesher{SmoothSurface=true};
            mesher.build(onlyTunnel,new Vector3I(Mathf.FloorToInt(a.X/64),-1,Mathf.FloorToInt(a.Z/64)),2);
            require(mesher.GeologicalRefinementEvaluations>0,"Ordinary support still uses unrefined zero crossings");
            evidence.Add(CaveTraversalMeshChecks.Run(onlyTunnel,new[]{edge},.2,require,diagnoseFacets:true));
        }
        // Exact world/seed that exposed a 33.4% entrance collision facet.
        // Do not let a rejected region silently remove the regression case.
        using(var keeper=new TerrainBenchmarkResources())
        using(var real=new CaveWorkload())
        {
            var terrain=keeper.Retain(GD.Load<Resource>("res://config/world/terrain_settings.tres"));
            var settings=keeper.Retain(GD.Load<Resource>("res://config/caves/cave_settings.tres"));
            require(real.configure(terrain,settings,2092322397,0),"Real-world entrance regression configuration failed");
            var cell=new Vector2I(7,-3);var region=real.network.region(cell);
            require(region["valid"].AsBool(),"Real-world steep-lip regression lost its cave");
            require(real.use_bundle(new D{["cell"]=cell,["regions"]=new A{region},["connections"]=new A(),["local_only"]=true}),
                "Real-world steep-lip regression failed field compilation");
            var routes=region["edges"].AsGodotArray().Select(v=>v.AsGodotDictionary()).Where(e=>e["entrance"].AsBool()).ToArray();
            var field=(CaveField)real.field;
            using var traversal=new CaveTraversalSurface(field,routes,require);
            evidence.Add(CaveTraversalMeshChecks.Run(traversal.Field,routes,real.network.maximum_grade,require,diagnoseFacets:true));
        }
        // The lowest supported configured grade previously made the fixed
        // 120m cover transition mathematically impossible on flat ground.
        using(var gentle=new CaveNetwork{WalkableTunnelNetworks=true,activity=1,EntrancesPerRegion=1,maximum_grade=.1})
        {
            gentle.configure(Callable.From<double,double,double>((x,z)=>120),
                Callable.From<double,double,double>((x,z)=>0),73921,-1000);
            var gentleRegion=gentle.region(Vector2I.Zero);
            require(gentleRegion["valid"].AsBool(),"Ten-percent slope setting rejected a dry flat region");
            require(gentleRegion["entrances"].AsGodotArray().Count==1,"Strict grade lost its return entrance");
        }
        require(meshChecked&&scalarSamples>0&&branches>=admitted,"No actual traversable cave geometry tested");
        require(sculptedRooms>0&&reliefSegments>0,"Natural walking-cave geometry was never exercised");
        require(walkable>=admitted&&collapses>0&&collapses<walkable*.35,
            "The fixed collapse-opportunity cohort must retain occasional openings without dominating walking entrances");
        using var flooded=new CaveNetwork{WalkableTunnelNetworks=true,activity=1};
        flooded.configure(Callable.From<double,double,double>((x,z)=>-20),
            Callable.From<double,double,double>((x,z)=>0),73921,-1000);
        require(!flooded.region(Vector2I.Zero)["valid"].AsBool(),"Flooded region published an unsafe walking entrance");
        return new D{["admitted_regions"]=admitted,["flat_regions"]=flat,["sloped_regions"]=sloped,
            ["walkable_mouths"]=walkable,["collapse_mouths"]=collapses,["interior_routes"]=branches,
            ["max_centerline_grade"]=maxGrade,["scalar_capsule_samples"]=scalarSamples,
            ["sculpted_rooms"]=sculptedRooms,["relief_segments"]=reliefSegments,["mesh_collision"]=evidence};
    }
}
