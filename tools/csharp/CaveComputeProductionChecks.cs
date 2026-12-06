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

internal static class CaveComputeProductionChecks
{
    internal static async Task<D> Run(Node host,CaveComputePipeline pipeline,Action<bool,string> require)
    {
        using var work=new CaveWorkload{ComputePipeline=pipeline,CaptureGenerationDiagnostics=true,IndexLiveMeshes=true};
        require(work.configure(GD.Load<Resource>("res://config/world/terrain_settings.tres"),
            GD.Load<Resource>("res://config/caves/cave_settings.tres"),73921,0),"Production compute fixture configuration failed");
        long started=Stopwatch.GetTimestamp();
        var bundle=await Task.Run(()=>work.BuildAuthoritativeLocalMap(new Vector3I(16,-1,9)));
        require(!bundle.ContainsKey("error"),"Production compute local map failed: "+(bundle.TryGetValue("error",out var error)?error.AsString():""));
        var field=(PortalCaveField)work.field;field.include_surface_air=false;field.opening_rock_cover=6;
        var keys=field.chunks.Keys.Select(key=>key.AsVector3I()).OrderBy(key=>key.Y).ThenBy(key=>key.X).ThenBy(key=>key.Z).ToArray();
        int totalIndexed=keys.Length;bool focused=OS.GetCmdlineUserArgs().Contains("gpu-focused");
        bool failingCell=OS.GetCmdlineUserArgs().Contains("gpu-failing-cell");
        if(failingCell)keys=keys.Where(key=>key==new Vector3I(40,-15,16)).ToArray();
        else if(focused)keys=keys.Where(key=>key.Y<=-14).ToArray();
        var accepted=new HashSet<Vector3I>();var rejected=new Dictionary<string,int>(StringComparer.Ordinal);
        long inputBytes=0,canonicalSamples=0;int largestFeatures=0;double packingMs=0;
        await Task.Run(()=>
        {
            foreach(var key in keys)
            {
                var plan=CaveComputePlan.Create(field,(Vector3)key*64,33,2,out string reason,false);
                if(plan is null){rejected[reason]=rejected.GetValueOrDefault(reason)+1;continue;}
                accepted.Add(key);inputBytes+=plan.Inputs.Length;canonicalSamples+=plan.CanonicalSamples;
                largestFeatures=Math.Max(largestFeatures,plan.FeatureCount);packingMs+=plan.PreparationMilliseconds;
            }
        });
        require(totalIndexed>50&&accepted.Count>0,"Production region offered no substantial GPU-eligible cave coverage");
        var reasons=new D();foreach(var pair in rejected)reasons[pair.Key]=pair.Value;
        var census=new D{["seed"]=73921,["focus"]=new Vector3I(16,-1,9),["indexed_cells"]=keys.Length,["complete_map_indexed_cells"]=totalIndexed,["focused_deep_subset"]=focused,
            ["eligible_cells"]=accepted.Count,["eligible_fraction"]=accepted.Count/(double)Math.Max(1,keys.Length),["single_cell_diagnostic"]=failingCell,
            ["fallback_reasons"]=reasons,["packed_input_bytes_total"]=inputBytes,["canonical_boundary_samples_total"]=canonicalSamples,
            ["largest_local_feature_count"]=largestFeatures,["packet_preparation_ms_total"]=packingMs,
            ["planning_and_census_ms"]=Stopwatch.GetElapsedTime(started).TotalMilliseconds};
        GD.Print("CAVE_COMPUTE_PRODUCTION_CENSUS "+Json.Stringify(census));
        var targets=new List<(Vector3I Key,string Kind)>();
        foreach(var raw in bundle["regions"].AsGodotArray())
        {
            var region=raw.AsGodotDictionary();if(!region.TryGetValue("edges",out var edges))continue;
            foreach(var edgeValue in edges.AsGodotArray())
            {
                var edge=edgeValue.AsGodotDictionary();if(edge.TryGetValue("entrance",out var entrance)&&entrance.AsBool())continue;
                var points=edge["points"].AsVector3Array();
                for(int i=1;i<points.Length;i++)
                {
                    var key=field.cell((points[i-1]+points[i])*.5f);
                    if(accepted.Contains(key))targets.Add((key,"tunnel"));
                }
            }
        }
        for(int i=0;i<field.Kinds.Count;i++)
            if(field.Kinds[i]==2)
            {
                var key=field.cell(field.Begins[i]);if(accepted.Contains(key))targets.Add((key,"chamber"));
            }
        var selected=targets.Distinct().OrderBy(pair=>pair.Key.Y).GroupBy(pair=>pair.Kind)
            .SelectMany(group=>group.Take(2)).ToArray();
        if(failingCell)selected=selected.GroupBy(pair=>pair.Key).Select(group=>group.Last()).ToArray();
        if(!failingCell)require(selected.Any(pair=>pair.Kind=="tunnel"),"Production compute survey found no eligible primary tunnel");
        require(selected.Any(pair=>pair.Kind=="chamber"),"Production compute survey found no eligible chamber");
        var cases=new A();Vector3I? fullCell=null;var surfaces=new Dictionary<Vector3I,Vector3[]>();
        foreach(var target in selected)
        {
            var origin=(Vector3)target.Key*64;
            void Verify(bool condition,string message)=>require(condition,target.Kind+" "+target.Key+": "+message);
            GD.Print("CAVE_COMPUTE_PRODUCTION_BEGIN "+target.Kind+" "+target.Key);
            using var cpu=new CaveMesher{SmoothSurface=true,capture_boundary_values=true};
            using var gpu=new CaveMesher{SmoothSurface=true,capture_boundary_values=true,ComputePipeline=pipeline,CaptureComputeDiagnostics=true};
            started=Stopwatch.GetTimestamp();var expected=await Task.Run(()=>cpu.build(field,target.Key,2));
            double cpuMs=Stopwatch.GetElapsedTime(started).TotalMilliseconds;
            var actual=await gpu.BuildAsync(field,target.Key,2,CancellationToken.None);
            require(expected.Count>0&&actual.Count>0&&gpu.GpuComputeVertices>0,
                "Production "+target.Kind+" did not use real GPU extraction at "+target.Key+": "+gpu.GpuFallbackReason);
            if(expected.Count==0||actual.Count==0)continue;
            require(GD.VarToBytes(cpu.boundary_values).AsSpan().SequenceEqual(GD.VarToBytes(gpu.boundary_values)),"Production GPU changed frontier scalars");
            var record=gpu.ComputeReport.Duplicate();record["cell"]=target.Key;record["kind"]=target.Kind;record["cpu_reference_ms"]=cpuMs;
            record["geometry"]=CaveComputeGeometryChecks.Compare(field,expected,actual,origin,Verify);
            if(failingCell)
            {
                using var rawCpu=new CaveMesher{SmoothSurface=false};
                using var rawGpu=new CaveMesher{SmoothSurface=false,ComputePipeline=pipeline};
                var cpuRaw=await Task.Run(()=>rawCpu.build(field,target.Key,2));
                var gpuRaw=await rawGpu.BuildAsync(field,target.Key,2,CancellationToken.None);
                var rawReport=CaveComputeGeometryChecks.SurfaceDifferenceDetails(cpuRaw[(int)Mesh.ArrayType.Vertex].AsVector3Array(),gpuRaw[(int)Mesh.ArrayType.Vertex].AsVector3Array());
                record["unrelaxed_surface_samples"]=rawReport;
                GD.Print("CAVE_COMPUTE_UNRELAXED "+Json.Stringify(rawReport));
            }
            record["physics"]=await CaveComputeGeometryChecks.PhysicsParity(host,expected,actual,origin,Verify);
            surfaces[target.Key]=actual[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            cases.Add(record);fullCell??=target.Key;
            GD.Print("CAVE_COMPUTE_PRODUCTION_CELL "+Json.Stringify(record));
        }
        require(fullCell.HasValue,"Production GPU checks generated no final mesh");
        var shared=new A();
        foreach(var pair in surfaces)
            for(int axis=0;axis<3;axis++)
            {
                var offset=Vector3I.Zero;offset[axis]=1;
                if(!surfaces.TryGetValue(pair.Key+offset,out var adjacent))continue;
                var first=pair.Value.Where(p=>p[axis]==64).Select(p=>p+(Vector3)pair.Key*64).ToHashSet();
                var second=adjacent.Where(p=>p[axis]==0).Select(p=>p+(Vector3)(pair.Key+offset)*64).ToHashSet();
                require(first.SetEquals(second),"Adjacent production GPU cells changed a canonical shared face");
                if(first.Count>0)shared.Add(new D{["cell"]=pair.Key,["neighbor"]=pair.Key+offset,["shared_vertices"]=first.Count});
            }
        if(!failingCell)require(shared.Count>0,"Production compute tests did not exercise an actual shared boundary");
        var complete=new A();Vector3[]? cpuProduct=null;var previousMode=pipeline.Mode;
        try
        {
            foreach(var mode in new[]{CaveGenerationMode.Cpu,CaveGenerationMode.Gpu,CaveGenerationMode.Cpu,CaveGenerationMode.Gpu})
            {
                pipeline.Mode=mode;
                var product=await work.BuildCellAsync(fullCell!.Value,CancellationToken.None);
                require(product["valid"].AsBool()&&product.ContainsKey("generation")&&product["arrays"].AsGodotArray().Count>0,
                    "Complete production cell product failed after geometry, biome, water and feature preparation");
                var generation=product["generation"].AsGodotDictionary();
                string expectedBackend=mode==CaveGenerationMode.Gpu?"GPU compute":"CPU";
                require(generation["backend"].AsString()==expectedBackend,"Complete production cell changed its requested backend");
                generation["pair_run"]=complete.Count/2;
                generation["scope"]="Same prepared field and cell; sequential CPU/GPU pairs include numerical mesh, frontiers, decorations, biome binding, water, feature and collision-array preparation; native engine attachment is excluded";
                var arrays=product["arrays"].AsGodotArray();
                // Live upload may weld vertices into an indexed surface.
                // Compare its actual expanded collision faces, not triples
                // of the unique render-vertex storage.
                var faces=product.TryGetValue("collision_faces",out var collision)?collision.AsVector3Array():arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                if(mode==CaveGenerationMode.Cpu)cpuProduct=faces;
                else
                {
                    float distance=CaveComputeGeometryChecks.SurfaceDifference(cpuProduct!,faces);
                    require(distance<=.04f,"Complete CPU/GPU cave cell products changed the final decorated surface by "+distance+"m");
                    generation["complete_product_surface_difference_m"]=distance;
                }
                complete.Add(generation);GD.Print("CAVE_COMPUTE_COMPLETE_CELL "+Json.Stringify(generation));
            }
        }
        finally{pipeline.Mode=previousMode;}
        census["cases"]=cases;census["shared_boundaries"]=shared;census["complete_cell_comparisons"]=complete;
        return census;
    }
}
