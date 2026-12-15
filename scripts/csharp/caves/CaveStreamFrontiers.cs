using Godot;
using System;
using System.Collections.Generic;
using A = Godot.Collections.Array;
using D = Godot.Collections.Dictionary;

namespace PredatorIsle.Caves;
/// <summary>Temporary matching face seals keep unloaded cave neighbours safe.</summary>
public partial class CaveStreamFrontiers : RefCounted
{
    private static readonly Vector3I[] Directions = { Vector3I.Left, Vector3I.Right, Vector3I.Down, Vector3I.Up, Vector3I.Forward, Vector3I.Back };
    private static readonly Vector3[] Axes = { Vector3.Up, Vector3.Up, Vector3.Right, Vector3.Right, Vector3.Right, Vector3.Right };
    private static readonly Vector3[] Other = { Vector3.Back, Vector3.Back, Vector3.Back, Vector3.Back, Vector3.Up, Vector3.Up };
    public D build(GodotObject volume, Vector3I key) => build(volume, key, new A());
    public D build(GodotObject volume, Vector3I key, A boundary_values)
        => Build(volume,key,boundary_values,false);
    internal D BuildCollision(GodotObject volume,Vector3I key,A boundaryValues)
        => Build(volume,key,boundaryValues,true);
    private D Build(GodotObject volume,Vector3I key,A boundary_values,bool collisionOnly)
    {
        var result = new D(); var origin = (Vector3)key * 64; using var mesher = new CaveMesher();
        if (!volume.Call("has_chunk", key).AsBool()) return result;
        var portal = volume as PortalCaveField;
        bool portalSurface=portal?.include_surface_air==true;
        double cover = volume.Get("opening_rock_cover").AsDouble();
        // An entrance is extracted with its own opening cover. Adding a roof
        // here changes the clipped passage and leaves gaps beside the portal.
        // Ordinary underground chunks retain their existing six-metre cover.
        if(!portalSurface)volume.Set("opening_rock_cover", Math.Max(6, cover));
        try
        {
            bool caveOnly = volume.HasMethod("cave_sample");
            mesher.PrepareCrossings(volume, caveOnly);
            var refinement=volume is CaveField nativeField?new CaveAdaptiveRefinement(nativeField):null;
            for (int face = 0; face < 6; face++)
            {
                var direction = (Vector3)Directions[face]; var start = origin + direction.Max(Vector3.Zero) * 64;
                var u = Axes[face]; var v = Other[face]; var points = new Vector3[1089]; var values = new float[1089];
                var caveValues=portalSurface?new float[1089]:null;
                var groundValues=portalSurface?new float[1089]:null;
                float[]? reuse = boundary_values.Count == 6 ? boundary_values[face].AsFloat32Array() : null;
                if (reuse?.Length != 1089) reuse = null;
                for (int y = 0; y < 33; y++) for (int x = 0; x < 33; x++)
                {
                    int index = x + y * 33; var point = start + u * x * 2 + v * y * 2; points[index] = point;
                    if(portalSurface)
                    {
                        // Seal only cave air beneath the ground, not the
                        // exterior daylight air included by the portal field.
                        float cave=(float)portal!.cave_sample(point);
                        // A solid cave sample is already outside the seal;
                        // defer its terrain query unless a crossing uses it.
                        float ground=cave<0?(float)(point.Y-portal.surface_height(new Vector2(point.X,point.Z))):float.NaN;
                        caveValues![index]=cave;groundValues![index]=ground;
                        values[index]=cave<0?Math.Max(cave,ground):cave;
                    }
                    else values[index] = reuse != null ? reuse[index] : (float)(portal != null ? portal.cave_sample(point) : caveOnly ? volume.Call("cave_sample", point).AsDouble() : volume is ICaveField native ? native.Sample(point) : volume.Call("sample", point).AsDouble());
                }
                var vertices = new List<Vector3>(); var inward = -direction;
                for (int y = 0; y < 32; y++) for (int x = 0; x < 32; x++)
                {
                    int a = x + y * 33;
                    EmitFace(a,a+1,a+34);EmitFace(a,a+34,a+33);
                }
                if (vertices.Count == 0) continue;
                var arrays = new A(); arrays.Resize((int)Mesh.ArrayType.Max); arrays[(int)Mesh.ArrayType.Vertex] = vertices.ToArray();
                if(!collisionOnly)
                {
                    var normals = new Vector3[vertices.Count]; var colors = new Color[vertices.Count];
                    System.Array.Fill(normals, inward); System.Array.Fill(colors, new Color(.38f, .35f, .3f, 1));
                    arrays[(int)Mesh.ArrayType.Normal] = normals; arrays[(int)Mesh.ArrayType.Color] = colors;
                }
                result[face] = arrays;
                void EmitFace(int a,int b,int c)
                {
                    if(refinement is not {Enabled:true})
                    {Emit(a,b,c);return;}
                    var p=points[a];var q=points[b];var r=points[c];
                    if(!refinement.SplitEdge(p,q)&&!refinement.SplitEdge(q,r)&&!refinement.SplitEdge(r,p))
                    {Emit(a,b,c);return;}
                    Span<Vector3> triangles=stackalloc Vector3[12];
                    int count=refinement.Face(p,q,r,triangles);
                    Span<Vector3> fine=stackalloc Vector3[12];
                    for(int i=0;i<count;i++)
                    {
                        var p1=triangles[i*3];var q1=triangles[i*3+1];var r1=triangles[i*3+2];
                        int sub=refinement.Face(p1,q1,r1,fine,true);
                        for(int j=0;j<sub;j++)EmitFine(fine[j*3],fine[j*3+1],fine[j*3+2]);
                    }
                }
                void EmitFine(Vector3 a,Vector3 b,Vector3 c)
                {
                    Span<Vector3> p=stackalloc Vector3[3]{a,b,c};
                    Span<float> value=stackalloc float[3];
                    Span<float> cave=stackalloc float[3];
                    Span<float> ground=stackalloc float[3];
                    for(int i=0;i<3;i++)
                    {
                        cave[i]=(float)(portal is not null?portal.cave_sample(p[i]):
                            volume is ICaveField native?native.Sample(p[i]):volume.Call("sample",p[i]).AsDouble());
                        ground[i]=portalSurface?(float)(p[i].Y-portal!.surface_height(new Vector2(p[i].X,p[i].Z))):float.NegativeInfinity;
                        value[i]=portalSurface?Math.Max(cave[i],ground[i]):cave[i];
                    }
                    Span<Vector3> polygon=stackalloc Vector3[6];int count=0;
                    for(int i=0;i<3;i++)
                    {
                        int j=(i+1)%3;
                        if(value[i]<0)polygon[count++]=p[i];
                        if((value[i]<0)==(value[j]<0))continue;
                        int inside=value[i]<0?i:j,outside=inside==i?j:i;
                        var from=p[inside];var to=p[outside];var best=to;
                        if(cave[outside]>=0)best=mesher.crossing(from,to,cave[inside],cave[outside]);
                        if(portalSurface&&ground[outside]>=0)
                        {
                            var surface=from.Lerp(to,Math.Clamp(ground[inside]/(ground[inside]-ground[outside]),0,1));
                            if(from.DistanceSquaredTo(surface)<from.DistanceSquaredTo(best))best=surface;
                        }
                        polygon[count++]=best;
                    }
                    for(int i=1;i<count-1;i++)
                    {
                        var first=polygon[0];var second=polygon[i];var third=polygon[i+1];
                        var normal=(third-first).Cross(second-first);
                        if(normal.LengthSquared()==0)continue;
                        if(normal.Dot(inward)<0)(second,third)=(third,second);
                        vertices.Add(first-origin);vertices.Add(second-origin);vertices.Add(third-origin);
                    }
                }
                void Emit(int a, int b, int c)
                {
                    if (values[a] >= 0 && values[b] >= 0 && values[c] >= 0) return;
                    Span<int> indices = stackalloc int[3] { a, b, c }; Span<Vector3> polygon = stackalloc Vector3[6]; int count = 0;
                    for (int i = 0; i < 3; i++)
                    {
                        int first = indices[i], next = indices[(i + 1) % 3];
                        if (values[first] < 0) polygon[count++] = points[first];
                        if ((values[first] < 0) != (values[next] < 0)) polygon[count++] = Crossing(first,next);
                    }
                    for (int i = 1; i < count - 1; i++)
                    {
                        var p = polygon[0]; var q = polygon[i]; var r = polygon[i + 1]; var normal = (r - p).Cross(q - p);
                        if (normal.LengthSquared() == 0) continue; if (normal.Dot(inward) < 0) (q, r) = (r, q);
                        vertices.Add(p - origin); vertices.Add(q - origin); vertices.Add(r - origin);
                    }
                }
                Vector3 Crossing(int a,int b)
                {
                    if(!portalSurface)return mesher.crossing(points[a],points[b],values[a],values[b]);
                    // The clipped air is the intersection of cave air and
                    // below-ground space. Its boundary is whichever of those
                    // two surfaces is reached first from the air endpoint.
                    int inside=values[a]<0?a:b,outside=inside==a?b:a;
                    Vector3 from=points[inside],to=points[outside],best=to;
                    if(caveValues![outside]>=0)
                        best=mesher.crossing(from,to,caveValues[inside],caveValues[outside]);
                    float outsideGround=groundValues![outside];
                    if(float.IsNaN(outsideGround))
                    {
                        var point=points[outside];
                        groundValues[outside]=outsideGround=(float)(point.Y-portal!.surface_height(new Vector2(point.X,point.Z)));
                    }
                    if(outsideGround>=0)
                    {
                        float t=groundValues[inside]/(groundValues[inside]-outsideGround);
                        var surface=from.Lerp(to,Math.Clamp(t,0,1));
                        if(from.DistanceSquaredTo(surface)<from.DistanceSquaredTo(best))best=surface;
                    }
                    return best;
                }
            }
            return result;
        }
        finally { volume.Set("opening_rock_cover", cover); }
    }
    private readonly HashSet<Vector2I> pendingPortalColumns=new();
    private D? publishedPortalKeys;

