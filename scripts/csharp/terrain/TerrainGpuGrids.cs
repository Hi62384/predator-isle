using Godot;
using System;
using System.Collections.Generic;
using A=Godot.Collections.Array;

namespace PredatorIsle.Terrain;

/// <summary>Shared GPU vertex/index buffers with per-patch immutable displacement pages and culling.</summary>
public sealed class TerrainGpuGrids
{
    private readonly record struct TemplateKey(TerrainRingTopology.Grid Grid,double Span);
    private readonly Dictionary<TemplateKey,(ArrayMesh Mesh,long Bytes)> templates=new();
    private readonly Queue<TemplateKey> order=new();
    // Render pages are immutable by product revision. A revisited patch can
    // reference the same native image without another GPU transfer. Page
    // identity also rejects a rebuilt page under an accidentally reused
    // source revision; older materials retain their own native references.
    // A linked FIFO node belongs to the exact cached revision. Replacing a
    // page with the same revision unlinks the old node immediately, rather
    // than leaking stale queue entries between occasional evictions.
    private sealed record CachedPage(TerrainGpuGridPage Page,ImageTexture Texture,long Bytes,LinkedListNode<long> Order);
    private readonly Dictionary<long,CachedPage> pageCache=new();
    private readonly LinkedList<long> pageOrder=new();
    private long cachedPageBytes;
    public long PageReuseHits{get;private set;}
    public int CachedPages=>pageCache.Count;
    internal int CachedPageOrderEntries=>pageOrder.Count;
    public long CachedPageBytes=>cachedPageBytes;
    public long PageCacheBudgetBytes{get;set;}=16L*1024*1024;
    public long TemplatesCreated{get;private set;}
    public long PageUploads{get;private set;}
    public long PageBytesUploaded{get;private set;}
    public long CachedTemplateBytes{get;private set;}
    public ArrayMesh Template(TerrainRingTopology.Grid topology)=>Template(topology,topology.Denominator);
    public ArrayMesh Template(TerrainRingTopology.Grid topology,double span)
    {
        if(!double.IsFinite(span)||span<=0)throw new ArgumentOutOfRangeException(nameof(span));
        var templateKey=new TemplateKey(topology,span);
        if(templates.TryGetValue(templateKey,out var existing))return existing.Mesh;
        var arrays=new A();arrays.Resize((int)Mesh.ArrayType.Max);int row=topology.Axis.Length;var vertex=new Vector3[topology.VertexCount];var axis=topology.Axis.Span;
        // A Float32 reciprocal times an integer knot is not necessarily the
        // correctly rounded rational coordinate (e.g. 800m / 30). Share exact
        // local-space vertices by topology AND span instead of shader scaling.
        var positions=new float[row];
        for(int i=0;i<row;i++)positions[i]=(float)(span*axis[i]/topology.Denominator);
        for(int z=0;z<row;z++)for(int x=0;x<row;x++)vertex[z*row+x]=new Vector3(positions[x],0,positions[z]);
        arrays[(int)Mesh.ArrayType.Vertex]=vertex;arrays[(int)Mesh.ArrayType.Index]=topology.Indices.ToArray();
        var mesh=new ArrayMesh();mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,arrays);long bytes=(long)topology.VertexCount*12+(long)topology.Indices.Length*4+4096;templates[templateKey]=(mesh,bytes);CachedTemplateBytes+=bytes;order.Enqueue(templateKey);TemplatesCreated++;
        // Evicted templates remain alive while instances reference them; no shared mesh is mutated.
        while(templates.Count>128||CachedTemplateBytes>16L*1024*1024){var key=order.Dequeue();CachedTemplateBytes-=templates[key].Bytes;templates.Remove(key);}return mesh;
    }
    public void AttachPayload(ArrayMesh carrier,TerrainRingMeshGeometry.Data data)
    {
        var page=data.GpuPage??throw new ArgumentException("Missing worker-built grid page");
        var original=(ShaderMaterial)carrier.SurfaceGetMaterial(0);var material=(ShaderMaterial)original.Duplicate();
        var texture=PageTexture(data.ProductRevision,page);
        material.SetShaderParameter("terrain_grid_payload",texture);material.SetShaderParameter("terrain_grid_rows",page.Rows);material.SetShaderParameter("terrain_grid_enabled",true);
        material.SetShaderParameter("terrain_grid_scale",1f);
        material.SetShaderParameter("terrain_grid_control_mask",page.ControlMask);
        material.SetShaderParameter("terrain_grid_color_is_constant",page.HasConstantColor);
        material.SetShaderParameter("terrain_grid_constant_color",page.ConstantColor);
        carrier.SetMeta("terrain_gpu_template",Template(data.Topology,data.Patch.Size));carrier.SetMeta("terrain_gpu_material",material);carrier.SetMeta("terrain_render_bounds",page.Bounds);
        // The public metadata copy keeps the payload and its shared prepared
        // shape alive; this conversion value is only an interop temporary.
        using var payloadValue=Variant.From(new TerrainCpuSurfacePayload{Data=data});
        carrier.SetMeta("terrain_cpu_payload",payloadValue);
    }
    private ImageTexture PageTexture(long revision,TerrainGpuGridPage page)
    {
        if(pageCache.TryGetValue(revision,out var cached)&&ReferenceEquals(cached.Page,page))
        {
            PageReuseHits++;
            return cached.Texture;
        }
        // A mismatched page must never inherit a texture just because a caller
        // preserved the revision while replacing the byte payload.
        if(pageCache.Remove(revision,out var stale))
        {
            pageOrder.Remove(stale.Order);
            cachedPageBytes-=stale.Bytes;
            stale.Texture.Dispose();
        }
        using var image=Image.CreateFromData(page.Rows,page.Rows*page.Bands,false,Image.Format.Rgbaf,page.Bytes);
        var texture=ImageTexture.CreateFromImage(image);
        PageUploads++;
        PageBytesUploaded+=page.Bytes.LongLength;
        long limit=Math.Max(PageCacheBudgetBytes,0);
        if(page.Bytes.LongLength>limit)return texture;
        // FIFO is bounded by total native texture bytes and entry count.
        // Live ShaderMaterials hold their own references to evicted textures.
        while((pageCache.Count>=128||cachedPageBytes+page.Bytes.LongLength>limit)&&pageOrder.First is not null)
        {
            long oldest=pageOrder.First.Value;
            pageOrder.RemoveFirst();
            if(pageCache.Remove(oldest,out var retired))
            {
                cachedPageBytes-=retired.Bytes;
                retired.Texture.Dispose();
            }
        }
        var entry=pageOrder.AddLast(revision);
        pageCache[revision]=new CachedPage(page,texture,page.Bytes.LongLength,entry);
        cachedPageBytes+=page.Bytes.LongLength;
        return texture;
    }
    public static void Stage(MeshInstance3D parent)
    {
        var child=parent.GetNodeOrNull<MeshInstance3D>("TerrainGrid");var carrier=parent.Mesh!;
        if(!carrier.HasMeta("terrain_gpu_template")){if(parent.HasMeta("terrain_original_layers")){parent.Layers=(uint)parent.GetMeta("terrain_original_layers").AsInt64();parent.RemoveMeta("terrain_original_layers");}if(child is not null){child.Mesh=null;child.MaterialOverride=null;child.Visible=false;}return;}
        if(child is null){child=new MeshInstance3D{Name="TerrainGrid"};parent.AddChild(child);}
        child.Mesh=carrier.GetMeta("terrain_gpu_template").As<Mesh>();child.MaterialOverride=carrier.GetMeta("terrain_gpu_material").As<Material>();child.CastShadow=parent.CastShadow;child.Visible=true;
        if(!parent.HasMeta("terrain_original_layers"))parent.SetMeta("terrain_original_layers",(long)parent.Layers);child.Layers=(uint)parent.GetMeta("terrain_original_layers").AsInt64();parent.Layers=0;
        var bounds=carrier.GetMeta("terrain_render_bounds").AsAabb().Grow(.001f);RenderingServer.InstanceSetCustomAabb(child.GetInstance(),bounds);
    }
    public static void EnsureCpuSurface(MeshInstance3D node)
    {
        var carrier=node.Mesh;if(carrier is null||!carrier.HasMeta("terrain_gpu_template"))return;
        using var payloadValue=carrier.GetMeta("terrain_cpu_payload");
        var mesh=new ArrayMesh();var arrays=payloadValue.As<TerrainCpuSurfacePayload>().Data.Arrays;mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,arrays,flags:ControlFlags);
        mesh.SurfaceSetMaterial(0,carrier.SurfaceGetMaterial(0));
        foreach(var name in carrier.GetMetaList())
            if(name!="terrain_gpu_template"&&name!="terrain_gpu_material"&&name!="terrain_cpu_payload")
            {
                // Includes ring_ground_shape. Both meshes retain their own
                // metadata; this returned Variant must not outlive the copy.
                using var value=carrier.GetMeta(name);
                mesh.SetMeta(name,value);
            }
        mesh.SetMeta("terrain_cpu_arrays",arrays);node.Mesh=mesh;TerrainCollision.RebindEquivalentMesh(node,carrier,mesh);
        Stage(node);
    }
    internal static Mesh.ArrayFormat ControlFlags=>(Mesh.ArrayFormat)(((ulong)Mesh.ArrayCustomFormat.RgbaFloat<<(int)Mesh.ArrayFormat.FormatCustom0Shift)|((ulong)Mesh.ArrayCustomFormat.RgbaFloat<<(int)Mesh.ArrayFormat.FormatCustom1Shift)|((ulong)Mesh.ArrayCustomFormat.RgbaFloat<<(int)Mesh.ArrayFormat.FormatCustom2Shift)|((ulong)Mesh.ArrayCustomFormat.RgbaFloat<<(int)Mesh.ArrayFormat.FormatCustom3Shift));
    public void Clear()
    {
        templates.Clear();order.Clear();CachedTemplateBytes=0;
        foreach(var entry in pageCache.Values)entry.Texture.Dispose();
        pageCache.Clear();pageOrder.Clear();cachedPageBytes=0;
    }
}
