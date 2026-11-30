using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using PredatorIsle.Caves;
using PredatorIsle.Terrain;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

/// <summary>Contract checks for geological surface weathering. Kind 7 keeps
/// the complete natural volume/rock/depth contract; only the closed cave's
/// minimum roof is replaced by the explicitly configured opening cover.</summary>
internal static class CaveSurfaceOpeningFieldChecks
{
    internal static D Measurements {get;private set;}=new();
    private static readonly CaveErosionPlan.CrossSection Section=new(
        new Vector3(.1f,1,.17f).Normalized(),new Vector3(1,.07f,-.13f).Normalized(),
        new Vector4(.86f,.58f,.72f,1.05f),new Vector2(.5f,1));

    internal static void Run(Action<bool,string> require)
    {
        Measurements=new D{
            ["roof_and_retention"]=CheckRoofAndRetention(require),
            ["stratigraphic_failure_and_abutments"]=CheckStratigraphicFailure(require),
            ["index_and_sign_proofs"]=CheckIndexAndProofs(require),
            ["compiled_and_persistent_geometry"]=CheckCompilation(require),
            ["depth_and_basal_material"]=CheckDepth(require),
            ["surface_mesh_and_collision_source"]=CheckSurfaceMesh(require)};
        GD.Print("Geological surface-opening contract: "+Json.Stringify(Measurements));
    }

    private static CaveField Body(int kind=7,double cover=0,double maximumDepth=-1000)
    {
        var f=new CaveField{height=Callable.From<double,double,double>((x,z)=>120),
            maximum_depth=maximumDepth,minimum_roof=24,opening_rock_cover=cover};
        f.GeologicalSeed=CaveGeologicalSurface.FoldSeed(73921);
        if(!f.append_feature(new Vector3(-60,100,-8),new Vector3(72,100,12),new Vector2(56,48),kind,8))
            throw new InvalidOperationException("Surface-opening fixture exceeded field bounds");
        return f;
    }

    private static CaveField Copy(CaveField source)
    {
        var f=new CaveField{height=source.height,maximum_depth=source.maximum_depth,
            minimum_roof=source.minimum_roof,opening_rock_cover=source.opening_rock_cover};
        f.AdoptGeometry(source.ShareGeometry(),source.height);return f;
    }

    private static D CheckRoofAndRetention(Action<bool,string> require)
    {
        using var weather=Body();using var closed=Body(4);using var covered=Body(7,6);
        int roofAir=0,deepEquality=0,coverRock=0;
        for(int z=-32;z<=32;z+=4)for(int x=-40;x<=56;x+=4)for(int y=52;y<=126;y+=2)
        {
            var p=new Vector3(x,y,z);double w=weather.sample(p),c=closed.sample(p),v=covered.sample(p);
            require(double.IsFinite(w)&&double.IsFinite(c)&&double.IsFinite(v),"Surface weathering returned a non-finite scalar");
            if(y<=120-24-CaveField.Far){require(w==c,"Surface weathering altered the natural volume below the inactive roof constraint");deepEquality++;}
            if(y>96)require(c>=0,"Ordinary geological body bypassed its minimum roof");
            if(y>96&&y<120&&w<-.2){require(c>.2,"Weathered opening witness did not distinguish the closed roof");roofAir++;}
            if(y>114){require(v>=0,"Geological weathering bypassed explicit opening rock cover");coverRock++;}
        }
        require(roofAir>100&&deepEquality>100&&coverRock>100,"Roof/cover fixture did not exercise a measurable opening and buried body");
        using var rock=Copy(weather);using var support=Copy(weather);
        require(rock.append_feature(new Vector3(12,60,2),new Vector3(12,145,2),new Vector2(11,13),5,8),
            "Surface-opening remnant fixture rejected");
        require(support.append_feature(new Vector3(-40,82,0),new Vector3(50,82,0),new Vector2(4,8),6,0),
            "Surface-opening finite support fixture rejected");
        int retained=0,supported=0,outside=0;
        for(int z=-20;z<=24;z+=2)for(int x=-12;x<=36;x+=2)for(int y=68;y<=124;y+=2)
        {
            var p=new Vector3(x,y,z);
            if(weather.sample(p)<-.2&&rock.sample(p)>.2)retained++;
        }
        for(int x=-32;x<=-16;x+=2)
        {
            var p=new Vector3(x,82,0);
            require(weather.sample(p-Vector3.Up*.3f)<0,"Support fixture does not intersect an existing geological void");
            require(support.sample(p-Vector3.Up*.3f)>0,"Surface weathering undercut a protected floor");
            require(support.sample(p+Vector3.Up*.3f)<0&&support.sample(p+Vector3.Up*3)<0,
                "Surface weathering protected floor lost walking/head clearance");supported++;
            var side=p+Vector3.Back*16;
            require(weather.sample(side)<0&&support.sample(side)<0,"Protected support flattened surrounding weathered geology");outside++;
        }
        require(retained>100&&supported>0&&outside>0,"Weathering fixture did not retain actual rock and narrow supported floor");
        require(!weather.append_feature(Vector3.Zero,Vector3.Zero,Vector2.One,7,0),"Legacy style accepted geological surface weathering");
        require(!weather.append_feature(Vector3.Zero,Vector3.Zero,Vector2.One,8,8),"Unknown cave feature kind accepted");
        return new D{["roof_exempt_air_samples"]=roofAir,["buried_exact_samples"]=deepEquality,
            ["opening_cover_samples"]=coverRock,["retained_rock_samples"]=retained,
            ["supported_floor_samples"]=supported,["unchanged_surrounding_air_samples"]=outside};
    }

