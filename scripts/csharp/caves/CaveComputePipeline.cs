using Godot;
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using PredatorIsle.Terrain;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Caves;

public enum CaveGenerationMode { Cpu=0,Gpu=1,Auto=2 }

/// <summary>Bounded render-device compute queue. Only render-thread callbacks
/// touch device resources. Awaiting a result never occupies a terrain worker;
/// the two asynchronous reads contain only the count and compact final mesh.</summary>
public partial class CaveComputePipeline:Node
{
    internal const string ShaderPath="res://shaders/cave_mesh_compute.glsl";
    internal const int VertexStride=32,MaximumVertices=393216,MaximumSlots=4;
    public CaveGenerationMode Mode{get;set;}=CaveGenerationMode.Auto;
    public int MaximumInFlight{get;set;}=3;
    public int MaximumQueued{get;set;}=24;
    public double RequestTimeoutSeconds{get;set;}=5;
    public bool IsAvailable=>Volatile.Read(ref available)!=0&&Volatile.Read(ref stopped)==0&&Mode!=CaveGenerationMode.Cpu;
    public string FallbackReason=>fallbackReason;
    internal readonly TerrainGpuAdaptivePolicy AdaptivePolicy=new();
    private string fallbackReason="Compute pipeline is warming up";
    private int available,stopped,pumpScheduled;
    private RenderingDevice? device;
    private Rid shader,pipeline;
    private readonly object gate=new();
    private readonly PriorityQueue<Request,(int Priority,long Sequence)> pending=new();
    private readonly HashSet<Request> live=new();
    private readonly List<Slot> slots=new();
    // Godot executes download callbacks while iterating the current frame's
    // readback list. Starting another download inside a callback appends to
    // that list before its copy commands have run. Resume from a later pump.
    private readonly ConcurrentQueue<Action> renderContinuations=new();
    private long sequence,completed,cancelled,failed,cpuJobs,gpuJobs,readbackBytes;
    private double cpuMilliseconds,gpuMilliseconds,lastQueue,lastDispatch,lastReadback;
    private long allocatedBytes;

    private sealed class Request
    {
        internal required CaveComputePlan Plan;
        internal readonly TaskCompletionSource<CaveComputeProduct?> Completion=new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal long Enqueued=Stopwatch.GetTimestamp(),Dispatched;
        internal double DispatchMilliseconds,QueueMilliseconds;
        internal CancellationTokenRegistration Cancellation;
    }
    private sealed class Slot
    {
        internal Rid Input,Lattice,Counts,Vertices,Edges,Uniforms;
        internal uint InputBytes,LatticeBytes,CountBytes,EdgeBytes;
        internal Request? Request;
    }

    public override void _Ready()
    {
        if(Mode==CaveGenerationMode.Cpu){fallbackReason="Cave generation is set to CPU";return;}
        if(DisplayServer.GetName()=="headless"){fallbackReason="Headless renderer has no compute device";return;}
        string method=RenderingServer.GetCurrentRenderingMethod();
        if(method=="gl_compatibility"){fallbackReason="Compatibility rendering has no compute device";return;}
        string source=FileAccess.GetFileAsString(ShaderPath).Replace("#[compute]","");
        if(string.IsNullOrWhiteSpace(source)){fallbackReason="Cave compute shader is missing";return;}
        RenderingServer.CallOnRenderThread(Callable.From(()=>Initialize(source)));
    }
    private void Initialize(string source)
    {
        if(Volatile.Read(ref stopped)!=0)return;
        try
        {
            device=RenderingServer.GetRenderingDevice();
            if(device is null){fallbackReason="Rendering backend has no compute device";return;}
            using var shaderSource=new RDShaderSource{SourceCompute=source};
            using var spirv=device.ShaderCompileSpirVFromSource(shaderSource);
            string error=spirv.GetStageCompileError(RenderingDevice.ShaderStage.Compute);
            if(!string.IsNullOrEmpty(error)){fallbackReason="Cave compute shader compilation failed: "+error;return;}
            shader=device.ShaderCreateFromSpirV(spirv);
            pipeline=device.ComputePipelineCreate(shader);
            if(!shader.IsValid||!pipeline.IsValid||!device.ComputePipelineIsValid(pipeline))
            {fallbackReason="Cave compute pipeline creation failed";ReleaseDeviceResources();return;}
            fallbackReason="";Volatile.Write(ref available,1);
        }
        catch(Exception error)
        {fallbackReason="Cave compute initialization failed: "+error.Message;ReleaseDeviceResources();}
    }

