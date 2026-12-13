using Godot;
using System;
using System.Collections.Generic;
using A=Godot.Collections.Array;

namespace PredatorIsle.Blobs;

/// <summary>Small reusable, asymmetric fluid geometry and camera-facing
/// particulate haze. No opaque primitive bead meshes.</summary>
internal static class BlobEffectMeshes
{
    internal static ArrayMesh Droplet()
    {
        const int sides=10,rings=9;
        var vertices=new List<Vector3>();var indices=new List<int>();var normals=new List<Vector3>();
        // Narrow upward tail, swollen lower meniscus, irregular longitudinal
        // curvature. A unit drop is scaled and oriented by velocity.
        vertices.Add(new Vector3(0,-.62f,0));normals.Add(Vector3.Down);
        for(int row=1;row<rings;row++)
        {
            float t=(float)row/rings,y=-.62f+t*1.62f;
            float radius=MathF.Sin(MathF.PI*t)*(.49f-.27f*t);
            for(int j=0;j<sides;j++)
            {
                float a=MathF.Tau*j/sides,r=radius*(1+.08f*MathF.Cos(a*3+t*6));
                vertices.Add(new Vector3(MathF.Cos(a)*r+.11f*t*t,y,MathF.Sin(a)*r));
                normals.Add(new Vector3(MathF.Cos(a),t-.42f,MathF.Sin(a)).Normalized());
            }
        }
        int tip=vertices.Count;vertices.Add(new Vector3(.11f,1,0));normals.Add(Vector3.Up);
        for(int j=0;j<sides;j++)
        {
            int k=(j+1)%sides;indices.AddRange(new[]{0,1+j,1+k});
            for(int r=0;r<rings-2;r++){int a=1+r*sides+j,b=1+r*sides+k,c=a+sides,d=b+sides;indices.AddRange(new[]{a,c,b,b,c,d});}
            int last=1+(rings-2)*sides;indices.AddRange(new[]{tip,last+k,last+j});
        }
        // Orient triangles against the authored outward normals (Godot CW).
        for(int i=0;i<indices.Count;i+=3)
        {
            int a=indices[i],b=indices[i+1],c=indices[i+2];
            if((vertices[b]-vertices[a]).Cross(vertices[c]-vertices[a]).Dot(normals[a]+normals[b]+normals[c])>0)(indices[i+1],indices[i+2])=(indices[i+2],indices[i+1]);
        }
        var smooth=new Vector3[vertices.Count];
        for(int i=0;i<indices.Count;i+=3)
        {int a=indices[i],b=indices[i+1],c=indices[i+2];var n=-(vertices[b]-vertices[a]).Cross(vertices[c]-vertices[a]);smooth[a]+=n;smooth[b]+=n;smooth[c]+=n;}
        for(int i=0;i<smooth.Length;i++)smooth[i]=smooth[i].Normalized();
        using var arrays=new A();arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex]=vertices.ToArray();arrays[(int)Mesh.ArrayType.Normal]=smooth;arrays[(int)Mesh.ArrayType.Index]=indices.ToArray();
        // Supply and retain optional containers as well: affected Godot
        // bindings create otherwise unrooted temporaries for null arguments.
        var blendShapes=new Godot.Collections.Array<A>();
        using var blendShapeStorage=(A)blendShapes;
        using var lods=new Godot.Collections.Dictionary();
        var mesh=new ArrayMesh();mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,arrays,blendShapes,lods);
        using var material=new ShaderMaterial{Shader=GD.Load<Shader>("res://shaders/blob_liquid_drop.gdshader")};
        mesh.SurfaceSetMaterial(0,material);return mesh;
    }
    internal static QuadMesh Mist()
    {
        using var material=new ShaderMaterial{Shader=GD.Load<Shader>("res://shaders/blob_biological_mist.gdshader")};
        return new QuadMesh{Size=new Vector2(.36f,.30f),Material=material};
    }
    internal static Node3D CreateMistEmitter()
    {
        using var mesh=Mist();var gravity=new Vector3(0,.07f,0);
        if(RenderingServer.GetCurrentRenderingMethod()=="gl_compatibility")
            return new CpuParticles3D{Amount=11,Lifetime=2.8f,Randomness=.75f,FixedFps=24,LocalCoords=false,
                Direction=Vector3.Up,Spread=53,Gravity=gravity,InitialVelocityMin=.045f,InitialVelocityMax=.18f,
                ScaleAmountMin=.65f,ScaleAmountMax=1.5f,Mesh=mesh,Emitting=false,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off};
        using var process=new ParticleProcessMaterial{Direction=Vector3.Up,Spread=53,Gravity=gravity,InitialVelocityMin=.045f,InitialVelocityMax=.18f,ScaleMin=.65f,ScaleMax=1.5f};
        return new GpuParticles3D{Amount=11,Lifetime=2.8f,Randomness=.75f,FixedFps=24,LocalCoords=false,ProcessMaterial=process,
            DrawPass1=mesh,Emitting=false,VisibilityAabb=new Aabb(new Vector3(-2,-1,-2),new Vector3(4,5,4)),CastShadow=GeometryInstance3D.ShadowCastingSetting.Off};
    }
    internal static MultiMeshInstance3D CreateDropPool()
    {
        using var mesh=Droplet();
        using var pool=new MultiMesh{TransformFormat=MultiMesh.TransformFormatEnum.Transform3D,Mesh=mesh,
            InstanceCount=BlobLivingEffects.DropLimit+BlobLivingEffects.PerBlobLimit*(BlobLivingEffects.MaxFilaments+1),VisibleInstanceCount=0};
        return new MultiMeshInstance3D{Name="BiologicalSaliva",Multimesh=pool,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off};
    }
    internal static MultiMeshInstance3D CreateFilamentPool()
    {
        using var material=new ShaderMaterial{Shader=GD.Load<Shader>("res://shaders/blob_liquid_drop.gdshader")};
        using var thread=new CylinderMesh{BottomRadius=.0092f,TopRadius=.0051f,Height=1,RadialSegments=7,Rings=1,Material=material};
        using var pool=new MultiMesh{TransformFormat=MultiMesh.TransformFormatEnum.Transform3D,Mesh=thread,
            InstanceCount=BlobLivingEffects.PerBlobLimit*BlobLivingEffects.MaxFilaments*BlobLivingEffects.Segments,VisibleInstanceCount=0};
        return new MultiMeshInstance3D{Name="BiologicalFilaments",Multimesh=pool,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off};
    }

    // Godot 4.4+ RenderingDevice can prepare scene-surface pipelines for
    // instantiated hidden nodes. Install exactly one inactive template per
    // workshop, during generation rather than the first live secretion.
    // Compatibility lacks this mechanism, so do not claim hidden warmup
    // there. The actual effects continue using the same factory meshes.
    internal static bool PreparePipelineWarmup(Node owner)
    {
        if(DisplayServer.GetName()=="headless"||RenderingServer.GetCurrentRenderingMethod()=="gl_compatibility"||
            owner.GetNodeOrNull<Node3D>("BlobEffectPipelineWarmup") is not null)return false;
        var warmup=new Node3D{Name="BlobEffectPipelineWarmup",Visible=false,ProcessMode=Node.ProcessModeEnum.Disabled};
        warmup.AddChild(CreateDropPool());warmup.AddChild(CreateFilamentPool());
        var mist=CreateMistEmitter();mist.Name="BiologicalCavityMist";warmup.AddChild(mist);
        owner.AddChild(warmup);
        return true;
    }
    internal static Basis VelocityBasis(Vector3 axis,float width,float length)
    {
        var y=axis.LengthSquared()>.0001f?axis.Normalized():Vector3.Up;
        var x=y.Cross(Vector3.Forward).Normalized();if(x.LengthSquared()<.1f)x=y.Cross(Vector3.Right).Normalized();
        var z=x.Cross(y).Normalized();
        return new Basis(x*width,y*length,z*width);
    }
}
