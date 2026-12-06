using Godot;
using System.Collections.Generic;
using System.Linq;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Terrain;

public partial class ChunkTerrain
{
    // Exact finest-tile edges of the newly published columns. Adjacent
    // retained columns already own their lining and are not terrain rims.
    internal static Vector2I[] LocalCaveRimCells(D columns,IEnumerable<Vector2I> added,float size)
    {
        if(!float.IsFinite(size)||size<=0||size>64||64%size!=0)return System.Array.Empty<Vector2I>();
        int span=(int)(64/size);
        var cells=new HashSet<Vector2I>();
        foreach(var column in added)
        {
            if(!columns.ContainsKey(column))continue;
            foreach(var side in FlightSides)
            {
                if(columns.ContainsKey(column+side))continue;
                for(int i=0;i<span;i++)
                    cells.Add(new Vector2I(column.X*span+(side.X<0?-1:side.X>0?span:i),
                        column.Y*span+(side.Y<0?-1:side.Y>0?span:i)));
            }
        }
        return cells.OrderBy(cell=>cell.X).ThenBy(cell=>cell.Y).ToArray();
    }

    // A hidden upload may start before its exact rim is ready, but only
    // inside the existing bounded fine-preview window. This is not a
    // readiness certificate and never authorizes visual/physics changes.
    internal bool CanPrepareLocalCaveRim(D columns,IEnumerable<Vector2I> added,Vector3 point)
    {
        if(ringLayout is null||ringStream is null||!point.IsFinite())return false;
        var size=(float)ringLayout.BaseSize;
        if(size<=0||size>64||64%size!=0)return false;
        var center=new Vector2I(Mathf.FloorToInt(point.X/size),Mathf.FloorToInt(point.Z/size));
        var ahead=ringStream.FlightFocus;
        return LocalRimFitsPreviewWindow(LocalCaveRimCells(columns,added,size),center,ahead);
    }

    internal static bool LocalRimFitsPreviewWindow(IEnumerable<Vector2I> cells,Vector2I center,Vector2I ahead)
    {
        foreach(var cell in cells)
        {
            long Distance(Vector2I pivot)=>System.Math.Max(System.Math.Abs((long)cell.X-pivot.X),System.Math.Abs((long)cell.Y-pivot.Y));
            if(System.Math.Min(Distance(center),Distance(ahead))>FineRimRadius)return false;
        }
        return true;
    }

    // Never publish a temporary internal border against a coarse or morphed
    // preview. Its fine visual owner and real collision must both be ready.
    internal bool HasLocalCaveRimCoverage(D columns,IEnumerable<Vector2I> added)
    {
        if(ringLayout is null||columns.Count==0||!HasCaveRimCoverage(columns))return false;
        float size=(float)ringLayout.BaseSize;
        if(size<=0||size>64||64%size!=0)return false;
        var section=added.ToArray();
        if(section.Length==0||section.Any(column=>!columns.ContainsKey(column)))return false;
        foreach(var cell in LocalCaveRimCells(columns,section,size))
        {
            if(SurfaceAt(cell) is not {} surface||surface.Data.Patch.Key.Z!=0||!HasVisibleFineCell(cell))return false;
            if(flightNodes.TryGetValue(cell,out var drawn)&&
                (drawn.DrawVertices.Length==0||System.Array.Exists(drawn.Neighbors,neighbor=>neighbor is not null)))return false;
            if(!terrain_collision_enabled||CommittedPhysicalGround(cell)||flightPhysics?.Contains(cell)==true)continue;
            if(!flightNodes.TryGetValue(cell,out var preview)||
                preview.Node.GetNodeOrNull<StaticBody3D>("FlightGroundCollision") is not {} body||
                (body.CollisionLayer&1)==0||body.GetChildCount()==0||
                body.GetChild(0) is not CollisionShape3D shape||shape.Disabled||shape.Shape is null)return false;
        }
        return true;
    }
}
