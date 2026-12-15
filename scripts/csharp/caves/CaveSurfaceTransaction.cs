using Godot;
using System;
using System.Collections.Generic;
using PredatorIsle.Terrain;
using A = Godot.Collections.Array;
using D = Godot.Collections.Dictionary;

namespace PredatorIsle.Caves;
/// <summary>Prepare hidden resources, then exchange a complete visual/physics cut atomically.</summary>
public partial class CaveSurfaceTransaction : RefCounted
{
    private static long clippedShapes,clippedTriangles,parentShapeAssignments;
    private static double clippingMilliseconds,worstClippingMilliseconds,shapeAssignmentMilliseconds,worstShapeAssignmentMilliseconds;
    private static long clippingManagedBytes;
    private static readonly Dictionary<string,(double Total,double Worst,long Calls)> preparationTimings=new();
    private static ulong PreparationStage(string phase,ulong began)
    {
        ulong now=Time.GetTicksUsec();double milliseconds=(now-began)/1000.0;
        var previous=preparationTimings.GetValueOrDefault(phase);
        preparationTimings[phase]=(previous.Total+milliseconds,Math.Max(previous.Worst,milliseconds),previous.Calls+1);
        return now;
    }
    private static D PreparationTimings()
    {
        var result=new D();foreach(var item in preparationTimings)
            result[item.Key]=new D{["total_ms"]=item.Value.Total,["worst_ms"]=item.Value.Worst,["calls"]=item.Value.Calls};
        return result;
    }
    internal static D CollisionProfile=>new()
    {
        ["clipped_shapes"]=clippedShapes,["clipped_triangles"]=clippedTriangles,
        ["clipping_ms"]=clippingMilliseconds,["worst_clipping_ms"]=worstClippingMilliseconds,
        ["clipping_managed_bytes"]=clippingManagedBytes,["preparation_stages"]=PreparationTimings(),
        ["parent_shape_assignments"]=parentShapeAssignments,
        ["parent_shape_assignment_ms"]=shapeAssignmentMilliseconds,
        ["worst_parent_shape_assignment_ms"]=worstShapeAssignmentMilliseconds
    };
    internal CaveSurfaceCut ParentCut { get; init; } = new();
    internal CaveParentCollisionPreparation? CollisionPreparation {get;init;}
    internal IReadOnlyDictionary<Vector3I,CaveSurfaceCut.GroundCut>? PreparedManagedGround {get;set;}
    internal CaveParentCollisionPreparation.Ticket? NativePreparation {get;private set;}
    internal void CancelPreparation()=>NativePreparation?.Cancel();
    // Discard a stale/failed transaction, never a currently committed cut.
    // Its ticket takes the last retirement ownership until the native query
    // is collected (including cancellation before dispatch and shutdown).
    internal void Abandon()
    {
        if(committed)throw new InvalidOperationException("Cannot abandon a committed cave cut.");
        if(NativePreparation is {} ticket)ticket.RetireTransaction(this);
        else ReleaseOwnedReferences();
    }
    private readonly TerrainCollision _collision = new();
    private Vector2I maskOrigin;
    private readonly HashSet<ulong> inheritedParents = new();
    private Func<bool>? localPublicationFence;
    internal int StateWrites { get; private set; }
    public A records { get; set; } = new();
    public A patches { get; set; } = new();
    public D columns { get; set; } = new();
    public bool prepared { get; set; }
    public bool committed { get; set; }
    public ImageTexture? mask_texture { get; set; }
    public GodotObject? previous { get; set; }
    public bool collision_enabled { get; set; } = true;
    public bool common_vertex_projection { get; set; } = true;
    private static Variant Get(D d, string key, Variant fallback = default) => d.ContainsKey(key) ? d[key] : fallback;
    private static Variant ObjectValue(GodotObject? value) => value == null ? default : Variant.From(value);
    // Most terrain owners do not belong to the active cave cut. Do not
    // allocate an empty native dictionary or resolve the mesh Variant of
    // every unrelated parent for each streamed upload/retirement.
    private D? FindBaseline(MeshInstance3D node)
    {
        if(!GodotObject.IsInstanceValid(node))return null;
        int count=records.Count;
        for(int i=0;i<count;i++)
        {
            using var value=records[i];var record=value.AsGodotDictionary();
            using var owner=record["node"];
            if(owner.AsGodotObject()==node)
            {
                using var mesh=record["mesh"];
                if(node.Mesh==mesh.As<Mesh>())return record;
            }
            record.Dispose();
        }
        return null;
    }
    public D baseline(MeshInstance3D node)=>FindBaseline(node)??new D();
    public bool prepare(A nodes, A replacements, D requested_columns, Vector2 center) => prepare(nodes, replacements, requested_columns, center, null, new D());
    public bool prepare(A nodes, A replacements, D requested_columns, Vector2 center, GodotObject? prior) => prepare(nodes, replacements, requested_columns, center, prior, new D());
    public bool prepare(A nodes, A replacements, D requested_columns, Vector2 center, GodotObject? prior, D prepared_ground)
    {
        if (prepared || committed || requested_columns.Count == 0) return false;
        ulong stage=Time.GetTicksUsec();
        records.Clear(); patches.Clear(); columns.Clear(); inheritedParents.Clear(); mask_texture = null; previous = null;localPublicationFence=null;
        var predecessor=prior as CaveSurfaceTransaction;
        bool reuseMask=predecessor?.mask_texture!=null &&
            predecessor.common_vertex_projection==common_vertex_projection &&
            predecessor.columns.RecursiveEqual(requested_columns);
        if(reuseMask)
        {
            mask_texture=predecessor!.mask_texture;
            maskOrigin=predecessor.maskOrigin;
        }
        else
        {
            var centerCell=(Vector2I)(center/64).Floor();
            long radius=0;
            foreach(var value in requested_columns.Keys)
            {
                var cell=value.AsVector2I();
                radius=Math.Max(radius,Math.Max(Math.Abs((long)cell.X-centerCell.X),Math.Abs((long)cell.Y-centerCell.Y)));
            }
            int side=(int)Math.Clamp((radius+1)*2,16,1024);
            var mask=ParentCut.mask(requested_columns,center,side);
            if(mask.Count==0 || mask["columns"].AsGodotDictionary().Count!=requested_columns.Count)return false;
            maskOrigin=mask["origin_cell"].AsVector2I();
            mask_texture=ImageTexture.CreateFromImage(Image.CreateFromData(side,side,false,
                Image.Format.R8,mask["r8_bytes"].AsByteArray()));
        }
        previous=prior;
        columns=requested_columns.Duplicate();
        stage=PreparationStage("mask",stage);
        var newShapes=new List<ConcavePolygonShape3D>();
        foreach (var raw in replacements)
        {
            if (raw.VariantType != Variant.Type.Object || raw.AsGodotObject() is not MeshInstance3D node || !GodotObject.IsInstanceValid(node) || node.Mesh == null || !node.IsInsideTree() || node.IsQueuedForDeletion()) return false;
            var body = node.GetNodeOrNull<StaticBody3D>("CaveCollision"); bool retained = prior is CaveSurfaceTransaction current && current.committed && current.patches.Contains(raw);
            if (body == null || (!retained && (body.CollisionLayer != 0 || node.Visible))) return false;
            if(!retained&&node.GetParent() is CaveStreamer stream)
                localPublicationFence??=stream.CaptureLocalPublicationFence(requested_columns);
            patches.Add(node);
        }
        if (patches.Count == 0) return false;
        stage=PreparationStage("patch_validation",stage);
        foreach (var raw in nodes)
        {
            if(raw.AsGodotObject() is MeshInstance3D candidate)TerrainGpuGrids.EnsureCpuSurface(candidate);
            if (raw.VariantType != Variant.Type.Object || raw.AsGodotObject() is not MeshInstance3D node || !GodotObject.IsInstanceValid(node) || node.Mesh == null || node.Mesh.GetSurfaceCount() == 0 || !node.GlobalBasis.IsEqualApprox(Basis.Identity)) return false;
            using var inheritedValue=predecessor is null&&prior is not null?prior.Call("baseline",node):default;
            using var inherited=predecessor is not null?predecessor.baseline(node):prior is not null?inheritedValue.AsGodotDictionary():new D();
            if(reuseMask && inherited.Count>0 && inherited["transform"].AsTransform3D()==node.GlobalTransform)
            {
                using Variant inheritedReference=inherited;
                records.Add(inheritedReference);
                inheritedParents.Add(node.GetInstanceId());
                stage=PreparationStage("inherited_parent",stage);
                continue;
            }
            // A successor with a different cut mask still owns the original
            // baseline of this exact parent. Do not restore its original mesh
            // collider and immediately replace it again in the same commit.
            if(inherited.Count>0&&inherited["transform"].AsTransform3D()==node.GlobalTransform)
                inheritedParents.Add(node.GetInstanceId());
            var originalOverride = inherited.Count == 0 ? node.GetSurfaceOverrideMaterial(0) : inherited["original_override"].As<Material>();
            var material = originalOverride ?? node.Mesh.SurfaceGetMaterial(0); if (material is not ShaderMaterial source) return false;
            var shader = ParentCut.shader(source.Shader, common_vertex_projection); if (shader == null) return false;
            var replacement = (ShaderMaterial)source.Duplicate(); replacement.Shader = shader; replacement.SetShaderParameter("cave_cut_enabled", true); replacement.SetShaderParameter("cave_cut_mask", ObjectValue(mask_texture));
            if (CaveSurfaceShader.IsSharedTerrain(shader))
                replacement.SetShaderParameter("cave_common_projection", common_vertex_projection);
            replacement.SetShaderParameter("cave_cut_tile_offset", new Vector2(node.GlobalPosition.X, node.GlobalPosition.Z) / 64 - (Vector2)maskOrigin);
            stage=PreparationStage("parent_material",stage);
            var shapeNode = node.GetNodeOrNull<CollisionShape3D>("NearTerrainCollision/Heightfield"); Shape3D? originalShape = null, groundShape = null;
            if (shapeNode != null)
            {
                using var inheritedShape=inherited.Count==0?default:inherited["original_shape"];
                originalShape=inherited.Count==0?shapeNode.Shape:inheritedShape.As<Shape3D>();groundShape=originalShape;
                int resolution = node.GetMeta("resolution", 0).AsInt32(); var tile = node.GetMeta("tile", Vector3I.Zero).AsVector3I();
                if (originalShape != null && tile.Z <= 1)
                {
                    CaveSurfaceCut.GroundCut cut;
                    var clipped = Get(prepared_ground, tile.ToString(), new D()).AsGodotDictionary();
                    if(PreparedManagedGround is not null&&PreparedManagedGround.TryGetValue(tile,out var managed))
                    {
                        cut=managed;
                    }
                    else if (clipped.Count == 0)
                    {
                        var data = node.Mesh.GetMeta("collision_data", new D()).AsGodotDictionary(); var faces = Get(data, "ground_faces", System.Array.Empty<Vector3>()).AsVector3Array();
                        if (faces.Length == 0)
                        {
                            var arrays = node.Mesh.HasMeta("terrain_cpu_arrays") ? node.Mesh.GetMeta("terrain_cpu_arrays").AsGodotArray() : ((ArrayMesh)node.Mesh).SurfaceGetArrays(0);
                            if (resolution < 1 || arrays.Count == 0) return false; faces = _collision.surface_faces(arrays, resolution);
                        }
                        ulong clipStart=Time.GetTicksUsec();
                        long allocation=GC.GetAllocatedBytesForCurrentThread();
                        cut = ParentCut.CutGround(faces, node.GlobalPosition, columns);
                        double clipMilliseconds=(Time.GetTicksUsec()-clipStart)/1000.0;
                        clippingMilliseconds+=clipMilliseconds;worstClippingMilliseconds=Math.Max(worstClippingMilliseconds,clipMilliseconds);
                        clippingManagedBytes+=GC.GetAllocatedBytesForCurrentThread()-allocation;
                    }
                    else
                    {
                        if(!clipped["valid"].AsBool())return false;
                        int removed=clipped["removed_source_triangles"].AsInt32(),split=clipped["split_source_triangles"].AsInt32();
                        cut=new(true,removed>0||split>0?clipped["faces"].AsVector3Array():System.Array.Empty<Vector3>(),removed,split);
                    }
                    if (!cut.Valid) return false;
                    if (cut.Changed)
                    {
                        var clippedFaces=cut.Faces;
                        var shape=new ConcavePolygonShape3D { Data=clippedFaces };
                        groundShape=shape;
                        // A fully replaced parent intentionally has no ground
                        // left. Jolt has no native mesh to compile in that case;
                        // querying an empty concave shape is an engine error.
                        if(clippedFaces.Length>0)newShapes.Add(shape);
                        clippedShapes++;clippedTriangles+=clippedFaces.LongLength/3;
                    }
                }
            }
            stage=PreparationStage("parent_shape_and_clip",stage);
            using var originalShapeReference=ObjectValue(originalShape);
            using var groundShapeReference=ObjectValue(groundShape);
            using var meshReference=ObjectValue(node.Mesh);
            using var overrideReference=ObjectValue(originalOverride);
            using Variant materialReference=replacement;
            using var parentRecord=new D { ["node"] = node, ["mesh"] = meshReference, ["transform"] = node.GlobalTransform, ["original_override"] = overrideReference, ["material"] = materialReference,
                ["shape_node"] = ObjectValue(shapeNode), ["original_shape"] = originalShapeReference, ["ground_shape"] = groundShapeReference,
                ["original_shape_transform"] = inherited.Count == 0 && shapeNode != null ? shapeNode.Transform : Get(inherited, "original_shape_transform", Transform3D.Identity) };
            using Variant parentRecordReference=parentRecord;
            records.Add(parentRecordReference);
            stage=PreparationStage("parent_record",stage);
        }
        NativePreparation=CollisionPreparation?.Enqueue(newShapes);
        PreparationStage("native_initialization",stage);
        prepared = true; return true;
    }
    public bool ready_to_commit()
    {
        if (!prepared || committed) return false;
        if(NativePreparation is {Ready:false})return false;
        return InputsCurrent()&&(localPublicationFence is null||localPublicationFence());
    }
    // On-demand observation only: do not collect, dispatch or join the native
    // ticket, and do not apply any visual/physics state while diagnosing a wait.
    internal D ReadinessDiagnostics
    {
        get
        {
            var native=NativePreparation;
            bool inputsCurrent=InputsCurrent();
            bool rimReady=localPublicationFence is null||localPublicationFence();
            return new D
            {
                ["prepared"]=prepared,["committed"]=committed,["inputs_current"]=inputsCurrent,
                ["ready"]=prepared&&!committed&&(native is null||native.Ready)&&inputsCurrent&&rimReady,
                ["local_rim_ready"]=rimReady,
                ["native_ticket"]=native is not null,["native_complete"]=native?.Complete??true,
                ["native_ready"]=native?.Ready??true,["native_cancelled"]=native?.Cancelled??false,
                ["native_error"]=native?.Error??"",["native_shape_references"]=native?.Shapes.Length??0,
                ["parent_records"]=records.Count,["patches"]=patches.Count,["columns"]=columns.Count
            };
        }
    }
    internal bool InputsCurrent()
    {
        for(int i=0;i<records.Count;i++)
        {
            using var value=records[i];using var record=value.AsGodotDictionary();
            var node=record["node"].As<MeshInstance3D>();using var mesh=record["mesh"];
            if(!GodotObject.IsInstanceValid(node)||node.IsQueuedForDeletion()||node.Mesh!=mesh.As<Mesh>()||node.GlobalTransform!=record["transform"].AsTransform3D())return false;
        }
        foreach (var value in patches) { var node = value.As<MeshInstance3D>(); if (!GodotObject.IsInstanceValid(node) || node.IsQueuedForDeletion() || node.Mesh == null) return false; } return true;
    }
    public void restore_node(D record)
    {
        var node=record["node"].As<MeshInstance3D>();using var mesh=record["mesh"];
        if(!GodotObject.IsInstanceValid(node)||node.Mesh!=mesh.As<Mesh>())return;
        SetParentState(node, record, true);
    }
    public void apply_node(MeshInstance3D node)
    {
        using var record=FindBaseline(node);if(record is null)return;
        SetParentState(node, record, false);
    }

