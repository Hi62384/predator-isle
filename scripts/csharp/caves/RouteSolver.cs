using Godot;
using System;
using D = Godot.Collections.Dictionary;

namespace PredatorIsle.Caves;

/// <summary>Propagate roof, depth and slope bounds in both directions before selecting floors.</summary>
public partial class RouteSolver : RefCounted
{
    private static readonly float[] LateralFractions={-1f,-.5f,0f,.5f,1f};
    public D solve(Vector2[] stations, Callable surface, double half_width, double headroom, double roof, double maximum_depth, double grade, double start_floor, double end_floor)
        => solve(stations, surface, half_width, headroom, roof, maximum_depth, grade, start_floor, end_floor, null, 0, 0);
    public D solve(Vector2[] stations, Callable surface, double half_width, double headroom, double roof, double maximum_depth, double grade, double start_floor, double end_floor, float[] cover)
        => solve(stations, surface, half_width, headroom, roof, maximum_depth, grade, start_floor, end_floor, cover, 0, 0);
    public D solve(Vector2[] stations, Callable surface, double half_width, double headroom, double roof, double maximum_depth, double grade, double start_floor, double end_floor, float[] cover, double flat_start_metres)
        => solve(stations, surface, half_width, headroom, roof, maximum_depth, grade, start_floor, end_floor, cover, flat_start_metres, 0);
    public D solve(Vector2[] stations, Callable surface, double half_width, double headroom, double roof,
        double maximum_depth, double grade, double start_floor, double end_floor, float[]? cover,
        double flat_start_metres, double flat_end_metres)
        => SolveCore(stations,surface,half_width,headroom,roof,maximum_depth,grade,start_floor,end_floor,cover,
            flat_start_metres,flat_end_metres,false);

    internal D SolveWalking(Vector2[] stations,Callable surface,double half_width,double headroom,double roof,
        double maximum_depth,double grade,double start_floor,double end_floor,float[] cover,
        double flat_start_metres,double flat_end_metres)
        => SolveCore(stations,surface,half_width,headroom,roof,maximum_depth,grade,start_floor,end_floor,cover,
            flat_start_metres,flat_end_metres,true);

    internal D SolveDryWalking(Vector2[] stations,Callable surface,Func<Vector2,double> waterAt,
        double half_width,double headroom,double roof,double maximum_depth,double grade,double start_floor,
        double end_floor,float[] cover,double flat_start_metres,double flat_end_metres)
        => SolveCore(stations,surface,half_width,headroom,roof,maximum_depth,grade,start_floor,end_floor,cover,
            flat_start_metres,flat_end_metres,true,waterAt);

    internal D SolveDryWalkingToLanding(Vector2[] stations,Callable surface,Func<Vector2,double> waterAt,
        double half_width,double headroom,double roof,double maximum_depth,double grade,double start_floor,
        double preferred_end_floor,float[] cover,double flat_start_metres,double flat_end_metres,
        double roomLow,double roomHigh)
        => SolveCore(stations,surface,half_width,headroom,roof,maximum_depth,grade,start_floor,preferred_end_floor,cover,
            flat_start_metres,flat_end_metres,true,waterAt,(roomLow,roomHigh));

    internal D SolveNaturalDryWalkingToLanding(Vector2[] stations,Callable surface,Func<Vector2,double> waterAt,
        double half_width,double headroom,double roof,double maximum_depth,double grade,double start_floor,
        double preferred_end_floor,double flat_end_metres,double roomLow,double roomHigh,double maximumOpen)
        => SolveCore(stations,surface,half_width,headroom,roof,maximum_depth,grade,start_floor,preferred_end_floor,
            new float[stations.Length],0,flat_end_metres,true,waterAt,(roomLow,roomHigh),maximumOpen);

