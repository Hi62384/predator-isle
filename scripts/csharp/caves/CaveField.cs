using Godot;
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using A = Godot.Collections.Array;
using D = Godot.Collections.Dictionary;

namespace PredatorIsle.Caves;

/// <summary>Worker-owned sparse cave field. Sampling uses native .NET collections and doubles.</summary>
public partial class CaveField : RefCounted, ICaveField
{
    internal const double BinMetres = 16, Far = 4;
    // The production collision lattice is 2m. At the supported 50% maximum
    // grade, a tetrahedral edge spans up to 2*(1+sqrt(2)*.5)=3.415m in
    // floor-relative height. A thinner slab can lose both crossings between
    // equal-sign corners and join its underside through the walking surface.
    internal const double SupportThickness = 4;
    internal List<Vector2> Directions = new(), Dimensions = new();
    internal List<Vector3> Begins = new(), Ends = new();
    internal List<double> SpanSquared = new(), SpanLength = new(), ArchHeight = new(), ArchCenter = new(), ArchScale = new(), EndpointGrades = new();
    internal List<byte> Kinds = new(), Styles = new();
    internal uint GeologicalSeed;
    internal bool StratigraphyEnabled;
    internal List<CaveErosionPlan.CrossSection> GeologicalSections=new();
    private readonly record struct LargeFeature(int Index, Vector3I First, Vector3I Last);
    private Dictionary<Vector3I,List<LargeFeature>> largeBins=new();
    private readonly Dictionary<Vector3I,List<int>> resolvedBins=new();
    internal Dictionary<Vector3I, List<int>> Bins = new(), ThermalBins = new();
    internal Dictionary<string, List<Vector2>> BiomeFields = new();
    private bool geometryShared;
    // Does not retain a worker or its height callable. A snapshot can survive
    // the discovery worker switching regions, or the cache evicting a bundle.
    internal sealed class CompiledGeometry
    {
        internal readonly List<Vector2> Directions;
        internal readonly List<Vector2> Dimensions;
        internal readonly List<Vector3> Begins;
        internal readonly List<Vector3> Ends;
        internal readonly List<double> SpanSquared;
        internal readonly List<double> SpanLength;
        internal readonly List<double> ArchHeight;
        internal readonly List<double> ArchCenter;
        internal readonly List<double> ArchScale;
        internal readonly List<double> EndpointGrades;
        internal readonly List<byte> Kinds;
        internal readonly List<byte> Styles;
        internal readonly uint GeologicalSeed;
        internal readonly bool StratigraphyEnabled;
        internal readonly List<CaveErosionPlan.CrossSection> GeologicalSections;
        internal readonly Dictionary<Vector3I,List<int>> Bins;
        private readonly Dictionary<Vector3I,List<LargeFeature>> largeBins;
        internal void AdoptLargeBins(CaveField target) => target.largeBins=largeBins;
        internal readonly Dictionary<Vector3I,List<int>> ThermalBins;
        internal readonly Dictionary<string,List<Vector2>> BiomeFields;
        internal readonly D chunks;
        internal readonly D _biome_assignment;
        internal readonly D _biome_locks;
        internal readonly A _protected_shores;
        internal readonly A precise_shores;
        internal readonly D floor_relief;
        internal readonly A thermal_sources;
        internal readonly long SpatialReferences;
        internal readonly long references;
        internal readonly long thermal_references;
        internal CompiledGeometry(CaveField f)
        {
            Directions=f.Directions;
            Dimensions=f.Dimensions;
            Begins=f.Begins;
            Ends=f.Ends;
            SpanSquared=f.SpanSquared;
            SpanLength=f.SpanLength;
            ArchHeight=f.ArchHeight;
            ArchCenter=f.ArchCenter;
            ArchScale=f.ArchScale;
            EndpointGrades=f.EndpointGrades;
            Kinds=f.Kinds;
            Styles=f.Styles;
            GeologicalSeed=f.GeologicalSeed;
            StratigraphyEnabled=f.StratigraphyEnabled;
            GeologicalSections=f.GeologicalSections;
            Bins=f.Bins;
            largeBins=f.largeBins;
            ThermalBins=f.ThermalBins;
            BiomeFields=f.BiomeFields;
            chunks=f.chunks;
            _biome_assignment=f._biome_assignment;
            _biome_locks=f._biome_locks;
            _protected_shores=f._protected_shores;
            precise_shores=f.precise_shores;
            floor_relief=f.floor_relief;
            thermal_sources=f.thermal_sources;
            SpatialReferences=f.SpatialReferences;
            references=f.references;
            thermal_references=f.thermal_references;
        }
    }
    internal CompiledGeometry ShareGeometry()
    {
        geometryShared=true;
        return new CompiledGeometry(this);
    }
    internal void AdoptGeometry(CompiledGeometry geometry,Callable surface)
    {
        InvalidatePacked();
        Directions=geometry.Directions;
        Dimensions=geometry.Dimensions;
        Begins=geometry.Begins;
        Ends=geometry.Ends;
        SpanSquared=geometry.SpanSquared;
        SpanLength=geometry.SpanLength;
        ArchHeight=geometry.ArchHeight;
        ArchCenter=geometry.ArchCenter;
        ArchScale=geometry.ArchScale;
        EndpointGrades=geometry.EndpointGrades;
        Kinds=geometry.Kinds;
        Styles=geometry.Styles;
        GeologicalSeed=geometry.GeologicalSeed;
        StratigraphyEnabled=geometry.StratigraphyEnabled;
        GeologicalSections=geometry.GeologicalSections;
        Bins=geometry.Bins;
        geometry.AdoptLargeBins(this);
        ThermalBins=geometry.ThermalBins;
        BiomeFields=geometry.BiomeFields;
        chunks=geometry.chunks;
        _biome_assignment=geometry._biome_assignment;
        _biome_locks=geometry._biome_locks;
        _protected_shores=geometry._protected_shores;
        precise_shores=geometry.precise_shores;
        floor_relief=geometry.floor_relief;
        thermal_sources=geometry.thermal_sources;
        SpatialReferences=geometry.SpatialReferences;
        references=geometry.references;
        thermal_references=geometry.thermal_references;
        geometryShared=true;
        height=surface;
    }
    private void DetachGeometry(bool copy)
    {
        if(!geometryShared)return;
        geometryShared=false;
        Directions=copy?new List<Vector2>(Directions):new();
        GeologicalSections=copy?new List<CaveErosionPlan.CrossSection>(GeologicalSections):new();
        Dimensions=copy?new List<Vector2>(Dimensions):new();
        Begins=copy?new List<Vector3>(Begins):new();
        Ends=copy?new List<Vector3>(Ends):new();
        SpanSquared=copy?new List<double>(SpanSquared):new();
        SpanLength=copy?new List<double>(SpanLength):new();
        ArchHeight=copy?new List<double>(ArchHeight):new();
        ArchCenter=copy?new List<double>(ArchCenter):new();
        ArchScale=copy?new List<double>(ArchScale):new();
        EndpointGrades=copy?new List<double>(EndpointGrades):new();
        Kinds=copy?new List<byte>(Kinds):new();
        Styles=copy?new List<byte>(Styles):new();
        Bins=copy?CloneBuckets(Bins):new();
        largeBins=copy?CloneBuckets(largeBins):new();
        ThermalBins=copy?CloneBuckets(ThermalBins):new();
        BiomeFields=copy?CloneBuckets(BiomeFields):new();
        chunks=copy?chunks.Duplicate(true):new();
        _biome_assignment=copy?_biome_assignment.Duplicate(true):new();
        _biome_locks=copy?_biome_locks.Duplicate(true):new();
        _protected_shores=copy?_protected_shores.Duplicate(true):new();
        precise_shores=copy?precise_shores.Duplicate(true):new();
        floor_relief=copy?floor_relief.Duplicate(true):new();
        thermal_sources=copy?thermal_sources.Duplicate(true):new();
        InvalidatePacked();
    }
    private static Dictionary<K,List<V>> CloneBuckets<K,V>(Dictionary<K,List<V>> source) where K:notnull
    {
        var result=new Dictionary<K,List<V>>(source.Count,source.Comparer);
        foreach(var entry in source)result.Add(entry.Key,new List<V>(entry.Value));
        return result;
    }
    private readonly Dictionary<Vector2, double> _heightMemo = new();
    // Retain hot X/Z columns across the capacity boundary instead of invalidating
    // the entire cache mid-cave (normal and lattice probes revisit these columns).
    private readonly Queue<Vector2> _heightOrder = new();
    private readonly Dictionary<string, Variant> _packed = new();
    private Callable _height;
    private Func<double,double,double>? _sampleHeight;
    internal long SpatialReferences;
    public D chunks { get; set; } = new();
    public D _biome_assignment { get; set; } = new();
    internal CaveBiomeSelection.WeightSampler? CompilationWeights;
    public D _biome_locks { get; set; } = new();
    public A _protected_shores { get; set; } = new();
    public A precise_shores { get; set; } = new();
    public D floor_relief { get; set; } = new();
    public A thermal_sources { get; set; } = new();
    public bool continuous_route_floors { get; set; } = true;
    public bool cache_height_samples { get; set; } = true;
    internal bool PruneDistantFeatures{get;set;}=true;
    internal bool CacheCompilationWeights{get;set;}=true;
    public bool enable_thermal_sources { get; set; } = true;
    public double maximum_depth { get; set; } = 400;
    public double minimum_roof { get; set; } = 10;
    public double opening_rock_cover { get; set; }
    public long references { get; set; }
    public long thermal_references { get; set; }
    public Callable height { get => _height; set { _height = value; _sampleHeight=CaveHeightSampler.Bind(value); _heightMemo.Clear(); _heightOrder.Clear(); } }
    public A PreciseShores => precise_shores;
    public double Sample(Vector3 p) => sample(p);
    public Vector3 Normal(Vector3 p) => normal(p);
    public bool HasChunk(Vector3I p) => has_chunk(p);
    public virtual bool HasSurfaceColumn(Vector2I column) => false;
    private double SampleHeight(double x,double z)=>_sampleHeight is not null?_sampleHeight(x,z):_height.Call(x,z).AsDouble();
    public virtual double SurfaceHeight(Vector2 point) => SampleHeight(point.X, point.Y);
    public virtual bool has_chunk(Vector3I key) => chunks.ContainsKey(key);
    public Vector3I cell(Vector3 p) => new((int)Math.Floor(p.X / 64.0), (int)Math.Floor(p.Y / 64.0), (int)Math.Floor(p.Z / 64.0));
    public Vector3I bin_cell(Vector3 p) => new((int)Math.Floor(p.X / BinMetres), (int)Math.Floor(p.Y / BinMetres), (int)Math.Floor(p.Z / BinMetres));

