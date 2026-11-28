using System;
using System.Collections.Generic;
using System.Linq;
using D = Godot.Collections.Dictionary;

namespace PredatorIsle.Caves;

/// <summary>Double precision graph-distance blending used while compiling cave fields.</summary>
internal static class CaveBiomeSelection
{
    internal static D AlongEdge(D assignment, string from, string to, double station, double length)
    {
        string fallback = assignment.ContainsKey("fallback") ? assignment["fallback"].AsString() : "default";
        var fields = new Dictionary<string, double>(StringComparer.Ordinal);
        var nearest = new D(); var winners = new D();
        if (double.IsFinite(station) && double.IsFinite(length) && length >= 0)
        {
            station = Math.Clamp(station, 0, length);
            if (assignment.ContainsKey("candidates"))
            foreach (var item in assignment["candidates"].AsGodotArray())
            {
                var candidate = item.AsGodotDictionary(); var distances = candidate["distances"].AsGodotDictionary();
                double distance = Math.Min(Number(distances, from, double.PositiveInfinity) + station,
                    Number(distances, to, double.PositiveInfinity) + length - station);
                double reach = candidate["reach_m"].AsDouble();
                if (distance >= reach) continue;
                double start = reach - candidate["transition_m"].AsDouble();
                double t = Math.Clamp((distance - start) / (reach - start), 0, 1);
                double amount = 1 - t * t * (3 - 2 * t);
                string id = candidate["biome_id"].AsString(), identity = candidate["id"].AsString();
                double previous = fields.GetValueOrDefault(id);
                double tolerance = Math.Max(.00001, .00001 * Math.Abs(amount));
                bool equal = amount == previous || Math.Abs(amount - previous) < tolerance;
                string winner = winners.ContainsKey(id) ? winners[id].AsString() : "~";
                if (amount > previous || (equal && string.CompareOrdinal(identity, winner) < 0))
                { fields[id] = amount; nearest[id] = distance; winners[id] = identity; }
            }
        }
        double maximum = 0;
        foreach (var pair in fields) if (pair.Key != fallback) maximum = Math.Max(maximum, pair.Value);
        fields[fallback] = 1 - maximum;
        double total = fields.Values.Sum(); var weights = new D(); string primary = fallback; double strongest = -1;
        foreach (string id in fields.Keys.OrderBy(id => id, StringComparer.Ordinal))
        {
            double weight = fields[id] / Math.Max(total, .000001); weights[id] = weight;
            if (weight > strongest) { strongest = weight; primary = id; }
        }
        return new D { ["primary"] = primary, ["weights"] = weights, ["candidate_ids"] = winners, ["graph_distances"] = nearest };
    }
    // Compilation only: resolve immutable candidate metadata once, graph distances
    // once per edge, and repeated adjacent segment endpoints once per station.
    // The public diagnostic selector retains candidate IDs and distances.
    internal sealed class WeightSampler
    {
        private sealed record Candidate(string Biome,string Id,double Reach,double Transition,D Distances);
        private readonly record struct EdgeCandidate(string Biome,string Id,double Reach,double Start,double From,double To);
        private readonly Candidate[] candidates;
        private readonly string fallback;
        private readonly List<EdgeCandidate> edge=new();
        private readonly Dictionary<double,Dictionary<string,double>> stations=new();
        private string? from,to;
        private double length;
        internal WeightSampler(D assignment)
        {
            fallback=assignment.ContainsKey("fallback")?assignment["fallback"].AsString():"default";
            var source=new List<Candidate>();
            if(assignment.ContainsKey("candidates"))
                foreach(var item in assignment["candidates"].AsGodotArray())
                {
                    var c=item.AsGodotDictionary();
                    source.Add(new(c["biome_id"].AsString(),c["id"].AsString(),c["reach_m"].AsDouble(),
                        c["transition_m"].AsDouble(),c["distances"].AsGodotDictionary()));
                }
            candidates=source.ToArray();
        }
        internal Dictionary<string,double> Sample(string a,string b,double station,double meters)
        {
            if(from!=a||to!=b||!length.Equals(meters))
            {
                from=a;to=b;length=meters;edge.Clear();stations.Clear();
                foreach(var c in candidates)
                    edge.Add(new(c.Biome,c.Id,c.Reach,c.Reach-c.Transition,
                        Number(c.Distances,a,double.PositiveInfinity),Number(c.Distances,b,double.PositiveInfinity)));
            }
            bool valid=double.IsFinite(station)&&double.IsFinite(meters)&&meters>=0;
            if(valid)station=Math.Clamp(station,0,meters);
            if(valid&&stations.TryGetValue(station,out var cached))return cached;
            var weights=new Dictionary<string,double>(StringComparer.Ordinal);
            var winners=new Dictionary<string,string>(StringComparer.Ordinal);
            if(valid)
                foreach(var c in edge)
                {
                    double distance=Math.Min(c.From+station,c.To+meters-station);
                    if(distance>=c.Reach)continue;
                    double t=Math.Clamp((distance-c.Start)/(c.Reach-c.Start),0,1);
                    double amount=1-t*t*(3-2*t);
                    double previous=weights.GetValueOrDefault(c.Biome);
                    double tolerance=Math.Max(.00001,.00001*Math.Abs(amount));
                    bool equal=amount==previous||Math.Abs(amount-previous)<tolerance;
                    if(amount>previous||(equal&&string.CompareOrdinal(c.Id,winners.GetValueOrDefault(c.Biome,"~"))<0))
                    {weights[c.Biome]=amount;winners[c.Biome]=c.Id;}
                }
            double maximum=0;
            foreach(var pair in weights)if(pair.Key!=fallback)maximum=Math.Max(maximum,pair.Value);
            weights[fallback]=1-maximum;
            double total=Math.Max(weights.Values.Sum(),.000001);
            // Dictionary insertion order and the floating-point sum match AlongEdge.
            foreach(var key in weights.Keys.ToArray())weights[key]/=total;
            if(valid){if(stations.Count>=64)stations.Clear();stations[station]=weights;}
            return weights;
        }
    }
    private static double Number(D values, string key, double fallback) => values.ContainsKey(key) ? values[key].AsDouble() : fallback;
}
