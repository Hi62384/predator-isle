using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using PredatorIsle.Caves;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

internal static class CaveComputeSchedulingChecks
{
    internal static async Task<D> Run(Node host,CaveComputePipeline gpu,Action<bool,string> require)
    {
        var key=new Vector3I(-2,-8,1);var origin=(Vector3)key*64;
        using var field=new CaveField{maximum_depth=-1000,height=Callable.From<double,double,double>((x,z)=>1000)};
        require(field.append_feature(origin+new Vector3(-12,18,32),origin+new Vector3(90,18,32),new Vector2(7,14),0,0),"Scheduling fixture rejected a valid route");
        var plan=await Task.Run(()=>CaveComputePlan.Create(field,origin,33,2,out _,false));
        require(plan is not null,"Scheduling fixture is not GPU eligible");
        CaveComputePlan Priority(int priority)=>new()
        {
            Origin=plan!.Origin,Row=plan.Row,Step=plan.Step,Inputs=plan.Inputs,BoundaryLattice=plan.BoundaryLattice,
            FeatureCount=plan.FeatureCount,ReferenceCount=plan.ReferenceCount,CanonicalSamples=plan.CanonicalSamples,
            PreparationMilliseconds=plan.PreparationMilliseconds,ComputeNormals=plan.ComputeNormals,Priority=priority
        };
        int oldSlots=gpu.MaximumInFlight,oldQueue=gpu.MaximumQueued;var oldMode=gpu.Mode;
        var scheduling=new D();
        try
        {
            gpu.MaximumInFlight=2;
            var firstBatch=gpu.GenerateAsync(Priority(0),CancellationToken.None);
            var secondBatch=gpu.GenerateAsync(Priority(1),CancellationToken.None);
            var batch=await Task.WhenAll(firstBatch,secondBatch);
            require(batch.All(response=>response.Product is {VertexCount:>0}),"Concurrent GPU batches did not both complete real meshes");
            require(batch[0].Product!.Vertices.AsSpan().SequenceEqual(batch[1].Product!.Vertices),"Concurrent device slots corrupted deterministic readback");
            scheduling["concurrent_batches"]=2;
            gpu.MaximumInFlight=1;gpu.MaximumQueued=2;
            using var cancelUrgent=new CancellationTokenSource();
            var low=gpu.GenerateAsync(Priority(900),CancellationToken.None);
            var urgent=gpu.GenerateAsync(Priority(-10),cancelUrgent.Token);
            var overflow=await gpu.GenerateAsync(Priority(1000),CancellationToken.None);
            require(overflow.Product is null&&overflow.FallbackReason.Contains("queue is full",StringComparison.Ordinal),"Compute queue admitted work beyond its configured bound");
            bool observed=false;
            for(int frame=0;frame<120&&!observed;frame++)
            {
                await host.ToSignal(host.GetTree(),SceneTree.SignalName.ProcessFrame);
                var diagnostics=gpu.GetDiagnostics();
                var active=diagnostics["requests"].AsGodotArray().Select(raw=>raw.AsGodotDictionary())
                    .Where(request=>request["stage"].AsString()=="compute/readback").ToArray();
                if(active.Length==0)continue;
                require(active.Length==1&&active[0]["priority"].AsInt32()==-10,"Compute queue ignored priority or the reduced in-flight bound");
                observed=true;cancelUrgent.Cancel();
            }
            require(observed,"Compute queue did not expose an actual in-flight request");
            try{await urgent;require(false,"In-flight cancelled compute work returned usable geometry");}catch(OperationCanceledException){}
            var completed=await low;require(completed.Product is {VertexCount:>0},"Queued compute work did not recover after in-flight cancellation");
            scheduling["in_flight_cancellation"]=true;scheduling["priority_order"]=new[]{-10,900};scheduling["queue_limit_rejection"]=overflow.FallbackReason;
            var changed=gpu.GenerateAsync(Priority(0),CancellationToken.None);gpu.Mode=CaveGenerationMode.Cpu;
            var drained=await changed;
            require(drained.Product is null&&drained.FallbackReason.Contains("changed to CPU",StringComparison.Ordinal),"Changing to CPU left queued GPU work stuck or usable");
            scheduling["mode_change_reason"]=drained.FallbackReason;
        }
        finally{gpu.Mode=oldMode;gpu.MaximumInFlight=oldSlots;gpu.MaximumQueued=oldQueue;}

        using(var reference=new CaveMesher{SmoothSurface=true})
        using(var candidate=new CaveMesher{SmoothSurface=true,ComputePipeline=gpu,CaptureComputeDiagnostics=true})
        {
            var expected=await Task.Run(()=>reference.build(field,key,4));
            var actual=await candidate.BuildAsync(field,key,4,CancellationToken.None);
            require(actual.Count>0&&candidate.GpuComputeVertices>0,"Supported 4m interior extraction did not execute actual GPU work");
            scheduling["four_metre_geometry"]=CaveComputeGeometryChecks.Compare(field,expected,actual,origin,require,true);
        }

        var auto=new CaveComputePipeline{Mode=CaveGenerationMode.Auto,RequestTimeoutSeconds=120,MaximumInFlight=1};host.AddChild(auto);
        var automatic=new A();
        try
        {
            bool software=RenderingServer.GetVideoAdapterType()==RenderingDevice.DeviceType.Cpu;
            if(!software)
                for(int frame=0;frame<600&&!auto.IsAvailable;frame++)await host.ToSignal(host.GetTree(),SceneTree.SignalName.ProcessFrame);
            using var mesher=new CaveMesher{SmoothSurface=true,ComputePipeline=auto,CaptureComputeDiagnostics=true};
            for(int iteration=0;iteration<(software?2:6);iteration++)
            {
                var result=await mesher.BuildAsync(field,key,2,CancellationToken.None);
                require(result.Count>0,"Auto failed to produce a complete cave mesh");
                var report=mesher.ComputeReport.Duplicate();report["service_run"]=iteration;
                if(software)require(report["backend"].AsString()=="CPU"&&report["selection_reason"].AsString().Contains("software emulation",StringComparison.Ordinal),"Auto attempted software GPU compute or omitted its actual decision");
                automatic.Add(report);
            }
            var diagnostics=auto.GetDiagnostics();
            if(software)require(diagnostics["device_buffer_bytes"].AsInt64()==0&&diagnostics["initialization_ms"].AsDouble()==0,"Software Auto incurred a compute initialization or allocation probe");
            scheduling["auto_pipeline"]=diagnostics;scheduling["auto_service_runs"]=automatic;
            scheduling["auto_timing_scope"]="New Auto service, first and repeated selections; this process already ran the forced-GPU suite, so these are not process-cold shader-cache timings";
        }
        finally{auto.Shutdown();await host.ToSignal(host.GetTree(),SceneTree.SignalName.ProcessFrame);auto.Free();}
        scheduling["fallback_contracts"]=await Fallbacks(gpu,key,require);
        return scheduling;
    }

