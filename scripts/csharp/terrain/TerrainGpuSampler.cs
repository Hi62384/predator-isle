using Godot;
using System;
using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace PredatorIsle.Terrain;

/// <summary>
/// Bounded Compatibility-renderer numerical generation queue. Workers submit immutable
/// plans; only the main thread creates resources or reads the finished render target.
/// A failed, cancelled or unsupported request returns null so the canonical CPU path runs.
/// </summary>
public partial class TerrainGpuSampler : Node
{
    public const int ScalarsPerSample = 8;
    private const int RawScalarsPerSample = 9;
    public const int MaximumSamples = 65536;
    // Above this validated range, float evaluation can differ by centimetres from
    // the canonical double-coordinate terrain. Use the CPU there, even on fast GPUs.
    public const float MaximumCoordinate = 32768;
    public int MaximumInFlight { get; set; } = 2;
    internal TerrainFrameGate? FrameGate{get;set;}
    // Experimental until actual shader parity and GPU timings have passed on
    // the active driver. Existing fragment baking is the safe default.
    public bool PreferVertexBake { get; set; }
    internal bool EnableBiomeNoise{get;set;}
    internal TerrainBiomeNoiseGpu? BiomeNoise{get;private set;}
    internal TerrainBiomeNoiseGpu? BiomeShape{get;private set;}
    public long VertexBakeFlights { get; private set; }
    public int MaximumReadbacksPerFrame { get; set; } = 1;
    public int MaximumQueuedRequests { get; set; } = 16;
    public double RequestTimeoutSeconds { get; set; } = 30;
    // Runtime retains its 30s default. Explicit software-Vulkan validation
    // can opt into a longer bounded cold-driver compilation allowance.
    internal const double MaximumRequestTimeoutSeconds=180;
    public bool Available => Volatile.Read(ref available)!=0&&Volatile.Read(ref disabledByValidation)==0;
    internal bool AcceptingNumericalWork=>Available&&FrameGate is not {AllowSubmission:false};
    private const int AutomaticRawBatch=8192;
    public int QueuedRequests => Volatile.Read(ref queued);
    public long RawCacheHits => Interlocked.Read(ref rawCacheHits);
    public int RawCacheEntries { get { lock (rawCacheLock) return rawCache.Count; } }
    public long CreatedRenderTargets { get; private set; }
    public long ReusedRenderTargets { get; private set; }
    public long ReusedPlanTextures { get; private set; }
    public long RejectedNumericalBatches => Interlocked.Read(ref numericalRejections);
    public long CompletedRequests { get; private set; }
    public long CompletedSamples { get; private set; }
    public long FailedRequests { get; private set; }
    public long ReadbackBytes { get; private set; }
    public long Readbacks { get; private set; }
    public long GeneratedRawSamples { get; private set; }
    /// <summary>GPU GetImage/GetData transfer time; excludes CPU decode and demultiplexing.</summary>
    public double ReadbackMilliseconds { get; private set; }
    public string LastFailure { get; private set; } = "";

    private sealed class Request : IDisposable
    {
        public readonly GrasslandGpuParameters Parameters;
        public readonly Vector2[] Positions;
        public readonly GrasslandGpuHydrology Hydrology;
        public readonly Vector4[] Coordinates;
        public readonly TaskCompletionSource<float[]?> Completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public readonly CancellationToken Cancellation;
        public readonly CancellationTokenSource Lifetime;
        public CancellationTokenRegistration Registration;
        public readonly double TimeoutSeconds;
        public readonly ulong Started=Time.GetTicksUsec();
        public string Stage="queued";
        public Request(GrasslandGpuParameters parameters,Vector2[] positions,GrasslandGpuHydrology hydrology,Vector4[] coordinates,CancellationToken cancellation,double timeoutSeconds)
        {
            Parameters=parameters;Positions=positions;Hydrology=hydrology;Coordinates=coordinates;
            Lifetime=CancellationTokenSource.CreateLinkedTokenSource(cancellation);
            TimeoutSeconds=Math.Clamp(timeoutSeconds,1,MaximumRequestTimeoutSeconds);
            Lifetime.CancelAfter(TimeSpan.FromSeconds(TimeoutSeconds));
            Cancellation=Lifetime.Token;
            // Register the linked lifetime token, not just the caller token:
            // CancelAfter must unblock a worker even if the renderer never draws.
            Registration=Lifetime.Token.Register(()=>Completion.TrySetResult(null));
        }
        public void Dispose(){Registration.Dispose();Lifetime.Dispose();}
    }
    // Cache only the immutable raw grassland field, never final terrain/cave
    // products. Parameter equivalence includes the world seed and every supported
    // noise/material control, so revisits and adjacent workers reuse identical work.
    private readonly record struct RawSample(Vector4 First,Vector4 Second,float Detail)
    {
        public void CopyTo(Span<float> target)
        {
            target[0]=First.X;target[1]=First.Y;target[2]=First.Z;target[3]=First.W;
            target[4]=Second.X;target[5]=Second.Y;target[6]=Second.Z;target[7]=Second.W;target[8]=Detail;
        }
        public static RawSample From(ReadOnlySpan<float> values)=>
            new(new Vector4(values[0],values[1],values[2],values[3]),
                new Vector4(values[4],values[5],values[6],values[7]),values[8]);
    }
    private const int RawCacheCapacity=32768;
    private readonly object rawCacheLock=new();
    private readonly Dictionary<Vector2,RawSample> rawCache=new();
    private readonly Queue<Vector2> rawCacheOrder=new();
    private GrasslandGpuParameters? rawCacheParameters;
    private long rawCacheHits,numericalRejections;
    private int disabledByValidation;