    internal TerrainGpuAdaptivePolicy.Attempt BeginAttempt(CaveField field,int row)
    {
        if(!IsAvailable)return TerrainGpuAdaptivePolicy.Explicit(false);
        if(Mode==CaveGenerationMode.Gpu)return TerrainGpuAdaptivePolicy.Explicit(true);
        // Similar resolution and local occupancy are compared separately.
        return AdaptivePolicy.Begin(new TerrainGpuAdaptivePolicy.Key(0,row,field.StratigraphyEnabled?1:0,
            Math.Min(31,field.Begins.Count/128)));
    }
    internal void RecordCompletedJob(bool gpu,double milliseconds)
    {
        lock(gate)
        {
            if(gpu){gpuJobs++;gpuMilliseconds+=milliseconds;}
            else{cpuJobs++;cpuMilliseconds+=milliseconds;}
        }
    }
    internal void RecordFallback(string reason)
    {if(!string.IsNullOrEmpty(reason))lock(gate){fallbackReason=reason;}}

    internal Task<CaveComputeProduct?> GenerateAsync(CaveComputePlan plan,CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        if(!IsAvailable)return Task.FromResult<CaveComputeProduct?>(null);
        var request=new Request{Plan=plan};
        lock(gate)
        {
            if(stopped!=0||pending.Count>=Math.Clamp(MaximumQueued,1,64))
            {fallbackReason="Bounded cave compute queue is full";return Task.FromResult<CaveComputeProduct?>(null);}
            live.Add(request);pending.Enqueue(request,(plan.Priority,sequence++));
        }
        request.Cancellation=cancellation.Register(()=>
        {
            if(request.Completion.TrySetCanceled(cancellation))Interlocked.Increment(ref cancelled);
        });
        return request.Completion.Task;
    }

