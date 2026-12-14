using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using PredatorIsle.Caves;
using A = Godot.Collections.Array;
using D = Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

/// <summary>Architecture and safety checks on actual geological fields and
/// collision-source triangles. CaveGeometrySurvey measures morphology against
/// the baseline. Natural cavities need not all have surface entrances, reach
/// the world floor, or be accessible to a walking character.</summary>
internal static class CaveGenerationQualityChecks
{
    internal static D Measurements { get; private set; } = new();
    // These are immutable indexes in the original 32+8 schedule, not newly
    // searched seeds. The focused diagnostic cannot certify the full cohort.
    private const int KnownSyntheticFacetCase=6,KnownWorldFacetCase=7,WeatheredWorldFacetCase=3;
    internal enum Cohort { All,Synthetic,World }
    internal static void Run(Action<bool, string> require, bool extended, bool focused=false,Cohort cohort=Cohort.All)
    {
        if(focused&&cohort!=Cohort.All)throw new ArgumentException("Focused evidence cannot be sharded.");
        // Pin the production script bindings before GC-heavy standalone tests.
        PredatorIsle.Terrain.TerrainWorkerScripts.Prepare();
        bool synthetic=cohort!=Cohort.World,world=cohort!=Cohort.Synthetic;
        if(synthetic)
        {
            if(!focused)CaveWalkableNetworkChecks.Run(require);
            CaveErosionPlanChecks.Run(require);
            CaveSupportClearanceChecks.Run(require);
            CaveGeologicalNavigationChecks.Run(require);
        }
        int scheduled=synthetic?(extended?128:32):0, requested=focused?1:scheduled, admitted=0,rejected=0,mouthsTotal=0,noMouths=0,routes=0,mandatory=0;
        int probes=0,air=0,geologicalAir=0,collisionRays=0;
        int bedAir=0,bedVertices=0,bedRays=0;var bedCases=new A();
        double minimumY=double.PositiveInfinity,maximumY=double.NegativeInfinity;
        var cases=new A();var collisionCases=new A();var coverCases=new A();var retained=new List<double>();var watch=System.Diagnostics.Stopwatch.StartNew();
        for(int i=0;i<scheduled;i++)
        {
            if(focused&&i!=KnownSyntheticFacetCase)continue;
            long seed=(long)(CaveGeometryMetrics.Rank(i,19,-7,0x51a7c0de)&0x7fffffff);
            ulong rank=CaveGeometryMetrics.Rank(i,-11,31,0x51a7c0de);
            var cell=new Vector2I((int)(rank%17)-8,(int)((rank>>16)%17)-8);int landscape=i%4;
            double H(double x,double z)=>landscape switch
            {
                0=>120,1=>650+110*Math.Sin(x*.0017)+100*Math.Cos(z*.0012),
                2=>1750+180*Math.Sin(x*.0011)+140*Math.Cos(z*.0016),
                _=>750+220*Math.Sin(x*.003)+180*Math.Cos(z*.0032)
            };
            var surface=Callable.From<double,double,double>(H);
            var water=Callable.From<double,double,double>((x,z)=>-2000);
            using var network=new CaveNetwork{activity=.82,EntrancesPerRegion=3,geological_morphology=true,chamber_variety=true};
            using var reverse=new CaveNetwork{activity=.82,EntrancesPerRegion=3,geological_morphology=true,chamber_variety=true};
            network.configure(surface,water,seed,-1000);reverse.configure(surface,water,seed,-1000);
            void Verify(bool success,string message)=>require(success,$"seed {seed}, region {cell}: {message}");
            var region=network.region(cell);reverse.region(cell+Vector2I.Right);
            Verify(GD.VarToBytes(region).AsSpan().SequenceEqual(GD.VarToBytes(reverse.region(cell))),"Geology changes with discovery order");
            Verify(GD.VarToBytes(network.connections(cell,cell+Vector2I.Right)).AsSpan().SequenceEqual(
                GD.VarToBytes(reverse.connections(cell+Vector2I.Right,cell))),"Canonical cross-region traversal changes with discovery order");
            var record=new D{["seed"]=seed,["region"]=new A{cell.X,cell.Y},["landscape"]=landscape,["valid"]=region["valid"],["schedule_index"]=i};cases.Add(record);
            if(focused)Verify(seed==2092322397&&cell==new Vector2I(7,-3),"Focused synthetic fixture identity changed");
            if(!region["valid"].AsBool())
            {
                rejected++;record["reason"]=region["reason"];
                GD.Print($"CAVE_QUALITY_CASE synthetic:{i} seed={seed} region={cell} rejected={region["reason"]}");
                continue;
            }
            admitted++;
            Verify(region.TryGetValue("geology_first",out var marker)&&marker.AsBool(),"Live generator still emits the room-first schema");
            var nodes=region["nodes"].AsGodotArray().Select(v=>v.AsGodotDictionary()).ToDictionary(n=>n["id"].AsString());
            var edges=region["edges"].AsGodotArray().Select(v=>v.AsGodotDictionary()).ToArray();
            int mouths=region["entrances"].AsGodotArray().Count;
            Verify(mouths<=network.EntrancesPerRegion,"Surface entrance cap violated");
            mouthsTotal+=mouths;if(mouths==0)noMouths++;
            CheckMandatoryConnectivity(region,nodes,edges,Verify);
            mandatory+=nodes.Values.Count(n=>n.TryGetValue("mandatory",out var m)&&m.AsBool());routes+=edges.Length;
            using var field=new CaveField{maximum_depth=-1000,minimum_roof=network.minimum_roof};
            Verify(field.compile(new A{region},surface),"Geological field exceeds native compiler limits");
            Verify(field.chunks.Count>0,"Admitted geological region has no indexed geometry");
            var cover=CheckGeneratedCover(field,seed,Verify);cover["seed"]=seed;cover["region"]=new A{cell.X,cell.Y};coverCases.Add(cover);
            var bed=CheckGeneratedAbsoluteBed(field,seed,Verify);
            bed["seed"]=seed;bed["region"]=new A{cell.X,cell.Y};bedCases.Add(bed);
            bedAir+=bed["air_witnesses"].AsInt32();bedVertices+=bed["bed_vertices"].AsInt32();
            bedRays+=bed["collision_rays_hitting_bed"].AsInt32();
            using var traversal=new CaveTraversalSurface(field,edges,Verify);
            foreach(var edge in edges)CheckRoute(traversal.Field,edge,network.maximum_grade,(ok,message)=>Verify(ok,$"route {edge["from"]} → {edge["to"]}: {message}"));

            // Removing all traversal must leave the primary geological spaces.
            // A renamed room/route-first generator cannot pass this counterfactual.
            var withoutRoutes=region.Duplicate(true);withoutRoutes["edges"]=new A();withoutRoutes["entrances"]=new A();
            using var geology=new CaveField{maximum_depth=-1000,minimum_roof=network.minimum_roof};
            Verify(geology.compile(new A{withoutRoutes},surface)&&geology.chunks.Count>0,"Cave geometry disappears without traversal routes");
            var relabeled=withoutRoutes.Duplicate(true);
            foreach(var raw in relabeled["nodes"].AsGodotArray())
            {var n=raw.AsGodotDictionary();n["chamber_radius"]=1d;n["chamber_height"]=1d;}
            using var metadata=new CaveField{maximum_depth=-1000,minimum_roof=network.minimum_roof};
            Verify(metadata.compile(new A{relabeled},surface),"Metadata-only anchors changed compiler admission");
            int localAir=0,remaining=0;
            var keys=field.chunks.Keys.Select(v=>v.AsVector3I()).OrderBy(k=>CaveGeometryMetrics.Rank(k.X,k.Y,k.Z,seed)).Take(extended?96:32);
            foreach(var key in keys)
            for(int z=0;z<4;z++)for(int y=0;y<4;y++)for(int x=0;x<4;x++)
            {
                var p=(Vector3)key*64+new Vector3(x+.5f,y+.5f,z+.5f)*16;
                double a=field.sample(p),b=geology.sample(p),c=metadata.sample(p);probes++;
                Verify(double.IsFinite(a)&&double.IsFinite(b)&&double.IsFinite(c),"Non-finite geological field");
                Verify(b==c,"Navigation-anchor dimensions dictate geological geometry");
                Verify(p.Y>=-1000||a>=0,"Geological void breached absolute floor");
                if(a>=0)continue;
                air++;localAir++;minimumY=Math.Min(minimumY,p.Y);maximumY=Math.Max(maximumY,p.Y);
                if(b<0){geologicalAir++;remaining++;}
            }
            if(localAir>0)retained.Add((double)remaining/localAir);
            record["air_probes"]=localAir;record["air_remaining_without_routes"]=remaining;
            {
                var collision=CaveTraversalMeshChecks.Run(traversal.Field,edges,network.maximum_grade,Verify,diagnoseFacets:focused);
                collision["schedule_index"]=i;
                collision["family"]="synthetic";collision["seed"]=seed;collision["region"]=new A{cell.X,cell.Y};
                collision["canonical_route_surface_columns"]=traversal.SurfaceColumns;
                collisionCases.Add(collision);
                collisionRays+=collision["floor_rays"].AsInt32()+collision["head_and_shoulder_rays"].AsInt32();
            }
            GD.Print($"CAVE_QUALITY_CASE synthetic:{i} seed={seed} region={cell} routes={edges.Length} air_probes={localAir} bed_air={bed["air_witnesses"]}");
        }
        if(world)collisionRays+=CheckWorldRouteCollision(collisionCases,coverCases,require,focused);
        if(focused)
        {
            require(cases.Count==1&&admitted==1&&routes>0,"Focused synthetic case no longer provides an admitted walking route");
            require(collisionCases.Count==3,"Focused diagnostic did not preserve all three scheduled cases");
        }
        else if(synthetic)
        {
            require(admitted>=requested/3,"Representative survey admitted too few geological regions");
            require(air>100,"Representative survey measured insufficient actual void");
            require(air>0&&(double)geologicalAir/air>=.7,"Most actual cave volume is still created by navigation routes");
            require(bedAir>0&&bedVertices>0&&bedRays>0,
                "Fixed generated cohort never reached Y=-1000 in actual field, mesh and collision-source geometry");
        }
        require(collisionRays>0,"No mandatory route checked against extracted collision-source triangles");
        Measurements=new D
        {
            ["schema"]="geology-first-architecture-v1",["cohort"]=cohort.ToString(),["focused_known_facets"]=focused,
            ["geological_plan_checks"]=synthetic?CaveErosionPlanChecks.Measurements:new D(),
            ["requested"]=requested,["admitted"]=admitted,["rejected"]=rejected,
            ["surface_entrances"]=mouthsTotal,["regions_without_surface_entrances"]=noMouths,["mandatory_anchors"]=mandatory,
            ["traversal_edges"]=routes,["actual_field_probes"]=probes,["actual_air_probes"]=air,
            ["actual_air_remaining_without_routes"]=geologicalAir,["geology_only_void_retention_by_region"]=CaveGeometryMetrics.Distribution(retained),
            ["sampled_min_y"]=double.IsFinite(minimumY)?minimumY:0,["sampled_max_y"]=double.IsFinite(maximumY)?maximumY:0,
            ["collision_source_rays"]=collisionRays,["complete_collision_route_cases"]=collisionCases,["cases"]=cases,["elapsed_ms"]=watch.Elapsed.TotalMilliseconds,
            ["absolute_bed_field_witnesses"]=bedAir,["absolute_bed_mesh_vertices"]=bedVertices,
            ["absolute_bed_collision_rays"]=bedRays,["absolute_bed_generated_cases"]=bedCases,
            ["rock_cover_and_geometric_opening_cases"]=coverCases,
            ["scope"]="Architecture counterfactual, actual CSG-based roof-cover exceptions, field-based mandatory clearance/grade, deterministic generation and production 2m collision-source triangles. Traversal uses the production daylight union/fillet and canonical 2m terrain near surface landings; volume/depth probes use cave-only geometry. CaveGeometrySurvey measures morphology distributions and baseline comparison. No live physics or visual acceptance inferred."
        };
        GD.Print("Geology-first cave checks: "+Json.Stringify(Measurements));
    }