    // Viewport construction and shader material setup are expensive on integrated
    // GPUs. A retired target is reused for the next bake; its input textures stay
    // valid until they are replaced or the target is destroyed.
    private sealed record RenderTarget(SubViewport Viewport,ShaderMaterial Material,
        ImageTexture Input,ImageTexture Rivers,ImageTexture Lakes);
    private readonly Stack<RenderTarget> idleTargets=new();

    private sealed class Flight
    {
        public required Request[] Requests;
        public required int[][] SampleIndices;
        public required int SampleCount;
        public required SubViewport Viewport;
        public required ShaderMaterial Material;
        public required ImageTexture Input;
        public required ImageTexture Rivers;
        public required ImageTexture Lakes;
        public required int Columns;
        public required int Rows;
        public required long DrawVersion;
        public bool SampleMajor;
        public Task<DecodedFlight>? DecodeTask;
    }
    private sealed record DecodedFlight(float[][]? Values,string Error);
    private static DecodedFlight DecodeFlight(byte[] bytes,int count,int columns,int rows,bool sampleMajor,int[][] maps)
    {
        try
        {
            var values=Decode(bytes,count,columns,rows,sampleMajor);
            var result=new float[maps.Length][];
            for(int request=0;request<maps.Length;request++)
            {
                var indices=maps[request];var output=new float[indices.Length*RawScalarsPerSample];
                for(int sample=0;sample<indices.Length;sample++)
                    values.AsSpan(indices[sample]*RawScalarsPerSample,RawScalarsPerSample)
                        .CopyTo(output.AsSpan(sample*RawScalarsPerSample));
                result[request]=output;
            }
            return new(result,"");
        }
        catch(Exception error){return new(null,error.Message);}
    }
    private readonly ConcurrentQueue<Request> pending = new();
    private readonly List<Flight> flights = new();
    private readonly object lifecycle = new();
    private Shader? shader,vertexShader;
    private readonly TerrainGpuVertexQuads vertexQuads=new();
    private bool subscribed;
    private int available,queued;
    private long drawVersion;

    // Software Vulkan vertex compilers have exceeded bounded multi-GiB memory
    // budgets in native validation. Compatibility's tested path is retained;
    // Forward+/Mobile software drivers use their validated fragment fallback.
    internal static bool SoftwareVulkanVertexUnsupported(string renderingMethod,string adapter)
    {
        if(renderingMethod!="forward_plus"&&renderingMethod!="mobile")return false;
        return adapter.Contains("llvmpipe",StringComparison.OrdinalIgnoreCase)||
               adapter.Contains("lavapipe",StringComparison.OrdinalIgnoreCase)||
               adapter.Contains("softpipe",StringComparison.OrdinalIgnoreCase)||
               adapter.Contains("swiftshader",StringComparison.OrdinalIgnoreCase)||
               adapter.Contains("software",StringComparison.OrdinalIgnoreCase);
    }

