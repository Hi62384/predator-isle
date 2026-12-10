using Godot;
using System;
using System.Linq;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Terrain;

public partial class ChunkTerrain
{
    private static ImageTexture Texture(int width,int height,Image.Format format,byte[] bytes)
    {using var image=Image.CreateFromData(width,height,false,format,bytes);return ImageTexture.CreateFromImage(image);}
    private ArrayMesh CreateWaterMesh(A arrays,int level,bool preview)
    {
        var mesh=new ArrayMesh();
        var flags=(Mesh.ArrayFormat)0;
        if(nested_rings && !authority_only)
        {
            arrays=arrays.Duplicate();
            var levels=new float[arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array().Length];
            // Negative values distinguish temporary middle-ring draws.
            Array.Fill(levels,preview && level>0 ? -level : level);
            arrays[(int)Mesh.ArrayType.Custom0]=levels;
            flags=(Mesh.ArrayFormat)((ulong)Mesh.ArrayCustomFormat.RFloat<<(int)Mesh.ArrayFormat.FormatCustom0Shift);
        }
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,arrays,flags:flags);
        mesh.SurfaceSetMaterial(0,_swamp_water_material);
        return mesh;
    }
    private void AddFlightWater(MeshInstance3D parent,TerrainRingMeshGeometry.Data data)
    {
        var arrays=data.LocalWater;
        if(arrays.Count==0)return;
        parent.AddChild(new MeshInstance3D{Mesh=CreateWaterMesh(arrays,data.Patch.Key.Z,true),
            CastShadow=GeometryInstance3D.ShadowCastingSetting.Off});
    }
    private ArrayMesh Upload(D result,Vector3I key,out ulong surfaceEnd,TerrainRingMeshGeometry.Data? gridData=null) =>
        UploadSurface(result["arrays"].AsGodotArray(),result,key,out surfaceEnd,gridData,false);

    // Numerical ring products already hold these arrays and texture bytes in
    // managed memory. Do not pack them into a Variant dictionary only to
    // immediately copy them back on the rendering thread.
    private ArrayMesh UploadRing(TerrainRingMeshGeometry.Data data,A arrays,bool groundOnly=false) =>
        UploadSurface(arrays,null,data.Patch.Key,out _,data,groundOnly);

    private ArrayMesh UploadSurface(A arrays,D? result,Vector3I key,out ulong surfaceEnd,
        TerrainRingMeshGeometry.Data? gridData,bool groundOnly)
    {
        var mesh=new ArrayMesh();
        ulong flags=0;
        if(gridData?.GpuPage is null)
        {
            if(gridData?.Products is not null)
                flags=(ulong)TerrainGpuGrids.ControlFlags;
            else
            {
                // Preserve support for legacy meshes with three-channel controls.
                int vertices=arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array().Length;
                flags=(ulong)(arrays[(int)Mesh.ArrayType.Custom0].AsFloat32Array().Length==vertices*4?Mesh.ArrayCustomFormat.RgbaFloat:Mesh.ArrayCustomFormat.RgbFloat)<<(int)Mesh.ArrayFormat.FormatCustom0Shift;
                var shifts=new[]{Mesh.ArrayFormat.FormatCustom1Shift,Mesh.ArrayFormat.FormatCustom2Shift,Mesh.ArrayFormat.FormatCustom3Shift};
                for(int i=0;i<3;i++)if(arrays[(int)Mesh.ArrayType.Custom1+i].VariantType!=Variant.Type.Nil)
                    flags|=(ulong)Mesh.ArrayCustomFormat.RgbaFloat<<(int)shifts[i];
            }
        }
        if(gridData?.GpuPage is TerrainGpuGridPage page)
        {
            // Legacy consumers retain a per-patch resource identity and material. Its single
            // degenerate triangle carries bounds; only the shared child grid draws terrain.
            var carrier=new A();carrier.Resize((int)Mesh.ArrayType.Max);carrier[(int)Mesh.ArrayType.Vertex]=new[]{page.Bounds.Position,page.Bounds.End,page.Bounds.Position};mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,carrier);
        }
        else mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,arrays,null,null,(Mesh.ArrayFormat)flags);
        if(gridData is not null){mesh.SetMeta("collision_data",gridData.Collision);mesh.SetMeta("edge_profiles",new D());
            if(gridData.AuthoritativeGround.Count>0)mesh.SetMeta("ring_ground_revision",gridData.GroundRevision);
            if(gridData.PreparedGroundShape is {} shape)
            {
                using Variant reference=shape;
                mesh.SetMeta("ring_ground_shape",reference);
            }}
        else{mesh.SetMeta("collision_data",result!["collision_data"]);mesh.SetMeta("edge_profiles",result!["edge_profiles"]);}
        if(gridData?.GpuPage is null&&_cave_streamer is not null&&key.Z<=1)mesh.SetMeta("terrain_cpu_arrays",arrays);
        surfaceEnd=Time.GetTicksUsec();
        var material=_tile_material(key);var bytes=gridData?.ExtensionData??result!["extension_data"].AsByteArray();
        bool hasExtension=bytes.Length>0;
        if(hasExtension)
        {
            material=(ShaderMaterial)material.Duplicate();int rows=gridData?.ExtensionRows??result!["extension_rows"].AsInt32();material.SetShaderParameter("extension_payload",Texture(bytes.Length/(rows*4),rows,Image.Format.Rgba8,bytes));material.SetShaderParameter("extension_payload_enabled",true);material.SetShaderParameter("extension_active_mask",gridData?.ExtensionMask??result!["extension_mask"].AsInt32());
            // Canonical ring products use compact RGBA8 family controls.
            // GDScript and legacy non-ring payloads remain fixed-format.
            if(gridData is not null&&gridData.ExtensionMask!=0)
            {
                var layout=TerrainExtensionAtlasLayout.FromMask(gridData.ExtensionMask);
                material.SetShaderParameter("extension_compact_payload",true);
                material.SetShaderParameter("extension_compact_family_slots",layout.FamilySlots);
                material.SetShaderParameter("extension_compact_weight_start",layout.FamilyCount);
                material.SetShaderParameter("extension_pure_family",layout.PureFamily(bytes,rows,gridData.BadlandsSlot>=0));
            }
        }
        int badlandsSlot=gridData?.BadlandsSlot??result!["badlands_palette_slot"].AsInt32();
        if(badlandsSlot>=0){material.SetShaderParameter("badlands_palette_slot",badlandsSlot);material.SetShaderParameter("badlands_palette_enabled",true);}
        bytes=gridData?.AlienFlow??result!["alien_flow"].AsByteArray();
        if(bytes.Length>0)
        {
            int rows=gridData?.AlienFlowRows??result!["alien_flow_rows"].AsInt32();var texture=Texture(rows,rows,Image.Format.Rgbaf,bytes);material.SetShaderParameter("alien_tissue_flow",texture);material.SetShaderParameter("alien_tissue_flow_enabled",true);material.SetShaderParameter("alien_tissue_flow_span",Vector2.One*(float)TileSpan(key.Z));mesh.SetMeta("alien_tissue_flow",texture);
        }
        var features=gridData?.Features??result!["features"].AsGodotDictionary();
        if(features.Count>0)
        {
            if(features.TryGetValue("ground_collision",out var faces))mesh.SetMeta("cavity_ground_faces",faces);
            var openings=features["openings"].AsVector4Array();
            if(openings.Length>0)
            {
                if(!hasExtension)material=(ShaderMaterial)material.Duplicate();var values=new float[openings.Length*4];
                for(int i=0;i<openings.Length;i++){values[i*4]=openings[i].X;values[i*4+1]=openings[i].Y;values[i*4+2]=openings[i].Z;values[i*4+3]=openings[i].W;}
                var data=new byte[values.Length*sizeof(float)];Buffer.BlockCopy(values,0,data,0,data.Length);material.SetShaderParameter("cavity_portals",Texture(openings.Length,1,Image.Format.Rgbaf,data));material.SetShaderParameter("cavity_portal_count",openings.Length);mesh.SetMeta("cavity_portals",openings);
            }
            // Flight previews draw only ground and separate local water.
            // Keep the portal material controls above, but don't allocate or
            // upload feature surfaces that have no corresponding draw node.
            if(!groundOnly)
            {
                var featureMesh=new ArrayMesh();var surfaces=features["surfaces"].AsGodotArray();
                for(int i=0;i<4;i++){var a=surfaces[i].AsGodotArray();if(a.Count==0)continue;featureMesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,a);featureMesh.SurfaceSetMaterial(featureMesh.GetSurfaceCount()-1,_feature_materials[i]);}
                if(featureMesh.GetSurfaceCount()>0)mesh.SetMeta("terrain_features",featureMesh);else featureMesh.Dispose();
            }
        }
        mesh.SurfaceSetMaterial(0,material);var structures=groundOnly?new A():gridData?.Structures??result!["structures"].AsGodotArray();
        if(structures.Count>0)
        {
            var structureMesh=new ArrayMesh();var flow=gridData?.StructureFlow??result!["structure_flow"].AsGodotDictionary();ImageTexture? texture=null;
            if(flow.Count>0){texture=Texture(flow["columns"].AsInt32(),flow["rows"].AsInt32(),Image.Format.Rgbaf,flow["data"].AsByteArray());structureMesh.SetMeta("alien_tissue_flow",texture);structureMesh.SetMeta("alien_tissue_flow_span",flow["span"]);structureMesh.SetMeta("alien_tissue_flow_offset",flow["offset"]);}
            for(int i=0;i<3;i++)
            {
                if(structures[i].VariantType==Variant.Type.Nil||structures[i].AsGodotArray().Count==0)continue;var m=_extension_materials[i];
                if(i==2&&texture is not null){m=(ShaderMaterial)m.Duplicate();m.SetShaderParameter("alien_tissue_flow",texture);m.SetShaderParameter("alien_tissue_flow_enabled",true);m.SetShaderParameter("alien_tissue_flow_span",flow["span"]);m.SetShaderParameter("alien_tissue_flow_offset",flow["offset"]);}
                structureMesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,structures[i].AsGodotArray());structureMesh.SurfaceSetMaterial(structureMesh.GetSurfaceCount()-1,m);
            }
            if(structureMesh.GetSurfaceCount()>0)mesh.SetMeta("extension_structures",structureMesh);else structureMesh.Dispose();
        }
        var localWater=groundOnly?new A():gridData?.LocalWater??result!["swamp_water"].AsGodotArray();if(localWater.Count>0){var waterMesh=CreateWaterMesh(localWater,key.Z,false);mesh.SetMeta("swamp_water_mesh",waterMesh);}
        return mesh;
    }
    public void _collect_jobs()
    {
        ulong start=Time.GetTicksUsec();int installed=0;
        foreach(var key in Keys(_jobs))
        {
            var job=_jobs[key].AsGodotDictionary();long task=job["task"].AsInt64();if(!WorkerThreadPool.IsTaskCompleted(task))continue;WorkerThreadPool.WaitForTaskCompletion(task);_idle_builders.Add(Obj<TerrainMeshBuilder>(job["builder"]));_jobs.Remove(key);
            string error=_workerOutcomes.TryGetValue(key.AsVector3I(),out var outcome)?outcome.Error:"";_workerOutcomes.Remove(key.AsVector3I());
            if(error.Length>0){last_error=error;foreach(var k in job["batch"].AsGodotArray()){var item=k.AsVector4I();_inflight.Remove(new Vector3I(item.X,item.Y,item.Z));}GD.PushError("Terrain worker failed: "+last_error);continue;}
            foreach(var result in job["result"].AsGodotArray())_ready_chunks.Add(result);
        }
        while(_ready_chunks.Count>0)
        {
            var result=Pop(_ready_chunks,0).AsGodotDictionary();var key=result["key"].AsVector3I();_inflight.Remove(key);if(!_wanted.ContainsKey(key))continue;
            int resolution=result["resolution"].AsInt32();if(resolution!=_tile_resolution(key)){_pending_chunks.Insert(0,key);continue;}
            ulong commit=Time.GetTicksUsec();var mesh=Upload(result,key,out ulong surfaceEnd);ulong resources=Time.GetTicksUsec();_stage_chunk(key,resolution,mesh);
            if(profile_streaming)
            {
                long begin=result["begin"].AsInt64();streaming_records.Add(new D{["lod"]=key.Z,["resolution"]=resolution,["worker_ms"]=(result["end"].AsInt64()-begin)/1000.0,["queue_ms"]=(begin-(_queued_at.TryGetValue(key,out var queued)?queued.AsInt64():begin))/1000.0,["commit_ms"]=(Time.GetTicksUsec()-commit)/1000.0,["surface_upload_ms"]=(surfaceEnd-commit)/1000.0,["supplementary_resources_ms"]=(resources-surfaceEnd)/1000.0,["node_and_collision_stage_ms"]=(Time.GetTicksUsec()-resources)/1000.0,["collision_stage"]=Obj<MeshInstance3D>(_staged[key]).GetMeta("collision_stage_profile",new D())});
                if(streaming_records.Count>4096)streaming_records.RemoveAt(0);
            }
            _queued_at.Remove(key);installed++;if(installed>=chunks_created_per_frame||Time.GetTicksUsec()-start>=upload_budget_ms*1000)break;
        }
        _commit_partition();
    }
    public void _stage_chunk(Vector3I key,int resolution,ArrayMesh mesh)
    {
        MeshInstance3D node;if(_chunk_pool.Count==0){node=new MeshInstance3D{Visible=false};AddChild(node);}else node=Pop(_chunk_pool,_chunk_pool.Count-1);
        double size=TileSpan(key.Z);node.Position=new Vector3((float)(key.X*size),0,(float)(key.Y*size));node.Mesh=mesh;node.Visible=false;
        if(mesh.HasMeta("terrain_owned_regions")){using var regions=mesh.GetMeta("terrain_owned_regions");node.SetMeta("terrain_owned_regions",regions);}else if(node.HasMeta("terrain_owned_regions"))node.RemoveMeta("terrain_owned_regions");
        Child("TerrainFeatures","terrain_features",GeometryInstance3D.ShadowCastingSetting.On);
        Child("BiomeStructures","extension_structures",key.Z<=1&&terrain_shadows?GeometryInstance3D.ShadowCastingSetting.On:GeometryInstance3D.ShadowCastingSetting.Off);
        Child("SwampWater","swamp_water_mesh",GeometryInstance3D.ShadowCastingSetting.Off);
        node.CastShadow=terrain_shadows&&key.Z<=1?GeometryInstance3D.ShadowCastingSetting.On:GeometryInstance3D.ShadowCastingSetting.Off;
        TerrainGpuGrids.Stage(node);
        node.SetMeta("resolution",resolution);node.SetMeta("tile",key);node.SetMeta("published_usec",0);
        if(mesh.HasMeta("edge_profiles")){using var profiles=mesh.GetMeta("edge_profiles");node.SetMeta("edge_profiles",profiles);}
        else {using var empty=new D();node.SetMeta("edge_profiles",empty);}
        node.SetMeta("profile_collision",profile_streaming);_update_near_collision(node,true);_staged[key]=node;_staging_revision++;
        void Child(string name,string metadata,GeometryInstance3D.ShadowCastingSetting shadow)
        {var child=node.GetNodeOrNull<MeshInstance3D>(name);if(mesh.HasMeta(metadata)){if(child is null){child=new MeshInstance3D{Name=name};node.AddChild(child);}using var sidecar=mesh.GetMeta(metadata);child.Mesh=Obj<Mesh>(sidecar);child.CastShadow=shadow;}else if(child is not null)child.Mesh=null;}
    }
    public void _update_near_collision(MeshInstance3D node)=>_update_near_collision(node,false,false);
    public void _update_near_collision(MeshInstance3D node,bool force)=>_update_near_collision(node,force,false);
    public void _update_near_collision(MeshInstance3D node,bool force,bool activePosition)
    {
        var key=node.GetMeta("tile").AsVector3I();bool nearTerrain=terrain_collision_enabled&&key.Z<=1,nearStructures=false;var local=Valid(target)?(authority_only?NearestCollisionActor(node.Position+new Vector3((float)TileSpan(key.Z)*.5f,0,(float)TileSpan(key.Z)*.5f)):_teleport_pending&&!activePosition?_teleport_destination:target!.GlobalPosition)-node.Position:Vector3.Inf;
        if(terrain_collision_enabled&&Valid(target))
        {
            foreach(string name in new[]{"extension_structures","cavity_collision"})if(node.Mesh.HasMeta(name))nearStructures|=Obj<Mesh>(node.Mesh.GetMeta(name)).GetAabb().Grow(600).HasPoint(local);
            if(!nearStructures&&node.Mesh.HasMeta("collision_data"))
            {
                var data=node.Mesh.GetMeta("collision_data").AsGodotDictionary();
                // Reject distant cave bounds before decoding a potentially
                // large packed triangle array from Godot.
                if(data["cavity_bounds"].AsAabb().Grow(600).HasPoint(local))
                    nearStructures=data["cavity_faces"].AsVector3Array().Length>0;
            }
        }
        var state=new Vector2I(nearTerrain?1:0,nearStructures?1:0);
        if(force||node.GetMeta("collision_state",new Vector2I(-1,-1)).AsVector2I()!=state)
        {_collision.stage(node,TileSpan(key.Z),node.GetMeta("resolution").AsInt32(),nearTerrain,nearStructures,spatial_structure_collision?local:Vector3.Inf);node.SetMeta("collision_state",state);if(_active_chunks.TryGetValue(key,out var active)&&Obj<MeshInstance3D>(active)==node)_collision.activate(node,terrain_collision_enabled);}
        else if(spatial_structure_collision&&(nearTerrain||nearStructures))_collision.refresh_structure_subset(node,local);
        foreach(var stream in CaveStreams())stream.apply_parent(node);
        ApplyAuthorityGroundCuts(node);
    }
    public void _release_node(MeshInstance3D node)
    {
        var stage=nested_rings?BeginRingTiming():default;
        foreach(var stream in CaveStreams())stream.release_parent(node);
        if(nested_rings)stage=RecordRingTiming("retire_cave_binding",stage);
        _collision.release(node);
        if(nested_rings)stage=RecordRingTiming("retire_collision",stage);
        if(!nested_rings&&cached_mesh_limit>0){using var tile=node.GetMeta("tile");var key=tile.AsVector3I();using var resolution=node.GetMeta("resolution");_mesh_cache[new Vector4I(key.X,key.Y,key.Z,resolution.AsInt32())]=node.Mesh;while(_mesh_cache.Count>cached_mesh_limit)_mesh_cache.Remove(_mesh_cache.Keys.First());}
        node.Visible=false;node.Mesh=null;foreach(string name in new[]{"TerrainFeatures","BiomeStructures","SwampWater","TerrainGrid"}){var child=node.GetNodeOrNull<MeshInstance3D>(name);if(child is not null){child.Mesh=null;child.MaterialOverride=null;}}
        if(_chunk_pool.Count<128)_chunk_pool.Add(node);else node.QueueFree();
        if(nested_rings)RecordRingTiming("retire_visual_resources",stage);
    }
}