    // Retain packed snapshots for transitional callers. Repeated scalar property reads must not copy entire arrays.
    private Variant Packed<T>(string name, List<T> values, Func<T[], Variant> pack)
    {
        if (!_packed.TryGetValue(name, out var result)) _packed[name] = result = pack(values.ToArray());
        return result;
    }
    public override Variant _Get(StringName property) => property.ToString() switch
    {
        "begins" => Packed("begins", Begins, a => a), "ends" => Packed("ends", Ends, a => a),
        "directions" => Packed("directions", Directions, a => a), "dimensions" => Packed("dimensions", Dimensions, a => a),
        "span_squared" => Packed("span_squared", SpanSquared, a => a), "span_length" => Packed("span_length", SpanLength, a => a),
        "arch_height" => Packed("arch_height", ArchHeight, a => a), "arch_center" => Packed("arch_center", ArchCenter, a => a),
        "arch_scale" => Packed("arch_scale", ArchScale, a => a), "endpoint_grades" => Packed("endpoint_grades", EndpointGrades, a => a),
        "kinds" => Packed("kinds", Kinds, a => a), "styles" => Packed("styles", Styles, a => a),
        "bins" => PackedFeatureBins(), "thermal_bins" => PackedBins("thermal_bins", ThermalBins),
        "_biome_fields" => PackedBiomes(), _ => default
    };
    private Variant PackedFeatureBins()
    {
        if(largeBins.Count==0)return PackedBins("bins",Bins);
        if(_packed.TryGetValue("bins",out var cached))return cached;
        var result=new D();
        foreach(var (key,features) in Bins)result[key]=features.ToArray();
        // Compatibility snapshot only. Runtime meshing and GPU packing query
        // the bounded native index directly and never expand the entire field.
        foreach(var coarse in largeBins.Keys)
        {
            var first=coarse*4;
            for(int z=0;z<4;z++)
            for(int y=0;y<4;y++)
            for(int x=0;x<4;x++)
            {
                var key=first+new Vector3I(x,y,z);
                if(TryGetBin(key,out var features))result[key]=features.ToArray();
            }
        }
        _packed["bins"]=result;
        return result;
    }

