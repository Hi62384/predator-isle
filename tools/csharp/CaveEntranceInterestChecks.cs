using Godot;
using System;
using System.Collections.Generic;
using System.Collections;
using System.Linq;
using System.Reflection;
using PredatorIsle.Caves;
using PredatorIsle.Terrain;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

internal static class CaveEntranceInterestChecks
{
    internal static void Run(Action<bool,string> require,Node? renderParent=null)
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
        var partial=new D{[new Vector2I(23,0)]=true};
        var retainedPartial=stream.RetainedSurfaceColumns(new Vector3(1496,25,32),partial,true);
        require(retainedPartial.RecursiveEqual(partial),
            "A nearby partially published mouth was not retained exactly as committed");
        require(stream.RetainedSurfaceColumns(new Vector3(1496,25,32),partial,false).Count==0,
            "An uncommitted mouth was treated as a published surface");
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
        CheckBlockedRimLookahead(require,renderParent??((SceneTree)Engine.GetMainLoop()).CurrentScene);
    }

    private static void CheckBlockedRimLookahead(Action<bool,string> require,Node renderParent)
    {
        using var host=new ChunkTerrain{nested_rings=true};
        using var stream=new CaveStreamer{configuration=GD.Load<Resource>("res://config/caves/cave_settings.tres"),host=host};
        using var arrays=new A();arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex]=new[]{Vector3.Zero,Vector3.Right*160,Vector3.Back*160,new Vector3(160,0,160)};
        var topology=new TerrainRingTopology().Get(1,false,TerrainRingLayout.Mask.None);
        arrays[(int)Mesh.ArrayType.Index]=topology.Indices.ToArray();
        var layoutField=typeof(ChunkTerrain).GetField("ringLayout",BindingFlags.Instance|BindingFlags.NonPublic)!;
        var renderField=typeof(ChunkTerrain).GetField("committedRender",BindingFlags.Instance|BindingFlags.NonPublic)!;
        var flightField=typeof(ChunkTerrain).GetField("flightNodes",BindingFlags.Instance|BindingFlags.NonPublic)!;
        var flightType=typeof(ChunkTerrain).GetNestedType("FlightTile",BindingFlags.NonPublic)!;
        var flights=(IDictionary)flightField.GetValue(host)!;
        var displayed=new List<MeshInstance3D>();
        var fineTopology=new TerrainRingTopology().Get(32,false,TerrainRingLayout.Mask.None);
        using var fineArrays=new A();fineArrays.Resize((int)Mesh.ArrayType.Max);
        fineArrays[(int)Mesh.ArrayType.Vertex]=Enumerable.Range(0,33*33).Select(i=>new Vector3(i%33,0,i/33)).ToArray();
        fineArrays[(int)Mesh.ArrayType.Index]=fineTopology.Indices.ToArray();
        using var fineMesh=new ArrayMesh();fineMesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,fineArrays);
        layoutField.SetValue(host,new TerrainRingLayout(32,1,4000));
        void PublishThrough(int lastX)
        {
            // Coarse published ownership alone cannot certify a canonical
            // rim. Install actual visible, unmorphed one-metre flight meshes
            // as the runtime's dedicated rim publication now does.
            var published=new Dictionary<Vector3I,TerrainRingMeshGeometry.Data>();
            for(int z=-1;z<=0;z++)for(int x=-1;x<=lastX;x++)
            {
                var patch=new TerrainRingLayout.Patch(new Vector3I(x,z,1),160,default);
                published[patch.Key]=new TerrainRingMeshGeometry.Data(patch,topology,arrays,
                    Array.Empty<byte>(),0,0,-1,Array.Empty<byte>(),0);
            }
            renderField.SetValue(host,published);
            flights.Clear();foreach(var node in displayed)node.Free();displayed.Clear();
            require(!host.HasCaveRimCoverage(Column(0)),
                "A coarse published terrain owner incorrectly satisfied the canonical entrance rim.");
            for(int z=-5;z<5;z++)for(int x=-5;x<(lastX+1)*5;x++)
            {
                var cell=new Vector2I(x,z);
                var patch=new TerrainRingLayout.Patch(new Vector3I(x,z,0),32,default);
                var data=new TerrainRingMeshGeometry.Data(patch,fineTopology,fineArrays,
                    Array.Empty<byte>(),0,0,-1,Array.Empty<byte>(),0);
                var node=new MeshInstance3D{Mesh=fineMesh,Position=new Vector3(x*32,0,z*32)};
                renderParent.AddChild(node);displayed.Add(node);
                var tile=Activator.CreateInstance(flightType,node,data)!;
                flightType.GetProperty("CanonicalRim")!.SetValue(tile,true);
                flights.Add(cell,tile);
            }
        }
        D Column(int x)=>new(){[new Vector2I(x,0)]=true};
        D Mouth(float x,int column)=>new(){["point"]=new Vector3(x,25,32),["columns"]=Column(column)};
        try
        {
            PublishThrough(0);
            stream._bundle=new D{["entrances"]=new A{Mouth(32,0),Mouth(96,1),Mouth(300,4),Mouth(500,7)}};
            byte[] originalMap=GD.VarToBytes(stream._bundle);
            var firstAndReady=Column(0);firstAndReady[new Vector2I(1,0)]=true;
            require(host.HasCaveRimCoverage(firstAndReady)&&!host.HasCaveRimCoverage(Column(4)),
                "Rim lookahead fixture did not cover the next mouth while leaving the later mouth unsupported");
            var admitted=stream.nearby_columns(Vector3.Zero);
            require(admitted.Count==1&&admitted.ContainsKey(Vector2I.Zero),
                "Looking ahead at a missing rim coupled another opening into the current publication");
            require(stream.PendingRimColumns.Count==2&&stream.PendingRimColumns.ContainsKey(Vector2I.Zero)&&
                stream.PendingRimColumns.ContainsKey(new Vector2I(4,0))&&
                !stream.PendingRimColumns.ContainsKey(new Vector2I(1,0))&&!stream.PendingRimColumns.ContainsKey(new Vector2I(7,0)),
                "An already-covered next mouth hid the first actually missing rim or requested multiple new rims");
            var pending=stream.PendingRimColumns;
            require(stream.nearby_columns(Vector3.Zero).RecursiveEqual(admitted)&&ReferenceEquals(pending,stream.PendingRimColumns),
                "Unchanged first-missing-rim lookahead invalidated priority identity or changed mouth admission");
            PublishThrough(2);
            require(host.HasCaveRimCoverage(Column(4))&&!host.HasCaveRimCoverage(Column(7)),
                "Rim progression fixture did not resolve exactly the first missing support");
            require(stream.nearby_columns(Vector3.Zero).RecursiveEqual(admitted)&&stream.PendingRimColumns.Count==2&&
                stream.PendingRimColumns.ContainsKey(new Vector2I(7,0))&&!stream.PendingRimColumns.ContainsKey(new Vector2I(4,0)),
                "Resolving one rim did not advance bounded support demand independently of mouth publication");
            require(originalMap.AsSpan().SequenceEqual(GD.VarToBytes(stream._bundle)),
                "Rim lookahead mutated the canonical entrance map");
        }
        finally{flights.Clear();foreach(var node in displayed)node.Free();stream.Free();host.Free();}
    }
}