    private static D CheckGeneratedCover(CaveField field,long seed,Action<bool,string> require)
    {
        var columns=new HashSet<Vector2>();
        foreach(var key in field.chunks.Keys.Select(v=>v.AsVector3I()).Select(k=>new Vector2I(k.X,k.Z)).Distinct()
            .OrderBy(k=>CaveGeometryMetrics.Rank(k.X,0,k.Y,seed)).Take(64))
            for(int z=0;z<4;z++)for(int x=0;x<4;x++)columns.Add((Vector2)key*64+new Vector2(x+.5f,z+.5f)*16);
        // Fixed probes of every actual opening ensure a small weathered
        // failure is not missed by the region's coarse equal-area schedule.
        for(int i=0;i<field.Begins.Count;i++)if(field.Kinds[i] is 1 or 7)
            foreach(float t in new[]{0f,.5f,1f})
            {
                var p=field.Begins[i].Lerp(field.Ends[i],t);var xz=new Vector2(p.X,p.Z);columns.Add(xz);
                float radius=field.Dimensions[i].X*.5f;
                foreach(var side in new[]{Vector2.Left,Vector2.Right,Vector2.Up,Vector2.Down})columns.Add(xz+side*radius);
            }
        var noOpening=Enumerable.Range(0,field.Begins.Count).Where(i=>field.Kinds[i] is not (1 or 7)).ToArray();
        // Retain every subtractive constraint, including vault remnants and
        // finite walking supports. A graph marker cannot supply the exception.
        var openingCsg=Enumerable.Range(0,field.Begins.Count).Where(i=>field.Kinds[i] is 1 or 3 or 5 or 6 or 7).ToArray();
        int samples=0,exemptAir=0,coveredRock=0,aboveSurfaceAir=0;
        foreach(var column in columns)
        {
            double ground=field.ground_height(new Vector3(column.X,0,column.Y));
            require(double.IsFinite(ground),"Roof-cover fixture encountered non-finite terrain");
            foreach(double cover in new[]{-.5,.25,field.minimum_roof*.25,field.minimum_roof*.5,field.minimum_roof-.25})
            {
                var p=new Vector3(column.X,(float)(ground-cover),column.Y);
                // Float32 world coordinates can round onto the exact roof;
                // use the actual represented point's cover for the assertion.
                double actualCover=ground-p.Y;if(actualCover>=field.minimum_roof)continue;
                double value=field.sample(p),closed=field.evaluate(p,noOpening);samples++;
                require(closed>=0,"Generated non-opening geometry breached minimum rock cover at "+p);
                if(value>=0){coveredRock++;continue;}
                double opening=field.evaluate(p,openingCsg);
                require(opening<0&&opening==value,"Rock-cover exception is not explained by actual bounded opening CSG at "+p);
                exemptAir++;if(actualCover<0)aboveSurfaceAir++;
            }
        }
        require(samples>0&&coveredRock>0,"Generated cover check did not sample retained terrain");
        return new D{["sampled_columns"]=columns.Count,["roof_band_samples"]=samples,["covered_rock_samples"]=coveredRock,
            ["bounded_opening_air_samples"]=exemptAir,["above_surface_feature_air_samples"]=aboveSurfaceAir,
            ["scope"]="Actual field samples throughout the minimum-roof band. Removing all kind-1/7 openings must restore rock; retained/support-constrained opening CSG must exactly explain every air exception. No graph-label exemption."};
    }

