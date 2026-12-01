using Godot;
using PredatorIsle.Caves;
using PredatorIsle.Terrain;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

/// <summary>
/// Native-reference observations through actual metadata publication, installation
/// and cave record consumers. This fixture never collects or edits Godot's tracker.
/// </summary>
internal static class ShapeMetadataLifetimeChecks
{
    private const string ShaderCode="shader_type spatial;\nvarying vec3 forest_local_position;\nvoid vertex() {forest_local_position=VERTEX;}\nvoid fragment() {ALBEDO=vec3(.5);}";
    private static readonly MethodInfo Upload=typeof(ChunkTerrain).GetMethod("UploadRing",
        BindingFlags.Instance|BindingFlags.NonPublic)??throw new InvalidOperationException("Actual UploadRing method is unavailable.");

    internal static D Run(Node owner,Action<bool,string> require)
    {
        using var fixture=new Fixture(owner);
        var observations=new List<D>();
        VerifyBindingOwnership(fixture,require);
        VerifyUpload(fixture,observations,require);
        VerifyInstallation(fixture,observations,require);
        VerifyCpuConversion(fixture,observations,require);
        VerifyCaveRecords(fixture,observations,require);
        bool noCollection=true,balanced=true;
        var rows=new A();
        foreach(var row in observations)
        {
            using var gc=row["gc_collection_delta"];
            using var extras=row["extra_native_references"];
            noCollection&=gc.AsInt32Array().All(value=>value==0);
            balanced&=extras.AsInt64Array().All(value=>value==0);
            using var value=Variant.From(row);rows.Add(value);
        }
        return new D
        {
            ["observations"]=rows,["observation_without_collection"]=noCollection,
            ["shape_references_balanced"]=balanced,["public_aliases_preserved"]=true,
            ["geometry_material_identity_preserved"]=true,
            ["scope"]="Actual UploadRing/UploadSurface, TerrainCollision.stage/release, GPU-to-CPU metadata transfer and cave prepare/commit/reset/inherited-record ownership. Native refcounts distinguish private temporary owners from explicitly retained metadata, collider and public record aliases. Automatic collection makes an interval inconclusive. No forced GC, finalizer wait, tracker mutation, worker-policy change or timing acceptance. Does not identify prior leaked RIDs or establish native-exit crash causality."
        };
    }

    private static void VerifyBindingOwnership(Fixture f,Action<bool,string> require)
    {
        var shape=f.Shape();
        using var holder=new RefCounted();
        long initial=shape.GetReferenceCount();
        using(var value=Variant.From(shape))
        {
            require(shape.GetReferenceCount()==initial+1,"Object-to-Variant did not create the expected independent native reference.");
            holder.SetMeta("shape",value);
            require(shape.GetReferenceCount()==initial+2,"SetMeta did not retain its own native shape reference.");
        }
        require(shape.GetReferenceCount()==initial+1,"Disposing the input Variant changed the metadata owner.");
        using(var read=holder.GetMeta("shape"))
        {
            require(read.AsGodotObject()==shape&&shape.GetReferenceCount()==initial+2,
                "GetMeta did not return an independent owning shape Variant.");
        }
        require(shape.GetReferenceCount()==initial+1,"A scoped metadata read retained an extra native reference.");
        holder.RemoveMeta("shape");
        require(shape.GetReferenceCount()==initial,"Removing the metadata did not restore the original shape reference count.");

        using(var dictionary=new D())
        {
            Set(dictionary,"shape",shape);
            require(shape.GetReferenceCount()==initial+1,"The fixture dictionary did not retain exactly one shape value.");
            using(var read=dictionary["shape"])
                require(read.AsGodotObject()==shape&&shape.GetReferenceCount()==initial+2,
                    "The dictionary getter did not create an independent native shape reference.");
            using(var value=Variant.From(dictionary))
            using(var view=value.AsGodotDictionary())
            {
                require(shape.GetReferenceCount()==initial+1,"A shared dictionary view duplicated its element owners.");
                dictionary.Clear();
                require(view.Count==0&&shape.GetReferenceCount()==initial,
                    "Independent dictionary wrappers did not preserve shared-container semantics.");
            }
        }
        require(GodotObject.IsInstanceValid(shape)&&shape.GetFaces().SequenceEqual(Fixture.Faces),
            "Private binding controls modified or disposed the borrowed shape.");
    }

