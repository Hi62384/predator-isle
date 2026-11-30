using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using PredatorIsle.Caves;
using A = Godot.Collections.Array;
using D = Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

/// <summary>Exercises the actual native graph and field on reproducible
/// synthetic terrain, without relying on the retired four-level planner.
/// Passage-volume estimates are not voxelized measurements.</summary>
internal static class CaveGenerationQualityChecks
{
    internal static D Measurements {get;private set;}=new();
    internal static void Run(Action<bool,string> require,bool extended)
    {
        CheckErosionPlans(require);
        int requested=extended?256:32,valid=0,deep=0,mountainMouths=0,shaftCount=0;
        int rejected=0,edgesTotal=0,roomsTotal=0,connections=0,erosionVolumes=0,complexRegions=0;
        double maxComplexReach=0;
        double totalLength=0,deepLength=0,totalVolume=0,deepVolume=0,lowest=double.PositiveInfinity;
        double sampledVolume=0,sampledDeepVolume=0;long fieldSamples=0,airSamples=0;
        var sampledDepth=new double[6];
        var topology=new HashSet<string>();
        var geometrySections=new List<(float Width,float Height,float Asymmetry,float Sightline)>();
        int geometryRegions=0,descendingErosionVolumes=0,shallowErosionVolumes=0,routeErosionVolumes=0;
        var cavernSections=new List<(float Width,float Height)>();
        var cases=new A();var reasons=new Dictionary<string,int>();
        var dry=Callable.From<double,double,double>((x,z)=>-2000);
        var sw=System.Diagnostics.Stopwatch.StartNew();
        foreach(int landscape in Enumerable.Range(0,4))
        {
            int count=requested/4,admitted=0,deepInLandscape=0;
            double H(double x,double z)=>landscape switch
            {
                0=>120,
                1=>650+110*Math.Sin(x*.0017)+100*Math.Cos(z*.0012),
                2=>1750+180*Math.Sin(x*.0011)+140*Math.Cos(z*.0016),
                _=>750+220*Math.Sin(x*.003)+180*Math.Cos(z*.0032)
            };
            var surface=Callable.From<double,double,double>(H);
            using var graph=new CaveNetwork{activity=1,EntrancesPerRegion=3,geological_morphology=true,chamber_variety=true};
            using var reverse=new CaveNetwork{activity=1,EntrancesPerRegion=3,geological_morphology=true,chamber_variety=true};
            for(int i=0;i<count;i++)
            {
                long seed=73921+7919L*(i/4);
                if(i%4==0){graph.configure(surface,dry,seed,-1000);reverse.configure(surface,dry,seed,-1000);}
                var cell=new Vector2I(i%4-2,i%3-1);
                var region=graph.region(cell);
                if(i%4==3)
                {
                    reverse.region(cell+Vector2I.Right);
                    require(GD.VarToBytes(region).SequenceEqual(GD.VarToBytes(reverse.region(cell))),"Generation depends on neighbouring discovery order");
                    var ab=graph.connections(cell,cell+Vector2I.Right);var ba=reverse.connections(cell+Vector2I.Right,cell);
                    require(GD.VarToBytes(ab).SequenceEqual(GD.VarToBytes(ba)),"Canonical cross-region connection changes with discovery order");
                    connections+=ab.Count;
                    require(ab.Count<=2,"Canonical pair exceeded bounded link budget");
                    if(ab.Count==2)
                    {
                        var a=ab[0].AsGodotDictionary();var b=ab[1].AsGodotDictionary();
                        require(a["from"].AsString()!=b["from"].AsString()&&a["to"].AsString()!=b["to"].AsString(),"Secondary cross-region link duplicates endpoints");
                    }
                }
                if(!region["valid"].AsBool())
                {
                    rejected++;string reason=region["reason"].AsString();reasons[reason]=reasons.GetValueOrDefault(reason)+1;continue;
                }
                valid++;admitted++;
                var nodes=region["nodes"].AsGodotArray().Select(v=>v.AsGodotDictionary()).ToDictionary(v=>v["id"].AsString());
                var edges=region["edges"].AsGodotArray().Select(v=>v.AsGodotDictionary()).ToArray();
                var mouths=region["entrances"].AsGodotArray().Select(v=>v.AsString()).ToArray();
                require(mouths.Length is >=1 and <=3,"Surface entrance cap violated");
                var reached=new HashSet<string>(mouths);var degrees=nodes.Keys.ToDictionary(id=>id,id=>0);
                foreach(var edge in edges)
                {
                    string a=edge["from"].AsString(),b=edge["to"].AsString();
                    require(nodes.ContainsKey(a)&&nodes.ContainsKey(b),"Orphan graph edge");
                    degrees[a]++;degrees[b]++;
                    var points=edge["points"].AsVector3Array();
                    require(points.Length>=2&&points.All(p=>p.IsFinite()),"Invalid native route samples");
                    require(edge["maximum_grade"].AsDouble()<=graph.maximum_grade+.00001,"Mandatory walkability grade exceeded");
                    for(int j=1;j<points.Length;j++)
                    {
                        var p=points[j-1];var q=points[j];var mid=(p+q)*.5f;
                        require(p.Y>=-1000&&q.Y>=-1000,"Route crosses absolute floor");
                        double length=p.DistanceTo(q);totalLength+=length;
                        double volume=length*edge["half_width"].AsDouble()*2*edge["headroom"].AsDouble()*.7;
                        totalVolume+=volume;
                        if(H(mid.X,mid.Z)-mid.Y>=300){deepLength+=length;deepVolume+=volume;}
                    }
                }
                for(int j=0;j<nodes.Count;j++)
                    foreach(var edge in edges)
                    {
                        string a=edge["from"].AsString(),b=edge["to"].AsString();
                        if(reached.Contains(a))reached.Add(b);if(reached.Contains(b))reached.Add(a);
                    }
                require(nodes.Keys.All(reached.Contains),"Disconnected mandatory cave graph");
                var rooms=nodes.Values.Where(n=>n["level"].AsInt32()>=0).ToArray();
                foreach(var room in rooms)
                {
                    var p=room["point"].AsVector3();double r=room["chamber_radius"].AsDouble(),h=room["chamber_height"].AsDouble();
                    require(p.Y>=-1000&&p.Y+h<=H(p.X,p.Z)-graph.minimum_roof,"Room violates floor or rock cover");
                    lowest=Math.Min(lowest,p.Y);
                    double volume=Math.PI*r*r*h*.5;totalVolume+=volume;
                    if(H(p.X,p.Z)-p.Y>=300)deepVolume+=volume;
                }
                bool reachesDeep=rooms.Any(n=>n["point"].AsVector3().Y<=-930);
                if(reachesDeep){deep++;deepInLandscape++;}
                if(landscape==2&&mouths.Any(id=>nodes[id]["point"].AsVector3().Y>1400))mountainMouths++;
                int shafts=region["geological_shafts"].AsGodotArray().Count;shaftCount+=shafts;
                var volumes=region["geological_volumes"].AsGodotArray();
                erosionVolumes+=volumes.Count;if(volumes.Count>0)complexRegions++;
                foreach(var raw in volumes)
                {
                    var v=raw.AsGodotDictionary();var a=v["a"].AsVector3();var b=v["b"].AsVector3();
                    var parent=nodes[v["parent"].AsString()]["point"].AsVector3();
                    double radius=v["radius"].AsDouble(),height=v["height"].AsDouble();int kind=v["kind"].AsInt32();
                    require(a.IsFinite()&&b.IsFinite()&&radius>0&&height>0,"Invalid connected erosion volume");
                    if(v.TryGetValue("route_growth_source",out var routeSource)&&routeSource.AsBool())
                    {
                        routeErosionVolumes++;
                        var origin=v["growth_origin"].AsVector3();
                        bool attached=edges.Any(edge=>
                        {
                            if(edge["from"].AsString()!=v["parent"].AsString()&&edge["to"].AsString()!=v["parent"].AsString())return false;
                            var path=edge["points"].AsVector3Array();
                            return path.Any(point=>point.DistanceTo(origin)<=1.51f);
                        });
                        require(attached,"Route-grown erosion is detached from its parent passage");
                    }
                    if(b.Y<a.Y-.1f)descendingErosionVolumes++;
                    if(H(parent.X,parent.Z)-parent.Y<300)shallowErosionVolumes++;
                    require(Math.Min(a.Y,b.Y)-(kind==4?height:0)>=parent.Y-.01,"Erosion volume undercuts its protected parent floor");
                    maxComplexReach=Math.Max(maxComplexReach,new Vector2(b.X-parent.X,b.Z-parent.Z).Length()+radius);
                }
                topology.Add($"{rooms.Length}/{edges.Length-nodes.Count+1}/{string.Join(",",degrees.Values.GroupBy(d=>d).OrderBy(g=>g.Key).Select(g=>$"{g.Key}:{g.Count()}"))}");
                roomsTotal+=rooms.Length;edgesTotal+=edges.Length;
                // Sample multiple admitted regions per landscape to build a field-based baseline.
                if(admitted<=(extended?8:3))
                {
                    using var field=new CaveField{maximum_depth=-1000,minimum_roof=graph.minimum_roof};
                    require(field.compile(new A{region},surface),"Representative procedural field exceeds native compiler limits");
                    var room=rooms.OrderBy(n=>n["point"].AsVector3().Y).First();
                    var p=room["point"].AsVector3();
                    require(field.sample(p+Vector3.Up*(float)Math.Min(3,room["chamber_height"].AsDouble()*.3))<0,"Deep room has no actual void in scalar field");
                    require(field.sample(new Vector3(p.X,-1001,p.Z))>=0,"Generated field crosses absolute floor");
                    foreach(var raw in volumes)
                    {
                        var v=raw.AsGodotDictionary();var midpoint=v["a"].AsVector3().Lerp(v["b"].AsVector3(),.5f);
                        if(v["kind"].AsInt32()==0)midpoint.Y+=(float)Math.Min(4,v["height"].AsDouble()*.4);
                        require(field.sample(midpoint)<0,"Admitted cavern erosion sweep has no actual void");
                        var span=v["b"].AsVector3()-v["a"].AsVector3();
                        var lateral=new Vector3(-span.Z,0,span.X).Normalized();
                        if(lateral==Vector3.Zero)continue;
                        float width=Clearance(field,midpoint,lateral,128,1)+Clearance(field,midpoint,-lateral,128,1);
                        float height=Clearance(field,midpoint,Vector3.Up,128,1)+Clearance(field,midpoint,Vector3.Down,128,1);
                        cavernSections.Add((width,height));
                    }
                    if(MeasureSections(field,edges,seed,geometrySections)>0)geometryRegions++;
                    if(admitted!=1)continue;
                    // A stratified subsample of spatially indexed native field
                    // cells estimates the actual void, rather than counting
                    // nominal chamber/tunnel envelopes (which can overlap).
                    var cells=field.chunks.Keys.Select(v=>v.AsVector3I()).ToArray();
                    var chosen=cells.OrderBy(k=>CaveGeology.Hash(k.X,k.Y,k.Z,seed)).Take(192).ToArray();
                    const int resolution=6;
                    double stride=64.0/resolution;
                    double weight=stride*stride*stride*cells.Length/Math.Max(1,chosen.Length);
                    foreach(var key in chosen)
                    for(int z=0;z<resolution;z++)for(int y=0;y<resolution;y++)for(int x=0;x<resolution;x++)
                    {
                        var sample=(Vector3)key*64+new Vector3((float)((x+.5)*stride),(float)((y+.5)*stride),(float)((z+.5)*stride));
                        fieldSamples++;
                        if(field.sample(sample)>=0)continue;
                        double depth=H(sample.X,sample.Z)-sample.Y;
                        airSamples++;sampledVolume+=weight;
                        if(depth>=300)sampledDeepVolume+=weight;
                        int band=depth<100?0:depth<250?1:depth<500?2:depth<750?3:depth<1000?4:5;
                        sampledDepth[band]+=weight;
                    }
                    var report=CaveGraphDiagnostics.Build(new A{region},new A());
                    require(report["summary"].AsGodotDictionary()["rooms"].AsInt32()==rooms.Length,"Developer graph report lost generated rooms");
                }
            }
            require(admitted>=count/2,$"Landscape {landscape}: excessive rejected cave systems ({admitted}/{count})");
            require(deepInLandscape>0,$"Landscape {landscape}: no accessible networks near Y=-1000");
            cases.Add(new D{["landscape"]=landscape,["requested"]=count,["admitted"]=admitted,["deep"]=deepInLandscape});
        }
        require(valid>0&&topology.Count>=Math.Max(4,valid/3),"Cave topologies remain excessively repetitive");
        require(deep>=valid/3,"Too few admitted networks extend near the absolute floor");
        require(deepLength>totalLength*.55&&deepVolume>totalVolume*.55,"Most passage length or estimated volume remains shallow");
        require(mountainMouths>0,"No high-altitude cave entrances were admitted");
        require(airSamples>100&&sampledDeepVolume>sampledVolume*.5,"Native scalar-field sampling still concentrates actual void near the surface");
        require(shaftCount>0,"No optional volumetric chimneys were admitted");
        require(complexRegions>0&&erosionVolumes>0&&maxComplexReach>50,"No substantial connected cavern complexes were admitted");
        require(routeErosionVolumes>0,"No erosion growth was attached to passages");
        require(connections>0,"No tested neighbour pair established a canonical connection");
        using var underwater=new CaveNetwork{activity=1,EntrancesPerRegion=3,OceanLevel=0};
        underwater.configure(Callable.From<double,double,double>((x,z)=>-2),dry,17,-1000);
        require(!underwater.region(Vector2I.Zero)["valid"].AsBool(),"Mouth admitted underwater");
        var rejectionCounts=new D();foreach(var pair in reasons)rejectionCounts[pair.Key]=pair.Value;
        Measurements=new D{["requested"]=requested,["admitted"]=valid,["rejected"]=rejected,["rejection_reasons"]=rejectionCounts,
            ["deep_networks"]=deep,["deepest_y"]=lowest,["mountain_mouth_regions"]=mountainMouths,["unique_topologies"]=topology.Count,
            ["optional_shafts"]=shaftCount,["rooms"]=roomsTotal,["edges"]=edgesTotal,["tested_connections"]=connections,
            ["cavern_complex_regions"]=complexRegions,["connected_erosion_volumes"]=erosionVolumes,
            ["route_erosion_volumes"]=routeErosionVolumes,["descending_erosion_volumes"]=descendingErosionVolumes,["shallow_erosion_volumes"]=shallowErosionVolumes,["maximum_complex_reach_m"]=maxComplexReach,
            ["passage_length_m"]=totalLength,["length_below_local_300m_fraction"]=deepLength/totalLength,
            ["estimated_volume_m3"]=totalVolume,["estimated_volume_below_local_300m_fraction"]=deepVolume/totalVolume,
            ["elapsed_ms"]=sw.Elapsed.TotalMilliseconds,["landscapes"]=cases,
            ["native_field_samples"]=fieldSamples,["native_air_samples"]=airSamples,
            ["sampled_void_volume_m3"]=sampledVolume,["sampled_void_below_local_300m_fraction"]=sampledDeepVolume/sampledVolume,
            ["sampled_void_volume_by_depth_m3"]=new D{["0-100"]=sampledDepth[0],["100-250"]=sampledDepth[1],["250-500"]=sampledDepth[2],
                ["500-750"]=sampledDepth[3],["750-1000"]=sampledDepth[4],["1000+"]=sampledDepth[5]}};
        require(geometryRegions>=8 && geometrySections.Count>=80,"Insufficient valid cave cross-sections for a geometry baseline");
        Measurements["field_cross_sections"]=new D
        {
            ["regions"]=geometryRegions,
            ["count"]=geometrySections.Count,
            ["width_m"]=Distribution(geometrySections.Select(s=>s.Width)),
            ["height_m"]=Distribution(geometrySections.Select(s=>s.Height)),
            ["lateral_asymmetry"]=Distribution(geometrySections.Select(s=>s.Asymmetry)),
            ["forward_sightline_m"]=Distribution(geometrySections.Select(s=>s.Sightline)),
            ["sightlines_censored_at_96m"]=geometrySections.Count(s=>s.Sightline>=96),
            // A local indicator, rather than a classification of a whole
            // passage. Longitudinal width and floor variation require
            // separately sampled connected sections.
            ["symmetric_narrow_sections_with_64m_sightline"]=geometrySections.Count(
                s=>s.Width<20 && s.Asymmetry<.05f && s.Sightline>=64)
        };
        require(cavernSections.Any(s=>s.Width>=80 && s.Height>=20),
            "Generated field contains no verified broad, tall cavern in the sample");
        Measurements["cavern_field_cross_sections"]=new D
        {
            ["count"]=cavernSections.Count,
            ["width_m"]=Distribution(cavernSections.Select(s=>s.Width)),
            ["height_m"]=Distribution(cavernSections.Select(s=>s.Height)),
            ["at_least_80m_wide_and_20m_high"]=cavernSections.Count(s=>s.Width>=80 && s.Height>=20)
        };
        GD.Print("Procedural cave quality: "+Json.Stringify(Measurements));
    }

