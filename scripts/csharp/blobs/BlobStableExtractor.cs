using Godot;
using System;
using System.Collections.Generic;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Blobs;

/// <summary>Conditions crossings before triangulation; final manifold normals belong to mesh integrity.</summary>
public partial class BlobStableExtractor : OrganicMeshExtractor
{
    private readonly Dictionary<long,int> managedEdges=new();
    private bool useManagedEdges;

    // The C# pipeline opts into a managed hot-path cache; inherited legacy
    // callers retain the original public Variant dictionary.
    internal D ExtractBlob(float[] values,Vector3I dims,Vector3 minimum,double cellSize,RefCounted? job)
    {
        managedEdges.Clear();useManagedEdges=true;
        try{return extract(values,dims,minimum,cellSize,job);}
        finally{managedEdges.Clear();useManagedEdges=false;}
    }
    public override int _edge(int first,int second)
    {
        int low=Math.Min(first,second),high=Math.Max(first,second);long key=(long)low*sample_count+high;if(useManagedEdges){if(managedEdges.TryGetValue(key,out int existing))return existing;}else if(edge_vertices.TryGetValue(key,out var cached))return cached.AsInt32();
        double a=field[low],b=field[high];float t=(float)Math.Clamp(a/(a-b),.035,.965);var point=_point(low).Lerp(_point(high),t);var normal=_gradient(low).Lerp(_gradient(high),t).Normalized();if(normal.LengthSquared()<.01)normal=Vector3.Up;
        int id=Vertices.Count;Vertices.Add(point);Normals.Add(normal);if(useManagedEdges)managedEdges[key]=id;else edge_vertices[key]=id;return id;
    }
    public override void _reconcile_normals() { /* Final oriented, area-weighted normals are computed once by mesh integrity. */ }
}
