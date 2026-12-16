using Godot;
using System;
using System.Buffers;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using PredatorIsle.Terrain;
using A = Godot.Collections.Array;
using D = Godot.Collections.Dictionary;

namespace PredatorIsle.Caves;

/// <summary>Native C# field implementations bypass the transitional language boundary.</summary>
public interface ICaveField
{
    double Sample(Vector3 point);
    Vector3 Normal(Vector3 point);
    bool HasChunk(Vector3I key);
    A PreciseShores { get; }
    bool HasSurfaceColumn(Vector2I column);
    double SurfaceHeight(Vector2 point);
}

internal sealed class LegacyCaveField : ICaveField
{
    private readonly GodotObject _volume;
    private readonly Callable _sample, _normal, _hasChunk, _surfaceHeight;
    public LegacyCaveField(GodotObject volume)
    {
        _volume = volume; _sample = new(volume, "sample"); _normal = new(volume, "normal");
        _hasChunk = new(volume, "has_chunk"); _surfaceHeight = new(volume, "surface_height");
    }
    public double Sample(Vector3 point) => _sample.Call(point).AsDouble();
    public Vector3 Normal(Vector3 point) => _normal.Call(point).AsVector3();
    public bool HasChunk(Vector3I key) => _hasChunk.Call(key).AsBool();
    public A PreciseShores { get { var value = _volume.Get("precise_shores"); return value.VariantType == Variant.Type.Array ? value.AsGodotArray() : new(); } }
    public bool HasSurfaceColumn(Vector2I column) => _volume.Get("surface_columns").AsGodotDictionary().ContainsKey(column);
    public double SurfaceHeight(Vector2 point) => _surfaceHeight.Call(point).AsDouble();
}

/// <summary>Fixed-grid tetrahedra, canonical welded crossings and original sign-case winding.</summary>
public partial class CaveMesher : RefCounted
{
    private static readonly int[][] Tets = CaveGpuLattice.Tets;
    private static readonly Vector3I[] CubeCorners = { new(0,0,0), new(1,0,0), new(1,1,0), new(0,1,0), new(0,0,1), new(1,0,1), new(1,1,1), new(0,1,1) };
    private static readonly bool[] Flip = { false, false, true, false, false, true, false, false, true, false, true, true, false, false, true, false };
    private readonly List<Vector3> _vertices = new(), _normals = new();
    private readonly Dictionary<Vector3, Vector3> _normalCache = new();
    private readonly CaveMeshRelaxation _relaxation = new();
    private static readonly int[] FineTetra={0,1,2,3};
    private readonly Dictionary<Vector3,float> fineSamples=new();
    internal bool AdaptivePassages {get;set;}=true;
    internal bool ReuseAdaptiveLattice {get;set;}=true;
    internal int AdaptiveTetrahedra {get;private set;}
    internal int AdaptiveFineTetrahedra {get;private set;}
    internal int AdaptiveSamples {get;private set;}
    internal bool SmoothSurface { get; set; }
    // Expensive zero refinements are identical for a shared tetrahedral edge.
    // Legacy ordinary cuts retain their original cheap interpolation.
    // Every biome uses this canonical mesher, including portals and specialty caves.
    private readonly Dictionary<(Vector3 A, Vector3 B), Vector3> _refinedEdges = new();
    // Stratified zero refinements repeatedly sample points inside the same
    // 16 m geology bins. The compiled feature lists are immutable for a mesh
    // job, so resolve each bin once instead of repeating the fine/large-bin
    // dictionary walk for every secant/bisection evaluation.
    private readonly Dictionary<Vector3I,List<int>?> _crossingBins = new();
    private readonly Dictionary<Vector2,double> _crossingSurfaceHeights = new();
    // A full-resolution 64 m stratified cell can contain more than 32k unique
    // surface crossings. Preserve the canonical root through the whole cell
    // so repeated tetrahedra sharing that edge never repeat field refinement.
    private const int RefinedEdgeCapacity = 131072;
    private const int UnknownController = int.MinValue;
    private bool _refineGeologicalEdges;
    private bool _caveOnlyCrossings;
    private readonly Dictionary<Vector3, int> _controllerCache = new();
    // Kept internal so the geometric regression and throughput checks can
    // compare the old interpolation with the corrected production path on
    // exactly the same field. Gameplay always uses the default.
    internal bool RefineGeologicalCrossings { get; set; } = true;
    internal long GeologicalRefinedEdges { get; private set; }
    internal long GeologicalRefinementEvaluations { get; private set; }
    private readonly record struct PreciseShore(Vector3 Center, double Radius);
    private PreciseShore[] _preciseShores = Array.Empty<PreciseShore>();
    public long RefinedCacheHits { get; private set; }
    public long RefinedEvaluations { get; private set; }
    public long SurfaceColumnEvaluations { get; private set; }
    public long SurfaceColumnReuseHits { get; private set; }
    internal TerrainBiomeNoiseGpu? GpuLattice{get;set;}
    internal int GpuLatticeSamples{get;private set;}
    internal int GpuLatticeExactSamples{get;private set;}
    internal int GpuTopologyCubes{get;private set;}
    internal string GpuFallbackReason{get;private set;}="";
    protected ICaveField? Field;
    private A _shores = new();
    public Vector3 origin { get; set; }
    public bool capture_boundary_values { get; set; }
    public A boundary_values { get; set; } = new();
    public bool case_flip { get; set; }
    public Vector3[] vertices => _vertices.ToArray();
    public Vector3[] normals => _normals.ToArray();
    public Color[] colors { get { var result = new Color[_vertices.Count]; System.Array.Fill(result, new Color(.38f, .35f, .30f, 1)); return result; } }

