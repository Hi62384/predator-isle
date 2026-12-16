using Godot;
using System;
using System.Collections.Generic;
using A = Godot.Collections.Array;
using D = Godot.Collections.Dictionary;
using static PredatorIsle.Caves.CaveField;

namespace PredatorIsle.Caves;

internal static class CaveFieldCompiler
{
    // Gradually widen and lift one side of a buried reach. Skipping the
    // near-surface stations keeps galleries from becoming accidental mouths.
    private static bool AddGallery(CaveField f, D edge, Vector3 a,Vector3 b,Vector2 size,
        float swell,double phase,int style,double station,double length)
    {
        var tangent=new Vector2(b.X-a.X,b.Z-a.Z).Normalized();
        var normal=new Vector3(-tangent.Y,0,tangent.X);
        int form=Math.Clamp((int)(phase*3/Math.Tau),0,2);
        float width=size.X*(1+swell*(form==1 ? .65f : 2.4f));
        float height=size.Y*(1+swell*(form==0 ? .25f : 1.9f));
        // A high side opening leaves an exposed rock shelf. In split galleries
        // the side passage sweeps away from the main path around a solid rib.
        float side=MathF.Cos((float)phase)>=0 ? 1 : -1;
        float separation=form==2 ? width+size.X*1.7f : width*.66f;
        var offset=normal*(swell*swell*separation*side);
        offset.Y=form==1 ? swell*size.Y*.72f : swell*swell*size.Y*.32f;
        if(!f.append_feature(a+offset,b+offset,new Vector2(width,height),0,style))return false;
        if(f.BiomeFields.Count>0)f.bind_feature_biomes(f.Begins.Count-1,Text(edge,"from"),Text(edge,"to"),station,station+a.DistanceTo(b),length);
        return true;
    }
    // A protected walking core and irregular 3-D erosion sweeps share the
    // admitted room envelope. Unlike circular lobes or the fixed bridge vault,
    // each sweep has independent orientation, reach, roof and elevation.
    private static bool ProceduralRoom(CaveField f,D node,Vector3 floor,float radius,float height,int style)
    {
        double seed=Num(node,"geological_seed"),bearing=Num(node,"geological_bearing");
        double aspect=Num(node,"geological_aspect",.7);
        int salt=(int)(seed*2147483000);
        double R(int i)=>CaveGeology.Hash(salt,i,17,9331);
        string id=Text(node,"biome_parent",Text(node,"id"));
        bool Add(Vector3 a,Vector3 b,Vector2 size,int kind)
        {
            if(!f.append_feature(a,b,size,kind,style))return false;
            if(f.BiomeFields.Count>0)f.bind_feature_biomes(f.Begins.Count-1,id,id,0,0,0);
            return true;
        }
        float core=Math.Max((float)Num(node,"half_width",4)+1,radius*(float)(.43+.17*R(1)));
        float clearance=Math.Max((float)Num(node,"headroom",8),height*(float)(.5+.22*R(2)));
        if(!Add(floor,floor,new Vector2(core,Math.Min(height,clearance)),2))return false;
        int arms=2+(int)(R(3)*4);
        for(int i=0;i<arms;i++)
        {
            double angle=bearing+(R(10+i*5)-.5)*Math.Tau;
            var direction=new Vector3((float)Math.Cos(angle),0,(float)Math.Sin(angle));
            float width=radius*(float)(.26+.15*R(11+i*5));
            float reach=(radius-width)*(float)(.56+.42*R(12+i*5));
            float roomHeight=height*(float)(.42+.56*R(13+i*5));
            var end=floor+direction*reach;
            if(!Add(floor,end,new Vector2(width,roomHeight),0))return false;
            // Erosion across an oblique fracture yields overhanging shelves,
            // high pockets and interconnected chasms, without a fixed floor
            // formula or an identical central chamber.
            float verticalRadius=height*(float)(.16+.17*R(14+i*5));
            float y0=Math.Min(height-verticalRadius,Math.Max(verticalRadius+1,roomHeight*.55f));
            float y1=Math.Min(height-verticalRadius,Math.Max(verticalRadius+1,height*(float)(.47+.42*R(40+i))));
            var lateral=direction.Cross(Vector3.Up)*(float)(width*(R(51+i)-.5)*aspect);
            var a=floor+direction*(reach*.22f)+Vector3.Up*y0;
            var b=floor+direction*(reach*.83f)+lateral+Vector3.Up*y1;
            if(!Add(a,b,new Vector2(width*(float)(.65+.25*R(60+i)),verticalRadius),4))return false;
        }
        return true;
    }

