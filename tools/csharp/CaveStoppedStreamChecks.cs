using Godot;
using System;
using System.Reflection;
using System.Threading.Tasks;
using PredatorIsle.Caves;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

/// <summary>Stop a populated, committed cave cut while managed owners remain alive.</summary>
internal static class CaveStoppedStreamChecks
{
    internal static D Measurements {get;private set;}=new();

    internal static async Task<D> Run(Node owner,Action<bool,string> require)
    {
        Measurements=new D{["scope"]="Real committed parent cut and native collider; stopped managed stream and transaction deliberately retained; borrowed resources must remain valid."};
        var root=new Node3D();owner.AddChild(root);
        var stream=new CaveStreamer{host=root};root.AddChild(stream);
        var parent=Parent(root);var patch=Patch(stream);
        var baselineMesh=parent.Mesh;var baselineMaterial=baselineMesh.SurfaceGetMaterial(0);
        var shapeNode=parent.GetNode<CollisionShape3D>("NearTerrainCollision/Heightfield");
        var baselineShape=shapeNode.Shape;var baselineTransform=shapeNode.Transform;
        var columns=new D{[Vector2I.Zero]=true};
        const BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Instance;
        var renderer=(CaveSurfaceRenderer)typeof(CaveStreamer).GetField("_renderer",flags)!.GetValue(stream)!;
        var parentCut=(CaveSurfaceCut)typeof(CaveStreamer).GetField("parentCut",flags)!.GetValue(stream)!;
        var palette=(CaveMaterialPalette)typeof(CaveStreamer).GetField("_palette",flags)!.GetValue(stream)!;
        var surfaceShader=(CaveSurfaceShader)typeof(CaveSurfaceRenderer).GetField("_surfaceShader",flags)!.GetValue(renderer)!;
        var paletteColors=typeof(CaveMaterialPalette).GetField("standardColors",flags)!;
        var paletteNormals=typeof(CaveMaterialPalette).GetField("standardNormals",flags)!;
        var cutShaders=(System.Collections.IDictionary)typeof(CaveSurfaceCut).GetField("_shaders",flags)!.GetValue(parentCut)!;
        var generatedField=typeof(CaveStreamer).GetField("generatedSurface",flags)!;
        var forecastField=typeof(CaveStreamer).GetField("forecastSurface",flags)!;
        using var transaction=new CaveSurfaceTransaction{ParentCut=parentCut,CollisionPreparation=stream.ParentCollisionPreparation};
        try
        {
            // Same prewarm path as production initialize; material_for alone
            // borrows these fields but does not populate them.
            palette.PrepareStandard();
            var colors=(Resource)paletteColors.GetValue(palette)!;var normals=(Resource)paletteNormals.GetValue(palette)!;
            var extensions=surfaceShader.Extensions;
            require(GodotObject.IsInstanceValid(colors)&&GodotObject.IsInstanceValid(normals)&&GodotObject.IsInstanceValid(extensions),
                "Stopped-stream fixture did not populate its borrowed palette/include holders");
            var snapshot=renderer.capture(new A{parent},columns);
            require(snapshot["valid"].AsBool(),"Stopped-stream fixture could not capture its actual terrain parent");
            using var snapshotBefore=snapshot.Duplicate(true);
            var caveMaterial=stream.material_for(Vector3I.Zero);
            require(caveMaterial is not null&&stream._materials.Count==1,"Stopped-stream fixture did not populate the real material cache");
            ((ArrayMesh)patch.Mesh).SurfaceSetMaterial(0,caveMaterial);
            require(transaction.prepare(new A{parent},new A{patch},columns,Vector2.Zero),
                "Stopped-stream fixture could not prepare its actual parent transaction");
            if(transaction.NativePreparation is {Complete:false})
            {
                bool refused=false;try{transaction.ReleaseOwnedReferences();}catch(InvalidOperationException){refused=true;}
                require(refused&&transaction.records.Count>0,"Terminal release dropped a transaction before native preparation joined");
            }
            ulong began=Time.GetTicksMsec();
            while(!transaction.ready_to_commit())
            {
                stream.ParentCollisionPreparation.Collect();stream.ParentCollisionPreparation.Dispatch(1);
                require(Time.GetTicksMsec()-began<10000,"Stopped-stream native collider preparation timed out");
                await owner.ToSignal(owner.GetTree(),SceneTree.SignalName.ProcessFrame);
            }
            require(transaction.commit(),"Stopped-stream fixture did not commit its actual cave cut");
            var clippedShape=shapeNode.Shape;var clippedMaterial=parent.GetSurfaceOverrideMaterial(0);
            var mask=transaction.mask_texture;
            require(clippedShape is ConcavePolygonShape3D clipped&&clipped.Data.Length>0&&clippedShape!=baselineShape&&
                clippedMaterial is ShaderMaterial&&mask is not null&&patch.Visible&&
                patch.GetNode<StaticBody3D>("CaveCollision").CollisionLayer==1,
                "Stopped-stream fixture lacks a populated material, mask, nonempty collider or active patch");
            stream._surface_transaction=transaction;stream._surface_snapshot=snapshot;
            stream._surface_columns=columns;stream._surface_owned=new D{[Vector3I.Zero]=true};
            stream._cells[Vector3I.Zero]=patch;
            // Completed worker products can outlive their task. Retain the
            // same numeric graph independently and verify terminal cleanup
            // drops holders without clearing shared arrays/dictionaries.
            var sharedMap=new D{["cell"]=Vector2I.Zero,["regions"]=new A(),["connections"]=new A(),
                ["entrances"]=new A(),["cells"]=new A{Vector3I.Zero},["payload_probe"]=new byte[32768]};
            var completedCells=new A{new D{["key"]=Vector3I.Zero,["valid"]=true,
                ["groups"]=new D{["__interior__"]=new D{["arrays"]=((ArrayMesh)patch.Mesh).SurfaceGetArrays(0)}},
                ["collision_faces"]=new[]{Vector3.Zero,Vector3.Right,Vector3.Back}}};
            var completedSurface=new D{["valid"]=true,["cells"]=completedCells,["columns"]=columns};
            var forecast=new D{["map"]=sharedMap,["cells"]=completedCells};
            byte[] mapBefore=GD.VarToBytes(sharedMap),surfaceBefore=GD.VarToBytes(completedSurface),forecastBefore=GD.VarToBytes(forecast);
            var borrowedConfiguration=GD.Load<Resource>("res://config/caves/cave_settings.tres");
            stream._bundle=sharedMap;stream._detail_columns=columns.Duplicate();stream.configuration=borrowedConfiguration;
            generatedField.SetValue(stream,completedSurface);forecastField.SetValue(stream,forecast);
            Measurements["native_shapes_prepared"]=stream.ParentCollisionPreparation.Completed;
            Measurements["parent_records_before_stop"]=transaction.records.Count;
            Measurements["patches_before_stop"]=transaction.patches.Count;
            Measurements["material_cache_before_stop"]=stream._materials.Count;
            Measurements["parent_shader_cache_before_stop"]=cutShaders.Count;
            require(cutShaders.Count>0,"Stopped-stream fixture did not populate the real parent shader cache");

            stream.shutdown();stream.shutdown();
            bool restored=parent.Mesh==baselineMesh&&parent.GetSurfaceOverrideMaterial(0)==null&&
                shapeNode.Shape==baselineShape&&shapeNode.Transform==baselineTransform;
            bool patchDisabled=!patch.Visible&&patch.GetNode<StaticBody3D>("CaveCollision").CollisionLayer==0;
            bool borrowedValid=GodotObject.IsInstanceValid(baselineMesh)&&GodotObject.IsInstanceValid(baselineMaterial)&&
                GodotObject.IsInstanceValid(baselineShape)&&GodotObject.IsInstanceValid(caveMaterial)&&
                GodotObject.IsInstanceValid(clippedShape)&&GodotObject.IsInstanceValid(clippedMaterial)&&GodotObject.IsInstanceValid(mask);
            Measurements["parent_baseline_restored"]=restored;Measurements["patch_disabled"]=patchDisabled;
            Measurements["borrowed_resources_still_valid"]=borrowedValid;
            Measurements["transaction_retained_by_stream"]=stream._surface_transaction is not null;
            Measurements["snapshot_fields_after_stop"]=stream._surface_snapshot.Count;
            Measurements["material_cache_after_stop"]=stream._materials.Count;
            Measurements["transaction_records_after_stop"]=transaction.records.Count;
            Measurements["transaction_patches_after_stop"]=transaction.patches.Count;
            Measurements["transaction_mask_after_stop"]=transaction.mask_texture is not null;
            Measurements["generated_surface_after_stop"]=generatedField.GetValue(stream) is not null;
            Measurements["forecast_surface_after_stop"]=forecastField.GetValue(stream) is not null;
            Measurements["bundle_fields_after_stop"]=stream._bundle.Count;
            Measurements["configuration_after_stop"]=stream.configuration is not null;Measurements["host_after_stop"]=stream.host is not null;
            require(restored&&patchDisabled,"Stopping a committed cave cut did not restore original terrain before release");
            require(stream.job_count()==0&&!stream.ParentCollisionPreparation.HasPending,
                "Stopped committed stream retained native or numerical work");
            require(borrowedValid,"Stopped stream disposed a resource still borrowed by another live owner");
            require(stream._surface_transaction is null&&stream._surface_snapshot.Count==0&&stream._materials.Count==0,
                "Stopped cave stream retained its committed transaction, source snapshot or material cache");
            require(transaction.records.Count==0&&transaction.patches.Count==0&&transaction.mask_texture is null&&transaction.previous is null,
                "Released cave transaction retained native mesh, material, shape, patch or mask references");
            require(snapshot.RecursiveEqual(snapshotBefore)&&columns.Count==1,
                "Terminal stream cleanup mutated a borrowed capture snapshot or column dictionary");
            require(generatedField.GetValue(stream) is null&&forecastField.GetValue(stream) is null&&stream._bundle.Count==0&&
                stream.configuration is null&&stream.host is null&&stream.detail_rectangles().Count==0,
                "Stopped stream retained completed decoded payloads, shared map, configuration or host");
            require(mapBefore.AsSpan().SequenceEqual(GD.VarToBytes(sharedMap))&&
                surfaceBefore.AsSpan().SequenceEqual(GD.VarToBytes(completedSurface))&&
                forecastBefore.AsSpan().SequenceEqual(GD.VarToBytes(forecast))&&
                GodotObject.IsInstanceValid(borrowedConfiguration)&&GodotObject.IsInstanceValid(root),
                "Terminal stream cleanup mutated a shared completed product or disposed a borrowed configuration/host");
            Measurements["shared_completed_products_unchanged"]=true;
            require(cutShaders.Count==0&&paletteColors.GetValue(palette) is null&&paletteNormals.GetValue(palette) is null&&
                surfaceShader.Extensions is null,"Stopped-stream private shader, palette or include holders survived terminal release");
            require(GodotObject.IsInstanceValid(colors)&&GodotObject.IsInstanceValid(normals)&&GodotObject.IsInstanceValid(extensions),
                "Terminal cache release disposed borrowed palette/include resources");
            Measurements["palette_and_include_holders_released"]=true;Measurements["parent_shader_cache_after_stop"]=cutShaders.Count;
            GC.KeepAlive(stream);GC.KeepAlive(transaction);GC.KeepAlive(baselineMesh);GC.KeepAlive(baselineShape);
            GC.KeepAlive(caveMaterial);GC.KeepAlive(clippedShape);GC.KeepAlive(clippedMaterial);GC.KeepAlive(mask);
            Measurements["inherited_successor"]=CheckInherited(root,require);
            return Measurements;
        }
        finally
        {
            stream.shutdown();transaction.reset();root.Free();
        }
    }

