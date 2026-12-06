using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using PredatorIsle.Caves;
using PredatorIsle.Player;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

/// <summary>Dedicated acceptance for the traversability-first revision.
/// Generated route connectivity is followed by independent final-mesh floor,
/// head and shoulder rays, and a real CharacterBody3D capsule walk.</summary>
public partial class CaveHybridCheckRunner : Node3D
{
    private int checks;
    private void Require(bool condition,string message)
    {checks++;if(!condition)throw new InvalidOperationException(message);}
    public override async void _Ready()
    {
        try
        {
            bool profile=OS.GetCmdlineUserArgs().Contains("profile");
            int count=profile?1:OS.GetCmdlineUserArgs().Contains("extended")?32:8;
            var cases=new A();int deep=0,loops=0;var hashes=new HashSet<string>(StringComparer.Ordinal);
            for(int index=0;index<count;index++)
            {
                long seed=73921+index*7919;
                int landscape=index%4;
                double H(double x,double z)=>landscape switch
                {
                    0=>120,
                    1=>650+110*Math.Sin(x*.0017)+100*Math.Cos(z*.0012),
                    2=>1750+180*Math.Sin(x*.0011)+140*Math.Cos(z*.0016),
                    _=>750+220*Math.Sin(x*.003)+180*Math.Cos(z*.0032)
                };
                var height=Callable.From<double,double,double>(H);
                using var network=new CaveNetwork{activity=1,EntrancesPerRegion=3,BranchDensity=1,
                    geological_morphology=true,chamber_variety=true};
                network.configure(height,Callable.From<double,double,double>((x,z)=>-2000),seed,-1000);
                var key=new Vector2I(index%3-1,index%5-2);var timer=System.Diagnostics.Stopwatch.StartNew();
                var region=network.region(key);double milliseconds=timer.Elapsed.TotalMilliseconds;
                GD.Print($"HYBRID_PLAN seed={seed} region={key} valid={region["valid"]} reason={region["reason"]} ms={milliseconds:F2} profile={Json.Stringify(network.LastGenerationProfile)}");
                Require(region["valid"].AsBool(),$"No connected walking cave at {seed}/{key}: {region["reason"]}");
                var nodes=region["nodes"].AsGodotArray().Select(v=>v.AsGodotDictionary()).ToDictionary(n=>n["id"].AsString());
                var routes=region["edges"].AsGodotArray().Select(v=>v.AsGodotDictionary()).ToArray();
                Require(region["entrances"].AsGodotArray().Count>0,"A primary network has no return entrance");
                var reachable=new HashSet<string>(StringComparer.Ordinal){region["entrances"].AsGodotArray()[0].AsString()};
                bool changed=true;while(changed){changed=false;foreach(var edge in routes)
                {string a=edge["from"].AsString(),b=edge["to"].AsString();if(reachable.Contains(a))changed|=reachable.Add(b);if(reachable.Contains(b))changed|=reachable.Add(a);}}
                Require(reachable.Count==nodes.Count,"A generated walking node is disconnected from its surface entrance");
                double total=routes.Sum(edge=>{var points=edge["points"].AsVector3Array();double length=0;for(int i=1;i<points.Length;i++)length+=points[i-1].DistanceTo(points[i]);return length;});
                Require(total>=600,"Primary entrance has less than 600m of explorable network");
                double lowest=nodes.Values.Min(n=>n["point"].AsVector3().Y);if(lowest< -850)deep++;
                int localLoops=routes.Length-nodes.Count+1;loops+=localLoops;
                var bytes=GD.VarToBytes(region);string hash=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes));hashes.Add(hash);
                using var reverse=new CaveNetwork{activity=1,EntrancesPerRegion=3,BranchDensity=1,geological_morphology=true,chamber_variety=true};
                reverse.configure(height,Callable.From<double,double,double>((x,z)=>-2000),seed,-1000);
                reverse.region(key+Vector2I.Right);
                Require(bytes.AsSpan().SequenceEqual(GD.VarToBytes(reverse.region(key))),"Generation order changed the immutable walking cave plan");
                using var field=new CaveField{maximum_depth=-1000,minimum_roof=10};
                Require(field.compile(new A{region},height),"Hybrid geometry violated compiler or ownership bounds");
                var record=new D{["seed"]=seed,["region"]=key,["plan_ms"]=milliseconds,["nodes"]=nodes.Count,["routes"]=routes.Length,
                    ["connected_fraction"]=1d,["route_metres"]=total,["minimum_floor_y"]=lowest,["loops"]=localLoops,["plan_sha256"]=hash,
                    ["features"]=field.Begins.Count,["indexed_cells"]=field.chunks.Count};cases.Add(record);
                if(!profile)
                {
                    foreach(var edge in routes)
                    {
                        var points=edge["points"].AsVector3Array();
                        for(int segment=1;segment<points.Length;segment++)
                        {
                            var a=points[segment-1];var b=points[segment];
                            for(int probe=0;probe<3;probe++)
                            {
                                var p=a.Lerp(b,probe*.5f);
                                // Entrance daylight union is checked against
                                // composite terrain geometry below.
                                if(!edge["entrance"].AsBool())
                                    Require(field.sample(p+Vector3.Up*PlayerTraversalProfile.Height)<-.05,"A route has no standing headroom");
                                Require(field.sample(p-Vector3.Up*.08f)>0,"Primary natural floor lost continuous support");
                            }
                        }
                    }
                    // Complete routes at both depth extremes and a loop are
                    // checked against final relaxed production collision mesh.
                    var selected=routes.OrderBy(e=>e["points"].AsVector3Array()[0].Y).Take(1)
                        .Concat(routes.Where(e=>e["entrance"].AsBool())).Concat(routes.Where(e=>e.ContainsKey("loop")).Take(1)).Distinct().ToArray();
                    using var surface=new CaveTraversalSurface(field,routes,Require);
                    record["collision"]=CaveTraversalMeshChecks.Run(surface.Field,selected,network.maximum_grade,Require);
                }
            }
            if(!profile)
            {
                Require(hashes.Count==count,"Different seeds repeated a cave layout");
                Require(loops>0,"Representative caves contain no reconnecting alternate route");
                // Deep networks are sampled independently of per-cave maximum
                // depth. Shallow networks remain intentional and supported.
                if(count>=32)Require(deep>0,"Representative caves never reach a connected floor below -850m");
            }
            GD.Print("HYBRID_ACCEPTANCE "+Json.Stringify(new D{["schema"]="traversable-caves-v3",["checks"]=checks,["cases"]=cases,
                ["deep_cases"]=deep,["loop_count"]=loops,["profile_only"]=profile}));
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            GetTree().Quit(0);
        }
        catch(Exception error){GD.PushError(error.ToString());GetTree().Quit(1);}
    }
}
