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
    private D evidence=new();
    private void Require(bool condition,string message)
    {checks++;if(!condition)throw new InvalidOperationException(message);}
    public override async void _Ready()
    {
        try
        {
            CaveSupportClearanceChecks.Run(Require);
            bool profile=OS.GetCmdlineUserArgs().Contains("profile"),plansOnly=OS.GetCmdlineUserArgs().Contains("plans");
            int count=profile||OS.GetCmdlineUserArgs().Contains("one")?1:OS.GetCmdlineUserArgs().Contains("extended")?32:8;
            var cases=new A();int deep=0,loops=0;var hashes=new HashSet<string>(StringComparer.Ordinal);
            evidence=new D{["schema"]="traversable-caves-v4",["algorithm_revision"]=CaveTraversalPlan.AlgorithmRevision,["cases"]=cases,["profile_only"]=profile,["plans_only"]=plansOnly};
            evidence["regional_relief"]=CaveRegionalReliefChecks.Run(Require);
            if(!profile&&!plansOnly)evidence["player_step_contract"]=await PlayerTraversalChecks.Run(this,Require);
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
                GD.Print($"HYBRID_CONNECTIVITY seed={seed} region={key} nodes={nodes.Count} routes={routes.Length} length_m={total:F1} minimum_floor_y={lowest:F2} loops={localLoops}");
                var bytes=GD.VarToBytes(region);string hash=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes));hashes.Add(hash);
                using var reverse=new CaveNetwork{activity=1,EntrancesPerRegion=3,BranchDensity=1,geological_morphology=true,chamber_variety=true,ExhaustiveSupportAdmission=true};
                reverse.configure(height,Callable.From<double,double,double>((x,z)=>-2000),seed,-1000);
                reverse.region(key+Vector2I.Right);
                Require(bytes.AsSpan().SequenceEqual(GD.VarToBytes(reverse.region(key))),"Discovery order or analytical support proof changed the exhaustive walking cave plan");
                using var field=new CaveField{maximum_depth=-1000,minimum_roof=10};
                Require(field.compile(new A{region},height),"Hybrid geometry violated compiler or ownership bounds");
                var record=new D{["seed"]=seed,["region"]=key,["plan_ms"]=milliseconds,["nodes"]=nodes.Count,["routes"]=routes.Length,
                    ["connected_fraction"]=1d,["route_metres"]=total,["minimum_floor_y"]=lowest,["loops"]=localLoops,["plan_sha256"]=hash,
                    ["features"]=field.Begins.Count,["indexed_cells"]=field.chunks.Count};cases.Add(record);
                if(!profile&&!plansOnly)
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
                    if(index==0)record["character_walk"]=await WalkGeneratedRoute(surface.Field,routes.First(e=>e["entrance"].AsBool()));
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
            evidence["checks"]=checks;evidence["deep_cases"]=deep;evidence["loop_count"]=loops;
            MigrationEvidence.Write("cave-hybrid",checks,true,evidence);
            GD.Print("HYBRID_ACCEPTANCE "+Json.Stringify(evidence));
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            GetTree().Quit(0);
        }
        catch(Exception error){MigrationEvidence.Write("cave-hybrid",checks,false,evidence,error.ToString());GD.PushError(error.ToString());GetTree().Quit(1);}
    }
    private async System.Threading.Tasks.Task<D> WalkGeneratedRoute(CaveField field,D route)
    {
        var points=route["points"].AsVector3Array();var keys=new HashSet<Vector3I>();
        foreach(var p in points)
        {
            var cell=field.cell(p);
            for(int z=-1;z<=1;z++)for(int x=-1;x<=1;x++)for(int y=-1;y<=1;y++)
                keys.Add(cell+new Vector3I(x,y,z));
        }
        var fixture=new Node3D{Name="GeneratedWalkingCollision"};AddChild(fixture);
        var shapes=new List<ConcavePolygonShape3D>();int triangles=0;
        using var mesher=new CaveMesher{SmoothSurface=true};
        foreach(var key in keys)
        {
            if(!field.has_chunk(key))continue;
            using var arrays=CaveTraversalSurface.BuildCollisionCell(field,mesher,key);if(arrays.Count==0)continue;
            var faces=arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();if(faces.Length==0)continue;
            var shape=new ConcavePolygonShape3D{BackfaceCollision=false};shape.SetFaces(faces);shapes.Add(shape);
            var body=new StaticBody3D{Position=(Vector3)key*64,CollisionLayer=1,CollisionMask=0};
            body.AddChild(new CollisionShape3D{Shape=shape});fixture.AddChild(body);triangles+=faces.Length/3;
        }
        var walker=new CaveWalkingController{Name="AcceptancePlayer"};fixture.AddChild(walker);
        double oldScale=Engine.TimeScale;int oldTicks=Engine.PhysicsTicksPerSecond;
        int steps=0;double metres=0,maxDeviation=0;
        try
        {
            Engine.PhysicsTicksPerSecond=240;Engine.TimeScale=4;
            await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            foreach(bool backwards in new[]{false,true})
            {
                var ordered=backwards?points.Reverse().ToArray():points;
                Require(walker.TryActivate(ordered[0]+Vector3.Up*(PlayerTraversalProfile.EyeHeight+1),out string reason),
                    "Real walking capsule cannot enter generated route: "+reason);
                for(int station=1;station<ordered.Length;station++)
                {
                    var target=ordered[station];var previous=walker.GlobalPosition;double segment=ordered[station-1].DistanceTo(target);
                    int budget=(int)Math.Ceiling(segment/PlayerTraversalProfile.WalkSpeed*60*2)+120;
                    for(int tick=0;tick<budget;tick++)
                    {
                        var delta=target-walker.GlobalPosition;delta.Y=0;
                        if(delta.Length()<.16f)break;
                        walker.Walk(1.0/60,delta.Normalized(),false);
                        await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);steps++;
                        metres+=walker.GlobalPosition.DistanceTo(previous);previous=walker.GlobalPosition;
                        var a=ordered[station-1];var b=target;var flat=new Vector2(b.X-a.X,b.Z-a.Z);
                        float t=Math.Clamp(new Vector2(previous.X-a.X,previous.Z-a.Z).Dot(flat)/Math.Max(flat.LengthSquared(),.00001f),0,1);
                        double expected=a.Y+(b.Y-a.Y)*t;
                        maxDeviation=Math.Max(maxDeviation,Math.Abs(previous.Y-expected));
                        Require(previous.Y>=expected-.8&&previous.Y<=expected+.9,
                            $"Real capsule lost its generated floor while {(backwards?"ascending":"descending")} at {previous}, expected {expected}");
                        if(tick==budget-1)Require(false,$"Real capsule became stuck at {previous}, target {target}");
                    }
                }
                walker.Deactivate();
            }
        }
        finally
        {
            Engine.TimeScale=oldScale;Engine.PhysicsTicksPerSecond=oldTicks;
            fixture.QueueFree();await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            foreach(var shape in shapes)shape.Dispose();
        }
        return new D{["directions"]=2,["physics_steps"]=steps,["travel_metres"]=metres,
            ["capsule_height"]=PlayerTraversalProfile.Height,["capsule_radius"]=PlayerTraversalProfile.Radius,
            ["maximum_floor_deviation"]=maxDeviation,["collision_triangles"]=triangles,["flying"]=false};
    }

}
