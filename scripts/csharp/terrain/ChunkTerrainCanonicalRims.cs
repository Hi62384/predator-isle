using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using PredatorIsle.Caves;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Terrain;

public partial class ChunkTerrain
{
    private readonly HashSet<Vector2I> canonicalCaveRims=new();
    private int fineCoverageSize=8;
    private sealed record RimSuppression(Material? Original,ShaderMaterial Replacement);
    private readonly Dictionary<MeshInstance3D,RimSuppression> rimSuppressedOwners=new();

    internal static Vector2I[] CanonicalCaveRimCells(D columns,float size)
    {
        if(size<=0||size>64||64%size!=0)return Array.Empty<Vector2I>();
        int span=(int)(64/size);var result=new HashSet<Vector2I>();
        foreach(var raw in columns.Keys)
        {
            var column=raw.AsVector2I();
            foreach(var side in FlightSides)
            {
                if(columns.ContainsKey(column+side))continue;
                for(int i=0;i<span;i++)result.Add(new Vector2I(
                    column.X*span+(side.X<0?-1:side.X>0?span:i),
                    column.Y*span+(side.Y<0?-1:side.Y>0?span:i)));
            }
        }
        return result.OrderBy(p=>p.Y).ThenBy(p=>p.X).ToArray();
    }

    internal void RefreshCanonicalCaveRims(CaveStreamer[] streams)
    {
        if(ringLayout is null)return;
        var required=new HashSet<Vector2I>();
        float size=(float)ringLayout.BaseSize;
        foreach(var stream in streams)
        {
            if(stream._surface_transaction is {committed:true} cut)
                required.UnionWith(CanonicalCaveRimCells(cut.columns,size));
            // The first nearby mouth starts hidden extraction before it has
            // a published cut or a lookahead request. Its reserved columns
            // already require the complete rim needed by publication.
            required.UnionWith(CanonicalCaveRimCells(stream._detail_columns,size));
            required.UnionWith(CanonicalCaveRimCells(stream.PendingRimColumns,size));
        }
        if(canonicalCaveRims.SetEquals(required))return;
        canonicalCaveRims.Clear();canonicalCaveRims.UnionWith(required);
        previewNeedsRetry=true;
        // These are explicit geometry dependencies, including a stationary
        // player's complete entrance rim, rather than a moving flight guess.
        ringStream?.RequireUrgentCaveRims(canonicalCaveRims);
        ResizeFlightMaskForRims();
    }
    private void ResizeFlightMaskForRims()
    {
        if(flightMask is null||flightTexture is null)return;
        // Coordinate tags still reject unrelated wrapped cells. Grow only
        // while entrance residency requires it; ordinary terrain retains its
        // original tiny 8 x 8 coverage texture and update cost.
        var cells=canonicalCaveRims.Concat(flightNodes.Keys).Distinct().ToArray();
        int next=8;
        while(next<512&&cells.Select(p=>(p.X&(next-1),p.Y&(next-1))).Distinct().Count()!=cells.Length)next*=2;
        if(next==fineCoverageSize)return;
        fineCoverageSize=next;
        flightMask.Resize(next,next,Image.Interpolation.Nearest);flightMask.Fill(Colors.Transparent);
        foreach(var cell in flightNodes.Keys)SetFlightCell(cell,true);
        flightTexture.SetImage(flightMask);
    }
    private bool HasExactCaveRim(Vector2I cell)
    {
        if(!flightNodes.TryGetValue(cell,out var tile)||!tile.CanonicalRim||
            !GodotObject.IsInstanceValid(tile.Node)||!tile.Node.IsInsideTree()||tile.Node.IsQueuedForDeletion()||
            tile.Node.Mesh is null||tile.Node.Layers==0||!tile.Node.IsVisibleInTree())return false;
        return tile.Source.Patch.Size/(tile.Source.Topology.Axis.Length-1)<=1.000001&&
            tile.Neighbors.All(neighbor=>neighbor is null);
    }

    private void UpdateCanonicalRimOwnership()
    {
        foreach(var (node,suppression) in rimSuppressedOwners.ToArray())
        {
            if(!GodotObject.IsInstanceValid(node)){rimSuppressedOwners.Remove(node);continue;}
            var key=node.GetMeta("tile",new Vector3I(int.MaxValue,int.MaxValue,-1)).AsVector3I();
            var cell=new Vector2I(key.X,key.Y);
            bool stillOwns=key.Z==0&&canonicalCaveRims.Contains(cell)&&flightNodes.ContainsKey(cell)&&
                _active_chunks.TryGetValue(key,out var current)&&current.AsGodotObject()==node;
            if(stillOwns)continue;
            var draw=node.GetNodeOrNull<MeshInstance3D>("TerrainGrid")??node;
            // Retirement can clear a mesh before the queued node is freed.
            // Its rendering instance then has no surface material slots.
            if(!draw.IsQueuedForDeletion()&&draw.Mesh is { } mesh&&mesh.GetSurfaceCount()>0&&
                draw.GetSurfaceOverrideMaterial(0)==suppression.Replacement)
                draw.SetSurfaceOverrideMaterial(0,suppression.Original);
            rimSuppressedOwners.Remove(node);
        }
        foreach(var cell in canonicalCaveRims)
        {
            if(!HasExactCaveRim(cell)||!_active_chunks.TryGetValue(new Vector3I(cell.X,cell.Y,0),out var value))continue;
            var node=value.As<MeshInstance3D>();
            if(rimSuppressedOwners.ContainsKey(node))continue;
            var draw=node.GetNodeOrNull<MeshInstance3D>("TerrainGrid")??node;
            if(draw.Mesh is null||draw.Mesh.GetSurfaceCount()==0)continue;
            var original=draw.GetSurfaceOverrideMaterial(0);
            if((original??draw.Mesh.SurfaceGetMaterial(0)) is not ShaderMaterial source)continue;
            var replacement=(ShaderMaterial)source.Duplicate();
            replacement.SetShaderParameter("flight_cell_size",chunk_size);
            replacement.SetShaderParameter("flight_coverage",flightTexture!);
            replacement.SetShaderParameter("middle_coverage",middleTexture!);
            draw.SetSurfaceOverrideMaterial(0,replacement);
            rimSuppressedOwners.Add(node,new(original,replacement));
        }
    }
    private void ReleaseCanonicalRimReferences()
    {
        canonicalCaveRims.Clear();
        UpdateCanonicalRimOwnership();
        rimSuppressedOwners.Clear();
    }
}
