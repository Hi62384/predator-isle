using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using PredatorIsle.Caves;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

/// <summary>Complete-route clearance against the exact triangle arrays used
/// for production collision. A bounded per-chunk triangle index makes this
/// practical without retaining a whole network's meshes in memory.</summary>
internal static class CaveTraversalMeshChecks
{
    internal static D CheckFiniteSupportRegression(Action<bool,string> require)
    {
        // Frozen world-coordinate/grade phase from the generated entrance
        // failure at seed1895931209, region(-7,5). A two-metre stone support
        // has a nonlinear distance around its top/bottom medial plane even
        // when both lattice endpoints report the same feature controller.
        using var field=new CaveField{maximum_depth=-1000,minimum_roof=10,
            height=Callable.From<double,double,double>((x,z)=>1000)};
        field.GeologicalSeed=105784;
        var center=new Vector3(-9911.925f,607.7068f,7919.0366f);
        var a=center-new Vector3(30,6,10);var b=center+new Vector3(30,6,10);
        require(field.append_feature(center+Vector3.Up*8,center+Vector3.Up*8,new Vector2(80,40),4,8),
            "Finite-support regression void rejected");
        require(field.append_feature(a,b,new Vector2(4,8),6,0),"Finite-support regression strip rejected");
        var edge=new D{["from"]="finite-support-a",["to"]="finite-support-b",["points"]=new[]{a,b},
            ["half_width"]=4,["headroom"]=8,["entrance"]=false};
        for(int i=0;i<=32;i++)
        {
            var p=a.Lerp(b,i/32f);
            require(field.sample(p+Vector3.Up*.02f)<0&&field.sample(p-Vector3.Up*.02f)>0,
                "Finite-support fixture lost its independently specified planar floor");
        }
        return Run(field,new[]{edge},.2,require);
    }

    internal static A CheckMaximumGradeSupport(Action<bool,string> require)
    {
        var cases=new A();
        // A 45-degree horizontal path maximizes the floor-relative height
        // swept by a tetrahedral diagonal at the supported 50% route grade.
        foreach(float phase in new[]{.125f,.625f,1.125f,1.625f})
        {
            using var field=new CaveField{maximum_depth=-1000,minimum_roof=10,
                height=Callable.From<double,double,double>((x,z)=>1000)};
            field.GeologicalSeed=105784;
            var a=new Vector3(1002,16+phase,1002);var b=a+new Vector3(32,MathF.Sqrt(2)*16,32);
            require(field.append_feature(a+Vector3.Up*6,b+Vector3.Up*6,new Vector2(28,40),4,8),
                "Maximum-grade support void rejected");
            require(field.append_feature(a,b,new Vector2(4,8),6),"Maximum-grade support strip rejected");
            var edge=new D{["from"]="maximum-grade-a",["to"]="maximum-grade-b",["points"]=new[]{a,b},
                ["half_width"]=4,["headroom"]=8,["entrance"]=false};
            var measured=Run(field,new[]{edge},.5,require);measured["height_phase_m"]=phase;
            using var cache=new TriangleCache(field,true);
            int undersideRays=0,clearanceRays=0;
            for(int i=1;i<8;i++)
            {
                var p=a.Lerp(b,i/8f);var bottom=p-Vector3.Up*(float)CaveField.SupportThickness;
                bool hit=cache.Raycast(bottom-Vector3.Up,bottom+Vector3.Up,out float distance);
                require(hit&&Math.Abs(distance-1)<.03,"Actual maximum-grade support underside does not match its bounded depth");undersideRays++;
                require(!cache.Raycast(bottom-Vector3.Up*7,bottom-Vector3.Up*.5f,out _),
                    "Actual support underside violates the specified clearance in the void below");clearanceRays++;
            }
            measured["underside_collision_rays"]=undersideRays;measured["clearance_below_collision_rays"]=clearanceRays;cases.Add(measured);
        }
        return cases;
    }

