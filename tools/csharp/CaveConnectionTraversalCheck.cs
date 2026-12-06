using Godot;
using System;
using System.Linq;
using PredatorIsle.Caves;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

/// <summary>Pair-owned connections use the same actual support contract as
/// regional routes. A fixed matrix records every rejection, then extracts and
/// checks every admitted connector with both owners and decorations present.</summary>
public partial class CaveConnectionTraversalCheck:Node
{
    public override void _Ready()
    {
        int checks=0,failures=0;var errors=new A();var cases=new A();
        void Require(bool value,string message){checks++;if(value)return;failures++;if(errors.Count<64)errors.Add(message);}
        try
        {
            CheckAdmission(Require);
            using var resources=new TerrainBenchmarkResources();
            var settings=resources.Retain(GD.Load<Resource>("res://config/caves/cave_settings.tres"));
            var terrain=resources.Retain(GD.Load<Resource>("res://config/world/terrain_settings.tres"));
            int syntheticCases=OS.GetCmdlineUserArgs().Contains("extended")?32:8;
            int admitted=0,worldAdmitted=0;
            for(int index=0;index<syntheticCases+8;index++)
            {
                bool world=index>=syntheticCases;long seed=73921+(world?index-syntheticCases:index)*7919;
                using var work=world?new CaveWorkload():null;
                using var synthetic=world?null:new CaveNetwork{activity=1,EntrancesPerRegion=3,BranchDensity=1,geological_morphology=true,chamber_variety=true};
                if(work is not null&&!work.configure(terrain,settings,seed,0))throw new InvalidOperationException("Production pair configuration rejected");
                if(synthetic is not null)synthetic.configure(Callable.From<double,double,double>((x,z)=>120),Callable.From<double,double,double>((x,z)=>-2000),seed,-1000);
                var network=work?.network??synthetic!;var height=network.height;
                var first=new Vector2I(0,0);var second=Vector2I.Right;
                var a=network.region(first);var b=network.region(second);var links=network.connections(first,second);
                Require(GD.VarToBytes(links).AsSpan().SequenceEqual(GD.VarToBytes(network.connections(second,first))),"Pair-owned connection changes with query direction");
                var record=new D{["seed"]=seed,["family"]=world?"production-world":"flat-synthetic",["first_region"]=first,["second_region"]=second,
                    ["first_valid"]=a["valid"],["second_valid"]=b["valid"],["connections"]=links.Count,["first_reason"]=a["reason"],["second_reason"]=b["reason"]};cases.Add(record);
                foreach(var item in new[]{(a,"first"),(b,"second")})
                {
                    var nodes=item.Item1["nodes"].AsGodotArray().Select(v=>v.AsGodotDictionary()).ToArray();
                    record[item.Item2+"_boundary_ports"]=nodes.Count(n=>n.ContainsKey("boundary_pair"));
                    if(!world||nodes.Length==0)continue;
                    var deepest=nodes.OrderBy(n=>n["point"].AsVector3().Y).First()["point"].AsVector3();
                    var eye=deepest+Vector3.Up*PredatorIsle.Player.PlayerTraversalProfile.EyeHeight;
                    record[item.Item2+"_deep_floor"]=deepest;record[item.Item2+"_deep_eye"]=eye;
                    GD.Print($"HYBRID_WORLD_EYE seed={seed} region={item.Item1["id"]} floor={deepest} eye={eye}");
                }
                GD.Print($"HYBRID_PAIR family={record["family"]} seed={seed} connections={links.Count}");
                if(links.Count==0)continue;
                admitted+=links.Count;if(world)worldAdmitted+=links.Count;
                foreach(var value in links)
                {
                    var edge=value.AsGodotDictionary();
                    Require(edge["hybrid_path"].AsBool()&&edge["geological_path"].AsBool(),"Pair connection lost its physical admission contract");
                    Require(CaveTraversalPlan.FitsConnection(first,second,edge["points"].AsVector3Array(),28),"Connection exceeds pair ownership influence");
                }
                using var standalone=world?null:new CaveField{maximum_depth=-1000,minimum_roof=10};
                var regions=new A{a,b};
                bool compiled=work is not null?work.use_bundle(new D{["cell"]=first,["regions"]=regions,["connections"]=links,["local_only"]=true}):standalone!.compile(regions,height,links);
                Require(compiled,"Pair connection field rejected");if(!compiled)continue;
                var field=work is not null?(CaveField)work.field:standalone!;
                var routes=links.Select(v=>v.AsGodotDictionary()).ToArray();
                using var surface=new CaveTraversalSurface(field,routes,Require);
                using var decoration=new CaveDecoratedTraversalProducts(surface.Field,regions,seed,settings,Require);
                record["collision"]=CaveTraversalMeshChecks.Run(surface.Field,routes,network.maximum_grade,Require,diagnoseFacets:true,decorationFaces:decoration.Build);
                record["decoration"]=decoration.Measurements();
            }
            Require(admitted>0,"Fixed pair matrix has no physically surveyed inter-region connection");
            Require(worldAdmitted>0,"Fixed production-world pair cohort has no physically surveyed inter-region connection");
        }
        catch(Exception error){failures++;errors.Add(error.ToString());}
        MigrationEvidence.Write("cave-hybrid-connections",checks,failures==0,new D{["cases"]=cases,["failure_count"]=failures,["failures"]=errors});
        GD.Print($"HYBRID_PAIR_ACCEPTANCE checks={checks} failures={failures}");GetTree().Quit(failures==0?0:1);
    }

