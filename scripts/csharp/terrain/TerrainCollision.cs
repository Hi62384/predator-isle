using Godot;
using System;
using System.Collections.Generic;
using A = Godot.Collections.Array;
using D = Godot.Collections.Dictionary;

namespace PredatorIsle.Terrain;

/// <summary>Worker-built collision arrays; native physics installation follows the committed cut.</summary>
public partial class TerrainCollision : RefCounted
{
    private readonly StructureCollisionIndex _index = new();
    private sealed record CachedGround(ConcavePolygonShape3D Shape,long Bytes,LinkedListNode<long> Order);
    private readonly Dictionary<long,CachedGround> groundShapes=new();
    private readonly LinkedList<long> groundOrder=new();
    private long groundShapeBytes;
    internal long GroundShapeHits{get;private set;}
    internal long GroundShapeBuilds{get;private set;}
    internal void ClearGroundShapeCache(){groundShapes.Clear();groundOrder.Clear();groundShapeBytes=0;}

    private void InstallRingGround(CollisionShape3D node,Mesh mesh,D data)
    {
        if(mesh.HasMeta("ring_ground_shape"))
        {
            // GetMeta returns an owning native Variant; the Shape property
            // acquires its own reference. Never leave a temporary owner to GC.
            using var reference=mesh.GetMeta("ring_ground_shape");
            if(reference.As<ConcavePolygonShape3D>() is {} prepared)
            {
                node.Shape=prepared;node.Position=Vector3.Zero;node.Scale=Vector3.One;GroundShapeHits++;return;
            }
        }
        long identity=mesh.GetMeta("ring_ground_revision",0L).AsInt64();
        if(identity!=0&&groundShapes.TryGetValue(identity,out var cached))
        {
            GroundShapeHits++;groundOrder.Remove(cached.Order);groundOrder.AddLast(cached.Order);
            node.Shape=cached.Shape;node.Position=Vector3.Zero;node.Scale=Vector3.One;return;
        }
        var faces=data["ground_faces"].AsVector3Array();
        if(faces.Length==0)return;
        var shape=Concave(faces);GroundShapeBuilds++;
        node.Shape=shape;node.Position=Vector3.Zero;node.Scale=Vector3.One;
        // Conservative accounting for packed triangles and the native BVH.
        long bytes=faces.LongLength*48+4096;const long budget=64L*1024*1024;
        if(identity==0||bytes>budget)return;
        while((groundShapeBytes+bytes>budget||groundShapes.Count>=128)&&groundOrder.First is {} oldest)
        {
            groundOrder.RemoveFirst();
            if(groundShapes.Remove(oldest.Value,out var prior))groundShapeBytes-=prior.Bytes;
        }
        groundShapes[identity]=new CachedGround(shape,bytes,groundOrder.AddLast(identity));groundShapeBytes+=bytes;
    }
    private const string SourceMesh = "terrain_collision_source_mesh";
    private const string SourceSpan = "terrain_collision_source_span";
    private const string SourceResolution = "terrain_collision_source_resolution";
    private const string GroundReady = "terrain_collision_ground_ready";
    private const string StructuresReady = "terrain_collision_structures_ready";
    private const string CavitiesReady = "terrain_collision_cavities_ready";
    public double heightfield_error_bound(float[] heights, int resolution)
    {
        double low = double.PositiveInfinity, high = double.NegativeInfinity, range = 0;
        int row = resolution + 1;
        foreach (float h in heights) { low = Math.Min(low, h); high = Math.Max(high, h); }
        for (int z = 0; z < resolution; z += 2)
        for (int x = 0; x < resolution; x += 2)
        {
            double blockLow = double.PositiveInfinity, blockHigh = double.NegativeInfinity;
            for (int dz = 0; dz < 3; dz++)
            for (int dx = 0; dx < 3; dx++)
            {
                double h = heights[Math.Min(z + dz, resolution) * row + Math.Min(x + dx, resolution)];
                blockLow = Math.Min(blockLow, h); blockHigh = Math.Max(blockHigh, h);
            }
            range = Math.Max(range, blockHigh - blockLow);
        }
        return range / 508.0 + 2.0 * (high - low) / 65534.0 + .00001;
    }