    internal static D InspectAbsoluteBed(CaveField field,Vector3I key,Vector3 witness,Action<bool,string> require)
    {
        using var mesher=new CaveMesher{SmoothSurface=true};
        using var arrays=mesher.build(field,key,2);var origin=(Vector3)key*64;
        var vertices=arrays.Count==0?Array.Empty<Vector3>():arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        int contacts=0;
        foreach(var p in vertices)
        {
            double y=p.Y+origin.Y;
            require(y>=-1000-.00001,"Actual geological collision mesh crossed absolute bed at "+(p+origin));
            if(Math.Abs(y+1000)<.00001)contacts++;
        }
        var cell=new Cell(vertices);
        bool hit=cell.Raycast(witness-origin,witness-origin-Vector3.Up*2,out float distance);
        bool bedHit=hit&&Math.Abs(witness.Y-distance+1000)<.002;
        bool originalWitnessHit=bedHit;Vector3 bedWitness=witness;
        // The first -999m air sample can be above residual basal material,
        // rather than above an eroded window at -1000m. Independently verify
        // an actual hard-bed triangle in this same bounded chunk. Keep the
        // original witness and all below-bed checks in evidence.
        for(int i=0;!bedHit&&i+2<vertices.Length;i+=3)
        {
            var a=vertices[i];var b=vertices[i+1];var c=vertices[i+2];
            if(Math.Abs(a.Y+origin.Y+1000)>.00001||Math.Abs(b.Y+origin.Y+1000)>.00001||
                Math.Abs(c.Y+origin.Y+1000)>.00001||(b-a).Cross(c-a).LengthSquared()<.0001f)continue;
            var point=(a+b+c)/3+origin+Vector3.Up;
            if(field.sample(point)>=0||field.sample(point-Vector3.Up*1.5f)<0)continue;
            if(cell.Raycast(point-origin,point-origin-Vector3.Up*2,out float d)&&Math.Abs(point.Y-d+1000)<.002)
            {bedHit=true;bedWitness=point;}
        }
        return new D{["original_witness_hit_bed"]=originalWitnessHit,["verified_bed_witness"]=new A{bedWitness.X,bedWitness.Y,bedWitness.Z},["chunk"]=new A{key.X,key.Y,key.Z},["witness"]=new A{witness.X,witness.Y,witness.Z},
            ["field_air_at_minus_999"]=field.sample(witness)<0,["bed_vertices"]=contacts,["collision_ray_hit_bed"]=bedHit};
    }