    internal bool SetPendingPortalColumns(IEnumerable<Vector2I> columns,D surfaceOwned)
    {
        var next=new HashSet<Vector2I>(columns);
        bool changed=!pendingPortalColumns.SetEquals(next);
        pendingPortalColumns.Clear();pendingPortalColumns.UnionWith(next);
        publishedPortalKeys=next.Count==0?null:surfaceOwned;
        return changed;
    }
    // A regular cave cell may be present before its portal replacement.
    // Its visibility (or a completed nil) does not certify that the daylight
    // geometry on that side of a local entrance is ready.
    internal static bool HoldPortalBoundary(Vector3I from,Vector3I to,HashSet<Vector2I> pending,D owned)
    {
        if(from.X==to.X&&from.Z==to.Z)return false;
        bool fromPortal=owned.ContainsKey(from),toPortal=owned.ContainsKey(to);
        return fromPortal&&!toPortal&&pending.Contains(new Vector2I(to.X,to.Z))||
            toPortal&&!fromPortal&&pending.Contains(new Vector2I(from.X,from.Z));
    }
    private Shader? occlusionShader;
    private ShaderMaterial? sharedOcclusion, legacyOcclusion;
    internal void ReleaseCachedReferences()
    {
        occlusionShader=null;
        sharedOcclusion=null;
        legacyOcclusion=null;
        pendingPortalColumns.Clear();publishedPortalKeys=null;
    }
    private ShaderMaterial Occlusion(bool commonProjection)
    {
        // A frontier is not rock geometry. Use a dark, opaque cave-air
        // termination, without sky illumination, gloss, or cast shadows.
        // Its only triangles are the canonical clipped air opening.
        occlusionShader ??= new Shader { Code = """
            shader_type spatial;
            render_mode unshaded, cull_disabled, fog_disabled;
            #include "res://shaders/cave_vertex_projection.gdshaderinc"
            void vertex(){
                POSITION=cave_project_vertex(VERTEX,MODEL_MATRIX,VIEW_MATRIX,INV_VIEW_MATRIX,PROJECTION_MATRIX,MODELVIEW_MATRIX);
            }
            void fragment(){ALBEDO=vec3(.012,.010,.008);}
            """ };
        if(commonProjection && sharedOcclusion is not null)return sharedOcclusion;
        if(!commonProjection && legacyOcclusion is not null)return legacyOcclusion;
        var material=new ShaderMaterial{Shader=occlusionShader};
        material.SetShaderParameter("cave_common_projection",commonProjection);
        if(commonProjection)sharedOcclusion=material;else legacyOcclusion=material;
        return material;
    }