    private static async Task<D> Fallbacks(CaveComputePipeline gpu,Vector3I key,Action<bool,string> require)
    {
        var origin=(Vector3)key*64;
        using var field=new CaveField{maximum_depth=-1000,height=Callable.From<double,double,double>((x,z)=>1000)};
        require(field.append_feature(origin+new Vector3(32,20,32),origin+new Vector3(32,20,32),new Vector2(16,22),2,0),"Relief fallback fixture rejected a valid chamber");
        field.RegionalFloorRelief[0]=new[]{new KeyValuePair<string,double>("crystal",.75)};
        var regional=CaveComputePlan.Create(field,origin,33,2,out string regionalReason,false);
        require(regional is null&&regionalReason.Contains("floor relief",StringComparison.Ordinal),"Source-scoped chamber relief escaped the canonical CPU fallback when global relief was empty");
        field.floor_relief["magma"]=.6;field.RegionalFloorRelief[0]=Array.Empty<KeyValuePair<string,double>>();
        require(CaveComputePlan.Create(field,origin,33,2,out _,false) is not null,"Explicit empty regional relief inherited a distant global fallback");
        using(var mesher=new CaveMesher{SmoothSurface=true,ComputePipeline=gpu})
        {
            var result=await mesher.BuildAsync(field,key,2,CancellationToken.None);
            require(result.Count>0&&mesher.GpuComputeVertices>0,"Explicit empty regional relief did not execute actual GPU extraction");
        }
        field.RegionalFloorRelief.Clear();
        var legacy=CaveComputePlan.Create(field,origin,33,2,out string legacyReason,false);
        require(legacy is null&&legacyReason.Contains("floor relief",StringComparison.Ordinal),"Legacy global chamber relief escaped the canonical CPU fallback");
        field.floor_relief.Clear();
        field.precise_shores.Add(new D{["center"]=origin+new Vector3(32,20,32),["radius"]=8});
        require(CaveComputePlan.Create(field,origin,33,2,out string shoreReason,false) is null&&shoreReason.Contains("shore",StringComparison.Ordinal),"Precise shore did not retain canonical CPU extraction");
        return new D{["source_scoped_relief"]=regionalReason,["explicit_empty_override_gpu"]=true,["legacy_relief"]=legacyReason,["shore"]=shoreReason};
    }
}