    private static CaveField Mixed(Action<bool,string> require)
    {
        var f=new CaveField{height=Callable.From<double,double,double>((x,z)=>120),
            maximum_depth=-1000,minimum_roof=24,opening_rock_cover=0};
        f.GeologicalSeed=CaveGeologicalSurface.FoldSeed(-73921);
        require(f.append_feature(new Vector3(-60,104,-12),new Vector3(80,116,36),new Vector2(96,80),7,13),"Broad surface opening rejected");
        require(f.SetGeologicalSection(0,Section),"Surface opening lost asymmetric material/aperture constraints");
        require(f.append_feature(new Vector3(-48,91,-32),new Vector3(64,110,50),new Vector2(60,58),7,8),"Overlapping surface opening rejected");
        require(f.append_feature(new Vector3(-72,30,12),new Vector3(100,48,20),new Vector2(62,52),4,8),"Buried geological fixture rejected");
        require(f.append_feature(new Vector3(10,5,10),new Vector3(22,185,24),new Vector2(13,16),5,8),"Surface-opening remnant rejected");
        require(f.append_feature(new Vector3(-50,48,-8),new Vector3(75,56,-8),new Vector2(4,8),6,0),"Surface-opening support rejected");
        // Both highly oblate and vertical volumes exercise anisotropic
        // positive-band padding, including spatial bins beyond the envelope.
        require(f.append_feature(new Vector3(-96,2,70),new Vector3(-96,148,70),new Vector2(12,80),7,8),"Vertical weathered fissure rejected");
        require(f.append_feature(new Vector3(-40,-24,-72),new Vector3(112,-24,-72),new Vector2(105,9),7,8),"Oblate weathered bed rejected");
        return f;
    }

