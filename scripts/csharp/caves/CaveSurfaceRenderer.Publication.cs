using Godot;
using System;
using System.Collections.Generic;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Caves;

public partial class CaveSurfaceRenderer
{
    /// <summary>Retains hidden entrance ownership until all bounded native uploads have finished.</summary>
    internal sealed class Publication:IDisposable
    {
        private readonly CaveSurfaceRenderer renderer;
        private readonly Vector3I key;
        private readonly D sources,water,frontiers;
        private readonly A parts,collision,features;
        private readonly ShaderMaterial interior;
        private readonly bool shadows,specialize,common;
        private readonly int style;
        private readonly ArrayMesh mesh=new();
        private readonly StaticBody3D body;
        private readonly Variant[] faces;
        private readonly D borderArrays=new();
        private readonly Dictionary<(string Source,bool Compact),ShaderMaterial> materialTemplates=new();
        internal int MaterialTemplateCount=>materialTemplates.Count;
        internal int UploadedSurfaceParts=>surfaceCursor;
        internal int TotalSurfaceParts=>parts.Count;
        internal int UploadedCollisionParts=>collisionCursor;
        internal int TotalCollisionParts=>collision.Count;
        private MeshInstance3D? node;
        private ShaderMaterial? preparedMaterial;
        private byte[]? preparedBuried;
        private int surfaceCursor,collisionCursor,featureCursor,frontierCursor;
        private bool waterReady,taken,disposed;
        internal bool Complete {get;private set;}
        internal string NextOperation=>surfaceCursor<parts.Count?(preparedMaterial is null&&
            parts[surfaceCursor].AsGodotDictionary()["source_id"].AsString()!="__interior__"?"entrance_material":"entrance_mesh_upload"):
            collisionCursor<collision.Count?"entrance_collision_shape":featureCursor<features.Count?"entrance_decoration":
            !waterReady?"entrance_water":frontierCursor<faces.Length?"entrance_frontier":"entrance_mesh_finalize";

        internal Publication(CaveSurfaceRenderer renderer,D data,D sources,ShaderMaterial interior,int style,bool shadows,bool specialize)
        {
            if(!Get(data,"valid",false).AsBool())throw new InvalidOperationException(Get(data,"reason","Invalid surface result").AsString());
            // Offline callers may pass unprepared fixtures. Live worker jobs
            // always prepare these arrays before crossing to the scene thread.
            if(!data.ContainsKey("surface_parts"))CaveMeshPartitions.PrepareSurface(data,4096);
            this.renderer=renderer;this.sources=sources;this.interior=interior;this.style=style;this.shadows=shadows;this.specialize=specialize;
            key=data["key"].AsVector3I();common=interior.GetMeta("cave_common_projection",true).AsBool();
            parts=data["surface_parts"].AsGodotArray();collision=data["collision_parts"].AsGodotArray();
            water=Get(data,"water",new D()).AsGodotDictionary();features=Get(data,"features",new A()).AsGodotArray();
            frontiers=Get(data,"frontiers",new D()).AsGodotDictionary();faces=new Variant[frontiers.Count];int index=0;
            foreach(var face in frontiers.Keys)faces[index++]=face;
            node=new MeshInstance3D{Position=(Vector3)key*64,Visible=false,
                CastShadow=shadows?GeometryInstance3D.ShadowCastingSetting.DoubleSided:GeometryInstance3D.ShadowCastingSetting.Off};
            node.SetMeta("cave_cell",key);
            body=new StaticBody3D{Name="CaveCollision",CollisionLayer=0,CollisionMask=0};node.AddChild(body);
        }
        internal void Step()
        {
            if(Complete||node is null)return;
            if(surfaceCursor<parts.Count)
            {
                var part=parts[surfaceCursor].AsGodotDictionary();string id=part["source_id"].AsString();
                // Shader/texture materialization and native mesh upload are
                // independently budgeted operations. No partially prepared
                // surface is attached to the world between them.
                if(preparedMaterial is null)
                {
                    // Interior parts already own their material. Avoid a
                    // separate no-op publication step for every such part.
                    if(id=="__interior__")preparedMaterial=interior;
                    else
                    {
                        preparedMaterial=renderer.GroupMaterial(key,id,part,sources,interior,style,specialize,
                            materialTemplates,out preparedBuried);
                        return;
                    }
                }
                var arrays=part["arrays"].AsGodotArray();int surface=mesh.GetSurfaceCount();
                mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,arrays);mesh.SurfaceSetMaterial(surface,preparedMaterial);
                if(id!="__interior__")borderArrays[surface]=arrays;
                if(preparedBuried is {Length:>0})mesh.SetMeta($"cave_buried_vertices_{surface}",preparedBuried);
                preparedMaterial=null;preparedBuried=null;surfaceCursor++;
                return;
            }
            if(collisionCursor<collision.Count)
            {
                var physical=collision[collisionCursor++].AsVector3Array();
                if(physical.Length>0)body.AddChild(new CollisionShape3D{Shape=new ConcavePolygonShape3D{BackfaceCollision=true,Data=physical}});
                return;
            }
            if(featureCursor<features.Count)
            {
                using var single=new A{features[featureCursor++]};
                if(!renderer._features.attach(node,single,interior.HasMeta("biome_registry")?interior.GetMeta("biome_registry").As<Resource>():null,common,shadows))
                    throw new InvalidOperationException("Cave biome feature material rejected");
                return;
            }
            if(!waterReady){waterReady=true;renderer._water.attach(node,water,common);return;}
            if(frontierCursor<faces.Length)
            {
                var face=faces[frontierCursor++];using var single=new D{[face]=frontiers[face]};
                renderer._frontiers.attach(node,single,interior,shadows);return;
            }
            if(mesh.GetSurfaceCount()>0)node.Mesh=mesh;
            Complete=true;
        }
        internal D TakeResult()
        {
            if(!Complete||taken)throw new InvalidOperationException("Entrance publication is incomplete or already transferred");
            taken=true;
            if(mesh.GetSurfaceCount()==0&&frontiers.Count==0&&features.Count==0)
            {node?.Free();node=null;mesh.Dispose();return new(){["valid"]=true,["node"]=default(Variant)};}
            var result=node??throw new InvalidOperationException("Entrance node ownership was lost");node=null;
            return new(){["valid"]=true,["node"]=result,["border_arrays"]=borderArrays};
        }
        public void Dispose()
        {
            if(disposed)return;disposed=true;
            preparedMaterial=null;preparedBuried=null;
            if(node is not null){node.Free();node=null;mesh.Dispose();}
            // Templates were never installed on a native mesh. Duplicated
            // per-part materials own their own immutable shader references.
            foreach(var template in materialTemplates.Values)template.Dispose();
            materialTemplates.Clear();
            foreach(var face in faces)face.Dispose();
        }
    }
}