    private Variant PackedBins(string key, Dictionary<Vector3I, List<int>> source)
    {
        if (_packed.TryGetValue(key, out var value)) return value;
        var result = new D(); foreach (var pair in source) result[pair.Key] = pair.Value.ToArray();
        _packed[key] = result; return result;
    }
    private Variant PackedBiomes()
    {
        if (_packed.TryGetValue("_biome_fields", out var value)) return value;
        var result = new D(); foreach (var pair in BiomeFields) result[pair.Key] = pair.Value.ToArray();
        _packed["_biome_fields"] = result; return result;
    }
    internal void InvalidatePacked()
    {
        foreach (var value in _packed.Values) value.Dispose();
        _packed.Clear();
        resolvedBins.Clear();
    }
    protected override void Dispose(bool disposing)
    {
        // Godot does not send NOTIFICATION_PREDELETE to C# RefCounted scripts.
        // Release only this worker's packed snapshots and resolved-bin cache;
        // compiled geometry may still belong to other fields or the stream cache.
        // Finalization leaves managed Variant owners to their own finalizers.
        try { if (disposing) InvalidatePacked(); }
        finally { base.Dispose(disposing); }
    }
    public void clear()
    {
        DetachGeometry(false);
        GeologicalSeed = 0; StratigraphyEnabled=false; GeologicalSections.Clear(); SpatialReferences = 0; precise_shores.Clear(); floor_relief.Clear(); thermal_sources.Clear(); ThermalBins.Clear(); thermal_references = 0;
        Directions.Clear(); SpanSquared.Clear(); SpanLength.Clear(); ArchHeight.Clear(); ArchCenter.Clear(); ArchScale.Clear(); Begins.Clear(); Ends.Clear(); Dimensions.Clear(); Kinds.Clear(); Styles.Clear(); EndpointGrades.Clear(); _heightMemo.Clear(); _heightOrder.Clear(); Bins.Clear(); largeBins.Clear(); chunks.Clear(); references = 0;
        _biome_assignment = new(); BiomeFields.Clear(); _biome_locks = new(); _protected_shores.Clear(); InvalidatePacked();
    }
    public double ground_height(Vector3 p)
    {
        if (!cache_height_samples) return SampleHeight(p.X, p.Z);
        var key = new Vector2(p.X, p.Z);
        if (_heightMemo.TryGetValue(key, out double value)) return value;
        value = SampleHeight(p.X, p.Z);
        // FIFO eviction preserves the last 8,191 columns when a new height is
        // requested. The old all-or-nothing Clear() caused repeated full terrain
        // evaluations during larger cave/normal meshes in every cave biome.
        while (_heightMemo.Count >= 8192 && _heightOrder.Count > 0)
            _heightMemo.Remove(_heightOrder.Dequeue());
        _heightMemo[key] = value;
        _heightOrder.Enqueue(key);
        return value;
    }
    public bool protected_shore(Vector3 point, double radius, double low, double high)
    {
        foreach (var item in _protected_shores)
        {
            var shore = item.AsGodotDictionary();
            if (high <= Num(shore, "low") || low >= Num(shore, "high")) continue;
            var center = shore["center"].AsVector3(); var q = new Vector2(Math.Abs(point.X - center.X), Math.Abs(point.Z - center.Z));
            var closest = (q - Vector2.One * (float)radius).Max(Vector2.Zero); var farthest = q + Vector2.One * (float)radius;
            if (closest.Length() <= Num(shore, "outer") && farthest.Length() >= Num(shore, "inner")) return true;
        }
        return false;
    }
    public bool append_feature(Vector3 a, Vector3 b, Vector2 size, int kind) => append_feature(a, b, size, kind, 0);
    public bool append_feature(Vector3 a, Vector3 b, Vector2 size, int kind, int style)
    {
        DetachGeometry(true);
        if (kind is < 0 or > 7 || kind==7 && style<8 || !a.IsFinite() || !b.IsFinite() || !size.IsFinite() || size.X <= 0 || size.Y <= 0 || Begins.Count >= 65536) return false;
        if(!TryMeasureIndex(a,b,size,kind,style,out var first,out var last,out var firstChunk,out var lastChunk,
            out bool large,out long indexReferences)||SpatialReferences+indexReferences>2097152)return false;
        SpatialReferences+=indexReferences;
        var ab = new Vector2(b.X - a.X, b.Z - a.Z); Directions.Add(ab); SpanSquared.Add(Math.Max(ab.LengthSquared(), .000001)); SpanLength.Add(ab.Length()); ArchHeight.Add(kind is 4 or 5 or 7?size.Y:size.Y * .6); ArchCenter.Add(kind is 4 or 5 or 7?0:size.Y * .4); ArchScale.Add(Math.Min(size.X, kind is 4 or 5 or 7?size.Y:size.Y * .6));
        int feature = Begins.Count; GeologicalSections.Add(default); Begins.Add(a); Ends.Add(b); Dimensions.Add(size); Kinds.Add((byte)kind); Styles.Add((byte)(style==CavePassageProfile.RockStyle&&kind is 0 or 2 or 4?style:Math.Clamp(style,0,15)));
        if (continuous_route_floors) { EndpointGrades.Add(double.PositiveInfinity); EndpointGrades.Add(double.PositiveInfinity); }
        foreach (var weights in BiomeFields.Values) weights.Add(Vector2.Zero);

        for (int z = firstChunk.Z; z <= lastChunk.Z; z++) for (int y = firstChunk.Y; y <= lastChunk.Y; y++) for (int x = firstChunk.X; x <= lastChunk.X; x++) chunks[new Vector3I(x, y, z)] = true;
        if(large)
        {
            var item=new LargeFeature(feature,first,last);
            for(int z=firstChunk.Z;z<=lastChunk.Z;z++)
            for(int y=firstChunk.Y;y<=lastChunk.Y;y++)
            for(int x=firstChunk.X;x<=lastChunk.X;x++)
            {
                var key=new Vector3I(x,y,z);
                if(!largeBins.TryGetValue(key,out var bucket))largeBins[key]=bucket=new();
                bucket.Add(item);
            }
        }
        else for (int z = first.Z; z <= last.Z; z++) for (int y = first.Y; y <= last.Y; y++) for (int x = first.X; x <= last.X; x++)
        {
            var key = new Vector3I(x, y, z); if (!Bins.TryGetValue(key, out var bucket)) Bins[key] = bucket = new(); bucket.Add(feature);
        }
        InvalidatePacked(); return true;
    }
    internal bool SetGeologicalSection(int feature,CaveErosionPlan.CrossSection section)
    {
        if(feature<0 || feature>=Begins.Count || Kinds[feature] is not (4 or 5 or 7) ||
            Styles[feature]<8||CavePassageProfile.RockVolume(Kinds[feature],Styles[feature]))return false;
        if(!section.BedNormal.IsFinite() || !section.FaultNormal.IsFinite() || !section.Limits.IsFinite() || !section.Aperture.IsFinite())return false;
        if(!section.Enabled && (section.BedNormal!=Vector3.Zero || section.FaultNormal!=Vector3.Zero || section.Limits!=Vector4.Zero))return false;
        if(section.Enabled && (Math.Abs(section.BedNormal.LengthSquared()-1)>.002 || Math.Abs(section.FaultNormal.LengthSquared()-1)>.002 ||
            section.Limits.X<.15f || section.Limits.Y<.15f || section.Limits.Z<.15f || section.Limits.W<.15f ||
            section.Limits.X>2 || section.Limits.Y>2 || section.Limits.Z>2 || section.Limits.W>2))return false;
        if(section.Aperture!=Vector2.Zero && (section.Aperture.X<.35f || section.Aperture.Y<.35f ||
            section.Aperture.X>1 || section.Aperture.Y>1 || Math.Max(section.Aperture.X,section.Aperture.Y)!=1))return false;
        DetachGeometry(true);GeologicalSections[feature]=section;return true;
    }

