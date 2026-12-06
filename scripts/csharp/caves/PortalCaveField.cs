using Godot;
using System;
using System.Runtime.InteropServices;
using D = Godot.Collections.Dictionary;

namespace PredatorIsle.Caves;

public partial class PortalCaveField : CaveField
{
    public D surface_columns { get; set; } = new();
    public D surface_limits { get; set; } = new();
    private Callable _topHeight;
    private Func<double,double,double>? _sampleTopHeight;
    public Callable top_height { get=>_topHeight; set { _topHeight=value;_sampleTopHeight=value.Delegate != null || GodotObject.IsInstanceValid(value.Target) && value.Target!.HasMethod(value.Method) ? CaveHeightSampler.Bind(value) : null; } }
    public bool include_surface_air { get; set; } = true;
    internal const double EntranceFillet = 2.0;
    internal bool RoundEntrance { get; set; }
    // Canonical terrain portals share the authoritative one-metre surface
    // lattice; other/custom providers retain their declared mesh contract.
    internal bool CanonicalBoundary { get; set; }
    public double cave_sample(Vector3 point) => base.sample(point);
    public double surface_height(Vector2 point) => SurfaceHeight(point);
    public override bool HasSurfaceColumn(Vector2I column) => surface_columns.ContainsKey(column);
    public override double SurfaceHeight(Vector2 point)
    {
        return _sampleTopHeight is not null?_sampleTopHeight(point.X,point.Y):base.SurfaceHeight(point);
    }
    public override double sample(Vector3 point)
    {
        if (!include_surface_air) return base.sample(point);
        if (!SafePoint(point)) return Far;
        // The ordinary point API stays unchanged. Cave mesh lattice workers
        // can reuse this identical surface value along a vertical X/Z column.
        return SampleWithSurfaceHeight(point,SurfaceHeight(new Vector2(point.X,point.Z)));
    }
    internal override double SampleWithController(Vector3 point,out int controller)
    {
        if(!include_surface_air)return base.SampleWithController(point,out controller);
        return SampleWithSurfaceHeight(point,SurfaceHeight(new Vector2(point.X,point.Z)),out controller);
    }
    internal double SampleWithSurfaceHeight(Vector3 point,double terrain) => SampleWithSurfaceHeight(point,terrain,out _);
    internal double SampleWithSurfaceHeight(Vector3 point,double terrain,out int controller)
    {
        controller=-1;
        if(!SafePoint(point)||!double.IsFinite(terrain))return Far;
        double support=double.NegativeInfinity;int supportController=-1;
        double cave=StratigraphyEnabled && TryGetBin(bin_cell(point),out var features)
            ? CaveFieldEvaluation.Evaluate(this,point,CollectionsMarshal.AsSpan(features),out controller,out support,out supportController)
            : base.SampleWithController(point,out controller);
        return CombineSurface(point,terrain,cave,support,supportController,ref controller);
    }
    // The caller may reuse the immutable bin lookup for repeated crossing
    // probes. Keep the same support and daylight union as the regular path.
    internal double SampleWithSurfaceHeight(Vector3 point,double terrain,ReadOnlySpan<int> features)
        =>SampleWithSurfaceHeight(point,terrain,features,out _);
    internal double SampleWithSurfaceHeight(Vector3 point,double terrain,ReadOnlySpan<int> features,out int controller)
    {
        controller=-1;
        if(!SafePoint(point)||!double.IsFinite(terrain))return Far;
        double cave=CaveFieldEvaluation.Evaluate(this,point,features,out controller,out double support,out int supportController);
        // The legacy, non-stratified path uses the base scalar and does not
        // reapply the separate support constraint after the daylight union.
        if(!StratigraphyEnabled){support=double.NegativeInfinity;supportController=-1;}
        return CombineSurface(point,terrain,cave,support,supportController,ref controller);
    }
    // Empty bins contain no cave/support geometry, but still use the exact
    // truncated SDF and optional daylight fillet, including invalid heights.
    internal double SampleWithoutFeatures(Vector3 point,double terrain,out int controller)
    {
        controller=-1;
        if(!SafePoint(point)||!double.IsFinite(terrain))return Far;
        return CombineSurface(point,terrain,Far,double.NegativeInfinity,-1,ref controller);
    }
    private double CombineSurface(Vector3 point,double terrain,double cave,double support,int supportController,ref int controller)
    {
        double surface=terrain-point.Y;
        if(surface<cave)controller=-4;
        double distance=Math.Min(cave,surface);
        if(RoundEntrance)
        {
            // Round the natural join, but never dissolve an admitted walking
            // support through daylight union or its rounding operation.
            double fillet=Math.Max(EntranceFillet-Math.Abs(cave-surface),0);
            if(fillet>0)controller=-5;
            distance-=fillet*fillet/(4*EntranceFillet);
        }
        if(support>distance){controller=supportController;distance=support;}
        return distance;
    }
    public override bool has_chunk(Vector3I key)
    {
        if (base.has_chunk(key)) return true;
        var column = new Vector2I(key.X, key.Z);
        if (!surface_columns.ContainsKey(column) || !surface_limits.TryGetValue(column, out var value)) return false;
        var limits = value.AsVector2(); return key.Y >= Math.Floor(limits.X / 64.0) && key.Y <= Math.Floor(limits.Y / 64.0);
    }
    public bool measure_surface(D columns)
    {
        surface_columns = columns.Duplicate(); surface_limits.Clear();
        foreach (var pair in surface_columns)
        {
            var key = pair.Key.AsVector2I(); double minimum = double.PositiveInfinity, maximum = double.NegativeInfinity;
            int count=CanonicalBoundary?64:32;
            float spacing=64f/count;
            for (int z = 0; z <= count; z++) for (int x = 0; x <= count; x++)
            {
                double h = SurfaceHeight((Vector2)key * 64 + new Vector2(x, z) * spacing);
                if (!double.IsFinite(h)) { surface_columns.Clear(); surface_limits.Clear(); return false; }
                minimum = Math.Min(minimum, h); maximum = Math.Max(maximum, h);
            }
            surface_limits[key] = new Vector2((float)(minimum - 2), (float)(maximum + 2));
        }
        return true;
    }
}
