using Godot;
using System;
using System.Threading.Tasks;

public partial class TerrainTrailParityCheck:Node
{
    public override async void _Ready()
    {
        try{await Check();GetTree().Quit(0);}
        catch(Exception error){GD.PushError(error.ToString());GetTree().Quit(1);}
    }
    private async Task Check()
    {
        const int size=64;
        string source=FileAccess.GetFileAsString("res://shaders/terrain_biomes.gdshader");
        int first=source.IndexOf("float path_hash",StringComparison.Ordinal);
        int last=source.IndexOf("// BC5 stores",first,StringComparison.Ordinal);
        if(first<0||last<=first)throw new InvalidOperationException("Missing production path functions");
        using var shader=new Shader{Code="shader_type canvas_item; render_mode unshaded;\nuniform bool terrain_trail_bounds=true; uniform float path_wander_strength=.82; uniform float path_edge_noise_strength=.48; uniform float path_edge_noise_metres=7.; uniform vec2 test_origin; uniform float test_size; uniform float test_width; uniform float test_pixel; uniform float test_feather;\n"+source[first..last]+"\nvoid fragment(){vec2 value=ground_trail(test_origin+(UV-.5)*test_size*3.,test_size,test_width,test_pixel,test_feather);COLOR=vec4(value,0.,1.);}"};
        var vp=new SubViewport{Size=new Vector2I(size,size),Disable3D=true,RenderTargetUpdateMode=SubViewport.UpdateMode.Always};
        AddChild(vp);
        using var material=new ShaderMaterial{Shader=shader};
        vp.AddChild(new ColorRect{Size=new Vector2(size,size),Material=material});
        int tested=0,maximum=0,nonzero=0;
        try
        {
            foreach(var origin in new[]{Vector2.Zero,new Vector2(-321,567),new Vector2(24689,-15342),new Vector2(432100,873100)})
            foreach(float scale in new[]{32f,113f,256f})
            foreach(float width in new[]{.8f,10f})
            foreach(float pixel in new[]{.01f,2f})
            {
                material.SetShaderParameter("test_origin",origin);
                material.SetShaderParameter("test_size",scale);
                material.SetShaderParameter("test_width",width);
                material.SetShaderParameter("test_pixel",pixel);
                material.SetShaderParameter("test_feather",1.4f);
                var reference=await Draw(false);
                var optimized=await Draw(true);
                for(int i=0;i<reference.Length;i+=4)
                {
                    nonzero+=reference[i]>0||reference[i+1]>0?1:0;
                    maximum=Math.Max(maximum,Math.Max(Math.Abs(reference[i]-optimized[i]),Math.Abs(reference[i+1]-optimized[i+1])));
                    if(maximum>1)throw new InvalidOperationException($"Path support changed at origin {origin}, scale {scale}, width {width}, pixel {pixel}, byte {i}: {maximum}");
                }
                tested+=size*size;
            }
            if(nonzero<1000)throw new InvalidOperationException("Path parity fixture did not render actual path masks");
            GD.Print($"Terrain trail GPU parity: {tested} pixels, {nonzero} nonzero, maximum byte difference={maximum}");
        }
        finally{vp.Free();}
        async Task<byte[]> Draw(bool optimized)
        {
            material.SetShaderParameter("terrain_trail_bounds",optimized);
            for(int i=0;i<2;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            using var image=vp.GetTexture().GetImage();
            if(image is null||image.IsEmpty()||image.GetWidth()!=size||image.GetHeight()!=size)
                throw new InvalidOperationException("No path render");
            if(image.GetFormat()!=Image.Format.Rgba8)image.Convert(Image.Format.Rgba8);
            return image.GetData();
        }
    }
}