    public Vector3 crossing(Vector3 a, Vector3 b, double va, double vb) => Crossing(a, b, va, vb, UnknownController, UnknownController);
    private Vector3 Crossing(Vector3 a, Vector3 b, double va, double vb, int controllerA, int controllerB)
    {
        if (a.X > b.X || (a.X == b.X && (a.Y > b.Y || (a.Y == b.Y && a.Z > b.Z))))
        { (a, b) = (b, a); (va, vb) = (vb, va); (controllerA, controllerB) = (controllerB, controllerA); }
        if ((_refineGeologicalEdges || _preciseShores.Length > 0) &&
            _refinedEdges.TryGetValue((a, b), out var cached))
        {
            RefinedCacheHits++;
            return cached;
        }
        var original = CanonicalCrossing(a,b,a.Lerp(b, (float)Math.Clamp(va / (va - vb), 0, 1)));
        foreach (var shore in _preciseShores)
        {
            var center = shore.Center;
            // Keep the original float length/rounding test: this predicate is
            // allowed to determine which edges receive 12 precision bisections.
            if (new Vector2(original.X - center.X, original.Z - center.Z).Length() > shore.Radius + 4 ||
                Math.Abs(original.Y - center.Y) > 6) continue;
            var low = a; var high = b; bool inside = va < 0;
            for (int iteration = 0; iteration < 12; iteration++)
            {
                var middle = (low + high) * .5f;
                RefinedEvaluations++;
                if ((SampleCrossing(middle) < 0) == inside) low = middle; else high = middle;
            }
            var refined = CanonicalCrossing(a,b,(low + high) * .5f);
            if (_refinedEdges.Count < RefinedEdgeCapacity) _refinedEdges[(a, b)] = refined;
            return refined;
        }
        if (!_refineGeologicalEdges) return original;
        if(Field is CaveField { StratigraphyEnabled: true })
        {
            // Joint relief can be nonlinear even inside one CSG primitive.
            // Safeguarded bracketing prevents secant stagnation.
            var refined=RefineStratifiedCrossing(a,b,va,vb,original);
            if(_refinedEdges.Count<RefinedEdgeCapacity)_refinedEdges[(a,b)]=refined;
            return refined;
        }
        if (controllerA == UnknownController) controllerA = Controller(a);
        if (controllerB == UnknownController) controllerB = Controller(b);
        // A single smooth primitive keeps the old crossing. Refine only a
        // change of CSG controller (or the nonlinear daylight fillet), so
        // ordinary wall extraction does not acquire extra field probes.
        var native=(CaveField)Field!;
        bool NaturalController(int controller)
        {
            if(controller<0||controller/2>=native.Kinds.Count)return false;
            int feature=controller/2,kind=native.Kinds[feature],style=native.Styles[feature];
            return CavePassageProfile.Aperture(kind,style)||CavePassageProfile.RockVolume(kind,style);
        }
        // A weathered aperture has nonlinear floor, wall and roof terms
        // even if both edge endpoints share its owner. Use a safeguarded
        // canonical bracket for natural/support intersections, rather
        // than a six-step secant that can stall near a CSG crease.
        if(NaturalController(controllerA)||NaturalController(controllerB))
        {
            var refined=RefineStratifiedCrossing(a,b,va,vb,original);
            if(_refinedEdges.Count<RefinedEdgeCapacity)_refinedEdges[(a,b)]=refined;
            return refined;
        }
        bool finiteSupport=controllerA>=0 && native.Kinds[controllerA/2]==6;
        if (controllerA == controllerB && controllerA is not (-5 or -8) && !finiteSupport)
        {
            if (_refinedEdges.Count < RefinedEdgeCapacity) _refinedEdges[(a, b)] = original;
            return original;
        }
        // A finite walking support has top, side and bottom faces. Its air
        // arch may control both endpoints while another support controls the
        // zero in between, so both its air and rock owners require refinement. A 2m diagonal can straddle its medial plane and
        // its top surface even when the endpoint controller does not change;
        // linear interpolation then dents an otherwise grade-safe floor.
        // Intersecting dissolved volumes and retained rock make a continuous
        // but nonlinear CSG field. Linear interpolation can put an edge cut
        // inside the opposite solid and turn tiny faces through the surface.
        // Resolve the same canonical bracket in both neighbouring chunks;
        // retain the lattice, topology, shared-edge weld and collision source.
        // A bounded secant iteration normally converges in two or three probes.
        var lowPoint = a; var highPoint = b; double lowValue = va, highValue = vb;
        bool lowAir = va < 0; var point = original;
        GeologicalRefinedEdges++;
        for (int iteration = 0; iteration < 6; iteration++)
        {
            double value = SampleCrossing(point); GeologicalRefinementEvaluations++;
            if (Math.Abs(value) < .002) break;
            if ((value < 0) == lowAir) { lowPoint = point; lowValue = value; }
            else { highPoint = point; highValue = value; }
            var next = CanonicalCrossing(a,b,lowPoint.Lerp(highPoint, (float)Math.Clamp(lowValue / (lowValue - highValue), 0, 1)));
            if (next == point) break;
            point = next;
        }
        if (_refinedEdges.Count < RefinedEdgeCapacity) _refinedEdges[(a, b)] = point;
        return point;
    }
    private Vector3 RefineStratifiedCrossing(Vector3 a,Vector3 b,double va,double vb,Vector3 original)
    {
        if(va==0)return a;if(vb==0)return b;
        double v=SampleCrossing(original);GeologicalRefinementEvaluations++;
        if(Math.Abs(v)<=.002)return original;
        GeologicalRefinedEdges++;
        double lo=0,hi=1,vl=va,vh=vb;
        Vector3 best=original;double bestResidual=Math.Abs(v);
        // Parameterize against the original edge, not repeatedly rounded
        // endpoints. Only canonical world-space cuts enter the mesh cache.
        Vector3 delta=b-a;double t=Math.Clamp((original-a).Dot(delta)/delta.LengthSquared(),0,1);
        if(t>0&&t<1){if((v<0)==(va<0)){lo=t;vl=v;}else{hi=t;vh=v;}}
        for(int i=0;i<12;i++)
        {
            double fraction=vl/(vl-vh);
            if(!double.IsFinite(fraction)||fraction<.08||fraction>.92)fraction=.5;
            double next=lo+(hi-lo)*fraction;
            var point=CanonicalCrossing(a,b,a.Lerp(b,(float)next));
            double value=SampleCrossing(point);GeologicalRefinementEvaluations++;
            double residual=Math.Abs(value);
            if(residual<bestResidual){best=point;bestResidual=residual;}
            if(residual<=.001||hi-lo<.0001)break;
            if((value<0)==(va<0)){lo=next;vl=value;}else{hi=next;vh=value;}
        }
        return best;
    }
    private Vector3 CanonicalCrossing(Vector3 a,Vector3 b,Vector3 point)
    {
        point=Weld(point);
        if(!_refineGeologicalEdges)return point;
        // At ordinary world coordinates, X may round onto a chunk plane while
        // the finer-precision Y component stays a fraction of a millimetre off
        // the shared lattice corner. The neighbouring chunk then sees an extra
        // boundary vertex/T-junction. Snap the *whole* near-endpoint crossing
        // at the endpoint's representable precision, independent of edge/chunk.
        float first=EndpointPrecision(a),last=EndpointPrecision(b);
        if(point.DistanceSquaredTo(a)<=first*first)return a;
        if(point.DistanceSquaredTo(b)<=last*last)return b;
        return point;
    }
    private static float EndpointPrecision(Vector3 p)
    {
        float magnitude=Math.Max(Math.Abs(p.X),Math.Max(Math.Abs(p.Y),Math.Abs(p.Z)));
        return Math.Max(1f/4096,MathF.BitIncrement(magnitude)-magnitude);
    }
    internal double SampleCrossing(Vector3 point)
    {
        if(Field is PortalCaveField portal&&!_caveOnlyCrossings&&portal.include_surface_air)
        {
            if(!CaveField.SafePoint(point))return CaveField.Far;
            var horizontal=new Vector2(point.X,point.Z);
            if(!_crossingSurfaceHeights.TryGetValue(horizontal,out double height))
            {
                height=portal.SurfaceHeight(horizontal);
                if(_crossingSurfaceHeights.Count<65536)_crossingSurfaceHeights[horizontal]=height;
            }
            // A refined crossing probes the same spatial bins repeatedly for
            // stratified and ordinary portals alike. The span overload keeps
            // each mode's support semantics, while avoiding repeated bin
            // resolution for the ordinary path too.
            {
                var portalBin=portal.bin_cell(point);
                if(!_crossingBins.TryGetValue(portalBin,out var portalFeatures))
                {
                    portalFeatures=portal.TryGetBin(portalBin,out var found)?found:null;
                    if(_crossingBins.Count<512)_crossingBins[portalBin]=portalFeatures;
                }
                if(portalFeatures is not null)
                    return portal.SampleWithSurfaceHeight(point,height,CollectionsMarshal.AsSpan(portalFeatures));
            }
            return portal.SampleWithSurfaceHeight(point,height);
        }
        if(Field is not CaveField field)return Field!.Sample(point);
        if(!CaveField.SafePoint(point))return CaveField.Far;
        var key=field.bin_cell(point);
        if(!_crossingBins.TryGetValue(key,out var features))
        {
            features=field.TryGetBin(key,out var found)?found:null;
            if(_crossingBins.Count<512)_crossingBins[key]=features;
        }
        return features is null?CaveField.Far:field.Evaluate(point,CollectionsMarshal.AsSpan(features));
    }
    private int Controller(Vector3 point)
    {
        if (_controllerCache.TryGetValue(point, out int controller)) return controller;
        var field = (CaveField)Field!;
        if (_caveOnlyCrossings)
        {
            controller = -1;
            if (CaveField.SafePoint(point) && field.TryGetBin(field.bin_cell(point), out var features))
                field.Evaluate(point, System.Runtime.InteropServices.CollectionsMarshal.AsSpan(features), out controller);
        }
        else field.SampleWithController(point, out controller);
        if (_controllerCache.Count < 65536) _controllerCache[point] = controller;
        return controller;
    }

