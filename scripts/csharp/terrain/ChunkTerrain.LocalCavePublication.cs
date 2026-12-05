using Godot;
using System.Collections.Generic;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Terrain;

public partial class ChunkTerrain
{
    // A temporary internal border between completed and unfinished portal
    // columns must not inherit a distant, low-resolution terrain owner.
    // Existing complete-mouth publication retains its original policy.
    internal bool HasLocalCaveRimCoverage(D columns,IEnumerable<Vector2I> added)
    {
        if(ringLayout is null||columns.Count==0||!HasCaveRimCoverage(columns))return false;
        double size=ringLayout.BaseSize;
        if(size<=0||size>64||64%size!=0)return false;
        int span=(int)(64/size);
        foreach(var column in added)
        {
            if(!columns.ContainsKey(column))return false;
            foreach(var side in FlightSides)
            {
                if(columns.ContainsKey(column+side))continue;
                for(int i=0;i<span;i++)
                {
                    var cell=new Vector2I(column.X*span+(side.X<0?-1:side.X>0?span:i),
                        column.Y*span+(side.Y<0?-1:side.Y>0?span:i));
                    if(SurfaceAt(cell) is not {} surface||surface.Data.Patch.Key.Z!=0||!HasVisibleFineCell(cell))return false;
                    if(!terrain_collision_enabled||CommittedPhysicalGround(cell)||flightPhysics?.Contains(cell)==true)continue;
                    if(!flightNodes.TryGetValue(cell,out var preview)||
                        preview.Node.GetNodeOrNull<StaticBody3D>("FlightGroundCollision") is not {} body||
                        (body.CollisionLayer&1)==0||body.GetChildCount()==0||
                        body.GetChild(0) is not CollisionShape3D shape||shape.Disabled||shape.Shape is null)return false;
                }
            }
        }
        return true;
    }
}