    public override void _Ready()
    {
        ProcessMode=ProcessModeEnum.Always;
        // Headless authority always uses the canonical CPU generator and never awaits a draw.
        if(DisplayServer.GetName()=="headless")return;
        shader=GD.Load<Shader>("res://shaders/grassland_gpu.gdshader");
        if(shader is null){LastFailure="Grassland GPU shader could not be loaded.";return;}
        if(PreferVertexBake&&SoftwareVulkanVertexUnsupported(
            RenderingServer.GetCurrentRenderingMethod(),RenderingServer.GetVideoAdapterName()))
        {
            PreferVertexBake=false;
            LastFailure="Software Vulkan vertex baking disabled to avoid memory exhaustion; using fragment shader.";
        }
        if(PreferVertexBake)
        {
            vertexShader=GD.Load<Shader>("res://shaders/grassland_gpu_vertex.gdshader");
            if(vertexShader is null)
            {PreferVertexBake=false;LastFailure="Vertex-bake shader unavailable; fragment-bake fallback retained.";}
        }
        if(EnableBiomeNoise)
        {
            BiomeNoise=new TerrainBiomeNoiseGpu{Name="BiomeNoiseGeneration",RequestTimeoutSeconds=RequestTimeoutSeconds,FrameGate=FrameGate};
            AddChild(BiomeNoise);
            BiomeShape=new TerrainBiomeNoiseGpu{Name="BiomeShapeGeneration",ShaderPath=TerrainBiomeShapePlan.ShaderPath,RequestTimeoutSeconds=RequestTimeoutSeconds,FrameGate=FrameGate};
            AddChild(BiomeShape);
        }
        RenderingServer.FramePostDraw+=OnPostDraw;
        subscribed=true;
        Volatile.Write(ref available,1);
    }
    private void OnPostDraw()=>Interlocked.Increment(ref drawVersion);