    // Frontier collision outlines must use the same canonical cuts as the
    // rendered cave, even when no complete chunk mesh is requested.
    internal void PrepareCrossings(GodotObject volume, bool caveOnly = false)
    {
        _crossingSurfaceHeights.Clear();
        _crossingBins.Clear();
        _refinedEdges.Clear();
        _controllerCache.Clear();
        Field = volume as ICaveField ?? new LegacyCaveField(volume);
        _caveOnlyCrossings = caveOnly;
        _refineGeologicalEdges = false;
        if (RefineGeologicalCrossings && Field is CaveField geologicalField)
            for (int i = 0; i < geologicalField.Kinds.Count; i++)
                if ((geologicalField.Kinds[i] is 4 or 5 or 7 && geologicalField.Styles[i] >= 8) ||
                    CavePassageProfile.RockArch(geologicalField.Kinds[i],geologicalField.Styles[i]) ||
                    (geologicalField.Kinds[i]==6 && (geologicalField.Styles[i]==1||
                        CavePassageProfile.Applies(6,geologicalField.Styles[i]))))
                {
                    // Tunnel-first regions may have no dissolved volume at
                    // all. Their finite support top still needs an actual CSG
                    // root: interpolation across its medial/side planes
                    // otherwise introduces dents and steep collision facets.
                    _refineGeologicalEdges = true; break;
                }
        _shores = Field.PreciseShores;
        _preciseShores = _shores.Count == 0 ? Array.Empty<PreciseShore>() : new PreciseShore[_shores.Count];
        for (int i = 0; i < _shores.Count; i++)
        {
            var shore = _shores[i].AsGodotDictionary();
            _preciseShores[i] = new PreciseShore(shore["center"].AsVector3(), shore["radius"].AsDouble());
        }
    }
    // Godot's native vector round uses half-away-from-zero; .NET Vector3.Round uses ties-to-even.
    private static Vector3 Weld(Vector3 p) => new(
        MathF.Round(p.X * 4096, MidpointRounding.AwayFromZero) / 4096,
        MathF.Round(p.Y * 4096, MidpointRounding.AwayFromZero) / 4096,
        MathF.Round(p.Z * 4096, MidpointRounding.AwayFromZero) / 4096);