    private static void VerifyUpload(Fixture f,List<D> rows,Action<bool,string> require)
    {
        var shape=f.Shape();var data=f.Data(shape);
        using var escaped=Variant.From(shape);
        const int count=8;long before=shape.GetReferenceCount();int[] gc=Collections();
        for(int i=0;i<count;i++)
        {
            using var mesh=f.Upload(data);
            using(var value=mesh.GetMeta("ring_ground_shape"))
                require(value.AsGodotObject()==shape,"UploadSurface replaced the shared prepared shape.");
            require(mesh.SurfaceGetMaterial(0)==f.Material,"UploadSurface changed the caller's material identity.");
            mesh.RemoveMeta("ring_ground_shape");
        }
        rows.Add(Observation("actual_upload_metadata_write",new[]{(long)shape.GetReferenceCount()-before},gc,count));
        require(escaped.AsGodotObject()==shape&&shape.GetFaces().SequenceEqual(Fixture.Faces),
            "Upload temporary cleanup invalidated an escaping caller Variant or modified the shape.");
        GC.KeepAlive(data);GC.KeepAlive(escaped);
    }

    private static void VerifyInstallation(Fixture f,List<D> rows,Action<bool,string> require)
    {
        var shape=f.Shape();var data=f.Data(shape);var mesh=f.Own(f.Upload(data));
        var node=f.Node(new MeshInstance3D{Mesh=mesh});
        using var collision=new TerrainCollision();
        using var alias=mesh.GetMeta("ring_ground_shape");
        const int count=16;long before=shape.GetReferenceCount();int[] gc=Collections();
        for(int i=0;i<count;i++)
        {
            collision.stage(node,data.Patch.Size,data.Topology.Axis.Length-1,true);
            var collider=node.GetNode<CollisionShape3D>("NearTerrainCollision/Heightfield");
            require(collider.Shape==shape&&collider.Transform==Transform3D.Identity,
                "Prepared ground installation changed shape or transform.");
            collision.activate(node,true);
            require(node.GetNode<StaticBody3D>("NearTerrainCollision").CollisionLayer==1,
                "Prepared ground activation changed the collision layer.");
            collision.release(node);
            require(collider.Shape is null&&node.GetNode<StaticBody3D>("NearTerrainCollision").CollisionLayer==0,
                "Collision release did not relinquish its own shape reference.");
        }
        rows.Add(Observation("actual_install_release",new[]{(long)shape.GetReferenceCount()-before},gc,count));
        require(alias.AsGodotObject()==shape&&shape.GetFaces().SequenceEqual(Fixture.Faces),
            "Installation disposed a retained metadata Variant or changed prepared faces.");
        require(collision.GroundShapeHits==count&&collision.GroundShapeBuilds==0,
            "Prepared metadata no longer takes the cache-hit path.");
    }