    /// <summary>
    /// Thread-safe submission from the owner of the worker-local field. Capture reads only
    /// configuration and canonical geographic planning; no graphics object is created on
    /// that worker. Results are sample-major:
    /// value.xyz, surface.xy, geology.xyz. Coordinates must match CPU float input positions.
    /// </summary>
    public async Task<float[]?> SampleAsync(GrasslandField field,Vector2[] positions,CancellationToken cancellation=default)
    {
        if(!AcceptingNumericalWork||positions.Length==0||positions.Length>MaximumSamples||cancellation.IsCancellationRequested)
            return null;
        foreach(var point in positions)if(!SupportedPosition(point))return null;
        var parameters=GrasslandGpuParameters.Capture(field);
        if(parameters is null)return null;
        double step=Math.Min(field.settings.Get("grass_field_spacing").AsDouble(),Math.Max(1,field.settings.Get("grass_river_width").AsDouble()*.25));
        positions=(Vector2[])positions.Clone();
        var result=new float[checked(positions.Length*ScalarsPerSample)];
        // Each interpolated query needs at most four coarse corners and one exact
        // relief point. Split before expansion so every graphics job stays bounded.
        int queryBatch=(FrameGate is null?MaximumSamples:AutomaticRawBatch)/5;
        try
        {
            for(int offset=0;offset<positions.Length;offset+=queryBatch)
            {
                if(cancellation.IsCancellationRequested||!AcceptingNumericalWork)return null;
                int length=Math.Min(queryBatch,positions.Length-offset);
                var plan=GrasslandGpuSamplePlan.Create(positions.AsSpan(offset,length),step,cancellation);
                if(plan is null)return null;
                // Network/site placement is CPU planning. Its cached columns use double
                // intermediates before publishing floats, exactly like the canonical field.
                var raw=new float[checked(plan.RawPositions.Length*RawScalarsPerSample)];
                var missing=new List<Vector2>();var indices=new List<int>();
                lock(rawCacheLock)
                {
                    if(rawCacheParameters is null||!rawCacheParameters.Equivalent(parameters))
                    {rawCache.Clear();rawCacheOrder.Clear();rawCacheParameters=parameters;}
                    for(int i=0;i<plan.RawPositions.Length;i++)
                    {
                        if((i&1023)==0)cancellation.ThrowIfCancellationRequested();
                        if(rawCache.TryGetValue(plan.RawPositions[i],out var stored))
                        {stored.CopyTo(raw.AsSpan(i*RawScalarsPerSample,RawScalarsPerSample));Interlocked.Increment(ref rawCacheHits);}
                        else {missing.Add(plan.RawPositions[i]);indices.Add(i);}
                    }
                }
                if(missing.Count>0)
                {
                    var needed=missing.ToArray();
                    var hydrology=GrasslandGpuHydrology.Capture(field,needed,cancellation);
                    var fetched=await Enqueue(field,parameters,needed,hydrology,cancellation).ConfigureAwait(false);
                    if(fetched is null||cancellation.IsCancellationRequested)return null;
                    if(fetched.Length!=needed.Length*RawScalarsPerSample)return null;
                    for(int i=0;i<needed.Length;i++)
                        fetched.AsSpan(i*RawScalarsPerSample,RawScalarsPerSample)
                            .CopyTo(raw.AsSpan(indices[i]*RawScalarsPerSample,RawScalarsPerSample));
                    StoreRaw(parameters,needed,fetched);
                }
                var values=plan.Interpolate(raw);values.CopyTo(result,offset*ScalarsPerSample);
            }
            return result;
        }
        catch(OperationCanceledException) when(cancellation.IsCancellationRequested){return null;}
        catch(OverflowException){return null;}
    }
    private void StoreRaw(GrasslandGpuParameters parameters,Vector2[] positions,float[] values)
    {
        lock(rawCacheLock)
        {
            // Another world or settings snapshot can take over while this GPU job
            // awaits its frame. Never insert stale data into the newer source.
            if(rawCacheParameters is null||!rawCacheParameters.Equivalent(parameters))return;
            for(int i=0;i<positions.Length;i++)
            {
                if(rawCache.ContainsKey(positions[i]))continue;
                while(rawCache.Count>=RawCacheCapacity&&rawCacheOrder.Count>0)
                    rawCache.Remove(rawCacheOrder.Dequeue());
                rawCache.Add(positions[i],RawSample.From(values.AsSpan(i*RawScalarsPerSample,RawScalarsPerSample)));
                rawCacheOrder.Enqueue(positions[i]);
            }
        }
    }
    internal void RejectNumericalResults()
    {
        // A parity failure in the new shader should demote that shader
        // immediately, before the existing repeated-failure CPU circuit-breaker.
        if(PreferVertexBake)
        {PreferVertexBake=false;LastFailure="GPU vertex baking rejected by numerical parity; falling back to fragment baking.";}
        lock(rawCacheLock){rawCache.Clear();rawCacheOrder.Clear();rawCacheParameters=null;}
        // A device that repeatedly returns unacceptable data should stop
        // dispatching GPU work instead of repeatedly blocking terrain workers.
        if(Interlocked.Increment(ref numericalRejections)>=3)
        {LastFailure="Repeated GPU/CPU numerical parity failures. Using CPU terrain generation.";Volatile.Write(ref disabledByValidation,1);}
    }
    internal void AcceptNumericalResults()=>Interlocked.Exchange(ref numericalRejections,0);

    private static bool SupportedPosition(Vector2 point)=>float.IsFinite(point.X)&&float.IsFinite(point.Y)&&Math.Abs(point.X)<=MaximumCoordinate&&Math.Abs(point.Y)<=MaximumCoordinate;
    private Task<float[]?> Enqueue(GrasslandField field,GrasslandGpuParameters parameters,Vector2[] positions,GrasslandGpuHydrology hydrology,CancellationToken cancellation)
    {
        if(!AcceptingNumericalWork)return Task.FromResult<float[]?>(null);
        var coordinates=GrasslandGpuCoordinates.Capture(field,parameters,positions,cancellation);
        lock(lifecycle)
        {
            // Shutdown cannot drain the queue between the availability check and enqueue.
            if(!Available||FrameGate is {AllowSubmission:false}||queued>=MaximumQueuedRequests)return Task.FromResult<float[]?>(null);
            Interlocked.Increment(ref queued);
            var request=new Request(parameters,positions,hydrology,coordinates,cancellation,RequestTimeoutSeconds);
            pending.Enqueue(request);return AwaitRequest(request,cancellation);
        }
    }

    private async Task<float[]?> AwaitRequest(Request request,CancellationToken caller)
    {
        var values=await request.Completion.Task.ConfigureAwait(false);
        // The deadline also fires while the rendering thread is blocked in
        // driver compilation. Record the cause on the waiting side, without
        // waiting for another rendered frame or mislabeling caller cancellation.
        if(values is null&&request.Cancellation.IsCancellationRequested)
        {
            string reason=caller.IsCancellationRequested?"cancelled by caller":"timed out";
            LastFailure=$"GPU numerical request {reason} ({request.Positions.Length} raw samples; "+
                $"{request.TimeoutSeconds:F0}s deadline; stage={Volatile.Read(ref request.Stage)}; "+
                $"elapsed={(Time.GetTicksUsec()-request.Started)/1000.0:F1}ms).";
        }
        return values;
    }

