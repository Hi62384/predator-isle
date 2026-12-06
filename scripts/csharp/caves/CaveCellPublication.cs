using Godot;
using System;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Caves;

/// <summary>A detached cell is assembled in bounded uploads before native collision and atomic visibility.</summary>
internal sealed class CaveCellPublication:IDisposable
{
    private MeshInstance3D? node;
    private readonly ArrayMesh mesh=new();
    private readonly StaticBody3D body;
    private readonly A parts,features;
    private readonly D water,frontiers;
    private readonly Material material;
    private readonly Func<Node3D,A,bool> attachFeatures;
    private readonly Action<Node3D,D> attachWater;
    private readonly Action<MeshInstance3D,D,Material> attachFrontiers;
    private readonly Variant[] faces;
    private int cursor,collisionCursor,featureCursor,frontierCursor;
    private bool waterReady;
    internal bool Complete {get;private set;}
    internal int UploadedParts=>cursor;
    internal int TotalParts=>parts.Count;
    internal string NextOperation=>cursor<parts.Count?"cell_mesh_upload":collisionCursor<parts.Count?"cell_collision_shape":
        featureCursor<features.Count?"cell_decoration":!waterReady?"cell_water":frontierCursor<faces.Length?"cell_frontier":"cell_mesh_finalize";
    internal CaveCellPublication(Vector3I key,D product,Material material,bool collision,bool shadows,
        Func<Node3D,A,bool> attachFeatures,Action<Node3D,D> attachWater,Action<MeshInstance3D,D,Material> attachFrontiers)
    {
        this.material=material;this.attachFeatures=attachFeatures;this.attachWater=attachWater;this.attachFrontiers=attachFrontiers;
        parts=product.TryGetValue("mesh_parts",out var split)?split.AsGodotArray():LegacyPart(product);
        features=product.TryGetValue("features",out var detail)?detail.AsGodotArray():new A();
        water=product.TryGetValue("water",out var waterData)?waterData.AsGodotDictionary():new D();
        frontiers=product.TryGetValue("frontiers",out var guards)?guards.AsGodotDictionary():new D();
        faces=new Variant[frontiers.Count];int i=0;foreach(var face in frontiers.Keys)faces[i++]=face;
        node=new MeshInstance3D{Position=(Vector3)key*64,
            CastShadow=shadows?GeometryInstance3D.ShadowCastingSetting.DoubleSided:GeometryInstance3D.ShadowCastingSetting.Off};
        body=new StaticBody3D{Name="CaveCollision",CollisionMask=0,CollisionLayer=collision?1u:0};node.AddChild(body);
    }
    private static A LegacyPart(D product)
    {
        // Compatibility for fixtures and pre-existing worker products. Live
        // requests always carry worker-prepared bounded mesh_parts.
        var arrays=product["arrays"].AsGodotArray();if(arrays.Count==0)return new A();
        return new A{new D{["arrays"]=arrays,["collision_faces"]=product.TryGetValue("collision_faces",out var faces)?faces:arrays[(int)Mesh.ArrayType.Vertex]}};
    }
    internal void Step()
    {
        if(Complete||node is null)return;
        if(cursor<parts.Count)
        {
            var part=parts[cursor].AsGodotDictionary();var arrays=part["arrays"].AsGodotArray();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,arrays);mesh.SurfaceSetMaterial(cursor,material);
            cursor++;return;
        }
        if(collisionCursor<parts.Count)
        {
            var part=parts[collisionCursor++].AsGodotDictionary();
            var physical=part["collision_faces"].AsVector3Array();
            if(physical.Length>0)body.AddChild(new CollisionShape3D{Shape=new ConcavePolygonShape3D{BackfaceCollision=true,Data=physical}});
            return;
        }
        if(featureCursor<features.Count)
        {
            using var single=new A{features[featureCursor++]};
            if(!attachFeatures(node,single))throw new InvalidOperationException("Cave biome feature material rejected");
            return;
        }
        if(!waterReady){waterReady=true;attachWater(node,water);return;}
        if(frontierCursor<faces.Length)
        {
            var face=faces[frontierCursor++];using var single=new D{[face]=frontiers[face]};attachFrontiers(node,single,material);return;
        }
        if(mesh.GetSurfaceCount()>0)node.Mesh=mesh;
        Complete=true;
    }
    internal MeshInstance3D Take()
    {
        if(!Complete||node is null)throw new InvalidOperationException("Incomplete cave publication");
        var result=node;node=null;return result;
    }
    public void Dispose()
    {
        if(node is not null){node.Free();node=null;mesh.Dispose();}
        foreach(var face in faces)face.Dispose();
    }
}
