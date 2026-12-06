using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using A = Godot.Collections.Array;
using D = Godot.Collections.Dictionary;

namespace PredatorIsle.Caves;
/// <summary>Immutable parent snapshots and worker-local decoded controls.</summary>
public partial class CaveSurfaceContext : RefCounted
{
    public D parents { get; set; } = new();
    public Callable canonical { get; set; }
    private readonly CaveSurfacePayload _payload = new();
    private Func<double,double,double>? sampleCanonical;
    private readonly Dictionary<Vector2I,double> groundGrid = new();
    internal bool CompactGpuPayload { get; set; }
    private sealed class Parent
    {
        internal required Vector3 Origin; internal required double Span; internal required int Resolution;
        internal required CaveSurfacePayload.Buffer Buffer; internal required bool Normalize; internal bool CanonicalSurface;
        internal readonly Dictionary<int, float[]> Decoded = new();
    }
    private readonly Dictionary<string, Parent> _parents = new(StringComparer.Ordinal);
    private readonly Dictionary<Vector2, double> _heights = new(); private readonly List<Vector2> _heightRing = new(); private int _heightCursor;
    public bool configure(A records, Callable original_height)
    {
        parents.Clear(); _parents.Clear(); groundGrid.Clear(); sampleCanonical = CaveHeightSampler.Bind(original_height); canonical = original_height; _heights.Clear(); _heightRing.Clear(); _heightCursor = 0;
        if (!(original_height.Delegate != null || GodotObject.IsInstanceValid(original_height.Target) && original_height.Target.HasMethod(original_height.Method))) return false;
        foreach (var value in records)
        {
            var record = value.AsGodotDictionary();
            foreach (string key in new[] { "id", "origin", "span", "resolution", "arrays" }) if (!record.ContainsKey(key)) return Reject();
            var origin = record["origin"].AsVector3(); double span = record["span"].AsDouble(); int resolution = record["resolution"].AsInt32(); var arrays = record["arrays"].AsGodotArray();
            if (!origin.IsFinite() || !double.IsFinite(span) || span <= 0 || resolution < 1 || arrays.Count != (int)Mesh.ArrayType.Max || arrays[(int)Mesh.ArrayType.Vertex].VariantType == Variant.Type.Nil || arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array().LongLength < ((long)resolution + 1) * (resolution + 1L)) return Reject();
            string id = record["id"].AsString(); var data = record.Duplicate(); data["decoded"] = new D(); parents[id] = data;
            _parents[id] = new Parent { Origin = origin, Span = span, Resolution = resolution, Buffer = new CaveSurfacePayload.Buffer(arrays), Normalize = record.ContainsKey("extension_normalization") && record["extension_normalization"].AsBool(), CanonicalSurface = record.ContainsKey("canonical_surface") && record["canonical_surface"].AsBool() };
        }
        return parents.Count > 0;
        bool Reject() { parents.Clear(); _parents.Clear(); return false; }
    }
    public string owner_at(Vector2 point)
    {
        string selected = ""; double smallest = double.PositiveInfinity;
        foreach (var entry in _parents)
        {
            var parent = entry.Value; var local = point - new Vector2(parent.Origin.X, parent.Origin.Z);
            if (local.X < 0 || local.Y < 0 || local.X > parent.Span || local.Y > parent.Span) continue;
            if (parent.Span < smallest) { smallest = parent.Span; selected = entry.Key; }
        }
        return selected;
    }
    public D selection(string id, Vector2 point) => _parents.TryGetValue(id, out var parent) ? _payload.triangle(point - new Vector2(parent.Origin.X, parent.Origin.Z), parent.Span, parent.Resolution) : new();
    private bool TrySelection(string id, Vector2 point, out CaveSurfacePayload.Triangle triangle)
    {
        triangle = default;
        return _parents.TryGetValue(id, out var parent) && CaveSurfacePayload.TryTriangle(
            point - new Vector2(parent.Origin.X, parent.Origin.Z), parent.Span, parent.Resolution, out triangle);
    }
    public bool contains_triangle(string id, Vector3[] points, int first, Vector3 origin)
    {
        for (int corner = 0; corner < 3; corner++) { var point = points[first + corner] + origin; if (!TrySelection(id, new Vector2(point.X, point.Z), out _)) return false; } return true;
    }
    public string triangle_owner(Vector3[] points, int first, Vector3 origin, string preferred)
    {
        if (preferred.Length == 0 || contains_triangle(preferred, points, first, origin)) return preferred;
        foreach (string id in _parents.Keys.OrderBy(id => id, StringComparer.Ordinal)) if (contains_triangle(id, points, first, origin)) return id;
        return preferred;
    }
    public double height_at(double x, double z)
    {
        var point = new Vector2((float)x, (float)z); bool cacheable = point.X == x && point.Y == z;
        if (!point.IsFinite()) return double.NaN; if (cacheable && _heights.TryGetValue(point, out double cached)) return cached;
        double value = uncached_height(point);
        if (cacheable && double.IsFinite(value))
        {
            if (_heightRing.Count < 8192) _heightRing.Add(point); else { _heights.Remove(_heightRing[_heightCursor]); _heightRing[_heightCursor] = point; _heightCursor = (_heightCursor + 1) % 8192; }
            _heights[point] = value;
        }
        return value;
    }
    // A terrain cell has two planar triangles, not a bilinear surface. Use
    // exactly the one-metre authoritative ground vertices (including their
    // float storage precision) and the same anti-diagonal as ring terrain.
    // This contract is independent of the currently displayed LOD/preview.
    private double CanonicalGridHeight(Vector2 point)
    {
        var cell = (Vector2I)point.Floor();
        var fraction = point - (Vector2)cell;
        double At(Vector2I key)
        {
            if (!groundGrid.TryGetValue(key,out var height))
                groundGrid[key] = height = (float)sampleCanonical!(key.X,key.Y);
            return height;
        }
        double a = At(cell);
        if (fraction == Vector2.Zero) return a;
        double b = At(cell+Vector2I.Right), c = At(cell+Vector2I.Down);
        if(fraction.X+fraction.Y<=1)
            return a+(b-a)*fraction.X+(c-a)*fraction.Y;
        double d = At(cell+Vector2I.One);
        return d+(c-d)*(1-fraction.X)+(b-d)*(1-fraction.Y);
    }
    internal void ConfigureCanonicalGrid(Callable sampler)
    {
        groundGrid.Clear();
        sampleCanonical=CaveHeightSampler.Bind(sampler);
    }
    public double grid_height(double x,double z) => CanonicalGridHeight(new Vector2((float)x,(float)z));
    public double uncached_height(Vector2 point)
    {
        string id = owner_at(point); if (id.Length == 0) return canonical.Call(point.X, point.Y).AsDouble();
        var parent = _parents[id]; if(parent.CanonicalSurface)return CanonicalGridHeight(point);if (!TrySelection(id, point, out var chosen)) return double.NaN;
        var weights = chosen.Weights; double y = 0;
        for (int corner = 0; corner < 3; corner++) y += (double)parent.Buffer.Positions[chosen.Index(corner)].Y * weights[corner]; return y + parent.Origin.Y;
    }
    public float[] controls(string id, Vector2 point)
    {
        if (!TrySelection(id, point, out var chosen)) return System.Array.Empty<float>();
        var parent = _parents[id]; var result = new float[CaveSurfacePayload.Stride]; var weights = chosen.Weights;
        for (int corner = 0; corner < 3; corner++)
        {
            int index = chosen.Index(corner);
            if (!parent.Decoded.TryGetValue(index, out var values))
            {
                values = _payload.Decode(parent.Buffer, index, parent.Normalize); parent.Decoded[index] = values;
                if (!CompactGpuPayload) parents[id].AsGodotDictionary()["decoded"].AsGodotDictionary()[index] = values;
            }
            if (values.Length != CaveSurfacePayload.Stride) return System.Array.Empty<float>();
            for (int component = 0; component < result.Length; component++) result[component] = (float)(result[component] + (double)values[component] * weights[corner]);
        }
        return result;
    }
    public Vector3 normal_at(string id, Vector2 point)
    {
        if (!TrySelection(id, point, out var chosen) || _parents[id].Buffer.Normals.Length == 0) return Vector3.Up;
        var normals = _parents[id].Buffer.Normals; var weights = chosen.Weights; var value = Vector3.Zero;
        for (int corner = 0; corner < 3; corner++) value += normals[chosen.Index(corner)] * weights[corner]; return value.Normalized();
    }
    // Match the former 80-character hex key bit for bit, including signed zero.
    // A value-type key avoids allocating a string for every triangle corner.
    private readonly record struct VertexKey(int X, int Y, int Z, int NX, int NY, int NZ, int R, int G, int B, int A)
    {
        internal static VertexKey Create(Vector3 p, Vector3 n, Color c) => new(
            BitConverter.SingleToInt32Bits(p.X), BitConverter.SingleToInt32Bits(p.Y), BitConverter.SingleToInt32Bits(p.Z),
            BitConverter.SingleToInt32Bits(n.X), BitConverter.SingleToInt32Bits(n.Y), BitConverter.SingleToInt32Bits(n.Z),
            BitConverter.SingleToInt32Bits(c.R), BitConverter.SingleToInt32Bits(c.G), BitConverter.SingleToInt32Bits(c.B), BitConverter.SingleToInt32Bits(c.A));
    }
    private readonly record struct SurfaceVertex(Vector3 Position,Vector3 Normal,Color Color)
    {
        internal SurfaceVertex Lerp(SurfaceVertex b,float t)=>new(Position.Lerp(b.Position,t),Normal.Lerp(b.Normal,t),Color.Lerp(b.Color,t));
    }
    private static bool HasArea(SurfaceVertex a,SurfaceVertex b,SurfaceVertex c)=>
        (b.Position-a.Position).Cross(c.Position-a.Position).LengthSquared()>0;
    private static List<SurfaceVertex> ClipParent(List<SurfaceVertex> polygon,Parent parent,Vector3 origin,List<List<SurfaceVertex>> outside)
    {
        var remaining=polygon;
        for(int plane=0;plane<4&&remaining.Count>=3;plane++)
        {
            int axis=plane<2?0:2;
            double bound=(double)parent.Origin[axis]+(plane%2==0?0:parent.Span)-origin[axis];
            double sign=plane%2==0?1:-1;
            var inner=new List<SurfaceVertex>(remaining.Count+1);
            var outer=new List<SurfaceVertex>(remaining.Count+1);
            bool negative=false,positive=false;
            for(int j=0;j<remaining.Count;j++)
            {
                var a=remaining[j];var b=remaining[(j+1)%remaining.Count];
                double da=((double)a.Position[axis]-bound)*sign,db=((double)b.Position[axis]-bound)*sign;
                negative|=da<0;positive|=da>0;
                if(da>=0)inner.Add(a);if(da<=0)outer.Add(a);
                if(da<0&&db>0||da>0&&db<0)
                {
                    var cut=a.Lerp(b,(float)(da/(da-db)));
                    var point=cut.Position;point[axis]=(float)bound;
                    cut=cut with{Position=point};inner.Add(cut);outer.Add(cut);
                }
            }
            // A polygon on the plane belongs to its first admitted parent.
            if(!negative)continue;
            if(outer.Count>=3)outside.Add(outer);
            if(!positive)return new();
            remaining=inner;
        }
        return remaining;
    }
    private sealed class Group
    {
        internal readonly List<Vector3> Vertices = new(), Normals = new(); internal readonly List<Color> Colors = new();
        internal readonly List<float> Payload = new(); internal readonly List<int> Indices = new(); internal readonly Dictionary<VertexKey, int> Lookup = new();
    }
    public D surfaces(A arrays, Vector3 chunk_origin) => Surfaces(arrays, chunk_origin, false, true);
    public D surfaces_indexed(A arrays, Vector3 chunk_origin) => surfaces_indexed(arrays, chunk_origin, false);
    public D surfaces_indexed(A arrays, Vector3 chunk_origin, bool retain_source) => Surfaces(arrays, chunk_origin, true, retain_source);
    private D Surfaces(A arrays, Vector3 chunkOrigin, bool indexed, bool retainSource)
    {
        if (arrays.Count == 0) return new D { ["valid"] = true, ["groups"] = new D(), ["collision_faces"] = System.Array.Empty<Vector3>() };
        var groups = new Dictionary<string, Group>(StringComparer.Ordinal); var positions = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array(); var normals = arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
        var colors = arrays[(int)Mesh.ArrayType.Color].VariantType == Variant.Type.Nil ? null : arrays[(int)Mesh.ArrayType.Color].AsColorArray();
        bool Emit(string id,SurfaceVertex vertex)
        {
            string groupKey=id.Length==0?"__interior__":id;
            if(!groups.TryGetValue(groupKey,out var group))groups[groupKey]=group=new();
            var local=vertex.Position;var n=vertex.Normal;var color=vertex.Color;
            if(indexed)
            {
                var key=VertexKey.Create(local,n,color);
                if(group.Lookup.TryGetValue(key,out int previous)){group.Indices.Add(previous);return true;}
                int index=group.Vertices.Count;group.Lookup[key]=index;group.Indices.Add(index);
            }
            var world=local+chunkOrigin;
            if(id.Length>0)
            {
                var point=new Vector2(world.X,world.Z);
                var payload=controls(id,point);
                if(payload.Length==0)return false;
                double depth=height_at(world.X,world.Z)-world.Y;payload[67]=(float)Math.Max(0,depth);group.Payload.AddRange(payload);
                if(depth<1.25&&n.Y>0)
                {
                    float top=(1-Mathf.SmoothStep(0,1.25f,(float)depth))*Mathf.SmoothStep(0,.65f,n.Y);
                    n=n.Lerp(normal_at(id,point),top).Normalized();
                }
            }
            group.Vertices.Add(local);group.Normals.Add(n);group.Colors.Add(color);return true;
        }
        SurfaceVertex At(int i)=>new(positions[i],normals[i],colors==null?new Color(.38f,.35f,.30f,1):colors[i]);
        // The regular path still emits the original triangle verbatim.
        // Only a rare parent-boundary crossing requires geometric clipping.
        KeyValuePair<string,Parent>[]? ordered=null;
        for(int i=0;i<positions.Length;i+=3)
        {
            var center=(positions[i]+positions[i+1]+positions[i+2])/3+chunkOrigin;double ground=height_at(center.X,center.Z);
            string id=ground-center.Y<12?triangle_owner(positions,i,chunkOrigin,owner_at(new Vector2(center.X,center.Z))):"";
            if(id.Length==0||contains_triangle(id,positions,i,chunkOrigin))
            {
                if(!Emit(id,At(i))||!Emit(id,At(i+1))||!Emit(id,At(i+2)))return Failure();
                continue;
            }
            ordered??=_parents.OrderBy(entry=>entry.Value.Span).ToArray();
            var remaining=new List<List<SurfaceVertex>>{new(){At(i),At(i+1),At(i+2)}};
            foreach(var entry in ordered)
            {
                var parent=entry.Value;
                var outside=new List<List<SurfaceVertex>>();
                foreach(var polygon in remaining)
                {
                    var inside=ClipParent(polygon,parent,chunkOrigin,outside);
                    for(int j=1;j+1<inside.Count;j++)
                    {
                        var a=inside[0];var b=inside[j];var c=inside[j+1];
                        if(!HasArea(a,b,c))continue;
                        if(!Emit(entry.Key,a)||!Emit(entry.Key,b)||!Emit(entry.Key,c))return Failure();
                    }
                }
                remaining=outside;
                if(remaining.Count==0)break;
            }
            // Preserve the transactional failure for actually missing coverage.
            // Do not silently discard unsupported surface triangles.
            foreach(var polygon in remaining)
                for(int j=1;j+1<polygon.Count;j++)
                    if(HasArea(polygon[0],polygon[j],polygon[j+1]))return Failure();
        }
        static D Failure()=>new(){["valid"]=false,["reason"]="Surface replacement triangle crosses unsupported parent boundary"};
        var result = new D();
        foreach (var entry in groups)
        {
            var group = entry.Value; var built = new A(); built.Resize((int)Mesh.ArrayType.Max);
            var vertices = group.Vertices.ToArray(); var ns = group.Normals.ToArray(); var cs = group.Colors.ToArray(); var ps = group.Payload.ToArray(); var indices = group.Indices.ToArray();
            var output = new D { ["vertices"] = vertices, ["normals"] = ns, ["colors"] = cs, ["payload"] = ps };
            if (indexed) output["indices"] = indices;
            built[(int)Mesh.ArrayType.Vertex] = vertices; built[(int)Mesh.ArrayType.Normal] = ns; built[(int)Mesh.ArrayType.Color] = cs; if (indexed) built[(int)Mesh.ArrayType.Index] = indices; output["arrays"] = built;
            if (entry.Key != "__interior__") { var atlas = CompactGpuPayload ? _payload.CompactAtlas(ps) : _payload.atlas(ps); if (atlas.Count == 0) return new D { ["valid"] = false, ["reason"] = "Surface material atlas exceeds declared per-group budget" }; output["atlas"] = atlas; }
            if (indexed && !retainSource) foreach (string field in new[] { "vertices", "normals", "colors", "indices", "payload" }) output.Remove(field);
            result[entry.Key] = output;
        }
        return new D { ["valid"] = true, ["groups"] = result, ["collision_faces"] = positions };
    }
}
