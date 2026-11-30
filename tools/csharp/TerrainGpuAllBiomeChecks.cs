using Godot;
using System;
using System.Runtime.InteropServices;
using System.Diagnostics;
using D=Godot.Collections.Dictionary;
using A=Godot.Collections.Array;
using PredatorIsle.Terrain;

namespace PredatorIsle.Checks;

/// <summary>Checks the universal GPU visual payload for every surface biome.
/// Numerical GPU baking is a separate, currently grassland-specific backend.
/// GPU grid rendering must preserve all biome controls and physics positions.</summary>
internal static class TerrainGpuAllBiomeChecks
{
    internal static D Measurements {get;private set;}=new();
    private static readonly string[] Names =
    [
        "grass", "forest", "savanna", "swamp", "jungle", "mountain",
        "tropical", "badlands", "quarry", "wise_mountains", "volcanic",
        "spore_forest", "radiation_wasteland", "crystal_wastes",
        "insect_colony", "alien_infected"
    ];

    internal static void Run(Action<bool,string> require,string? onlyBiome=null)
    {
        if(onlyBiome is not null&&Array.IndexOf(Names,onlyBiome)<0)
            throw new ArgumentException("Unknown canonical biome "+onlyBiome,nameof(onlyBiome));
        using var resources=new TerrainBenchmarkResources();
        // Keep the real source graph's managed wrappers and native references
        // alive throughout all sixteen cases. Never dispose a retained
        // settings wrapper between cases; it owns cached C# child resources.
        var defaults=resources.Retain(GD.Load<Resource>("res://config/world/terrain_settings.tres"));
        var topology=new TerrainRingTopology();
        var geometry=new TerrainRingMeshGeometry(topology,false)
            {GenerateShapeRefinement=false};
        var patch=new TerrainRingLayout.Patch(new Vector3I(-1,2,0),16,TerrainRingLayout.Mask.None);
        var templates=new TerrainGpuGrids();
        ArrayMesh? first=null;
        int completed=0;
        var perBiome=new A();
        try
        {
            foreach(string biome in Names)
            {
                if(onlyBiome is not null&&biome!=onlyBiome)continue;
                GD.Print("GPU visual and collision parity for biome: "+biome);
                var settings=resources.Retain(TerrainGpuPipelineChecks.GrassSettings());
                if(biome!="grass")
                {
                    settings.Set("grass_coverage",0.0);
                    settings.Set(biome+"_coverage",100.0);
                }
                require(GodotObject.IsInstanceValid(defaults)&&GodotObject.IsInstanceValid(settings),
                    "Retained terrain fixture resource graph was released before its consumer");
                using var builder=new TerrainMeshBuilder{settings=settings,world_seed=73921};
                builder._configure_noise();
                long beforeAlloc=GC.GetAllocatedBytesForCurrentThread();
                long start=Stopwatch.GetTimestamp();
                var product=geometry.Build(builder,patch,16);
                double buildMs=(Stopwatch.GetTimestamp()-start)*1000.0/Stopwatch.Frequency;
                long bytes=GC.GetAllocatedBytesForCurrentThread()-beforeAlloc;
                var samples=product.Products;
                require(samples is not null,"GPU visual pipeline lost "+biome+" terrain products");
                var control=samples!;
                int count=product.Topology.VertexCount,rows=product.Topology.Axis.Length;
                var page=TerrainGpuGridPage.Create(control,rows);
                var floats=MemoryMarshal.Cast<byte,float>(page.Bytes.AsSpan());
                require(rows*rows==count&&page.Bands is >=2 and <=7&&
                    page.Bytes.Length==count*page.Bands*4*sizeof(float),
                    "GPU "+biome+" compact payload dimensions or byte count changed");
                // The worker only allocates original control strips for
                // extension families whose quantized weight is nonzero.
                // Two RGBA8 weight banks remain at the end. Verify every
                // original present family's weight against the packed copy,
                // including high family IDs and mixed ownership.
                if(product.ExtensionMask!=0)
                {
                    int activeCount=System.Numerics.BitOperations.PopCount((uint)product.ExtensionMask);
                    require(product.ExtensionRows>0,"GPU "+biome+" active extension lacks atlas rows");
                    int width=product.ExtensionData.Length/(product.ExtensionRows*4),
                        stripCount=width/product.ExtensionRows;
                    require(stripCount==activeCount+2+(product.BadlandsSlot>=0?1:0),
                        "GPU "+biome+" uploaded unused extension control strips");
                    require(product.BadlandsSlot==(stripCount==activeCount+3?activeCount+2:-1),
                        "GPU "+biome+" badlands palette collided with packed controls");
                    for(int z=0;z<product.ExtensionRows;z++)
                    for(int x=0;x<product.ExtensionRows;x++)
                    for(int family=0;family<8;family++)
                    {
                        int packed=(z*width+(activeCount+family/4)*product.ExtensionRows+x)*4+family%4;
                        if((product.ExtensionMask&(1<<family))==0)
                            require(product.ExtensionData[packed]==0,
                                "GPU "+biome+" absent family has a nonzero packed weight");
                        else
                        {
                            int slot=System.Numerics.BitOperations.PopCount(
                                (uint)(product.ExtensionMask&((1<<family)-1)));
                            int original=(z*width+slot*product.ExtensionRows+x)*4;
                            require(product.ExtensionData[original]==product.ExtensionData[packed],
                                "GPU "+biome+" compact extension weight differs at "+x+","+z+"/"+family);
                        }
                    }
                }
                else if(product.BadlandsSlot==0)
                    require(product.ExtensionRows>0 &&
                        product.ExtensionData.Length==product.ExtensionRows*product.ExtensionRows*4,
                        "GPU "+biome+" palette-only atlas includes unused family strips");
                var surface=product.AuthoritativeGround[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                require(surface.Length==count,"GPU "+biome+" mode changed authoritative near-collision grid");
                var shared=templates.Template(product.Topology,product.Patch.Size);
                first??=shared;
                require(ReferenceEquals(first,shared),"GPU "+biome+" mesh failed to share grid topology");

                for(int i=0;i<count;i++)
                {
                    int pixel=i*4;
                    require(float.IsFinite(control.Vertices[i].Y)&&
                        control.Vertices[i].Y==surface[i].Y&&
                        floats[pixel+3]==control.Vertices[i].Y,
                        "GPU "+biome+" displacement and collision mismatch at "+i);
                    require(floats[pixel]==control.Normals[i].X&&
                        floats[pixel+1]==control.Normals[i].Y&&
                        floats[pixel+2]==control.Normals[i].Z,
                        "GPU "+biome+" per-vertex normal mismatch at "+i);
                    int uvBand=page.BaseBands-1;
                    require(floats[(uvBand*count+i)*4]==control.Uv[i].X&&
                        floats[(uvBand*count+i)*4+1]==control.Uv[i].Y&&
                        floats[(uvBand*count+i)*4+2]==control.Surface[i].X&&
                        floats[(uvBand*count+i)*4+3]==control.Surface[i].Y,
                        "GPU "+biome+" material UV mismatch at "+i);
                    var color=control.Colors[i];
                    for(int channel=0;channel<4;channel++)
                    {
                        float expected=MathF.Round(Math.Clamp(color[channel],0,1)*255)/255;
                        float actual=page.HasConstantColor?page.ConstantColor[channel]:
                            floats[(count+i)*4+channel];
                        require(actual==expected,"GPU "+biome+" quantized ownership mismatch at "+i);
                    }
                }
                int expectedMask=0;
                for(int band=0;band<4;band++)
                {
                    float[] expected=band switch
                        {0=>control.C0,1=>control.C1,2=>control.C2,_=>control.C3};
                    require(expected.Length==count*4,
                        "GPU "+biome+" control bank length changed");
                    int offset=TerrainGpuGridPage.ControlOffset(page.ControlMask,band,page.HasConstantColor);
                    for(int i=0;i<expected.Length;i++)
                    {
                        if(BitConverter.SingleToInt32Bits(expected[i])!=0)
                            expectedMask|=1<<band;
                        if(offset<0)
                            require(BitConverter.SingleToInt32Bits(expected[i])==0,
                                "GPU "+biome+" removed nonzero packed material controls");
                        else
                            require(BitConverter.SingleToInt32Bits(floats[offset*count*4+i])==
                                BitConverter.SingleToInt32Bits(expected[i]),
                                "GPU "+biome+" changed exact material control bank "+band+" at "+i);
                    }
                }
                require(page.ControlMask==expectedMask &&
                    page.Bands==page.BaseBands+System.Numerics.BitOperations.PopCount((uint)expectedMask),
                    "GPU "+biome+" skipped an occupied bank or uploaded empty control strips");
                if(biome=="grass")
                {
                    // The universal shader must also handle an all-zero
                    // control atlas and retain the positive-zero fallback.
                    var allZero=control with{C0=new float[count*4],C1=new float[count*4],
                        C2=new float[count*4],C3=new float[count*4]};
                    var emptyPage=TerrainGpuGridPage.Create(allZero,rows);
                    require(emptyPage.ControlMask==0&&emptyPage.Bands==emptyPage.BaseBands&&
                        emptyPage.Bytes.Length==count*emptyPage.BaseBands*16,
                        "GPU renderer failed to eliminate all-zero control-bank texture memory");
                    // Signed zero must not be optimized away as the shader's
                    // packed negative owner sentinels use the same sign bit.
                    allZero.C3[0]=BitConverter.Int32BitsToSingle(unchecked((int)0x80000000));
                    var signedPage=TerrainGpuGridPage.Create(allZero,rows);
                    var signedFloats=MemoryMarshal.Cast<byte,float>(signedPage.Bytes.AsSpan());
                    require(signedPage.ControlMask==8&&signedPage.Bands==signedPage.BaseBands+1&&
                        BitConverter.SingleToInt32Bits(signedFloats[signedPage.BaseBands*count*4])==
                            unchecked((int)0x80000000),
                        "GPU renderer incorrectly removed or rounded an IEEE-754 signed-zero bank");
                }
                // A real canonical worker must reuse its immutable surface and
                // biome roots while the five-cell ownership mask changes.
                var coarse=new TerrainRingLayout.Patch(new Vector3I(-1,2,1),80,TerrainRingLayout.Mask.None);
                var unmasked=geometry.Build(builder,coarse,16);
                long evaluations=builder._native_height.CanonicalEvaluations;
                var masked=geometry.Build(builder,coarse with{Hole=new TerrainRingLayout.Mask(0,0,2,5)},16,sameTile:unmasked);
                require(ReferenceEquals(unmasked.Products,masked.Products)&&ReferenceEquals(unmasked.Sidecars,masked.Sidecars),
                    "Coverage update rebuilt immutable terrain or root products: "+biome);
                require(masked.Topology.Indices.Length<unmasked.Topology.Indices.Length,"Coverage update did not remove triangles: "+biome);
                var restored=geometry.Build(builder,coarse,16,sameTile:masked);
                require(ReferenceEquals(unmasked.Products,restored.Products)&&ReferenceEquals(unmasked.Sidecars,restored.Sidecars)&&
                    GD.VarToBytes(unmasked.AuthoritativeGround).AsSpan().SequenceEqual(GD.VarToBytes(restored.AuthoritativeGround)),
                    "Uncovering a tile changed its canonical collision or terrain products: "+biome);
                require(builder._native_height.CanonicalEvaluations==evaluations,
                    "Coverage-only changes resampled canonical terrain: "+biome);
                completed++;
                perBiome.Add(new D
                {
                    ["biome"]=biome,["build_ms"]=buildMs,
                    ["managed_allocated_bytes"]=bytes,
                    ["canonical_evaluations"]=builder._native_height.CanonicalEvaluations,
                    ["vertex_count"]=count,
                    ["gpu_control_bands"]=page.Bands,
                    ["gpu_control_mask"]=page.ControlMask,
                    ["gpu_constant_ownership"]=page.HasConstantColor,
                    ["gpu_uploaded_bytes"]=page.Bytes.Length,
                    ["gpu_uncompressed_bytes"]=count*7*16,
                    ["extension_atlas_bytes"]=product.ExtensionData.Length,
                    ["extension_legacy_packed_bytes"]=product.ExtensionMask==0?0:
                        product.ExtensionRows*product.ExtensionRows*
                            (10+(product.BadlandsSlot>=0?1:0))*4
                });
                require(ReferenceEquals(templates.Template(product.Topology,product.Patch.Size),shared),
                    "GPU "+biome+" shared topology changed between repeated requests");
            }
            require(completed==(onlyBiome is null?Names.Length:1),
                "Requested surface biome GPU payload cases were not checked");
            Measurements=new D
            {
                ["biome_scope"]=onlyBiome??"all",
                ["records"]=perBiome,
                ["scope"]="Cold canonical terrain+feature+collision products for one 16m patch, after builder configuration and JIT startup; not GPU time, FPS or renderer readback"
            };
        }
        finally{templates.Clear();}
    }
}
