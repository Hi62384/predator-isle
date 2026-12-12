using Godot;
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using PredatorIsle.Rendering;

namespace PredatorIsle.Checks;

public partial class SkyWeatherChecks
{
    // Focused development diagnostic. Alternate shaders exist only in this
    // fixture, so production does not carry disabled shader branches or
    // additional uniforms. Every variant renders the same real world setup.
    private async Task CheckCloudQuadrature()
    {
        Require(DisplayServer.GetName() != "headless", "Cloud quadrature diagnostics require a renderer.");
        var viewport = new SubViewport
        {
            Size = new Vector2I(960, 540), OwnWorld3D = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always
        };
        AddChild(viewport);
        var world = GD.Load<PackedScene>("res://scenes/main.tscn").Instantiate<Node3D>();
        foreach (var child in world.GetChildren())
        {
            string name = child.Name.ToString();
            if (name is "WorldEnvironment" or "Sun" or "Weather") continue;
            world.RemoveChild(child);
            child.Free();
        }
        var camera = new Camera3D { Current = true, Fov = 75, Position = new Vector3(18, 38, 86) };
        world.AddChild(camera);
        var weather = world.GetNode<WorldWeather>("Weather");
        weather.weather_seed = 23;
        weather.automatic_day_night = false;
        viewport.AddChild(world);
        weather.SetProcess(false);
        string? viewArgument=Array.Find(OS.GetCmdlineUserArgs(),arg=>arg.StartsWith("cloud-view=",StringComparison.Ordinal));
        string view=viewArgument?["cloud-view=".Length..] ?? "Up0";
        Require(view is "Up0" or "Wide180","Unknown cloud quadrature diagnostic view: "+view);
        float pitch = Mathf.DegToRad(36);
        camera.Fov=view=="Wide180"?95:75;
        camera.LookAt(camera.GlobalPosition+(view=="Wide180"?new Vector3(0,.22f,1):
            new Vector3(0,MathF.Sin(pitch),-MathF.Cos(pitch))),Vector3.Up);
        for (int i = 0; i < 120; i++) weather._Process(.25);
        weather.Preview(SkyWeather.PartlyCloudy);
        weather.PublishView();
        RenderingServer.GlobalShaderParameterSet("predator_sky_quality", 1f);
        var sky = world.GetNode<WorldEnvironment>("WorldEnvironment").Environment.Sky!;
        var material = (ShaderMaterial)sky.SkyMaterial;
        var original = material.Shader;
        var variants = new List<Shader>();
        string directory = $"res://data/sky-validation/{RenderingServer.GetCurrentRenderingMethod()}/quadrature"+
            (view=="Up0"?"":"-"+view);
        Require(DirAccess.MakeDirRecursiveAbsolute(directory) == Error.Ok, "Could not create cloud diagnostic output.");
        string Expand(string path) => Regex.Replace(FileAccess.GetFileAsString(path),
            "#include\\s+\"([^\"]+)\"", match => Expand(match.Groups[1].Value));
        string source = Expand("res://shaders/atmospheric_sky.gdshader");
        static string ReplaceOnce(string code, string oldText, string newText)
        {
            int first = code.IndexOf(oldText, StringComparison.Ordinal);
            if (first < 0 || code.LastIndexOf(oldText, StringComparison.Ordinal) != first)
                throw new InvalidOperationException("Cloud diagnostic substitution became ambiguous: " + oldText);
            return code.Replace(oldText, newText, StringComparison.Ordinal);
        }
        // One bounded performance candidate: only Balanced interval counts
        // change, retaining the tested two-point density/lighting centroid.
        string balancedBudget75=ReplaceOnce(source,"quality<1.5?40:","quality<1.5?30:");
        balancedBudget75=ReplaceOnce(balancedBudget75,"quality<1.5?32:","quality<1.5?24:");
        string densityBlock = "float density=cloud_density_interval(p,weather,lod,detail,footprint,\n" +
            "            start_altitude,midpoint_altitude,end_altitude);";
        string centroidBlock =
            "vec3 near_point=origin+dir*(start+ds*0.2113248654);\n" +
            "        vec3 far_point=origin+dir*(start+ds*0.7886751346);\n" +
            "        float near_density=cloud_density_interval(near_point,weather,lod,detail,footprint,\n" +
            "            start_altitude,midpoint_altitude,end_altitude);\n" +
            "        float far_density=cloud_density_interval(far_point,weather,lod,detail,footprint,\n" +
            "            start_altitude,midpoint_altitude,end_altitude);\n" +
            "        float density=0.5*(near_density+far_density);\n" +
            "        float far_weight=far_density/max(near_density+far_density,0.000001);\n" +
            "        float source_density=mix(near_density,far_density,far_weight);\n" +
            "        t=mix(start+ds*0.2113248654,start+ds*0.7886751346,far_weight);\n" +
            "        p=origin+dir*t;";
        // Reconstruct the old point integrator only in this fixture. Keeping
        // it as a rendered negative control proves that future gates still
        // detect the original mechanism, without shipping legacy branches.
        string midpoint = ReplaceOnce(source, centroidBlock, densityBlock);
        midpoint = ReplaceOnce(midpoint,
            "cloud_source(optical,source_density,cloud_altitude(p),alignment,weather,solar_t,day,moon)",
            "cloud_source(optical,density,cloud_altitude(p),alignment,weather,solar_t,day,moon)");
        string mean = ReplaceOnce(midpoint,
            "return textureLod(cloud_volume_filtered,uvw+vec3(0.5/32.0),lod).rgb;",
            "return vec3(0.68156,0.50454,0.50556);");
        string dense = ReplaceOnce(midpoint,
            "int max_steps=int(clamp(ceil(span/0.075),1.0,float(cloud_step_budget(quality))));",
            "int max_steps=int(clamp(ceil(span/0.020),1.0,160.0));");
        dense = ReplaceOnce(dense, "for(int i=0;i<72;i++)", "for(int i=0;i<160;i++)");
        string lightBlock = "float optical=0.0;\n" +
            "        if(broad_light<0.999)optical=cloud_light_depth(p,light,weather,quality);\n" +
            "        if(broad_light>0.001)optical=mix(optical,\n" +
            "            column_optical_depth(p.xz+light.xz*0.8,weather,lod)*0.65,broad_light);";
        string flatLight = ReplaceOnce(midpoint, lightBlock, "float optical=0.75;");
        string gauss = ReplaceOnce(midpoint, densityBlock,
            "vec3 near_point=origin+dir*(start+ds*0.2113248654);\n" +
            "        vec3 far_point=origin+dir*(start+ds*0.7886751346);\n" +
            "        float density=0.5*(cloud_density_interval(near_point,weather,lod,detail,footprint,\n" +
            "            start_altitude,midpoint_altitude,end_altitude)+\n" +
            "            cloud_density_interval(far_point,weather,lod,detail,footprint,\n" +
            "            start_altitude,midpoint_altitude,end_altitude));");
        string gaussFlatLight = ReplaceOnce(gauss, lightBlock, "float optical=0.75;");
        string? selected = Array.Find(OS.GetCmdlineUserArgs(), arg => arg.StartsWith("cloud-variant=", StringComparison.Ordinal));
        string[]? selectedNames = selected?["cloud-variant=".Length..].Split(',');
        try
        {
            foreach (var (name, code) in new[]
            {
                ("Production", source), ("BalancedBudget75",balancedBudget75),
                ("Midpoint", midpoint), ("MeanVolume", mean), ("DenseReference", dense),
                ("ConstantLight", flatLight), ("GaussDensity", gauss),
                ("GaussConstantLight", gaussFlatLight)
            })
            {
                if (selectedNames != null && Array.IndexOf(selectedNames, name) < 0) continue;
                var shader = new Shader { Code = code };
                variants.Add(shader);
                material.Shader = shader;
                material.SetShaderParameter("sky_debug_cloud_alpha", false);
                using var color = await Capture(viewport, directory + "/" + name + "-Color.png");
                if(name is "Production" or "BalancedBudget75")CheckCloudBanding(camera,color,name+" "+view);
                await MeasureRenderCost(viewport, directory, name);
                material.SetShaderParameter("sky_debug_cloud_alpha", true);
                using var alpha = await Capture(viewport, directory + "/" + name + "-Alpha.png");
                GD.Print("Cloud quadrature variant rendered: " + name);
            }
        }
        finally
        {
            material.Shader = original;
            material.SetShaderParameter("sky_debug_cloud_alpha", false);
            viewport.QueueFree();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            foreach (var shader in variants) shader.Dispose();
        }
    }
}
