using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using A = Godot.Collections.Array;
using D = Godot.Collections.Dictionary;

namespace PredatorIsle.Caves;
public partial class CaveSurfaceCut : RefCounted
{
    private readonly Dictionary<string, Shader> _shaders = new();
    private readonly Queue<string> _shaderRing = new();
    internal void ReleaseCachedReferences()
    {
        _shaders.Clear();
        _shaderRing.Clear();
    }
    public D mask(D columns, Vector2 center) => mask(columns, center, 1024);
    public D mask(D columns, Vector2 center, int side)
    {
        if (!center.IsFinite() || side < 16 || side > 1024 || Math.Abs((double)center.X) > 2147480000.0 * 64 || Math.Abs((double)center.Y) > 2147480000.0 * 64) return new();
        var origin = new Vector2I((int)Math.Floor(center.X / 64.0), (int)Math.Floor(center.Y / 64.0)) - new Vector2I(side / 2, side / 2);
        var bytes = new byte[side * side]; var admitted = new D();
        foreach (var value in columns.Keys)
        {
            var key = value.AsVector2I(); var local = key - origin;
            if (local.X < 0 || local.Y < 0 || local.X >= side || local.Y >= side) continue;
            bytes[local.Y * side + local.X] = 255; admitted[key] = true;
        }
        return new D { ["origin_cell"] = origin, ["side"] = side, ["r8_bytes"] = bytes, ["columns"] = admitted };
    }
    public Shader? shader(Shader? original) => shader(original, false);
    public Shader? shader(Shader? original, bool common_projection)
    {
        if (original == null) return null;
        if (CaveSurfaceShader.IsSharedTerrain(original)) return original;
        string source = original.Code; const string marker = "void fragment() {";
        int first = source.IndexOf(marker, StringComparison.Ordinal);
        bool terrain = source.Contains("varying vec3 forest_local_position;", StringComparison.Ordinal)
            || source.Contains("varying vec4 terrain_forest_local_values;", StringComparison.Ordinal);
        if (first < 0 || source.IndexOf(marker, first + marker.Length, StringComparison.Ordinal) >= 0 || !terrain) return null;
        string digest = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(source))).ToLowerInvariant() + (common_projection ? "/shared_projection" : "");
        if (_shaders.TryGetValue(digest, out var cached)) return cached;
        const string uniforms = "\nuniform bool cave_cut_enabled=false;\nuniform sampler2D cave_cut_mask:filter_nearest,repeat_disable;\nuniform vec2 cave_cut_tile_offset=vec2(0);\n";
        const string clipping = "\n if(cave_cut_enabled){\n  ivec2 cut_cell=ivec2(floor(forest_local_position.xz/64.0+cave_cut_tile_offset));\n  if(all(greaterThanEqual(cut_cell,ivec2(0)))&&all(lessThan(cut_cell,textureSize(cave_cut_mask,0)))&&texelFetch(cave_cut_mask,cut_cell,0).r>.5)discard;\n }\n";
        string code = source.Replace(marker, uniforms + marker + clipping, StringComparison.Ordinal);
        if (common_projection) code = CaveVertexProjection.Source(code);
        if (code.Length == 0) return null;
        var result = new Shader { Code = code };
        if (_shaderRing.Count >= 8) _shaders.Remove(_shaderRing.Dequeue());
        _shaderRing.Enqueue(digest); _shaders[digest] = result; return result;
    }
    private static List<List<Vector3>> Subtract(List<Vector3> polygon, Rect2 rect)
    {
        var remaining = polygon; var outside = new List<List<Vector3>>();
        for (int plane = 0; plane < 4; plane++)
        {
            if (remaining.Count < 3) break;
            int axis = plane < 2 ? 0 : 2;
            double boundary = plane switch { 0 => rect.Position.X, 1 => rect.End.X, 2 => rect.Position.Y, _ => rect.End.Y };
            double sign = plane % 2 == 0 ? 1 : -1; var inner = new List<Vector3>(); var outer = new List<Vector3>();
            for (int j = 0; j < remaining.Count; j++)
            {
                var a = remaining[j]; var b = remaining[(j + 1) % remaining.Count]; double da = (a[axis] - boundary) * sign, db = (b[axis] - boundary) * sign;
                if (da >= 0) inner.Add(a); if (da <= 0) outer.Add(a);
                if (da < 0 && db > 0 || da > 0 && db < 0)
                { var crossing = a.Lerp(b, (float)(da / (da - db))); crossing[axis] = (float)boundary; inner.Add(crossing); outer.Add(crossing); }
            }
            if (outer.Count >= 3) outside.Add(outer); remaining = inner;
        }
        return outside;
    }
    internal readonly record struct GroundCut(bool Valid,Vector3[] Faces,int RemovedSourceTriangles,int SplitSourceTriangles)
    {
        internal bool Changed=>RemovedSourceTriangles>0||SplitSourceTriangles>0;
        internal D Pack()=>Valid?new D{["valid"]=true,["faces"]=Faces,
            ["removed_source_triangles"]=RemovedSourceTriangles,["split_source_triangles"]=SplitSourceTriangles}:
            new D{["valid"]=false,["faces"]=Faces};
    }
    // Preserve the public/native adapter. Runtime C# consumers can retain the
    // exact managed array instead of packing it and immediately copying it back.
    public D ground(Vector3[] faces, Vector3 world_origin, D columns)=>CutGround(faces,world_origin,columns).Pack();
    internal GroundCut CutGround(Vector3[] faces, Vector3 world_origin, D columns)
    {
        GroundCut Reject()=>new(false,faces,0,0);
        if (!world_origin.IsFinite() || faces.Length % 3 != 0) return Reject();
        if (columns.Count == 0) return new(true,faces,0,0);
        // Native Dictionary lookups dominated ordinary retained triangles.
        // Snapshot canonical column keys once; retain the original semantics
        // for unusual adapter dictionaries rather than coercing foreign keys.
        var cutColumns=new HashSet<Vector2I>();bool canonicalColumns=true;
        foreach(var raw in columns.Keys)
        {
            if(raw.VariantType!=Variant.Type.Vector2I){canonicalColumns=false;break;}
            cutColumns.Add(raw.AsVector2I());
        }
        return canonicalColumns
            ? CutGroundCanonical(faces,world_origin,cutColumns)
            : CutGroundCore(faces,world_origin,key=>columns.ContainsKey(key));
    }
    // Worker-safe numerical entry point: callers snapshot the complete set of
    // canonical column keys and the source face array before dispatch.
    internal static GroundCut CutGroundCanonical(Vector3[] faces,Vector3 worldOrigin,IReadOnlySet<Vector2I> columns,System.Threading.CancellationToken cancellation=default)
    {
        if(!worldOrigin.IsFinite()||faces.Length%3!=0)return new(false,faces,0,0);
        if(columns.Count==0)return new(true,faces,0,0);
        return CutGroundCore(faces,worldOrigin,columns.Contains,cancellation);
    }
    private static GroundCut CutGroundCore(Vector3[] faces,Vector3 world_origin,Func<Vector2I,bool> IsCut,System.Threading.CancellationToken cancellation=default)
    {
        GroundCut Reject()=>new(false,faces,0,0);
        // Classify first, then write exact-sized output. Only boundary-split
        // polygons need to survive the first pass. Large regular parents no
        // longer grow a List and copy all retained triangles a second time.
        var classification=new byte[faces.Length/3];
        Dictionary<int,List<List<Vector3>>>? boundaryPolygons=null;
        long outputCount=0;int removed = 0, split = 0;
        for (int i = 0; i < faces.Length; i += 3)
        {
            if(i%3072==0)cancellation.ThrowIfCancellationRequested();
            // Most source triangles are wholly inside one 64m cell; do not
            // allocate a polygon list for triangles that are retained/removed.
            var a=faces[i];var b=faces[i+1];var c=faces[i+2];
            if(!a.IsFinite()||!b.IsFinite()||!c.IsFinite())return Reject();
            var center=(a+b+c)/3+world_origin;
            var minimum=a.Min(b).Min(c)+world_origin;
            var maximum=a.Max(b).Max(c)+world_origin;
            const double limit=2147480000.0*64;
            if(Math.Abs((double)minimum.X)>limit||Math.Abs((double)minimum.Z)>limit||
                Math.Abs((double)maximum.X)>limit||Math.Abs((double)maximum.Z)>limit)return Reject();
            var key=new Vector2I((int)Math.Floor(center.X/64.0),(int)Math.Floor(center.Z/64.0));
            if(minimum.X>=key.X*64.0&&maximum.X<=(key.X+1)*64.0&&
                minimum.Z>=key.Y*64.0&&maximum.Z<=(key.Y+1)*64.0)
            {
                if(IsCut(key))removed++;
                else {classification[i/3]=1;outputCount+=3;}
                continue;
            }
            var first=new Vector2I((int)Math.Floor(minimum.X/64.0),(int)Math.Floor(minimum.Z/64.0));
            var last=new Vector2I((int)Math.Floor(maximum.X/64.0),(int)Math.Floor(maximum.Z/64.0));
            long width=(long)last.X-first.X+1,height=(long)last.Y-first.Y+1;
            if(width>4096||height>4096||width*height>4096)return Reject();
            // A boundary-spanning triangle may still miss every cut column.
            // Allocate clipping polygons only after the first actual hit.
            List<List<Vector3>>? polygons=null;
            for(int z=first.Y;z<=last.Y;z++)for(int x=first.X;x<=last.X;x++)
            {
                if(!IsCut(new Vector2I(x,z)))continue;
                polygons??=new List<List<Vector3>>{new List<Vector3>{a,b,c}};
                var rect=new Rect2(new Vector2(x*64-world_origin.X,z*64-world_origin.Z),Vector2.One*64);
                var next=new List<List<Vector3>>();
                foreach(var polygon in polygons)next.AddRange(Subtract(polygon,rect));
                polygons=next;
            }
            if(polygons is null)
            {
                // Match the original non-cell-aligned triangle-fan path, which
                // drops degenerate triangles even when there is no subtraction.
                if((b-a).Cross(c-a).LengthSquared()>0){classification[i/3]=1;outputCount+=3;}
                continue;
            }
            split++;
            long firstOutput=outputCount;
            foreach(var polygon in polygons)for(int j=1;j<polygon.Count-1;j++)
                if((polygon[j]-polygon[0]).Cross(polygon[j+1]-polygon[0]).LengthSquared()>0)
                    outputCount+=3;
            if(outputCount>int.MaxValue)return Reject();
            if(outputCount!=firstOutput)
            {
                classification[i/3]=2;
                (boundaryPolygons??=new())[i/3]=polygons;
            }
        }
        if(outputCount==faces.Length&&removed==0&&split==0)
            return new(true,faces,0,0);
        var output=new Vector3[(int)outputCount];int cursor=0;
        for(int triangle=0;triangle<classification.Length;)
        {
            if((triangle&1023)==0)cancellation.ThrowIfCancellationRequested();
            if(classification[triangle]==0){triangle++;continue;}
            if(classification[triangle]==1)
            {
                int first=triangle++;
                while(triangle<classification.Length&&classification[triangle]==1)triangle++;
                int count=(triangle-first)*3;
                faces.AsSpan(first*3,count).CopyTo(output.AsSpan(cursor,count));cursor+=count;
                continue;
            }
            foreach(var polygon in boundaryPolygons![triangle++])for(int j=1;j<polygon.Count-1;j++)
                if((polygon[j]-polygon[0]).Cross(polygon[j+1]-polygon[0]).LengthSquared()>0)
                {output[cursor++]=polygon[0];output[cursor++]=polygon[j];output[cursor++]=polygon[j+1];}
        }
        return new(true,output,removed,split);
    }
}
