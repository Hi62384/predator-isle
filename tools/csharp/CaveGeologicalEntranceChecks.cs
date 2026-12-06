using Godot;
using System;
using System.Linq;
using PredatorIsle.Caves;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

internal static class CaveGeologicalEntranceChecks
{
    internal static D Measurements {get;private set;}=new();
    internal static void Run(Action<bool,string> require)
    {
        using var natural=new CaveField{height=Callable.From<double,double,double>((x,z)=>100),maximum_depth=-1000,minimum_roof=6};
        require(natural.append_feature(new Vector3(-40,10,0),new Vector3(80,10,0),new Vector2(22,10),4,0),
            "Natural breach fixture rejected its existing cavity");
        Vector3[] Line(float from,float to,float height)
        {
            int count=(int)Math.Ceiling((to-from)/2);
            return Enumerable.Range(0,count+1).Select(i=>new Vector3(Mathf.Lerp(from,to,(float)i/count),height,0)).ToArray();
        }
        var shortBreach=Line(-70,40,.5f);
        require(CaveGeologicalEntrance.Survey(natural,shortBreach,3,6,out int station,out float cut),
            "A short breach followed by supported natural space was rejected");
        require(cut>0&&cut<=CaveGeologicalEntrance.MaximumBreachMetres&&station>0&&station<shortBreach.Length-1,
            "Breach survey failed to distinguish excavation from existing void");
        require(!CaveGeologicalEntrance.Survey(natural,Line(-110,40,.5f),3,6,out _,out _),
            "A distant cavity authorized a long drilled entrance");
        require(!CaveGeologicalEntrance.Survey(natural,Line(-70,40,6),3,6,out _,out _),
            "An unsupported floating route was mistaken for a natural floor");
        require(!CaveGeologicalEntrance.Survey(natural,Line(-20,40,-3),3,6,out _,out _),
            "Strict natural survey silently admitted excavation of its floor");
        require(CaveGeologicalEntrance.Survey(natural,Line(-20,40,-3),3,6,out _,out float benchBreach,
            CaveGeologicalEntrance.MaximumBenchCutMetres)&&benchBreach==0,
            "Bounded floor bench with natural upper clearance was rejected");
        require(!CaveGeologicalEntrance.Survey(natural,Line(-20,40,-4),3,6,out _,out _,
            CaveGeologicalEntrance.MaximumBenchCutMetres),"Bench excavated below its3.5m bound");
        require(!CaveGeologicalEntrance.Survey(natural,Line(-110,40,.5f),3,6,out _,out _,
            CaveGeologicalEntrance.MaximumBenchCutMetres),"Bench policy authorized a long full-height tunnel");
        require(!CaveGeologicalEntrance.Survey(natural,Line(-20,40,6),3,6,out _,out _,
            CaveGeologicalEntrance.MaximumBenchCutMetres),"Bench policy filled an unsupported chasm");
        require(!CaveGeologicalEntrance.Survey(natural,new[]{Vector3.Zero,Vector3.Inf},3,6,out _,out _),
            "A non-finite entrance survey was accepted");
        require(!CaveGeologicalEntrance.Survey(natural,shortBreach,float.NaN,6,out _,out _),
            "A non-finite entrance clearance was accepted");
        using var daylight=new CaveField{height=Callable.From<double,double,double>((x,z)=>0),
            maximum_depth=-1000,minimum_roof=10};
        var daylightFirst=new Vector3(-24,-1.25f,0);var daylightLast=new Vector3(24,-.5f,0);
        var daylightPath=CaveGeologicalEntrance.Path(daylight,daylightFirst,daylightLast,3,8,.2,
            CaveGeologicalEntrance.MaximumBenchCutMetres);
        require(daylightPath.Length>2&&daylightPath[0]==daylightFirst&&daylightPath[^1]==daylightLast,
            "Natural daylight route still requires a buried endpoint roof envelope");
        require(CaveGeologicalEntrance.Survey(daylight,daylightPath,3,8,out int daylightStation,out float daylightBreach,
            CaveGeologicalEntrance.MaximumBenchCutMetres)&&daylightBreach==0&&daylightStation==0,
            "A bounded supported surface bench was classified as full-height drilling");
        require(CaveGeologicalEntrance.Path(daylight,daylightFirst,daylightLast,3,8,.2).Length==0,
            "The default entrance route silently enables floor cutting");
        require(CaveGeologicalEntrance.Path(natural,new Vector3(-110,.5f,0),new Vector3(40,.5f,0),3,6,.2).Length==0,
            "Canonical entrance routing restored a long drilled tunnel");
        for(int i=station;i<shortBreach.Length;i++)
            require(CaveGeologicalEntrance.SupportedBody(natural,shortBreach[i],Vector2.Down,3,6),
                "Survey labelled unsupported or solid space as natural");

        var edge=new D{["from"]="mouth",["to"]="landing",["points"]=shortBreach,["half_width"]=3d,["headroom"]=6d,
            ["entrance"]=true,["geological_path"]=true,["natural_entry_station"]=station,["excavated_breach_metres"]=cut};
        var nodes=new A{
            new D{["id"]="mouth",["point"]=shortBreach[0],["level"]=-1},
            new D{["id"]="landing",["point"]=shortBreach[^1],["level"]=0,["geological_anchor"]=true}};
        var region=new D{["id"]=Vector2I.Zero,["valid"]=true,["geology_first"]=true,["geological_seed"]=73921L,
            ["nodes"]=nodes,["edges"]=new A{edge},["geological_volumes"]=new A(),["geological_remnants"]=new A()};
        using var compiled=new CaveField{maximum_depth=-1000,minimum_roof=6};
        require(compiled.compile(new A{region},natural.height),"Short-breach field compilation failed");
        require(compiled.Kinds.Count(kind=>kind==1)==station,
            "Field compiler continued drilling after the surveyed natural entry");
        require(compiled.Kinds.Count(kind=>kind==6)==shortBreach.Length-1,
            "Short-breach compiler lost protected narrow floor support");
        edge["points"]=daylightPath;edge["headroom"]=8d;edge["natural_entry_station"]=0;
        edge["maximum_bench_cut_metres"]=CaveGeologicalEntrance.MaximumBenchCutMetres;
        require(compiled.compile(new A{region},daylight.height)&&
            compiled.Kinds.Count(kind=>kind==1)==daylightPath.Length-1&&
            compiled.Kinds.Count(kind=>kind==6)==daylightPath.Length-1,
            "Shallow supported bench lost its explicit opening and finite support geometry");
        foreach(var p in daylightPath)
        {
            require(compiled.sample(p+Vector3.Up*.5f)<0&&compiled.sample(p-Vector3.Up*.5f)>=0,
                "The minimum roof cap refilled the surveyed surface bench or removed its support");
            require(compiled.sample(p+Vector3.Forward*8)>=0,
                "A surface bench excavated terrain beyond its narrow footprint");
        }
        edge["points"]=shortBreach;edge["headroom"]=6d;edge.Remove("maximum_bench_cut_metres");
        edge.Remove("natural_entry_station");
        require(compiled.compile(new A{region},natural.height)&&compiled.Kinds.Count(kind=>kind==1)==shortBreach.Length-1,
            "Legacy entrance serialization changed without a geological survey");
    }