    internal static D Run(CaveField field,IEnumerable<D> edges,double permittedGrade,Action<bool,string> require,bool smoothSurface=true,bool diagnoseFacets=false,
        Func<Vector3I,Vector3[]>? decorationFaces=null)
    {
        using var cache=new TriangleCache(field,smoothSurface,decorationFaces);
        using var unrelaxed=diagnoseFacets&&smoothSurface?new TriangleCache(field,false):null;
        var facetDiagnostics=new A();int failedFacets=0;
        var floorOffsets=new List<double>();var grades=new List<double>();var facetGrades=new List<double>();
        int routes=0,samples=0,floorRays=0,clearanceRays=0;
        double length=0;var timer=System.Diagnostics.Stopwatch.StartNew();
        var perRoute=new A();
        // Keep complete coverage while grouping links sharing one anchor so
        // the bounded mesh cache does not thrash between distant components.
        foreach(var edge in edges.OrderBy(e=>e["from"].AsString(),StringComparer.Ordinal)
            .ThenBy(e=>e["to"].AsString(),StringComparer.Ordinal))
        {
            var points=edge["points"].AsVector3Array();
            double width=edge["half_width"].AsDouble(),height=edge["headroom"].AsDouble();
            // The edge's maximum_grade is a measured polyline statistic; it
            // can be zero on a level link. The configured walking constraint
            // remains the safety bound for its extracted collision surface.
            double maximumGrade=permittedGrade;
            string label=edge["from"].AsString()+" → "+edge["to"].AsString();
            require(points.Length>=2&&width>0&&height>=2,"Invalid collision traversal: "+label);
            Vector3? previousFloor=null;int routeSamples=0;double routeLength=0;
            for(int segment=1;segment<points.Length;segment++)
            {
                var a=points[segment-1];var b=points[segment];var delta=b-a;
                double segmentLength=delta.Length();int steps=Math.Max(1,(int)Math.Ceiling(segmentLength/2));
                var side=new Vector3(-delta.Z,0,delta.X).Normalized();
                if(side.LengthSquared()<.5f)side=Vector3.Right;
                var tangent=new Vector3(delta.X,0,delta.Z).Normalized();
                routeLength+=segmentLength;
                for(int step=segment==1?0:1;step<=steps;step++)
                {
                    var point=a.Lerp(b,(float)step/steps);samples++;routeSamples++;
                    var actualCenterFloor=point;
                    for(int lane=-1;lane<=1;lane++)
                    {
                        var foot=point+side*(float)(Math.Min(.55,width*.25)*lane);
                        var start=foot+Vector3.Up*1.5f;
                        bool hit=cache.Raycast(start,start-Vector3.Up*3.5f,out float distance,out var normal,out var facet);
                        floorRays++;
                        require(hit&&distance is >=.75f and <=2.25f,
                            $"Collision floor missing or displaced on {label} at {foot}; hit={hit}, distance={distance}");
                        if(!hit)continue;
                        var floor=start-Vector3.Up*distance;floorOffsets.Add(floor.Y-foot.Y);
                        if(tangent.LengthSquared()>.5f)
                        {
                            // Averaging two samples can hide a steep triangle
                            // followed by a flat one. Check the actual hit
                            // facet's slope in the direction of walking too.
                            double grade=FacetGrade(normal,tangent);
                            facetGrades.Add(grade);
                            if(grade>maximumGrade+.05)
                            {
                                failedFacets++;
                                if(diagnoseFacets&&facetDiagnostics.Count<16)
                                    facetDiagnostics.Add(DescribeFacet(field,unrelaxed,label,lane,point,start,tangent,distance,normal,facet,grade));
                            }
                            require(grade<=maximumGrade+.05,
                                $"Collision floor facet exceeds protected grade on {label} at {floor}, lane {lane}: {grade} > {maximumGrade} + 0.05");
                        }
                        if(lane!=0)continue;
                        actualCenterFloor=floor;
                        if(previousFloor is Vector3 previous)
                        {
                            double run=new Vector2(floor.X-previous.X,floor.Z-previous.Z).Length();
                            if(run>.05)
                            {
                                double grade=Math.Abs(floor.Y-previous.Y)/run;grades.Add(grade);
                                require(grade<=maximumGrade+.05,
                                    $"Collision floor exceeds protected grade on {label} from {previous} to {floor} (nominal {point}): {grade} > {maximumGrade} + 0.05");
                            }
                        }
                        previousFloor=floor;
                    }
                    var headStart=actualCenterFloor+Vector3.Up;
                    var headEnd=actualCenterFloor+Vector3.Up*(float)(height-.5);
                    bool ceiling=cache.Raycast(headStart,headEnd,out float headDistance);clearanceRays++;
                    require(!ceiling,$"Collision ceiling violates protected headroom on {label} at {point}; distance={headDistance}");
                    var shoulders=actualCenterFloor+Vector3.Up*(float)(height*.4);
                    foreach(float sign in new[]{-1f,1f})
                    {
                        bool wall=cache.Raycast(shoulders,shoulders+side*(float)(width*.7)*sign,out float wallDistance);clearanceRays++;
                        require(!wall,$"Collision wall violates protected shoulder clearance on {label} at {point}; distance={wallDistance}");
                    }
                }
            }
            routes++;length+=routeLength;
            perRoute.Add(new D{["from"]=edge["from"],["to"]=edge["to"],["entrance"]=edge["entrance"],
                ["length_m"]=routeLength,["sample_positions"]=routeSamples});
        }
        return new D{["routes"]=routes,["route_length_m"]=length,["sample_positions"]=samples,
            ["permitted_grade"]=permittedGrade,["extraction_grade_tolerance"]=.05,["smooth_surface"]=smoothSurface,
            ["maximum_sample_spacing_m"]=2,["floor_rays"]=floorRays,["head_and_shoulder_rays"]=clearanceRays,
            ["collision_floor_offset_m"]=CaveGeometryMetrics.Distribution(floorOffsets),
            ["collision_floor_grade"]=CaveGeometryMetrics.Distribution(grades),["per_route"]=perRoute,
            ["collision_floor_facet_grade"]=CaveGeometryMetrics.Distribution(facetGrades),
            ["failed_facet_count"]=failedFacets,["focused_facet_diagnostics_enabled"]=diagnoseFacets,
            ["focused_facet_diagnostics"]=facetDiagnostics,["focused_facet_diagnostics_truncated"]=diagnoseFacets&&failedFacets>facetDiagnostics.Count,
            ["extracted_chunks"]=cache.Extractions,["maximum_cached_chunks"]=cache.PeakCount,
            ["canonical_surface_extracted_chunks"]=cache.CanonicalExtractions,["interior_extracted_chunks"]=cache.Extractions-cache.CanonicalExtractions,
            ["decoration_owner_chunks"]=cache.DecorationExtractions,["decoration_collision_triangles"]=cache.DecorationTriangles,
            ["maximum_cached_numeric_bytes"]=cache.PeakBytes,["mesh_generation_ms"]=cache.MeshMilliseconds,
            ["elapsed_ms"]=timer.Elapsed.TotalMilliseconds,
            ["scope"]="Every protected edge, including endpoints, sampled at <=2m against production collision-source triangles, using the canonical 1m terrain band at measured entrance cells and ordinary 2m interior extraction elsewhere: three floor lanes, nominal headroom minus 0.5m and shoulders at 70% half-width measured from the actual hit floor, sample-to-sample floor grade and the actual hit facet's grade in the walking direction. "+
                (decorationFaces is null?"Rock mesh only. ":"Includes the actual geological and specialized biome collision triangles, with all adjacent decoration owners checked for geometry crossing a cell border. ")+
                "This does not replace live character/physics or composite terrain-entrance acceptance."};
    }