    public void attach(MeshInstance3D parent, D payload, Material material, bool shadows)
    {
        if (payload.Count == 0) return;
        var container = new Node3D { Name = "CaveFrontiers" }; parent.AddChild(container);
        foreach (var entry in payload)
        {
            var arrays = entry.Value.AsGodotArray();
            // Keep the seal initially hidden and use the same collision faces
            // for a lazily allocated visual occluder if this neighbour is absent.
            var node = new MeshInstance3D { Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            node.SetMeta("face", entry.Key);
            node.SetMeta("common_projection",material.GetMeta("cave_common_projection",true));
            var body = new StaticBody3D { Name = "FrontierCollision", CollisionLayer = 0, CollisionMask = 0 };
            var shape = new ConcavePolygonShape3D { BackfaceCollision = true, Data = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array() };
            body.AddChild(new CollisionShape3D { Shape = shape }); node.AddChild(body); container.AddChild(node);
        }
    }
    public void synchronize(D cells) => synchronize(cells, true);
    public void synchronize(D cells, bool collision_enabled)
        => Synchronize(cells,collision_enabled,true);

    private static bool ReadyNeighbour(D cells,Vector3I key)
    {
        if(!cells.TryGetValue(key,out var value))return false;
        // Nil is a completed, genuinely empty cell. A retired/queued native
        // node is not a readiness certificate, even if its stale key remains.
        if(value.VariantType==Variant.Type.Nil)return true;
        return value.VariantType==Variant.Type.Object&&value.AsGodotObject() is Node node&&
            GodotObject.IsInstanceValid(node)&&node.IsInsideTree()&&!node.IsQueuedForDeletion()&&
            (node is not Node3D spatial||spatial.Visible);
    }
    internal void Synchronize(D cells,bool collisionEnabled,bool renderEnabled)
    {
        foreach (var entry in cells)
        {
            var parent = entry.Value.As<Node>(); if (!GodotObject.IsInstanceValid(parent)||parent!.IsQueuedForDeletion()) continue;
            var container = parent.GetNodeOrNull<Node3D>("CaveFrontiers"); if (container == null) continue;
            foreach (var child in container.GetChildren())
            {
                var node = (MeshInstance3D)child;
                var from=entry.Key.AsVector3I();var to=from+Directions[node.GetMeta("face").AsInt32()];
                bool closed=!ReadyNeighbour(cells,to)||publishedPortalKeys is not null&&
                    HoldPortalBoundary(from,to,pendingPortalColumns,publishedPortalKeys);
                var body=node.GetNode<StaticBody3D>("FrontierCollision");
                uint layer=closed&&collisionEnabled?1u:0u;
                if(body.CollisionLayer!=layer)body.CollisionLayer=layer;
                if(closed&&renderEnabled)
                {
                    if(node.Mesh is null)
                    {
                        // Build only currently exposed faces, never duplicate
                        // all interior caps or allocate their unused normals,
                        // colours and biome payloads. The collision shape owns
                        // the exact original clipped opening vertices.
                        var shape=(ConcavePolygonShape3D)body.GetChild<CollisionShape3D>(0).Shape;
                        using var arrays=new A();
                        arrays.Resize((int)Mesh.ArrayType.Max);
                        arrays[(int)Mesh.ArrayType.Vertex]=shape.Data;
                        var mesh=new ArrayMesh();
                        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,arrays);
                        mesh.SurfaceSetMaterial(0,Occlusion(node.GetMeta("common_projection",true).AsBool()));
                        node.Mesh=mesh;
                    }
                    if(!node.Visible)node.Visible=true;
                }
                else
                {
                    if(node.Visible)node.Visible=false;
                    // Resident neighbours are represented by their real cave
                    // surfaces. Retire the temporary render mesh in the same
                    // main-thread transaction as opening its collision guard.
                    if(node.Mesh is {} retired){node.Mesh=null;retired.Dispose();}
                }
            }
        }
    }
}