    public override void _Process(double delta)
    {
        if(Volatile.Read(ref disabledByValidation)!=0){Shutdown();return;}
        if(!Available)return;
        if(FrameGate is {AllowSubmission:false})
        {
            // Resolve queued/in-flight consumers immediately to canonical CPU.
            // No render-thread readback is necessary for a discarded flight.
            while(pending.TryDequeue(out var dropped))
            {Interlocked.Decrement(ref queued);dropped.Completion.TrySetResult(null);dropped.Dispose();}
            for(int i=flights.Count-1;i>=0;i--)
            {foreach(var item in flights[i].Requests)item.Completion.TrySetResult(null);Retire(i);}
            return;
        }
        long frame=(long)Engine.GetProcessFrames();
        int remaining=Math.Max(0,MaximumReadbacksPerFrame);
        for(int i=flights.Count-1;i>=0;i--)
        {
            var flight=flights[i];
            if(flight.Requests.All(request=>request.Completion.Task.IsCompleted)){Retire(i);continue;}
            if(flight.DecodeTask is {} decoding)
            {
                if(!decoding.IsCompleted)continue;
                var decoded=decoding.GetAwaiter().GetResult();
                if(decoded.Values is {} values)
                {
                    for(int requestIndex=0;requestIndex<flight.Requests.Length;requestIndex++)
                    {
                        var request=flight.Requests[requestIndex];
                        if(!request.Cancellation.IsCancellationRequested&&request.Completion.TrySetResult(values[requestIndex]))
                        {CompletedRequests++;CompletedSamples+=request.Positions.Length;}
                    }
                }
                else
                {
                    if(flight.SampleMajor)PreferVertexBake=false;
                    FailedRequests+=flight.Requests.Length;LastFailure=decoded.Error;
                    foreach(var request in flight.Requests)request.Completion.TrySetResult(null);
                }
                Retire(i);continue;
            }
            if(remaining==0||Interlocked.Read(ref drawVersion)<=flight.DrawVersion)continue;
            if(FrameGate is not null&&!FrameGate.TryAcquire(frame))break;
            remaining--;
            ulong operationStart=Time.GetTicksUsec();
            try
            {
                ulong start=Time.GetTicksUsec();
                using var image=flight.Viewport.GetTexture().GetImage();
                if(image is null||image.IsEmpty()||image.GetFormat()!=Image.Format.Rgba8||image.GetWidth()!=flight.Columns||image.GetHeight()!=flight.Rows*RawScalarsPerSample)
                    throw new InvalidOperationException("GPU heightmap readback returned an unexpected image layout.");
                var bytes=image.GetData();
                ReadbackMilliseconds+=(Time.GetTicksUsec()-start)/1000.0;
                Readbacks++;ReadbackBytes+=bytes.LongLength;GeneratedRawSamples+=flight.SampleCount;
                int count=flight.SampleCount,columns=flight.Columns,rows=flight.Rows;bool sampleMajor=flight.SampleMajor;
                var maps=flight.SampleIndices;
                foreach(var request in flight.Requests)Volatile.Write(ref request.Stage,"readback decoding");
                flight.DecodeTask=Task.Run(()=>DecodeFlight(bytes,count,columns,rows,sampleMajor,maps));
            }
            catch(Exception error)
            {
                if(flight.SampleMajor)PreferVertexBake=false;
                FailedRequests+=flight.Requests.Length;LastFailure=error.Message;
                foreach(var request in flight.Requests)request.Completion.TrySetResult(null);
            }
            finally{if(flight.DecodeTask is null)Retire(i);FrameGate?.Report((Time.GetTicksUsec()-operationStart)/1000.0);}
        }
        while(flights.Count<Math.Clamp(MaximumInFlight,1,4)&&!pending.IsEmpty)
        {
            if(FrameGate is not null&&!FrameGate.TryAcquire(frame))break;
            if(!pending.TryDequeue(out var request))break;
            ulong operationStart=Time.GetTicksUsec();
            Interlocked.Decrement(ref queued);
            if(request.Completion.Task.IsCompleted){request.Dispose();continue;}
            var batch=new List<Request>{request};int points=request.Positions.Length;
            while(batch.Count<8&&pending.TryPeek(out var next))
            {
                if(next.Completion.Task.IsCompleted){if(pending.TryDequeue(out next)){Interlocked.Decrement(ref queued);next.Dispose();}continue;}
                if(points+next.Positions.Length>(FrameGate is null?MaximumSamples:AutomaticRawBatch)||!request.Parameters.Equivalent(next.Parameters))break;
                if(!pending.TryDequeue(out next))continue;
                Interlocked.Decrement(ref queued);points+=next.Positions.Length;batch.Add(next);
            }
            try
            {
                foreach(var item in batch)Volatile.Write(ref item.Stage,"shader dispatch");
                Dispatch(batch.ToArray());
                foreach(var item in batch)Volatile.Write(ref item.Stage,"waiting for draw/readback");
            }
            catch(Exception error)
            {
                if(PreferVertexBake)PreferVertexBake=false;
                FailedRequests+=batch.Count;LastFailure=error.Message;
                foreach(var item in batch){item.Completion.TrySetResult(null);item.Dispose();}
            }
            finally{FrameGate?.Report((Time.GetTicksUsec()-operationStart)/1000.0);}
        }
    }