    // A chamber is no longer a spherical hub surrounded by a radial set of
    // nearly identical blobs. Different geological forms grow along offset
    // axes. The small anchor core is shared with the connected route only.
    private static bool NaturalChamber(CaveField f,D node,Vector3 floor,float radius,float height)
    {
        double seed=Num(node,"geological_seed"),bearing=Num(node,"geological_bearing");
        int salt=(int)(seed*2147483000);
        double R(int i)=>CaveGeology.Hash(salt,i,731,9419);
        string id=Text(node,"biome_parent",Text(node,"id"));
        bool Add(Vector3 a,Vector3 b,Vector2 size,int kind)
        {
            if(!f.append_feature(a,b,size,kind,CavePassageProfile.RockStyle))return false;
            if(f.BiomeFields.Count>0)f.bind_feature_biomes(f.Begins.Count-1,id,id,0,0,0);
            return true;
        }
        float core=Math.Min(radius,Math.Max(3.8f,(float)Num(node,"half_width",4)+.6f));
        float coreRoof=Math.Min(height,Math.Max(4.2f,(float)Num(node,"headroom",4)));
        if(!Add(floor,floor,new Vector2(core,coreRoof),2))return false;
        if(radius<9||height<8)return true; // irregular junction, not a room at every graph node
        var axis=new Vector3((float)Math.Cos(bearing),0,(float)Math.Sin(bearing));
        var side=new Vector3(-axis.Z,0,axis.X);
        int form=Math.Min(3,(int)(R(1)*4));
        // Distinct long fracture, bedding gallery, offset split chamber and
        // low irregular hall. The apertures and dips are independent.
        float half=radius*(form==0?.31f:form==1?.48f:form==2?.40f:.55f);
        float reach=(radius-half)*(float)(.90+R(2)*.35);
        var start=floor-axis*reach*(float)(.45+R(3)*.45);
        var end=floor+axis*reach+side*(float)((R(4)-.5)*half);
        float roomHeight=height*(form==1?.52f:form==0?.79f:.67f);
        if(!Add(start,end,new Vector2(half,Math.Max(coreRoof,roomHeight)),0))return false;
        // Oblique branches rise off the walkable floor, taper towards their
        // ends and leave rock shelves rather than flattening the whole void.
        int lobes=form==2?3:form==1?2:1+(int)(R(5)*3);
        for(int i=0;i<lobes;i++)
        {
            double turn=bearing+(i==0?1:-1)*(.40+R(10+i)*1.7);
            var direction=new Vector3((float)Math.Cos(turn),0,(float)Math.Sin(turn));
            float width=radius*(float)(.22+R(20+i)*.19);
            float vertical=height*(float)(form==0?.31+R(30+i)*.13:.17+R(30+i)*.15);
            float run=(radius-width)*(float)(.66+R(40+i)*.50);
            float rise=Math.Min(height-vertical,vertical+(float)R(50+i)*height*.28f);
            var a=floor+axis*(float)((R(60+i)-.5)*reach*.7)+Vector3.Up*rise;
            var b=floor+direction*run+Vector3.Up*Math.Min(height-vertical,rise+(float)(R(70+i)-.35)*height*.27f);
            if(!Add(a,b,new Vector2(width,Math.Max(2.2f,vertical)),4))return false;
        }
        return true;
    }