    private static void CheckErosionPlans(Action<bool,string> require)
    {
        var signatures=new HashSet<string>();int branches=0;
        for(int seed=0;seed<16;seed++)
        {
            bool Admit(Vector3 a,Vector3 b,float w,float h)=>b.Length()<1500&&w>0&&h>0;
            var first=CaveErosionPlan.Grow(Vector3.Zero,seed,48,Admit);
            var second=CaveErosionPlan.Grow(Vector3.Zero,seed,48,Admit);
            require(first.Count==48&&first.SequenceEqual(second),"Geological growth is not deterministic or fails its bounded budget");
            var children=new Dictionary<int,int>();
            for(int i=0;i<first.Count;i++)
            {
                var part=first[i];
                require(part.A.IsFinite()&&part.B.IsFinite()&&part.Width>0&&part.Height>0&&part.Parent<i,
                    "Invalid geological erosion sweep");
                if(part.Parent>=0)
                {
                    require(part.A==first[part.Parent].B,"Geological erosion frontier is disconnected");
                    children[part.Parent]=children.GetValueOrDefault(part.Parent)+1;
                }
                else require(part.A==Vector3.Zero,"Geological erosion root moved");
            }
            branches+=children.Count(pair=>pair.Value>1);
            signatures.Add(string.Join(";",first.Take(4).Select(v=>$"{v.B.X:F1},{v.B.Y:F1},{v.B.Z:F1}")));
        }
        require(signatures.Count==16&&branches>0,"Geological growth lacks seed diversity or branching");
        var rejected=CaveErosionPlan.Grow(Vector3.Zero,123,48,(a,b,w,h)=>false);
        require(rejected.Count==0,"Geological growth bypassed terrain admission");
    }