    private void Dispatch(Request[] requests)
    {
        // Neighboring chunks share coarse field corners. Share those texels across
        // submitted workers too, and retrieve the whole batch with one GPU readback.
        var points=new List<Vector4>();var lookup=new Dictionary<Vector2,int>();var maps=new int[requests.Length][];
        var pointSources=new List<(Request Request,int Index)>();
        var riverValues=new List<Vector4>{Vector4.Zero,Vector4.Zero,Vector4.Zero};
        var lakeValues=new List<Vector4>{Vector4.Zero};
        var riverIndices=new Dictionary<GrasslandGpuHydrology.RiverKey,int>();
        var lakeIndices=new Dictionary<Vector2I,int>();
        for(int requestIndex=0;requestIndex<requests.Length;requestIndex++)
        {
            var positions=requests[requestIndex].Positions;var map=new int[positions.Length];maps[requestIndex]=map;
            for(int i=0;i<positions.Length;i++)
            {
                if(!lookup.TryGetValue(positions[i],out int index))
                {
                    index=points.Count;lookup.Add(positions[i],index);int riverIndex=0,lakeIndex=0;
                    var river=requests[requestIndex].Hydrology.Rivers[i];
                    if(river is not null&&!riverIndices.TryGetValue(river.Key,out riverIndex))
                    {
                        riverIndex=riverValues.Count;riverIndices.Add(river.Key,riverIndex);
                        foreach(var column in river.Columns)riverValues.Add(new Vector4(column.X,column.Y,column.Z,river.Key.Lane));
                    }
                    var lake=requests[requestIndex].Hydrology.Lakes[i];
                    if(lake is not null&&!lakeIndices.TryGetValue(lake.Key,out lakeIndex))
                    {
                        lakeIndex=lakeValues.Count;lakeIndices.Add(lake.Key,lakeIndex);lakeValues.Add(new Vector4(lake.Sites.Length,0,0,0));
                        lakeValues.AddRange(lake.Sites);
                    }
                    points.Add(new Vector4(positions[i].X,positions[i].Y,riverIndex,lakeIndex));
                    pointSources.Add((requests[requestIndex],i));
                }
                map[i]=index;
            }
        }
        // Four shader invocations per sample replace nine expensive fragment
        // evaluations. Small jobs use the lower-overhead existing fragment path.
        bool vertexMode=PreferVertexBake&&vertexShader is not null&&points.Count>=1024;
        int columns=vertexMode?512:Math.Min(512,Math.Max(2,points.Count));
        int rows=Math.Max(1,(points.Count+columns-1)/columns);
        // A SubViewport must be at least 2 pixels in both dimensions. Output has nine bands.
        int positionRows=Math.Max(2,rows),plane=columns*positionRows;
        var bytes=new byte[checked(plane*(1+GrasslandGpuCoordinates.Bands)*16)];
        var coordinates=MemoryMarshal.Cast<byte,Vector4>(bytes);
        for(int i=0;i<points.Count;i++)
        {
            coordinates[i]=points[i];var source=pointSources[i];
            for(int band=0;band<GrasslandGpuCoordinates.Bands;band++)coordinates[(band+1)*plane+i]=source.Request.Coordinates[source.Index*GrasslandGpuCoordinates.Bands+band];
        }
        using var image=Image.CreateFromData(columns,positionRows*(1+GrasslandGpuCoordinates.Bands),false,Image.Format.Rgbaf,bytes);
        ImageTexture? input=null,rivers=null,lakes=null;
        RenderTarget? previous=idleTargets.Count>0?idleTargets.Pop():null;
        ShaderMaterial? material=previous?.Material;SubViewport? viewport=previous?.Viewport;
        try
        {
            // Avoid repeated GPU texture allocations when the next batch uses
            // the same data dimensions. A retired flight no longer draws, so its
            // input image can be updated in place on the main thread.
            if(previous is not null&&previous.Input.GetWidth()==columns&&
                previous.Input.GetHeight()==positionRows*(1+GrasslandGpuCoordinates.Bands))
            {
                input=previous.Input;
                input.Update(image);
            }
            else input=ImageTexture.CreateFromImage(image);
            if(material is null)material=new ShaderMaterial();
            material.Shader=vertexMode?vertexShader:shader;
            requests[0].Parameters.Apply(material);
            (rivers,int riverColumns)=DataTexture(riverValues,previous?.Rivers);
            (lakes,int lakeColumns)=DataTexture(lakeValues,previous?.Lakes);
            material.SetShaderParameter("planned_rivers",rivers);material.SetShaderParameter("planned_lakes",lakes);
            material.SetShaderParameter("river_columns",riverColumns);material.SetShaderParameter("lake_columns",lakeColumns);
            material.SetShaderParameter("sample_positions",input);material.SetShaderParameter("sample_count",points.Count);
            material.SetShaderParameter("sample_columns",columns);material.SetShaderParameter("sample_rows",rows);
            material.SetShaderParameter("position_rows",positionRows);
            if(viewport is null)
            {
                viewport=new SubViewport
                {
                    Name="GrasslandHeightBake",Size=new Vector2I(columns,rows*RawScalarsPerSample),
                    Disable3D=true,TransparentBg=true,UseHdr2D=false,UseDebanding=false,
                    Msaa2D=Viewport.Msaa.Disabled,GuiDisableInput=true,
                    RenderTargetClearMode=SubViewport.ClearMode.Always,
                    RenderTargetUpdateMode=SubViewport.UpdateMode.Disabled,
                    CanvasItemDefaultTextureFilter=Viewport.DefaultCanvasItemTextureFilter.Nearest
                };
                AddChild(viewport);CreatedRenderTargets++;
            }
            else
            {
                viewport.Size=new Vector2I(columns,rows*RawScalarsPerSample);
                ReusedRenderTargets++;
            }
            var previousChild=viewport.GetChildCount()>0?viewport.GetChild(0):null;
            if(vertexMode)
            {
                var instance=previousChild as MeshInstance2D;
                if(instance is null)
                {
                    previousChild?.Free();
                    instance=new MeshInstance2D{Name="TerrainNumericVertexQuads"};
                    viewport.AddChild(instance);
                }
                instance.Material=material;
                instance.Mesh=vertexQuads.Get(points.Count);
                VertexBakeFlights++;
            }
            else
            {
                var rectangle=previousChild as ColorRect;
                if(rectangle is null)
                {
                    previousChild?.Free();
                    rectangle=new ColorRect{Color=Colors.White,MouseFilter=Control.MouseFilterEnum.Ignore};
                    viewport.AddChild(rectangle);
                }
                rectangle.Material=material;
                rectangle.Size=new Vector2(columns,rows*RawScalarsPerSample);
            }
            viewport.RenderTargetUpdateMode=SubViewport.UpdateMode.Once;
            flights.Add(new Flight{Requests=requests,SampleIndices=maps,SampleCount=points.Count,Viewport=viewport,Material=material,Input=input,Rivers=rivers,Lakes=lakes,Columns=columns,Rows=rows,DrawVersion=Interlocked.Read(ref drawVersion),SampleMajor=vertexMode});
            // The material now owns the new textures; the previous flight is no
            // longer rendering, so its numerical inputs can be released.
            if(previous is not null&&!ReferenceEquals(previous.Input,input))previous.Input.Dispose();
            if(previous is not null&&!ReferenceEquals(previous.Rivers,rivers))previous.Rivers.Dispose();
            if(previous is not null&&!ReferenceEquals(previous.Lakes,lakes))previous.Lakes.Dispose();
        }
        catch
        {
            if(viewport is not null)viewport.Free();
            material?.Dispose();input?.Dispose();rivers?.Dispose();lakes?.Dispose();
            if(previous is not null&&!ReferenceEquals(previous.Input,input))previous.Input.Dispose();
            if(previous is not null&&!ReferenceEquals(previous.Rivers,rivers))previous.Rivers.Dispose();
            if(previous is not null&&!ReferenceEquals(previous.Lakes,lakes))previous.Lakes.Dispose();
            throw;
        }
    }