    // The transaction already owns the exact set of affected parent records.
    // Do not perform an O(all ring owners * cave records) baseline scan on
    // every independent terrain publication. A recycled node with the same
    // tile key must never inherit an obsolete cave material or collider.
    internal void ApplyActiveParents(D active)
    {
        if(!committed||records.Count==0)return;
        for(int i=0;i<records.Count;i++)
        {
            using var raw=records[i];using var record=raw.AsGodotDictionary();
            using var owner=record["node"];var node=owner.As<MeshInstance3D>();
            if(!GodotObject.IsInstanceValid(node)||node.IsQueuedForDeletion())continue;
            using var tile=node.GetMeta("tile",Vector3I.Zero);
            if(!active.TryGetValue(tile,out var current))continue;
            using(current)
            {
                if(current.AsGodotObject()!=node)continue;
                using var mesh=record["mesh"];
                if(node.Mesh!=mesh.As<Mesh>()||node.GlobalTransform!=record["transform"].AsTransform3D())continue;
                SetParentState(node,record,false);
            }
        }
    }

    // Avoid redundant RenderingServer/PhysicsServer updates, particularly when
    // a camera changes terrain rings while the same cave mouth stays open.
    private void SetParentState(MeshInstance3D node, D record, bool restore)
    {
        using var materialReference=record[restore?"original_override":"material"];
        var material=materialReference.As<Material>();
        if (node.GetSurfaceOverrideMaterial(0) != material)
        {
            node.SetSurfaceOverrideMaterial(0, material);
            StateWrites++;
        }
        var shapeNode = record["shape_node"].As<CollisionShape3D>();
        if (!GodotObject.IsInstanceValid(shapeNode)) return;
        using var shapeReference=record[restore?"original_shape":"ground_shape"];
        var shape=shapeReference.As<Shape3D>();
        if (shapeNode.Shape != shape)
        {
            ulong began=Time.GetTicksUsec();
            shapeNode.Shape = shape;
            double duration=(Time.GetTicksUsec()-began)/1000.0;
            parentShapeAssignments++;shapeAssignmentMilliseconds+=duration;
            worstShapeAssignmentMilliseconds=Math.Max(worstShapeAssignmentMilliseconds,duration);
            StateWrites++;
        }
        using var originalReference=record["original_shape"];
        var transform = restore || shape == originalReference.As<Shape3D>() ?
            record["original_shape_transform"].AsTransform3D() : Transform3D.Identity;
        if (shapeNode.Transform != transform)
        {
            shapeNode.Transform = transform;
            StateWrites++;
        }
    }

