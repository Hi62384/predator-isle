using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using PredatorIsle.Caves;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

internal static class CaveComputeGeometryChecks
{
    internal static D Compare(CaveField field,A first,A second,Vector3 origin,Action<bool,string> require,bool exactOrder=false)
    {
        var a=first[(int)Mesh.ArrayType.Vertex].AsVector3Array();var b=second[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        var reference=CaveMeshIntegrityChecks.Inspect(field,first,origin,require);
        var candidate=CaveMeshIntegrityChecks.Inspect(field,second,origin,require);
        float difference=0;D? details=null;
        if(exactOrder)
        {
            require(a.Length==b.Length,"GPU changed ordinary near-world triangle count");
            for(int i=0;i<Math.Min(a.Length,b.Length);i++)difference=Math.Max(difference,a[i].DistanceTo(b[i]));
        }
        else{details=SurfaceDifferenceDetails(a,b);difference=details["maximum_m"].AsSingle();}
        float tolerance=Math.Max(.04f,CoordinatePrecision(origin)*4);
        require(difference<=tolerance,"CPU/GPU final surfaces differ by "+difference+"m (allowed "+tolerance+"m)");
        for(int axis=0;axis<3;axis++)foreach(float coordinate in new[]{0f,64f})
            require(a.Where(p=>p[axis]==coordinate).ToHashSet().SetEquals(b.Where(p=>p[axis]==coordinate)),"GPU changed a canonical chunk-face crossing");
        var firstTopology=Topology(a);var secondTopology=Topology(b);
        require(firstTopology==secondTopology,"GPU changed surface component count or Euler characteristic");
        var report=new D{["cpu_integrity"]=reference,["gpu_integrity"]=candidate,["maximum_surface_difference_m"]=difference,
            ["difference_tolerance_m"]=tolerance,["components"]=firstTopology.Components,["euler_characteristic"]=firstTopology.Euler};
        if(details is not null)report["surface_samples"]=details;
        return report;
    }
    private static (int Components,int Euler) Topology(Vector3[] vertices)
    {
        var ids=new Dictionary<Vector3,int>();var parents=new List<int>();var edges=new HashSet<(int,int)>();
        int Id(Vector3 point)
        {if(!ids.TryGetValue(point,out int id)){id=ids.Count;ids.Add(point,id);parents.Add(id);}return id;}
        int Root(int id)
        {while(parents[id]!=id){parents[id]=parents[parents[id]];id=parents[id];}return id;}
        void Link(int a,int b)
        {edges.Add(a<b?(a,b):(b,a));int x=Root(a),y=Root(b);if(x!=y)parents[x]=y;}
        for(int i=0;i<vertices.Length;i+=3)
        {int a=Id(vertices[i]),b=Id(vertices[i+1]),c=Id(vertices[i+2]);Link(a,b);Link(b,c);Link(c,a);}
        var roots=new HashSet<int>();for(int i=0;i<parents.Count;i++)roots.Add(Root(i));
        return(roots.Count,ids.Count-edges.Count+vertices.Length/3);
    }
    internal static float SurfaceDifference(Vector3[] first,Vector3[] second)
        =>SurfaceDifferenceDetails(first,second)["maximum_m"].AsSingle();
    internal static D SurfaceDifferenceDetails(Vector3[] first,Vector3[] second)
    {
        var forward=DirectedDifference(first,second);var reverse=DirectedDifference(second,first);
        return new D{["maximum_m"]=Math.Max(forward["maximum_m"].AsSingle(),reverse["maximum_m"].AsSingle()),
            ["first_to_second"]=forward,["second_to_first"]=reverse};
    }

    private static Vector3I Bin(Vector3 p)=>new((int)MathF.Floor(p.X/4),(int)MathF.Floor(p.Y/4),(int)MathF.Floor(p.Z/4));
    private static D DirectedDifference(Vector3[] source,Vector3[] target)
    {
        var bins=new Dictionary<Vector3I,List<int>>();
        for(int i=0;i<target.Length;i+=3)
        {
            var a=target[i];var b=target[i+1];var c=target[i+2];
            var low=Bin(a.Min(b).Min(c)-Vector3.One*.5f);var high=Bin(a.Max(b).Max(c)+Vector3.One*.5f);
            for(int z=low.Z;z<=high.Z;z++)for(int y=low.Y;y<=high.Y;y++)for(int x=low.X;x<=high.X;x++)
            {
                var key=new Vector3I(x,y,z);
                if(!bins.TryGetValue(key,out var list)){list=new();bins.Add(key,list);}list.Add(i);
            }
        }
        float maximum=0;Vector3 worst=default,nearest=default;int targetIndex=-1;
        var points=source.ToHashSet();
        for(int i=0;i<source.Length;i+=3)points.Add((source[i]+source[i+1]+source[i+2])/3);
        foreach(var point in points)
        {
            float distance=float.PositiveInfinity;Vector3 closest=default;int closestIndex=-1;
            if(bins.TryGetValue(Bin(point),out var candidates))
                foreach(int i in candidates)
                {
                    var candidate=Closest(point,target[i],target[i+1],target[i+2]);float measured=point.DistanceSquaredTo(candidate);
                    if(measured<distance){distance=measured;closest=candidate;closestIndex=i;}
                }
            if(distance>maximum){maximum=distance;worst=point;nearest=closest;targetIndex=closestIndex;}
        }
        return new D{["maximum_m"]=MathF.Sqrt(maximum),["sample"]=worst,["nearest"]=nearest,
            ["sample_is_vertex"]=Array.IndexOf(source,worst)>=0,["target_triangle_start"]=targetIndex,
            ["target_triangle"]=targetIndex<0?System.Array.Empty<Vector3>():new[]{target[targetIndex],target[targetIndex+1],target[targetIndex+2]}};
    }
    private static Vector3 Closest(Vector3 point,Vector3 a,Vector3 b,Vector3 c)
    {
        var ab=b-a;var bc=c-b;var ca=a-c;var normal=ab.Cross(c-a);float area=normal.LengthSquared();
        if(area>1e-20f)
        {
            var projected=point-normal*(normal.Dot(point-a)/area);
            if(normal.Dot(ab.Cross(projected-a))>=0&&normal.Dot(bc.Cross(projected-b))>=0&&normal.Dot(ca.Cross(projected-c))>=0)return projected;
        }
        Vector3 Segment(Vector3 from,Vector3 to)
        {var edge=to-from;return from+edge*Math.Clamp((point-from).Dot(edge)/Math.Max(edge.LengthSquared(),1e-20f),0,1);}
        var first=Segment(a,b);var second=Segment(b,c);var third=Segment(c,a);
        if(point.DistanceSquaredTo(second)<point.DistanceSquaredTo(first))first=second;
        return point.DistanceSquaredTo(third)<point.DistanceSquaredTo(first)?third:first;
    }

    internal static float CoordinatePrecision(Vector3 origin)
    {
        float magnitude=Math.Max(Math.Abs(origin.X)+64,Math.Max(Math.Abs(origin.Y)+64,Math.Abs(origin.Z)+64));
        return MathF.BitIncrement(magnitude)-magnitude;
    }

    internal static async Task<D> PhysicsParity(Node host,A first,A second,Vector3 origin,Action<bool,string> require)
    {
        var fixture=new Node3D{Name="ComputeCollisionParity",Position=origin};host.AddChild(fixture);
        var shapes=new List<ConcavePolygonShape3D>();
        var cpu=first[(int)Mesh.ArrayType.Vertex].AsVector3Array();var gpu=second[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        for(int index=0;index<2;index++)
        {
            var shape=new ConcavePolygonShape3D{BackfaceCollision=false};shape.SetFaces(index==0?cpu:gpu);shapes.Add(shape);
            var body=new StaticBody3D{CollisionLayer=1u<<index,CollisionMask=0};body.AddChild(new CollisionShape3D{Shape=shape});fixture.AddChild(body);
        }
        int rays=0,matched=0;float maximum=0,minimumNormal=1;
        try
        {
            for(int i=0;i<3;i++)await host.ToSignal(host.GetTree(),SceneTree.SignalName.PhysicsFrame);
            var state=fixture.GetWorld3D().DirectSpaceState;
            foreach(var vertices in new[]{cpu,gpu})
            {
                int stride=Math.Max(1,vertices.Length/3/128)*3;
                for(int i=0;i<vertices.Length;i+=stride)
                {
                    var a=vertices[i];var b=vertices[i+1];var c=vertices[i+2];
                    var normal=(c-a).Cross(b-a).Normalized();var center=(a+b+c)/3+origin;
                    using var left=PhysicsRayQueryParameters3D.Create(center+normal,center-normal*.5f,1);
                    using var right=PhysicsRayQueryParameters3D.Create(center+normal,center-normal*.5f,2);
                    var firstHit=state.IntersectRay(left);var secondHit=state.IntersectRay(right);rays++;
                    require((firstHit.Count==0)==(secondHit.Count==0),"CPU/GPU native physics ray hit/miss differs");
                    if(firstHit.Count==0||secondHit.Count==0)continue;matched++;
                    float distance=firstHit["position"].AsVector3().DistanceTo(secondHit["position"].AsVector3());maximum=Math.Max(maximum,distance);
                    minimumNormal=Math.Min(minimumNormal,firstHit["normal"].AsVector3().Dot(secondHit["normal"].AsVector3()));
                }
            }
            require(matched>100,"Compute collision parity did not hit enough actual native mesh faces");
            require(maximum<=Math.Max(.05f,CoordinatePrecision(origin)*4),"CPU/GPU native collision surfaces differ by "+maximum+"m");
            require(minimumNormal>.75f,"CPU/GPU native collision surface normals diverge");
            return new D{["rays"]=rays,["matched_hits"]=matched,["maximum_hit_difference_m"]=maximum,["minimum_normal_dot"]=minimumNormal,
                ["scope"]="Native physics server rays against both final concave triangle collision shapes with backface collision disabled"};
        }
        finally
        {
            fixture.QueueFree();await host.ToSignal(host.GetTree(),SceneTree.SignalName.PhysicsFrame);
            foreach(var shape in shapes)shape.Dispose();
        }
    }
}