    private static double FacetGrade(Vector3 normal,Vector3 tangent)=>Math.Abs(normal.Dot(tangent))/Math.Max(1e-8,Math.Abs(normal.Y));

    // Diagnostic only. Compare the same production field and ray, changing
    // just geometric relaxation. Record the actual triangles and local
    // scalar/controllers, rather than inferring a field error from a mesh ray.
    internal readonly record struct Facet(Vector3 A,Vector3 B,Vector3 C)
    {
        internal Facet Offset(Vector3 origin)=>new(A+origin,B+origin,C+origin);
    }
    private static A Coordinates(Vector3 p)=>new(){p.X,p.Y,p.Z};
    private static D FieldProbe(CaveField field,Vector3 p)
    {
        double value=field.SampleWithController(p,out int controller);
        int feature=controller>=0?controller/2:-1;
        return new D{["point"]=Coordinates(p),["scalar"]=value,["controller"]=controller,
            ["feature_kind"]=feature>=0&&feature<field.Kinds.Count?(int)field.Kinds[feature]:-1};
    }
    private static D DescribeHit(CaveField field,Vector3 start,float distance,Vector3 normal,Facet facet,Vector3 tangent)
    {
        var p=start-Vector3.Up*distance;
        return new D{["point"]=Coordinates(p),["distance_m"]=distance,["normal"]=Coordinates(normal),
            ["grade"]=FacetGrade(normal,tangent),["field_normal"]=Coordinates(field.Normal(p)),
            ["triangle_world_vertices"]=new A{Coordinates(facet.A),Coordinates(facet.B),Coordinates(facet.C)},
            ["triangle_area_m2"]=(facet.B-facet.A).Cross(facet.C-facet.A).Length()*.5f,
            ["scalar_probes"]=new A{FieldProbe(field,p),FieldProbe(field,p+Vector3.Up*.02f),
                FieldProbe(field,p-Vector3.Up*.02f),FieldProbe(field,facet.A),FieldProbe(field,facet.B),FieldProbe(field,facet.C)}};
    }
    private static Vector3? FindScalarFloor(CaveField field,Vector3 start)
    {
        // Bounded first air-to-rock bracket sampled at 5cm, then refined.
        // It is a local diagnostic, not a substitute for extracted collision.
        if(field.Sample(start)>=0)return null;
        var previous=start;
        for(int i=1;i<=70;i++)
        {
            var p=start-Vector3.Up*(i*.05f);
            if(field.Sample(p)<0){previous=p;continue;}
            var air=previous;var rock=p;
            for(int step=0;step<12;step++)
            {
                var middle=(air+rock)*.5f;
                if(middle==air||middle==rock)break;
                if(field.Sample(middle)<0)air=middle;else rock=middle;
            }
            return (air+rock)*.5f;
        }
        return null;
    }
    private static D DescribeFacet(CaveField field,TriangleCache? unrelaxed,string route,int lane,Vector3 nominal,
        Vector3 start,Vector3 tangent,float distance,Vector3 normal,Facet facet,double grade)
    {
        var result=new D{["route"]=route,["lane"]=lane,["nominal_route_point"]=Coordinates(nominal),
            ["ray_start"]=Coordinates(start),["walking_tangent"]=Coordinates(tangent),["production_grade"]=grade,
            ["production"]=DescribeHit(field,start,distance,normal,facet,tangent)};
        if(unrelaxed is not null)
        {
            bool hit=unrelaxed.Raycast(start,start-Vector3.Up*3.5f,out float rawDistance,out var rawNormal,out var rawFacet);
            result["unrelaxed_hit"]=hit;
            if(hit)result["unrelaxed"]=DescribeHit(field,start,rawDistance,rawNormal,rawFacet,tangent);
        }
        var center=FindScalarFloor(field,start);
        var first=FindScalarFloor(field,start-tangent*.1f);var last=FindScalarFloor(field,start+tangent*.1f);
        result["scalar_floor_bracket_found"]=center.HasValue;
        if(center is Vector3 c)result["scalar_floor"]=FieldProbe(field,c);
        if(first is Vector3 a&&last is Vector3 b)
        {
            double run=new Vector2(b.X-a.X,b.Z-a.Z).Length();
            if(run>0)
            {
                result["sampled_scalar_grade"]=Math.Abs(b.Y-a.Y)/run;
                result["sampled_scalar_grade_endpoints"]=new A{FieldProbe(field,a),FieldProbe(field,b)};
            }
        }
        return result;
    }