    private void SetPatchState(MeshInstance3D node, bool visible, uint layer)
    {
        if (node.Visible != visible) { node.Visible = visible; StateWrites++; }
        var body = node.GetNode<StaticBody3D>("CaveCollision");
        if (body.CollisionLayer != layer) { body.CollisionLayer = layer; StateWrites++; }
    }
    public bool commit()
    {
        if (!ready_to_commit()) return false;
        if (previous is CaveSurfaceTransaction native)
        {
            for(int i=0;i<native.records.Count;i++)
            {
                using var value=native.records[i];using var record=value.AsGodotDictionary();
                var node = record["node"].As<MeshInstance3D>();
                // A retained record already holds the new transaction's exact
                // mask, material and clipped collision. Do not restore then cut.
                if (GodotObject.IsInstanceValid(node) && inheritedParents.Contains(node.GetInstanceId())) continue;
                native.restore_node(record);
            }
        }
        else if (previous != null)
            foreach (var value in previous.Get("records").AsGodotArray()) previous.Call("restore_node", value);
        for(int i=0;i<records.Count;i++)
        {
            using var value=records[i];using var record=value.AsGodotDictionary();
            SetParentState(record["node"].As<MeshInstance3D>(),record,false);
        }
        foreach (var value in patches) SetPatchState(value.As<MeshInstance3D>(), true, collision_enabled ? 1u : 0u);
        if (previous != null)
        {
            foreach (var value in previous.Get("patches").AsGodotArray()) { var node = value.As<MeshInstance3D>(); if (GodotObject.IsInstanceValid(node) && !patches.Contains(value)) { SetPatchState(node, false, 0); } }
            previous.Set("committed", false);
        }
        previous = null; localPublicationFence=null; committed = true; return true;
    }
    public void reset()
    {
        CancelPreparation();localPublicationFence=null;
        if(committed)for(int i=0;i<records.Count;i++)
        {
            using var value=records[i];using var record=value.AsGodotDictionary();
            restore_node(record);
        }
        foreach (var value in patches) { var node = value.As<MeshInstance3D>(); if (GodotObject.IsInstanceValid(node)) { SetPatchState(node, false, 0); } } committed = false;
    }
    /// <summary>
    /// Terminal owner release after native preparation has joined. Rollback is
    /// deliberately separate: an obsolete predecessor may share its patches,
    /// record dictionaries, mask, materials and shapes with a live successor.
    /// Only this transaction's outer holders are cleared; borrowed values stay
    /// valid and no scene state or Resource is changed here.
    /// </summary>
    internal void ReleaseOwnedReferences()
    {
        if(committed)throw new InvalidOperationException("Restore the committed cave cut before releasing its owner references.");
        if(NativePreparation is {Complete:false})throw new InvalidOperationException("Join native cave preparation before releasing transaction references.");
        records.Clear();patches.Clear();columns.Clear();inheritedParents.Clear();
        mask_texture=null;previous=null;NativePreparation=null;localPublicationFence=null;prepared=false;
    }
    public void release_node(MeshInstance3D node) { using var record=FindBaseline(node);if(record is not null)restore_node(record); }
    public A materials() { var result = new A(); if (committed) foreach (var value in records) result.Add(value.AsGodotDictionary()["material"]); return result; }
}