    internal static bool Compile(CaveField f, A regions, Callable surface, A extraEdges, D assignment)
    {
        f.clear(); f.height = surface;
        if (surface.Delegate == null && (!GodotObject.IsInstanceValid(surface.Target) || !surface.Target!.HasMethod(surface.Method))) return false;
        bool Failed() { f.clear(); return false; }
        var specialized = new A();
        foreach (var item in Arr(assignment, "candidates"))
        {
            var candidate = item.AsGodotDictionary(); string id = Text(candidate, "biome_id");
            if (id == Text(assignment, "fallback", "default")) continue;
            specialized.Add(candidate); f.BiomeFields[id] = new();
        }
        if (specialized.Count > 0) { f._biome_assignment = assignment.Duplicate(); f._biome_assignment["candidates"] = specialized; }
        f.CompilationWeights=f.CacheCompilationWeights&&f.BiomeFields.Count>0?new CaveBiomeSelection.WeightSampler(f._biome_assignment):null;
        try
        {
        var edges = extraEdges.Duplicate();
        long? geologicalSeed=null;bool? stratigraphyMode=null;
        foreach (var item in regions)
        {
            var region = item.AsGodotDictionary(); if (!Flag(region, "valid")) continue;
            int family = Int(region, "cave_family", -1);
            if (f.enable_thermal_sources && family is not (6 or 7))
                foreach (var source in Arr(region, "cave_thermal_sources")) if (!f.append_thermal_source(source.AsGodotDictionary())) return Failed();
            foreach (var pair in Dict(region, "cave_floor_relief"))
            {
                string id = pair.Key.AsString(); var strength = pair.Value;
                if (!f.BiomeFields.ContainsKey(id) || strength.VariantType is not (Variant.Type.Float or Variant.Type.Int)) return Failed();
                double value = strength.AsDouble(); if (!double.IsFinite(value) || value < 0 || value > 1) return Failed();
                f.floor_relief[id] = Math.Max(Num(f.floor_relief, id), value);
                if (f.floor_relief.Count > 4) return Failed();
            }
            if (f.BiomeFields.Count > 0 && family is 6 or 7) f._biome_locks[region["id"]] = true;
            int style = Int(region, "cross_section_style");
            bool geological = Flag(region,"geology_first");
            if(geological || Flag(region,"tunnel_first"))
            {
                if(!region.TryGetValue("geological_seed",out var seedValue) || seedValue.VariantType!=Variant.Type.Int)return Failed();
                long seed=seedValue.AsInt64();
                if(geologicalSeed.HasValue && geologicalSeed.Value!=seed)return Failed();
                geologicalSeed=seed;f.GeologicalSeed=CaveGeologicalSurface.FoldSeed(seed);
                bool material=Flag(region,"geological_stratigraphy");
                if(stratigraphyMode.HasValue&&stratigraphyMode.Value!=material)return Failed();
                stratigraphyMode=material;f.StratigraphyEnabled=material;
            }
            var regionEdges = Arr(region, "edges").Duplicate(); foreach (var edge in Arr(region, "pocket_passages")) regionEdges.Add(edge);
            foreach(var passage in Arr(region,"fracture_passages"))regionEdges.Add(passage);
            foreach (var raw in regionEdges)
            {
                var edge = raw.AsGodotDictionary(); var decorated = edge.Duplicate(); decorated["cross_section_style"] = Flag(edge, "retain_cross_section_style") ? Int(edge, "cross_section_style", style) : style; edges.Add(decorated);
            }
            foreach(var raw in Arr(region,"geological_shafts"))
            {
                var shaft=raw.AsGodotDictionary();
                float radius=(float)Num(shaft,"radius");
                if(!f.append_feature(shaft["start"].AsVector3(),shaft["end"].AsVector3(),new Vector2(radius,radius),4,style))return Failed();
                if(f.BiomeFields.Count>0){string id=Text(shaft,"parent");f.bind_feature_biomes(f.Begins.Count-1,id,id,0,0,0);}
            }
            foreach(var raw in Arr(region,"geological_volumes"))
            {
                var volume=raw.AsGodotDictionary();string parent=Text(volume,"parent");
                if(!f.append_feature(volume["a"].AsVector3(),volume["b"].AsVector3(),
                    new Vector2((float)Num(volume,"radius"),(float)Num(volume,"height")),
                    Int(volume,"kind"),(geological || Int(volume,"kind")==0 || Int(volume,"kind")==7)?style+8:style))return Failed();
                if(volume.ContainsKey("section_bed"))
                {
                    if(!volume.ContainsKey("section_fault") || !volume.ContainsKey("section_limits"))return Failed();
                    var section=new CaveErosionPlan.CrossSection(volume["section_bed"].AsVector3(),volume["section_fault"].AsVector3(),volume["section_limits"].AsVector4(),
                        volume.TryGetValue("section_aperture",out var aperture)?aperture.AsVector2():default);
                    if(!f.SetGeologicalSection(f.Begins.Count-1,section))return Failed();
                }
                if(f.BiomeFields.Count>0)f.bind_feature_biomes(f.Begins.Count-1,parent,parent,0,0,0);
            }
            foreach(var raw in Arr(region,"geological_remnants"))
            {
                var rock=raw.AsGodotDictionary();
                if(!f.append_feature(rock["a"].AsVector3(),rock["b"].AsVector3(),
                    new Vector2((float)Num(rock,"radius"),(float)Num(rock,"height")),5,style+8))return Failed();
                if(f.BiomeFields.Count>0){string id=Text(rock,"parent");f.bind_feature_biomes(f.Begins.Count-1,id,id,0,0,0);}
            }
            var rooms = Arr(region, "nodes").Duplicate(); foreach (var room in Arr(region, "pockets")) rooms.Add(room);
            foreach (var raw in Arr(region, "pools"))
            {
                var pool = raw.AsGodotDictionary(); var center = pool["center"].AsVector3(); double radius = Num(pool, "radius");
                if (Flag(pool, "precise_shore"))
                {
                    if (f.precise_shores.Count >= 128) return Failed();
                    f.precise_shores.Add(new D { ["center"] = center, ["radius"] = radius });
                }
                if (Flag(pool, "crystal_large_lake") || Flag(pool, "protected_dry_bank"))
                {
                    if (f._protected_shores.Count >= 128) return Failed();
                    f._protected_shores.Add(new D { ["center"] = center, ["inner"] = radius + .75, ["outer"] = radius + 3.25, ["low"] = center.Y - .75, ["high"] = center.Y + 8.0 });
                }
                string parent = Text(pool, "id"); if (parent.EndsWith(":seepage", StringComparison.Ordinal)) parent = parent[..^8];
                var bed = Dict(pool, "bed").Duplicate(); bed["biome_parent"] = parent; rooms.Add(bed);
                foreach (string name in new[] { "bed_lobes", "bank_lobes" })
                    foreach (var lobe in Arr(pool, name)) { var part = lobe.AsGodotDictionary().Duplicate(); part["biome_parent"] = parent; rooms.Add(part); }
                foreach (string name in new[] { "stream_edges", "bank_access" })
                    foreach (var access in Arr(pool, name)) { var part = access.AsGodotDictionary().Duplicate(); part["cross_section_style"] = style; part["biome_parent"] = parent; edges.Add(part); }
            }
            foreach (var raw in rooms)
            {
                var node = raw.AsGodotDictionary(); if (Int(node, "level", -1) < 0) continue;
                // Landmarks describe existing void; changing their metadata must not carve rooms.
                if(Flag(node,"geological_anchor") && !Flag(node,"biome_excavation") && !node.ContainsKey("biome_parent") && !node.ContainsKey("parent"))continue;
                var point = node["point"].AsVector3();
                float radius=(float)Num(node,"chamber_radius"), roof=(float)Num(node,"chamber_height");
                if(node.ContainsKey("geological_seed"))
                {
                    bool natural=Flag(node,"natural_chamber")&&family is not (6 or 7);
                    if(!(natural?NaturalChamber(f,node,point,radius,roof):
                        ProceduralRoom(f,node,point,radius,roof,Int(node,"cross_section_style",style))))return Failed();
                    continue;
                }
                bool fractured=region.ContainsKey("cross_section_style") && node.ContainsKey("level") &&
                    !node.ContainsKey("parent") && !node.ContainsKey("confluence") && !node.ContainsKey("biome_parent") && family is not (6 or 7);
                if(fractured && !Flag(region,"procedural_growth") && Text(node,"id").EndsWith(":0",StringComparison.Ordinal)){
                    var floor=point-Vector3.Up*18;
                    float span=48+8*Mathf.Sin(point.Z*.037f);
                    if(!f.append_feature(floor,floor,new Vector2(span,56),3,style))return Failed();
                    string id=Text(node,"id");
                    if(f.BiomeFields.Count>0)f.bind_feature_biomes(f.Begins.Count-1,id,id,0,0,0);
                    continue;
                }
                // Offset overlapping chambers within the original clearance-tested footprint.
                double bearing=point.X*.193 + point.Z*.279;
                int lobes=fractured ? 2+(int)Math.Abs(Math.Sin(bearing)*2.99) : 1;
                for(int n=0;n<lobes;n++){
                    var center=point;
                    float r=radius,h=roof;
                    if(lobes>1){
                        r*= n==0 ? .60f : .38f+.13f*(float)Math.Abs(Math.Sin(bearing+n));
                        h*= n==0 ? .63f : .55f+.45f*(float)Math.Abs(Math.Cos(bearing+n));
                        if(n>0)center+=new Vector3(Mathf.Cos((float)bearing+n*2.1f),0,Mathf.Sin((float)bearing+n*2.1f))*(radius-r);
                    }
                    if(!f.append_feature(center,center,new Vector2(r,h),2,Int(node,"cross_section_style",style)))return Failed();
                    if(f.BiomeFields.Count>0){string id=Text(node,"biome_parent",Text(node,"id"));f.bind_feature_biomes(f.Begins.Count-1,id,id,0,0,0);}
                }
            }
        }
        foreach (var raw in edges)
        {
            var edge = raw.AsGodotDictionary(); var points = edge["points"].AsVector3Array(); double length = 0, station = 0;
            var size = new Vector2((float)Num(edge,"half_width"), (float)Num(edge,"headroom"));
            bool varied = edge.ContainsKey("profile_phase") && !Flag(edge,"geological_path");
            bool protectedPath=Flag(edge,"geological_path");
            // A squared-arch cross section gives the actual floor a wider
            // flat core at the two-metre collision resolution. Preserve the
            // former round profile for legacy geological regression fixtures.
            int walkingStyle=Flag(edge,"tunnel_first")?1:0;
            // Style 9 is the same squared arch (style 1), with the existing
            // bounded world-space ledge/recess field. It widens only above
            // the floor and never removes the retained kind-6 support.
            // Its CPU/GPU scalar and spatial bounds are already shared.
            if(walkingStyle==1&&!Flag(edge,"entrance")&&Flag(edge,"natural_passage"))
                walkingStyle=CavePassageProfile.Style;
            else if(walkingStyle==1&&!Flag(edge,"entrance")&&Flag(edge,"walkable_relief")&&
                Num(edge,"minimum_measured_roof_m")>=f.minimum_roof+4)
                walkingStyle=9;
            double benchCut=Num(edge,"maximum_bench_cut_metres");
            if(!double.IsFinite(benchCut)||benchCut<0||benchCut>CaveGeologicalEntrance.MaximumBenchCutMetres)return Failed();
            bool surfaceBench=protectedPath&&Flag(edge,"entrance")&&benchCut>0;
            bool procedural=Flag(edge,"procedural_profile") && !protectedPath;
            double phase = Num(edge,"profile_phase");
            double[]? stations=null;
            if (f.BiomeFields.Count > 0)
            {
                stations=new double[points.Length];
                for(int i=1;i<points.Length;i++)stations[i]=stations[i-1]+points[i-1].DistanceTo(points[i]);
                if(stations.Length>0)length=stations[^1];
            }
            // The path is the invariant walkable core, not the cave boundary.
            // Union sparse, independently oriented macro excavations with it.
            // Never add a second retained support or an open-surface feature.
            var morphology=Arr(edge,"walking_morphology");
            if(morphology.Count>CaveWalkingMorphology.MaximumVolumesPerEdge||
                morphology.Count>0&&!Flag(edge,"tunnel_first"))return Failed();
            foreach(var rawShape in morphology)
            {
                var shape=rawShape.AsGodotDictionary();
                var a=shape["a"].AsVector3();var b=shape["b"].AsVector3();
                var dimensions=new Vector2((float)Num(shape,"radius"),(float)Num(shape,"height"));
                int kind=Int(shape,"primitive"),style=Int(shape,"style");
                if(kind is not (0 or 4)||style<0||style>CavePassageProfile.RockStyle||
                    kind==4&&style>=8&&style!=CavePassageProfile.RockStyle||
                    dimensions.X>CaveWalkingMorphology.MaximumRadius||dimensions.Y>CaveWalkingMorphology.MaximumRoofHeight||
                    !f.append_feature(a,b,dimensions,kind,style))return Failed();
                if(f.BiomeFields.Count>0)
                {
                    int startIndex=Math.Clamp(Int(shape,"start_station"),0,points.Length-1);
                    int endIndex=Math.Clamp(Int(shape,"end_station"),startIndex,points.Length-1);
                    f.bind_feature_biomes(f.Begins.Count-1,Text(edge,"from"),Text(edge,"to"),
                        stations![startIndex],stations[endIndex],length);
                }
            }
            for (int i = 0; i < points.Length - 1; i++)
            {
                // A surveyed weathering bench has natural upper-body air.
                // Its narrow cut needs opening CSG so the terrain roof cap
                // does not refill the shallow bench. The full-body breach
                // budget is still measured against the pre-route field.
                bool naturalEntry=!surfaceBench&&protectedPath&&Flag(edge,"entrance")&&edge.ContainsKey("natural_entry_station")&&
                    i>=Int(edge,"natural_entry_station");
                var section = size;
                // Retain the certified entrance support and daylight cut.
                // The naturally closed reach is interior passage geometry.
                int sectionStyle=walkingStyle;
                if(protectedPath && Flag(edge,"entrance") && walkingStyle==1 && !surfaceBench)
                {
                    Vector3 a=points[i],b=points[i+1],middle=(a+b)*.5f;
                    double cover=Math.Min(f.ground_height(middle)-middle.Y,
                        Math.Min(f.ground_height(a)-a.Y,f.ground_height(b)-b.Y));
                    // The approach keeps its full section while sunlight can
                    // reach it. Closed rock ramps retain the original grade
                    // and width but lose the tall engineered vault.
                    float roofBlend=Mathf.SmoothStep(8,17,(float)cover);
                    var geology=CavePassageProfile.At(middle,f.GeologicalSeed);
                    float interiorHeight=4.0f+.95f*geology.Roof;
                    section.Y=Mathf.Lerp(size.Y,Mathf.Min(size.Y,interiorHeight),roofBlend);
                    if(naturalEntry)sectionStyle=CavePassageProfile.Style;
                }
                if(procedural && !Flag(edge,"entrance"))
                {
                    var midpoint=(points[i]+points[i+1])*.5f;
                    long key=(long)(phase*1000000);
                    double fracture=CaveGeology.Sample(midpoint,key,43),dissolution=CaveGeology.Sample(midpoint,key+91,85);
                    // Never reduce the admitted mandatory walking clearance.
                    // Greater rock cover permits local expansions.
                    double allowance=edge.ContainsKey("admission_half_width")?Math.Clamp((Num(edge,"minimum_measured_roof_m")-f.minimum_roof)/18,0,1):0;
                    section.X *= (float)(1+allowance*(.15+.65*fracture));
                    section.Y *= (float)(1+allowance*(.10+.50*dissolution));
                }
                else if (varied && !procedural)
                {
                    var midpoint = (points[i]+points[i+1])*.5f;
                    double bedding = Math.Sin(midpoint.X*.041 + midpoint.Z*.027 + phase);
                    double fissure = Math.Sin(midpoint.Z*.068 - midpoint.X*.035 + phase);
                    section.X *= (float)(.72 + .28*bedding);
                    section.Y *= (float)(.72 + .28*fissure);
                }
                if(varied && !procedural && !edge.ContainsKey("bypass") && (!Flag(edge,"entrance") || i>5)){
                    double distance=station+points[i].DistanceTo(points[i+1])*.5;
                    float swell=Mathf.SmoothStep(.23f,.95f,(float)Math.Sin(distance/(17+phase*2)+phase));
                    if(swell>.03f && !AddGallery(f,edge,points[i],points[i+1],size,swell,phase,Int(edge,"cross_section_style"),station,length))return Failed();
                }
                if (!f.append_feature(points[i], points[i + 1], section, Flag(edge, "entrance")&&!naturalEntry ? 1 : protectedPath ? 6 : 0, protectedPath ? sectionStyle : Int(edge, "cross_section_style"))) return Failed();
                int feature = f.Begins.Count - 1;
                int sideFeature = -1;
                if(protectedPath && Flag(edge,"entrance")&&!naturalEntry)
                {
                    if(!f.append_feature(points[i],points[i+1],section,6,sectionStyle))return Failed();
                    sideFeature=f.Begins.Count-1;
                }
                if(procedural && !Flag(edge,"entrance") && edge.ContainsKey("admission_half_width"))
                {
                    float space=Math.Max(0,(float)Num(edge,"admission_half_width")-size.X);
                    Vector3 Offset(int index)
                    {
                        var direction=points[Math.Min(index+1,points.Length-1)]-points[Math.Max(index-1,0)];
                        var lateral=new Vector3(-direction.Z,0,direction.X).Normalized();
                        double strength=CaveGeology.Sample(points[index],(long)(phase*1000000)+311,76)*2-1;
                        return lateral*(float)(space*strength);
                    }
                    var fromOffset=Offset(i);var toOffset=Offset(i+1);
                    if(fromOffset.LengthSquared()>.01f||toOffset.LengthSquared()>.01f)
                    {
                        if(!f.append_feature(points[i]+fromOffset,points[i+1]+toOffset,size,0,Int(edge,"cross_section_style")))return Failed();
                        sideFeature=f.Begins.Count-1;
                    }
                }
                if (f.continuous_route_floors)
                {
                    if (i > 0) f.EndpointGrades[feature * 2] = ((double)points[i].Y - points[i - 1].Y) / Math.Max(new Vector2(points[i].X - points[i - 1].X, points[i].Z - points[i - 1].Z).Length(), .000001);
                    if (i + 2 < points.Length) f.EndpointGrades[feature * 2 + 1] = ((double)points[i + 2].Y - points[i + 1].Y) / Math.Max(new Vector2(points[i + 2].X - points[i + 1].X, points[i + 2].Z - points[i + 1].Z).Length(), .000001);
                    if(sideFeature>=0)
                    {
                        f.EndpointGrades[sideFeature*2]=f.EndpointGrades[feature*2];
                        f.EndpointGrades[sideFeature*2+1]=f.EndpointGrades[feature*2+1];
                    }
                }
                if (f.BiomeFields.Count == 0)station+=points[i].DistanceTo(points[i+1]);
                else
                {
                    double end = station + points[i].DistanceTo(points[i + 1]); string parent = Text(edge, "biome_parent");
                    f.bind_feature_biomes(feature, parent.Length == 0 ? Text(edge, "from") : parent, parent.Length == 0 ? Text(edge, "to") : parent, station, end, parent.Length == 0 ? length : 0); station = end;
                    if(sideFeature>=0)f.bind_feature_biomes(sideFeature, parent.Length == 0 ? Text(edge, "from") : parent, parent.Length == 0 ? Text(edge, "to") : parent, end-points[i].DistanceTo(points[i+1]), end, parent.Length == 0 ? length : 0);
                }
            }
        }
        f.references = f.SpatialReferences;
        f.InvalidatePacked(); return true;
        }
        finally{f.CompilationWeights=null;}
    }
}