    public Vector3[] surface_faces(A arrays, int resolution)
    {
        var vertices = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        var indices = arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
        // Ring topology omits triangles in the hole occupied by a finer ring.
        var result = new Vector3[indices.Length];
        for (int i = 0; i < result.Length; i++) result[i] = vertices[indices[i]];
        return result;
    }

    public D prepare(A arrays, int resolution, bool terrain_enabled, A structures, D features) => prepare(arrays, resolution, terrain_enabled, structures, features, false);
    public D prepare(A arrays, int resolution, bool terrain_enabled, A structures, D features, bool index_structures)
    {
        var data = new D { ["heights"] = System.Array.Empty<float>(), ["ground_faces"] = System.Array.Empty<Vector3>(),
            ["structure_faces"] = System.Array.Empty<Vector3>(), ["cavity_faces"] = System.Array.Empty<Vector3>(), ["cavity_bounds"] = new Aabb() };
        if (terrain_enabled)
        {
            if (features.Count > 0 && features["openings"].AsVector4Array().Length > 0)
                data["ground_faces"] = features.TryGetValue("ground_collision", out var ground) ? ground : clipped_ground(arrays, features["openings"].AsVector4Array(), resolution);
            else
            {
                var vertices = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array(); var heights = new float[(resolution + 1) * (resolution + 1)];
                for (int i = 0; i < heights.Length; i++) heights[i] = vertices[i].Y;
                data["heights"] = heights;
                double bound = heightfield_error_bound(heights, resolution); data["heightfield_error_bound_m"] = bound;
                if (bound > .01) data["ground_faces"] = surface_faces(arrays, resolution);
            }
        }
        var faces = new List<Vector3>();
        foreach (var value in structures)
        {
            if (value.VariantType == Variant.Type.Nil) continue;
            var surface = value.AsGodotArray();
            if (surface.Count > 0) faces.AddRange(surface[(int)Mesh.ArrayType.Vertex].AsVector3Array());
        }
        var packedFaces = faces.ToArray(); data["structure_faces"] = packedFaces;
        if (index_structures && packedFaces.Length > 0) data["structure_index"] = _index.build(packedFaces);
        if (features.Count > 0)
        {
            var surface = features["surfaces"].AsGodotArray()[0].AsGodotArray();
            if (surface.Count > 0)
            {
                var cavity = surface[(int)Mesh.ArrayType.Vertex].AsVector3Array(); data["cavity_faces"] = cavity;
                var bounds = new Aabb(cavity[0], Vector3.Zero);
                foreach (var point in cavity) bounds = bounds.Expand(point);
                data["cavity_bounds"] = bounds;
            }
        }
        return data;
    }