    private static D CheckStratigraphicFailure(Action<bool,string> require)
    {
        using var intact=new CaveField{height=Callable.From<double,double,double>((x,z)=>120),
            maximum_depth=-1000,minimum_roof=24,opening_rock_cover=0,StratigraphyEnabled=true};
        intact.GeologicalSeed=CaveGeologicalSurface.FoldSeed(73921);
        require(intact.append_feature(new Vector3(-70,76,-10),new Vector3(90,76,28),new Vector2(115,105),4,8),
            "Stratified parent body rejected");
        using var failed=Copy(intact);
        require(failed.append_feature(new Vector3(8,92,8),new Vector3(45,105,24),new Vector2(42,40),7,8),
            "Weathered stratigraphic failure rejected");
        using var abutment=Copy(failed);
        require(abutment.append_feature(new Vector3(-8,40,-8),new Vector3(20,160,15),new Vector2(11,15),5,8),
            "Weathered stratigraphic abutment rejected");
        int intactBeds=0,failedBeds=0,retainedAbutments=0,unchangedOutside=0,certified=0;
        for(int z=-60;z<=72;z+=4)for(int x=-64;x<=100;x+=4)for(int y=16;y<=116;y+=4)
        {
            var p=new Vector3(x,y,z);double before=intact.sample(p),after=failed.sample(p),rock=abutment.sample(p);
            if(CaveStratigraphy.RetainedDistance(p,intact.GeologicalSeed)>.3)
            {
                require(before>0,"Intact natural formation ignored a resistant world bed");intactBeds++;
                if(after<-.2)failedBeds++;
            }
            if(after<-.2&&rock>.2)retainedAbutments++;
            if(failed.evaluate(p,new[]{1})>=CaveField.Far)
            {require(after==before,"Local surface failure removed a world bed outside its actual weathered volume");unchangedOutside++;}
            var sign=CaveFieldEvaluation.CertifySign(abutment,p,120);
            require(!sign.HasValue||sign.Value==(rock<0),"Weathered stratigraphic sign proof disagreed with retained abutments");
            if(sign.HasValue)certified++;
        }
        require(intactBeds>100&&failedBeds>20&&retainedAbutments>20&&unchangedOutside>100,
            "Stratigraphic failure fixture did not exercise localized failed beds and retained rock abutments");
        require(certified>100,"Stratigraphic failure made every sign proof uncertain");
        return new D{["intact_bed_samples"]=intactBeds,["failed_bed_air_samples"]=failedBeds,
            ["retained_abutment_samples"]=retainedAbutments,["unchanged_outside_samples"]=unchangedOutside,
            ["certified_samples"]=certified};
    }

    private static D CheckIndexAndProofs(Action<bool,string> require)
    {
        using var f=Mixed(require);
        using var reversed=new CaveField{height=f.height,maximum_depth=f.maximum_depth,minimum_roof=f.minimum_roof,opening_rock_cover=f.opening_rock_cover};
        reversed.GeologicalSeed=f.GeologicalSeed;
        for(int i=f.Begins.Count-1;i>=0;i--)
        {
            require(reversed.append_feature(f.Begins[i],f.Ends[i],f.Dimensions[i],f.Kinds[i],f.Styles[i]),"Reverse surface-opening compilation rejected");
            if(f.Kinds[i] is 4 or 5 or 7)
                require(reversed.SetGeologicalSection(reversed.Begins.Count-1,f.GeologicalSections[i]),"Reverse surface opening lost its material section");
        }
        var all=Enumerable.Range(0,f.Begins.Count).ToArray();var backwards=all.Reverse().ToArray();
        int sampled=0,certified=0,airProof=0,rockProof=0,nearBand=0;
        for(int i=0;i<28000;i++)
        {
            float Unit(int salt)=>(float)((CaveGeometryMetrics.Rank(i,salt,73921,1707)>>11)*(1.0/(1UL<<53)));
            var p=new Vector3(-224+Unit(1)*448,-140+Unit(2)*400,-200+Unit(3)*400);
            if(i>=14000){int axis=i%3;p[axis]=MathF.Round(p[axis]/16)*16+(i%2==0?.001f:-.001f);}
            double v=f.sample(p),full=f.evaluate(p,all);sampled++;
            require(double.IsFinite(v)&&v<=CaveField.Far,"Surface opening returned an invalid field value");
            require(v==full,"Surface-opening spatial index omitted a warped/anisotropic/fillet contributor at "+p);
            require(v==f.SampleWithController(p,out _),"Surface-opening controller telemetry changed geometry");
            require(full==f.evaluate(p,backwards)&&full==reversed.sample(p),"Surface-opening geometry depends on feature order");
            if(v<CaveField.Far){require(f.HasChunk((Vector3I)(p/64).Floor()),"Weathered geometry escaped its chunk index");nearBand++;}
            bool? sign=CaveFieldEvaluation.CertifySign(f,p,120);
            require(!sign.HasValue||sign.Value==(v<0),"Surface-opening sign proof disagreed with canonical geometry at "+p);
            if(sign.HasValue){certified++;if(sign.Value)airProof++;else rockProof++;}
        }
        require(nearBand>1000,"Surface-opening index fixture sampled too little actual geometry");
        require(certified>sampled/8&&airProof>100&&rockProof>100,
            "Surface-opening interval proofs made no useful air/rock contribution; unconditional CPU fallback is not a passing result");
        require(!CaveField.FitsSpatialIndex(new Vector3(-1e8f,0,0),new Vector3(1e8f,0,0),Vector2.One,7,8),
            "Unbounded weathered body entered the sparse index");
        require(!f.append_feature(Vector3.Inf,Vector3.Zero,Vector2.One,7,8),"Non-finite surface opening entered the field");
        return new D{["samples"]=sampled,["exact_index_and_order_samples"]=sampled,["within_positive_band"]=nearBand,
            ["certified_signs"]=certified,["certified_air"]=airProof,["certified_rock"]=rockProof};
    }

