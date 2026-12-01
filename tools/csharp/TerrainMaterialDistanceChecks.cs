using Godot;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using PredatorIsle.Rendering;
using PredatorIsle.Terrain;
using D=Godot.Collections.Dictionary;
using A=Godot.Collections.Array;

namespace PredatorIsle.Checks;

/// <summary>Production art and generated terrain, with fixed framing while the
/// camera crosses the actual shader distance bands. Runs on a real graphics
/// device; software Mesa is identified in the report rather than called hardware.</summary>
public partial class TerrainMaterialDistanceChecks : Node
{
    private int checks;
    private readonly A records=new();
    private static readonly Vector2[] Locations={new(-7598,3709),new(-7675,3688),
        new(-7704,3682),new(-8153,3081)};
    private static readonly float[] Distances={30,35,50,70,120,180,240,300};
    private void Require(bool condition,string message)
    {checks++;if(!condition)throw new InvalidOperationException(message);}

    public override async void _Ready()
    {
        var result=new D();var elapsed=Stopwatch.StartNew();
        try
        {
            Require(DisplayServer.GetName()!="headless","Material distance checks require graphics readback");
            string renderer=RenderingServer.GetCurrentRenderingMethod();
            string requested=OS.GetEnvironment("PREDATOR_ISLE_TEST_RENDER_METHOD");
            Require(requested.Length==0||requested==renderer,"Requested rendering method was silently replaced");
            result["renderer"]=renderer;result["adapter"]=RenderingServer.GetVideoAdapterName();
            result["seed"]=73921;result["production_settings"]="res://config/world/terrain_settings.tres";
            result["scope"]="Production texture arrays and actual generated ground at the four reported locations; all shader qualities, CPU/GPU vertex paths, distance bands, and three ring levels. Fixed orthographic framing separates shader distance changes from mip footprint, lighting and atmosphere. Default repository seed, not an unavailable local saved-world seed.";
            await CheckProductionMeans();
            TerrainDistantNormalChecks.Run(Require);
            await CheckLocations();
            result["elapsed_ms"]=elapsed.Elapsed.TotalMilliseconds;
            result["cases"]=records;
            MigrationEvidence.Write("material-distance-"+renderer,checks,true,result);
            GD.Print($"Production terrain material distance checks passed: {checks}");
            GetTree().Quit();
        }
        catch(Exception error)
        {
            result["cases"]=records;
            MigrationEvidence.Write("material-distance-"+RenderingServer.GetCurrentRenderingMethod(),checks,false,result,error.ToString());
            GD.PushError(error.ToString());GetTree().Quit(1);
        }
    }

    private async Task CheckProductionMeans()
    {
        string source=Godot.FileAccess.GetFileAsString("res://shaders/terrain_biomes.gdshader");
        int start=source.IndexOf("vec4 material_mean(",StringComparison.Ordinal);
        int end=source.IndexOf("\n}",start,StringComparison.Ordinal)+2;
        Require(start>=0&&end>start,"Production palette mean function is missing");
        using var shader=new Shader{Code="shader_type canvas_item;render_mode unshaded;\n"+
            "#include \"res://shaders/terrain_material_sampling.gdshaderinc\"\n"+
            "uniform sampler2DArray palette_color:source_color,filter_linear_mipmap;\n"+
            source[start..end]+"\nvoid fragment(){int id=min(int(UV.x*9.0),8);"+
            "vec4 a=material_mean(id);vec4 b=textureLod(palette_color,vec3(.5,.5,float(id)),32.0);"+
            "COLOR=vec4(UV.y<.5?a.rgb:b.rgb,1);}"};
        using var material=new ShaderMaterial{Shader=shader};
        material.SetShaderParameter("palette_color",GD.Load<Texture2DArray>("res://materials/palette_color_roughness.tres"));
        var viewport=new SubViewport{Size=new Vector2I(72,8),Disable3D=true,UseHdr2D=false,
            TransparentBg=false,RenderTargetUpdateMode=SubViewport.UpdateMode.Always};
        AddChild(viewport);viewport.AddChild(new ColorRect{Size=new Vector2(72,8),Material=material});
        try
        {
            await Frames(4);
            using var image=viewport.GetTexture().GetImage();image.Convert(Image.Format.Rgba8);
            var bytes=image.GetData();int maximum=0,signal=0;
            for(int y=0;y<4;y++)for(int x=0;x<72;x++)for(int c=0;c<3;c++)
            {int index=(y*72+x)*4+c;maximum=Math.Max(maximum,Math.Abs(bytes[index]-bytes[index+4*72*4]));signal+=bytes[index];}
            Require(signal>1000,"Production palette mean check rendered no texture signal");
            Require(maximum<=1,"Production mean differs from the texture terminal mip/color space");
            records.Add(new D{["kind"]="production-palette-means",["layers"]=9,["maximum_byte_difference"]=maximum});
        }
        finally{viewport.Free();}
    }