    private static D CheckGeneratedAbsoluteBed(CaveField field,long seed,Action<bool,string> require)
    {
        int samples=0,air=0,vertices=0,rays=0;var meshes=new A();
        // The depth requirement is an aggregate over the fixed ordinary cohort,
        // never a requirement that each cave descend to the same bottom level.
        var keys=field.chunks.Keys.Select(v=>v.AsVector3I()).Where(k=>k.Y==-16)
            .OrderBy(k=>CaveGeometryMetrics.Rank(k.X,k.Y,k.Z,seed)).Take(16);
        foreach(var key in keys)
        {
            Vector3? witness=null;
            for(int z=0;z<8;z++)for(int x=0;x<8;x++)
            {
                var p=new Vector3(key.X*64+x*8+4,-999,key.Z*64+z*8+4);samples++;
                require(field.sample(p-Vector3.Up*1.5f)>=0,"Generated geological field crossed absolute bed at "+p);
                if(field.sample(p)>=0)continue;air++;witness??=p;
            }
            if(witness is not Vector3 point||meshes.Count>=2)continue;
            var result=CaveTraversalMeshChecks.InspectAbsoluteBed(field,key,point,require);meshes.Add(result);
            vertices+=result["bed_vertices"].AsInt32();if(result["collision_ray_hit_bed"].AsBool())rays++;
        }
        return new D{["field_samples"]=samples,["air_witnesses"]=air,["bed_vertices"]=vertices,
            ["collision_rays_hitting_bed"]=rays,["meshes"]=meshes};
    }

