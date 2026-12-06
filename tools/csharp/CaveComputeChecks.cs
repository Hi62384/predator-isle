using Godot;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using PredatorIsle.Caves;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

/// <summary>Executes the production compute shader and final mesh path. The
/// oracle is independent CPU extraction plus oriented manifold and canonical
/// shared-face checks, not a shader/source-text or graph-only assertion.</summary>
internal static class CaveComputeChecks
{
    internal static async Task<D> Run(Node host,Action<bool,string> require)
    {
        var gpu=new CaveComputePipeline{Mode=CaveGenerationMode.Gpu,CaptureGpuTimings=true,RequestTimeoutSeconds=120,MaximumInFlight=2};
        host.AddChild(gpu);var cases=new A();A? renderArrays=null;
        bool focused=OS.GetCmdlineUserArgs().Contains("gpu-focused");
        var failures=new List<string>();
        void Verify(bool condition,string message){if(!condition&&failures.Count<64)failures.Add(message);}
        try
        {
            for(int frame=0;frame<600&&!gpu.IsAvailable;frame++)
            {
                if(gpu.FallbackReason.Contains("failed",StringComparison.OrdinalIgnoreCase))break;
                await host.ToSignal(host.GetTree(),SceneTree.SignalName.ProcessFrame);
            }
            require(gpu.IsAvailable,"Cave compute device failed to initialize: "+gpu.FallbackReason);
            // Grow a real slot from the 4m lattice to 2m. This checks dependent
            // uniform lifetime and replacement buffers, not only nonzero RIDs.
            var coarseKey=new Vector3I(-2,-8,1);
            using(var coarseField=Fixture((Vector3)coarseKey*64,0,require))
            using(var coarse=new CaveMesher{SmoothSurface=true,ComputePipeline=gpu})
            {
                var arrays=await coarse.BuildAsync(coarseField,coarseKey,4,CancellationToken.None);
                require(arrays.Count>0&&coarse.GpuComputeVertices>0,"Coarse GPU warmup failed: "+coarse.GpuFallbackReason);
            }
            for(int style=0;style<(focused?1:8);style++)
            {
                var key=new Vector3I(-2,-8,1);var origin=(Vector3)key*64;
                using var field=Fixture(origin,style,require);
                using var cpu=new CaveMesher{SmoothSurface=true,capture_boundary_values=true};
                using var candidate=new CaveMesher{SmoothSurface=true,capture_boundary_values=true,ComputePipeline=gpu,CaptureComputeDiagnostics=true};
                long before=Stopwatch.GetTimestamp();
                var original=await Task.Run(()=>cpu.build(field,key,2));
                double cpuMs=Stopwatch.GetElapsedTime(before).TotalMilliseconds;
                var actual=await candidate.BuildAsync(field,key,2,CancellationToken.None);
                require(candidate.GpuComputeVertices>0,"Real cave GPU extraction was not consumed for style "+style+": "+candidate.GpuFallbackReason);
                require(original.Count>0&&actual.Count>0,"CPU/GPU cave fixture unexpectedly empty");
                var expected=original[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                var produced=actual[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                require(GD.VarToBytes(cpu.boundary_values).AsSpan().SequenceEqual(GD.VarToBytes(candidate.boundary_values)),"GPU changed exact cave frontier scalars");
                var integrity=CaveComputeGeometryChecks.Compare(field,original,actual,origin,Verify,true);
                float difference=integrity["maximum_surface_difference_m"].AsSingle();
                var record=candidate.ComputeReport.Duplicate();record["style"]=style;record["cpu_reference_ms"]=cpuMs;
                record["maximum_vertex_difference_m"]=difference;record["integrity"]=integrity;record["origin"]=origin;
                cases.Add(record);GD.Print("CAVE_COMPUTE_TIMING "+Json.Stringify(record));GD.Print($"CAVE_COMPUTE_CASE style={style} vertices={produced.Length} max_error={difference} CPU_ms={cpuMs:F2} GPU_total_ms={record["total_ms"].AsDouble():F2}");
                if(style==0)renderArrays=actual;
                // The next cell may be CPU or GPU: exact boundary sets must
                // agree across the world-coordinate/chunk-origin change.
                if(style==0)
                {
                    using var next=new CaveMesher{SmoothSurface=true,capture_boundary_values=true,ComputePipeline=gpu,CaptureComputeDiagnostics=true};
                    var adjacent=await next.BuildAsync(field,key+Vector3I.Right,2,CancellationToken.None);
                    require(next.GpuComputeVertices>0&&adjacent.Count>0,"Neighbor compute fixture did not cross its shared face");
                    var near=produced.Where(p=>p.X==64).Select(p=>p+origin).ToHashSet();
                    var far=adjacent[(int)Mesh.ArrayType.Vertex].AsVector3Array().Where(p=>p.X==0).Select(p=>p+origin+Vector3.Right*64).ToHashSet();
                    require(near.Count>0&&near.SetEquals(far),"Adjacent compute cave chunks disagree at their canonical seam");
                    var plan=await Task.Run(()=>CaveComputePlan.Create(field,origin,33,2,out _));
                    require(plan is not null,"Compute cancellation input packing failed");
                    using var cancellation=new CancellationTokenSource();
                    int queueLimit=gpu.MaximumQueued;gpu.MaximumQueued=1;
                    try
                    {
                        var cancelled=gpu.GenerateAsync(plan!,cancellation.Token);cancellation.Cancel();
                        // There has been no frame/pump between cancellation
                        // and this admission. Queue pressure must prune it.
                        var replacement=gpu.GenerateAsync(plan!,CancellationToken.None);
                        try{await cancelled;require(false,"Cancelled compute request returned usable geometry");}catch(OperationCanceledException){}
                        var accepted=await replacement;
                        require(accepted.Product is {VertexCount:>0},"A cancelled pending request kept the bounded compute queue full");
                    }
                    finally{gpu.MaximumQueued=queueLimit;}
                    var reused=await candidate.BuildAsync(field,key,2,CancellationToken.None);
                    require(GD.VarToBytes(actual).AsSpan().SequenceEqual(GD.VarToBytes(reused)),"Cancelled work or buffer reuse changed deterministic GPU geometry");
                }
            }
            var production=await CaveComputeProductionChecks.Run(host,gpu,Verify);
            // Large coordinates retain independent topology, canonical seams,
            // final surface and native physics checks. Pointwise order is not
            // assumed after representable endpoint collapse.
            var farKey=new Vector3I(4096,-8,-4096);var farOrigin=(Vector3)farKey*64;
            using(var farField=Fixture(farOrigin,7,require))
            using(var reference=new CaveMesher{SmoothSurface=true,capture_boundary_values=true})
            using(var candidate=new CaveMesher{SmoothSurface=true,capture_boundary_values=true,ComputePipeline=gpu,CaptureComputeDiagnostics=true})
            {
                var expected=await Task.Run(()=>reference.build(farField,farKey,2));
                var actual=await candidate.BuildAsync(farField,farKey,2,CancellationToken.None);
                require(actual.Count>0&&candidate.GpuComputeVertices>0,"Distant cell did not use GPU extraction");
                var geometry=CaveComputeGeometryChecks.Compare(farField,expected,actual,farOrigin,(ok,message)=>Verify(ok,"distant: "+message));
                geometry["physics"]=await CaveComputeGeometryChecks.PhysicsParity(host,expected,actual,farOrigin,(ok,message)=>Verify(ok,"distant: "+message));
                geometry["origin"]=farOrigin;geometry["generation"]=candidate.ComputeReport;cases.Add(geometry);
                GD.Print("CAVE_COMPUTE_FAR "+Json.Stringify(geometry));
            }
            using(var geological=CaveMeshIntegrityChecks.Fixture())
            using(var reference=new CaveMesher{SmoothSurface=true,capture_boundary_values=true})
            using(var candidate=new CaveMesher{SmoothSurface=true,capture_boundary_values=true,ComputePipeline=gpu,CaptureComputeDiagnostics=true})
            {
                var key=new Vector3I(-167,-9,140);var origin=(Vector3)key*64;
                var expected=await Task.Run(()=>reference.build(geological,key,2));
                var actual=await candidate.BuildAsync(geological,key,2,CancellationToken.None);
                require(actual.Count>0&&candidate.GpuComputeVertices>0,"Natural CSG cell did not use GPU extraction");
                var geometry=CaveComputeGeometryChecks.Compare(geological,expected,actual,origin,(ok,message)=>Verify(ok,"natural CSG: "+message));
                geometry["physics"]=await CaveComputeGeometryChecks.PhysicsParity(host,expected,actual,origin,(ok,message)=>Verify(ok,"natural CSG: "+message));
                geometry["kind"]="17-volume natural CSG regression";geometry["generation"]=candidate.ComputeReport;cases.Add(geometry);
                GD.Print("CAVE_COMPUTE_GEOLOGICAL "+Json.Stringify(geometry));
            }
            // A former >64-features-per-bin limit silently forced crowded
            // cells to CPU. Deduplicated spatial lists must exercise GPU here.
            var denseKey=new Vector3I(2,-8,-2);var denseOrigin=(Vector3)denseKey*64;
            using(var dense=Fixture(denseOrigin,2,require))
            using(var mesher=new CaveMesher{ComputePipeline=gpu,CaptureComputeDiagnostics=true})
            {
                for(int i=0;i<70;i++)require(dense.append_feature(denseOrigin+new Vector3(18,18,32),denseOrigin+new Vector3(45,20,32),new Vector2(3+i*.001f,8),0,2),"Dense feature fixture rejected valid input");
                var result=await mesher.BuildAsync(dense,denseKey,2,CancellationToken.None);
                require(result.Count>0&&mesher.GpuComputeVertices>0,"Crowded cave bin silently fell back to CPU: "+mesher.GpuFallbackReason);
            }
            // Surface-owned roofs are intentionally canonical; fallback keeps
            // both geometry and a specific diagnostic reason.
            using(var near=new CaveField{maximum_depth=-1000,height=Callable.From<double,double,double>((x,z)=>70)})
            using(var mesher=new CaveMesher{ComputePipeline=gpu,CaptureComputeDiagnostics=true})
            {
                require(near.append_feature(new Vector3(-5,30,32),new Vector3(70,30,32),new Vector2(7,12),0,0),"Roof fallback fixture invalid");
                var result=await mesher.BuildAsync(near,Vector3I.Zero,2,CancellationToken.None);
                require(result.Count>0&&mesher.GpuComputeVertices==0&&mesher.GpuFallbackReason.Contains("roof",StringComparison.OrdinalIgnoreCase),"Near-surface exact callback fallback was not explicit");
            }
            var scheduling=await CaveComputeSchedulingChecks.Run(host,gpu,require);
            string screenshot=renderArrays is null?"":await Render(host,renderArrays);
            var diagnostics=gpu.GetDiagnostics();
            require(diagnostics["completed"].AsInt64()>=(focused?9:12),"Compute queue did not complete the requested real jobs");
            require(diagnostics["device_buffer_bytes"].AsInt64()<96L*1024*1024,"Compute buffer memory exceeded its bounded budget");
            var report=new D{["cases"]=cases,["production"]=production,["scheduling"]=scheduling,["pipeline"]=diagnostics,["focused"]=focused,["failures"]=new A(failures.Select(message=>(Variant)message)),["rendered_interior"]=screenshot,
                ["hardware"]=RenderingServer.GetVideoAdapterName(),["scope"]="Actual compute mesh, canonical CPU comparison, final oriented geometry, seam/frontier parity, cancellation, buffer reuse, dense bins and explicit roof fallback. Software GPU timings are not hardware performance claims."};
            GD.Print("CAVE_COMPUTE_REPORT "+Json.Stringify(report));
            require(failures.Count==0,"GPU cave geometry/physics regressions: "+string.Join("; ",failures));return report;
        }
        finally
        {
            gpu.Shutdown();await host.ToSignal(host.GetTree(),SceneTree.SignalName.ProcessFrame);gpu.Free();
        }
    }

    private static CaveField Fixture(Vector3 origin,int style,Action<bool,string> require)
    {
        var field=new CaveField{maximum_depth=-1000,minimum_roof=10,height=Callable.From<double,double,double>((x,z)=>1000)};
        require(field.append_feature(origin+new Vector3(-14,18,32),origin+new Vector3(90,24,32),new Vector2(7,14),0,style+8),"Compute fixture route rejected");
        require(field.append_feature(origin+new Vector3(-14,18,32),origin+new Vector3(90,24,32),new Vector2(3.5f,8),6,0),"Compute fixture walking support rejected");
        require(field.append_feature(origin+new Vector3(32,20,32),origin+new Vector3(32,20,32),new Vector2(16,22),2,style+8),"Compute fixture chamber rejected");
        return field;
    }
    private static async Task<string> Render(Node host,A arrays)
    {
        var view=new SubViewport{Size=new Vector2I(640,360),OwnWorld3D=true,RenderTargetUpdateMode=SubViewport.UpdateMode.Always};
        host.AddChild(view);
        var root=new Node3D();view.AddChild(root);
        using var mesh=new ArrayMesh();mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,arrays);
        using var material=new StandardMaterial3D{AlbedoColor=new Color(.43f,.4f,.35f),Roughness=1,CullMode=BaseMaterial3D.CullModeEnum.Back};
        root.AddChild(new MeshInstance3D{Mesh=mesh,MaterialOverride=material});
        var camera=new Camera3D{Position=new Vector3(20,24,32),Current=true,Near=.05f,Far=180,Fov=80};root.AddChild(camera);camera.LookAt(new Vector3(60,25,32));
        var light=new OmniLight3D{Position=camera.Position,OmniRange=90,LightEnergy=2.5f};root.AddChild(light);
        for(int i=0;i<6;i++)await host.ToSignal(host.GetTree(),SceneTree.SignalName.ProcessFrame);
        await host.ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
        string path="res://data/cave_compute_interior.png";
        using(var image=view.GetTexture().GetImage())if(image.SavePng(path)!=Error.Ok)throw new InvalidOperationException("Could not save compute cave rendered evidence");
        view.Free();return path;
    }
}