    private async Task CheckLocations()
    {
        using var resources=new TerrainBenchmarkResources();
        var settings=resources.Retain(GD.Load<Resource>("res://config/world/terrain_settings.tres"));
        using var builder=new TerrainMeshBuilder{settings=settings,world_seed=73921,water_level=0};
        builder._configure_noise();
        var topology=new TerrainRingTopology();var geometry=new TerrainRingMeshGeometry(topology);
        var shared=new TerrainSharedSamples();
        var grids=new TerrainGpuGrids();
        using var material=(ShaderMaterial)GD.Load<ShaderMaterial>("res://materials/terrain.tres").Duplicate();
        using var variants=new TerrainShaderVariants();
        using var shader=new Shader{Code=variants.source_for(material.Shader.Code,0)};
        material.Shader=shader;
        material.SetShaderParameter("cliff_ambient_normals",GD.Load<Texture2DArray>("res://materials/cliff_ambient_normals.tres"));
        material.SetShaderParameter("water_level",0f);
        foreach(string name in new[]{"sand_tint","normal_strength","detail_distance","texture_blend_sharpness",
            "shore_width","shore_strength","slope_rock_start","slope_rock_end","grass_roughness_floor","grass_specular","grass_normal_scale"})
            material.SetShaderParameter(name,settings.Get(name));
        using var environment=new Godot.Environment{BackgroundMode=Godot.Environment.BGMode.Color,
            BackgroundColor=Colors.Black,TonemapMode=Godot.Environment.ToneMapper.Linear,
            AmbientLightSource=Godot.Environment.AmbientSource.Color,AmbientLightColor=Colors.White,AmbientLightEnergy=.4f};
        var viewport=new SubViewport{Size=new Vector2I(64,64),OwnWorld3D=true,Msaa3D=Viewport.Msaa.Disabled,
            UseDebanding=false,RenderTargetUpdateMode=SubViewport.UpdateMode.Always};
        AddChild(viewport);viewport.AddChild(new WorldEnvironment{Environment=environment});
        var instance=new MeshInstance3D{MaterialOverride=material,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off};
        viewport.AddChild(instance);
        var camera=new Camera3D{Projection=Camera3D.ProjectionType.Orthogonal,Size=12,Near=.01f,Far=5000,Current=true};
        viewport.AddChild(camera);
        viewport.AddChild(new DirectionalLight3D{RotationDegrees=new Vector3(-48,-27,0),LightEnergy=.7f,ShadowEnabled=false});
        try
        {
            foreach(Vector2 location in Locations)
            {
                double height=builder._native_height.normal_height(location.X,location.Y);
                Vector3 target=new(location.X,(float)height,location.Y);
                var levels=Enumerable.Range(0,3).Select(level=>Build(location,level)).ToArray();
                var initial=levels[0];
                // These reported positions are grass under the repository seed.
                // Do not silently force the biome if a world configuration changes.
                Require(initial.Products!.Colors.Any(c=>c.R>.9f),"Reported location is not grass with the repository seed");
                using var cpu=new ArrayMesh();cpu.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,initial.Arrays,flags:TerrainGpuGrids.ControlFlags);
                var page=TerrainGpuGridPage.Create(initial.Products,initial.Topology.Axis.Length);
                using var pageImage=Image.CreateFromData(page.Rows,page.Rows*page.Bands,false,Image.Format.Rgbaf,page.Bytes);
                using var pageTexture=ImageTexture.CreateFromImage(pageImage);
                var expected=new Dictionary<(int,int,int),byte[]>();
                for(int path=0;path<2;path++)
                {
                    instance.Mesh=path==0?cpu:grids.Template(initial.Topology,initial.Patch.Size);
                    instance.Position=new Vector3((float)initial.Patch.OriginX,0,(float)initial.Patch.OriginZ);
                    material.SetShaderParameter("terrain_grid_enabled",path==1);
                    material.SetShaderParameter("terrain_grid_payload",pageTexture);
                    material.SetShaderParameter("terrain_grid_rows",page.Rows);
                    material.SetShaderParameter("terrain_grid_scale",1f);
                    material.SetShaderParameter("terrain_grid_control_mask",page.ControlMask);
                    material.SetShaderParameter("terrain_grid_color_is_constant",page.HasConstantColor);
                    material.SetShaderParameter("terrain_grid_constant_color",page.ConstantColor);
                    material.SetShaderParameter("chunk_size_metres",(float)initial.Patch.Size);
                    RenderingServer.InstanceSetCustomAabb(instance.GetInstance(),page.Bounds.Grow(.1f));
                    for(int quality=0;quality<4;quality++)
                    {
                        material.SetShaderParameter("terrain_shader_quality",quality);
                        float qualityScale=quality switch{0=>.7f,1=>1f,2=>1.5f,_=>2f};
                        material.SetShaderParameter("detail_distance",Math.Max(32,settings.Get("detail_distance").AsSingle()*qualityScale));
                        Color? first=null;double maximumDrift=0,maximumMeanParity=0;int maximumParity=0,maximumDistance=0;
                        for(int distance=0;distance<Distances.Length;distance++)
                        {
                            var pixels=await Render(3,Distances[distance]);
                            Color mean=Mean(pixels);first??=mean;
                            maximumDrift=Math.Max(maximumDrift,ColorDifference(first.Value,mean));
                            var key=(quality,distance,3);
                            if(path==0)expected[key]=pixels;
                            else {maximumMeanParity=Math.Max(maximumMeanParity,ColorDifference(Mean(expected[key]),mean));int difference=Difference(expected[key],pixels);if(difference>maximumParity){maximumParity=difference;maximumDistance=distance;}}
                        }
                        Require(maximumDrift<=.025,"Grass average color shifted across detail fade at "+location+" by "+maximumDrift);
                        Require(maximumMeanParity<=1.0/255,"CPU/GPU material average identity differs at "+location);
                        if(maximumParity>2)
                        {
                            var nativeNormals=cpu.SurfaceGetArrays(0)[(int)Mesh.ArrayType.Normal].AsVector3Array();
                            var nativePage=TerrainGpuGridPage.Create(initial.Products with{Normals=nativeNormals},page.Rows);
                            using var nativeImage=Image.CreateFromData(page.Rows,page.Rows*page.Bands,false,Image.Format.Rgbaf,nativePage.Bytes);
                            using var nativeTexture=ImageTexture.CreateFromImage(nativeImage);
                            material.SetShaderParameter("terrain_grid_payload",nativeTexture);
                            var nativePixels=await Render(3,Distances[maximumDistance]);
                            material.SetShaderParameter("terrain_grid_payload",pageTexture);
                            int nativeDifference=Difference(expected[(quality,maximumDistance,3)],nativePixels);
                            float normalDelta=nativeNormals.Select((n,i)=>n.DistanceTo(initial.Products.Normals[i])).Max();
                            // ArrayMesh stores octahedral UNORM16 normals while
                            // the grid texture preserves float32. Require an
                            // exact normalized-representation control rather
                            // than granting arbitrary pixel-error tolerance.
                            Require(normalDelta<.0002&&nativeDifference<=2,"CPU/GPU difference is not explained by native normal representation");
                            records.Add(new D{["kind"]="native-normal-quantization-probe",["position"]=location,
                                ["float_normal_maximum_difference"]=maximumParity,
                                ["native_normal_maximum_difference"]=nativeDifference,
                                ["maximum_normal_decode_delta"]=normalDelta});
                        }
                        records.Add(new D{["kind"]="distance-sweep",["position"]=location,["path"]=path==0?"CPU":"GPU",
                            ["quality"]=quality,["distances"]=Distances,["maximum_average_color_drift"]=maximumDrift,["maximum_cpu_gpu_mean_difference"]=maximumMeanParity,["maximum_cpu_gpu_byte_difference"]=maximumParity});
                    }
                    foreach(int debug in new[]{0,1,4,8})
                    {
                        var close=await Render(debug,30);var far=await Render(debug,300);
                        int change=Difference(close,far);
                        if(debug is 1 or 4)Require(change<=2,"Geometry/material classification moved with camera distance");
                        if(debug==0)Require(ColorDifference(Mean(close),Mean(far))<=.025,
                            "Normal-detail fading introduced a large average lighting transition");
                        records.Add(new D{["kind"]="separate-output",["position"]=location,["path"]=path==0?"CPU":"GPU",
                            ["debug_view"]=debug,["near_far_maximum_byte_difference"]=change,
                            ["near_mean"]=Mean(close),["far_mean"]=Mean(far)});
                    }
                }
                // The renderer consumes actual near/middle/distant generated
                // geometry, rather than a fabricated plane for LOD evidence.
                material.SetShaderParameter("terrain_grid_enabled",false);
                var initialOutputs=new Dictionary<int,byte[]>();
                for(int level=0;level<3;level++)
                {
                    var data=levels[level];
                    if(level==2)
                    {
                        var unfiltered=new TerrainRingMeshGeometry(topology,false).Build(builder,data.Patch,32,shared:shared,surfaceOnly:true);
                        Require(data.Products!.Surface.SequenceEqual(unfiltered.Products!.Surface)&&
                            data.Products.Uv.SequenceEqual(unfiltered.Products.Uv),
                            "Distant visual height filtering altered canonical material slope/curvature");
                        records.Add(new D{["kind"]="height-filter-control-isolation",["position"]=location,
                            ["maximum_visual_height_difference"]=data.Products.Vertices.Select((v,i)=>Math.Abs(v.Y-unfiltered.Products.Vertices[i].Y)).Max(),
                            ["maximum_visual_normal_difference"]=data.Products.Normals.Select((n,i)=>n.DistanceTo(unfiltered.Products.Normals[i])).Max(),
                            ["material_controls_identical"]=true});
                    }
                    using var mesh=new ArrayMesh();mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,data.Arrays,flags:TerrainGpuGrids.ControlFlags);
                    instance.Mesh=mesh;instance.Position=new Vector3((float)data.Patch.OriginX,0,(float)data.Patch.OriginZ);
                    material.SetShaderParameter("chunk_size_metres",(float)data.Patch.Size);
                    RenderingServer.InstanceSetCustomAabb(instance.GetInstance(),mesh.GetAabb().Grow(.1f));
                    var record=new D{["kind"]="ring-output",["position"]=location,["ring_level"]=level};
                    foreach(int debug in new[]{3,1,4,8})
                    {
                        byte[] pixels=await Render(debug,300);record["debug_"+debug]=Mean(pixels);
                        if(level==0)initialOutputs[debug]=pixels;
                        var matched=MatchedMeans(initialOutputs[debug],pixels);
                        Require(matched.Count>=512,"Too little spatially matched ground for a ring material comparison");
                        record["matched_debug_"+debug]=matched.Second;
                        record["matched_debug_"+debug+"_near"]=matched.First;
                        record["matched_debug_"+debug+"_drift"]=ColorDifference(matched.First,matched.Second);
                        record["matched_pixels"]=matched.Count;
                    }
                    records.Add(record);instance.Mesh=null;
                }
                // Re-render the same actual near surface and material controls
                // with lighting normals interpolated from each real ring. This
                // isolates the cause of a material switch from the legitimate
                // spatial approximation of the coarser mesh itself.
                byte[]? shapeReference=null,legacyReference=null;int shapeMaximum=0,legacyMaximum=0;
                for(int level=0;level<3;level++)
                for(int legacy=0;legacy<2;legacy++)
                {
                    var products=initial.Products! with{Normals=ProjectNormals(initial,levels[level])};
                    if(legacy==1)products=products with{Surface=products.Surface.Select(value=>
                        new Vector2(value.X,TerrainMaterialShape.Decode(value.Y).Drainage)).ToArray()};
                    using var mesh=new ArrayMesh();mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,
                        products.ToArrays(initial.Topology),flags:TerrainGpuGrids.ControlFlags);
                    instance.Mesh=mesh;instance.Position=new Vector3((float)initial.Patch.OriginX,0,(float)initial.Patch.OriginZ);
                    material.SetShaderParameter("chunk_size_metres",(float)initial.Patch.Size);
                    RenderingServer.InstanceSetCustomAabb(instance.GetInstance(),mesh.GetAabb().Grow(.1f));
                    var pixels=await Render(1,300);
                    if(legacy==0){shapeReference??=pixels;shapeMaximum=Math.Max(shapeMaximum,Difference(shapeReference,pixels));}
                    else{legacyReference??=pixels;legacyMaximum=Math.Max(legacyMaximum,Difference(legacyReference,pixels));}
                    instance.Mesh=null;
                }
                Require(shapeMaximum<=2,"LOD lighting normals changed the fixed canonical material classification at "+location);
                records.Add(new D{["kind"]="material-shape-isolation",["position"]=location,
                    ["maximum_lod_normal_classification_difference"]=shapeMaximum,
                    ["legacy_geometric_normal_difference"]=legacyMaximum,
                    ["scope"]="Same generated near positions, curvature and material channels; only actual ring lighting normals differ. The coarser world lattice remains a spatial approximation, not an identical fine material field."});
                GD.Print("Production material location completed: "+location);

