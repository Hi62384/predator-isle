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
        var gpu=new CaveComputePipeline{Mode=CaveGenerationMode.Gpu,RequestTimeoutSeconds=120,MaximumInFlight=2};
        host.AddChild(gpu);var cases=new A();A? renderArrays=null;
        try
        {
            for(int frame=0;frame<600&&!gpu.IsAvailable;frame++)
            {
                if(gpu.FallbackReason.Contains("failed",StringComparison.OrdinalIgnoreCase))break;
                await host.ToSignal(host.GetTree(),SceneTree.SignalName.ProcessFrame);
            }
            require(gpu.IsAvailable,"Cave compute device failed to initialize: "+gpu.FallbackReason);
            // Start with the small lattice, then force the same slot to grow
            // on the first 2 m job. This exercises real uniform/buffer lifetime
            // rather than merely checking the nonzero RID value.
            var coarseKey=new Vector3I(-2,-8,1);
            using(var coarseField=Fixture((Vector3)coarseKey*64,0,require))
            using(var coarse=new CaveMesher{SmoothSurface=true,ComputePipeline=gpu})
            {
                var coarseArrays=await coarse.BuildAsync(coarseField,coarseKey,4,CancellationToken.None);
                require(coarseArrays.Count>0&&coarse.GpuComputeVertices>0,"Coarse GPU warmup failed: "+coarse.GpuFallbackReason);
            }
            for(int style=0;style<8;style++)
            {
                var key=new Vector3I(style==7?4096:-2,-8,style==7?-4096:1);var origin=(Vector3)key*64;
                using var field=Fixture(origin,style,require);
                if(style==0)
                {
                    // A remote biome's legacy aggregate is present even when
                    // this chamber has no relief in its owning region.
                    int chamber=field.Begins.Count-1;
                    field.floor_relief["magma"]=.5;
                    field.RegionalFloorRelief[chamber]=new[]{new KeyValuePair<string,double>("magma",.5)};
                    require(CaveComputePlan.Create(field,origin,33,2,out string reason) is null&&
                        reason.Contains("floor relief",StringComparison.OrdinalIgnoreCase),"Local chamber relief was not kept on canonical CPU");
                    field.RegionalFloorRelief[chamber]=Array.Empty<KeyValuePair<string,double>>();
                }
                using var cpu=new CaveMesher{SmoothSurface=true,capture_boundary_values=true};
                using var candidate=new CaveMesher{SmoothSurface=true,capture_boundary_values=true,ComputePipeline=gpu};
                long before=Stopwatch.GetTimestamp();
                var original=await Task.Run(()=>cpu.build(field,key,2));
                double cpuMs=Stopwatch.GetElapsedTime(before).TotalMilliseconds;
                var actual=await candidate.BuildAsync(field,key,2,CancellationToken.None);
                require(candidate.GpuComputeVertices>0,"Real cave GPU extraction was not consumed for style "+style+": "+candidate.GpuFallbackReason);
                require(original.Count>0&&actual.Count>0,"CPU/GPU cave fixture unexpectedly empty");
                var expected=original[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                var produced=actual[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                require(expected.Length==produced.Length,"GPU changed cave triangle count for style "+style+": "+expected.Length+" / "+produced.Length);
                float difference=0;
                for(int i=0;i<Math.Min(expected.Length,produced.Length);i++)difference=Math.Max(difference,expected[i].DistanceTo(produced[i]));
                require(difference<.04f,"GPU cave geometry deviates from canonical CPU extraction by "+difference+"m for style "+style);
                require(GD.VarToBytes(cpu.boundary_values).AsSpan().SequenceEqual(GD.VarToBytes(candidate.boundary_values)),"GPU changed exact cave frontier scalars");
                for(int axis=0;axis<3;axis++)foreach(float coordinate in new[]{0f,64f})
                    require(expected.Where(p=>p[axis]==coordinate).ToHashSet().SetEquals(produced.Where(p=>p[axis]==coordinate)),"GPU changed a canonical chunk-face crossing");
                var integrity=CaveMeshIntegrityChecks.Inspect(field,actual,origin,require);
                var record=candidate.ComputeReport.Duplicate();record["style"]=style;record["cpu_reference_ms"]=cpuMs;
                record["maximum_vertex_difference_m"]=difference;record["integrity"]=integrity;record["origin"]=origin;
                cases.Add(record);GD.Print($"CAVE_COMPUTE_CASE style={style} vertices={produced.Length} max_error={difference} CPU_ms={cpuMs:F2} GPU_total_ms={record["total_ms"].AsDouble():F2}");
                if(style==0)renderArrays=actual;
                // The next cell may be CPU or GPU: exact boundary sets must
                // agree across the world-coordinate/chunk-origin change.
                if(style==0)
                {
                    using var next=new CaveMesher{SmoothSurface=true,capture_boundary_values=true,ComputePipeline=gpu};
                    var adjacent=await next.BuildAsync(field,key+Vector3I.Right,2,CancellationToken.None);
                    require(next.GpuComputeVertices>0&&adjacent.Count>0,"Neighbor compute fixture did not cross its shared face");
                    var near=produced.Where(p=>p.X==64).Select(p=>p+origin).ToHashSet();
                    var far=adjacent[(int)Mesh.ArrayType.Vertex].AsVector3Array().Where(p=>p.X==0).Select(p=>p+origin+Vector3.Right*64).ToHashSet();
                    require(near.Count>0&&near.SetEquals(far),"Adjacent compute cave chunks disagree at their canonical seam");
                    var plan=await Task.Run(()=>CaveComputePlan.Create(field,origin,33,2,out _));
                    require(plan is not null,"Compute cancellation input packing failed");
                    using var cancellation=new CancellationTokenSource();
                    var cancelled=gpu.GenerateAsync(plan!,cancellation.Token);cancellation.Cancel();
                    try{await cancelled;require(false,"Cancelled compute request returned usable geometry");}catch(OperationCanceledException){}
                    var reused=await candidate.BuildAsync(field,key,2,CancellationToken.None);
                    require(GD.VarToBytes(actual).AsSpan().SequenceEqual(GD.VarToBytes(reused)),"Cancelled work or buffer reuse changed deterministic GPU geometry");
                }
            }
            // A former >64-features-per-bin limit silently forced crowded
            // cells to CPU. Deduplicated spatial lists must exercise GPU here.
            var denseKey=new Vector3I(2,-8,-2);var denseOrigin=(Vector3)denseKey*64;
            using(var dense=Fixture(denseOrigin,2,require))
            using(var mesher=new CaveMesher{ComputePipeline=gpu})
            {
                for(int i=0;i<70;i++)require(dense.append_feature(denseOrigin+new Vector3(18,18,32),denseOrigin+new Vector3(45,20,32),new Vector2(3+i*.001f,8),0,2),"Dense feature fixture rejected valid input");
                var result=await mesher.BuildAsync(dense,denseKey,2,CancellationToken.None);
                require(result.Count>0&&mesher.GpuComputeVertices>0,"Crowded cave bin silently fell back to CPU: "+mesher.GpuFallbackReason);
            }
            // Surface-owned roofs are intentionally canonical; fallback keeps
            // both geometry and a specific diagnostic reason.
            using(var near=new CaveField{maximum_depth=-1000,height=Callable.From<double,double,double>((x,z)=>70)})
            using(var mesher=new CaveMesher{ComputePipeline=gpu})
            {
                require(near.append_feature(new Vector3(-5,30,32),new Vector3(70,30,32),new Vector2(7,12),0,0),"Roof fallback fixture invalid");
                var result=await mesher.BuildAsync(near,Vector3I.Zero,2,CancellationToken.None);
                require(result.Count>0&&mesher.GpuComputeVertices==0&&mesher.GpuFallbackReason.Contains("roof",StringComparison.OrdinalIgnoreCase),"Near-surface exact callback fallback was not explicit");
            }
            string screenshot=renderArrays is null?"":await Render(host,renderArrays);
            var diagnostics=gpu.GetDiagnostics();
            require(diagnostics["completed"].AsInt64()>=12,"Compute queue did not complete the requested real jobs");
            require(diagnostics["device_buffer_bytes"].AsInt64()<96L*1024*1024,"Compute buffer memory exceeded its bounded budget");
            return new D{["cases"]=cases,["pipeline"]=diagnostics,["rendered_interior"]=screenshot,
                ["hardware"]=RenderingServer.GetVideoAdapterName(),["scope"]="Actual compute mesh, canonical CPU comparison, final oriented geometry, seam/frontier parity, cancellation, buffer reuse, dense bins and explicit roof fallback. Software GPU timings are not hardware performance claims."};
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
