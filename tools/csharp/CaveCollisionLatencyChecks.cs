using Godot;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using PredatorIsle.Caves;
using PredatorIsle.Terrain;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

/// <summary>Measures scene attachment of real saved production entrance collision,
/// separately from managed face assignment and native worker preparation.</summary>
internal static class CaveCollisionLatencyChecks
{
    internal static D Run(Node owner,Action<bool,string> require)
    {
        using var resource=ResourceLoader.Load<Resource>("res://data/caves/entrance_-131_198.res","",ResourceLoader.CacheMode.Ignore);
        var cells=CaveWorkload.ReadEntranceCells(resource);
        require(cells is not null&&cells.Count>0,"Saved production entrance collision is unavailable");
        var data=cells!.Select(value=>value.AsGodotDictionary())
            .OrderByDescending(cell=>cell["collision_faces"].AsVector3Array().Length).First();
        var faces=data["collision_faces"].AsVector3Array();
        require(faces.Length>3000,"Native collision probe must exercise a substantial production mesh");
        var rows=new A();
        using var preparation=TerrainPhysicsPreparation.IsSupported?new TerrainPhysicsPreparation():null;
        for(int iteration=0;iteration<4;iteration++)foreach(bool prepared in new[]{false,true})
        {
            var timer=Stopwatch.StartNew();
            using var shape=new ConcavePolygonShape3D{BackfaceCollision=true};shape.SetFaces(faces);
            TerrainPhysicsPreparation.InitializeShape(shape);
            double assignment=timer.Elapsed.TotalMilliseconds;timer.Restart();
            if(prepared&&preparation is not null)Task.Run(()=>preparation.Prepare(shape)).GetAwaiter().GetResult();
            double compilation=timer.Elapsed.TotalMilliseconds;
            var body=new StaticBody3D{CollisionLayer=1,CollisionMask=0};
            body.AddChild(new CollisionShape3D{Shape=shape});
            timer.Restart();owner.AddChild(body);double attachment=timer.Elapsed.TotalMilliseconds;
            require(shape.GetFaces().AsSpan().SequenceEqual(faces),"Preparing production native collision changed its triangles");
            rows.Add(new D{["iteration"]=iteration,["prepared"]=prepared,["faces_assignment_ms"]=assignment,
                ["native_preparation_ms"]=compilation,["scene_attachment_ms"]=attachment});
            body.Free();
        }
        return new D{["triangles"]=faces.Length/3,["cell"]=data["key"],["samples"]=rows,
            ["native_preparation_supported"]=preparation is not null,
            ["scope"]="Exact saved production entrance collider. Isolated main-thread scene attachment timing, not end-to-end terrain performance; first sample includes native allocator/JIT warm-up."};
    }
}
