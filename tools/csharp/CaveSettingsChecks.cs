using Godot;
using System;
using System.Linq;
using PredatorIsle.Caves;

namespace PredatorIsle.Checks;
internal static class CaveSettingsChecks
{
    internal static void Run(Action<bool,string> require)
    {
        var reference=GD.Load<GDScript>("res://scripts/caves/cave_settings.gd");
        var saved=GD.Load<Resource>("res://config/caves/cave_settings.tres");
        require(saved is SharedCaveSettings,"Saved cave settings did not instantiate the C# resource");
        // These settings are native-only additions, not absent legacy
        // properties with an expected nil value. Pin the actual contract.
        var nativeDefaults=new System.Collections.Generic.Dictionary<string,Variant>
        {
            ["cave_generation_backend"]=2,["cave_gpu_in_flight"]=3,["cave_gpu_queue_limit"]=24,
            ["cave_upload_budget_ms"]=2d,["cave_upload_triangles_per_step"]=4096,
            ["cave_diagnostics_enabled"]=false
        };
        using var baseline=new SharedCaveSettings();using var original=reference.New().AsGodotObject();
        foreach(var property in baseline.GetPropertyList())
        {
            string name=property["name"].AsString();if((property["usage"].AsInt32()&(int)PropertyUsageFlags.ScriptVariable)==0||name=="biome_regions")continue;
            if(nativeDefaults.TryGetValue(name,out var expected))
            {
                require(GD.VarToBytes(baseline.Get(name)).SequenceEqual(GD.VarToBytes(expected)),
                    "Default native cave setting differs: "+name);
                require(GD.VarToBytes(saved.Get(name)).SequenceEqual(GD.VarToBytes(expected)),
                    "Saved native cave setting differs: "+name);
                nativeDefaults.Remove(name);
                continue;
            }
            require(GD.VarToBytes(baseline.Get(name)).SequenceEqual(GD.VarToBytes(original.Get(name))),"Default shared cave setting differs: "+name);
        }
        require(nativeDefaults.Count==0,"A required native cave setting is missing from the exported schema");
        void CheckNative(string name,Variant value,bool valid)
        {
            using var current=new SharedCaveSettings();current.Set(name,value);
            require((current.validation_errors().Count==0)==valid,
                $"Native cave setting validation differs: {name}/{value}, expected valid={valid}");
        }
        foreach(int value in new[]{-1,0,1,2,3})CheckNative("cave_generation_backend",value,value>=0&&value<=2);
        foreach(int value in new[]{0,1,4,5})CheckNative("cave_gpu_in_flight",value,value>=1&&value<=4);
        foreach(int value in new[]{0,1,64,65})CheckNative("cave_gpu_queue_limit",value,value>=1&&value<=64);
        foreach(int value in new[]{1023,1024,4096,16384,16385})CheckNative("cave_upload_triangles_per_step",value,value>=1024&&value<=16384);
        foreach(double value in new[]{.24,.25,2d,8d,8.01,double.NaN,double.PositiveInfinity,double.NegativeInfinity})
            CheckNative("cave_upload_budget_ms",value,double.IsFinite(value)&&value>=.25&&value<=8);
        foreach(string name in new[]{"maximum_depth_metres","regional_activity","minimum_rock_cover_metres","main_route_width_metres","main_route_height_metres","maximum_route_grade","visible_radius_metres","preload_radius_metres","formation_density","seepage_density","underground_branch_density","minimum_world_y"})
        foreach(double value in new[]{-1.0,0,.1,.25,.85,1,6,8,96,160,256,350,400,450,451,double.NaN,double.PositiveInfinity,double.NegativeInfinity})
        {
            using var current=new SharedCaveSettings();using var old=reference.New().AsGodotObject();current.Set(name,value);old.Set(name,value);
            require(GD.VarToBytes(old.Call("validation_errors")).SequenceEqual(GD.VarToBytes(current.validation_errors())),"Shared cave setting validation differs: "+name+"/"+value);
        }
        foreach(string name in new[]{"resident_cell_limit","pending_job_limit"})foreach(long value in new[]{-1L,0,3,4,12,31,32,128,256,257,long.MaxValue})
        {
            using var current=new SharedCaveSettings();using var old=reference.New().AsGodotObject();current.Set(name,value);old.Set(name,value);
            require(GD.VarToBytes(old.Call("validation_errors")).SequenceEqual(GD.VarToBytes(current.validation_errors())),"Shared cave queue/cache bound validation differs");
        }
        baseline.biome_regions=null;original.Set("biome_regions",default(Variant));
        require(GD.VarToBytes(original.Call("validation_errors")).SequenceEqual(GD.VarToBytes(baseline.validation_errors())),"Missing cave registry validation differs");
        baseline.biome_regions=GD.Load<Resource>("res://config/caves/cave_biome_regions.tres");using var clone=(SharedCaveSettings)baseline.DuplicateDeep(Resource.DeepDuplicateMode.All);
        require(clone.biome_regions!=baseline.biome_regions&&clone.validation_errors().Count==0,"Deeply copied shared cave settings did not retain an independent valid registry");
    }
}
