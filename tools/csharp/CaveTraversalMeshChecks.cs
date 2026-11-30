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
        return new D{["chunk"]=new A{key.X,key.Y,key.Z},["witness"]=new A{witness.X,witness.Y,witness.Z},
            ["field_air_at_minus_999"]=field.sample(witness)<0,["bed_vertices"]=contacts,["collision_ray_hit_bed"]=bedHit};
    }

    internal static D Run(CaveField field,IEnumerable<D> edges,Action<bool,string> require)
    {
        using var cache=new TriangleCache(field);
        var floorOffsets=new List<double>();var grades=new List<double>();
        int routes=0,samples=0,floorRays=0,clearanceRays=0;
        double length=0;var timer=System.Diagnostics.Stopwatch.StartNew();
        var perRoute=new A();
        foreach(var edge in edges)
        {
            var points=edge["points"].AsVector3Array();
            double width=edge["half_width"].AsDouble(),height=edge["headroom"].AsDouble();
            double maximumGrade=edge.TryGetValue("maximum_grade",out var maximum)?maximum.AsDouble():.2;
            string label=edge["from"].AsString()+" → "+edge["to"].AsString();
            require(points.Length>=2&&width>0&&height>=2,"Invalid collision traversal: "+label);
            Vector3? previousFloor=null;int routeSamples=0;double routeLength=0;
            for(int segment=1;segment<points.Length;segment++)
            {
                var a=points[segment-1];var b=points[segment];var delta=b-a;
                double segmentLength=delta.Length();int steps=Math.Max(1,(int)Math.Ceiling(segmentLength/2));
                var side=new Vector3(-delta.Z,0,delta.X).Normalized();
                if(side.LengthSquared()<.5f)side=Vector3.Right;
                routeLength+=segmentLength;
                for(int step=segment==1?0:1;step<=steps;step++)
                {
                    var point=a.Lerp(b,(float)step/steps);samples++;routeSamples++;
                    for(int lane=-1;lane<=1;lane++)
                    {
                        var foot=point+side*(float)(Math.Min(.55,width*.25)*lane);
                        var start=foot+Vector3.Up*1.5f;
                        bool hit=cache.Raycast(start,start-Vector3.Up*3.5f,out float distance);
                        floorRays++;
                        require(hit&&distance is >=.75f and <=2.25f,
                            $"Collision floor missing or displaced on {label} at {foot}; hit={hit}, distance={distance}");
                        if(!hit)continue;
                        var floor=start-Vector3.Up*distance;floorOffsets.Add(floor.Y-foot.Y);
                        if(lane!=0)continue;
                        if(previousFloor is Vector3 previous)
                        {
                            double run=new Vector2(floor.X-previous.X,floor.Z-previous.Z).Length();
                            if(run>.05)
                            {
                                double grade=Math.Abs(floor.Y-previous.Y)/run;grades.Add(grade);
                                require(grade<=maximumGrade+.05,
                                    $"Collision floor exceeds protected grade on {label} at {floor}: {grade} > {maximumGrade} + 0.05");
                            }
                        }
                        previousFloor=floor;
                    }
                    var headStart=point+Vector3.Up;
                    var headEnd=point+Vector3.Up*(float)(height-.5);
                    bool ceiling=cache.Raycast(headStart,headEnd,out float headDistance);clearanceRays++;
                    require(!ceiling,$"Collision ceiling violates protected headroom on {label} at {point}; distance={headDistance}");
                    var shoulders=point+Vector3.Up*(float)(height*.4);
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
            ["maximum_sample_spacing_m"]=2,["floor_rays"]=floorRays,["head_and_shoulder_rays"]=clearanceRays,
            ["collision_floor_offset_m"]=CaveGeometryMetrics.Distribution(floorOffsets),
            ["collision_floor_grade"]=CaveGeometryMetrics.Distribution(grades),["per_route"]=perRoute,
            ["extracted_chunks"]=cache.Extractions,["maximum_cached_chunks"]=cache.PeakCount,
            ["maximum_cached_numeric_bytes"]=cache.PeakBytes,["mesh_generation_ms"]=cache.MeshMilliseconds,
            ["elapsed_ms"]=timer.Elapsed.TotalMilliseconds,
            ["scope"]="Every protected edge, including endpoints, sampled at <=2m against production 2m collision-source triangles: three floor lanes, full nominal headroom minus 0.5m, shoulders at 70% half-width, and measured floor grade. This does not replace live character/physics or composite terrain-entrance acceptance."};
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
        internal bool Raycast(Vector3 start,Vector3 end,out float distance)
        {
            distance=float.PositiveInfinity;var delta=end-start;float length=delta.Length();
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
                if(hit>.0001f&&hit<=length&&hit<distance)distance=hit;
            }
            return float.IsFinite(distance);
        }
    }

    private sealed class TriangleCache:IDisposable
    {
        private const int Capacity=16;
        private readonly CaveField field;
        private readonly CaveMesher mesher=new(){SmoothSurface=true};
        private readonly Dictionary<Vector3I,Cell> cells=new();
        private readonly Queue<Vector3I> order=new();
        private long bytes;
        internal int Extractions,PeakCount;
        internal long PeakBytes;
        internal double MeshMilliseconds;
        internal TriangleCache(CaveField source)=>field=source;
        private Cell Get(Vector3I key)
        {
            if(cells.TryGetValue(key,out var cell))return cell;
            if(cells.Count==Capacity){var oldest=order.Dequeue();bytes-=cells[oldest].Bytes;cells.Remove(oldest);}
            var watch=System.Diagnostics.Stopwatch.StartNew();
            using var arrays=mesher.build(field,key,2);
            var vertices=arrays.Count==0?Array.Empty<Vector3>():arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            MeshMilliseconds+=watch.Elapsed.TotalMilliseconds;Extractions++;
            cell=new Cell(vertices);cells.Add(key,cell);order.Enqueue(key);bytes+=cell.Bytes;
            PeakCount=Math.Max(PeakCount,cells.Count);PeakBytes=Math.Max(PeakBytes,bytes);return cell;
        }
        internal bool Raycast(Vector3 start,Vector3 end,out float distance)
        {
            distance=float.PositiveInfinity;
            var first=(Vector3I)((start.Min(end)-Vector3.One*.0001f)/64).Floor();
            var last=(Vector3I)((start.Max(end)+Vector3.One*.0001f)/64).Floor();
            for(int z=first.Z;z<=last.Z;z++)for(int y=first.Y;y<=last.Y;y++)for(int x=first.X;x<=last.X;x++)
            {
                var key=new Vector3I(x,y,z);if(!field.HasChunk(key))continue;
                var origin=(Vector3)key*64;
                if(Get(key).Raycast(start-origin,end-origin,out float hit))distance=Math.Min(distance,hit);
            }
            return float.IsFinite(distance);
        }
        public void Dispose(){cells.Clear();order.Clear();mesher.Dispose();}
    }
}