    public virtual void emit(Vector3 a, Vector3 b, Vector3 c)
    {
        var cross = (c - a).Cross(b - a);
        if (cross.LengthSquared() == 0) return;
        if (case_flip) { (b, c) = (c, b); cross = -cross; }
        if (SmoothSurface)
        {
            _relaxation.Add(a, b, c, cross);
            return;
        }
        var face = cross.Normalized();
        AddVertex(a, face); AddVertex(b, face); AddVertex(c, face);
    }
    private void AddVertex(Vector3 point, Vector3 face)
    {
        if (!_normalCache.TryGetValue(point, out var normal))
        {
            normal = Field!.Normal(point);
            if (_normalCache.Count < 65536) _normalCache[point] = normal;
        }
        if (normal.LengthSquared() < .5 || normal.Dot(face) < .15) normal = face;
        _vertices.Add(point - origin); _normals.Add(normal);
    }

    private void Tetra(ReadOnlySpan<Vector3> points, ReadOnlySpan<float> values, ReadOnlySpan<int> controllers, int[] indices,int mask=-1)
    {
        if(mask<0)
        {
            mask=0;
            for (int i=0;i<4;i++)if(values[indices[i]]<0)mask|=1<<i;
        }
        if (mask is 0 or 15) return;
        var p = points[indices[0]]; var a = points[indices[1]] - p; var b = points[indices[2]] - p; var c = points[indices[3]] - p;
        case_flip = Flip[mask] != (a.Dot(b.Cross(c)) < 0);
        Span<int> inside = stackalloc int[4], outside = stackalloc int[4]; int ni = 0, no = 0;
        for(int j=0;j<4;j++){int index=indices[j];if((mask&(1<<j))!=0)inside[ni++]=index;else outside[no++]=index;}
        if (ni == 1 || no == 1)
        {
            int single = ni == 1 ? inside[0] : outside[0]; var others = ni == 1 ? outside[..no] : inside[..ni];
            Span<Vector3> cuts = stackalloc Vector3[3]; int cursor = 0;
            foreach (int other in others) cuts[cursor++] = Crossing(points[single], points[other], values[single], values[other], controllers[single], controllers[other]);
            emit(cuts[0], cuts[1], cuts[2]); return;
        }
        var c0 = Crossing(points[inside[0]], points[outside[0]], values[inside[0]], values[outside[0]], controllers[inside[0]], controllers[outside[0]]);
        var c1 = Crossing(points[inside[0]], points[outside[1]], values[inside[0]], values[outside[1]], controllers[inside[0]], controllers[outside[1]]);
        var c2 = Crossing(points[inside[1]], points[outside[1]], values[inside[1]], values[outside[1]], controllers[inside[1]], controllers[outside[1]]);
        var c3 = Crossing(points[inside[1]], points[outside[0]], values[inside[1]], values[outside[0]], controllers[inside[1]], controllers[outside[0]]);
        // The diagonal lies strictly inside this tetrahedron: changing it
        // cannot alter a shared face, its canonical edge cuts or frontier.
        // Choose the better-conditioned pair only for the new formation;
        // legacy fixtures keep their exact original triangle order.
        if (Field is CaveField { StratigraphyEnabled: true } && BetterQuadDiagonal(c0,c1,c2,c3))
        { emit(c0,c1,c3); emit(c1,c2,c3); }
        else { emit(c0, c1, c2); emit(c0, c2, c3); }
    }