    private static D CheckCompilation(Action<bool,string> require)
    {
        var body=new D{["a"]=new Vector3(-40,86,-12),["b"]=new Vector3(88,115,46),["radius"]=58f,["height"]=45f,["kind"]=7,
            ["section_bed"]=Section.BedNormal,["section_fault"]=Section.FaultNormal,["section_limits"]=Section.Limits,["section_aperture"]=Section.Aperture};
        var region=new D{["id"]=Vector2I.Zero,["valid"]=true,["geology_first"]=true,["geological_seed"]=-73921L,
            ["geological_stratigraphy"]=true,
            ["nodes"]=new A(),["edges"]=new A(),["geological_volumes"]=new A{body},["geological_remnants"]=new A{
                new D{["a"]=new Vector3(12,54,10),["b"]=new Vector3(19,142,16),["radius"]=9f,["height"]=11f}}};
        var surface=Callable.From<double,double,double>((x,z)=>120);
        using var original=new CaveField{maximum_depth=-1000,minimum_roof=24,opening_rock_cover=0};
        using var persistent=new CaveField{maximum_depth=-1000,minimum_roof=24,opening_rock_cover=0};
        require(original.compile(new A{region},surface),"Surface-opening region failed compilation");
        var stored=GD.BytesToVar(GD.VarToBytes(region)).AsGodotDictionary();
        require(persistent.compile(new A{stored},surface),"Persisted surface-opening region failed compilation");
        require(original.Kinds.SequenceEqual(new byte[]{7,5})&&original.Styles.All(x=>x>=8),"Compiled weathered/retained primitive kinds or styles changed");
        require(original._Get("kinds").AsByteArray().AsSpan().SequenceEqual(original.Kinds.ToArray()),"Packed cave feature kinds lost surface weathering");
        require(original._Get("arch_height").AsFloat64Array().AsSpan().SequenceEqual(original.ArchHeight.ToArray()),"Packed volumetric heights use the old passage scale");
        require(original.ArchHeight[0]==45&&original.ArchCenter[0]==0&&original.ArchScale[0]==45,
            "Surface opening compiled as an arched route instead of a three-dimensional volume");
        using var shared=Copy(original);
        require(original.StratigraphyEnabled&&persistent.StratigraphyEnabled&&shared.StratigraphyEnabled,
            "Persistent or cached weathered geometry lost its world stratigraphy flag");
        var originalSection=original.GeologicalSections[0];var packedBefore=original._Get("kinds").AsByteArray();
        int samples=0;
        for(int i=0;i<1800;i++)
        {
            var p=new Vector3(-80+(i%43)*5,30+(i%37)*4,-56+(i%29)*5);
            require(original.sample(p)==persistent.sample(p)&&original.sample(p)==shared.sample(p),
                "Persistent or cached weathered geometry changed canonical samples");samples++;
        }
        require(shared.SetGeologicalSection(0,new CaveErosionPlan.CrossSection(Vector3.Up,Vector3.Right,Vector4.One)),
            "Shared weathered section failed copy-on-write mutation");
        require(original.GeologicalSections[0]==originalSection&&shared.GeologicalSections[0]!=originalSection,
            "Changing a cached surface-opening section mutated its source");
        require(shared.append_feature(new Vector3(400,100,400),new Vector3(410,110,400),new Vector2(16,16),7,8),
            "Detached weathered field rejected a bounded addition");
        require(original.Begins.Count==2&&shared.Begins.Count==3&&original._Get("kinds").AsByteArray().AsSpan().SequenceEqual(packedBefore),
            "Copy-on-write changed original geometry or packed snapshots");
        var legacy=region.Duplicate(true);legacy["geology_first"]=false;
        require(!persistent.compile(new A{legacy},surface)&&persistent.Begins.Count==0,"Non-geological persisted data silently enabled roof-exempt weathering");
        var obsolete=region.Duplicate(true);obsolete["geological_stratigraphy"]=false;
        require(!persistent.compile(new A{region,obsolete},surface)&&persistent.Begins.Count==0,
            "Mixing old and stratified region caches produced discovery-order-dependent weathered geometry");
        require(!persistent.compile(new A{obsolete,region},surface)&&persistent.Begins.Count==0,
            "Reversed cache discovery silently disabled world stratigraphy");
        return new D{["roundtrip_and_cache_samples"]=samples,["compiled_kinds"]=new A{7,5},
            ["copy_on_write_verified"]=true,["mixed_material_generations_rejected_both_orders"]=true};
    }

