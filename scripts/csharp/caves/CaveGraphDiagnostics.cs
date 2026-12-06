using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Caves;

/// <summary>Explicit developer inspection. Never called by ordinary discovery,
/// streaming or rendering, and never generates additional terrain samples.</summary>
internal static class CaveGraphDiagnostics
{
    private static A Vec(Vector3 p)=>new(){p.X,p.Y,p.Z};
    private static A Cell(Vector2I p)=>new(){p.X,p.Y};
    private static A Items(D d,string key)=>d.ContainsKey(key)?d[key].AsGodotArray():new();
    private static double Number(D d,string key,double fallback=0)=>d.ContainsKey(key)?d[key].AsDouble():fallback;
    internal static D Build(A regions,A connections)
    {
        var report=new A();var allEdges=new A();var absLength=new SortedDictionary<int,double>();
        var estimatedRoomVolume=new SortedDictionary<int,double>();
        var localRoomVolume=new SortedDictionary<int,double>();var degrees=new Dictionary<string,int>();
        var adjacency=new Dictionary<string,List<string>>(StringComparer.Ordinal);var entranceIds=new HashSet<string>(StringComparer.Ordinal);
        var invalidReasons=new Dictionary<string,int>();int totalMouths=0,totalRooms=0,totalEdges=0,shafts=0,rejections=0;
        double totalLength=0,lowest=double.PositiveInfinity,volume=0;
        D Histogram(SortedDictionary<int,double> source){var d=new D();foreach(var pair in source)d[pair.Key.ToString(System.Globalization.CultureInfo.InvariantCulture)]=pair.Value;return d;}
        void Add(SortedDictionary<int,double> bins,double height,double value){int bin=(int)Math.Floor(height/100)*100;bins[bin]=bins.GetValueOrDefault(bin)+value;}
        void Edge(D e,A output,bool crossing)
        {
            var points=e["points"].AsVector3Array();var coords=new A();double length=0,grade=0;
            foreach(var point in points)coords.Add(Vec(point));
            for(int i=1;i<points.Length;i++)
            {
                double run=points[i-1].DistanceTo(points[i]);length+=run;Add(absLength,(points[i].Y+points[i-1].Y)*.5,run);
                var delta=points[i]-points[i-1];double horizontal=new Vector2(delta.X,delta.Z).Length();
                if(horizontal>1e-6)grade=Math.Max(grade,Math.Abs(delta.Y)/horizontal);
            }
            string a=e["from"].AsString(),b=e["to"].AsString();degrees[a]=degrees.GetValueOrDefault(a)+1;degrees[b]=degrees.GetValueOrDefault(b)+1;
            if(!adjacency.TryGetValue(a,out var first))adjacency[a]=first=new();
            if(!adjacency.TryGetValue(b,out var second))adjacency[b]=second=new();
            first.Add(b);second.Add(a);
            totalLength+=length;totalEdges++;
            output.Add(new D{["from"]=a,["to"]=b,["points"]=coords,["length_m"]=length,
                ["entrance"]=e.ContainsKey("entrance")&&e["entrance"].AsBool(),["inter_region"]=crossing,
                ["width_m"]=Number(e,"half_width")*2,["height_m"]=Number(e,"headroom"),["max_grade"]=grade,
                ["grade_basis"]="planned centreline; final collision requires a traversal test"});
        }
        foreach(var raw in regions)
        {
            var r=raw.AsGodotDictionary();var nodes=new A();var edges=new A();var chimneys=new A();
            bool valid=r.ContainsKey("valid")&&r["valid"].AsBool();
            rejections+=(int)Number(r,"rejected_growth_candidates");
            string reason=r.ContainsKey("reason")?r["reason"].AsString():"";
            if(!valid)invalidReasons[reason]=invalidReasons.GetValueOrDefault(reason)+1;
            foreach(var nRaw in Items(r,"nodes"))
            {
                var n=nRaw.AsGodotDictionary();var p=n["point"].AsVector3();bool mouth=n["level"].AsInt32()<0;
                double radius=Number(n,"chamber_radius"),height=Number(n,"chamber_height"),depth=Number(n,"local_depth_m",-1);
                if(mouth)totalMouths++;else
                {
                    totalRooms++;lowest=Math.Min(lowest,p.Y);
                    double estimate=Math.PI*radius*radius*height*.5;volume+=estimate;
                    Add(estimatedRoomVolume,p.Y,estimate);if(depth>=0)Add(localRoomVolume,depth,estimate);
                }
                string id=n["id"].AsString();degrees.TryAdd(id,0);adjacency.TryAdd(id,new());if(mouth)entranceIds.Add(id);
                nodes.Add(new D{["id"]=id,["point"]=Vec(p),["surface_entrance"]=mouth,["local_depth_m"]=depth,
                    ["radius_m"]=radius,["height_m"]=height,["geological_seed"]=Number(n,"geological_seed",-1)});
            }
            foreach(var e in Items(r,"edges"))Edge(e.AsGodotDictionary(),edges,false);
            foreach(var sh in Items(r,"geological_shafts"))
            {
                var s=sh.AsGodotDictionary();shafts++;chimneys.Add(new D{["parent"]=s["parent"],["start"]=Vec(s["start"].AsVector3()),["end"]=Vec(s["end"].AsVector3()),["radius"]=s["radius"]});
            }
            var volumes=new A();
            foreach(var entry in Items(r,"geological_volumes"))
            {
                var v=entry.AsGodotDictionary();
                volumes.Add(new D{["parent"]=v["parent"],["a"]=Vec(v["a"].AsVector3()),["b"]=Vec(v["b"].AsVector3()),
                    ["radius_m"]=v["radius"],["height_m"]=v["height"],["kind"]=v["kind"]});
            }
            report.Add(new D{["cell"]=Cell(r["id"].AsVector2I()),["valid"]=valid,["reason"]=reason,["nodes"]=nodes,["edges"]=edges,
                ["geological_volumes"]=volumes,
                ["shafts"]=chimneys,["rejected_candidates"]=Number(r,"rejected_growth_candidates"),["target_floor_y"]=Number(r,"target_floor_y"),
                ["rejected_traversal_reasons"]=r.TryGetValue("rejected_traversal_reasons",out var rejected)?rejected:new D()});
        }
        foreach(var e in connections)Edge(e.AsGodotDictionary(),allEdges,true);
        var reasons=new D();foreach(var p in invalidReasons)reasons[p.Key]=p.Value;
        var degreeHistogram=new D();foreach(var group in degrees.Values.GroupBy(d=>d).OrderBy(g=>g.Key))degreeHistogram[group.Key.ToString()]=group.Count();
        var connected=new HashSet<string>(entranceIds,StringComparer.Ordinal);var frontier=new Queue<string>(entranceIds);
        while(frontier.TryDequeue(out var current))
            if(adjacency.TryGetValue(current,out var neighbours))foreach(var neighbour in neighbours)if(connected.Add(neighbour))frontier.Enqueue(neighbour);
        var unreachable=new A();foreach(string id in adjacency.Keys.OrderBy(id=>id,StringComparer.Ordinal))if(!connected.Contains(id))unreachable.Add(id);
        return new D{["regions"]=report,["cross_region_connections"]=allEdges,["summary"]=new D{
            ["surface_entrances"]=totalMouths,["rooms"]=totalRooms,["edges"]=totalEdges,["shafts"]=shafts,["rejected_candidates"]=rejections,
            ["invalid_region_reasons"]=reasons,["deepest_room_y"]=double.IsFinite(lowest)?lowest:0,["passage_length_m"]=totalLength,
            ["estimated_room_volume_m3"]=volume,["passage_length_by_absolute_y_100m"]=Histogram(absLength),
            ["estimated_room_volume_by_absolute_y_100m"]=Histogram(estimatedRoomVolume),["estimated_room_volume_by_local_depth_100m"]=Histogram(localRoomVolume),
            ["node_degree_histogram"]=degreeHistogram,["entrance_connected_nodes"]=connected.Count,["unreachable_nodes"]=unreachable}};
    }
}