    internal static bool FitsSpatialIndex(Vector3 a,Vector3 b,Vector2 size,int kind,int style=0)=>
        TryMeasureIndex(a,b,size,kind,style,out _,out _,out _,out _,out _,out _);

    internal static float IndexPadding(Vector2 size,int kind,int style)
    {
        float archHeight=kind is 4 or 5 or 7?size.Y:size.Y*.6f;
        if(CavePassageProfile.Applies(kind,style))
            return (float)Far+Math.Max(CavePassageProfile.MaximumWidthExpansion,CavePassageProfile.MaximumHeightExpansion)+.1f;
        if(CavePassageProfile.RockArch(kind,style))
            return (float)(Far+2*CaveFieldEvaluation.NaturalFilletWidth)+
                1.5f*Math.Max(CavePassageProfile.MaximumWidthExpansion,CavePassageProfile.MaximumHeightExpansion)+.2f;
        if(CavePassageProfile.RockVolume(kind,style))
            return (float)(Far+2*CaveFieldEvaluation.NaturalFilletWidth+.2)*Math.Max(size.X,size.Y)/Math.Min(size.X,size.Y)
                +CavePassageProfile.VolumeNoiseBound*Math.Max(size.X,size.Y);
        if(kind==6)
        {
            float aspect=Math.Max(size.X,archHeight)/Math.Min(size.X,archHeight);
            // Complete positive scalar band for the support's air arch;
            // underside and endpoint extrapolation are reserved separately.
            return Math.Max(4f,(float)(Far+.77)*aspect+(style>=8?2.8f:0));
        }
        if (kind is 4 or 5 or 7 && style >= 8)
        {
            // To preserve the complete +Far scalar band, the second nearest
            // void can contribute out to Far+k. Retained rock also participates
            // in smooth subtraction, so its second neighbour needs Far+2k.
            float band=(float)(Far+CaveFieldEvaluation.NaturalFilletWidth*(kind==5?2:1));
            return CaveGeologicalSurface.AxisBound+.25f+(band+.12f)*Math.Max(size.X,size.Y)/Math.Min(size.X,size.Y);
        }
        return style>=8?Math.Max(4f,3.8f+.77f*Math.Max(size.X,archHeight)/Math.Min(size.X,archHeight)):4f;
    }

