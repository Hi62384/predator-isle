using Godot;
using System;
using A=Godot.Collections.Array;

namespace PredatorIsle.Terrain;

/// <summary>Two bounded GPU-instanced draws: parametric breaker sheets and
/// analytic ballistic spray sprites. The scene owns every native resource;
/// there are no physics or CPU particle updates.</summary>
internal sealed class OceanShoreRenderer
{
    internal const int AlongIntervals=40;
    internal const int ProfileIntervals=32;
    internal const int DropletsPerSegment=64;
    internal const int MaxSheetTriangles=OceanShorePlan.MaximumSegments*AlongIntervals*ProfileIntervals*2;
    internal const int MaxSprayTriangles=OceanShorePlan.MaximumSegments*DropletsPerSegment*2;
    private readonly Node3D root;
    private readonly MultiMesh sheets;
    private readonly MultiMesh? spray;
    private readonly MultiMeshInstance3D sheetNode;
    private readonly MultiMeshInstance3D? sprayNode;
    private readonly ShaderMaterial sourceMaterial;
    private readonly ShaderMaterial sheetMaterial;
    private readonly ShaderMaterial? sprayMaterial;
    private readonly OceanShorePlan.Anchor[] published=new OceanShorePlan.Anchor[OceanShorePlan.MaximumSegments];
    private int publishedCount;
    private Vector2 publishedOrigin=Vector2.Inf;
    private float publishedSea=float.NaN;
    internal Node3D Root=>root;
    internal int ActiveSegments=>sheets.VisibleInstanceCount;
    internal int ActiveSpraySprites=>spray is not null&&sprayNode is {Visible:true}?spray.VisibleInstanceCount*DropletsPerSegment:0;

    internal OceanShoreRenderer(Node parent,ShaderMaterial source,bool enableSpray,OceanSpectrumPlayback? evolution=null)
    {
        sourceMaterial=source;
        root=new Node3D{Name="NearShoreEffects",Visible=false};
        parent.AddChild(root);
        sheetMaterial=new ShaderMaterial{Shader=GD.Load<Shader>("res://shaders/ocean_breaker.gdshader"),RenderPriority=1};
        Copy(source,sheetMaterial,"wave_height","wave_speed","shallow_color","deep_color","water_roughness");
        ChunkTerrain.BindOceanDetail(sheetMaterial);
        evolution?.Attach(sheetMaterial);
        sheets=Instances(CreateSheet(sheetMaterial));
        sheetNode=new MultiMeshInstance3D{Name="CurlingBreakers",Multimesh=sheets,
            CastShadow=GeometryInstance3D.ShadowCastingSetting.Off};
        root.AddChild(sheetNode);
        if(enableSpray)
        {
            sprayMaterial=new ShaderMaterial{Shader=GD.Load<Shader>("res://shaders/ocean_spray.gdshader"),RenderPriority=2};
            Copy(source,sprayMaterial,"wave_height","wave_speed");
            ChunkTerrain.BindOceanSpectrum(sprayMaterial);
            evolution?.Attach(sprayMaterial);
            spray=Instances(CreateSpray(sprayMaterial));
            sprayNode=new MultiMeshInstance3D{Name="BreakerSpray",Multimesh=spray,
                CastShadow=GeometryInstance3D.ShadowCastingSetting.Off};
            root.AddChild(sprayNode);
        }
    }
    private static void Copy(ShaderMaterial source,ShaderMaterial target,params string[] names)
    {
        foreach(string name in names)
        {
            using var value=source.GetShaderParameter(name);
            if(value.VariantType!=Variant.Type.Nil)target.SetShaderParameter(name,value);
        }
    }
    private static MultiMesh Instances(ArrayMesh mesh)
    {
        // Fixed storage, then visible count changes without reallocating the
        // GPU buffer. Bounds account for shader-driven sheet and spray motion.
        return new MultiMesh{TransformFormat=MultiMesh.TransformFormatEnum.Transform3D,
            UseCustomData=true,Mesh=mesh,InstanceCount=OceanShorePlan.MaximumSegments,
            VisibleInstanceCount=0,CustomAabb=new Aabb(new Vector3(-48,-3,-48),new Vector3(96,12,96))};
    }
    internal void Publish(Vector2 origin,ReadOnlySpan<OceanShorePlan.Anchor> anchors,float sea)
    {
        int count=Math.Min(anchors.Length,OceanShorePlan.MaximumSegments);
        if(count==0){Hide();return;}
        // Republish the same coast atlas sampled by the base ocean. The
        // planner runs at a bounded cadence; nothing is allocated per frame.
        Copy(sourceMaterial,sheetMaterial,"ocean_shore_map","ocean_shore_enabled","ocean_shore_required");
        if(sprayMaterial is not null)Copy(sourceMaterial,sprayMaterial,"ocean_shore_map","ocean_shore_enabled","ocean_shore_required");
        bool originChanged=origin!=publishedOrigin||sea!=publishedSea;
        if(originChanged)root.GlobalPosition=new Vector3(origin.X,sea,origin.Y);
        for(int i=0;i<count;i++)
        {
            var a=anchors[i];
            if(!originChanged&&i<publishedCount&&published[i]==a)continue;
            published[i]=a;
            var shore=new Vector3(a.Shoreward.X,0,a.Shoreward.Y);
            var tangent=new Vector3(a.Shoreward.Y,0,-a.Shoreward.X)*a.Width;
            var local=a.Position-origin;
            var transform=new Transform3D(new Basis(tangent,Vector3.Up,shore),new Vector3(local.X,0,local.Y));
            var parameters=new Color(a.Phase,a.Strength,Mathf.Clamp((a.Speed-1f)/1.4f,0f,1f),1);
            sheets.SetInstanceTransform(i,transform);sheets.SetInstanceCustomData(i,parameters);
            if(spray is not null)
            {spray.SetInstanceTransform(i,transform);spray.SetInstanceCustomData(i,parameters);}
        }
        publishedOrigin=origin;publishedSea=sea;publishedCount=count;
        if(sheets.VisibleInstanceCount!=count)sheets.VisibleInstanceCount=count;
        if(spray is not null&&spray.VisibleInstanceCount!=count)spray.VisibleInstanceCount=count;
        if(!root.Visible)root.Show();
    }
    internal void Hide()
    {
        if(root.Visible)root.Hide();
        if(sheets.VisibleInstanceCount!=0)sheets.VisibleInstanceCount=0;
        if(spray is not null&&spray.VisibleInstanceCount!=0)spray.VisibleInstanceCount=0;
    }
    internal void SetSprayVisible(bool enabled)
    {
        if(sprayNode is not null&&sprayNode.Visible!=enabled)sprayNode.Visible=enabled;
    }
    // Deterministic rendered fixture only; the production path uses GPU TIME.
    internal void SetTimeOverride(float time)
    {
        sheetMaterial.SetShaderParameter("ocean_time_override",time);
        sprayMaterial?.SetShaderParameter("ocean_time_override",time);
    }