    public override void _Process(double delta)
    {
        if(stopped!=0)return;
        long now=Stopwatch.GetTimestamp();
        lock(gate)
        {
            foreach(var request in live)
                if(!request.Completion.Task.IsCompleted&&Stopwatch.GetElapsedTime(request.Enqueued,now).TotalSeconds>Math.Max(.25,RequestTimeoutSeconds))
                {
                    fallbackReason="Cave compute request exceeded its bounded deadline";
                    if(request.Completion.TrySetResult(null))Interlocked.Increment(ref failed);
                }
            if(pending.Count==0&&renderContinuations.IsEmpty)return;
        }
        if(IsAvailable&&Interlocked.CompareExchange(ref pumpScheduled,1,0)==0)
            RenderingServer.CallOnRenderThread(Callable.From(Pump));
    }
    private void Pump()
    {
        try
        {
            if(!IsAvailable||device is null)return;
            while(renderContinuations.TryDequeue(out var continuation))continuation();
            int dispatched=0,limit=Math.Clamp(MaximumInFlight,1,MaximumSlots);
            while(dispatched<2)
            {
                Slot? slot=null;
                foreach(var existing in slots)if(existing.Request is null){slot=existing;break;}
                if(slot is null)
                {
                    if(slots.Count>=limit)break;
                    slot=new Slot();slots.Add(slot);
                }
                Request? request=null;
                lock(gate)
                {
                    while(pending.TryDequeue(out var candidate,out _))
                    {
                        if(candidate.Completion.Task.IsCompleted){live.Remove(candidate);candidate.Cancellation.Dispose();continue;}
                        request=candidate;break;
                    }
                }
                if(request is null)break;
                slot.Request=request;dispatched++;
                try{Dispatch(slot,request);}
                catch(Exception error){Finish(slot,null,"Cave compute dispatch failed: "+error.Message);}
            }
        }
        finally{Volatile.Write(ref pumpScheduled,0);}
    }
    private void Dispatch(Slot slot,Request request)
    {
        var plan=request.Plan;var rd=device!;
        uint latticeBytes=checked((uint)plan.LatticeCount*4);
        uint countBytes=checked((uint)(4+plan.Cells*plan.Cells*plan.Cells*2)*4);
        bool changed=EnsureBuffer(ref slot.Input,ref slot.InputBytes,checked((uint)plan.Inputs.Length));
        changed|=EnsureBuffer(ref slot.Lattice,ref slot.LatticeBytes,latticeBytes);
        changed|=EnsureBuffer(ref slot.Counts,ref slot.CountBytes,countBytes);
        changed|=EnsureBuffer(ref slot.Edges,ref slot.EdgeBytes,checked((uint)plan.LatticeCount*7*VertexStride));
        if(!slot.Vertices.IsValid)
        {
            slot.Vertices=rd.StorageBufferCreate(MaximumVertices*VertexStride);
            Interlocked.Add(ref allocatedBytes,MaximumVertices*VertexStride);changed=true;
        }
        if(changed||!slot.Uniforms.IsValid)
        {
            if(slot.Uniforms.IsValid)rd.FreeRid(slot.Uniforms);
            var uniforms=new Godot.Collections.Array<RDUniform>();
            var buffers=new[]{slot.Input,slot.Lattice,slot.Counts,slot.Vertices,slot.Edges};
            foreach(var buffer in buffers)
            {
                using var uniform=new RDUniform{UniformType=RenderingDevice.UniformType.StorageBuffer,Binding=uniforms.Count};
                uniform.AddId(buffer);uniforms.Add(uniform);
            }
            slot.Uniforms=rd.UniformSetCreate(uniforms,shader,0);
        }
        if(!slot.Uniforms.IsValid)throw new InvalidOperationException("Compute uniform set is invalid");
        var boundaryBytes=new byte[latticeBytes];Buffer.BlockCopy(plan.BoundaryLattice,0,boundaryBytes,0,boundaryBytes.Length);
        request.Dispatched=Stopwatch.GetTimestamp();
        request.QueueMilliseconds=Stopwatch.GetElapsedTime(request.Enqueued,request.Dispatched).TotalMilliseconds;
        if(rd.BufferUpdate(slot.Input,0,(uint)plan.Inputs.Length,plan.Inputs)!=Error.Ok||
            rd.BufferUpdate(slot.Lattice,0,latticeBytes,boundaryBytes)!=Error.Ok||rd.BufferClear(slot.Counts,0,countBytes)!=Error.Ok)
            throw new InvalidOperationException("Compute input upload failed");
        long list=rd.ComputeListBegin();
        rd.ComputeListBindComputePipeline(list,pipeline);rd.ComputeListBindUniformSet(list,slot.Uniforms,0);
        byte[] push=new byte[16];BinaryPrimitives.WriteUInt32LittleEndian(push.AsSpan(4),MaximumVertices);
        uint cubeCount=(uint)(plan.Cells*plan.Cells*plan.Cells);
        for(uint pass=0;pass<6;pass++)
        {
            if(pass==4&&!plan.ComputeNormals)continue;
            BinaryPrimitives.WriteUInt32LittleEndian(push,pass);rd.ComputeListSetPushConstant(list,push,16);
            uint size=pass==0?(uint)plan.LatticeCount:pass==2?128:pass==3?(uint)plan.LatticeCount*7:pass==4?(uint)plan.LatticeCount*21:cubeCount;
            rd.ComputeListDispatch(list,(size+127)/128,1,1);
            if(pass<5)rd.ComputeListAddBarrier(list);
        }
        rd.ComputeListEnd();
        request.DispatchMilliseconds=Stopwatch.GetElapsedTime(request.Dispatched).TotalMilliseconds;
        var error=rd.BufferGetDataAsync(slot.Counts,Callable.From<byte[]>(bytes=>renderContinuations.Enqueue(()=>HeaderReady(slot,request,bytes))),0,16);
        if(error!=Error.Ok)throw new InvalidOperationException("Asynchronous count readback failed: "+error);
    }
    private bool EnsureBuffer(ref Rid buffer,ref uint capacity,uint required)
    {
        if(buffer.IsValid&&capacity>=required)return false;
        if(buffer.IsValid){device!.FreeRid(buffer);Interlocked.Add(ref allocatedBytes,-capacity);}
        uint size=256;while(size<required)size=checked(size*2);
        buffer=device!.StorageBufferCreate(size);capacity=size;Interlocked.Add(ref allocatedBytes,size);
        if(!buffer.IsValid)throw new InvalidOperationException("Compute storage allocation failed");
        return true;
    }
    private void HeaderReady(Slot slot,Request request,byte[] bytes)
    {
        if(stopped!=0||!ReferenceEquals(slot.Request,request))return;
        if(request.Completion.Task.IsCompleted){Finish(slot,null);return;}
        if(bytes.Length!=16){Finish(slot,null,"Invalid compute count readback");return;}
        uint count=BinaryPrimitives.ReadUInt32LittleEndian(bytes);
        uint overflow=BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(4));
        if(overflow!=0||count>MaximumVertices||count%3!=0)
        {Finish(slot,null,"Cave mesh exceeds the bounded GPU vertex buffer");return;}
        if(count==0){Finish(slot,new CaveComputeProduct(Array.Empty<byte>(),0,request.QueueMilliseconds,request.DispatchMilliseconds,
            Stopwatch.GetElapsedTime(request.Dispatched).TotalMilliseconds,16));return;}
        var error=device!.BufferGetDataAsync(slot.Vertices,Callable.From<byte[]>(data=>renderContinuations.Enqueue(()=>VerticesReady(slot,request,(int)count,data))),0,count*VertexStride);
        if(error!=Error.Ok)Finish(slot,null,"Asynchronous mesh readback failed: "+error);
    }
    private void VerticesReady(Slot slot,Request request,int count,byte[] bytes)
    {
        if(stopped!=0||!ReferenceEquals(slot.Request,request))return;
        if(request.Completion.Task.IsCompleted){Finish(slot,null);return;}
        if(bytes.Length!=count*VertexStride){Finish(slot,null,"Invalid compute mesh readback length");return;}
        Finish(slot,new CaveComputeProduct(bytes,count,request.QueueMilliseconds,request.DispatchMilliseconds,
            Stopwatch.GetElapsedTime(request.Dispatched).TotalMilliseconds,bytes.Length+16));
    }
    private void Finish(Slot slot,CaveComputeProduct? product,string failure="")
    {
        var request=slot.Request;if(request is null)return;slot.Request=null;
        lock(gate)
        {
            live.Remove(request);
            if(!string.IsNullOrEmpty(failure))fallbackReason=failure;
            if(product is not null){lastQueue=product.QueueMilliseconds;lastDispatch=product.DispatchMilliseconds;lastReadback=product.ReadbackMilliseconds;}
        }
        if(request.Completion.TrySetResult(product))
        {
            if(product is null)Interlocked.Increment(ref failed);
            else{Interlocked.Increment(ref completed);Interlocked.Add(ref readbackBytes,product.TransferBytes);}
        }
        request.Cancellation.Dispose();
    }
    public D GetDiagnostics()
    {
        lock(gate)
        {
            return new D{["configured_backend"]=Mode.ToString(),["available"]=IsAvailable,["fallback_reason"]=fallbackReason,
                ["queued"]=pending.Count,["active"]=live.Count-pending.Count,["completed"]=Interlocked.Read(ref completed),
                ["cancelled"]=Interlocked.Read(ref cancelled),["failed"]=Interlocked.Read(ref failed),
                ["cpu_jobs"]=cpuJobs,["gpu_jobs"]=gpuJobs,["cpu_average_total_ms"]=cpuJobs==0?0:cpuMilliseconds/cpuJobs,
                ["gpu_average_total_ms"]=gpuJobs==0?0:gpuMilliseconds/gpuJobs,["last_queue_ms"]=lastQueue,
                ["last_render_thread_dispatch_ms"]=lastDispatch,["last_compute_and_readback_ms"]=lastReadback,
                ["readback_bytes"]=Interlocked.Read(ref readbackBytes),["device_buffer_bytes"]=Interlocked.Read(ref allocatedBytes),
                ["gpu_timing_scope"]="compute plus asynchronous readback latency; hardware timestamp not available",
                ["accelerated_stages"]="density, geological noise, spatial rejection, tetrahedral topology, refined crossings, vertices, normals",
                ["cpu_stages"]="canonical boundary, terrain roof and precise-shore cases, final relaxation, biome binding, collision"};
        }
    }
    public void Shutdown()
    {
        if(Interlocked.Exchange(ref stopped,1)!=0)return;
        Volatile.Write(ref available,0);
        lock(gate)
        {
            foreach(var request in live)
            {if(request.Completion.TrySetResult(null))Interlocked.Increment(ref cancelled);request.Cancellation.Dispose();}
            pending.Clear();live.Clear();
            renderContinuations.Clear();
        }
        RenderingServer.CallOnRenderThread(Callable.From(ReleaseDeviceResources));
    }
    private void ReleaseDeviceResources()
    {
        if(device is null)return;
        foreach(var slot in slots)
        {
            foreach(var rid in new[]{slot.Uniforms,slot.Input,slot.Lattice,slot.Counts,slot.Vertices,slot.Edges})if(rid.IsValid)device.FreeRid(rid);
            slot.Request=null;
        }
        slots.Clear();
        if(pipeline.IsValid)device.FreeRid(pipeline);
        if(shader.IsValid)device.FreeRid(shader);
        pipeline=default;shader=default;device=null;Interlocked.Exchange(ref allocatedBytes,0);
    }
    public override void _ExitTree()=>Shutdown();
}