    private static Vector3I IndexCell(Vector3 point)=>new(
        (int)Math.Floor(point.X/BinMetres),(int)Math.Floor(point.Y/BinMetres),(int)Math.Floor(point.Z/BinMetres));

    private static bool TryMeasureIndex(Vector3 a,Vector3 b,Vector2 size,int kind,int style,out Vector3I first,
        out Vector3I last,out Vector3I firstChunk,out Vector3I lastChunk,out bool large,out long indexReferences)
    {
        first=last=firstChunk=lastChunk=default;
        large=false;
        indexReferences=0;
        // A scalar offset expands an anisotropic arch more along its longer
        // axis. Account for both the new deformation and legacy wall terms.
        float pad=IndexPadding(size,kind,style);
        float lowerPad=kind is 4 or 5 or 7?size.Y+pad:pad,upperPad=size.Y+pad;
        if(kind==6)
        {
            double run=new Vector2(b.X-a.X,b.Z-a.Z).Length();
            double grade=Math.Max(.5,Math.Abs((double)b.Y-a.Y)/Math.Max(run,.001));
            bool naturalPassage=CavePassageProfile.Applies(kind,style);
            double extension=(size.X+Far+(naturalPassage?CavePassageProfile.MaximumWidthExpansion:0))*grade;
            // Endpoint grades from supported route solvers are <=.5. Reserve
            // their extrapolated floors plus the complete negative CSG band,
            // even when this segment itself is locally level.
            lowerPad=(float)(pad+SupportThickness+extension);
            upperPad=naturalPassage?upperPad+(float)extension:Math.Max(upperPad,(float)(Far+extension));
        }
        // A sculpted arch can have an inclined independent erosion axis.
        // Its floor projection extrapolates outside the endpoint, so reserve
        // the same positive-distance band vertically as horizontally.
        if(CavePassageProfile.RockArch(kind,style)&&kind==0)
        {
            double run=new Vector2(b.X-a.X,b.Z-a.Z).Length();
            double slope=Math.Abs((double)b.Y-a.Y)/Math.Max(run,.001);
            float extension=(float)((size.X+pad)*slope);
            lowerPad+=extension;upperPad+=extension;
        }
        var low = a.Min(b) - new Vector3(size.X + pad, lowerPad, size.X + pad);
        var high = a.Max(b) + new Vector3(size.X + pad, upperPad, size.X + pad);
        foreach (float component in new[] { low.X, low.Y, low.Z, high.X, high.Y, high.Z }) if (Math.Abs((double)component) > 2147483646.0 * BinMetres) return false;
        first=IndexCell(low); last=IndexCell(high);
        long sx = (long)last.X - first.X + 1, sy = (long)last.Y - first.Y + 1, sz = (long)last.Z - first.Z + 1;
        if (sx>256 || sy>256 || sz>256)return false;
        long fineReferences=sx*sy*sz;
        large=fineReferences>(kind==3?1024:256);
        firstChunk=CoarseBin(first);
        lastChunk=CoarseBin(last);
        long coarseReferences=((long)lastChunk.X-firstChunk.X+1)*(lastChunk.Y-firstChunk.Y+1)*(lastChunk.Z-firstChunk.Z+1);
        indexReferences=large?coarseReferences:fineReferences;
        return !large||coarseReferences<=256;
    }