    private float FineSample(Vector3 p)
    {
        if(fineSamples.TryGetValue(p,out float value))return value;
        value=(float)SampleCrossing(p);AdaptiveSamples++;
        if(fineSamples.Count<65536)fineSamples[p]=value;
        return value;
    }

    private bool RefineTetra(CaveAdaptiveRefinement refinement,ReadOnlySpan<Vector3> cube,int[] ids)
    {
        Span<Vector3> corners=stackalloc Vector3[4];
        for(int i=0;i<4;i++)corners[i]=cube[ids[i]];
        bool split=false;
        for(int i=0;i<4&&!split;i++)for(int j=i+1;j<4;j++)
            if(refinement.SplitEdge(corners[i],corners[j])){split=true;break;}
        var center=(corners[0]+corners[1]+corners[2]+corners[3])*.25f;
        if(!split&&!refinement.SplitAt(center))return false;
        AdaptiveTetrahedra++;
        Span<Vector3> face=stackalloc Vector3[12],tet=stackalloc Vector3[4];
        Span<float> scalar=stackalloc float[4];
        Span<int> controllers=stackalloc int[4];controllers.Fill(UnknownController);
        tet[0]=center;scalar[0]=FineSample(center);
        for(int omitted=0;omitted<4;omitted++)
        {
            int i=(omitted+1)%4,j=(omitted+2)%4,k=(omitted+3)%4;
            int count=refinement.Face(corners[i],corners[j],corners[k],face);
            for(int t=0;t<count;t++)
            {
                for(int v=0;v<3;v++){tet[v+1]=face[t*3+v];scalar[v+1]=FineSample(tet[v+1]);}
                if(!RefineFineTetra(refinement,tet))Tetra(tet,scalar,controllers,FineTetra);
            }
        }
        return true;
    }

    private bool RefineFineTetra(CaveAdaptiveRefinement refinement,ReadOnlySpan<Vector3> corners)
    {
        bool split=false;
        for(int i=0;i<4&&!split;i++)for(int j=i+1;j<4;j++)
            if(refinement.FineSplitEdge(corners[i],corners[j])){split=true;break;}
        if(!split)return false;
        AdaptiveFineTetrahedra++;
        Span<Vector3> face=stackalloc Vector3[12],tet=stackalloc Vector3[4];
        Span<float> scalar=stackalloc float[4];
        Span<int> controllers=stackalloc int[4];controllers.Fill(UnknownController);
        tet[0]=(corners[0]+corners[1]+corners[2]+corners[3])*.25f;
        scalar[0]=FineSample(tet[0]);
        for(int omitted=0;omitted<4;omitted++)
        {
            int i=(omitted+1)%4,j=(omitted+2)%4,k=(omitted+3)%4;
            int count=refinement.Face(corners[i],corners[j],corners[k],face,true);
            for(int t=0;t<count;t++)
            {
                for(int v=0;v<3;v++){tet[v+1]=face[t*3+v];scalar[v+1]=FineSample(tet[v+1]);}
                Tetra(tet,scalar,controllers,FineTetra);
            }
        }
        return true;
    }

