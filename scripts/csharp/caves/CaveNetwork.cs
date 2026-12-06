using System.Linq;
using Godot;
using System;
using System.Collections.Generic;
using PredatorIsle.Terrain;
using A = Godot.Collections.Array;
using D = Godot.Collections.Dictionary;

namespace PredatorIsle.Caves;
/// <summary>Bounded, deterministic regions with independently proven dry return routes.</summary>
public partial class CaveNetwork : RefCounted
{
    private static readonly StringName NodeIdKey = "id";
    public GodotObject Solver { get; set; } = new RouteSolver();
    private readonly CaveChamberProfiles Profiles = new();
    private readonly CaveSeepageBasins Basins = new();
    internal D LastGenerationProfile {get;set;}=new();
    internal double OceanLevel {get;set;}=double.NegativeInfinity;
    internal int EntrancesPerRegion {get;set;}=1;
    internal double BranchDensity {get;set;}=1;
    // Native parity fixtures can replay the pre-optimization join decisions
    // against the current procedural generator, not the retired square graph.
    internal bool OptimizeRouteJoins {get;set;}=true;
    internal bool ExhaustiveSupportAdmission {get;set;}
    public double REGION_METRES => 1536; public int MAX_REGIONS => 32;
    private Callable _height,_water;
    private Func<double,double,double>? _sampleHeight,_sampleWater;
    public Callable height { get=>_height; set { _height=value;_sampleHeight=CaveHeightSampler.Bind(value); } }
    public Callable water { get=>_water; set { _water=value;_sampleWater=CaveHeightSampler.Bind(value); } }
    private double Height(double x,double z)=>_sampleHeight is not null?_sampleHeight(x,z):_height.Call(x,z).AsDouble();
    private double Water(double x,double z)=>_sampleWater is not null?_sampleWater(x,z):_water.Call(x,z).AsDouble();
    public long seed_id { get; set; } = 73921; public double max_depth { get; set; } = 400;
    public double half_width { get; set; } = 4; public double headroom { get; set; } = 8; public double minimum_roof { get; set; } = 10; public double maximum_grade { get; set; } = .2; public double activity { get; set; } = .85;
    public bool chamber_variety { get; set; } public bool geological_morphology { get; set; } public double seepage_density { get; set; } public double flat_radius { get; set; } = 26;
    public Callable region_context { get; set; } public Callable region_decorator { get; set; } public Callable region_finalizer { get; set; } public Callable access_admission { get; set; }
    public D _active_context { get; set; } = new(); public D _regions { get; set; } = new(); public D last_support_conflict { get; set; } = new();
    private readonly Queue<Vector2I> _ring = new();
    private readonly Dictionary<Vector2I,long> regionPayloadBytes=new();
    internal bool TrackRegionPayloadBytes {get;set;}
    internal bool TryRegionPayloadBytes(Vector2I key,out long bytes)=>regionPayloadBytes.TryGetValue(key,out bytes);
    private static Variant Get(D d, string key, Variant fallback = default) => d.ContainsKey(key) ? d[key] : fallback;
    private static double Number(D d, string key, double fallback = 0) => d.ContainsKey(key) ? d[key].AsDouble() : fallback;
    private static A Items(D d, string key) => Get(d, key, new A()).AsGodotArray();
    private static bool Valid(Callable c) => c.Delegate != null || GodotObject.IsInstanceValid(c.Target) && c.Target.HasMethod(c.Method);
    private static Vector2 Xz(Vector3 p) => new(p.X, p.Z);
    private static double Lerp(double a, double b, double t) => a + (b - a) * t;
    private static double Smooth(double a, double b, double x) { double t = Math.Clamp((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t); }
    public void configure(Callable surface, Callable water_surface, long seed_value) => configure(surface, water_surface, seed_value, 400);
    public void configure(Callable surface, Callable water_surface, long seed_value, double depth)
    { CancelPendingRegion();height = surface; water = water_surface; seed_id = seed_value; max_depth = depth; _regions.Clear(); _ring.Clear();regionPayloadBytes.Clear(); }
    public double random(Vector2I cell, long salt)
    { long h = unchecked(cell.X * 374761393L + cell.Y * 668265263L + seed_id * 69069 + salt * 1274126177) & 0x7fffffff; h = unchecked((h ^ (h >> 13)) * 1274126177) & 0x7fffffff; return (double)(h ^ (h >> 16)) / 2147483647.0; }
    public Vector2[] curve(Vector2[] control)
    {
        var path = new List<Vector2>();
        for (int segment = 0; segment < control.Length - 1; segment++)
        {
            var a = control[segment]; var b = control[segment + 1]; var before = control[Math.Max(0, segment - 1)]; var after = control[Math.Min(control.Length - 1, segment + 2)];
            var c = a + (b - before) / 6; var d = b - (after - a) / 6; int count = Math.Max(2, (int)Math.Ceiling(((double)a.DistanceTo(c) + c.DistanceTo(d) + d.DistanceTo(b)) / 6));
            for (int i = 0; i < count; i++) { double t = (double)i / count, s = 1 - t; path.Add(a * (float)s * (float)s * (float)s + c * 3 * (float)s * (float)s * (float)t + d * 3 * (float)s * (float)t * (float)t + b * (float)t * (float)t * (float)t); }
        }
        path.Add(control[^1]); return path.ToArray();
    }
    public D node_floor(Vector2 p, double depth)
    {
        double low = double.NegativeInfinity, high = double.PositiveInfinity;
        for (int dz = -1; dz <= 1; dz++) for (int dx = -1; dx <= 1; dx++)
        {
            double h = Height((double)p.X + dx * 24, (double)p.Y + dz * 24); if (!double.IsFinite(h)) return new();
            low = Math.Max(low, CaveDepthLimit.LowerFloor(h,max_depth,4 + Number(_active_context, "planning_depth_reserve"))); high = Math.Min(high, h - minimum_roof - 18);
        }
        if (low > high) return new();
        return new D { ["point"] = new Vector3(p.X, (float)Math.Clamp(Height(p.X, p.Y) - depth, low, high), p.Y), ["half_width"] = half_width, ["headroom"] = headroom, ["chamber_radius"] = 18.0, ["chamber_height"] = 18.0 };
    }
    public D route(D a, D b, Vector2[] controls) => route(a, b, controls, false, 0);
    public D route(D a, D b, Vector2[] controls, bool entry) => route(a, b, controls, entry, 0);
    public D route(D a, D b, Vector2[] controls, bool entry, double extra_depth_reserve)
        => route(a,b,controls,entry,extra_depth_reserve,Number(b,"junction_flat_radius",flat_radius));
    internal D route(D a,D b,Vector2[] controls,bool entry,double extra_depth_reserve,double end_flat_radius)
    {
        var path = curve(controls); float[] cover = System.Array.Empty<float>();
        if (entry)
        { double length = 0; var distances = new double[path.Length]; for (int i = 1; i < path.Length; i++) { length += path[i].DistanceTo(path[i - 1]); distances[i] = length; } cover = new float[path.Length]; for (int i = 0; i < path.Length; i++) cover[i] = (float)Smooth(0, .75, distances[i] / length); }
        double reserve = Math.Max(extra_depth_reserve, Number(_active_context, "planning_depth_reserve"));
        double startFlat=entry?0:Number(a,"junction_flat_radius",flat_radius);
        var solved = Solver is RouteSolver native ? native.solve(path, height, half_width, headroom, minimum_roof, CaveDepthLimit.Reserve(max_depth,reserve), maximum_grade, a["point"].AsVector3().Y, b["point"].AsVector3().Y, cover, startFlat, end_flat_radius)
            : Solver.Call("solve", path, height, half_width, headroom, minimum_roof, CaveDepthLimit.Reserve(max_depth,reserve), maximum_grade, a["point"].AsVector3().Y, b["point"].AsVector3().Y, cover, startFlat, end_flat_radius).AsGodotDictionary();
        if (!solved["valid"].AsBool()) return new();
        return new D { ["from"] = a["id"], ["to"] = b["id"], ["points"] = solved["points"], ["half_width"] = half_width, ["headroom"] = headroom, ["entrance"] = entry, ["maximum_grade"] = solved["maximum_grade"], ["minimum_measured_roof_m"] = solved["minimum_measured_roof_m"], ["maximum_measured_depth_m"] = solved["maximum_measured_depth_m"] };
    }
    // Conservative whole-route bounds: a distant route cannot conflict with any
    // of its constituent segments. Keep the original pair and probe ordering
    // for overlapping bounds so the first reported conflict is unchanged.
    private static Vector4 RouteBounds(Vector3[] points)
    {
        float minX=float.PositiveInfinity,maxX=float.NegativeInfinity,minZ=float.PositiveInfinity,maxZ=float.NegativeInfinity;
        foreach(var p in points)
        {
            minX=Math.Min(minX,p.X);maxX=Math.Max(maxX,p.X);
            minZ=Math.Min(minZ,p.Z);maxZ=Math.Max(maxZ,p.Z);
        }
        return new(minX,maxX,minZ,maxZ);
    }

    public bool supported_join(D candidate, A retained)
    {
        last_support_conflict = new D(); var points = candidate["points"].AsVector3Array();
        var bounds=OptimizeRouteJoins?RouteBounds(points):default;
        float minY=points.Length==0?0:points.Min(p=>p.Y),maxY=points.Length==0?0:points.Max(p=>p.Y);
        double candidateWidth=Number(candidate,"admission_half_width",Number(candidate,"half_width")),candidateRoom=Number(candidate,"admission_headroom",Number(candidate,"headroom"));
        foreach (var value in retained)
        {
            var edge = value.AsGodotDictionary(); var previous = edge["points"].AsVector3Array(); double clearance = candidateWidth + Number(edge,"admission_half_width",Number(edge,"half_width")) + 2;
            if(points.Length<2||previous.Length<2)continue;
            if(OptimizeRouteJoins)
            {
                var other=RouteBounds(previous);
                if(bounds.Y+clearance<other.X || bounds.X-clearance>other.Y ||
                    bounds.W+clearance<other.Z || bounds.Z-clearance>other.W)continue;
            }
            bool candidateFinite=candidate.TryGetValue("geological_path",out var candidateGeology)&&candidateGeology.AsBool();
            bool retainedFinite=edge.TryGetValue("geological_path",out var retainedGeology)&&retainedGeology.AsBool();
            bool finiteSupport=candidateFinite||retainedFinite;
            double maxSeparation=Math.Max(candidateRoom,Number(edge,"admission_headroom",Number(edge,"headroom")))+
                (finiteSupport?CaveField.SupportThickness:3);
            if(OptimizeRouteJoins&&(minY>=previous.Max(p=>p.Y)+maxSeparation||maxY<=previous.Min(p=>p.Y)-maxSeparation))continue;
            bool hybridJoin=Get(candidate,"hybrid_path",false).AsBool()&&Get(edge,"hybrid_path",false).AsBool();
            if(hybridJoin)
            {
                // The excavation envelope and the retained walking body are
                // different contracts. Widened walls may overlap safely; the
                // finite body supports must remain continuous in both ways.
                if(!CaveSupportClearance.CompatibleJoin(points,(float)Number(candidate,"half_width"),(float)Number(candidate,"headroom"),
                    previous,(float)Number(edge,"half_width"),(float)Number(edge,"headroom"),maximum_grade,
                    PredatorIsle.Player.PlayerTraversalProfile.GeneratedStep,ExhaustiveSupportAdmission))
                {
                    last_support_conflict=new D{["edge"]=edge["from"].AsString()+">"+edge["to"].AsString(),["reason"]="hybrid_support_envelope"};
                    return false;
                }
                continue;
            }
            if(candidateFinite&&retainedFinite&&!CaveSupportClearance.CompatibleJoin(points,(float)candidateWidth,(float)candidateRoom,
                previous,(float)Number(edge,"admission_half_width",Number(edge,"half_width")),
                (float)Number(edge,"admission_headroom",Number(edge,"headroom")),maximum_grade))
            {
                last_support_conflict=new D{["edge"]=edge["from"].AsString()+">"+edge["to"].AsString(),
                    ["reason"]="finite_support_envelope"};
                return false;
            }
            for (int i = 0; i < points.Length - 1; i++)
            {
                var a = points[i]; var b = points[i + 1]; var ab = Xz(b - a);
                double minX=Math.Min(a.X,b.X)-clearance,maxX=Math.Max(a.X,b.X)+clearance;
                double minZ=Math.Min(a.Z,b.Z)-clearance,maxZ=Math.Max(a.Z,b.Z)+clearance;
                for (int j = 0; j < previous.Length - 1; j++)
                {
                    var c = previous[j]; var d = previous[j + 1];
                    if (maxX < Math.Min(c.X, d.X) || minX > Math.Max(c.X, d.X) || maxZ < Math.Min(c.Z, d.Z) || minZ > Math.Max(c.Z, d.Z)) continue;
                    var cd = Xz(d - c);
                    for (int step = 0; step < 3; step++)
                    { double t = step * .5; var p = a.Lerp(b, (float)t); var q = Xz(p - c); double u = Math.Clamp(q.Dot(cd) / Math.Max(cd.LengthSquared(), .000001), 0, 1); if ((q - cd * (float)u).Length() >= clearance) continue; double separation = Math.Abs(p.Y - Lerp(c.Y, d.Y, u)); if (Conflict(separation, p, edge)) return false; }
                    for (int step = 0; step < 3; step++)
                    { double u = step * .5; var p = c.Lerp(d, (float)u); var q = Xz(p - a); double t = Math.Clamp(q.Dot(ab) / Math.Max(ab.LengthSquared(), .000001), 0, 1); if ((q - ab * (float)t).Length() >= clearance) continue; double separation = Math.Abs(p.Y - Lerp(a.Y, b.Y, t)); if (Conflict(separation, p, edge)) return false; }
                }
            }
            bool Conflict(double separation, Vector3 point, D e)
            { if (separation <= .35 || separation >= maxSeparation) return false; last_support_conflict = new D { ["point"] = point, ["separation"] = separation, ["edge"] = e["from"].AsString() + ">" + e["to"].AsString() }; return true; }
        }
        return true;
    }
    public D _build(Vector2I cell)
    {
        D result=new();
        foreach(var stage in BuildRegionData(cell,value=>result=value))CaveJobCancellation.Checkpoint();
        return result;
    }
    private IEnumerable<string> BuildRegionData(Vector2I cell,Action<D> complete)
    {
        LastGenerationProfile=new D{["region"]=cell};
        var empty = new D { ["id"] = cell, ["nodes"] = new A(), ["edges"] = new A(), ["entrances"] = new A(), ["valid"] = false, ["reason"] = "no_admitted_dry_return_route" };
        if (!Valid(height) || !Valid(water) || !double.IsFinite(max_depth) ||
            (max_depth >= 0 && (max_depth < 80 || max_depth > 10000)) || max_depth < -10000) { complete(empty);yield break; }
        // Activity is independent of entrance count; the local geological draw
        // allows adjacent regions to differ instead of filling entire 3x3 blocks.
        if (random(cell,17) > activity) { empty["reason"]="inactive_geology"; complete(empty);yield break; }
        var center = ((Vector2)cell + new Vector2((float)(.4 + .2 * random(cell, 1)), (float)(.4 + .2 * random(cell, 2)))) * (float)REGION_METRES;
        var nodes = new A(); var edges = new A(); var entrances = new A();
        var planner = new RegionGrowth(this,cell,center,nodes,edges,entrances);
        foreach(string stage in planner.BuildSteps())yield return stage;
        if (planner.Failure.Length>0) { empty["reason"]=planner.Failure;empty["rejected_growth_candidates"]=planner.Rejections;empty["deepest_world_y"]=double.IsFinite(planner.Deepest)?planner.Deepest:0;empty["rejected_traversal_reasons"]=Get(LastGenerationProfile,"rejected_traversal_reasons",new D()).AsGodotDictionary().Duplicate();complete(empty);yield break; }
        var result = new D { ["id"] = cell, ["center"] = center, ["nodes"] = nodes, ["edges"] = edges, ["entrances"] = entrances, ["valid"] = true, ["reason"] = "", ["default_biome_id"] = 0, ["geology"] = Math.Min(5, (int)(random(cell, 102) * 6)) };
        result["procedural_growth"]=true;
        result["geology_first"]=false;
        result["traversability_first"]=true;
        result["cave_algorithm_revision"]=CaveTraversalPlan.AlgorithmRevision;
        result["geological_stratigraphy"]=true;
        result["geological_seed"]=seed_id;
        result["geological_volumes"]=planner.Volumes;
        result["geological_remnants"]=planner.Remnants;
        result["natural_surface_openings"]=planner.SurfaceOpenings;
        result["geological_components"]=planner.Components;
        result["geological_material_samples"]=planner.MaterialSamples;
        result["geological_budget_reached"]=planner.BudgetReached;
        result["return_anchor"]=planner.ReturnAnchor;
        result["geological_shafts"]=planner.Shafts;
        result["deepest_world_y"]=planner.Deepest;
        result["target_floor_y"]=planner.TargetFloor;
        result["depth_extent_kind"]="connected_walkable_floor";
        result["walkable_loops"]=planner.Loops;
        result["rejected_growth_candidates"]=planner.Rejections;
        result["rejected_traversal_reasons"]=Get(LastGenerationProfile,"rejected_traversal_reasons",new D()).AsGodotDictionary().Duplicate();
        if(geological_morphology)
        {
            result["cross_section_style"]=result["geology"];
            // Explicit graph branches and loops replace the old short bypass template.
            result["fracture_passages"]=new A();
            int ordinal=0;
            foreach(var raw in edges)
            {
                var edge=raw.AsGodotDictionary();
                edge["profile_phase"]=random(cell, 52000 + ordinal++) * Math.Tau;
                edge["procedural_profile"]=true;
            }
        }
        if(region_decorator.Target is CaveHiveNetwork decoration&&region_decorator.Method==nameof(CaveHiveNetwork.decorate))result=decoration.decorate(result,_active_context);else if(Valid(region_decorator))result=region_decorator.Call(result,_active_context).AsGodotDictionary();
        if (chamber_variety && !Get(result,"geology_first",false).AsBool() && !Get(result,"traversability_first",false).AsBool() && !result.ContainsKey("pockets")) { result["pockets"] = Profiles.make(result, height, seed_id, max_depth, minimum_roof); result["pocket_passages"] = Profiles.passages(result, result["pockets"].AsGodotArray()); }
        if(seepage_density>0)result["pools"]=Basins.make(result,seed_id,seepage_density);if(region_finalizer.Target is CaveBiomeRegions finalizer&&region_finalizer.Method==nameof(CaveBiomeRegions.decorate))result=finalizer.decorate(result);else if(Valid(region_finalizer))result=region_finalizer.Call(result).AsGodotDictionary();
        // Geological CSG is immutable after formation. Biome-specific lakes,
        // ice, magma and colony features remain explicit secondary products.
        complete(result);
    }
    private sealed class RegionCursor(Vector2I cell)
    {
        internal readonly Vector2I Cell=cell;
        internal IEnumerator<string> Steps=null!;
        internal D? Result;
    }
    private RegionCursor? regionCursor;
    internal string GenerationStage {get;private set;}="idle";
    internal long RegionalSlices {get;private set;}
    internal void CancelPendingRegion()
    {
        regionCursor?.Steps.Dispose();regionCursor=null;GenerationStage="idle";
    }
    // The caller must own this network and must not import the region whose
    // incremental cursor is active. Products come from an identically
    // configured worker and are consumed in the original canonical order.
    internal bool ImportCompletedRegion(Vector2I cell,D data)
    {
        if(regionCursor?.Cell==cell||_regions.ContainsKey(cell))return false;
        if(!data.ContainsKey("id")||data["id"].AsVector2I()!=cell)
            throw new ArgumentException("Precomputed cave region identity mismatch");
        if(_ring.Count>=32){var expired=_ring.Dequeue();_regions.Remove(expired);regionPayloadBytes.Remove(expired);}
        _ring.Enqueue(cell);_regions[cell]=data;return true;
    }
    public D region(Vector2I cell)
    {
        D result;
        while(!TryRegion(cell,0,out result)) { }
        return result;
    }
    internal bool TryRegion(Vector2I cell,double milliseconds,out D result)
    {
        CaveJobCancellation.Checkpoint();
        if(_regions.ContainsKey(cell)){result=_regions[cell].AsGodotDictionary();return true;}
        if(regionCursor is null||regionCursor.Cell!=cell)
        {
            CancelPendingRegion();
            var next=new RegionCursor(cell);
            next.Steps=RegionSteps(cell,value=>next.Result=value).GetEnumerator();regionCursor=next;
        }
        var cursor=regionCursor;long began=System.Diagnostics.Stopwatch.GetTimestamp();
        try
        {
            do
            {
                CaveJobCancellation.Checkpoint();
                if(!cursor.Steps.MoveNext())
                {
                    result=cursor.Result??throw new InvalidOperationException("Regional discovery ended without a result");
                    CancelPendingRegion();return true;
                }
                GenerationStage=cursor.Steps.Current;
            }while(milliseconds<=0||System.Diagnostics.Stopwatch.GetElapsedTime(began).TotalMilliseconds<milliseconds);
            RegionalSlices++;result=new();return false;
        }
        catch {CancelPendingRegion();throw;}
    }
    private IEnumerable<string> RegionSteps(Vector2I cell,Action<D> complete)
    {
        double width=half_width,room=headroom,flat=flat_radius;
        _active_context=region_context.Target is CaveHiveNetwork context&&region_context.Method==nameof(CaveHiveNetwork.context)?context.context(cell):Valid(region_context)?region_context.Call(cell).AsGodotDictionary():new D();
        half_width=Number(_active_context,"half_width",half_width);headroom=Number(_active_context,"headroom",headroom);flat_radius=Number(_active_context,"flat_radius",flat_radius);
        D data=new();
        try
        {
            foreach(string stage in BuildRegionData(cell,value=>data=value))yield return stage;
            if(_active_context.ContainsKey("render_style"))data["render_style"]=_active_context["render_style"];
            if(_active_context.ContainsKey("hive_region"))data["hive_region"]=_active_context["hive_region"];
        }
        finally {half_width=width;headroom=room;flat_radius=flat;_active_context=new D();}
        // Account for a completed numerical product on its worker, before it
        // can be transferred to the main-thread shared region cache.
        long bytes=TrackRegionPayloadBytes?TerrainPayloadMemory.Estimate(data):0;
        if(_ring.Count>=32){var expired=_ring.Dequeue();_regions.Remove(expired);regionPayloadBytes.Remove(expired);}
        _ring.Enqueue(cell);_regions[cell]=data;if(bytes>0)regionPayloadBytes[cell]=bytes;complete(data);
    }
    public D connection(Vector2I first,Vector2I second)
    {
        var links=connections(first,second);return links.Count>0?links[0].AsGodotDictionary():new();
    }
    public A connections(Vector2I first,Vector2I second)
    {
        var result=new A();
        if(Math.Abs((long)first.X-second.X)+Math.Abs((long)first.Y-second.Y)!=1)return result;
        if(first.X>second.X||first.X==second.X&&first.Y>second.Y)(first,second)=(second,first);
        var a=region(first);var b=region(second);
        if(Get(a,"geology_first",false).AsBool() && Get(b,"geology_first",false).AsBool())
            return GeologicalConnections(first,second,a,b);
        var primary=connection_at(first,second,result,false);
        if(primary.Count==0)return result;
        result.Add(primary);
        if(random(first,75000+second.X*23L+second.Y*37L)<.35)
        {
            var secondary=connection_at(first,second,result,true);
            if(secondary.Count>0)result.Add(secondary);
        }
        return result;
    }
    private D connection_at(Vector2I first, Vector2I second,A existing,bool secondary)
    {
        if (Math.Abs((long)first.X - second.X) + Math.Abs((long)first.Y - second.Y) != 1) return new(); if (first.X > second.X || first.X == second.X && first.Y > second.Y) (first, second) = (second, first);
        var a = region(first); var b = region(second); if (!a["valid"].AsBool() || !b["valid"].AsBool()) return new();
        var protectedEdges = Items(a, "edges").Duplicate(); protectedEdges.AddRange(Items(b, "edges"));protectedEdges.AddRange(existing);
        foreach (var data in new[] { a, b })
        {
            protectedEdges.AddRange(Items(data, "pocket_passages")); protectedEdges.AddRange(Profiles.protected_edges(Items(data, "pockets"))); var beds = new A();
            foreach (var value in Items(data, "pools")) { var pool = value.AsGodotDictionary(); var guard = pool["bed"].AsGodotDictionary().Duplicate(); guard["chamber_radius"] = pool["radius"]; beds.Add(guard); beds.AddRange(Items(pool, "bank_lobes")); protectedEdges.AddRange(Items(pool, "stream_edges")); }
            protectedEdges.AddRange(Profiles.protected_edges(beds));
            // The walking route may join a cavern at its existing floor, but
            // must not split an elevated gallery or undermine another floor.
            foreach(var item in Items(data,"geological_volumes"))
            {
                var v=item.AsGodotDictionary();var start=v["a"].AsVector3();var end=v["b"].AsVector3();
                double radius=Number(v,"radius"),height=Number(v,"height");
                if(Get(v,"kind",0).AsInt32() is 4 or 7){start.Y-=(float)height;end.Y-=(float)height;height*=2;}
                protectedEdges.Add(new D{["from"]=v["parent"],["to"]=v["parent"],["points"]=new[]{start,end},["half_width"]=radius,["headroom"]=height});
            }
        }
        double reserve = Get(a, "cave_family", -1).AsInt32() == 7 || Get(b, "cave_family", -1).AsInt32() == 7 ? 2 : 0;
        // The canonical owner chooses a shared depth and a bounded set of
        // endpoint pairs by geometry, not a fixed array index or level.
        bool boundedHybrid=Get(a,"traversability_first",false).AsBool()&&Get(b,"traversability_first",false).AsBool();
        bool EndpointEligible(D node)=>Get(node,"level",-1).AsInt32()>=0&&(!boundedHybrid||
            CaveTraversalPlan.FitsConnection(first,second,new[]{node["point"].AsVector3()},(float)half_width+24));
        // Select the shared depth and finite candidate budget from eligible
        // endpoints. Taking eight unrestricted pairs first could spend the
        // entire budget on deep inland nodes that can never fit this border.
        var left=Items(a,"nodes").Select(v=>v.AsGodotDictionary()).Where(EndpointEligible).ToArray();
        var right=Items(b,"nodes").Select(v=>v.AsGodotDictionary()).Where(EndpointEligible).ToArray();
        if(left.Length==0||right.Length==0)return new();
        double low=Math.Max(left.Min(v=>v["point"].AsVector3().Y),right.Min(v=>v["point"].AsVector3().Y));
        double high=Math.Min(left.Max(v=>v["point"].AsVector3().Y),right.Max(v=>v["point"].AsVector3().Y));
        double fraction=Math.Pow(random(first,73000+second.X*19L+second.Y*31L),1.8);
        double target=Lerp(low,Math.Max(low,high),secondary?(fraction<.5?.78:.17):fraction);
        string previousFrom=existing.Count>0?existing[0].AsGodotDictionary()["from"].AsString():"";
        string previousTo=existing.Count>0?existing[0].AsGodotDictionary()["to"].AsString():"";
        var candidates=(from fromNode in left from toNode in right
            let p=fromNode["point"].AsVector3() let q=toNode["point"].AsVector3()
            let distance=Xz(p).DistanceTo(Xz(q))
            let flat=Number(fromNode,"junction_flat_radius",flat_radius)+Number(toNode,"junction_flat_radius",flat_radius)
            let portPair=Get(fromNode,"boundary_pair","").AsString()
            let matchingPort=portPair.Length>0&&portPair==Get(toNode,"boundary_pair","").AsString()
            where distance>flat+20 && Math.Abs(p.Y-q.Y)<maximum_grade*(distance-flat)*.95 && (!secondary||(fromNode["id"].AsString()!=previousFrom&&toNode["id"].AsString()!=previousTo))
            orderby (matchingPort?-100000:0)+distance+Math.Abs(p.Y-target)*1.5+Math.Abs(q.Y-target)*1.5+Math.Abs(p.Y-q.Y)*3
            select (fromNode,toNode)).Take(8);
        foreach(var pair in candidates)
        {
            var p=Xz(pair.fromNode["point"].AsVector3());var q=Xz(pair.toNode["point"].AsVector3());
            foreach(var control in ConnectorCurves(p,q))
            {
                var solved=route(pair.fromNode,pair.toNode,control,false,reserve);
                if(solved.Count==0)continue;
                bool hybrid=Get(a,"traversability_first",false).AsBool()&&Get(b,"traversability_first",false).AsBool();
                if(hybrid)
                {
                    var points=solved["points"].AsVector3Array();
                    if(!CaveSupportClearance.Compatible(points,(float)half_width,(float)headroom,maximum_grade,PredatorIsle.Player.PlayerTraversalProfile.GeneratedStep,ExhaustiveSupportAdmission)||
                        !CaveTraversalPlan.FitsConnection(first,second,points,(float)half_width+24))continue;
                    solved["hybrid_path"]=true;solved["geological_path"]=true;
                    solved["admission_half_width"]=half_width;solved["admission_headroom"]=headroom;
                }
                // The candidate must carry its actual support contract before
                // admission; otherwise this call uses the old 35 cm legacy
                // tolerance and cannot protect the final connector facets.
                if(!supported_join(solved,protectedEdges))continue;
                solved["id"]=FormattableString.Invariant($"{first.X}:{first.Y}>{second.X}:{second.Y}{(secondary?":secondary":"")}");
                if(geological_morphology){solved["cross_section_style"]=Get(a,"cross_section_style",0);solved["procedural_profile"]=true;solved["profile_phase"]=random(first,74000+second.X*19L+second.Y*31L)*Math.Tau;}
                if(hybrid){solved["cross_section_style"]=8+Get(a,"cross_section_style",0).AsInt32();solved["retain_cross_section_style"]=true;}
                return solved;
            }
        }
        return new();

        IEnumerable<Vector2[]> ConnectorCurves(Vector2 p,Vector2 q)
        {
            var side=(q-p).Orthogonal();
            foreach(double offset in new[]{0d,.14,-.14})yield return new[]{p,(p+q)*.5f+side*(float)offset,q};
        }
    }
}

