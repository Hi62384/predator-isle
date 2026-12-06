using Godot;
using System;
using System.Buffers.Binary;
using System.Diagnostics;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Caves;

public partial class CaveMesher
{
    internal CaveComputePipeline? ComputePipeline{get;set;}
    internal int ComputePriority{get;set;}
    internal bool CaptureComputeDiagnostics{get;set;}
    internal int GpuComputeVertices{get;private set;}
    internal int ComputeCanonicalCrossings{get;private set;}
    internal int ComputeCanonicalQuads{get;private set;}
    internal int ComputeChangedQuadDiagonals{get;private set;}
    internal int ComputeTotalQuads{get;private set;}
    internal int ComputeUniqueCrossings{get;private set;}
    internal int ComputeThinCrossings{get;private set;}
    internal D ComputeReport{get;private set;}=new();

    /// <summary>The streaming caller owns admission and field lifetime. CPU
    /// stages run on admitted tasks; GPU fences/readback are awaited without
    /// parking a terrain or managed worker thread.</summary>
    internal async Task<A> BuildAsync(GodotObject volume,Vector3I coordinate,double step,CancellationToken token)
    {
        var compute=ComputePipeline;long started=Stopwatch.GetTimestamp();
        GpuComputeVertices=0;ComputeCanonicalCrossings=ComputeCanonicalQuads=ComputeChangedQuadDiagonals=ComputeTotalQuads=ComputeUniqueCrossings=ComputeThinCrossings=0;ComputeReport=new();
        D? workerReport=CaptureComputeDiagnostics?new D():null;
        string decision=compute?.FallbackReason??"No cave compute service";
        using var attempt=compute is not null&&volume is CaveField field
            ?compute.BeginAttempt(field,(Vector3)coordinate*64,(int)(64/step)+1,out decision):null;
        bool usedGpu=false;string failure=decision;double postprocessMilliseconds=0;
        CaveComputePlan? plan=null;CaveComputeProduct? product=null;A? result=null;
        if(attempt?.UseGpu==true&&step is not (2 or 4))failure="Compute extraction supports the canonical 2 m and 4 m interior lattices";
        if(volume is not CaveField)failure="Custom cave field requires canonical CPU extraction";
        if(attempt?.UseGpu==true&&volume is CaveField native&&step is 2 or 4)
        {
            plan=await Task.Run(()=>
            {
                using var cancellation=CaveJobCancellation.Enter(token);token.ThrowIfCancellationRequested();
                var measurement=new CaveWorkerMeasurement(CaptureComputeDiagnostics);
                try
                {
                    if(!native.HasChunk(coordinate))return null;
                    return CaveComputePlan.Create(native,(Vector3)coordinate*64,(int)(64/step)+1,(float)step,out failure,!SmoothSurface,RefineGeologicalCrossings);
                }
                finally{measurement.Write(workerReport,"input_preparation");}
            },token).ConfigureAwait(false);
            if(plan is not null)
            {
                plan.Priority=ComputePriority;
                var response=await compute!.GenerateAsync(plan,token).ConfigureAwait(false);product=response.Product;
                token.ThrowIfCancellationRequested();
                if(product is not null)
                {
                    result=await Task.Run(()=>
                    {
                        using var cancellation=CaveJobCancellation.Enter(token);token.ThrowIfCancellationRequested();
                        var measurement=new CaveWorkerMeasurement(CaptureComputeDiagnostics);
                        long postprocess=Stopwatch.GetTimestamp();
                        try{return ConsumeCompute(volume,coordinate,plan,product,out failure);}
                        finally
                        {
                            postprocessMilliseconds=Stopwatch.GetElapsedTime(postprocess).TotalMilliseconds;
                            measurement.Write(workerReport,"canonical_repair_and_relaxation");
                        }
                    },token).ConfigureAwait(false);
                    usedGpu=result is not null;
                }
                else failure=response.FallbackReason;
            }
        }
        if(result is null)
        {
            result=await Task.Run(()=>
            {
                using var cancellation=CaveJobCancellation.Enter(token);token.ThrowIfCancellationRequested();
                var measurement=new CaveWorkerMeasurement(CaptureComputeDiagnostics);
                try{return build(volume,coordinate,step);}
                finally{measurement.Write(workerReport,"cpu_extraction");}
            },token).ConfigureAwait(false);
            if(attempt?.UseGpu==true)compute?.RecordFallback(failure);
        }
        double elapsed=Stopwatch.GetElapsedTime(started).TotalMilliseconds;
        attempt?.Complete(elapsed);compute?.RecordCompletedJob(usedGpu,elapsed);
        GpuFallbackReason=usedGpu?"":failure;
        ComputeReport=new D{["backend"]=usedGpu?"GPU compute":"CPU",["total_ms"]=elapsed,["fallback_reason"]=usedGpu?"":failure,
            ["selection_reason"]=decision,["postprocess_ms"]=postprocessMilliseconds,
            ["gpu_compute_ms"]=product is not null&&double.IsFinite(product.GpuMilliseconds)?Variant.From(product.GpuMilliseconds):default,
            ["preparation_ms"]=plan?.PreparationMilliseconds??0,["queue_ms"]=product?.QueueMilliseconds??0,
            ["render_thread_dispatch_ms"]=product?.DispatchMilliseconds??0,["compute_and_readback_ms"]=product?.ReadbackMilliseconds??0,
            ["render_thread_dispatch_cpu_ms"]=product is not null&&double.IsFinite(product.DispatchCpuMilliseconds)?Variant.From(product.DispatchCpuMilliseconds):default,
            ["render_thread_dispatch_managed_allocated_bytes"]=product?.DispatchAllocatedBytes??0,
            ["readback_bytes"]=product?.TransferBytes??0,["gpu_vertices"]=GpuComputeVertices,
            ["canonical_boundary_samples"]=usedGpu?plan!.CanonicalSamples:0,
            ["cpu_canonical_crossings"]=ComputeCanonicalCrossings,["gpu_density_samples"]=usedGpu?plan!.LatticeCount-plan.CanonicalSamples:0,
            ["cpu_ambiguous_quads"]=ComputeCanonicalQuads,["cpu_changed_quad_diagonals"]=ComputeChangedQuadDiagonals,
            ["cpu_thin_triangle_crossings"]=ComputeThinCrossings,
            ["gpu_quad_count"]=ComputeTotalQuads,["gpu_unique_crossings"]=CaptureComputeDiagnostics?Variant.From(ComputeUniqueCrossings):default,
            ["gpu_normals"]=usedGpu&&plan!.ComputeNormals,["final_normal_backend"]=SmoothSurface?"CPU relaxation":usedGpu?"GPU finite differences with canonical CPU seam normals":"CPU field normals",["unique_features"]=plan?.FeatureCount??0,
            ["spatial_references"]=plan?.ReferenceCount??0};
        if(workerReport is not null)foreach(var pair in workerReport)ComputeReport[pair.Key]=pair.Value;
        return result;
    }