    internal static bool BetterQuadDiagonal(Vector3 a,Vector3 b,Vector3 c,Vector3 d)
    {
        // Maximize the smaller triangle's normalized area. Penalize a
        // strongly folded diagonal, and keep the original on exact ties.
        static float Quality(Vector3 p,Vector3 q,Vector3 r)
        {
            var x=q-p;var y=r-p;var z=r-q;
            float total=x.LengthSquared()+y.LengthSquared()+z.LengthSquared();
            return total>1e-12f?x.Cross(y).LengthSquared()/(total*total):0;
        }
        static float Pair(Vector3 a,Vector3 b,Vector3 c,Vector3 d)
        {
            var first=(b-a).Cross(c-a);var last=(c-a).Cross(d-a);
            float alignment=first.Dot(last);
            if(alignment<=0)return 0;
            float cosine=alignment/MathF.Sqrt(first.LengthSquared()*last.LengthSquared());
            return Math.Min(Quality(a,b,c),Quality(a,c,d))*Math.Clamp(cosine,0,1);
        }
        return Pair(b,c,d,a)>Pair(a,b,c,d)*1.00001f;
    }

    public A build(GodotObject volume, Vector3I coordinate) => build(volume, coordinate, 2);
    public A build(GodotObject volume, Vector3I coordinate, double step_metres)
    {
        bool tracePortal=volume is PortalCaveField&&Array.IndexOf(OS.GetCmdlineUserArgs(),"trace")>=0;
        ulong sampleStart=tracePortal?Time.GetTicksUsec():0;ulong topologyUsec=0,relaxUsec=0;
        CaveJobCancellation.Checkpoint();
        _vertices.Clear(); _normals.Clear(); _normalCache.Clear();
        _relaxation.Clear();fineSamples.Clear();AdaptiveTetrahedra=AdaptiveFineTetrahedra=AdaptiveSamples=0;
        RefinedCacheHits = RefinedEvaluations = 0;
        GeologicalRefinedEdges = GeologicalRefinementEvaluations = 0;
        SurfaceColumnEvaluations = SurfaceColumnReuseHits = 0;
        GpuLatticeSamples=GpuLatticeExactSamples=GpuTopologyCubes=0;
        GpuFallbackReason="";
        boundary_values = new();
        PrepareCrossings(volume); origin = (Vector3)coordinate * 64;
        if ((step_metres != 1 && step_metres != 2 && step_metres != 4) || !Field!.HasChunk(coordinate)) return new();
        var refinement=AdaptivePassages&&step_metres==2&&Field is CaveField adaptiveField?
            new CaveAdaptiveRefinement(adaptiveField):null;
        _relaxation.DeduplicateAllFaces=refinement?.Enabled==true;
        int count = (int)Math.Round(64 / step_metres), row = count + 1, plane = row * row;
        // The regular lattice needs only its scalar field and three coordinate axes.
        // Reconstruct corners for occupied cubes instead of storing a Vector3 for
        // every voxel (3,295,500 unnecessary bytes at the one-metre resolution).
        // Compute each axis using the exact original float vector arithmetic.
        int latticeCount = checked(row * plane);
        Span<float> xs=stackalloc float[row],ys=stackalloc float[row],zs=stackalloc float[row];
        for(int i=0;i<row;i++)
        {
            var p=origin+new Vector3(i,i,i)*(float)step_metres;
            xs[i]=p.X;ys[i]=p.Y;zs[i]=p.Z;
        }
        var values = ArrayPool<float>.Shared.Rent(latticeCount);
        var controllers = _refineGeologicalEdges ? ArrayPool<int>.Shared.Rent(latticeCount) : null;
        if (controllers is not null) controllers.AsSpan(0, latticeCount).Fill(UnknownController);
        // A portal's surface term depends only on X/Z. Sampling it again
        // for every Y voxel traverses terrain height caches needlessly.
        // Other cave fields and portals with surface air disabled keep the
        // original exact sample callback.
        var portal = Field as PortalCaveField;
        bool reuseSurface = portal is not null && portal.include_surface_air;
        var surfaceColumns = reuseSurface?ArrayPool<double>.Shared.Rent(plane):null;
        var surfaceReady = reuseSurface?ArrayPool<bool>.Shared.Rent(plane):null;
        if(surfaceReady is not null)Array.Clear(surfaceReady,0,plane);
        using var attempt=GpuLattice is {AcceptingNumericalWork:true,AdaptivePolicy:not null} adaptive&&Field is CaveField cave
            ?adaptive.AdaptivePolicy!.Begin(new(0,row,reuseSurface?1:0,Math.Min(cave.Bins.Count/32,31))):null;
        try
        {
        bool screened=false;
        int[]? gpuCases=null;
        if((attempt is null||attempt.UseGpu)&&GpuLattice is {AcceptingNumericalWork:true} gpu&&Field is CaveField native)
        {
            int exactSamples=0;
            if(gpu.TopologyAvailable)
            {
                gpuCases=CaveGpuLattice.TryFillTopology(gpu,native,origin,row,(float)step_metres,values,out exactSamples,out string fallback);
                GpuFallbackReason=fallback;
                screened=gpuCases is not null;
                GpuTopologyCubes=gpuCases?.Length??0;
            }
            else if(gpu.TopologyShaderPath is null)
                screened=CaveGpuLattice.TryFill(gpu,native,origin,row,(float)step_metres,values,out exactSamples);
            if(screened){GpuLatticeSamples=latticeCount;GpuLatticeExactSamples=exactSamples;}
        }
        if(!screened && Field is CaveField sparse &&
            (sparse.GetType()==typeof(CaveField)||sparse.GetType()==typeof(PortalCaveField)) &&
            CaveField.SafePoint(origin)&&CaveField.SafePoint(origin+Vector3.One*64))
        {
            // A 16 m spatial bin owns a contiguous run of X samples. Resolve
            // its feature list once and write empty bins in bulk; retain
            // exactly the same scalar values, order, and 2 m lattice.
            Span<int> bx=stackalloc int[row],by=stackalloc int[row],bz=stackalloc int[row];
            for(int i=0;i<row;i++)
            {
                bx[i]=(int)Math.Floor(xs[i]/CaveField.BinMetres);
                by[i]=(int)Math.Floor(ys[i]/CaveField.BinMetres);
                bz[i]=(int)Math.Floor(zs[i]/CaveField.BinMetres);
            }
            for(int z=0;z<row;z++)for(int y=0;y<row;y++)
            {
                CaveJobCancellation.Checkpoint();
                int first=0;
                while(first<row)
                {
                    int last=first+1;while(last<row&&bx[last]==bx[first])last++;
                    int offset=row*y+plane*z;
                    if(!sparse.TryGetBin(new Vector3I(bx[first],by[y],bz[z]),out var features))
                    {
                        if(reuseSurface&&portal is not null)
                        {
                            for(int x=first;x<last;x++)
                            {
                                var point=new Vector3(xs[x],ys[y],zs[z]);int column=x+row*z;
                                if(!CaveField.SafePoint(point)){values[offset+x]=(float)CaveField.Far;if(controllers is not null)controllers[offset+x]=-1;continue;}
                                if(!surfaceReady![column])
                                {surfaceColumns![column]=portal.SurfaceHeight(new Vector2(point.X,point.Z));surfaceReady[column]=true;SurfaceColumnEvaluations++;}
                                else SurfaceColumnReuseHits++;
                                // Empty geometry still has the canonical Far
                                // clamp and entrance fillet; copying the raw
                                // daylight distance corrupts frontier scalars.
                                values[offset+x]=(float)portal.SampleWithoutFeatures(point,surfaceColumns![column],out int controller);
                                if(controllers is not null)controllers[offset+x]=controller;
                            }
                        }
                        else
                        {
                            values.AsSpan(offset+first,last-first).Fill((float)CaveField.Far);
                            if(controllers is not null)controllers.AsSpan(offset+first,last-first).Fill(-1);
                        }
                    }
                    else
                    {
                        var span=System.Runtime.InteropServices.CollectionsMarshal.AsSpan(features);
                        for(int x=first;x<last;x++)
                        {
                            var point=new Vector3(xs[x],ys[y],zs[z]);
                            if(!reuseSurface||portal is null)
                                values[offset+x]=controllers is null
                                    ? (float)sparse.Evaluate(point,span)
                                    : (float)sparse.Evaluate(point,span,out controllers[offset+x]);
                            else if(!CaveField.SafePoint(point))
                            {values[offset+x]=(float)CaveField.Far;if(controllers is not null)controllers[offset+x]=-1;}
                            else
                            {
                                int column=x+row*z;
                                if(!surfaceReady![column])
                                {surfaceColumns![column]=portal.SurfaceHeight(new Vector2(point.X,point.Z));surfaceReady[column]=true;SurfaceColumnEvaluations++;}
                                else SurfaceColumnReuseHits++;
                                values[offset+x]=controllers is null
                                    ? (float)portal.SampleWithSurfaceHeight(point,surfaceColumns![column],span)
                                    : (float)portal.SampleWithSurfaceHeight(point,surfaceColumns![column],span,out controllers[offset+x]);
                            }
                        }
                    }
                    first=last;
                }
            }
        }
        else if(!screened)
        for (int z = 0; z < row; z++)
        for (int y = 0; y < row; y++)
        for (int x = 0; x < row; x++)
        {
            if(x==0)CaveJobCancellation.Checkpoint();
            int index = x + row * y + plane * z;
            var point = new Vector3(xs[x],ys[y],zs[z]);
            if(!reuseSurface)
            {
                values[index]=controllers is null ? (float)Field.Sample(point)
                    : (float)((CaveField)Field).SampleWithController(point,out controllers[index]);
                continue;
            }
            if(!CaveField.SafePoint(point))
            {values[index]=(float)CaveField.Far;if(controllers is not null)controllers[index]=-1;continue;}
            int column=x+row*z;
            if(!surfaceReady![column])
            {
                surfaceColumns![column]=portal!.SurfaceHeight(new Vector2(point.X,point.Z));
                surfaceReady[column]=true;SurfaceColumnEvaluations++;
            }
            else SurfaceColumnReuseHits++;
            values[index]=controllers is null ? (float)portal!.SampleWithSurfaceHeight(point,surfaceColumns![column])
                : (float)portal!.SampleWithSurfaceHeight(point,surfaceColumns![column],out controllers[index]);
        }
        if(tracePortal)topologyUsec=Time.GetTicksUsec();
        if (capture_boundary_values && step_metres == 2)
            for (int face = 0; face < 6; face++)
            {
                var faceValues = new float[plane];
                for (int y = 0; y < row; y++)
                for (int x = 0; x < row; x++)
                {
                    int index = face < 2 ? ((face % 2 == 1 ? count : 0) + row * x + plane * y)
                        : face < 4 ? (x + row * (face % 2 == 1 ? count : 0) + plane * y)
                        : x + row * y + plane * (face % 2 == 1 ? count : 0);
                    faceValues[x + row * y] = values[index];
                }
                boundary_values.Add(faceValues);
            }
        bool reuseAdaptiveLattice=ReuseAdaptiveLattice&&!screened&&Field!.GetType()==typeof(CaveField)&&
            CaveField.SafePoint(origin)&&CaveField.SafePoint(origin+Vector3.One*64);
        ReadOnlySpan<int> offsets = stackalloc int[] { 0, 1, 1 + row, row, plane, 1 + plane, 1 + row + plane, row + plane };
        Span<Vector3> cubePoints = stackalloc Vector3[8]; Span<float> cubeValues = stackalloc float[8];
        Span<int> cubeControllers = stackalloc int[8];
        for (int z = 0; z < count; z++)
        for (int y = 0; y < count; y++)
        for (int x = 0; x < count; x++)
        {
            if(x==0)CaveJobCancellation.Checkpoint();
            int start=x+row*y+plane*z;
            int cases=gpuCases is null?-1:gpuCases[x+count*(y+count*z)];
            // A narrow void can lie between two equal-sign coarse samples.
            // Do not let a coarse GPU or CPU uniform case discard it.
            bool adapt=refinement is {Enabled:true}&&refinement.NearCube(
                new Vector3(xs[x]+1,ys[y]+1,zs[z]+1));
            if(!adapt&&cases is 0 or 0xffffff)continue;
            if(!adapt&&cases<0)
            {
                bool air=false,rock=false;
                foreach(int offset in offsets)
                {
                    air|=values[start+offset]<0;rock|=values[start+offset]>=0;
                    if(air&&rock)break;
                }
                if(!air||!rock)continue;
            }
            for (int i = 0; i < 8; i++)
            {
                var corner=CubeCorners[i];
                cubePoints[i]=new Vector3(xs[x+corner.X],ys[y+corner.Y],zs[z+corner.Z]);
                // GPU uniform cubes need not have exact corner scalars.
                // The CPU base-field lattice already used the exact same
                // scalar evaluator. Reuse those samples in adaptive children;
                // GPU screening and portal composition retain exact resampling.
                cubeValues[i]=adapt&&!reuseAdaptiveLattice?FineSample(cubePoints[i]):values[start+offsets[i]];
                if(adapt&&reuseAdaptiveLattice&&fineSamples.Count<65536)
                    fineSamples.TryAdd(cubePoints[i],cubeValues[i]);
                cubeControllers[i]=adapt||controllers is null ? UnknownController : controllers[start+offsets[i]];
            }
            for(int t=0;t<Tets.Length;t++)
            {
                if(adapt&&RefineTetra(refinement!,cubePoints,Tets[t]))continue;
                Tetra(cubePoints,cubeValues,cubeControllers,Tets[t],adapt||cases<0?-1:(cases>>(t*4))&15);
            }
        }
        if (SmoothSurface)
        {
            ulong relaxStart=tracePortal?Time.GetTicksUsec():0;
            _relaxation.Write(Field, origin, reuseSurface, _preciseShores.Length != 0, _vertices, _normals);
            if(tracePortal)relaxUsec=Time.GetTicksUsec()-relaxStart;
        }
        if(tracePortal)GD.Print($"CAVE_MESHER_PHASE cell={coordinate} samples_ms={(topologyUsec-sampleStart)/1000.0:F1} topology_ms={(Time.GetTicksUsec()-topologyUsec-relaxUsec)/1000.0:F1} relax_ms={relaxUsec/1000.0:F1} vertices={_vertices.Count} surface_columns={SurfaceColumnEvaluations} refinement={GeologicalRefinementEvaluations}");
        if (_vertices.Count == 0){attempt?.Complete();return new();}
        var arrays = new A(); arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = vertices; arrays[(int)Mesh.ArrayType.Normal] = normals; arrays[(int)Mesh.ArrayType.Color] = colors;
        attempt?.Complete();return arrays;
        }
        finally
        {
            ArrayPool<float>.Shared.Return(values,clearArray:false);
            if(controllers is not null)ArrayPool<int>.Shared.Return(controllers,clearArray:false);
            if(surfaceColumns is not null)ArrayPool<double>.Shared.Return(surfaceColumns,clearArray:false);
            if(surfaceReady is not null)ArrayPool<bool>.Shared.Return(surfaceReady,clearArray:false);
        }
    }
}