    public double portal_distance(Vector3 p, Vector4 portal)
    {
        var q = new Vector2(p.X - portal.X, p.Z - portal.Y); double angle = q.Angle();
        return q.Length() - portal.Z * (1 + .1 * Math.Sin(angle * 3 + portal.W) + .06 * Math.Sin(angle * 7 - portal.W));
    }
    public Vector3[] clipped_ground(A arrays, Vector4[] portals, int resolution)
        => ClipGround(arrays,portals,checked(resolution*resolution*6));
    public Vector3[] clipped_indexed_ground(A arrays,Vector4[] portals)=>ClipGround(arrays,portals,int.MaxValue);
    private Vector3[] ClipGround(A arrays, Vector4[] portals, int maximumIndices)
    {
        var source = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        var indices = arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
        int count=Math.Min(indices.Length,maximumIndices);
        // The common terrain ring has no special surface cavity. Expand the
        // exact indexed triangles once; do not allocate a List per triangle.
        if(portals.Length==0)
        {
            var uncut=new Vector3[count];
            for(int i=0;i<count;i++)uncut[i]=source[indices[i]];
            return uncut;
        }
        var faces=new List<Vector3>(count);
        // Two reusable polygon buffers also cover the uncommon clipping path.
        var polygon=new List<Vector3>(8);var clipped=new List<Vector3>(8);
        for(int i=0;i<count;i+=3)
        {
            polygon.Clear();polygon.Add(source[indices[i]]);polygon.Add(source[indices[i+1]]);polygon.Add(source[indices[i+2]]);
            foreach (var portal in portals)
            {
                if(polygon.Count==0)break;
                // Every point of the radial opening lies within 1.16 * radius.
                // All-outside polygons are unchanged by the existing clipping
                // algorithm. A conservative rectangle rejects remote openings
                // before any atan2/sin or iterative boundary calculation.
                if(portal.IsFinite()&&portal.Z>0)
                {
                    var lo=polygon[0];var hi=lo;
                    foreach(var vertex in polygon){lo=lo.Min(vertex);hi=hi.Max(vertex);}
                    double slack=.01+Math.Max(Math.Abs((double)portal.X),Math.Abs((double)portal.Y))*1e-6;
                    double reach=portal.Z*1.16+slack;
                    if((double)lo.X>portal.X+reach||(double)hi.X<portal.X-reach||
                        (double)lo.Z>portal.Y+reach||(double)hi.Z<portal.Y-reach)continue;
                }
                clipped.Clear();
                for (int j = 0; j < polygon.Count; j++)
                {
                    var p = polygon[j]; var q = polygon[(j + 1) % polygon.Count]; bool outsideP = portal_distance(p, portal) >= 0, outsideQ = portal_distance(q, portal) >= 0;
                    if (outsideP) clipped.Add(p);
                    if (outsideP == outsideQ) continue;
                    var a = outsideP ? p : q; var b = outsideP ? q : p;
                    for (int iteration = 0; iteration < 14; iteration++)
                    {
                        var middle = (a + b) * .5f;
                        if (portal_distance(middle, portal) >= 0) a = middle; else b = middle;
                    }
                    clipped.Add(a);
                }
                (polygon,clipped)=(clipped,polygon);
            }
            for (int j = 1; j < polygon.Count - 1; j++) { faces.Add(polygon[0]); faces.Add(polygon[j]); faces.Add(polygon[j + 1]); }
        }
        return faces.ToArray();
    }
    internal D remask_ground(A arrays,D prior,D features,Action<Vector3[]>? captureFaces=null)
    {
        var data=prior.Duplicate();
        var faces=clipped_indexed_ground(arrays,features.TryGetValue("openings",out var portals)?portals.AsVector4Array():System.Array.Empty<Vector4>());
        data["ground_faces"]=faces;captureFaces?.Invoke(faces);
        return data;
    }

    public D prepare_irregular(A arrays,bool terrainEnabled,A structures,D features,bool indexStructures)
        =>PrepareIrregular(arrays,terrainEnabled,structures,features,indexStructures,null);
    internal D PrepareIrregular(A arrays,bool terrainEnabled,A structures,D features,bool indexStructures,Action<Vector3[]>? captureFaces)
    {
        var data=prepare(arrays,1,false,structures,features,indexStructures);
        if(terrainEnabled)
        {
            var faces=clipped_indexed_ground(arrays,features.TryGetValue("openings",out var portals)?portals.AsVector4Array():System.Array.Empty<Vector4>());
            data["ground_faces"]=faces;captureFaces?.Invoke(faces);
        }
        return data;
    }