    internal static void CheckMandatoryConnectivity(D region,Dictionary<string,D> nodes,D[] edges,Action<bool,string> require)
    {
        var roots=region["entrances"].AsGodotArray().Select(v=>v.AsString()).ToArray();
        var required=nodes.Values.Where(n=>n.TryGetValue("mandatory",out var m)&&m.AsBool()).Select(n=>n["id"].AsString()).ToArray();
        require(required.Length>0,"Admitted geological region has no accessible return component");
        if(roots.Length==0)
        {
            require(region.TryGetValue("return_anchor",out var anchor)&&nodes.ContainsKey(anchor.AsString()),"Entrance-less region lacks valid return anchor");
            roots=new[]{region["return_anchor"].AsString()};
        }
        var reached=new HashSet<string>(roots);
        foreach(var edge in edges)require(nodes.ContainsKey(edge["from"].AsString())&&nodes.ContainsKey(edge["to"].AsString()),"Orphan traversal edge");
        for(int i=0;i<nodes.Count;i++)foreach(var edge in edges)
        {
            string a=edge["from"].AsString(),b=edge["to"].AsString();
            if(reached.Contains(a))reached.Add(b);if(reached.Contains(b))reached.Add(a);
        }
        require(required.All(reached.Contains),"Mandatory geological anchors lack return paths");
    }

