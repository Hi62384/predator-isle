using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace PredatorIsle.Terrain;

/// <summary>
/// Holds only the finite, immutable authored terrain material and fixed bank
/// resources across world restarts. The runtime barrier owns this lease; each
/// world owns a separate material duplicate and its generated uniforms.
/// </summary>
internal sealed class TerrainSurfaceMaterialTemplate:IDisposable
{
    private static readonly (string Uniform,string Path)[] banks=
    {
        ("palette_color","res://materials/palette_color_roughness.tres"),
        ("palette_normal","res://materials/palette_normals.tres"),
        ("grass_macro","res://materials/grass_macro.res"),
        ("meso_mask","res://materials/meso_macro.res")
    };
    private const string CliffUniform="cliff_ambient_normals", CliffPath="res://materials/cliff_ambient_normals.tres";
    private TerrainResourceScope? retained=new();
    private ShaderMaterial? source;
    private Shader? sourceShader;
    private readonly Dictionary<string,Resource> fixedBanks=new(StringComparer.Ordinal);

    internal TerrainSurfaceMaterialTemplate(Shader? authoredShader=null)
    {
        if(OS.GetThreadCallerId()!=OS.GetMainThreadId())
            throw new InvalidOperationException("Terrain material sources must be initialized on the main thread.");
        try
        {
            // Repeated load/duplicate of this .tres used to race native
            // instance-binding GCHandle swaps after an owner-free interval.
            // A native material's dependencies are leaves to the configuration
            // scope, so explicitly retain the original shader and texture
            // wrappers as well as the source material. No texture data copies,
            // generated materials, scene nodes or arbitrary paths enter this lease.
            sourceShader=retained!.Retain(authoredShader??GD.Load<Shader>("res://shaders/terrain_biomes.gdshader")
                ??throw new InvalidOperationException("Missing authored terrain shader."));
            source=retained.Retain(GD.Load<ShaderMaterial>("res://materials/terrain.tres")
                ??throw new InvalidOperationException("Missing authored terrain material."));
            if(source.Shader is not Shader materialShader||materialShader.GetInstanceId()!=sourceShader.GetInstanceId())
                throw new InvalidOperationException("Authored terrain material does not reference the retained source shader.");
            foreach(var (uniform,path) in banks)
            {
                using var value=source.GetShaderParameter(uniform);
                var resource=value.AsGodotObject() as Resource;
                if(resource is null||resource.ResourcePath!=path)
                    resource=GD.Load<Resource>(path);
                if(resource is null)
                    throw new InvalidOperationException("Missing fixed terrain bank: "+path);
                fixedBanks.Add(uniform,retained.Retain(resource));
            }
        }
        catch{Dispose();throw;}
    }

    internal ShaderMaterial CreateMaterial()
    {
        ObjectDisposedException.ThrowIf(source is null,this);
        return (ShaderMaterial)source!.Duplicate();
    }

    // Built-in cliff settings construct their own array before publication.
    // Keep the authored fallback lazy, but retain its exact native wrapper for
    // the rest of the runtime when custom settings or a failed rebuild need it.
    internal Resource GetCliffFallback()
    {
        ObjectDisposedException.ThrowIf(source is null,this);
        if(OS.GetThreadCallerId()!=OS.GetMainThreadId())
            throw new InvalidOperationException("Terrain material sources must be initialized on the main thread.");
        if(!fixedBanks.TryGetValue(CliffUniform,out var resource))
        {
            resource=GD.Load<Resource>(CliffPath)
                ??throw new InvalidOperationException("Missing fixed terrain bank: "+CliffPath);
            fixedBanks.Add(CliffUniform,retained!.Retain(resource));
        }
        return resource;
    }

    internal void BindFixedBanks(ShaderMaterial material,bool includeCliffFallback=true)
    {
        ObjectDisposedException.ThrowIf(source is null,this);
        foreach(var (uniform,resource) in fixedBanks)
            if(uniform!=CliffUniform)material.SetShaderParameter(uniform,resource);
        if(includeCliffFallback)material.SetShaderParameter(CliffUniform,GetCliffFallback());
    }

    // Read-only lifetime evidence. Never hand the mutable template to worlds
    // or to the restart test, which would otherwise mask a missing owner.
    private IEnumerable<Resource> Resources()
    {
        if(source is not null)yield return source;
        if(sourceShader is not null)yield return sourceShader;
        foreach(var (_,resource) in fixedBanks)yield return resource;
    }
    internal int RetainedCount=>retained?.Count??0;
    internal ulong[] ResourceIdentities()=>Resources().Select(resource=>resource.GetInstanceId()).ToArray();
    internal bool HasCliffFallback=>fixedBanks.ContainsKey(CliffUniform);
    internal bool HasNativeOwnership=>RetainedCount==(HasCliffFallback?7:6)&&Resources().All(resource=>
        GodotObject.IsInstanceValid(resource)&&resource.GetReferenceCount()>=2);
    internal (double Seed,double Span) AuthoredState()
    {
        ObjectDisposedException.ThrowIf(source is null,this);
        using var seed=source!.GetShaderParameter("cliff_world_seed");
        using var span=source.GetShaderParameter("chunk_size_metres");
        return (seed.AsDouble(),span.AsDouble());
    }

    public void Dispose()
    {
        var releasing=retained;retained=null;
        try{releasing?.Dispose();}
        finally{fixedBanks.Clear();sourceShader=null;source=null;}
    }
}
