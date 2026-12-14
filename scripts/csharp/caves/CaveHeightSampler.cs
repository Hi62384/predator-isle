using Godot;
using System;
using PredatorIsle.Terrain;

namespace PredatorIsle.Caves;

/// <summary>Bind known C# scalar callbacks without a native Variant round trip per probe.</summary>
internal static class CaveHeightSampler
{
    internal static bool TrySamplePair(Callable surface, Callable water, double x, double z,
        out double ground, out double level)
    {
        if (surface.Target is TerrainMeshBuilder terrain && water.Target == terrain &&
            (surface.Method == "_sample_normal_height" || surface.Method == "_get_height") &&
            water.Method == "get_water_surface_height")
        {
            // The published query already computes both fields. The following water
            // read reuses its state, including raised biome water and coastal levels.
            ground = terrain._sample_grid_height(x, z);
            level = terrain.get_water_surface_height(x, z);
            return true;
        }
        ground = level = 0;
        return false;
    }
    internal static bool CanShortCircuit(Callable surface)=>surface.Target is TerrainMeshBuilder&&surface.Method=="_sample_normal_height";
    private static bool TryBindKnown(Callable surface,out Func<double,double,double> sample)
    {
        if(surface.Delegate is Func<double,double,double> managed){sample=managed;return true;}
        var target=surface.Target;
        if(GodotObject.IsInstanceValid(target))
        {
            // Known typed callbacks need no native C# script HasMethod lookup.
            // That lookup can encounter a transient uninitialized GCHandle
            // during the long startup-cave bake even with a live builder.
            if(target is TerrainMeshBuilder terrain)
            {
                if(surface.Method=="_sample_normal_height"){sample=terrain._sample_normal_height;return true;}
                if(surface.Method=="_get_height"){sample=terrain._get_height;return true;}
                if(surface.Method=="get_water_surface_height"){sample=terrain.get_water_surface_height;return true;}
            }
            if(target is CaveSurfaceContext context)
            {
                if(surface.Method=="grid_height"){sample=context.grid_height;return true;}
                if(surface.Method=="height_at"){sample=context.height_at;return true;}
            }
        }
        sample=null!;return false;
    }
    internal static bool TryBindValidated(Callable surface,out Func<double,double,double> sample)
    {
        if(TryBindKnown(surface,out sample))return true;
        var target=surface.Target;
        if(surface.Delegate is null&&(!GodotObject.IsInstanceValid(target)||!target!.HasMethod(surface.Method)))
            return false;
        sample=(x,z)=>surface.Call(x,z).AsDouble();return true;
    }
    internal static Func<double,double,double> Bind(Callable surface)
    {
        if(TryBindKnown(surface,out var sample))return sample;
        // Preserve custom providers and original GDScript comparison callbacks.
        return (x,z)=>surface.Call(x,z).AsDouble();
    }
}
