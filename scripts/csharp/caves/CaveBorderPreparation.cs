using Godot;
using PredatorIsle.Terrain;
using System;
using System.Collections.Generic;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Caves;

/// <summary>
/// One hidden upload's compact border records. All decoded native arrays stay
/// temporary inside the unchanged classifier. This owner neither frees nodes
/// nor disposes borrowed meshes/materials; publication transfers each record
/// once to the terrain's existing active cache, and cancellation drops it.
/// </summary>
internal sealed class CaveBorderPreparation
{
    private readonly Dictionary<MeshInstance3D,ChunkTerrain.CaveBorderMesh> sources=new();
    private bool finished;
    internal IReadOnlyDictionary<MeshInstance3D,ChunkTerrain.CaveBorderMesh> Sources=>sources;
    internal int Count=>sources.Count;

    internal bool Prepare(MeshInstance3D node,D columns,D? surfaceArrays=null)
    {
        if(finished)throw new InvalidOperationException("A completed cave border staging owner cannot be reused.");
        if(!GodotObject.IsInstanceValid(node)||node.IsQueuedForDeletion()||node.Mesh is not ArrayMesh mesh)return false;
        if(node.Visible)throw new InvalidOperationException("Cave border preparation requires a hidden cell.");
        var key=node.GetMeta("cave_cell").AsVector3I();var column=new Vector2I(key.X,key.Z);
        // Match the visible path's ownership and exposure decisions before any
        // material inspection or SurfaceGetArrays call on an interior column.
        if(!columns.ContainsKey(column)||ChunkTerrain.ExposedCaveSides(columns,column)==0)
        {sources.Remove(node);return false;}
        if(sources.TryGetValue(node,out var source)&&source.Original==mesh)return true;
        sources.Remove(node);
        source=new ChunkTerrain.CaveBorderMesh(mesh);
        // A non-ground exposed cell retains only the negative material flags,
        // which the active cache also needs. No native arrays are read and the
        // same material scan is not repeated when the cell becomes visible.
        source.PrepareLocalBorders(surfaceArrays);
        sources.Add(node,source);
        return true;
    }

    internal int TransferTo(ChunkTerrain terrain,CaveSurfaceTransaction cut)
    {
        if(finished||!cut.committed)return 0;
        int transferred=0;
        try
        {
            foreach(var (node,source) in sources)
            {
                if(!GodotObject.IsInstanceValid(node)||node.IsQueuedForDeletion()||!cut.patches.Contains(node))continue;
                var key=node.GetMeta("cave_cell").AsVector3I();var column=new Vector2I(key.X,key.Z);
                if(!cut.columns.ContainsKey(column)||ChunkTerrain.ExposedCaveSides(cut.columns,column)==0)continue;
                if(terrain.AdoptPreparedCaveBorder(node,source))transferred++;
            }
            return transferred;
        }
        finally {Clear();}
    }

    internal void Clear()
    {
        sources.Clear();finished=true;
    }
}
