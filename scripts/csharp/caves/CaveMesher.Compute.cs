using Godot;
using System;
using System.Buffers.Binary;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Caves;

public partial class CaveMesher
{
    internal CaveComputePipeline? ComputePipeline{get;set;}
    internal int ComputePriority{get;set;}
    internal int GpuComputeVertices{get;private set;}
    internal D ComputeReport{get;private set;}=new();

    /// <summary>The streaming caller owns admission and field lifetime. CPU
    /// stages run on admitted tasks; GPU fences/readback are awaited without
    /// parking a terrain or managed worker thread.</summary>
    internal async Task<A> BuildAsync(GodotObject volume,Vector3I coordinate,double step,CancellationToken token)
    {
        var compute=ComputePipeline;long started=Stopwatch.GetTimestamp();
        GpuComputeVertices=0;ComputeReport=new();
        using var attempt=compute is not null&&volume is CaveField field
            ?compute.BeginAttempt(field,(int)(64/step)+1):null;
        bool usedGpu=false;string failure=compute?.FallbackReason??"No cave compute service";
        CaveComputePlan? plan=null;CaveComputeProduct? product=null;A? result=null;
        if(attempt?.UseGpu==true&&volume is CaveField native&&step is 2 or 4)
        {
            plan=await Task.Run(()=>
            {
                using var cancellation=CaveJobCancellation.Enter(token);token.ThrowIfCancellationRequested();
                if(!native.HasChunk(coordinate))return null;
                return CaveComputePlan.Create(native,(Vector3)coordinate*64,(int)(64/step)+1,(float)step,out failure,!SmoothSurface);
            },token).ConfigureAwait(false);
            if(plan is not null)
            {
                plan.Priority=ComputePriority;
                product=await compute!.GenerateAsync(plan,token).ConfigureAwait(false);
                token.ThrowIfCancellationRequested();
                if(product is not null)
                {
                    result=await Task.Run(()=>
                    {
                        using var cancellation=CaveJobCancellation.Enter(token);token.ThrowIfCancellationRequested();
                        return ConsumeCompute(volume,coordinate,plan,product,out failure);
                    },token).ConfigureAwait(false);
                    usedGpu=result is not null;
                }
                else failure=compute.FallbackReason;
            }
        }
        if(result is null)
        {
            result=await Task.Run(()=>
            {
                using var cancellation=CaveJobCancellation.Enter(token);token.ThrowIfCancellationRequested();
                return build(volume,coordinate,step);
            },token).ConfigureAwait(false);
            if(attempt?.UseGpu==true)compute?.RecordFallback(failure);
        }
        double elapsed=Stopwatch.GetElapsedTime(started).TotalMilliseconds;
        attempt?.Complete(elapsed);compute?.RecordCompletedJob(usedGpu,elapsed);
        GpuFallbackReason=usedGpu?"":failure;
        ComputeReport=new D{["backend"]=usedGpu?"GPU compute":"CPU",["total_ms"]=elapsed,["fallback_reason"]=usedGpu?"":failure,
            ["preparation_ms"]=plan?.PreparationMilliseconds??0,["queue_ms"]=product?.QueueMilliseconds??0,
            ["render_thread_dispatch_ms"]=product?.DispatchMilliseconds??0,["compute_and_readback_ms"]=product?.ReadbackMilliseconds??0,
            ["readback_bytes"]=product?.TransferBytes??0,["gpu_vertices"]=GpuComputeVertices,
            ["canonical_boundary_samples"]=usedGpu?plan!.CanonicalSamples:0,["unique_features"]=plan?.FeatureCount??0,
            ["spatial_references"]=plan?.ReferenceCount??0};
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
        string readFailure="";
        Vector3 Coordinate(uint i)=>new((int)i%row,(int)i/row%row,(int)i/plane);
        bool Read(int index,out Vector3 point,out Vector3 normal)
        {
            int at=index*CaveComputePipeline.VertexStride;
            float F(int offset)=>BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(at+offset,4)));
            point=new Vector3(F(0),F(4),F(8))+origin;
            normal=new Vector3(F(16),F(20),F(24));
            uint ia=BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(at+12,4));
            uint ib=BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(at+28,4));
            if(ia>=plan.LatticeCount||ib>=plan.LatticeCount||!point.IsFinite()||!normal.IsFinite())
            {readFailure=$"vertex={index}, edges={ia}/{ib}, point={point-origin}, normal={normal}";return false;}
            var a=Coordinate(ia);var b=Coordinate(ib);bool boundary=false;
            for(int axis=0;axis<3;axis++)if(a[axis]==b[axis]&&(a[axis]==0||a[axis]==plan.Cells)){boundary=true;break;}
            if(boundary)
            {
                // Every physical chunk-face crossing is computed from the
                // exact canonical scalar and root solver, independent of
                // backend, job order or GPU floating-point implementation.
                point=Crossing(origin+a*plan.Step,origin+b*plan.Step,plan.BoundaryLattice[ia],plan.BoundaryLattice[ib],UnknownController,UnknownController);
                normal=Field!.Normal(point);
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
            if(!Read(i,out var a,out _)||!Read(i+1,out var b,out _)||!Read(i+2,out var c,out _))
            {failure="GPU returned invalid or out-of-cell geometry: "+readFailure;return null;}
            case_flip=false;emit(a,b,c);
        }
        if(SmoothSurface)_relaxation.Write(Field!,origin,false,_preciseShores.Length!=0,_vertices,_normals);
        GpuComputeVertices=product.VertexCount;
        if(_vertices.Count==0)return new A();
        var arrays=new A();arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex]=vertices;arrays[(int)Mesh.ArrayType.Normal]=normals;arrays[(int)Mesh.ArrayType.Color]=colors;
        return arrays;
    }
}