    private static D CheckDepth(Action<bool,string> require)
    {
        int absoluteRock=0,relativeRock=0,basalRock=0,basalAir=0;
        using var absolute=new CaveField{height=Callable.From<double,double,double>((x,z)=>120),
            maximum_depth=-1000,minimum_roof=24,opening_rock_cover=0};
        absolute.GeologicalSeed=CaveGeologicalSurface.FoldSeed(209475);
        require(absolute.append_feature(new Vector3(-100,-990,0),new Vector3(100,-990,0),new Vector2(100,60),7,8),
            "Deep weathered contract fixture rejected");
        using var relative=new CaveField{height=absolute.height,maximum_depth=70,minimum_roof=24,opening_rock_cover=0};
        relative.GeologicalSeed=absolute.GeologicalSeed;
        require(relative.append_feature(new Vector3(-70,50,0),new Vector3(70,50,0),new Vector2(60,50),7,8),
            "Relative-depth weathered contract fixture rejected");
        for(int z=-60;z<=60;z+=6)for(int x=-80;x<=80;x+=4)
        {
            var basePoint=new Vector3(x,-1000,z);float bed=CaveGeologicalSurface.BasalThickness(basePoint,-1000,absolute.GeologicalSeed);
            foreach(float offset in new[]{-.2f,0,.2f,1,4,9,18,22})
            {
                var p=basePoint+Vector3.Up*offset;double v=absolute.sample(p);
                require(v==absolute.evaluate(p,new[]{0}),"Deep weathered index omitted basal rock");
                var sign=CaveFieldEvaluation.CertifySign(absolute,p,120);
                require(!sign.HasValue||sign.Value==(v<0),"Deep weathered sign proof bypassed basal material");
                if(offset<0){require(v>=0,"Surface opening bypassed absolute depth");absoluteRock++;}
                if(offset>0&&offset<bed-.15f){require(v>0,"Surface opening dissolved impermeable basal material");basalRock++;}
                if(offset>bed+.15f&&offset<18&&v<0)basalAir++;
            }
            var r=new Vector3(x,49.8f,z);
            require(relative.sample(r)>=0,"Surface opening bypassed relative depth below terrain");relativeRock++;
        }
        require(absoluteRock>100&&relativeRock>100&&basalRock>100&&basalAir>100,
            "Weathered depth fixture did not exercise real air, retained basal rock and both depth boundaries");
        return new D{["absolute_floor_samples"]=absoluteRock,["relative_floor_samples"]=relativeRock,
            ["retained_basal_samples"]=basalRock,["air_above_basal_samples"]=basalAir};
    }