    private readonly record struct Triangle(Vector3 A,Vector3 E1,Vector3 E2,Vector3 Low,Vector3 High);
    private sealed class Cell
    {
        internal readonly Triangle[] Triangles;
        internal readonly int[][] Bins;
        private readonly int[] visited;
        private int query;
        internal readonly long Bytes;
        internal Cell(Vector3[] vertices)
        {
            Triangles=new Triangle[vertices.Length/3];visited=new int[Triangles.Length];
            var bins=new List<int>?[512];long references=0;
            for(int i=0;i<Triangles.Length;i++)
            {
                var a=vertices[i*3];var b=vertices[i*3+1];var c=vertices[i*3+2];
                var low=a.Min(b).Min(c);var high=a.Max(b).Max(c);
                Triangles[i]=new(a,b-a,c-a,low,high);
                var first=Bin(low);var last=Bin(high);
                for(int z=first.Z;z<=last.Z;z++)for(int y=first.Y;y<=last.Y;y++)for(int x=first.X;x<=last.X;x++)
                {int index=x+y*8+z*64;(bins[index]??=new()).Add(i);references++;}
            }
            Bins=bins.Select(b=>b?.ToArray()??Array.Empty<int>()).ToArray();
            Bytes=Triangles.Length*64L+references*4+512*8;
        }
        private static Vector3I Bin(Vector3 p)=>new(Math.Clamp((int)MathF.Floor(p.X/8),0,7),
            Math.Clamp((int)MathF.Floor(p.Y/8),0,7),Math.Clamp((int)MathF.Floor(p.Z/8),0,7));
        internal bool Raycast(Vector3 start,Vector3 end,out float distance)=>Raycast(start,end,out distance,out _);
        internal bool Raycast(Vector3 start,Vector3 end,out float distance,out Vector3 normal)=>Raycast(start,end,out distance,out normal,out _);
        internal bool Raycast(Vector3 start,Vector3 end,out float distance,out Vector3 normal,out Facet facet)
        {
            distance=float.PositiveInfinity;normal=Vector3.Zero;facet=default;var delta=end-start;float length=delta.Length();
            if(length<1e-5)return false;var direction=delta/length;
            var low=start.Min(end)-Vector3.One*.0001f;var high=start.Max(end)+Vector3.One*.0001f;
            var first=Bin(low);var last=Bin(high);
            if(++query==int.MaxValue){Array.Clear(visited);query=1;}
            for(int z=first.Z;z<=last.Z;z++)for(int y=first.Y;y<=last.Y;y++)for(int x=first.X;x<=last.X;x++)
            foreach(int index in Bins[x+y*8+z*64])
            {
                if(visited[index]==query)continue;visited[index]=query;
                var t=Triangles[index];
                if(t.High.X<low.X||t.Low.X>high.X||t.High.Y<low.Y||t.Low.Y>high.Y||t.High.Z<low.Z||t.Low.Z>high.Z)continue;
                var h=direction.Cross(t.E2);float determinant=t.E1.Dot(h);
                if(Math.Abs(determinant)<1e-8f)continue;
                float inverse=1/determinant;var s=start-t.A;float u=inverse*s.Dot(h);
                if(u<-.00001f||u>1.00001f)continue;
                var q=s.Cross(t.E1);float v=inverse*direction.Dot(q);
                if(v<-.00001f||u+v>1.00001f)continue;
                float hit=inverse*t.E2.Dot(q);
                if(hit>.0001f&&hit<=length&&hit<distance)
                {distance=hit;normal=t.E2.Cross(t.E1).Normalized();facet=new Facet(t.A,t.A+t.E1,t.A+t.E2);}
            }
            return float.IsFinite(distance);
        }
    }