    private static void CheckRoute(CaveField field,D edge,double maximumGrade,Action<bool,string> require)
    {
        var points=edge["points"].AsVector3Array();
        require(points.Length>=2&&points.All(p=>p.IsFinite()),"Invalid mandatory traversal samples");
        double width=edge["half_width"].AsDouble(),height=edge["headroom"].AsDouble();
        require(width>0&&height>=2,"Invalid protected traversal dimensions");
        for(int j=1;j<points.Length;j++)
        {
            var a=points[j-1];var b=points[j];var delta=b-a;double run=new Vector2(delta.X,delta.Z).Length();
            require(Math.Abs(delta.Y)<=maximumGrade*run+.002,"Actual traversal samples exceed maximum grade");
            require(a.Y>=-1000&&b.Y>=-1000,"Traversal crossed absolute floor");
            int steps=Math.Max(1,(int)Math.Ceiling(a.DistanceTo(b)/4));
            for(int step=0;step<=steps;step++)
            {
                var p=a.Lerp(b,(float)step/steps);
                var side=run>.001?new Vector3(-delta.Z,0,delta.X).Normalized():Vector3.Right;
                require(field.sample(p+Vector3.Up)<0&&field.sample(p+Vector3.Up*(float)(height-.25))<0,"Mandatory traversal lacks actual headroom at "+p);
                foreach(float sign in new[]{-1f,1f})
                    require(field.sample(p+Vector3.Up*(float)(height*.4)+side*(float)(width*.7)*sign)<0,"Mandatory traversal lacks shoulder clearance at "+p);
                if(!edge["entrance"].AsBool())require(field.sample(p-Vector3.Up*.5f)>=0,"Mandatory traversal lacks floor support at "+p);
            }
        }
    }