    private static PortalCaveField SurfaceFixture(Action<bool,string> require)
    {
        var f=new PortalCaveField{height=Callable.From<double,double,double>((x,z)=>56),
            top_height=Callable.From<double,double,double>((x,z)=>56),maximum_depth=-1000,
            minimum_roof=18,opening_rock_cover=0,include_surface_air=true,RoundEntrance=true};
        f.GeologicalSeed=CaveGeologicalSurface.FoldSeed(73921);
        require(f.append_feature(new Vector3(28,40,30),new Vector3(80,44,34),new Vector2(25,24),7,8),"Surface mesh weathered body rejected");
        var columns=new D{[Vector2I.Zero]=true,[new Vector2I(1,0)]=true};
        require(f.measure_surface(columns),"Weathered surface-column bounds were not measured");
        return f;
    }

    private static D CheckSurfaceMesh(Action<bool,string> require)
    {
        using var f=SurfaceFixture(require);using var left=new PortalCaveMesher{SmoothSurface=true,capture_boundary_values=true};
        using var right=new PortalCaveMesher{SmoothSurface=true,capture_boundary_values=true};
        using var a=left.build(f,Vector3I.Zero,2);using var b=right.build(f,Vector3I.Right,2);
        require(a.Count>0&&b.Count>0,"Weathered surface-column mesh was empty");
        var first=CaveMeshIntegrityChecks.Inspect(f,a,Vector3.Zero,require);
        var second=CaveMeshIntegrityChecks.Inspect(f,b,Vector3.Right*64,require);
        var av=a[(int)Mesh.ArrayType.Vertex].AsVector3Array();var bv=b[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        var ac=av.Where(p=>p.X==64).ToHashSet();var bc=bv.Where(p=>p.X==0).Select(p=>p+Vector3.Right*64).ToHashSet();
        require(ac.Count>0&&ac.SetEquals(bc),"Weathered surface-column meshes disagree on their exact shared edge");
        require(left.boundary_values[1].AsFloat32Array().AsSpan().SequenceEqual(right.boundary_values[0].AsFloat32Array()),
            "Weathered neighbouring surface columns have different canonical boundary samples");
        require(f.HasSurfaceColumn(Vector2I.Zero)&&f.HasSurfaceColumn(new Vector2I(1,0))&&f.HasChunk(Vector3I.Zero),
            "Weathered surface coverage was omitted from streaming bounds");
        using var collision=new CaveTraversalMeshChecks.TriangleCache(f,true);
        int openRays=0,solidRays=0;
        for(int z=8;z<=56;z+=4)for(int x=8;x<=120;x+=4)
        {
            var below=new Vector3(x,53,z);var above=new Vector3(x,60,z);
            // A continuous canonical air column is independently established
            // before asserting there is no collision lid over the opening.
            bool open=true;for(float y=53;y<=60;y+=.5f)open&=f.sample(new Vector3(x,y,z))<-.4;
            if(open)
            {
                require(!collision.Raycast(below,above,out _),"Weathered daylight opening has a collision lid");openRays++;
            }
            else if(f.cave_sample(new Vector3(x,56,z))>=CaveField.Far&&f.sample(below)>1)
            {
                require(collision.Raycast(above,below,out float distance)&&Math.Abs(distance-4)<.01,
                    "Terrain beside the weathered opening lost its matching surface collision");solidRays++;
            }
        }
        require(openRays>10&&solidRays>10,"Surface mesh fixture did not exercise both open daylight and retained terrain collision");
        require(collision.PeakCount<=16,"Weathered collision verification grew an unbounded chunk cache");
        return new D{["left_chunk"]=first,["right_chunk"]=second,["shared_vertices"]=ac.Count,
            ["daylight_collision_rays"]=openRays,["retained_terrain_collision_rays"]=solidRays,
            ["peak_collision_cache_chunks"]=collision.PeakCount,
            ["scope"]="Actual production 2 m mesh and collision-source triangles; two measured surface columns. Live physics publication and actual world entrance placement are separate checks."};
    }

    internal static async Task<D> RunGpu(TerrainBiomeNoiseGpu gpu,Action<bool,string> require)
    {
        var cases=new A();
        for(int index=0;index<4;index++)
        {
            var key=new Vector3I(-2,0,1);var origin=(Vector3)key*64;bool portal=index is 1 or 3;
            using var f=new PortalCaveField{height=Callable.From<double,double,double>((x,z)=>56),
                top_height=Callable.From<double,double,double>((x,z)=>56),maximum_depth=-1000,minimum_roof=24,
                opening_rock_cover=index==2?6:0,include_surface_air=portal,RoundEntrance=portal,StratigraphyEnabled=index==3};
            f.GeologicalSeed=CaveGeologicalSurface.FoldSeed(-73921);
            require(f.append_feature(origin+new Vector3(0,40,14),origin+new Vector3(64,46,46),index==3?new Vector2(22,20):new Vector2(50,42),7,13),"GPU weathered volume rejected");
            require(f.SetGeologicalSection(0,Section),"GPU weathered material profile rejected");
            require(f.append_feature(origin+new Vector3(5,30,48),origin+new Vector3(59,42,17),index==3?new Vector2(20,18):new Vector2(34,30),7,8),"GPU overlapping weathered volume rejected");
            require(f.append_feature(origin+new Vector3(12,10,7),origin+new Vector3(50,20,50),index==3?new Vector2(50,40):new Vector2(30,22),4,8),"GPU closed geological volume rejected");
            require(f.append_feature(origin+new Vector3(27,0,30),origin+new Vector3(33,68,34),new Vector2(7,9),5,8),"GPU weathered remnant rejected");
            require(f.append_feature(origin+new Vector3(5,14,18),origin+new Vector3(59,18,18),new Vector2(4,8),6,0),"GPU weathered support rejected");
            if(portal)require(f.measure_surface(new D{[new Vector2I(key.X,key.Z)]=true}),"GPU weathered surface bounds rejected");
            using var cpu=new CaveMesher{SmoothSurface=true,capture_boundary_values=true};
            using var candidate=new CaveMesher{SmoothSurface=true,capture_boundary_values=true,GpuLattice=gpu};
            using var expected=cpu.build(f,key,2);
            using var actual=await Task.Run(()=>candidate.build(f,key,2));
            require(candidate.GpuTopologyCubes==32*32*32,"Weathered lattice did not consume actual GPU topology: "+candidate.GpuFallbackReason+" "+gpu.LastFailure);
            require(candidate.GpuLatticeSamples>0&&candidate.GpuLatticeExactSamples<candidate.GpuLatticeSamples,
                "Weathered GPU fixture used unconditional CPU fallback");
            require(GD.VarToBytes(expected).AsSpan().SequenceEqual(GD.VarToBytes(actual)),"Weathered GPU packing/topology changed exact production mesh arrays");
            require(GD.VarToBytes(cpu.boundary_values).AsSpan().SequenceEqual(GD.VarToBytes(candidate.boundary_values)),
                "Weathered GPU packing changed exact boundary values");
            cases.Add(new D{["case"]=index,["surface_air"]=portal,["opening_cover"]=f.opening_rock_cover,["stratigraphy"]=f.StratigraphyEnabled,
                ["gpu_samples"]=candidate.GpuLatticeSamples,["cpu_exact_samples"]=candidate.GpuLatticeExactSamples,
                ["gpu_topology_cubes"]=candidate.GpuTopologyCubes});
        }
        return new D{["cases"]=cases,["scope"]="Real GPU six-row primitive packing, interval proof consumption and byte-exact CPU mesh/frontier parity; 2 m lattice, overlapping weathering, retained rock, protected supports and portal cover."};
    }
}