    // Four fine bins per chunk. Arithmetic shifts also floor negative keys.
    private static Vector3I CoarseBin(Vector3I bin)=>new(bin.X>>2,bin.Y>>2,bin.Z>>2);

    internal bool TryGetBin(Vector3I key,out List<int> features)
    {
        bool hasFine=Bins.TryGetValue(key,out var fine);
        if(!largeBins.TryGetValue(CoarseBin(key),out var large))
        {
            features=fine!;
            return hasFine;
        }
        if(resolvedBins.TryGetValue(key,out features!))return features.Count>0;
        features=hasFine?new List<int>(fine!):new List<int>();
        foreach(var item in large)
            if(key.X>=item.First.X&&key.X<=item.Last.X&&key.Y>=item.First.Y&&key.Y<=item.Last.Y&&
                key.Z>=item.First.Z&&key.Z<=item.Last.Z)
                features.Add(item.Index);
        // Evaluation order is part of CPU/GPU parity and material attribution.
        if(hasFine)features.Sort();
        if(resolvedBins.Count>=2048)resolvedBins.Clear();
        resolvedBins[key]=features;
        return features.Count>0;
    }

    public bool compile(A regions, Callable surface) => compile(regions, surface, new(), new());
    public bool compile(A regions, Callable surface, A extra_edges) => compile(regions, surface, extra_edges, new());
    public bool compile(A regions, Callable surface, A extra_edges, D biome_assignment) => CaveFieldCompiler.Compile(this, regions, surface, extra_edges, biome_assignment);
    public void bind_feature_biomes(int feature, string from_id, string to_id, double first, double last, double length_m)
    {DetachGeometry(true);CaveFieldBiomes.Bind(this, feature, from_id, to_id, first, last, length_m);}
    public A biome_ids_for_cell(Vector3I key) => CaveFieldBiomes.Ids(this, key);
    public Vector4 biome_weights_at(Vector3 point, A ids) => CaveFieldBiomes.Weights(this, point, ids);
    public double biome_admission(Vector3 point) => CaveFieldBiomes.Admission(this, point);
    public bool append_thermal_source(D source){DetachGeometry(true);return CaveFieldThermal.Append(this, source);}
    public double source_heat(D source, Vector3 point) => CaveFieldThermal.SourceHeat(source, point);
    public double heat_at(Vector3 point) => CaveFieldThermal.HeatAt(this, point);
    public bool hot_bounds(Aabb bounds) => hot_bounds(bounds, .08);
    public bool hot_bounds(Aabb bounds, double threshold) => CaveFieldThermal.HotBounds(this, bounds, threshold);
    public double evaluate(Vector3 point, int[] features) => Evaluate(point, features);
    internal double Evaluate(Vector3 point,ReadOnlySpan<int> features) => CaveFieldEvaluation.Evaluate(this,point,features);
    internal double Evaluate(Vector3 point,ReadOnlySpan<int> features,out int controller) => CaveFieldEvaluation.Evaluate(this,point,features,out controller);
    internal virtual double SampleWithController(Vector3 point,out int controller)
    {
        controller=-1;
        if(!SafePoint(point))return Far;
        return TryGetBin(bin_cell(point),out var features)?Evaluate(point,CollectionsMarshal.AsSpan(features),out controller):Far;
    }
    public virtual double sample(Vector3 point)
    {
        // This API is also reached through Godot.Call() from biome feature
        // builders. Throwing OperationCanceledException through that reflected
        // boundary is logged as a Godot script error before the worker wrapper
        // can handle it. Keep the public sampler non-throwing; long-running
        // C# generation loops checkpoint at their own iteration boundaries.
        if (!SafePoint(point)) return Far;
        return TryGetBin(bin_cell(point), out var features) ? Evaluate(point, CollectionsMarshal.AsSpan(features)) : Far;
    }
    internal static bool SafePoint(Vector3 point) => point.IsFinite() && Math.Abs((double)point.X) <= 2147483646.0 * BinMetres && Math.Abs((double)point.Y) <= 2147483646.0 * BinMetres && Math.Abs((double)point.Z) <= 2147483646.0 * BinMetres;
    public Vector3 normal(Vector3 point)
    {
        const float e = .125f;
        return -new Vector3((float)(sample(point + new Vector3(e, 0, 0)) - sample(point - new Vector3(e, 0, 0))),
            (float)(sample(point + new Vector3(0, e, 0)) - sample(point - new Vector3(0, e, 0))),
            (float)(sample(point + new Vector3(0, 0, e)) - sample(point - new Vector3(0, 0, e)))).Normalized();
    }
    public long numeric_bytes() => Begins.Count * (130L + BiomeFields.Count * 8) + references * 4 + EndpointGrades.Count * 8L + (_protected_shores.Count + precise_shores.Count) * 32L + floor_relief.Count * 32L + thermal_sources.Count * 64L + thermal_references * 4;
    internal static double Num(D data, string key, double fallback = 0) => data.TryGetValue(key, out var value) ? value.AsDouble() : fallback;
    internal static int Int(D data, string key, int fallback = 0) => data.TryGetValue(key, out var value) ? value.AsInt32() : fallback;
    internal static bool Flag(D data, string key) => data.TryGetValue(key, out var value) && value.AsBool();
    internal static string Text(D data, string key, string fallback = "") => data.TryGetValue(key, out var value) ? value.AsString() : fallback;
    internal static A Arr(D data, string key) => data.TryGetValue(key, out var value) ? value.AsGodotArray() : new();
    internal static D Dict(D data, string key) => data.TryGetValue(key, out var value) ? value.AsGodotDictionary() : new();
    internal static double Smooth(double a, double b, double value) { double t = Math.Clamp((value - a) / (b - a), 0, 1); return t * t * (3 - 2 * t); }
    internal static double Lerp(double a, double b, double t) => a + (b - a) * t;
}
