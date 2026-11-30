using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace PredatorIsle.Terrain;

/// <summary>
/// Publishes already prepared exact ground independently of the visual upload
/// budget. At most the two current/ahead 3x3 footprints are retained; a cave cut
/// or committed physical owner removes the corresponding temporary support.
/// </summary>
internal sealed class TerrainFlightPhysics(Node3D owner) : IDisposable
{
    internal readonly record struct Ground(Vector3 Origin,ConcavePolygonShape3D Shape,long Revision);
    private sealed record Support(Node3D Node,long Revision);
    private readonly Dictionary<Vector2I,Support> support=new();
    private long source=long.MinValue;
    private bool disposed;
    internal int Count=>support.Count;
    internal bool Contains(Vector2I cell)=>support.ContainsKey(cell);

    internal void Update(Vector2I center,Vector2I ahead,long sourceRevision,bool enabled,
        Func<Vector2I,bool> required,Func<Vector2I,Ground?> available)
    {
        ObjectDisposedException.ThrowIf(disposed,this);
        var interest=new HashSet<Vector2I>();
        if(enabled)foreach(var anchor in new[]{center,ahead})
            for(int z=-1;z<=1;z++)for(int x=-1;x<=1;x++)interest.Add(anchor+new Vector2I(x,z));
        foreach(var cell in support.Keys.ToArray())
            if(source!=sourceRevision||!interest.Contains(cell)||!required(cell))Remove(cell);
        source=sourceRevision;
        foreach(var cell in interest)
        {
            if(!required(cell)||available(cell) is not {} data)continue;
            if(support.TryGetValue(cell,out var previous)&&previous.Revision==data.Revision)continue;
            Node3D node;
            if(previous is not null)node=previous.Node;
            else{node=new Node3D();owner.AddChild(node);}
            node.Position=data.Origin;
            TerrainCollision.SetFlightGround(node,data.Shape,true);
            support[cell]=new Support(node,data.Revision);
        }
    }

    private void Remove(Vector2I cell)
    {
        if(!support.Remove(cell,out var old)||!GodotObject.IsInstanceValid(old.Node))return;
        TerrainCollision.SetFlightGround(old.Node,null,false);
        old.Node.GetNode<CollisionShape3D>("FlightGroundCollision/Ground").Shape=null;
        old.Node.QueueFree();
    }

    public void Dispose()
    {
        if(disposed)return;disposed=true;
        foreach(var cell in support.Keys.ToArray())Remove(cell);
    }
}