    private static int MeasureSections(CaveField field,D[] edges,long seed,
        List<(float Width,float Height,float Asymmetry,float Sightline)> sections)
    {
        int start=sections.Count;
        var candidates=edges.SelectMany((edge,index)=>
        {
            if(edge.GetValueOrDefault("entrance").AsBool())return Enumerable.Empty<(Vector3 A,Vector3 B,double Rank)>();
            var points=edge["points"].AsVector3Array();
            return Enumerable.Range(1,points.Length-1)
                .Where(i=>points[i].DistanceSquaredTo(points[i-1])>=4)
                .Select(i=>(A:points[i-1],B:points[i],Rank:CaveGeology.Hash(index,i,0,seed)));
        }).OrderBy(candidate=>candidate.Rank).Take(48);
        foreach(var (a,b,_) in candidates)
        {
            var tangent=new Vector3(b.X-a.X,0,b.Z-a.Z).Normalized();
            if(tangent==Vector3.Zero)continue;
            var center=a.Lerp(b,.5f)+Vector3.Up*1.5f;
            if(field.sample(center)>=0)continue;
            var lateral=tangent.Cross(Vector3.Up);
            float left=Clearance(field,center,lateral,64,.5f);
            float right=Clearance(field,center,-lateral,64,.5f);
            float width=left+right;
            float height=Clearance(field,center,Vector3.Up,64,.5f)+Clearance(field,center,Vector3.Down,32,.5f);
            float sightline=Clearance(field,center,(b-a).Normalized(),96,1);
            sections.Add((width,height,Math.Abs(left-right)/Math.Max(width,.5f),sightline));
        }
        return sections.Count-start;
    }

    private static float Clearance(CaveField field,Vector3 center,Vector3 direction,float limit,float step)
    {
        for(float distance=step;distance<=limit;distance+=step)
        {
            if(field.sample(center+direction*distance)<0)continue;
            float air=distance-step,rock=distance;
            for(int i=0;i<3;i++)
            {
                float middle=(air+rock)*.5f;
                if(field.sample(center+direction*middle)<0)air=middle;else rock=middle;
            }
            return (air+rock)*.5f;
        }
        return limit;
    }

    private static D Distribution(IEnumerable<float> source)
    {
        var sorted=source.OrderBy(value=>value).ToArray();
        float Quantile(double q)=>sorted[(int)Math.Round((sorted.Length-1)*q)];
        return new D{["p10"]=Quantile(.1),["p50"]=Quantile(.5),["p90"]=Quantile(.9)};
    }
}
