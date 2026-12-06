using Godot;
using System;
using System.Linq;
using PredatorIsle.Caves;
using D = Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

internal static class CaveRouteChecks
{
    internal static void Run(Action<bool, string> require)
    {
        var profileReference = GD.Load<GDScript>("res://scripts/caves/chamber_profiles.gd"); using var profiles = new CaveChamberProfiles();
        int admittedPockets = 0;
        foreach (int seed in new[] { -17, 17, 73921 })
        for (int geology = 0; geology < 6; geology++)
        {
            var nodes = new Godot.Collections.Array();
            for (int i = 0; i < 8; i++) nodes.Add(new D { ["id"] = "room:" + i, ["point"] = new Vector3(i * 150, i % 2 == 0 ? 0 : 25, i * -130), ["level"] = i % 3, ["chamber_radius"] = 18.0, ["chamber_height"] = 18.0 });
            var region = new D { ["valid"] = true, ["id"] = new Vector2I(-7, 9), ["geology"] = geology, ["nodes"] = nodes, ["edges"] = new Godot.Collections.Array() };
            foreach (double ceiling in new[] { 20.0, 100.0, 500.0 })
            {
                var surface = Callable.From<double, double, double>((x,z) => ceiling + Math.Sin(x * .01));
                var expected = profileReference.Call("make", region, surface, seed, 400.0, 10.0); var actual = profiles.make(region, surface, seed, 400, 10);
                require(GD.VarToBytes(expected).SequenceEqual(GD.VarToBytes(actual)), "Chamber admission differs: " + MigrationComparison.FirstDifference(expected, actual));
                admittedPockets += actual.Count;
                require(GD.VarToBytes(profileReference.Call("passages", region, actual)).SequenceEqual(GD.VarToBytes(profiles.passages(region, actual))), "Chamber neck passage differs");
                require(GD.VarToBytes(profileReference.Call("protected_edges", actual)).SequenceEqual(GD.VarToBytes(profiles.protected_edges(actual))), "Chamber connector protection differs");
            }
        }
        require(admittedPockets > 0, "Chamber admission fixtures never created a lobe");
        var reference = GD.Load<GDScript>("res://scripts/caves/route_solver.gd"); using var candidate = new RouteSolver();
        var path = new Vector2[40];
        for (int i = 0; i < path.Length; i++) path[i] = new Vector2(i * 12, MathF.Sin(i * .3f) * 20);
        foreach (double variation in new[] { 0.0, 20.0, 80.0 })
        foreach (double end in new[] { -30.0, 0.0, 70.0, 110.0 })
        foreach (double flat in new[] { 0.0, 26.0 })
        {
            var sample = Callable.From<double, double, double>((x, z) => 100 + variation * Math.Sin(x * .02) + z * .01);
            foreach (bool useCover in new[] { false, true })
            {
                var cover = useCover ? Enumerable.Range(0, path.Length).Select(i => (float)Math.Clamp(i / 10.0, 0, 1)).ToArray() : System.Array.Empty<float>();
                var expected = reference.Call("solve", path, sample, 4.0, 8.0, 10.0, 400.0, .2, 0.0, end, cover, flat, flat);
                var actual = candidate.solve(path, sample, 4, 8, 10, 400, .2, 0, end, cover, flat, flat);
                require(GD.VarToBytes(expected).SequenceEqual(GD.VarToBytes(actual)), $"Route envelope differs: variation={variation}, end={end}, flat={flat}, cover={useCover}");
            }
        }
        var bad = candidate.solve(path, default, 4, 8, 10, 400, .2, 0, -30);
        require(!bad["valid"].AsBool() && bad["reason"].AsString() == "invalid_input", "Null route surface accepted");
        var networkScript = GD.Load<GDScript>("res://scripts/caves/network.gd");
        using var curveReference = networkScript.New().AsGodotObject(); using var curveCandidate = new CaveNetwork();
        // Exact admission and first-conflict parity, including distant routes,
        // touching bounds, same-height connections and separated crossings.
        D Route(Vector3[] points,string name,double width=4)=>new()
        {
            ["points"]=points,["half_width"]=width,["headroom"]=8d,
            ["from"]=name+"-start",["to"]=name+"-end"
        };
        int broadphaseCases=0;
        foreach(int offset in new[]{-10000,-40,-10,0,10,40,10000})
        foreach(int height in new[]{-30,-5,0,5,30})
        foreach(int width in new[]{2,4,12})
        {
            var route=Route(new[]{new Vector3(-30,0,0),Vector3.Zero,new Vector3(30,0,0)},"candidate",width);
            var retained=new Godot.Collections.Array{
                Route(new[]{new Vector3(300,5,300),new Vector3(400,5,400)},"distant"),
                Route(new[]{new Vector3(offset,height,-30),new Vector3(offset,height,0),new Vector3(offset,height,30)},"crossing"),
                Route(new[]{new Vector3(0,5,-30),new Vector3(0,5,30)},"later")
            };
            bool expected=curveReference.Call("supported_join",route,retained).AsBool();
            bool actual=curveCandidate.supported_join(route,retained);
            require(expected==actual&&GD.VarToBytes(curveReference.Get("last_support_conflict")).SequenceEqual(GD.VarToBytes(curveCandidate.last_support_conflict)),
                $"Route broadphase changed first conflict: {offset}/{height}/{width}");
            broadphaseCases++;
        }
        GD.Print($"Route broadphase parity: {broadphaseCases} admission and first-conflict comparisons");
        foreach (var controls in new[] { new[] { Vector2.Zero, new Vector2(100, 30) }, new[] { new Vector2(-1000, 100), new Vector2(350, -240), new Vector2(500, 600) } })
        {
            var expected = curveReference.Call("curve", controls); Variant actual = curveCandidate.curve(controls);
            require(GD.VarToBytes(expected).SequenceEqual(GD.VarToBytes(actual)), "Canonical cave curve differs: " + MigrationComparison.FirstDifference(expected, actual));
        }
        foreach (int seed in new[] { 17, 73921 })
        {
            // The original GDScript network is intentionally the retired
            // square/single-mouth topology. Compare the exact current graph
            // with and without the join fast paths; retain the independent
            // GDScript oracle for scalar route solving and conflict checks above.
            using var oldNetwork = new CaveNetwork{OptimizeRouteJoins=false}; using var newNetwork = new CaveNetwork();
            var surface = Callable.From<double, double, double>((x, z) => 100 + 8 * Math.Sin(x * .001) + 5 * Math.Sin(z * .002));
            var water = Callable.From<double, double, double>((x, z) => -1000);
            foreach (var network in new[] { oldNetwork, newNetwork })
            {network.configure(surface,water,seed,1200);network.activity=1;network.EntrancesPerRegion=3;network.geological_morphology=true;network.chamber_variety=true;network.seepage_density=.4;}
            foreach (var cell in new[] { Vector2I.Zero, new Vector2I(-2, 3), new Vector2I(9, -3) })
            {
                var expected = oldNetwork.region(cell); var actual = newNetwork.region(cell);
                require(GD.VarToBytes(expected).SequenceEqual(GD.VarToBytes(actual)), $"Optimized procedural cave region differs: {seed}/{cell}; {MigrationComparison.FirstDifference(expected, actual)}");
                // Physical entrance admission intentionally rejects this one
                // former square-layout fixture. Preserve its original seed
                // and location, compare rejection bytes, and retain strict
                // admission of the other five fixed regions.
                bool expectedAdmission=seed!=17||cell!=Vector2I.Zero;
                require(actual["valid"].AsBool()==expectedAdmission,
                    $"Fixed cave admission changed: {seed}/{cell}, reason={actual["reason"]}");
                if(!actual["valid"].AsBool())
                {
                    require(actual["reason"].AsString()=="no_dry_walk_in_entrance"&&actual["nodes"].AsGodotArray().Count==0&&
                        actual["edges"].AsGodotArray().Count==0&&actual["entrances"].AsGodotArray().Count==0,
                        "Rejected walk-in fixture published a partial network or changed rejection contract");
                    continue;
                }
                var nodes=actual["nodes"].AsGodotArray().Select(value=>value.AsGodotDictionary()).ToDictionary(node=>node["id"].AsString());
                var entrances=actual["entrances"].AsGodotArray();
                require(entrances.Count<=3,"Cave region violated entrance limit");
                var edges=actual["edges"].AsGodotArray().Select(value=>value.AsGodotDictionary()).ToArray();
                foreach(var edge in edges)
                {
                    require(nodes.ContainsKey(edge["from"].AsString())&&nodes.ContainsKey(edge["to"].AsString()),"Cave route lost an endpoint");
                    var stations=edge["points"].AsVector3Array();
                    require(stations.Length>=2&&stations.All(p=>p.IsFinite()),"Cave route produced invalid stations");
                    require(edge["maximum_grade"].AsDouble()<=newNetwork.maximum_grade+.00001,"Cave route exceeded its solved grade");
                }
                // Natural void landmarks may occupy optional disconnected
                // components. Only explicitly mandatory anchors require a dry
                // return path; an entrance-less system has a local return anchor.
                CaveGenerationQualityChecks.CheckMandatoryConnectivity(actual,nodes,edges,require);
            }
            foreach (var pair in new[] { (Vector2I.Zero, Vector2I.Right), (new Vector2I(-2,3), new Vector2I(-2,4)) })
                require(GD.VarToBytes(oldNetwork.connection(pair.Item1, pair.Item2)).SequenceEqual(GD.VarToBytes(newNetwork.connection(pair.Item1, pair.Item2))), "Canonical inter-region connection differs");
        }
        using var contextualReference = new CaveNetwork{OptimizeRouteJoins=false}; using var contextualCandidate = new CaveNetwork();
        var context = Callable.From<Vector2I, D>(cell => new D { ["half_width"] = 5.0, ["headroom"] = 9.0, ["flat_radius"] = 30.0, ["planning_depth_reserve"] = 2.0, ["render_style"] = 7, ["hive_region"] = "fixture" });
        var decorate = Callable.From<D, D, D>((region, active) => { region["decorated"] = true; return region; });
        var finalize = Callable.From<D, D>(region => { region["finalized"] = true; return region; });
        foreach (var network in new GodotObject[] { contextualReference, contextualCandidate })
        {
            network.Call("configure", Callable.From<double,double,double>((x,z) => 100 + x * .001), Callable.From<double,double,double>((x,z) => -1000), 17, 400.0);
            network.Set("activity", 1.0); network.Set("chamber_variety", true); network.Set("geological_morphology", true); network.Set("seepage_density", .6);
            network.Set("region_context", context); network.Set("region_decorator", decorate); network.Set("region_finalizer", finalize); network.Set("access_admission", Callable.From<D,bool>(edge => true));
        }
        int contextualAdmissions=0;
        // The original origin fixture is still checked, including safe
        // rejection. These are the same three immutable locations used above;
        // admitted ones must actually execute both provider callbacks.
        foreach(var cell in new[]{Vector2I.Zero,new Vector2I(-2,3),new Vector2I(9,-3)})
        {
            var contextualExpected=contextualReference.region(cell);var contextualActual=contextualCandidate.region(cell);
            require(GD.VarToBytes(contextualExpected).SequenceEqual(GD.VarToBytes(contextualActual)),
                $"Contextual cave graph/profile/seepage differs at {cell}: "+MigrationComparison.FirstDifference(contextualExpected,contextualActual));
            if(contextualActual["valid"].AsBool())
            {
                contextualAdmissions++;
                require(contextualActual["decorated"].AsBool()&&contextualActual["finalized"].AsBool(),"Admitted contextual graph lost provider callbacks");
            }
            else require(contextualActual["reason"].AsString().Length>0&&!contextualActual.ContainsKey("decorated")&&!contextualActual.ContainsKey("finalized"),
                "Rejected contextual graph executed geometry decoration or lost its reason");
        }
        require(contextualAdmissions>0,"Fixed contextual cohort never exercised admitted provider callbacks");
        require(contextualCandidate.half_width == 4 && contextualCandidate.headroom == 8 && contextualCandidate.flat_radius == 26, "Context overrides leaked into later regions");
        foreach (var network in new GodotObject[] { contextualReference, contextualCandidate }) network.Set("activity", -1.0);
        for (int i = 1; i < 36; i++)
            require(GD.VarToBytes(contextualReference.Call("region", new Vector2I(i,-i))).SequenceEqual(GD.VarToBytes(contextualCandidate.region(new Vector2I(i,-i)))), "Rejected region context or FIFO eviction differs");
        require(contextualCandidate._regions.Count == 32 && !contextualCandidate._regions.ContainsKey(Vector2I.Zero), "Cave region cache exceeded its bound or evicted in a different order");
        var envelopeReference = GD.Load<GDScript>("res://scripts/caves/traversal_envelope.gd"); using var envelope = new TraversalEnvelope();
        foreach (var p in new[] { Vector3.Zero, new Vector3(-1, -1, -1), new Vector3(2, 62, 64), new Vector3(32, 32, 32), new Vector3(-64, 0, 64), Vector3.Inf })
        {
            var resident = new D(); var wanted = new D();
            for (int z = -2; z < 3; z++) for (int y = -2; y < 3; y++) for (int x = -2; x < 3; x++) { var key = new Vector3I(x, y, z); resident[key] = true; wanted[key] = true; }
            require(envelopeReference.Call("ready", p, resident, wanted).AsBool() == envelope.ready(p, resident, wanted), "Resident traversal envelope differs");
            foreach (var key in resident.Keys.ToArray())
            {
                resident.Remove(key);
                require(envelopeReference.Call("ready", p, resident, wanted).AsBool() == envelope.ready(p, resident, wanted), "Partial traversal envelope differs");
            }
        }
    }
}
