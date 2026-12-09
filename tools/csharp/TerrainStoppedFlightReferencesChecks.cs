using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using PredatorIsle.Caves;
using PredatorIsle.Terrain;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

/// <summary>Terminal release after the render map changes without another middle-preview update.</summary>
internal static class TerrainStoppedFlightReferencesChecks
{
    internal static D Run(Action<bool,string> require)
    {
        const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
        var renderField=typeof(ChunkTerrain).GetField("committedRender",flags)!;
        var middleField=typeof(ChunkTerrain).GetField("middleState",flags)!;
        var previewField=typeof(ChunkTerrain).GetField("lastPreviewState",flags)!;
        var update=typeof(ChunkTerrain).GetMethod("UpdateMiddleSurface",flags)!;
        var release=typeof(ChunkTerrain).GetMethod("ReleaseFlightReferences",flags)!;
        var detach=typeof(ChunkTerrain).GetMethod("ReleaseLiveTerrainCollision",flags)!;
        using var host=new ChunkTerrain{nested_rings=true,_teleport_pending=true};
        using var stream=new CaveStreamer{host=host};
        using var cut=new CaveSurfaceTransaction();
        using var arrays=new A();arrays.Resize((int)Mesh.ArrayType.Max);
        Vector3[] faces={Vector3.Zero,Vector3.Right,Vector3.Back};
        arrays[(int)Mesh.ArrayType.Vertex]=faces;
        arrays[(int)Mesh.ArrayType.Index]=new[]{0,1,2};
        using var shape=new ConcavePolygonShape3D();shape.SetFaces(faces);
        using var shader=new Shader{Code="shader_type spatial; void fragment(){ALBEDO=vec3(0.4);}"};
        using var material=new ShaderMaterial{Shader=shader};
        using var image=Image.CreateEmpty(2,2,false,Image.Format.Rgba8);image.Fill(Colors.White);
        using var mask=ImageTexture.CreateFromImage(image);
        using var record=new D{["shape"]=shape,["material"]=material,["mask"]=mask};
        var patch=new TerrainRingLayout.Patch(Vector3I.Zero,32,TerrainRingLayout.Mask.None);
        var topology=new TerrainRingTopology().Get(1,false,TerrainRingLayout.Mask.None);
        var data=new TerrainRingMeshGeometry.Data(patch,topology,arrays,
            Array.Empty<byte>(),0,0,-1,Array.Empty<byte>(),0){PreparedGroundShape=shape};
        var retiredRender=new Dictionary<Vector3I,TerrainRingMeshGeometry.Data>{{patch.Key,data}};
        var currentRender=new Dictionary<Vector3I,TerrainRingMeshGeometry.Data>();
        try
        {
            cut.records.Add(record);cut.mask_texture=mask;
            host._cave_streamer=stream;stream._surface_transaction=cut;
            renderField.SetValue(host,retiredRender);
            // This calls the production state-capture path. A pending teleport
            // prevents starting new middle tiles; no scene, sampler, worker,
            // upload, or GPU initialization is needed to exercise the holder.
            update.Invoke(host,new object[]{Vector2I.Zero,false});
            var cached=(ITuple)middleField.GetValue(host)!;
            require(ReferenceEquals(cached[3],retiredRender)&&ReferenceEquals(cached[5],cut),
                "The real middle-preview update did not retain its current render and cave-cut identities");
            // CommitRings replaces this dictionary. A stop can occur before
            // UpdateMiddleSurface observes that publication or the changed cut.
            renderField.SetValue(host,currentRender);stream._surface_transaction=null;
            require(!ReferenceEquals(cached[3],renderField.GetValue(host))&&
                ReferenceEquals(((ITuple)middleField.GetValue(host)!)[5],cut),
                "The fixture did not retain the obsolete render map and cave transaction across publication");
            release.Invoke(host,null);
            require(middleField.GetValue(host) is null&&previewField.GetValue(host) is null&&
                ((Dictionary<Vector3I,TerrainRingMeshGeometry.Data>)renderField.GetValue(host)!).Count==0,
                "Stopped terrain retains an obsolete middle-preview render/transaction graph while its managed wrapper is held");
            require(retiredRender.Count==1&&ReferenceEquals(retiredRender[patch.Key],data)&&
                ReferenceEquals(data.PreparedGroundShape,shape)&&cut.records.Count==1&&
                ReferenceEquals(cut.mask_texture,mask)&&record.Count==3,
                "Terminal cache release mutated a borrowed render product or cave transaction");
            require(GodotObject.IsInstanceValid(shape)&&shape.GetFaces().SequenceEqual(faces)&&
                GodotObject.IsInstanceValid(material)&&ReferenceEquals(material.Shader,shader)&&
                GodotObject.IsInstanceValid(mask)&&mask.GetWidth()==2&&mask.GetHeight()==2,
                "Terminal cache release disposed or changed borrowed native resources");
            release.Invoke(host,null);
            // Nodes are not in the live tree here. The real terminal path
            // must remove body references even from detached pooled owners.
            using(var activeNode=new MeshInstance3D())
            using(var stagedNode=new MeshInstance3D())
            using(var pooledNode=new MeshInstance3D())
            {
                var nodes=new[]{activeNode,stagedNode,pooledNode};
                try
                {
                    foreach(var node in nodes)
                    {
                        var body=new StaticBody3D{Name="NearTerrainCollision",CollisionLayer=1,CollisionMask=1};
                        body.AddChild(new CollisionShape3D{Name="Heightfield",Shape=shape});node.AddChild(body);
                        TerrainCollision.SetFlightGround(node,shape,true);
                    }
                    host._active_chunks[Vector3I.Zero]=activeNode;
                    host._staged[Vector3I.Right]=stagedNode;host._chunk_pool.Add(pooledNode);
                    detach.Invoke(host,null);detach.Invoke(host,null);
                    foreach(var node in nodes)
                        require(node.GetNode<StaticBody3D>("NearTerrainCollision").CollisionLayer==0&&
                            node.GetNode<CollisionShape3D>("NearTerrainCollision/Heightfield").Shape is null&&
                            node.GetNode<CollisionShape3D>("FlightGroundCollision/Ground").Shape is null,
                            "Terminal cleanup retained native terrain or preview collision references.");
                    require(GodotObject.IsInstanceValid(shape)&&shape.GetFaces().SequenceEqual(faces),
                        "Terminal collision detachment disposed or changed a shared borrowed shape.");
                }
                finally
                {
                    host._active_chunks.Clear();host._staged.Clear();host._chunk_pool.Clear();
                    foreach(var node in nodes)node.Free();
                }
            }
            require(middleField.GetValue(host) is null&&cut.records.Count==1&&retiredRender.Count==1,
                "Repeated terminal reference release changed surviving borrowed owners");
            // Cancellation before collection must keep the old records alive,
            // then clear the transaction's own outer references without
            // disposing a borrowed collision/material resource.
            using(var abandoned=new CaveSurfaceTransaction())
            {
                abandoned.records.Add(record);abandoned.mask_texture=mask;
                var ticket=new CaveParentCollisionPreparation.Ticket(new Shape3D[]{shape});
                require(!ticket.Batchable,"A parent retirement ticket unexpectedly opted into detached-cell batching");
                ticket.RetireTransaction(abandoned);ticket.RetireTransaction(abandoned);
                require(ticket.Cancelled&&abandoned.records.Count==1&&ticket.Shapes.Length==1,
                    "Cancellation released a native transaction before collection");
                ticket.Finish(false);
                require(ticket.Complete&&ticket.Shapes.Length==0&&abandoned.records.Count==0&&abandoned.mask_texture is null,
                    "Retired native ticket retained its abandoned transaction");
                ticket.RetireTransaction(abandoned);
                require(record.Count==3&&GodotObject.IsInstanceValid(shape)&&GodotObject.IsInstanceValid(mask),
                    "Abandonment mutated shared records or disposed borrowed resources");
            }
            return new D{["retired_native_transaction_released"]=true,["obsolete_render_map_released"]=true,["obsolete_cave_cut_released"]=true,
                ["borrowed_shape_material_mask_valid"]=true,["collection_required_for_assertions"]=false,
                ["scope"]="Production middle-preview capture followed by a replaced render map; terminal private-holder release with managed host/old graph/resources deliberately retained. Does not establish native-crash causality."};
        }
        finally
        {
            // This also runs after the expected pre-fix assertion failure.
            stream._surface_transaction=null;host._cave_streamer=null;
            release.Invoke(host,null);middleField.SetValue(host,null);
            cut.ReleaseOwnedReferences();stream.shutdown();stream.Free();host.Free();
            GC.KeepAlive(retiredRender);GC.KeepAlive(data);GC.KeepAlive(cut);
        }
    }
}
