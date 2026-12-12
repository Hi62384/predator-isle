using Godot;
using System;
using System.Linq;
using System.Threading.Tasks;
using PredatorIsle.Caves;
using PredatorIsle.Terrain;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

/// <summary>Real GPU candidate lattice and exact mesh/frontier comparisons
/// for every cave cross-section style, including portal and floor fallback.</summary>
internal static class CaveGpuLatticeChecks
{
    internal static async Task<D> Run(Node host,Action<bool,string> require)
    {
        var gpu=new TerrainBiomeNoiseGpu{ShaderPath=CaveGpuLattice.ShaderPath,TopologyShaderPath=CaveGpuLattice.TopologyShaderPath,RequestTimeoutSeconds=120};
        host.AddChild(gpu);
        try
        {
            require(gpu.TopologyAvailable,"Cave lattice or topology shader unavailable");
            require(CaveGpuLattice.PackCases(0)==0&&CaveGpuLattice.PackCases(255)==0xffffff,
                "Uniform GPU topology cases changed");
            for(int mask=0;mask<256;mask++)
            {
                int packed=CaveGpuLattice.PackCases(mask);
                require((packed^CaveGpuLattice.PackCases(mask^255))==0xffffff,
                    "Complementary tetrahedron case table changed");
            }
            var cases=new A();
            for(int index=0;index<15;index++)
            {
                bool naturalPassage=index>=12;
                bool adaptivePassage=index==13;
                bool sculptedRock=index==14;
                int style=naturalPassage?CavePassageProfile.Style:index>=9?8:index%8;
                bool largeVolume=index==8,basal=index==11;
                var key=new Vector3I(-2,style==0||basal?-16:-1,1);var origin=(Vector3)key*64;
                using var field=new PortalCaveField{include_surface_air=style==7,opening_rock_cover=style==7?0:6};
                field.height=Callable.From<double,double,double>((x,z)=>style==0?1800:100);
                if(style==0||basal)field.maximum_depth=-1000;
                field.top_height=Callable.From<double,double,double>((x,z)=>origin.Y+57);
                if(style==7)field.surface_columns[new Vector2I(key.X,key.Z)]=true;
                var center=origin+new Vector3(largeVolume?-85:32,18,32);
                if(!basal&&!naturalPassage)
                {
                    require(field.append_feature(center,center,(largeVolume?new Vector2(125,85):new Vector2(23,27)),2,style),
                        "Cave GPU fixture rejected its chamber");
                    require(field.append_feature(origin+new Vector3(2,12,9),origin+new Vector3(61,20,45),new Vector2(7,15),style==8?0:1,style),
                        "Cave GPU fixture rejected its route");
                }
                if(style==0)
                    require(field.append_feature(origin+new Vector3(32,20,32),origin+new Vector3(32,52,32),new Vector2(6,7),4,style),
                        "Cave GPU fixture rejected vertical volumetric sweep");
                if(index>=10&&!naturalPassage)
                {
                    field.GeologicalSeed=CaveGeologicalSurface.FoldSeed(-73921);
                    require(field.append_feature(origin+new Vector3(6,29,12),origin+new Vector3(55,39,52),new Vector2(23,18),4,8),"Geological GPU void rejected");
                    require(field.SetGeologicalSection(field.Begins.Count-1,new CaveErosionPlan.CrossSection(
                        new Vector3(.2f,1,.1f).Normalized(),new Vector3(1,.15f,.2f).Normalized(),new Vector4(.8f,.55f,.6f,1.25f),new Vector2(.48f,1))),
                        "Geological GPU material-section constraints rejected");
                    require(field.append_feature(origin+new Vector3(29,12,29),origin+new Vector3(34,52,34),new Vector2(5,7),5,8),"Geological GPU remnant rejected");
                    require(field.append_feature(origin+new Vector3(19,24,7),origin+new Vector3(52,34,54),new Vector2(21,16),4,8),"Geological GPU overlapping dissolution rejected");
                    require(field.append_feature(origin+new Vector3(34,14,31),origin+new Vector3(39,51,37),new Vector2(5,6),5,8),"Geological GPU overlapping retained rock rejected");
                    require(field.append_feature(origin+new Vector3(3,13,20),origin+new Vector3(61,13,20),new Vector2(4,8),6,0),"Geological GPU protected path rejected");
                }
                if(naturalPassage)
                {
                    field.GeologicalSeed=CaveGeologicalSurface.FoldSeed(-73921);
                    for(int j=0;j<8;j++)
                    {
                        var a=origin+new Vector3(4+j*7,17.15f+j*.22f,19+j*2.7f);
                        var b=origin+new Vector3(11+j*7,17.37f+j*.22f,21.7f+j*2.7f);
                        require(field.append_feature(a,b,adaptivePassage?new Vector2(1.45f,2.8f):new Vector2(3.15f,3.8f),6,CavePassageProfile.Style),
                            "Natural passage GPU fixture rejected");
                    }
                }
                if(sculptedRock)
                {
                    require(field.append_feature(origin+new Vector3(20,16,25),origin+new Vector3(43,18,36),
                        new Vector2(12,8),0,CavePassageProfile.RockStyle),"Sculpted rock arch GPU fixture rejected");
                    require(field.append_feature(origin+new Vector3(18,25,30),origin+new Vector3(46,31,38),
                        new Vector2(12,9),4,CavePassageProfile.RockStyle),"Sculpted rock volume GPU fixture rejected");
                }
                if(style==5)field.floor_relief["fixture"]=1.0;
                if(style==6)field.precise_shores.Add(new D{["center"]=center,["radius"]=24.0});
                using var cpu=new PortalCaveMesher{capture_boundary_values=true};
                using var candidate=new PortalCaveMesher{capture_boundary_values=true,GpuLattice=gpu};
                double step=style==7||naturalPassage?2:4;
                var original=cpu.build(field,key,step);
                var actual=await Task.Run(()=>candidate.build(field,key,step));
                int cells=(int)(64/step);
                require(candidate.GpuTopologyCubes==cells*cells*cells,
                    "Cave topology GPU stage was not consumed for case "+index+", style "+style+": "+candidate.GpuFallbackReason+" "+gpu.LastFailure);
                require(candidate.GpuLatticeSamples>0&&candidate.GpuLatticeExactSamples<candidate.GpuLatticeSamples,
                    "Cave GPU style "+style+" fell back or did not save any field samples: "+gpu.LastFailure);
                require(original.Count>0&&GD.VarToBytes(original).SequenceEqual(GD.VarToBytes(actual)),
                    "Cave GPU screening changed exact mesh topology, crossings or normals for style "+style);
                if(adaptivePassage)require(cpu.AdaptiveTetrahedra>0&&cpu.AdaptiveTetrahedra==candidate.AdaptiveTetrahedra,
                    "GPU screening bypassed or changed adaptive narrow passage extraction");
                require(GD.VarToBytes(cpu.boundary_values).SequenceEqual(GD.VarToBytes(candidate.boundary_values)),
                    "Cave GPU screening changed exact chunk frontier for style "+style);
                cases.Add(new D{["style"]=style,["large_volume"]=largeVolume,["impermeable_basal_bed"]=basal,["gpu_samples"]=candidate.GpuLatticeSamples,
                    ["cpu_exact_samples"]=candidate.GpuLatticeExactSamples,["gpu_topology_cubes"]=candidate.GpuTopologyCubes});
            }
            var weathering=await CaveSurfaceOpeningFieldChecks.RunGpu(gpu,require);
            return new D{["styles"]=cases,["surface_weathering"]=weathering,["gpu_topology_scalars"]=gpu.CompletedScalars};
        }
        finally{gpu.Shutdown();gpu.Free();}
    }
}