    internal static D Production(Action<bool,string> require)
    {
        using var retained=new TerrainBenchmarkResources();
        var terrain=retained.Retain(GD.Load<Resource>("res://config/world/terrain_settings.tres"));
        var settings=retained.Retain(GD.Load<Resource>("res://config/caves/cave_settings.tres"));
        var rows=new A();int mouths=0;
        Measurements=new D{["schema"]="traversable-walk-in-v3",["regions"]=rows,["entrances"]=0,
            ["maximum_player_step_metres"]=PredatorIsle.Player.PlayerTraversalProfile.MaximumStep};
        foreach(long seed in new long[]{73921,17})
        {
            using var work=new CaveWorkload();
            require(work.configure(terrain,settings,seed,0),"Geological entrance survey configuration failed");
            for(int x=0;x<8;x++)
            {
                var cell=new Vector2I(x,0);var map=work.BuildLocalMap(cell);
                var region=map["regions"].AsGodotArray()[0].AsGodotDictionary();
                var local=new A();
                foreach(var value in region["edges"].AsGodotArray())
                {
                    var edge=value.AsGodotDictionary();if(!edge["entrance"].AsBool())continue;
                    require(edge.TryGetValue("hybrid_path",out var hybrid)&&hybrid.AsBool()&&
                        edge["traversal"].AsString()=="walkable",
                        "Production entrance bypassed the connected walking foundation");
                    var path=edge["points"].AsVector3Array();
                    require(path.Length>2&&path.All(p=>p.IsFinite()),"Walk-in entrance has no finite continuous descent");
                    double length=0,grade=0;
                    for(int station=1;station<path.Length;station++)
                    {
                        var delta=path[station]-path[station-1];double run=new Vector2(delta.X,delta.Z).Length();
                        require(run>.001,"Walk-in entrance contains a vertical or duplicate station");
                        length+=run;grade=Math.Max(grade,Math.Abs(delta.Y)/run);
                    }
                    require(grade<=work.network.maximum_grade+.001,"Walk-in entrance exceeds the walking grade");
                    require(path[0].Y>path[^1].Y&&length>=100,"Walk-in entrance does not reach a meaningful buried landing");
                    var mouth=region["nodes"].AsGodotArray().Select(v=>v.AsGodotDictionary())
                        .Single(n=>n["id"].AsString()==edge["from"].AsString());
                    double lip=mouth["surface_height"].AsDouble()-path[0].Y;
                    require(lip>=-.001&&lip<=PredatorIsle.Player.PlayerTraversalProfile.MaximumStep+.001,
                        "Walk-in surface lip exceeds the real player's step height");
                    require(edge["half_width"].AsDouble()>PredatorIsle.Player.PlayerTraversalProfile.Radius&&
                        edge["headroom"].AsDouble()>PredatorIsle.Player.PlayerTraversalProfile.Height,
                        "Walk-in entrance lacks real capsule clearance");
                    local.Add(new D{["mouth"]=path[0],["landing"]=path[^1],["route_metres"]=length,
                        ["maximum_grade"]=grade,["surface_lip_metres"]=lip,["stations"]=path.Length});mouths++;
                }
                rows.Add(new D{["seed"]=seed,["region"]=cell,["valid"]=region["valid"],["entrances"]=local,
                    ["natural_surface_openings"]=region.ContainsKey("natural_surface_openings")?region["natural_surface_openings"].AsGodotArray().Count:0,
                    ["generation_profile"]=work.network.LastGenerationProfile.Duplicate()});
                Measurements["entrances"]=mouths;
                GD.Print($"NATURAL_ENTRANCE seed={seed} region={cell} mouths={local.Count}");
            }
        }
        // The primitive survey above remains covered for old serialized plans.
        // Production now admits the complete connected approach before rock
        // shaping, with the real player's dimensions and a dry surface lip.
        require(mouths>0,"Fixed real-world cohort produced no traversable surface entrance");
        return Measurements;
    }
}
