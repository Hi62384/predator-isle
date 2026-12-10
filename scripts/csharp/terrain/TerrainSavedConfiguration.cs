using Godot;
using System;
using System.Collections.Generic;
using System.Runtime.Loader;

namespace PredatorIsle.Terrain;

/// <summary>Ownership for the finite saved presets used by default constructors.</summary>
internal static class TerrainSavedConfiguration
{
    private static readonly string[] paths={
        "res://config/world/terrain_settings.tres",
        "res://config/caves/cave_settings.tres",
        "res://config/rendering/cliff_normals.tres",
        "res://config/rendering/ground_materials.tres",
        "res://config/world/terrain_rings.tres",
        "res://config/biomes/forest_settings.tres",
        "res://config/biomes/savanna_settings.tres",
        "res://config/biomes/swamp_settings.tres",
        "res://config/biomes/rocky_coast_settings.tres",
        "res://config/biomes/beach_settings.tres",
        "res://config/biomes/mountain_settings.tres",
        "res://config/biomes/tropical_settings.tres",
        "res://config/biomes/badlands_settings.tres",
        "res://config/biomes/quarry_settings.tres",
        "res://config/biomes/wise_mountains_settings.tres",
        "res://config/biomes/volcanic_settings.tres",
        "res://config/biomes/spore_forest_settings.tres",
        "res://config/biomes/radiation_wasteland_settings.tres",
        "res://config/biomes/crystal_wastes_settings.tres",
        "res://config/biomes/insect_colony_settings.tres",
        "res://config/biomes/alien_infected_settings.tres",
        "res://config/biomes/jungle_settings.tres",
        "res://config/caves/cave_biome_regions.tres",
        "res://config/caves/biomes/default_cave_definition.tres",
    };
    private static readonly HashSet<string> allowed=new(paths,StringComparer.Ordinal);
    // Publish one empty tracked owner before any ResourceLoader callbacks.
    // Constructors and this static initializer do not eagerly load presets.
    private static readonly TerrainSavedConfigurationOwner owner=new();
    static TerrainSavedConfiguration()
    {
        var context=AssemblyLoadContext.GetLoadContext(typeof(TerrainSavedConfiguration).Assembly);
        if(context?.IsCollectible==true)
            context.Unloading+=_=>owner.Dispose();
    }
    // The runtime barrier runs after all worlds and workers stop, but before
    // native rendering/physics shutdown. Release our process-wide native
    // holder here instead of relying on the later managed tracker/ALC sweep.
    // This is never called during scene reloads or editor tool execution.
    internal static void ReleaseAtProcessExit()=>owner.Dispose();

    internal static IReadOnlyList<string> Paths=>Array.AsReadOnly(paths);
    internal static bool IsFixed(string path)=>allowed.Contains(path);
    internal static T Load<T>(string path) where T:Resource
    {
        try
        {
            return owner.Acquire(path) as T ??
                throw new InvalidOperationException("Saved configuration has an unexpected type: "+path);
        }
        catch(Exception error)
        {
            // Constructor failures otherwise surface as a native editor reload
            // failure without identifying the saved resource that caused them.
            GD.PushError($"Failed to load saved configuration {path}: {error}");
            throw;
        }
    }

    // Called after the existing caller's Replace load and acceptance checks.
    // Dynamic exported paths preserve their original behavior without a slot.
    internal static void RefreshIfFixed(string path,Resource source)
    {
        if(IsFixed(path))owner.Refresh(path,source);
    }
}
