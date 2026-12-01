using Godot;
using System;
using System.Linq;
using PredatorIsle.Caves;
using PredatorIsle.Terrain;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

internal static class CaveEntranceInterestChecks
{
    internal static void Run(Action<bool,string> require)
    {
        using var host=new ChunkTerrain{nested_rings=false};
        using var stream=new CaveStreamer{configuration=GD.Load<Resource>("res://config/caves/cave_settings.tres"),host=host};
        try
        {
        var left=new D{[new Vector2I(23,0)]=true,[new Vector2I(23,1)]=true};
        var right=new D{[new Vector2I(24,0)]=true,[new Vector2I(24,1)]=true};
        D Mouth(float x,D columns)=>new(){["point"]=new Vector3(x,25,32),["columns"]=columns};
        var mouths=new A{Mouth(1496,left),Mouth(1576,right)};
        stream._bundle=new D{["entrances"]=mouths};
        foreach(float y in new[]{25f,-75f,-500f,-1000f,1525f})
        {
            var point=new Vector3(1536,y,32);var selected=stream.nearby_columns(point);
            require(selected.Count==2&&left.Keys.All(selected.ContainsKey),
                "Nearest independent mouth was coupled to another unpublished entrance at height "+y);
            // Discovery ordering must not remove an otherwise admitted mouth.
            stream._bundle["entrances"]=new A{mouths[1],mouths[0]};
            var reversed=stream.nearby_columns(point);
            require(reversed.RecursiveEqual(selected),"Nearby entrance union depends on discovery order");
            stream._bundle["entrances"]=mouths;
            stream._surface_columns=selected;
            stream._surface_transaction=new CaveSurfaceTransaction{committed=true};
            var next=stream.nearby_columns(point);
            require(next.Count==4&&left.Keys.All(next.ContainsKey)&&right.Keys.All(next.ContainsKey),
                "The next independent entrance was permanently suppressed after the first published");
            stream._surface_transaction=null;stream._surface_columns=new D();
        }
        stream._surface_columns=left;stream._surface_transaction=new CaveSurfaceTransaction{committed=true};
        var distantPublished=stream.nearby_columns(new Vector3(900,-500,32));
        require(distantPublished.Count==4&&left.Keys.All(distantPublished.ContainsKey)&&right.Keys.All(distantPublished.ContainsKey),
            "A published mouth outside the retention envelope permanently suppressed the next eligible exit");
        stream._surface_transaction=null;stream._surface_columns=new D();
        var large=new D();for(int i=0;i<64;i++)large[new Vector2I(100+i,100)]=true;
        // The nearest small mouth stays admitted. A larger candidate that
        // cannot fit must not abort consideration of another small mouth.
        stream._bundle["entrances"]=new A{Mouth(1535,left),Mouth(1534,large),Mouth(1533,right)};
        var initial=stream.nearby_columns(new Vector3(1536,-500,32));
        require(initial.Count==2&&left.Keys.All(initial.ContainsKey),"The nearest small entrance was not admitted first");
        stream._surface_columns=initial;stream._surface_transaction=new CaveSurfaceTransaction{committed=true};
        var bounded=stream.nearby_columns(new Vector3(1536,-500,32));
        require(bounded.Count==4&&left.Keys.All(bounded.ContainsKey)&&right.Keys.All(bounded.ContainsKey),
            "An over-budget mouth suppressed other valid nearby entrances");
        require(bounded.Count<=64,"Combined entrance mask exceeded its immutable surface budget");
        stream._surface_transaction=null;stream._surface_columns=new D();
        var west=new D();var east=new D();
        for(int i=0;i<33;i++){west[new Vector2I(200+i,0)]=true;east[new Vector2I(300+i,0)]=true;}
        var westMouth=Mouth(1496,west);var eastMouth=Mouth(1576,east);
        stream._bundle["entrances"]=new A{eastMouth,westMouth};
        var tie=stream.nearby_columns(new Vector3(1536,-500,32));
        stream._bundle["entrances"]=new A{westMouth,eastMouth};
        require(tie.Count==33&&tie.RecursiveEqual(stream.nearby_columns(new Vector3(1536,-500,32))),
            "Equal-distance mouths exceeding the shared budget depend on discovery order");
        }
        finally{stream.Free();host.Free();}
    }
}