    private static int CheckWorldRouteCollision(A cases,A coverCases,Action<bool,string> require,bool focused)
    {
        using var keeper=new TerrainBenchmarkResources();
        var terrain=keeper.Retain(GD.Load<Resource>("res://config/world/terrain_settings.tres"));
        var settings=keeper.Retain(GD.Load<Resource>("res://config/caves/cave_settings.tres"));
        int networks=0,rays=0;
        // Fixed ordinary world cohort, including rejected regions; do not
        // search for successful networks or omit awkward entrances.
        for(int i=0;i<8;i++)
        {
            if(focused&&i!=KnownWorldFacetCase&&i!=WeatheredWorldFacetCase)continue;
            long seed=(long)(CaveGeometryMetrics.Rank(i,19,-7,0x51a7c0de)&0x7fffffff);
            ulong rank=CaveGeometryMetrics.Rank(i,-11,31,0x51a7c0de);
            var cell=new Vector2I((int)(rank%17)-8,(int)((rank>>16)%17)-8);
            void Verify(bool success,string message)=>require(success,$"actual-world seed {seed}, region {cell}: {message}");
            using var work=new CaveWorkload();
            Verify(work.configure(terrain,settings,seed,0),"Collision world configuration rejected");
            var region=work.network.region(cell);
            var record=new D{["family"]="actual-world",["seed"]=seed,["region"]=new A{cell.X,cell.Y},["valid"]=region["valid"],["schedule_index"]=i};
            if(focused)Verify(i==WeatheredWorldFacetCase?
                seed==1747082241&&cell==new Vector2I(-5,6):
                seed==39636828&&cell==new Vector2I(-4,8),"Focused actual-world fixture identity changed");
            cases.Add(record);
            if(!region["valid"].AsBool())
            {
                record["reason"]=region["reason"];
                record["generation_profile"]=work.network.LastGenerationProfile;
                GD.Print($"CAVE_QUALITY_CASE world:{i} seed={seed} region={cell} rejected={region["reason"]} profile="+
                    Json.Stringify(work.network.LastGenerationProfile));
                continue;
            }
            Verify(work.use_bundle(new D{["cell"]=cell,["regions"]=new A{region},["connections"]=new A(),["local_only"]=true}),
                "Collision world field compilation rejected");
            var field=(CaveField)work.field;
            if(field is PortalCaveField portal)portal.include_surface_air=false;
            var edges=region["edges"].AsGodotArray().Select(v=>v.AsGodotDictionary()).ToArray();
            var cover=CheckGeneratedCover(field,seed,Verify);cover["family"]="actual-world";cover["seed"]=seed;cover["region"]=new A{cell.X,cell.Y};coverCases.Add(cover);
            using var traversal=new CaveTraversalSurface(field,edges,Verify);
            foreach(var edge in edges)CheckRoute(traversal.Field,edge,work.network.maximum_grade,Verify);
            var measured=CaveTraversalMeshChecks.Run(traversal.Field,edges,work.network.maximum_grade,Verify,
                diagnoseFacets:focused||i==WeatheredWorldFacetCase);record["collision"]=measured;
            measured["canonical_route_surface_columns"]=traversal.SurfaceColumns;
            if(measured["routes"].AsInt32()>0)networks++;
            rays+=measured["floor_rays"].AsInt32()+measured["head_and_shoulder_rays"].AsInt32();
            GD.Print($"CAVE_QUALITY_CASE world:{i} seed={seed} region={cell} routes={measured["routes"]} samples={measured["sample_positions"]}");
        }
        require(networks>=2,focused?"Focused actual-world cases no longer provide admitted walking routes":"Fixed actual-world cohort did not verify complete collision routes in multiple networks");
        return rays;
    }
}