    private static ArrayMesh CreateSheet(ShaderMaterial material)
    {
        int stride=AlongIntervals+1,count=stride*(ProfileIntervals+1);
        var vertices=new Vector3[count];var normals=new Vector3[count];var uv=new Vector2[count];
        var indices=new int[AlongIntervals*ProfileIntervals*6];int n=0;
        for(int z=0;z<=ProfileIntervals;z++)for(int x=0;x<=AlongIntervals;x++)
        {
            int i=x+z*stride;float u=x/(float)AlongIntervals,v=z/(float)ProfileIntervals;
            vertices[i]=new Vector3(u-.5f,0,v);normals[i]=Vector3.Up;uv[i]=new Vector2(u,v);
            if(x==AlongIntervals||z==ProfileIntervals)continue;
            indices[n++]=i;indices[n++]=i+1;indices[n++]=i+stride;
            indices[n++]=i+1;indices[n++]=i+stride+1;indices[n++]=i+stride;
        }
        return MeshFrom(vertices,normals,uv,null,indices,material);
    }
    private static ArrayMesh CreateSpray(ShaderMaterial material)
    {
        int count=DropletsPerSegment*4;
        var vertices=new Vector3[count];var normals=new Vector3[count];
        var uv=new Vector2[count];var seeds=new Vector2[count];
        var indices=new int[DropletsPerSegment*6];
        uint random=0xe9a34b17;
        float Next(){random^=random<<13;random^=random>>17;random^=random<<5;return (random&65535)/65535f;}
        for(int particle=0;particle<DropletsPerSegment;particle++)
        {
            int i=particle*4,j=particle*6;
            var seed=new Vector2(Next(),Next());
            for(int k=0;k<4;k++)
            {
                float x=(k&1),y=(k>>1);
                vertices[i+k]=new Vector3(x*2-1,y*2-1,0);
                normals[i+k]=Vector3.Back;uv[i+k]=new Vector2(x,y);seeds[i+k]=seed;
            }
            indices[j]=i;indices[j+1]=i+1;indices[j+2]=i+2;
            indices[j+3]=i+1;indices[j+4]=i+3;indices[j+5]=i+2;
        }
        return MeshFrom(vertices,normals,uv,seeds,indices,material);
    }
    private static ArrayMesh MeshFrom(Vector3[] vertices,Vector3[] normals,Vector2[] uv,
        Vector2[]? uv2,int[] indices,ShaderMaterial material)
    {
        using var arrays=new A();arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex]=vertices;arrays[(int)Mesh.ArrayType.Normal]=normals;
        arrays[(int)Mesh.ArrayType.TexUV]=uv;
        if(uv2 is not null)arrays[(int)Mesh.ArrayType.TexUV2]=uv2;
        arrays[(int)Mesh.ArrayType.Index]=indices;
        var mesh=new ArrayMesh();mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,arrays);
        mesh.SurfaceSetMaterial(0,material);return mesh;
    }
}