    internal sealed class TriangleCache:IDisposable
    {
        private const int Capacity=16;
        private readonly CaveField field;
        private readonly CaveMesher mesher;
        private readonly Func<Vector3I,Vector3[]>? decorationFaces;
        private readonly Dictionary<Vector3I,Cell> cells=new();
        private readonly Queue<Vector3I> order=new();
        private readonly Dictionary<Vector3I,Cell> decorations=new();
        private readonly Queue<Vector3I> decorationOrder=new();
        private long decorationBytes;
        private long bytes;
        internal int Extractions,CanonicalExtractions,PeakCount,DecorationExtractions;
        internal long DecorationTriangles;
        internal long PeakBytes;
        internal double MeshMilliseconds;
        internal TriangleCache(CaveField source,bool smoothSurface,Func<Vector3I,Vector3[]>? decorationFaces=null)
        {field=source;mesher=new CaveMesher{SmoothSurface=smoothSurface};this.decorationFaces=decorationFaces;}
        private Cell Get(Vector3I key)
        {
            if(cells.TryGetValue(key,out var cell))return cell;
            if(cells.Count==Capacity){var oldest=order.Dequeue();bytes-=cells[oldest].Bytes;cells.Remove(oldest);}
            var watch=System.Diagnostics.Stopwatch.StartNew();
            if(CaveTraversalSurface.IsCanonicalCell(field,key))CanonicalExtractions++;
            using var arrays=CaveTraversalSurface.BuildCollisionCell(field,mesher,key);
            var vertices=arrays.Count==0?Array.Empty<Vector3>():arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            MeshMilliseconds+=watch.Elapsed.TotalMilliseconds;Extractions++;
            cell=new Cell(vertices);cells.Add(key,cell);order.Enqueue(key);bytes+=cell.Bytes;
            PeakCount=Math.Max(PeakCount,cells.Count);PeakBytes=Math.Max(PeakBytes,bytes+decorationBytes);return cell;
        }
        private Cell Decoration(Vector3I key)
        {
            if(decorations.TryGetValue(key,out var cell))return cell;
            // Geometric products are independent of rock extraction and can
            // cross an owner-cell border. Keep a bounded, separate cache so
            // those neighbors never force unrelated cave-rock extraction.
            while(decorations.Count>=96||decorations.Count>0&&decorationBytes>32*1024*1024)
            {var oldest=decorationOrder.Dequeue();decorationBytes-=decorations[oldest].Bytes;decorations.Remove(oldest);}
            var watch=System.Diagnostics.Stopwatch.StartNew();var faces=decorationFaces!(key);
            cell=new Cell(faces);MeshMilliseconds+=watch.Elapsed.TotalMilliseconds;DecorationExtractions++;
            DecorationTriangles+=faces.Length/3;decorations.Add(key,cell);decorationOrder.Enqueue(key);decorationBytes+=cell.Bytes;
            PeakBytes=Math.Max(PeakBytes,bytes+decorationBytes);return cell;
        }
        internal bool Raycast(Vector3 start,Vector3 end,out float distance)=>Raycast(start,end,out distance,out _);
        internal bool Raycast(Vector3 start,Vector3 end,out float distance,out Vector3 normal)=>Raycast(start,end,out distance,out normal,out _);
        internal bool Raycast(Vector3 start,Vector3 end,out float distance,out Vector3 normal,out Facet facet)
        {
            distance=float.PositiveInfinity;normal=Vector3.Zero;facet=default;
            var first=(Vector3I)((start.Min(end)-Vector3.One*.0001f)/64).Floor();
            var last=(Vector3I)((start.Max(end)+Vector3.One*.0001f)/64).Floor();
            for(int z=first.Z;z<=last.Z;z++)for(int y=first.Y;y<=last.Y;y++)for(int x=first.X;x<=last.X;x++)
            {
                var key=new Vector3I(x,y,z);if(!field.HasChunk(key))continue;
                var origin=(Vector3)key*64;
                if(Get(key).Raycast(start-origin,end-origin,out float hit,out var candidate,out var localFacet)&&hit<distance)
                {distance=hit;normal=candidate;facet=localFacet.Offset(origin);}
            }
            if(decorationFaces is not null)
                for(int z=first.Z-1;z<=last.Z+1;z++)for(int y=first.Y-1;y<=last.Y+1;y++)for(int x=first.X-1;x<=last.X+1;x++)
                {
                    var key=new Vector3I(x,y,z);if(!field.HasChunk(key))continue;var origin=(Vector3)key*64;
                    if(Decoration(key).Raycast(start-origin,end-origin,out float hit,out var candidate,out var localFacet)&&hit<distance)
                    {distance=hit;normal=candidate;facet=localFacet.Offset(origin);}
                }
            return float.IsFinite(distance);
        }
        public void Dispose(){cells.Clear();order.Clear();decorations.Clear();decorationOrder.Clear();mesher.Dispose();}
    }
}