    private (ImageTexture Texture,int Columns) DataTexture(List<Vector4> values,ImageTexture? previous=null)
    {
        int columns=Math.Min(512,Math.Max(2,values.Count));int rows=Math.Max(2,(values.Count+columns-1)/columns);
        var bytes=new byte[checked(columns*rows*16)];CollectionsMarshal.AsSpan(values).CopyTo(MemoryMarshal.Cast<byte,Vector4>(bytes));
        using var image=Image.CreateFromData(columns,rows,false,Image.Format.Rgbaf,bytes);
        if(previous is not null&&previous.GetWidth()==columns&&previous.GetHeight()==rows)
        {
            previous.Update(image);
            ReusedPlanTextures++;
            return (previous,columns);
        }
        return (ImageTexture.CreateFromImage(image),columns);
    }

    internal static float[] Decode(byte[] bytes,int count,int columns,int rows,bool sampleMajor=false)
    {
        if(bytes.Length!=checked(columns*rows*RawScalarsPerSample*4))throw new ArgumentException("Invalid numerical texture byte count.",nameof(bytes));
        var result=new float[checked(count*RawScalarsPerSample)];
        for(int band=0;band<RawScalarsPerSample;band++)for(int sample=0;sample<count;sample++)
        {
            // Fragment baking uses scalar-major horizontal strips. Vertex
            // baking writes nine vertical texels per sample, row by row.
            int pixel=sampleMajor?((sample/columns*RawScalarsPerSample+band)*columns+sample%columns):band*rows*columns+sample;
            float value=BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(pixel*4,4)));
            if(!float.IsFinite(value))throw new InvalidOperationException("GPU heightmap contained a non-finite sample.");
            result[sample*RawScalarsPerSample+band]=value;
        }
        return result;
    }
    private void Retire(int index)
    {
        var flight=flights[index];flights.RemoveAt(index);foreach(var request in flight.Requests)request.Dispose();
        flight.Viewport.RenderTargetUpdateMode=SubViewport.UpdateMode.Disabled;
        if(Available&&idleTargets.Count<Math.Clamp(MaximumInFlight,1,4))
            idleTargets.Push(new RenderTarget(flight.Viewport,flight.Material,flight.Input,flight.Rivers,flight.Lakes));
        else ReleaseTarget(new RenderTarget(flight.Viewport,flight.Material,flight.Input,flight.Rivers,flight.Lakes));
    }
    private static void ReleaseTarget(RenderTarget target)
    {
        target.Viewport.Free();target.Material.Dispose();
        target.Input.Dispose();target.Rivers.Dispose();target.Lakes.Dispose();
    }
    /// <summary>Main-thread shutdown; call before waiting for terrain worker disposal.</summary>
    public void Shutdown()
    {
        if(BiomeShape is not null&&GodotObject.IsInstanceValid(BiomeShape))BiomeShape.Shutdown();
        if(BiomeNoise is not null&&GodotObject.IsInstanceValid(BiomeNoise))BiomeNoise.Shutdown();
        lock(lifecycle)
        {
            Volatile.Write(ref available,0);
            while(pending.TryDequeue(out var request)){Interlocked.Decrement(ref queued);request.Completion.TrySetResult(null);request.Dispose();}
        }
        for(int i=flights.Count-1;i>=0;i--){foreach(var request in flights[i].Requests)request.Completion.TrySetResult(null);Retire(i);}
        while(idleTargets.Count>0)ReleaseTarget(idleTargets.Pop());
        lock(rawCacheLock){rawCache.Clear();rawCacheOrder.Clear();rawCacheParameters=null;}
        vertexQuads.Dispose();
    }
    public override void _ExitTree(){Shutdown();if(subscribed){RenderingServer.FramePostDraw-=OnPostDraw;subscribed=false;}}
}