    private static void VerifyCpuConversion(Fixture f,List<D> rows,Action<bool,string> require)
    {
        var shape=f.Shape();var data=f.Data(shape);var carrier=f.Own(f.Upload(data));
        var payload=f.Own(new TerrainCpuSurfacePayload{Data=data});
        var template=f.Own(new ArrayMesh());template.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,data.Arrays,
            flags:TerrainGpuGrids.ControlFlags);
        SetMeta(carrier,"terrain_cpu_payload",payload);SetMeta(carrier,"terrain_gpu_template",template);
        SetMeta(carrier,"terrain_gpu_material",f.Material);
        var node=f.Node(new MeshInstance3D{Mesh=carrier});
        using var collision=new TerrainCollision();
        collision.stage(node,data.Patch.Size,data.Topology.Axis.Length-1,true);
        using var sourceShapeAlias=carrier.GetMeta("ring_ground_shape");
        byte[] sourceBytes;
        using(var arrays=carrier.SurfaceGetArrays(0))
        using(var value=Variant.From(arrays))sourceBytes=GD.VarToBytes(value);
        long shapeBefore=shape.GetReferenceCount(),payloadBefore=payload.GetReferenceCount();int[] gc=Collections();
        TerrainGpuGrids.EnsureCpuSurface(node);
        var converted=f.Own((ArrayMesh)node.Mesh);
        require(converted!=carrier&&node.GetNode<CollisionShape3D>("NearTerrainCollision/Heightfield").Shape==shape,
            "CPU conversion changed the installed prepared shape.");
        using(var value=converted.GetMeta("ring_ground_shape"))
            require(value.AsGodotObject()==shape,"CPU conversion lost exact shape metadata.");
        require(converted.SurfaceGetMaterial(0)==f.Material,"CPU conversion changed the terrain material.");
        using(var arrays=converted.SurfaceGetArrays(0))
        {
            using var vertex=arrays[(int)Mesh.ArrayType.Vertex];using var indices=arrays[(int)Mesh.ArrayType.Index];
            require(vertex.AsVector3Array().SequenceEqual(data.Products!.Vertices)&&
                indices.AsInt32Array().SequenceEqual(data.Topology.Indices.ToArray()),
                "CPU conversion changed vertex/index payloads.");
            using var value=Variant.From(arrays);
            require(GD.VarToBytes(value).AsSpan().SequenceEqual(sourceBytes),
                "CPU conversion changed a native mesh array channel.");
        }
        // Remove only the new, legitimate metadata owner before measuring.
        converted.RemoveMeta("ring_ground_shape");
        rows.Add(Observation("actual_gpu_to_cpu_metadata_copy",
            new[]{(long)shape.GetReferenceCount()-shapeBefore,(long)payload.GetReferenceCount()-payloadBefore},gc,1));
        require(sourceShapeAlias.AsGodotObject()==shape&&ReferenceEquals(payload.Data,data),
            "CPU conversion disposed the source alias or changed its immutable payload.");
        collision.release(node);
    }

    private static void VerifyCaveRecords(Fixture f,List<D> rows,Action<bool,string> require)
    {
        var original=f.Shape();var data=f.Data(original);var mesh=f.Own(f.Upload(data));
        var parent=f.Node(new MeshInstance3D{Mesh=mesh});
        parent.SetMeta("tile",Vector3I.Zero);parent.SetMeta("resolution",1);
        var body=new StaticBody3D{Name="NearTerrainCollision",CollisionLayer=1,CollisionMask=0};
        var collider=new CollisionShape3D{Name="Heightfield",Shape=original};body.AddChild(collider);parent.AddChild(body);
        var patch=f.Node(new MeshInstance3D{Mesh=mesh,Visible=false});
        patch.AddChild(new StaticBody3D{Name="CaveCollision",CollisionLayer=0,CollisionMask=0});
        using var parents=Objects(parent);using var patches=Objects(patch);
        using var columns=new D{[Vector2I.Zero]=true};
        using var first=new CaveSurfaceTransaction{common_vertex_projection=false};
        using var successor=new CaveSurfaceTransaction{common_vertex_projection=false};
        D? alias=null;D? successorAlias=null;
        var originalRecords=first.records;var firstPatches=first.patches;var firstColumns=first.columns;
        var successorRecords=successor.records;var successorPatches=successor.patches;var successorColumns=successor.columns;
        try
        {
            long before=original.GetReferenceCount();int[] gc=Collections();
            require(first.prepare(parents,patches,columns,new Vector2(32,32))&&first.ready_to_commit(),
                "The real cave transaction did not prepare its shape-bearing parent.");
            // One new original_shape entry is the intended dictionary owner.
            rows.Add(Observation("actual_cave_record_production",
                new[]{(long)original.GetReferenceCount()-before-1},gc,1));
            alias=first.baseline(parent);
            var clipped=ReadShape(alias,"ground_shape");
            require(clipped is ConcavePolygonShape3D&&clipped!=original,
                "The cave fixture did not create a distinct clipped shape.");
            f.Own(clipped);
            var clippedFaces=((ConcavePolygonShape3D)clipped).GetFaces();
            require(clippedFaces.Length>0,"The cave fixture unexpectedly removed the entire parent.");
            using(var materialValue=alias["material"])
            {
                var material=materialValue.As<ShaderMaterial>();f.Own(material);
                if(material.Shader is {} shader&&shader!=f.Material.Shader)f.Own(shader);
            }
            if(first.mask_texture is {} mask)f.Own(mask);

            const int count=8;var beforeReads=References(original,clipped);gc=Collections();
            for(int i=0;i<count;i++)
            {
                require(first.commit(),"A prepared cave record failed to commit.");
                require(collider.Shape==clipped&&patch.Visible&&body.CollisionLayer==1,
                    "Cave commit changed shape publication behavior.");
                using(var materials=first.materials())require(materials.Count==1,"Cave materials lost the committed parent.");
                first.reset();
                require(collider.Shape==original&&!patch.Visible&&parent.GetSurfaceOverrideMaterial(0) is null,
                    "Cave reset failed to restore the original parent.");
            }
            rows.Add(Observation("actual_cave_commit_reset",Difference(References(original,clipped),beforeReads),gc,count));

            require(first.commit(),"The predecessor did not commit before inheritance.");
            require(successor.prepare(parents,patches,columns,new Vector2(32,32),first)&&successor.commit(),
                "A successor could not reuse the exact committed record.");
            successorAlias=successor.baseline(parent);
            require(successorAlias.RecursiveEqual(alias)&&successor.mask_texture==first.mask_texture,
                "Inheritance changed a shared record or mask.");
            alias["fixture_alias_probe"]=73;
            using(var value=successorAlias["fixture_alias_probe"])
                require(value.AsInt32()==73,"The successor copied rather than shared the inherited record.");
            alias.Remove("fixture_alias_probe");
            first.ReleaseOwnedReferences();
            require(originalRecords.Count==0&&first.patches.Count==0&&successor.records.Count==1&&
                collider.Shape==clipped&&ReadShape(alias,"original_shape")==original&&
                ReadShape(successorAlias,"ground_shape")==clipped,
                "Predecessor release changed a live successor or an escaping baseline alias.");
            successor.reset();successor.ReleaseOwnedReferences();
            require(collider.Shape==original&&ReadShape(alias,"ground_shape")==clipped&&
                ((ConcavePolygonShape3D)clipped).GetFaces().SequenceEqual(clippedFaces)&&
                original.GetFaces().SequenceEqual(Fixture.Faces),
                "Terminal release modified borrowed shape geometry or the old alias.");
            successorAlias.Dispose();successorAlias=null;
            var beforeAliasRelease=References(original,clipped);gc=Collections();
            alias.Dispose();alias=null;
            // No transaction/explicit view now owns the shared dictionary. Its
            // two different shape values must each lose exactly one reference.
            var actual=Difference(References(original,clipped),beforeAliasRelease);
            rows.Add(Observation("last_public_record_alias_release",actual.Select(value=>value+1).ToArray(),gc,1));
        }
        finally
        {
            if(successor.committed)successor.reset();
            if(first.committed)first.reset();
            successor.ReleaseOwnedReferences();first.ReleaseOwnedReferences();
            successorAlias?.Dispose();alias?.Dispose();
            first.ParentCut.ReleaseCachedReferences();successor.ParentCut.ReleaseCachedReferences();
            first.ParentCut.Dispose();successor.ParentCut.Dispose();
            // Only these known fixture-owned outer wrappers are disposed.
            // Runtime records and their resource values were never disposed by
            // the proposed implementation.
            var containers=new HashSet<IDisposable>(ReferenceEqualityComparer.Instance)
            {originalRecords,firstPatches,firstColumns,first.records,first.patches,first.columns,
             successorRecords,successorPatches,successorColumns,successor.records,successor.patches,successor.columns};
            foreach(var container in containers)container.Dispose();
        }
    }

    private static Shape3D ReadShape(D record,string name)
    {using var value=record[name];return value.As<Shape3D>();}
    private static A Objects(params GodotObject[] values)
    {var result=new A();foreach(var item in values){using var value=Variant.From(item);result.Add(value);}return result;}
    private static void Set(D dictionary,string name,GodotObject value)
    {using var item=Variant.From(value);dictionary[name]=item;}
    private static void SetMeta(GodotObject holder,string name,GodotObject value)
    {using var item=Variant.From(value);holder.SetMeta(name,item);}
    private static int[] Collections()=>new[]{GC.CollectionCount(0),GC.CollectionCount(1),GC.CollectionCount(2)};
    private static long[] References(params RefCounted[] values)=>values.Select(value=>(long)value.GetReferenceCount()).ToArray();
    private static long[] Difference(long[] after,long[] before)=>after.Zip(before,(a,b)=>a-b).ToArray();
    private static D Observation(string phase,long[] extras,int[] before,int repetitions)
    {
        int[] after=Collections();
        return new D
        {
            ["phase"]=phase,["extra_native_references"]=extras,
            ["gc_collection_delta"]=after.Zip(before,(a,b)=>a-b).ToArray(),["repetitions"]=repetitions
        };
    }

    private sealed class Fixture : IDisposable
    {
        internal static readonly Vector3[] Vertices={Vector3.Zero,new(128,0,0),new(0,0,128),new(128,0,128)};
        internal static readonly int[] Indices={0,1,2,1,3,2};
        internal static readonly Vector3[] Faces=Indices.Select(index=>Vertices[index]).ToArray();
        private readonly Node owner;
        private readonly HashSet<IDisposable> owned=new(ReferenceEqualityComparer.Instance);
        private readonly List<Node> nodes=new();
        internal ChunkTerrain Terrain{get;}=new();
        internal ShaderMaterial Material{get;}
        internal Fixture(Node owner)
        {
            this.owner=owner;
            Own(Terrain._lod_materials);Own(Terrain._cliff_texture_cache);Own(Terrain._cliff_uniform_cache);
            Material=Own(new ShaderMaterial{Shader=Own(new Shader{Code=ShaderCode})});
            using var material=Variant.From(Material);Terrain._lod_materials[0]=material;
        }
        internal T Own<T>(T value) where T:class,IDisposable {owned.Add(value);return value;}
        internal T Node<T>(T node) where T:Node {nodes.Add(node);owner.AddChild(node);return node;}
        internal ConcavePolygonShape3D Shape()=>Own(new ConcavePolygonShape3D{Data=Faces});
        internal TerrainRingMeshGeometry.Data Data(ConcavePolygonShape3D shape)
        {
            var topology=new TerrainRingTopology().Get(1,false,TerrainRingLayout.Mask.None);
            var products=new TerrainVertexProducts(Vertices.ToArray(),Enumerable.Repeat(Vector3.Up,4).ToArray(),
                Enumerable.Repeat(new Color(0,1,0,0),4).ToArray(),new Vector2[4],new Vector2[4],
                new float[16],new float[16],new float[16],new float[16]);
            var arrays=Own(products.ToArrays(topology));
            var data=new TerrainRingMeshGeometry.Data(new TerrainRingLayout.Patch(Vector3I.Zero,128,TerrainRingLayout.Mask.None),
                topology,arrays,Array.Empty<byte>(),0,0,-1,Array.Empty<byte>(),0)
            {
                Products=products,PreparedGroundShape=shape,AuthoritativeGround=arrays,
                Collision=Own(new D{["heights"]=Array.Empty<float>(),["ground_faces"]=Faces,
                    ["structure_faces"]=Array.Empty<Vector3>(),["cavity_faces"]=Array.Empty<Vector3>()})
            };
            Own(data.Structures);Own(data.Features);Own(data.StructureFlow);Own(data.LocalWater);
            return data;
        }
        internal ArrayMesh Upload(TerrainRingMeshGeometry.Data data)=>
            (ArrayMesh)(ShapeMetadataLifetimeChecks.Upload.Invoke(Terrain,new object[]{data,data.Arrays,false})
                ??throw new InvalidOperationException("Actual UploadRing returned no mesh."));
        public void Dispose()
        {
            for(int i=nodes.Count-1;i>=0;i--)if(GodotObject.IsInstanceValid(nodes[i]))nodes[i].Free();
            nodes.Clear();
            Terrain.Free();
            foreach(var value in owned.Where(value=>value is A or D))value.Dispose();
            foreach(var value in owned.Where(value=>value is not A&&value is not D).Reverse())value.Dispose();
            owned.Clear();
        }
    }
}