    public void stage(MeshInstance3D node, double span, int resolution, bool enabled) => stage(node, span, resolution, enabled, false, default);
    public void stage(MeshInstance3D node, double span, int resolution, bool enabled, bool structure_enabled) => stage(node, span, resolution, enabled, structure_enabled, default);
    public void stage(MeshInstance3D node, double span, int resolution, bool enabled, bool structure_enabled, Variant structure_point)
    {
        var structurePoint = structure_point.VariantType == Variant.Type.Nil ? Vector3.Inf : structure_point.AsVector3();
        bool profiling = node.GetMeta("profile_collision", false).AsBool(); ulong started = profiling ? Time.GetTicksUsec() : 0;
        var body = node.GetNodeOrNull<StaticBody3D>("NearTerrainCollision");
        if (body == null && !enabled && !structure_enabled) return;
        if (body == null)
        {
            body = new StaticBody3D { Name = "NearTerrainCollision" }; node.AddChild(body);
            foreach (string name in new[] { "Heightfield", "Structures", "Cavities" }) body.AddChild(new CollisionShape3D { Name = name });
        }
        if(body.CollisionLayer!=0)body.CollisionLayer=0;
        if(body.CollisionMask!=0)body.CollisionMask=0;
        var terrainShape = body.GetNode<CollisionShape3D>("Heightfield"); var structureShape = body.GetNode<CollisionShape3D>("Structures"); var cavityShape = body.GetNode<CollisionShape3D>("Cavities");
        var mesh = node.Mesh;
        long identity = unchecked((long)(mesh?.GetInstanceId() ?? 0));
        bool sameSource = body.GetMeta(SourceMesh, -1L).AsInt64() == identity &&
            body.GetMeta(SourceSpan, double.NaN).AsDouble() == span &&
            body.GetMeta(SourceResolution, -1).AsInt32() == resolution;
        if (!sameSource)
        {
            // Pooled nodes, replacement meshes and changed sample spacing must never
            // inherit a shape from another payload, even when their tile keys match.
            ClearShapes(body);
            body.SetMeta(SourceMesh, identity); body.SetMeta(SourceSpan, span); body.SetMeta(SourceResolution, resolution);
            ClearStructureSelection(node);
        }
        bool detailsEnabled = enabled || structure_enabled;
        if(terrainShape.Disabled==enabled)terrainShape.Disabled=!enabled;
        if(structureShape.Disabled==detailsEnabled)structureShape.Disabled=!detailsEnabled;
        if(cavityShape.Disabled==detailsEnabled)cavityShape.Disabled=!detailsEnabled;
        if (mesh is null || !detailsEnabled) return;
        bool groundReady = body.GetMeta(GroundReady, false).AsBool();
        bool structuresReady = body.GetMeta(StructuresReady, false).AsBool();
        bool cavitiesReady = body.GetMeta(CavitiesReady, false).AsBool();
        if (mesh.HasMeta("collision_data"))
        {
            var data = mesh.GetMeta("collision_data").AsGodotDictionary(); ulong nodesEnd = profiling ? Time.GetTicksUsec() : 0;
            if (enabled && !groundReady)
            {
                if(mesh.HasMeta("ring_ground_revision"))InstallRingGround(terrainShape,mesh,data);
                else
                {
                    var ground=data["ground_faces"].AsVector3Array();
                    if(ground.Length>0)SetGround(terrainShape,ground);
                    else
                    {
                        var heights=data["heights"].AsFloat32Array();
                        if(heights.Length>0)SetHeightfield(terrainShape,heights,resolution,span);
                    }
                }
                body.SetMeta(GroundReady, true);
            }
            ulong terrainEnd = profiling ? Time.GetTicksUsec() : 0;
            var cell = StructureCell(structurePoint);
            if (!structuresReady || data.ContainsKey("structure_index") && node.GetMeta("structure_collision_cell", Vector3.Inf).AsVector3() != cell)
            {
                InstallStructureSubset(node,structureShape,data,structurePoint,sameSource&&structuresReady);
                body.SetMeta(StructuresReady, true);
            }
            ulong structuresEnd = profiling ? Time.GetTicksUsec() : 0;
            if (!cavitiesReady)
            {
                var cavity = data["cavity_faces"].AsVector3Array();
                if (cavity.Length > 0) cavityShape.Shape = Concave(cavity, true);
                body.SetMeta(CavitiesReady, true);
            }
            if (profiling) node.SetMeta("collision_stage_profile", new D { ["nodes_ms"] = (nodesEnd - started) / 1000.0, ["terrain_shape_ms"] = (terrainEnd - nodesEnd) / 1000.0,
                ["structure_shape_ms"] = (structuresEnd - terrainEnd) / 1000.0, ["cavity_shape_ms"] = (Time.GetTicksUsec() - structuresEnd) / 1000.0 });
            return;
        }
        if (enabled && !groundReady)
        {
            var arrays = mesh.SurfaceGetArrays(0);
            if (mesh.HasMeta("cavity_portals")) SetGround(terrainShape, mesh.HasMeta("cavity_ground_faces") ? mesh.GetMeta("cavity_ground_faces").AsVector3Array() : clipped_ground(arrays, mesh.GetMeta("cavity_portals").AsVector4Array(), resolution));
            else
            {
                var vertices = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array(); var heights = new float[(resolution + 1) * (resolution + 1)];
                for (int i = 0; i < heights.Length; i++) heights[i] = vertices[i].Y;
                SetHeightfield(terrainShape, heights, resolution, span);
            }
            body.SetMeta(GroundReady, true);
        }
        if (!structuresReady)
        {
            if (mesh.HasMeta("extension_structures"))
            {
                var faces = MeshFaces(mesh.GetMeta("extension_structures").As<ArrayMesh>());
                if (faces.Length > 0) structureShape.Shape = Concave(faces);
            }
            body.SetMeta(StructuresReady, true);
        }
        if (!cavitiesReady)
        {
            if (mesh.HasMeta("cavity_collision"))
            {
                var faces = MeshFaces(mesh.GetMeta("cavity_collision").As<ArrayMesh>());
                if (faces.Length > 0) cavityShape.Shape = Concave(faces, true);
            }
            body.SetMeta(CavitiesReady, true);
        }
    }
    private static Vector3 StructureCell(Vector3 point) => (point / (float)StructureCollisionIndex.CellMetres).Floor();
    /// <summary>
    /// Retain an installed/cave-clipped shape when the shared GPU carrier is replaced
    /// by its exact CPU surface. Other mesh replacements always invalidate in stage.
    /// </summary>
    internal static bool RebindEquivalentMesh(MeshInstance3D node, Mesh oldMesh, Mesh newMesh)
    {
        var body = node.GetNodeOrNull<StaticBody3D>("NearTerrainCollision");
        if (body is null || node.Mesh != newMesh || !oldMesh.HasMeta("terrain_cpu_payload") ||
            !newMesh.HasMeta("terrain_cpu_arrays") || !oldMesh.HasMeta("collision_data") || !newMesh.HasMeta("collision_data") ||
            body.GetMeta(SourceMesh, -1L).AsInt64() != unchecked((long)oldMesh.GetInstanceId())) return false;
        var source = oldMesh.GetMeta("terrain_cpu_payload").As<TerrainCpuSurfacePayload>().Data;
        int resolution = body.GetMeta(SourceResolution, -1).AsInt32();
        if (body.GetMeta(SourceSpan, double.NaN).AsDouble() != source.Patch.Size ||
            resolution != source.Topology.Axis.Length - 1 ||
            node.GetMeta("resolution", resolution).AsInt32() != resolution ||
            !oldMesh.GetMeta("collision_data").AsGodotDictionary().RecursiveEqual(newMesh.GetMeta("collision_data").AsGodotDictionary())) return false;
        body.SetMeta(SourceMesh, unchecked((long)newMesh.GetInstanceId()));
        return true;
    }
    private static void ClearStructureSelection(MeshInstance3D node)
    {
        foreach (string name in new[] { "structure_collision_cell", "structure_collision_triangles", "structure_collision_face_count", "structure_collision_ranges" })
            if (node.HasMeta(name)) node.RemoveMeta(name);
    }
    private static void ClearShapes(StaticBody3D body)
    {
        foreach (var child in body.GetChildren()) if (child is CollisionShape3D shape)
        { shape.Disabled = true; shape.Shape = null; shape.Transform = Transform3D.Identity; }
        foreach (string name in new[] { GroundReady, StructuresReady, CavitiesReady })
            if (body.HasMeta(name)) body.RemoveMeta(name);
    }
    private static Vector3[] MeshFaces(ArrayMesh mesh)
    {
        var faces = new List<Vector3>();
        for (int i = 0; i < mesh.GetSurfaceCount(); i++) faces.AddRange(mesh.SurfaceGetArrays(i)[(int)Mesh.ArrayType.Vertex].AsVector3Array());
        return faces.ToArray();
    }
    internal static ConcavePolygonShape3D CreateRingGroundShape(Vector3[] faces)=>Concave(faces);
    internal static void SetFlightGround(Node3D node,ConcavePolygonShape3D? shape,bool enabled)
    {
        const string name="FlightGroundCollision";
        var body=node.GetNodeOrNull<StaticBody3D>(name);
        enabled&=shape is not null;
        if(body is null)
        {
            if(!enabled)return;
            body=new StaticBody3D{Name=name,CollisionLayer=0,CollisionMask=0};
            body.AddChild(new CollisionShape3D{Name="Ground",Shape=shape});
            node.AddChild(body);
        }
        else if(enabled)
        {
            var collider=body.GetNode<CollisionShape3D>("Ground");
            if(collider.Shape!=shape)collider.Shape=shape;
        }
        uint layer=enabled?1u:0u;
        if(body.CollisionLayer!=layer)body.CollisionLayer=layer;
    }
    internal static void DetachFlightGround(Node3D node)
    {
        var body=node.GetNodeOrNull<StaticBody3D>("FlightGroundCollision");
        if(body is null)return;
        body.CollisionLayer=0;body.CollisionMask=0;
        var collision=body.GetNodeOrNull<CollisionShape3D>("Ground");
        if(collision is not null){collision.Disabled=true;collision.Shape=null;}
    }
    private static ConcavePolygonShape3D Concave(Vector3[] faces, bool backface = false)
    {
        var shape = new ConcavePolygonShape3D { BackfaceCollision = backface }; shape.SetFaces(faces); return shape;
    }
    private static void SetGround(CollisionShape3D node, Vector3[] faces) { node.Shape = Concave(faces); node.Position = Vector3.Zero; node.Scale = Vector3.One; }
    private static void SetHeightfield(CollisionShape3D node, float[] heights, int resolution, double span)
    {
        node.Shape = new HeightMapShape3D { MapWidth = resolution + 1, MapDepth = resolution + 1, MapData = heights };
        node.Position = new Vector3((float)(span * .5), 0, (float)(span * .5)); node.Scale = new Vector3((float)(span / resolution), 1, (float)(span / resolution));
    }
    public void set_structure_subset(MeshInstance3D node, CollisionShape3D shape_node, D data, Vector3 point)
        =>InstallStructureSubset(node,shape_node,data,point,false);

