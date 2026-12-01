using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Reflection;
using PredatorIsle.Terrain;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

/// <summary>Diagnostic ownership control for the fixed saved preset graph across sequential owners.</summary>
internal static class CaveSavedConfigurationChecks
{
    internal static readonly string[] RootPaths={
        "res://config/world/terrain_settings.tres",
        "res://config/caves/cave_settings.tres",
        "res://config/rendering/cliff_normals.tres",
        "res://config/rendering/ground_materials.tres",
        "res://config/world/terrain_rings.tres"};

    // Test-only. This is neither a process-wide runtime cache nor a new load
    // mode: it holds exactly the existing cached roots and their storage graph.
    // The cliff-normal graph includes its fixed saved textures.
    internal sealed class Anchor : IDisposable
    {
        private readonly TerrainResourceScope scope=new();
        internal readonly Dictionary<string,Resource> Roots=new(StringComparer.Ordinal);
        private bool disposed;
        internal int Count=>scope.Count;
        // Inspect the actual retained objects. Some native image properties
        // materialize a fresh view on each getter; a second graph walk would
        // inspect those new views rather than this owner's references.
        internal Dictionary<ulong,Resource> RetainedResources()
        {
            var retained=(List<Resource>)typeof(TerrainResourceScope).GetField("managed",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(scope)!;
            return retained.ToDictionary(resource=>resource.GetInstanceId());
        }
        internal Anchor()
        {
            try
            {
                foreach(string path in RootPaths)
                    Roots.Add(path,scope.Retain(GD.Load<Resource>(path)??
                        throw new InvalidOperationException("Saved configuration is missing: "+path)));
            }
            catch{Dispose();throw;}
        }
        internal D Evidence=>new(){["enabled"]=true,["fixed_roots"]=Roots.Count,["retained_resources"]=Count,
            ["scope"]="Test-only managed/native references across the unchanged repair phases. Includes saved configuration child resources and fixed textures; does not retain worlds, clones, generated meshes or dynamic asset paths."};
        public void Dispose()
        {
            if(disposed)return;disposed=true;
            scope.Dispose();Roots.Clear();
        }
    }

    internal static Anchor? RetainIfRequested()
    {
        if(Array.IndexOf(OS.GetCmdlineUserArgs(),"cave-retain-saved-sources")<0)return null;
        var anchor=new Anchor();
        Console.WriteLine($"CAVE_SAVED_SOURCES retained roots={anchor.Roots.Count} resources={anchor.Count}");
        Console.Out.Flush();
        return anchor;
    }