    private A? ConsumeCompute(GodotObject volume,Vector3I coordinate,CaveComputePlan plan,CaveComputeProduct product,out string failure)
    {
        failure="";
        _vertices.Clear();_normals.Clear();_normalCache.Clear();_relaxation.Clear();
        RefinedCacheHits=RefinedEvaluations=GeologicalRefinedEdges=GeologicalRefinementEvaluations=0;
        SurfaceColumnEvaluations=SurfaceColumnReuseHits=0;
        GpuLatticeSamples=plan.LatticeCount;GpuLatticeExactSamples=plan.CanonicalSamples;
        GpuTopologyCubes=plan.Cells*plan.Cells*plan.Cells;
        boundary_values=new();PrepareCrossings(volume);origin=(Vector3)coordinate*64;
        int row=plan.Row,plane=row*row;
        if(capture_boundary_values&&plan.Step==2)
            for(int face=0;face<6;face++)
            {
                var values=new float[plane];
                for(int y=0;y<row;y++)for(int x=0;x<row;x++)
                {
                    int at=face<2?(face%2==1?plan.Cells:0)+row*x+plane*y:
                        face<4?x+row*(face%2==1?plan.Cells:0)+plane*y:x+row*y+plane*(face%2==1?plan.Cells:0);
                    values[x+row*y]=plan.BoundaryLattice[at];
                }
                boundary_values.Add(values);
            }
        var bytes=product.Vertices;
        float boundaryPrecision=2*Math.Max(EndpointPrecision(origin),EndpointPrecision(origin+Vector3.One*64));
        var canonicalCuts=new Dictionary<(uint,uint),(Vector3 Point,Vector3 Normal)>();
        var endpointSamples=new Dictionary<uint,float>();
        var canonicalEdges=new HashSet<(uint,uint)>();
        // Supported 2m/4m grids have at most 35,937 lattice vertices. The
        // remaining bits carry quad metadata without growing the readback.
        const uint edgeIndexMask=0xffff,quadStart=0x80000000,alternateQuad=0x40000000,flippedQuad=0x20000000,ambiguousQuad=0x10000000;
        uint EdgeMetadata(int index)=>BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(index*CaveComputePipeline.VertexStride+12,4));
        void CanonicalEdge(int index)
        {
            int at=index*CaveComputePipeline.VertexStride;
            uint first=EdgeMetadata(index)&edgeIndexMask;
            uint last=BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(at+28,4));
            canonicalEdges.Add(first<last?(first,last):(last,first));
        }
        Vector3 RawPoint(int index)
        {
            int at=index*CaveComputePipeline.VertexStride;
            return new Vector3(BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(at,4))),
                BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(at+4,4))),
                BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(at+8,4))));
        }
        // Sub-weld root differences on thin faces can change the subsequent
        // fold repair or support pin. The far-world and natural CSG fixtures
        // reproduce that amplification without this shared-edge correction.
        if(SmoothSurface)
            for(int i=0;i<product.VertexCount;i+=3)
            {
                if(i%768==0)CaveJobCancellation.Checkpoint();
                var a=RawPoint(i);var b=RawPoint(i+1);var c=RawPoint(i+2);
                float area=(b-a).Cross(c-a).LengthSquared();
                float longest=Math.Max(a.DistanceSquaredTo(b),Math.Max(b.DistanceSquaredTo(c),c.DistanceSquaredTo(a)));
                if(area<=0||area>=longest*.0025f)continue;
                for(int j=0;j<3;j++)CanonicalEdge(i+j);
            }
        ComputeThinCrossings=canonicalEdges.Count;
        // Collect before emitting: every tetrahedron using an ambiguous
        // quad's edge must see the same root, including unmarked neighbours.
        for(int i=0;i<product.VertexCount;i+=3)
        {
            if(i%768==0)CaveJobCancellation.Checkpoint();
            if((EdgeMetadata(i)&quadStart)!=0)ComputeTotalQuads++;
            if((EdgeMetadata(i)&(quadStart|ambiguousQuad))==(quadStart|ambiguousQuad))
            {
                if(i+5>=product.VertexCount){failure="GPU returned incomplete ambiguous tetrahedron";return null;}
                for(int j=0;j<6;j++)CanonicalEdge(i+j);
                ComputeCanonicalQuads++;
            }
        }
        if(CaptureComputeDiagnostics)
        {
            var crossings=new HashSet<(uint,uint)>();
            for(int i=0;i<product.VertexCount;i++)
            {
                uint a=EdgeMetadata(i)&edgeIndexMask,b=BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(i*CaveComputePipeline.VertexStride+28,4));
                crossings.Add(a<b?(a,b):(b,a));
            }
            ComputeUniqueCrossings=crossings.Count;
        }
        string readFailure="";
        Vector3 Coordinate(uint i)=>new((int)i%row,(int)i/row%row,(int)i/plane);
        bool Read(int index,out Vector3 point,out Vector3 normal)
        {
            int at=index*CaveComputePipeline.VertexStride;
            float F(int offset)=>BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(at+offset,4)));
            point=new Vector3(F(0),F(4),F(8))+origin;
            normal=new Vector3(F(16),F(20),F(24));
            uint ia=EdgeMetadata(index)&edgeIndexMask;
            uint ib=BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(at+28,4));
            if(ia>=plan.LatticeCount||ib>=plan.LatticeCount||ia==ib||!point.IsFinite()||!normal.IsFinite())
            {readFailure=$"vertex={index}, edges={ia}/{ib}, point={point-origin}, normal={normal}";return false;}
            var a=Coordinate(ia);var b=Coordinate(ib);bool boundary=false;var approximate=point-origin;
            for(int axis=0;axis<3;axis++)
                if(a[axis]==b[axis]&&(a[axis]==0||a[axis]==plan.Cells)||
                    approximate[axis]<=boundaryPrecision||approximate[axis]>=64-boundaryPrecision){boundary=true;break;}
            var edgeKey=ia<ib?(ia,ib):(ib,ia);
            if(boundary||canonicalEdges.Contains(edgeKey))
            {
                // A distant float world can round an interior diagonal onto
                // a physical face. Include that narrow representable band in
                // the canonical contract, not only edges lying on the face.
                var key=edgeKey;
                if(!canonicalCuts.TryGetValue(key,out var cut))
                {
                    float Scalar(uint index,Vector3 coordinate)
                    {
                        for(int axis=0;axis<3;axis++)
                            if(coordinate[axis]==0||coordinate[axis]==plan.Cells)return plan.BoundaryLattice[index];
                        if(!endpointSamples.TryGetValue(index,out float value))
                        {value=(float)SampleCrossing(origin+coordinate*plan.Step);endpointSamples.Add(index,value);}
                        return value;
                    }
                    float va=Scalar(ia,a),vb=Scalar(ib,b);
                    if((va<0)==(vb<0))
                    {readFailure="A precision-sensitive GPU edge has different canonical scalar signs";return false;}
                    point=Crossing(origin+a*plan.Step,origin+b*plan.Step,va,vb,UnknownController,UnknownController);
                    normal=SmoothSurface?Vector3.Zero:Field!.Normal(point);cut=(point,normal);canonicalCuts.Add(key,cut);
                }
                point=cut.Point;normal=cut.Normal;
            }
            if(!SmoothSurface&&_normalCache.Count<65536)_normalCache[point]=normal;
            var local=point-origin;
            bool valid=local.X>=-.01f&&local.Y>=-.01f&&local.Z>=-.01f&&local.X<=64.01f&&local.Y<=64.01f&&local.Z<=64.01f;
            if(!valid)readFailure=$"vertex={index}, edges={ia}/{ib}, point={local}";
            return valid;
        }
        for(int i=0;i<product.VertexCount;i+=3)
        {
            if(i%768==0)CaveJobCancellation.Checkpoint();
            uint metadata=EdgeMetadata(i);
            if((metadata&(quadStart|ambiguousQuad))==(quadStart|ambiguousQuad))
            {
                bool alternate=(metadata&alternateQuad)!=0,flip=(metadata&flippedQuad)!=0;
                int one=flip?2:1,two=alternate?(flip?5:4):(flip?1:2),three=alternate?(flip?1:2):(flip?4:5);
                if(!Read(i,out var v0,out _)||!Read(i+one,out var v1,out _)||!Read(i+two,out var v2,out _)||!Read(i+three,out var v3,out _))
                {failure="GPU returned invalid ambiguous tetrahedron: "+readFailure;return null;}
                bool canonical=BetterQuadDiagonal(v0,v1,v2,v3);
                if(canonical!=alternate)ComputeChangedQuadDiagonals++;
                case_flip=flip;
                if(canonical){emit(v0,v1,v3);emit(v1,v2,v3);}
                else{emit(v0,v1,v2);emit(v0,v2,v3);}
                i+=3;continue;
            }
            if(!Read(i,out var a,out _)||!Read(i+1,out var b,out _)||!Read(i+2,out var c,out _))
            {failure="GPU returned invalid or out-of-cell geometry: "+readFailure;return null;}
            case_flip=false;emit(a,b,c);
        }
        if(SmoothSurface)_relaxation.Write(Field!,origin,false,_preciseShores.Length!=0,_vertices,_normals);
        GpuComputeVertices=product.VertexCount;ComputeCanonicalCrossings=canonicalCuts.Count;
        if(_vertices.Count==0)return new A();
        var arrays=new A();arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex]=vertices;arrays[(int)Mesh.ArrayType.Normal]=normals;arrays[(int)Mesh.ArrayType.Color]=colors;
        return arrays;
    }
}