    private void InstallStructureSubset(MeshInstance3D node,CollisionShape3D shape,D data,Vector3 point,bool retain)
    {
        var index=data.TryGetValue("structure_index",out var metadata)?metadata.AsGodotDictionary():new D();
        // Only stage/refresh callers that have established identical mesh,
        // span and resolution may reuse the validated range identity.
        if(retain&&node.HasMeta("structure_collision_face_count")&&node.HasMeta("structure_collision_ranges"))
        {
            int count=node.GetMeta("structure_collision_face_count").AsInt32();
            var next=_index.SelectRanges(count,index,point);
            int triangles=node.GetMeta("structure_collision_triangles",0).AsInt32();
            if(next.Ranges.AsSpan().SequenceEqual(node.GetMeta("structure_collision_ranges").AsInt32Array())&&
                (triangles==0?shape.Shape is null:shape.Shape is ConcavePolygonShape3D))
            {
                node.SetMeta("structure_collision_cell",StructureCell(point));
                return;
            }
        }
        var allFaces=data["structure_faces"].AsVector3Array();
        var selection=_index.SelectRanges(allFaces.Length,index,point);
        var faces=StructureCollisionIndex.CopySelected(allFaces,selection.Ranges);
        shape.Shape=faces.Length==0?null:Concave(faces);
        node.SetMeta("structure_collision_cell",StructureCell(point));
        node.SetMeta("structure_collision_triangles",faces.Length/3);
        node.SetMeta("structure_collision_face_count",allFaces.Length);
        node.SetMeta("structure_collision_ranges",selection.Ranges);
    }
    public void refresh_structure_subset(MeshInstance3D node, Vector3 point)
    {
        if (!node.Mesh.HasMeta("collision_data")) return;
        var body = node.GetNodeOrNull<StaticBody3D>("NearTerrainCollision"); if (body == null) return;
        var data = node.Mesh.GetMeta("collision_data").AsGodotDictionary(); if (!data.ContainsKey("structure_index")) return;
        if (body.GetNode<CollisionShape3D>("Structures").Disabled) return;
        // A converted/replaced mesh is installed by stage before its new payload
        // can supply a subset. Do not pair new faces with an old retained source.
        if (body.GetMeta(SourceMesh, -1L).AsInt64() != unchecked((long)node.Mesh.GetInstanceId())) return;
        var key = StructureCell(point);
        if (node.GetMeta("structure_collision_cell", Vector3.Inf).AsVector3() == key) return;
        InstallStructureSubset(node,body.GetNode<CollisionShape3D>("Structures"),data,point,true);
    }
    public void activate(MeshInstance3D node, bool enabled)
    {
        var body = node.GetNodeOrNull<StaticBody3D>("NearTerrainCollision"); uint layer=enabled?1u:0u;if(body!=null&&body.CollisionLayer!=layer)body.CollisionLayer=layer;
    }
    public void release(MeshInstance3D node)
    {
        var body = node.GetNodeOrNull<StaticBody3D>("NearTerrainCollision"); if (body == null) return;
        body.CollisionLayer = 0; body.CollisionMask = 0; ClearShapes(body); ClearStructureSelection(node);
        foreach (string name in new[] { SourceMesh, SourceSpan, SourceResolution })
            if (body.HasMeta(name)) body.RemoveMeta(name);
    }
}