    private static D CheckInherited(Node owner,Action<bool,string> require)
    {
        var parent=Parent(owner);var patch=Patch(owner);
        var shape=parent.GetNode<CollisionShape3D>("NearTerrainCollision/Heightfield");
        var originalShape=shape.Shape;var originalTransform=shape.Transform;
        using var predecessor=new CaveSurfaceTransaction();using var successor=new CaveSurfaceTransaction();
        using var columns=new D{[Vector2I.Zero]=true};
        try
        {
            require(predecessor.prepare(new A{parent},new A{patch},columns,Vector2.Zero)&&predecessor.commit(),
                "Inherited-release fixture could not commit its original cut");
            require(successor.prepare(new A{parent},new A{patch},columns,Vector2.Zero,predecessor)&&successor.commit(),
                "Inherited-release fixture could not commit its successor");
            var record=successor.records[0].AsGodotDictionary();var inherited=predecessor.records[0].AsGodotDictionary();
            inherited["terminal_release_alias_probe"]=17;
            require(record.TryGetValue("terminal_release_alias_probe",out var marker)&&marker.AsInt32()==17,
                "Inherited-release fixture does not share an actual record dictionary");
            inherited.Remove("terminal_release_alias_probe");using var recordBefore=record.Duplicate();
            var mask=successor.mask_texture;var material=parent.GetSurfaceOverrideMaterial(0);var cutShape=shape.Shape;
            var transform=shape.Transform;int writes=successor.StateWrites;
            require(mask is not null&&predecessor.mask_texture==mask&&material is not null&&cutShape!=originalShape&&
                !predecessor.committed&&successor.committed,"Inherited-release fixture does not share its mask/material/shape");
            bool refused=false;try{successor.ReleaseOwnedReferences();}catch(InvalidOperationException){refused=true;}
            require(refused&&successor.committed&&record.RecursiveEqual(recordBefore),
                "Terminal owner release silently discarded a still-committed cut");
            predecessor.ReleaseOwnedReferences();predecessor.ReleaseOwnedReferences();
            require(predecessor.records.Count==0&&predecessor.patches.Count==0&&predecessor.columns.Count==0&&
                predecessor.mask_texture is null&&predecessor.previous is null,
                "Obsolete transaction retained its own outer resource holders");
            require(successor.committed&&successor.mask_texture==mask&&successor.StateWrites==writes&&
                record.RecursiveEqual(recordBefore)&&successor.records.Count==1&&successor.patches.Count==1&&successor.columns.Count==1&&
                columns.Count==1&&
                parent.GetSurfaceOverrideMaterial(0)==material&&shape.Shape==cutShape&&shape.Transform==transform&&
                patch.Visible&&patch.GetNode<StaticBody3D>("CaveCollision").CollisionLayer==1,
                "Retiring a predecessor mutated an inherited record/resource or changed its surviving successor's scene state");
            require(GodotObject.IsInstanceValid(mask)&&GodotObject.IsInstanceValid(material)&&GodotObject.IsInstanceValid(cutShape),
                "Retiring a predecessor disposed shared native resources");
            successor.reset();
            require(parent.GetSurfaceOverrideMaterial(0)==null&&shape.Shape==originalShape&&shape.Transform==originalTransform&&
                !patch.Visible&&patch.GetNode<StaticBody3D>("CaveCollision").CollisionLayer==0,
                "Surviving successor lost its original rollback state after predecessor retirement");
            successor.ReleaseOwnedReferences();successor.ReleaseOwnedReferences();
            return new D{["actual_record_alias"]=true,["shared_resources_preserved"]=true,
                ["successor_scene_state_unchanged"]=true,["rollback_preserved"]=true,["idempotent_terminal_release"]=true};
        }
        finally {successor.reset();parent.Free();patch.Free();}
    }