    private D SolveCore(Vector2[] stations,Callable surface,double half_width,double headroom,double roof,
        double maximum_depth,double grade,double start_floor,double end_floor,float[]? cover,
        double flat_start_metres,double flat_end_metres,bool terrainAwareEntrance,Func<Vector2,double>? waterAt=null,
        (double Low,double High)? landingRange=null,double? naturalClosureLimit=null)
    {
        var reject = new D { ["valid"] = false, ["points"] = System.Array.Empty<Vector3>(), ["reason"] = "invalid_input" };
        D Reject(string reason) { reject["reason"] = reason; return reject; }
        if(stations.Length<2||stations.Length>4096||!CaveHeightSampler.TryBindValidated(surface,out var sampleSurface))
            return reject;
        foreach (double number in new[] { half_width, headroom, roof, maximum_depth, grade, start_floor, end_floor, flat_start_metres, flat_end_metres }) if (!double.IsFinite(number)) return reject;
        if (half_width <= 0 || headroom <= 0 || roof < 0 || (maximum_depth >= 0 && maximum_depth <= roof + headroom + 2) || grade <= 0 || grade > .5 || flat_start_metres < 0 || flat_end_metres < 0) return reject;
        cover ??= System.Array.Empty<float>();
        if (cover.Length > 0 && cover.Length != stations.Length) return reject;
        int count = stations.Length;
        var drySamples=waterAt is null?null:new (double Ground,double Water)[count][];
        var lower = new double[count]; var upper = new double[count]; var distances = new double[count]; var cumulative = new double[count]; var fieldBounds = new Vector2[count]; double length = 0;
        for (int i = 0; i < count; i++)
        {
            var point = stations[i]; if (!point.IsFinite()) return reject;
            var tangent = (stations[Math.Min(i + 1, count - 1)] - stations[Math.Max(i - 1, 0)]).Normalized();
            if (tangent.LengthSquared() < .5) return reject;
            var side = new Vector2(-tangent.Y, tangent.X); double lowest = double.PositiveInfinity, highest = double.NegativeInfinity;
            if(drySamples is not null)drySamples[i]=new (double Ground,double Water)[LateralFractions.Length];
            for(int lane=0;lane<LateralFractions.Length;lane++)
            {
                float fraction=LateralFractions[lane];
                var q = point + side * (float)(half_width + 2) * fraction; double h = sampleSurface(q.X, q.Y);
                if (!double.IsFinite(h)) return reject;
                lowest = Math.Min(lowest, h); highest = Math.Max(highest, h);
                if(drySamples is not null)
                {
                    double w=waterAt!(q);if(!double.IsFinite(w))return Reject("invalid_water_sample");
                    drySamples[i][lane]=(h,w);
                }
            }
            double coverage = cover.Length > 0 ? cover[i] : 1;
            if (!double.IsFinite(coverage) || coverage < 0 || coverage > 1) return reject;
            lower[i] = CaveDepthLimit.LowerFloor(highest, maximum_depth, 4); upper[i] = lowest - (roof + headroom) * coverage; fieldBounds[i] = new((float)lowest, (float)highest);
            double distance = i > 0 ? stations[i].DistanceTo(stations[i - 1]) : 0;
            if (i > 0 && distance < .01) return reject;
            distances[i] = distance; length += distance; cumulative[i] = length;
        }
        double[]? naturalWitness=null;
        if(landingRange is { } roomBounds)
        {
            if(drySamples is null)return Reject("missing_dry_landing_samples");
            if(naturalClosureLimit is double maximumOpen)
            {
                if(!CaveDryFloorBands.TryNaturalClosure(lower,upper,distances,cumulative,drySamples,headroom,roof,
                    grade,start_floor,end_floor,flat_end_metres,roomBounds.Low,roomBounds.High,maximumOpen,
                    out var witness,out int closedFrom))
                    return Reject("natural_dry_closure_unreachable");
                naturalWitness=witness;end_floor=witness[^1];
                for(int i=closedFrom;i<count;i++)upper[i]-=headroom+roof+2;
            }
            else
            {
                if(!CaveDryFloorBands.TrySelectLanding(lower,upper,distances,cumulative,drySamples,
                    headroom,grade,start_floor,end_floor,flat_start_metres,flat_end_metres,roomBounds.Low,roomBounds.High,
                    out double selected))
                    return Reject("dry_landing_interval_unreachable");
                end_floor=selected;
            }
        }
        if (start_floor < lower[0] || start_floor > upper[0] || end_floor < lower[^1] || end_floor > upper[^1]) return Reject("endpoint_outside_depth_roof_envelope");
        if (flat_start_metres + flat_end_metres >= length) return reject;
        for (int i = 0; i < count; i++)
        {
            double fixedHeight = double.NaN;
            if (cumulative[i] <= flat_start_metres) fixedHeight = start_floor;
            if (cumulative[i] >= length - flat_end_metres) fixedHeight = end_floor;
            if (double.IsFinite(fixedHeight))
            {
                if (fixedHeight < lower[i] || fixedHeight > upper[i]) return Reject("flat_junction_outside_envelope");
                lower[i] = fixedHeight; upper[i] = fixedHeight;
            }
        }
        lower[0] = start_floor; upper[0] = start_floor; lower[^1] = end_floor; upper[^1] = end_floor;
        if(naturalWitness is null)
        {
        for (int i = 1; i < count; i++)
        {
            double rise = distances[i] * grade; lower[i] = Math.Max(lower[i], lower[i - 1] - rise); upper[i] = Math.Min(upper[i], upper[i - 1] + rise);
            if (lower[i] > upper[i] + .0000001) return Reject("forward_slope_envelope_empty");
        }
        for (int i = count - 2; i >= 0; i--)
        {
            double rise = distances[i + 1] * grade; lower[i] = Math.Max(lower[i], lower[i + 1] - rise); upper[i] = Math.Min(upper[i], upper[i + 1] + rise);
            if (lower[i] > upper[i] + .0000001) return Reject("backward_slope_envelope_empty");
        }
        }
        // The two-state solver returns the actual allowed floor witness.
        // Check the complete unchanged envelope directly rather than
        // propagating it a second time and losing touching float intervals.
        if(naturalWitness is not null)
        {
            for(int i=0;i<count;i++)
            {
                double value=naturalWitness[i];
                if(!double.IsFinite(value)||value<lower[i]-1e-9||value>upper[i]+1e-9||
                    (i>0&&Math.Abs(value-naturalWitness[i-1])>distances[i]*grade+1e-9))
                    return Reject("natural_dry_witness_outside_envelope");
            }
        }
        double[]? dryFloors=naturalWitness;
        if(drySamples is not null&&dryFloors is null)
        {
            if(!CaveDryFloorBands.TryResolve(lower,upper,distances,cumulative,drySamples,headroom,grade,
                start_floor,end_floor,flat_start_metres,flat_end_metres,out var chosen))
                return Reject("dry_floor_bands_unreachable");
            dryFloors=chosen;
        }
        var points = new Vector3[count]; double previous = start_floor, maximumGrade = 0, minCover = double.PositiveInfinity, maxDepth = 0;
        for (int i = 0; i < count; i++)
        {
            double t = Math.Clamp((cumulative[i] - flat_start_metres) / (length - flat_start_metres - flat_end_metres), 0, 1);
            double desired = start_floor + (end_floor - start_floor) * (t * t * (3 - 2 * t)), low = lower[i], high = upper[i];
            // Descend under the lip promptly, even when the access route is hundreds of metres long.
            if (!terrainAwareEntrance && cover.Length > 0 && cover[0] == 0)
                desired = Math.Min(desired, start_floor - Math.Min(cumulative[i] * grade, headroom + roof));
            // A rising hillside can supply the roof instead of forcing the
            // access floor below sea/lake level. The same strict propagated
            // cover envelope still chooses the maximum admissible elevation.
            if (i > 0) { low = Math.Max(low, previous - distances[i] * grade); high = Math.Min(high, previous + distances[i] * grade); }
            if (low > high + .0000001) return Reject("selected_floor_envelope_empty");
            double floor = dryFloors is not null?dryFloors[i]:Math.Clamp(desired, low, Math.Max(low, high)); points[i] = new(stations[i].X, (float)floor, stations[i].Y);
            if (i > 0) maximumGrade = Math.Max(maximumGrade, Math.Abs(floor - previous) / distances[i]);
            previous = floor; minCover = Math.Min(minCover, fieldBounds[i].X - floor - headroom); maxDepth = Math.Max(maxDepth, fieldBounds[i].Y - floor);
        }
        return new D { ["valid"] = true, ["points"] = points, ["reason"] = "", ["maximum_grade"] = maximumGrade, ["minimum_measured_roof_m"] = minCover,
            ["maximum_measured_depth_m"] = maxDepth, ["horizontal_length_m"] = length, ["sample_count"] = count, ["lateral_samples_per_station"] = 5 };
    }
}