                async Task<byte[]> Render(int debug,float distance)
                {
                    material.SetShaderParameter("debug_view",debug);
                    camera.Position=target+Vector3.Up*distance;camera.LookAt(target,Vector3.Back);
                    await Frames(2);
                    using var image=viewport.GetTexture().GetImage();
                    Require(image is not null&&!image.IsEmpty(),"Production terrain rendered no readback");
                    image!.Convert(Image.Format.Rgba8);var pixels=image.GetData();
                    Require(pixels.Length==64*64*4&&pixels.Where((_,i)=>i%4<3).Any(b=>b>8),"Production terrain image was empty");
                    return pixels;
                }
            }
            Require(records.OfType<Variant>().Any(value=>value.AsGodotDictionary().TryGetValue("legacy_geometric_normal_difference",out var difference)&&difference.AsInt32()>2),
                "The real-location negative control did not expose geometric-normal-driven material drift");
        }
        finally{viewport.Free();grids.Clear();}

        TerrainRingMeshGeometry.Data Build(Vector2 at,int level)
        {
            double size=TerrainRingResidency.Size(level);
            var patch=new TerrainRingLayout.Patch(new Vector3I((int)Math.Floor(at.X/size),(int)Math.Floor(at.Y/size),level),size,TerrainRingLayout.Mask.None);
            return geometry.Build(builder,patch,32,shared:shared,surfaceOnly:true);
        }
    }

    private async Task Frames(int count)
    {for(int frame=0;frame<count;frame++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);}
    private static Color Mean(byte[] values)
    {
        double r=0,g=0,b=0;int count=0;
        // Ignore the border where a location lies close to a tile edge.
        int width=(int)Math.Sqrt(values.Length/4);
        for(int y=width/4;y<width*3/4;y++)for(int x=width/4;x<width*3/4;x++)
        {int at=(y*width+x)*4;r+=values[at];g+=values[at+1];b+=values[at+2];count++;}
        return new Color((float)(r/count/255),(float)(g/count/255),(float)(b/count/255));
    }
    private static double ColorDifference(Color a,Color b)=>Math.Max(Math.Abs(a.R-b.R),Math.Max(Math.Abs(a.G-b.G),Math.Abs(a.B-b.B)));
    private static int Difference(byte[] a,byte[] b)
    {int maximum=0;for(int i=0;i<a.Length;i++)if(i%4<3)maximum=Math.Max(maximum,Math.Abs(a[i]-b[i]));return maximum;}

    private static (Color First,Color Second,int Count) MatchedMeans(byte[] a,byte[] b)
    {
        double[] first=new double[3],second=new double[3];int count=0,width=(int)Math.Sqrt(a.Length/4);
        for(int y=width/4;y<width*3/4;y++)for(int x=width/4;x<width*3/4;x++)
        {
            int index=(y*width+x)*4;
            if(a[index]+a[index+1]+a[index+2]<=8||b[index]+b[index+1]+b[index+2]<=8)continue;
            for(int c=0;c<3;c++){first[c]+=a[index+c];second[c]+=b[index+c];}count++;
        }
        float scale=1f/Math.Max(1,count)/255;
        return(new Color((float)first[0]*scale,(float)first[1]*scale,(float)first[2]*scale),
            new Color((float)second[0]*scale,(float)second[1]*scale,(float)second[2]*scale),count);
    }

    private static Vector3[] ProjectNormals(TerrainRingMeshGeometry.Data target,TerrainRingMeshGeometry.Data source)
    {
        var axis=source.Topology.Axis.ToArray();int row=axis.Length;
        var result=new Vector3[target.Products!.Vertices.Length];var normals=source.Products!.Normals;
        for(int i=0;i<result.Length;i++)
        {
            var v=target.Products.Vertices[i];
            double x=(target.Patch.OriginX+v.X-source.Patch.OriginX)/source.Patch.Size*source.Topology.Denominator;
            double z=(target.Patch.OriginZ+v.Z-source.Patch.OriginZ)/source.Patch.Size*source.Topology.Denominator;
            int ix=Segment(x),iz=Segment(z);float tx=(float)Math.Clamp((x-axis[ix])/(axis[ix+1]-axis[ix]),0,1),
                tz=(float)Math.Clamp((z-axis[iz])/(axis[iz+1]-axis[iz]),0,1);
            int a=iz*row+ix;
            result[i]=normals[a].Lerp(normals[a+1],tx).Lerp(normals[a+row].Lerp(normals[a+row+1],tx),tz).Normalized();
        }
        return result;
        int Segment(double value){int next=Array.FindIndex(axis,k=>k>value);return next<0?axis.Length-2:Math.Max(0,next-1);}
    }
}
