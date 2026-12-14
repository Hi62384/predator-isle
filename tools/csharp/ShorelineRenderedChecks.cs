using Godot;
using System;
using System.Threading.Tasks;
using PredatorIsle.Terrain;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

/// <summary>Actual production terrain/beach and ocean materials sharing the
/// live shoreline field. The synthetic geometry contains a dry berm enclosing
/// a below-sea pit to detect the disconnected water regression.</summary>
internal static class ShorelineRenderedChecks
{
    private const int Resolution=256;
    private static float Height(Vector2 p)
    {
        if(p.X>=6&&p.X<=10&&p.Y>=8&&p.Y<=12)return -.45f;
        return p.X*.12f;
    }
    private static float Pack(double x,double y,double z)=>(float)(Math.Round(x*255)+
        Math.Round(y*255)*256+Math.Round(z*255)*65536);
    private static ArrayMesh BeachMesh(ShaderMaterial material)
    {
        var axis=new float[41];for(int i=0;i<axis.Length;i++)axis[i]=-40+i*2;
        return BuildBeachMesh(material,axis,Height);
    }
    internal static ArrayMesh BuildBeachMesh(ShaderMaterial material,float[] axis,Func<Vector2,float> height)
    {
        int row=axis.Length,steps=row-1;
        var vertices=new Vector3[row*row];var normals=new Vector3[row*row];
        var colors=new Color[row*row];var uv=new Vector2[row*row];var uv2=new Vector2[row*row];
        var controls=new float[row*row*4];var indices=new int[steps*steps*6];int at=0;
        for(int z=0;z<row;z++)for(int x=0;x<row;x++)
        {
            int i=x+z*row;Vector2 p=new(axis[x],axis[z]);
            vertices[i]=new Vector3(p.X,height(p),p.Y);
            float dx=(height(p+Vector2.Right*.1f)-height(p-Vector2.Right*.1f))*5f;
            float dz=(height(p+Vector2.Down*.1f)-height(p-Vector2.Down*.1f))*5f;
            normals[i]=new Vector3(-dx,1,-dz).Normalized();colors[i]=new Color(1,0,0,0);
            controls[i*4+2]=-Pack(0,1,.4)-1;controls[i*4+3]=-Pack(0,1,0)-1;
            if(x==steps||z==steps)continue;
            indices[at++]=i;indices[at++]=i+1;indices[at++]=i+row;
            indices[at++]=i+1;indices[at++]=i+row+1;indices[at++]=i+row;
        }
        using var arrays=new Godot.Collections.Array();arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex]=vertices;arrays[(int)Mesh.ArrayType.Normal]=normals;
        arrays[(int)Mesh.ArrayType.Color]=colors;arrays[(int)Mesh.ArrayType.TexUV]=uv;
        arrays[(int)Mesh.ArrayType.TexUV2]=uv2;arrays[(int)Mesh.ArrayType.Custom1]=controls;
        arrays[(int)Mesh.ArrayType.Index]=indices;
        var mesh=new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,arrays,flags:
            (Mesh.ArrayFormat)((ulong)Mesh.ArrayCustomFormat.RgbaFloat<<(int)Mesh.ArrayFormat.FormatCustom1Shift));
        mesh.SurfaceSetMaterial(0,material);return mesh;
    }
    internal static ShaderMaterial CreateBeachMaterial()
    {
        var beach=(ShaderMaterial)GD.Load<ShaderMaterial>("res://materials/terrain.tres").Duplicate();
        beach.SetShaderParameter("beach_colors",GD.Load<Texture2DArray>("res://materials/beach_colors.tres"));
        beach.SetShaderParameter("beach_normals",GD.Load<Texture2DArray>("res://materials/beach_normals.tres"));
        beach.SetShaderParameter("beach_swash",.5f);
        beach.SetShaderParameter("water_level",0f);
        beach.SetShaderParameter("debug_view",0);
        beach.SetShaderParameter("enable_ambient_cliff_normals",false);
        // Unused bank declarations still get bounded valid arrays on strict
        // renderers; the mesh controls select the actual photographed beach.
        var colors=GD.Load<Texture2DArray>("res://materials/palette_color_roughness.tres");
        var normals=GD.Load<Texture2DArray>("res://materials/palette_normals.tres");
        foreach(string bank in new[]{"biological","mountain","savanna","jungle","forest","swamp"})
        {beach.SetShaderParameter(bank+"_colors",colors);beach.SetShaderParameter(bank+"_normals",normals);}
        beach.SetShaderParameter("cliff_ambient_normals",normals);
        return beach;
    }
    private static float Difference(Color a,Color b)=>Math.Max(Math.Abs(a.R-b.R),
        Math.Max(Math.Abs(a.G-b.G),Math.Abs(a.B-b.B)));
    internal static async Task<D> Run(Node host,Action<bool,string> require)
    {
        var field=new OceanShoreField();
        field.Rebuild(Vector2.Zero,0,2,.5f,p=>Height(p),_=>false);
        using var fieldImage=Image.CreateFromData(OceanShoreField.Side,OceanShoreField.Side,false,
            Image.Format.Rgbaf,field.Bytes);
        using var fieldTexture=ImageTexture.CreateFromImage(fieldImage);
        using var beach=CreateBeachMaterial();
        using var coast=new ShaderMaterial{Shader=GD.Load<Shader>("res://shaders/coastal_ocean.gdshader")};
        ChunkTerrain.BindOceanDetail(coast);
        foreach(var material in new[]{beach,coast})
        {
            material.SetShaderParameter("ocean_shore_map",fieldTexture);
            material.SetShaderParameter("ocean_shore_enabled",true);
            material.SetShaderParameter("ocean_shore_time_override",2f);
        }
        coast.SetShaderParameter("ocean_span",256f);
        coast.SetShaderParameter("wave_height",1.65f);
        coast.SetShaderParameter("ocean_time_override",2f);
        coast.SetShaderParameter("ocean_shore_required",true);
        using var mesh=BeachMesh(beach);
        using var plane=ChunkTerrain.CreateOceanPlane(coast,true);plane.Size=Vector2.One*256;
        using var environment=new Godot.Environment{BackgroundMode=Godot.Environment.BGMode.Color,
            BackgroundColor=new Color(.43f,.58f,.66f),AmbientLightSource=Godot.Environment.AmbientSource.Color,
            AmbientLightColor=new Color(.78f,.87f,1),AmbientLightEnergy=.6f,TonemapMode=Godot.Environment.ToneMapper.Filmic};
        var viewport=new SubViewport{Size=new Vector2I(Resolution,Resolution),OwnWorld3D=true,
            Scaling3DScale=1,Msaa3D=Viewport.Msaa.Disabled,UseDebanding=true,
            RenderTargetUpdateMode=SubViewport.UpdateMode.Always};
        host.AddChild(viewport);
        try
        {
            viewport.AddChild(new WorldEnvironment{Environment=environment});
            viewport.AddChild(new DirectionalLight3D{RotationDegrees=new Vector3(-48,-24,0),LightEnergy=1.1f});
            var ground=new MeshInstance3D{Mesh=mesh};
            var water=new MeshInstance3D{Mesh=plane,ExtraCullMargin=5};
            viewport.AddChild(ground);viewport.AddChild(water);
            var camera=new Camera3D{Projection=Camera3D.ProjectionType.Orthogonal,Size=36,
                Position=new Vector3(0,55,0),Far=180,Current=true};
            viewport.AddChild(camera);camera.LookAt(Vector3.Zero,Vector3.Forward);
            async Task<Image> Capture()
            {
                for(int i=0;i<3;i++)await host.ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                return viewport.GetTexture().GetImage();
            }
            string Save(Image image,string label)
            {
                const string dir="res://.godot/ocean_captures";
                DirAccess.MakeDirRecursiveAbsolute(ProjectSettings.GlobalizePath(dir));
                string path=dir+"/"+RenderingServer.GetCurrentRenderingMethod()+"-"+label+".png";
                require(image.SavePng(path)==Error.Ok,"Could not save shoreline render evidence.");return path;
            }
            coast.SetShaderParameter("coast_foam_debug",true);
            int dryLeaks=0,pitLeaks=0,seaPixels=0;
            string firstLeak="none";
            var coveragePaths=new string[4];int coverageIndex=0;
            foreach(float time in new[]{0f,1.7f,3.4f,5.1f})
            {
                coast.SetShaderParameter("ocean_time_override",time);
                using var mask=await Capture();
                coveragePaths[coverageIndex]=Save(mask,"shore-connected-mask-"+coverageIndex);
                coverageIndex++;
                for(int y=0;y<Resolution;y++)for(int x=0;x<Resolution;x++)
                {
                    Color c=mask.GetPixel(x,y);
                    if(!(c.B>.55f&&c.B>c.R+.25f&&c.B>c.G+.25f))continue;
                    Vector3 ray=camera.ProjectRayOrigin(new Vector2(x+.5f,y+.5f));
                    if(ray.X>1)
                    {
                        dryLeaks++;
                        if(firstLeak=="none")firstLeak=$"phase={time:F2},pixel=({x},{y}),world=({ray.X:F4},{ray.Z:F4})";
                    }
                    if(ray.X>6.5f&&ray.X<9.5f&&ray.Z>8.5f&&ray.Z<11.5f)pitLeaks++;
                    if(ray.X<-2)seaPixels++;
                }
            }
            require(dryLeaks==0&&pitLeaks==0&&seaPixels>1000,
                $"Terrain-aware wave field leaked dry-land/isolated-pit water: dry={dryLeaks},pit={pitLeaks},sea={seaPixels}; first={firstLeak}.");
            coast.SetShaderParameter("coast_foam_debug",false);
            // A copied production beach material must continue receiving
            // retained wetness and a new atlas origin through shared texture.
            using var copied=(ShaderMaterial)beach.Duplicate();ground.MaterialOverride=copied;
            water.Visible=false;
            using var advance=await Capture();
            field.Rebuild(new Vector2(4,0),0,5,3,p=>Height(p),_=>false);
            fieldImage.SetData(OceanShoreField.Side,OceanShoreField.Side,false,Image.Format.Rgbaf,field.Bytes);
            fieldTexture.Update(fieldImage);copied.SetShaderParameter("ocean_shore_time_override",5f);
            using var retreat=await Capture();
            int animated=0,unrelated=0,submerged=0;
            for(int y=0;y<Resolution;y++)for(int x=0;x<Resolution;x++)
            {
                if(Difference(advance.GetPixel(x,y),retreat.GetPixel(x,y))<.018f)continue;
                Vector3 ray=camera.ProjectRayOrigin(new Vector2(x+.5f,y+.5f));
                if(ray.X>=0&&ray.X<6) animated++;
                if(ray.X>14)unrelated++;
                if(ray.X<-5)submerged++;
            }
            string advancePath=Save(advance,"beach-runup"),retreatPath=Save(retreat,"beach-backwash");
            require(animated>30&&unrelated==0,
                $"Actual copied beach material did not show localized runup/backwash: shore={animated},dry={unrelated}.");
            require(submerged==0,
                $"Beach swash painted moving foam onto fully submerged sand: seabed={submerged}.");
            water.Visible=true;coast.SetShaderParameter("ocean_time_override",5f);
            viewport.Size=new Vector2I(640,360);
            camera.Projection=Camera3D.ProjectionType.Perspective;camera.Fov=70;
            camera.Position=new Vector3(9,3.1f,15);camera.LookAt(new Vector3(-8,0,-3),Vector3.Up);
            var shorePlan=new OceanShorePlan();
            shorePlan.Rebuild(new Vector2(camera.Position.X,camera.Position.Z),0,
                p=>Math.Abs(p.X)<=40&&Math.Abs(p.Y)<=40?Height(p):null,_=>false);
            require(shorePlan.Count>0,"The real beach contour did not admit any localized breaker sections.");
            var effects=new OceanShoreRenderer(viewport,coast,true);
            string shorePath;
            int filmPixels=0;
            var film=new OceanShoreFilmRenderer(viewport);
            try
            {
                // Use the actual contour planner's widths, shoreward bases
                // and world phases rather than equally timed fixture domes.
                effects.Publish(shorePlan.Origin,shorePlan.Anchors,0);
                effects.SetTimeOverride(5f);
                require(field.HasRunupNear(Vector2.Zero,38f),"Connected beach did not admit the moving film.");
                field.SetFilmActive(true);
                fieldImage.SetData(OceanShoreField.Side,OceanShoreField.Side,false,Image.Format.Rgbaf,field.Bytes);
                fieldTexture.Update(fieldImage);
                film.Publish(field.Origin+Vector2.One*(OceanShoreField.Span*.5f),0,fieldTexture,1f);
                film.SetTimeOverride(2f);
                copied.SetShaderParameter("ocean_shore_time_override",2f);
                film.Hide();using var withoutFilm=await Capture();
                film.Show();using var withFilm=await Capture();
                for(int y=0;y<withFilm.GetHeight();y++)for(int x=0;x<withFilm.GetWidth();x++)
                    if(Difference(withFilm.GetPixel(x,y),withoutFilm.GetPixel(x,y))>.016f)filmPixels++;
                require(filmPixels>20,"Depth-tested moving swash film contributed no visible pixels: "+filmPixels);
                Save(withFilm,"shore-film-geometry");
                film.SetTimeOverride(5f);copied.SetShaderParameter("ocean_shore_time_override",5f);
                using var shore=await Capture();shorePath=Save(shore,"terrain-aware-shore");
            }
            finally{film.Root.Free();effects.Root.Free();}
            ground.MaterialOverride=null;
            return new D{["dry_water_pixels"]=dryLeaks,["isolated_pit_water_pixels"]=pitLeaks,
                ["visible_sea_pixels"]=seaPixels,["beach_changed_pixels"]=animated,
                ["unrelated_dry_changed_pixels"]=unrelated,["submerged_sand_changed_pixels"]=submerged,["runup_capture"]=advancePath,
                ["backwash_capture"]=retreatPath,["shore_capture"]=shorePath,["coverage_captures"]=coveragePaths,
                ["shore_breaker_segments"]=shorePlan.Count,["moving_film_changed_pixels"]=filmPixels,
                ["moving_film_triangles"]=OceanShoreFilmRenderer.TriangleBudget,
                ["scope"]="Production beach shader and original sand textures, live coast atlas, copied-material recentering, four wave phases and isolated below-sea basin coverage."};
        }
        finally{viewport.Free();plane.Material=null;mesh.SurfaceSetMaterial(0,null);}
    }
}