    private static void CheckAdmission(Action<bool,string> require)
    {
        using var network=new CaveNetwork{activity=1,geological_morphology=true};
        network.configure(Callable.From<double,double,double>((x,z)=>120),Callable.From<double,double,double>((x,z)=>-2000),73921,-1000);
        D Node(string id,Vector3 point)=>new(){["id"]=id,["point"]=point,["level"]=1,["traversal_foundation"]=true,["junction_flat_radius"]=32};
        var a=Node("left",new Vector3(1450,0,768));var b=Node("right",new Vector3(1640,0,768));
        D Edge(float raised)=>new(){["from"]="left",["to"]="left",["points"]=new[]{new Vector3(1536,raised,-240),new Vector3(1536,raised,1776)},
            ["half_width"]=4,["headroom"]=8,["admission_half_width"]=4,["admission_headroom"]=8,["hybrid_path"]=true,["geological_path"]=true};
        D Region(Vector2I cell,D node,A edges)=>new(){["id"]=cell,["valid"]=true,["traversability_first"]=true,["nodes"]=new A{node},["edges"]=edges};
        network._regions[Vector2I.Zero]=Region(Vector2I.Zero,a,new A{Edge(.15f)});
        network._regions[Vector2I.Right]=Region(Vector2I.Right,b,new A());
        require(network.connections(Vector2I.Zero,Vector2I.Right).Count==0,
            "Cross-region connection used the legacy 35cm tolerance before receiving its hybrid contract");
        network._regions[Vector2I.Zero]=Region(Vector2I.Zero,a,new A{Edge(0)});
        require(network.connections(Vector2I.Zero,Vector2I.Right).Count>0,"Safe level pair crossing was rejected");
        var descending=Node("lower",new Vector3(1640,-15,768));
        var route=network.route(a,descending,new[]{new Vector2(1450,768),new Vector2(1640,768)});
        require(route.Count>0,"Pair endpoint-junction fixture did not solve");
        if(route.Count==0)return;
        var points=route["points"].AsVector3Array();
        foreach(var p in points)
        {
            if(p.X<=1482)require(p.Y==0,"Connector descends inside its existing starting chamber floor");
            if(p.X>=1608)require(p.Y==-15,"Connector does not reach its existing ending chamber floor continuously");
        }
    }
}
