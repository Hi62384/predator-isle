using Godot;
using System;

namespace PredatorIsle.Terrain;

/// <summary>One bounded camera-local transparent mesh for the moving swash.
/// Uses the existing published height field, real opaque depth and world
/// presentation time; no per-frame allocations or fluid solver.</summary>
internal sealed class OceanShoreFilmRenderer
{
    internal const int Intervals=160;
    internal const int TriangleBudget=Intervals*Intervals*2;
    private readonly ShaderMaterial material;
    private readonly MeshInstance3D root;
    private Texture2D? field;
    private float speed=float.NaN;
    internal MeshInstance3D Root=>root;
    internal OceanShoreFilmRenderer(Node parent)
    {
        material=new ShaderMaterial{Shader=GD.Load<Shader>("res://shaders/ocean_shore_film.gdshader"),RenderPriority=3};
        root=new MeshInstance3D{Name="MovingBeachFilm",Visible=false,ExtraCullMargin=2f,
            CastShadow=GeometryInstance3D.ShadowCastingSetting.Off,
            Mesh=new PlaneMesh{Size=Vector2.One*80f,SubdivideWidth=Intervals-1,SubdivideDepth=Intervals-1,Material=material}};
        parent.AddChild(root);
    }
    internal void Publish(Vector2 center,float sea,Texture2D atlas,float waveSpeed)
    {
        if(field!=atlas){field=atlas;material.SetShaderParameter("ocean_shore_map",atlas);}
        if(speed!=waveSpeed){speed=waveSpeed;material.SetShaderParameter("ocean_shore_speed",waveSpeed);}
        material.SetShaderParameter("ocean_shore_enabled",true);
        var position=new Vector3(center.X,sea,center.Y);
        if(root.GlobalPosition!=position)root.GlobalPosition=position;
        Show();
    }
    internal void SetTimeOverride(float time)=>material.SetShaderParameter("ocean_shore_time_override",time);
    internal void Show(){if(!root.Visible)root.Show();}
    internal void Hide(){if(root.Visible)root.Hide();}
}
