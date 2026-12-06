using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using PredatorIsle.Caves;
using A = Godot.Collections.Array;
using D = Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

/// <summary>Acceptance of connected, physically walkable cave geometry.
/// Geological variety is allowed outside the protected exploration routes;
/// every primary network must provide a meaningful dry return to daylight.</summary>
internal static class CaveGenerationQualityChecks
{
    internal static D Measurements { get; private set; } = new();
    // These are immutable indexes in the original 32+8 schedule, not newly
    // searched seeds. The focused diagnostic cannot certify the full cohort.
    private const int KnownSyntheticFacetCase=6,KnownWorldFacetCase=7;
    internal static void Run(Action<bool, string> require, bool extended, bool focused=false,int shardIndex=0,int shardCount=1)
    {
        if(shardCount<1||shardCount>16||shardIndex<0||shardIndex>=shardCount||focused&&shardCount!=1)
            throw new ArgumentException("Invalid fixed-cohort shard");
        // The primitive erosion and old strict support checks remain useful
        // for optional formations. The production architecture deliberately
        // changed: deleting all routes is no longer supposed to preserve 70%
        // of the playable void. Its replacement proves accessible geometry.
        CaveErosionPlanChecks.Run(require);
        CaveSupportClearanceChecks.Run(require);
        CaveGeologicalNavigationChecks.Run(require);
        var regionalRelief=CaveRegionalReliefChecks.Run(require);
        using var decorationResources=new TerrainBenchmarkResources();
        var decorationSettings=decorationResources.Retain(GD.Load<Resource>("res://config/caves/cave_settings.tres"));
        int scheduled=extended?128:32,requested=focused?1:Enumerable.Range(0,scheduled).Count(i=>i%shardCount==shardIndex),admitted=0,rejected=0,mouthsTotal=0,routesTotal=0;
        int deep=0,loops=0,chambers=0,collisionRays=0,mandatory=0;
        double totalLength=0,minimumY=double.PositiveInfinity;
        var cases=new A();var collisionCases=new A();var coverCases=new A();var hashes=new HashSet<string>();
        var watch=System.Diagnostics.Stopwatch.StartNew();
        for(int i=0;i<scheduled;i++)
        {
            if(focused&&i!=KnownSyntheticFacetCase)continue;
            if(i%shardCount!=shardIndex)continue;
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
            using var reverse=new CaveNetwork{activity=.82,EntrancesPerRegion=3,geological_morphology=true,chamber_variety=true,ExhaustiveSupportAdmission=true};
            network.configure(surface,water,seed,-1000);reverse.configure(surface,water,seed,-1000);
            void Verify(bool success,string message)=>require(success,$"seed {seed}, region {cell}: {message}");
            var timer=System.Diagnostics.Stopwatch.StartNew();var region=network.region(cell);double planMs=timer.Elapsed.TotalMilliseconds;
            var bytes=GD.VarToBytes(region);reverse.region(cell+Vector2I.Right);
            Verify(bytes.AsSpan().SequenceEqual(GD.VarToBytes(reverse.region(cell))),"Traversal foundation changes with discovery order");
            Verify(GD.VarToBytes(network.connections(cell,cell+Vector2I.Right)).AsSpan().SequenceEqual(
                GD.VarToBytes(reverse.connections(cell+Vector2I.Right,cell))),"Canonical cross-region traversal changes with discovery order");
            var record=new D{["family"]="synthetic",["cohort_index"]=i,["seed"]=seed,["region"]=new A{cell.X,cell.Y},["landscape"]=landscape,["valid"]=region["valid"],["schedule_index"]=i,["plan_ms"]=planMs};cases.Add(record);
            if(!region["valid"].AsBool())
            {
                rejected++;record["reason"]=region["reason"];
                GD.Print($"CAVE_QUALITY_CASE synthetic:{i} seed={seed} region={cell} rejected={region["reason"]}");continue;
            }
            admitted++;string planHash=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes));hashes.Add(planHash);record["plan_sha256"]=planHash;
            Verify(region.TryGetValue("traversability_first",out var marker)&&marker.AsBool(),"Live generator does not use the traversal foundation");
            Verify(region["cave_algorithm_revision"].AsInt32()==CaveTraversalPlan.AlgorithmRevision,"Unversioned cave geometry");
            var nodes=region["nodes"].AsGodotArray().Select(v=>v.AsGodotDictionary()).ToDictionary(n=>n["id"].AsString());
            var edges=region["edges"].AsGodotArray().Select(v=>v.AsGodotDictionary()).ToArray();
            int mouths=region["entrances"].AsGodotArray().Count;
            Verify(mouths>0&&mouths<=network.EntrancesPerRegion,"Primary network lacks a bounded walk-in entrance");
            mouthsTotal+=mouths;CheckMandatoryConnectivity(region,nodes,edges,Verify);
            int localMandatory=nodes.Values.Count(n=>n.TryGetValue("mandatory",out var m)&&m.AsBool());
            mandatory+=localMandatory;routesTotal+=edges.Length;
            record["surface_entrances"]=mouths;record["mandatory_anchors"]=localMandatory;
            double length=0;foreach(var edge in edges){var points=edge["points"].AsVector3Array();for(int j=1;j<points.Length;j++)length+=points[j-1].DistanceTo(points[j]);}
            Verify(length>=600,"Entrance leads to less than600m of connected exploration");totalLength+=length;
            int localLoops=edges.Length-nodes.Count+1;loops+=localLoops;
            int localChambers=nodes.Values.Count(n=>n.TryGetValue("biome_excavation",out var room)&&room.AsBool());chambers+=localChambers;
            double low=nodes.Values.Min(n=>n["point"].AsVector3().Y);minimumY=Math.Min(minimumY,low);if(low<=-850)deep++;
            using var field=new CaveField{maximum_depth=-1000,minimum_roof=network.minimum_roof};
            Verify(field.compile(new A{region},surface),"Hybrid field violates compilation/ownership limits");
            Verify(field.chunks.Count>0,"Admitted walking region has no indexed geometry");
            var cover=CheckGeneratedCover(field,seed,Verify);cover["seed"]=seed;cover["region"]=new A{cell.X,cell.Y};coverCases.Add(cover);
            using var traversal=new CaveTraversalSurface(field,edges,Verify);
            foreach(var edge in edges)CheckRoute(traversal.Field,edge,network.maximum_grade,(ok,message)=>Verify(ok,$"route {edge["from"]} → {edge["to"]}: {message}"));
            // Retain complete final-mesh coverage of every primary and side
            // route in the original fixed seed/terrain schedule. Physical rays
            // verify the continuous floor rather than trusting graph labels.
            using var decorations=new CaveDecoratedTraversalProducts(traversal.Field,new A{region},seed,decorationSettings,Verify);
            var collision=CaveTraversalMeshChecks.Run(traversal.Field,edges,network.maximum_grade,Verify,diagnoseFacets:focused,decorationFaces:decorations.Build);
            collision["decoration_products"]=decorations.Measurements();
            collision["schedule_index"]=i;collision["cohort_index"]=i;collision["family"]="synthetic";collision["seed"]=seed;
            collision["region"]=new A{cell.X,cell.Y};collision["canonical_route_surface_columns"]=traversal.SurfaceColumns;
            collisionCases.Add(collision);collisionRays+=collision["floor_rays"].AsInt32()+collision["head_and_shoulder_rays"].AsInt32();
            record["route_metres"]=length;record["reachable_node_fraction"]=1d;record["minimum_connected_floor_y"]=low;
            record["route_count"]=edges.Length;
            record["loops"]=localLoops;record["geological_chambers"]=localChambers;record["rejections"]=network.LastGenerationProfile;
            GD.Print($"CAVE_QUALITY_CASE synthetic:{i} seed={seed} region={cell} routes={edges.Length} walking_metres={length:F1} deepest_floor={low:F1}");
        }
        collisionRays+=CheckWorldRouteCollision(collisionCases,coverCases,require,focused,scheduled,shardIndex,shardCount);
        if(focused)require(cases.Count==1&&admitted==1&&routesTotal>0,"Focused fixture lost its admitted walking network");
        else if(shardCount==1)
        {
            require(admitted>=requested/2,"Representative survey admits too few explorable cave networks");
            require(hashes.Count==admitted,"Different seed/regions repeated an entire cave layout");
            require(loops>0&&chambers>0,"Representative survey lacks reconnecting branches or geological chambers");
            require(deep>0,"Fixed cohort never reaches a physically verified entrance-connected floor below-850m");
        }
        require(cases.Count==requested,"Fixed shard did not visit every assigned synthetic case");
        if(shardCount==1)require(collisionRays>0,"No route checked against extracted collision-source triangles");
        Measurements=new D{["schema"]="traversable-geology-v4",["algorithm_revision"]=CaveTraversalPlan.AlgorithmRevision,["focused_known_facets"]=focused,
            ["cohort_shard_index"]=shardIndex,["cohort_shard_count"]=shardCount,["scheduled_synthetic_cases"]=scheduled,["scheduled_actual_world_cases"]=8,
            ["global_acceptance_requires_aggregation"]=shardCount>1,["unique_plan_hashes"]=hashes.Count,
            ["requested"]=requested,["admitted"]=admitted,["rejected"]=rejected,["surface_entrances"]=mouthsTotal,
            ["mandatory_anchors"]=mandatory,["traversal_edges"]=routesTotal,["connected_route_metres"]=totalLength,
            ["deep_connected_networks"]=deep,["minimum_connected_floor_y"]=minimumY,["loops"]=loops,["geological_chambers"]=chambers,
            ["regional_relief_authority"]=regionalRelief,
            ["collision_source_rays"]=collisionRays,["complete_collision_route_cases"]=collisionCases,["cases"]=cases,
            ["rock_cover_and_geometric_opening_cases"]=coverCases,["elapsed_ms"]=watch.Elapsed.TotalMilliseconds,
            ["scope"]="Original fixed terrain/seed cohort, deterministic complete generated networks, final relaxed production collision triangles for every route, bidirectional grade and floor/head/shoulder clearance. Separate hybrid runner performs real CharacterBody3D entry/exit acceptance."};
        GD.Print("Traversable geology cave checks: "+Json.Stringify(Measurements));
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

    private static int CheckWorldRouteCollision(A cases,A coverCases,Action<bool,string> require,bool focused,int syntheticCases,int shardIndex,int shardCount)
    {
        using var keeper=new TerrainBenchmarkResources();
        var terrain=keeper.Retain(GD.Load<Resource>("res://config/world/terrain_settings.tres"));
        var settings=keeper.Retain(GD.Load<Resource>("res://config/caves/cave_settings.tres"));
        int networks=0,rays=0;
        // Fixed ordinary world cohort, including rejected regions; do not
        // search for successful networks or omit awkward entrances.
        for(int i=0;i<8;i++)
        {
            if(focused&&i!=KnownWorldFacetCase)continue;
            if((syntheticCases+i)%shardCount!=shardIndex)continue;
            long seed=(long)(CaveGeometryMetrics.Rank(i,19,-7,0x51a7c0de)&0x7fffffff);
            ulong rank=CaveGeometryMetrics.Rank(i,-11,31,0x51a7c0de);
            var cell=new Vector2I((int)(rank%17)-8,(int)((rank>>16)%17)-8);
            void Verify(bool success,string message)=>require(success,$"actual-world seed {seed}, region {cell}: {message}");
            using var work=new CaveWorkload();
            Verify(work.configure(terrain,settings,seed,0),"Collision world configuration rejected");
            var region=work.network.region(cell);
            var record=new D{["family"]="actual-world",["cohort_index"]=syntheticCases+i,["seed"]=seed,["region"]=new A{cell.X,cell.Y},["valid"]=region["valid"],["schedule_index"]=i};
            if(focused)Verify(seed==39636828&&cell==new Vector2I(-4,8),"Focused actual-world fixture identity changed");
            cases.Add(record);
            if(!region["valid"].AsBool())
            {
                record["reason"]=region["reason"];
                GD.Print($"CAVE_QUALITY_CASE world:{i} seed={seed} region={cell} rejected={region["reason"]}");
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
            using var decorations=new CaveDecoratedTraversalProducts(traversal.Field,new A{region},seed,settings,Verify);
            var measured=CaveTraversalMeshChecks.Run(traversal.Field,edges,work.network.maximum_grade,Verify,diagnoseFacets:focused,decorationFaces:decorations.Build);record["collision"]=measured;
            measured["decoration_products"]=decorations.Measurements();
            measured["canonical_route_surface_columns"]=traversal.SurfaceColumns;
            if(measured["routes"].AsInt32()>0)networks++;
            rays+=measured["floor_rays"].AsInt32()+measured["head_and_shoulder_rays"].AsInt32();
            GD.Print($"CAVE_QUALITY_CASE world:{i} seed={seed} region={cell} routes={measured["routes"]} samples={measured["sample_positions"]}");
        }
        if(shardCount==1)require(networks>=(focused?1:2),focused?"Focused actual-world case no longer provides an admitted walking route":"Fixed actual-world cohort did not verify complete collision routes in multiple networks");
        return rays;
    }
}