    internal static D Run(Action<bool,string> require)
    {
        using var anchor=new Anchor();
        var roots=new Dictionary<string,Resource>(anchor.Roots,StringComparer.Ordinal);
        var graph=anchor.RetainedResources();
        int retained=anchor.Count;
        require(roots.Count==5&&retained==graph.Count&&retained>20,
            "The saved-source control did not retain exactly its fixed roots and recursive storage graph");
        byte[] baseline=Snapshot(roots,graph);
        int textureCount=graph.Values.Count(value=>value is Texture2D or TextureLayered);
        require(textureCount>0,"The actual saved cliff-normal texture children were omitted from ownership coverage");
        NativeReferences(graph,require);
        const int cycles=8;
        for(int cycle=0;cycle<cycles;cycle++)
        {
            CreateAndReleaseOwner(roots,require);
            // Deliberate test-only collection in the interval with no live
            // terrain owner. Production paths receive no collection policy.
            GC.Collect();GC.WaitForPendingFinalizers();GC.Collect();
            foreach(var pair in roots)
            {
                var loaded=GD.Load<Resource>(pair.Key);
                require(loaded.GetInstanceId()==pair.Value.GetInstanceId(),
                    "A fixed saved source changed native identity across sequential owners: "+pair.Key);
            }
            require(anchor.Count==retained&&anchor.RetainedResources().Keys.Order().SequenceEqual(graph.Keys.Order()),
                "Repeated terrain construction grew or replaced the fixed saved-source graph");
            NativeReferences(graph,require);
            require(baseline.AsSpan().SequenceEqual(Snapshot(roots,graph)),
                "Sequential owner release or collection changed exact saved configuration storage bytes");
        }
        var terrain=(TerrainConfiguration)roots[RootPaths[0]];
        double savedHill=terrain.grass_hill_height;
        using(var clone=(TerrainConfiguration)terrain.DuplicateDeep(Resource.DeepDuplicateMode.All))
        using(var cloneScope=new TerrainResourceScope())
        {
            cloneScope.Retain(clone);
            require(clone.GetInstanceId()!=terrain.GetInstanceId()&&clone.forest.GetInstanceId()!=terrain.forest.GetInstanceId(),
                "Saved-source anchoring changed independent deep-clone identity");
            clone.grass_hill_height=savedHill+13.25;
            clone.forest.Set("ruggedness",.8125);
            require(terrain.grass_hill_height==savedHill&&baseline.AsSpan().SequenceEqual(Snapshot(roots,graph)),
                "An independent snapshot mutation changed the anchored source graph");
            require(anchor.Count==retained,"A private worker snapshot entered the fixed saved-source anchor");
        }
        anchor.Dispose();anchor.Dispose();
        require(anchor.Count==0&&anchor.Roots.Count==0,
            "The temporary diagnostic anchor retained its containers after release");
        foreach(var resource in graph.Values)
            require(GodotObject.IsInstanceValid(resource),"Diagnostic anchor release disposed a borrowed saved resource");
        require(baseline.AsSpan().SequenceEqual(Snapshot(roots,graph)),
            "Releasing the diagnostic anchor changed borrowed saved configuration bytes");
        return new D{["fixed_roots"]=roots.Count,["retained_resources"]=retained,["fixed_texture_resources"]=textureCount,
            ["sequential_owner_cycles"]=cycles,["minimum_native_references_while_anchored"]=2,
            ["exact_storage_bytes_preserved"]=true,["image_storage_views_compared_by_content"]=true,["clone_independence"]=true,["bounded_count"]=true,
            ["borrowed_resources_valid_after_release"]=true,
            ["scope"]="Actual detached ChunkTerrain constructors/default loads and release across zero-world intervals, test-only collections, exact storage projection including packed arrays/dictionaries, and independent deep snapshots. Temporary anchor, not production crash-fix proof."};
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void CreateAndReleaseOwner(Dictionary<string,Resource> roots,Action<bool,string> require)
    {
        using var terrain=new ChunkTerrain();
        try
        {
            require(terrain.settings.GetInstanceId()==roots[RootPaths[0]].GetInstanceId()&&
                terrain.cave_settings.GetInstanceId()==roots[RootPaths[1]].GetInstanceId()&&
                terrain.cliff_normal_settings!.GetInstanceId()==roots[RootPaths[2]].GetInstanceId()&&
                terrain.ground_material_settings!.GetInstanceId()==roots[RootPaths[3]].GetInstanceId()&&
                terrain.ring_settings.GetInstanceId()==roots[RootPaths[4]].GetInstanceId(),
                "A real terrain constructor did not reuse its unchanged saved default roots");
        }
        finally{terrain.Free();}
        require(!GodotObject.IsInstanceValid(terrain),"A released detached terrain owner remained native-live");
    }

    private static void NativeReferences(Dictionary<ulong,Resource> graph,Action<bool,string> require)
    {
        foreach(var resource in graph.Values)
            require(GodotObject.IsInstanceValid(resource)&&resource.GetReferenceCount()>=2,
                "A saved configuration resource lost its extra native reference: "+resource.GetType().Name);
    }

    private static byte[] Snapshot(Dictionary<string,Resource> roots,Dictionary<ulong,Resource> graph)
    {
        // Resource edges become stable native IDs; every object's actual
        // storage properties are captured separately. Numeric, packed, string,
        // array and dictionary values retain their exact Variant encoding.
        Variant Project(Variant value)
        {
            if(value.VariantType==Variant.Type.Object)
            {
                if(value.AsGodotObject() is Image image)
                {
                    // ImageTexture's storage getter may return an image view.
                    // Compare every pixel and its format/dimensions, not the
                    // incidental ID allocated for that getter result.
                    using var pixels=new D{["image_width"]=image.GetWidth(),["image_height"]=image.GetHeight(),
                        ["image_format"]=(int)image.GetFormat(),["image_mipmaps"]=image.HasMipmaps(),["image_data"]=image.GetData()};
                    return Variant.From(pixels);
                }
                return value.AsGodotObject() is {} instance?(long)instance.GetInstanceId():default;
            }
            if(value.VariantType==Variant.Type.Array)
            {
                using var from=value.AsGodotArray();using var to=new A();
                foreach(var item in from)to.Add(Project(item));return Variant.From(to);
            }
            if(value.VariantType==Variant.Type.Dictionary)
            {
                using var from=value.AsGodotDictionary();using var to=new D();
                foreach(var key in from.Keys)to[key]=Project(from[key]);return Variant.From(to);
            }
            return value;
        }
        using var projection=new D();using var rootRows=new D();using var rows=new A();
        foreach(var pair in roots)rootRows[pair.Key]=(long)pair.Value.GetInstanceId();
        foreach(var pair in graph.OrderBy(value=>value.Key))
        {
            using var row=new D();using var values=new D();using A properties=(A)pair.Value.GetPropertyList();
            foreach(var raw in properties)
            {
                using var property=raw.AsGodotDictionary();
                if((property["usage"].AsInt64()&(long)PropertyUsageFlags.Storage)==0)continue;
                string name=property["name"].AsString();if(name=="script")continue;
                using var value=pair.Value.Get(name);values[name]=Project(value);
            }
            row["instance"]=(long)pair.Key;row["type"]=pair.Value.GetType().FullName??"";row["storage"]=values;rows.Add(row);
        }
        projection["roots"]=rootRows;projection["resources"]=rows;return GD.VarToBytes(projection);
    }
}