    private static MeshInstance3D Parent(Node owner)
    {
        const int resolution=12;const float step=8;int row=resolution+1;
        var vertices=new Vector3[row*row];var indices=new int[resolution*resolution*6];
        for(int z=0;z<row;z++)for(int x=0;x<row;x++)vertices[z*row+x]=new Vector3(x*step,0,z*step);
        for(int z=0,at=0;z<resolution;z++)for(int x=0;x<resolution;x++)
        {int a=z*row+x;indices[at++]=a;indices[at++]=a+1;indices[at++]=a+row;indices[at++]=a+1;indices[at++]=a+row+1;indices[at++]=a+row;}
        var arrays=new A();arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex]=vertices;arrays[(int)Mesh.ArrayType.Index]=indices;
        var mesh=new ArrayMesh();mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,arrays);
        mesh.SurfaceSetMaterial(0,new ShaderMaterial{Shader=new Shader{Code="shader_type spatial;\nuniform bool extension_payload_enabled=false;\nvarying vec3 forest_local_position;\nvoid vertex() {forest_local_position=VERTEX;}\nvoid fragment() {ALBEDO=vec3(.5);}"}});
        mesh.SetMeta("terrain_cpu_arrays",arrays);mesh.SetMeta("terrain_canonical_surface",true);
        var node=new MeshInstance3D{Mesh=mesh};node.SetMeta("resolution",resolution);node.SetMeta("tile",Vector3I.Zero);
        var body=new StaticBody3D{Name="NearTerrainCollision"};
        body.AddChild(new CollisionShape3D{Name="Heightfield",Shape=new BoxShape3D{Size=new Vector3(96,.1f,96)},Position=new Vector3(48,0,48)});
        node.AddChild(body);owner.AddChild(node);return node;
    }

    private static MeshInstance3D Patch(Node owner)
    {
        var arrays=new A();arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex]=new[]{Vector3.Zero,Vector3.Right,Vector3.Back};
        var mesh=new ArrayMesh();mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,arrays);
        var node=new MeshInstance3D{Mesh=mesh,Visible=false};
        node.AddChild(new StaticBody3D{Name="CaveCollision",CollisionLayer=0,CollisionMask=0});
        owner.AddChild(node);return node;
    }
}
