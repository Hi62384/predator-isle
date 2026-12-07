using Godot;
using System;
using System.Linq;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using PredatorIsle.Terrain;
using A = Godot.Collections.Array;
using D = Godot.Collections.Dictionary;

namespace PredatorIsle.Caves;

/// <summary>Worker-owned cave orchestration. Produces numeric payloads without scene or physics mutation.</summary>
public partial class CaveWorkload : RefCounted
{
    private static readonly double[] EntranceFractions={0.0,.5,1.0};
    private readonly CaveSeepageBasins Basins = new();
    private readonly CaveBiomeFeatures Features = new();
    private readonly CaveBiomeRegions Regions = new();
    private readonly CaveSurfaceBiomes SurfaceBiomes = new();
    private readonly CaveStreamFrontiers Frontiers = new();
    private readonly PortalCaveMesher mesher = new() { SmoothSurface = true };
    private readonly CaveSurfaceContext context = new() { CompactGpuPayload = true };
    private readonly CaveSurfaceCut SurfaceCut = new();
    private readonly TerrainCollision Collision = new();
    public GodotObject builder { get; set; } = null!;
    public CaveNetwork network { get; set; } = null!;
    // The generic boundary also permits comparison against the original field implementation.
    public GodotObject field { get; set; } = null!;
    public Resource configuration { get; set; } = null!;
    public Vector2I bundle_key { get; set; } = new(int.MaxValue, int.MaxValue);
    public A _regions { get; set; } = new();
    public long _seed { get; set; } = 73921;
    public D _water_cache { get; set; } = new();
    public GodotObject _insect_guard { get; set; } = null!;
    public GodotObject _colony { get; set; } = null!;
    public CaveBiomeRegions _biomes { get; set; } = null!;
    public GodotObject? _magma_heat { get; set; }
    public D _last_frontiers { get; set; } = new();
    public A _last_biome_ids { get; set; } = new();
    public bool _last_valid { get; set; } = true;
    private double Number(string name) => configuration.Get(name).AsDouble();
    private bool Enabled(string name) => configuration.Get(name).AsBool();
    private Resource Registry => configuration.Get("biome_regions").As<Resource>();
    private Callable Height => new(builder, builder is TerrainMeshBuilder?"_sample_normal_height":"_get_height");
    private static D Failure(string reason) => new() { ["valid"] = false, ["reason"] = reason };
    private static Variant Get(D d, string name, Variant fallback) => d.ContainsKey(name) ? d[name] : fallback;
    private sealed class Discovery(Vector2I cell,int halo)
    {
        internal readonly Vector2I Cell=cell;
        internal readonly int Halo=halo,Width=halo*2+1;
        internal bool PublishedLocal;
        internal int RegionIndex,ConnectionIndex,EntranceIndex;
        internal readonly A Regions=new(),Edges=new(),Entrances=new();
        // Work may finish center-first, but the canonical graph and field
        // must always be compiled and serialized in the original row order.
        internal readonly D[] OrderedRegions=new D[(halo*2+1)*(halo*2+1)];
        internal Vector2I RowMajorAt(int index)=>Cell+new Vector2I(index%Width-Halo,index/Width-Halo);
        internal int RowMajorSlot(Vector2I key)=>(key.Y-Cell.Y+Halo)*Width+key.X-Cell.X+Halo;
        internal D? Bundle;
        internal Vector2I At(int index)
        {
            // The local region owns the entrance and immediate interior. Make
            // it the first regional product for both canonical discovery and
            // directional forecasts; row-major order used to spend several
            // expensive region builds on remote halo corners first.
            if(index==0)return Cell;
            int remaining=index-1;
            for(int radius=1;radius<=Halo;radius++)
            for(int z=-radius;z<=radius;z++)for(int x=-radius;x<=radius;x++)
            {
                if(Math.Max(Math.Abs(x),Math.Abs(z))!=radius)continue;
                if(remaining--==0)return Cell+new Vector2I(x,z);
            }
            return RowMajorAt(index);
        }
    }
    private Discovery? discovery;
    internal long DiscoveryBytes{get;private set;}
    internal TerrainBiomeNoiseGpu? GpuLattice{get;set;}
    internal CaveComputePipeline? ComputePipeline{get;set;}
    internal int ComputePriority{get;set;}
    // Live stream workers receive the host's finalized, retained snapshot.
    // Offline callers keep their own copy unless they explicitly opt in.
    internal bool ShareImmutableTerrainSettings{get;set;}
    internal bool CaptureGenerationDiagnostics{get;set;}
    internal Action<string>? ConfigurationPhase{get;set;}
    private void ConfigurationCheckpoint(string phase)
    {ConfigurationPhase?.Invoke(phase);CaveJobCancellation.Checkpoint();}
    private bool ownsConfiguredResources,released;
    private TerrainResourceScope? configuredResources;
    internal void CancelDiscovery()
    {network?.CancelPendingRegion();discovery=null;}
    private void ReleaseConfiguredResources()
    {
        CancelDiscovery();
        if(!ownsConfiguredResources)return;ownsConfiguredResources=false;
        // All consumers have joined before this owner is released. Drop the
        // scope's native references while its borrowed managed wrappers and
        // our owned configuration are still valid, then dispose owned objects.
        configuredResources?.Dispose();configuredResources=null;
        foreach(var resource in new GodotObject?[]{field,_magma_heat,_biomes,_colony,_insect_guard,network,builder,configuration})
            if(resource is not null&&GodotObject.IsInstanceValid(resource))resource.Dispose();
    }
    protected override void Dispose(bool disposing)
    {
        try
        {
            // Godot does not deliver NotificationPredelete to RefCounted C#
            // scripts. Joined workers release owned objects here, including
            // when a native worker-pool array still holds the wrapper.
            if(disposing&&!released)
            {
                released=true;ReleaseConfiguredResources();
                Basins.Dispose();Features.Dispose();Regions.Dispose();SurfaceBiomes.Dispose();Frontiers.Dispose();
                mesher.Dispose();context.Dispose();SurfaceCut.Dispose();Collision.Dispose();
            }
        }
        finally{base.Dispose(disposing);}
    }
    public bool configure(Resource terrain_settings, Resource caves, long seed_value, double water)
    {
        CaveJobCancellation.Checkpoint();
        if (caves == null || caves.Call("validation_errors").AsGodotArray().Count > 0) return false;
        ConfigurationCheckpoint("validation");
        ReleaseConfiguredResources();ownsConfiguredResources=true;
        configuredResources=new TerrainResourceScope();
        configuredResources.Retain(terrain_settings);configuredResources.Retain(caves);
        ConfigurationCheckpoint("retain_sources");
        mapSignature=null;_water_cache.Clear();discovery=null;
        configuration = configuredResources.Retain(caves.DuplicateDeep(Resource.DeepDuplicateMode.All)); _seed = seed_value; _regions = new();
        ConfigurationCheckpoint("copy_cave_configuration");
        var nativeBuilder=new TerrainMeshBuilder{settings=ShareImmutableTerrainSettings?terrain_settings:terrain_settings.DuplicateDeep(Resource.DeepDuplicateMode.All),world_seed=seed_value,water_level=water};
        builder=nativeBuilder;ConfigurationCheckpoint("terrain_builder_constructor");
        nativeBuilder._configure_noise();
        ConfigurationCheckpoint("terrain_noise_configuration");
        network = new CaveNetwork(); network.configure(Height, new Callable(builder, "get_water_surface_height"), seed_value, CaveDepthLimit.FromSettings(configuration));
        network.EntrancesPerRegion=Math.Clamp((int)Number("entrances_per_region"),1,24);
        network.BranchDensity=Number("underground_branch_density");
        network.OceanLevel=water;
        network.activity = Number("regional_activity"); network.half_width = Number("main_route_width_metres") * .5; network.headroom = Number("main_route_height_metres");
        network.minimum_roof = Number("minimum_rock_cover_metres"); network.maximum_grade = Number("maximum_route_grade");
        network.chamber_variety = Enabled("chamber_variety"); network.geological_morphology = Enabled("geological_morphology"); network.seepage_density = Number("seepage_density");
        var guard = new CaveInsectEntryGuard(); guard.configure(builder); _insect_guard = guard; network.access_admission = new Callable(guard, "clear_access");
        var colony = new CaveColonyNetwork(); colony.configure(builder, configuration, network); _colony = colony;
        network.region_context = new Callable(_colony, "context"); network.region_decorator = new Callable(_colony, "decorate");
        ConfigurationCheckpoint("network_and_access");
        _biomes = new CaveBiomeRegions(); _biomes.configure(builder, Registry, seed_value); _magma_heat = null;
        foreach (var item in Registry.Get("definitions").AsGodotArray())
        {
            var definition = item.AsGodotObject(); var features = definition.Get("feature_configuration").AsGodotDictionary();
            if (!Registry.Get("enabled").AsBool() || !definition.Get("enabled").AsBool() || definition.Get("biome_id").AsString() != "magma" || definition.Get("spawn_chance_percent").AsDouble() <= 0 || !Get(features, "source_heat", true).AsBool()) continue;
            var heat = new MagmaCaveHeat { geological_intrusions = Get(features, "geological_intrusions", true).AsBool() }; heat.configure(builder); _magma_heat = heat; break;
        }
        _biomes.geometry_provider = Callable.From<D, D>(region => Features.decorate(region, configuration, _seed, Height, _magma_heat));
        network.region_finalizer = new Callable(_biomes, "decorate");
        ConfigurationCheckpoint("biomes_and_heat");
        field = new PortalCaveField { RoundEntrance = true, maximum_depth = CaveDepthLimit.FromSettings(configuration), minimum_roof = Number("minimum_rock_cover_metres") };
        ConfigurationCheckpoint("field_constructor");
        bundle_key = new(int.MaxValue, int.MaxValue); compiledBundleId=-1; unstampedBundle=null; return true;
    }
    public D discover(Vector2I cell)
    {
        CaveJobCancellation.Checkpoint();
        if (network == null) return new();
        var regions = new A(); var edges = new A(); var entrances = new A(); int halo = Registry.Call("discovery_halo").AsInt32();
        for (int z = cell.Y - halo; z <= cell.Y + halo; z++) for (int x = cell.X - halo; x <= cell.X + halo; x++)
        {
            CaveJobCancellation.Checkpoint();
            var data = network.region(new(x,z)); regions.Add(data);
            AppendEntrances(data,entrances);
        }
        for (int z = cell.Y - halo; z <= cell.Y + halo; z++) for (int x = cell.X - halo; x <= cell.X + halo; x++)
            foreach (var offset in new[] { Vector2I.Right, Vector2I.Down })
            {
                var other = new Vector2I(x,z) + offset; if (other.X > cell.X + halo || other.Y > cell.Y + halo) continue;
                edges.AddRange(network.connections(new(x,z),other));
            }
        var bundle = Stamp(new D { ["cell"] = cell, ["regions"] = regions, ["connections"] = edges, ["entrances"] = entrances });
        if (Registry.Get("enabled").AsBool()) bundle["cave_biome_regions"] = Regions.combine(regions, edges, Registry.Get("fallback_biome_id").AsString());
        if (!use_bundle(bundle)) return new D { ["error"] = "Cave bundle exceeds numeric field bounds" };
        bundle["cells"] = new A(field.Get("chunks").AsGodotDictionary().Keys);
        foreach (var item in entrances) { var entrance = item.AsGodotDictionary(); entrance["columns"] = exposed_columns(entrance); }
        return bundle;
    }
    /// <summary>Same ordered graph as discover(), yielding between regional products. Partial results are never a solid-ground proof.</summary>
    internal D BuildLocalMap(Vector2I cell)
    {
        var local = network.region(cell);
        var mouths = new A();
        AppendEntrances(local, mouths);
        foreach (var value in mouths)
        {
            var mouth = value.AsGodotDictionary();
            mouth["columns"] = exposed_columns(mouth);
        }
        return Stamp(new D { ["cell"]=cell, ["regions"]=new A{local}, ["connections"]=new A(),
            ["entrances"]=mouths, ["local_only"]=true });
    }
    internal D BuildProvisionalMap(Vector2I cell, D local)
    {
        // Forecast work must obey the same finite-influence contract as
        // immediate local streaming. A single-owner field may prewarm only
        // mouths whose ENTIRE footprint and every affected owner are known.
        // Near-border mouths wait for the expanded authoritative scope.
        network.ImportCompletedRegion(cell,local);
        var focus=new Vector3I(checked(cell.X*24+12),0,checked(cell.Y*24+12));
        var bundle=BuildAuthoritativeLocalMap(focus,0);
        if(!bundle.ContainsKey("error"))bundle["partial_region"]=true;
        return bundle;
    }
    internal static string StartupMapPath(Vector2I cell) => $"res://data/caves/region_{cell.X}_{cell.Y}.res";
    private string? mapSignature;
    internal string MapSignature() => mapSignature ??= builder is TerrainMeshBuilder native?TerrainWorldIdentity.CaveLayoutSignature(_seed,native.water_level,native.settings,configuration):TerrainWorldIdentity.CaveLayoutSignature(_seed,builder.Get("water_level").AsDouble(),builder.Get("settings").As<Resource>(),configuration);
    internal D? ReadStartupMap(Vector2I cell)
    {
        string path=StartupMapPath(cell);
        if (!ResourceLoader.Exists(path)) return null;
        using var resource=ResourceLoader.Load<Resource>(path,"",ResourceLoader.CacheMode.Ignore);
        if(resource == null || resource.GetMeta("signature","").AsString()!=MapSignature())return null;
        var bytes=resource.GetMeta("map",Array.Empty<byte>()).AsByteArray();
        if(bytes.Length==0||bytes.Length>64*1024*1024||
            !StringComparer.Ordinal.Equals(resource.GetMeta("map_sha256","").AsString(),
                Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes))))return null;
        var raw=GD.BytesToVar(bytes);
        if(raw.VariantType!=Variant.Type.Dictionary)return null;
        var map=raw.AsGodotDictionary();
        if(!map.ContainsKey("cell")||map["cell"].AsVector2I()!=cell||!map.ContainsKey("regions")||
            !map.ContainsKey("entrances")||!map.ContainsKey("connections")||!map.ContainsKey("cells")||
            map.ContainsKey("local_only"))return null;
        map["baked_signature"]=resource.GetMeta("signature");
        return Stamp(map);
    }
    // Startup maps now contain the complete canonical discovery halo.
    // A regional sketch cannot certify entrance geometry or biome weights:
    // neighbouring candidates and cross-region links may change both.
    internal static byte[] StartupMapBytes(D map)
    {
        using var canonical=map.Duplicate();
        canonical.Remove(CaveCompiledFields.BundleId);
        canonical.Remove("baked_signature");
        return GD.VarToBytes(canonical);
    }
    // The baked surface carries the same material channels, frontiers and collision as a streamed portal.
    internal static string EntrancePath(Vector3 mouth) => $"res://data/caves/entrance_{Mathf.RoundToInt(mouth.X)}_{Mathf.RoundToInt(mouth.Z)}.res";
    // Revision 5 preserves exact translated terrain/wall junctions when
    // a collinear canonical rim vertex splits an adjacent wall triangle.
    // Reject cached topology from before that repair.
    internal const int EntranceGeometryRevision=5;
    internal static bool HasCurrentEntranceGeometry(Resource resource)
    {
        var revision=resource.GetMeta("geometry_revision",0);
        return revision.VariantType==Variant.Type.Int&&revision.AsInt64()==EntranceGeometryRevision;
    }
    internal void BakeEntranceGeometry(D map,string signature)
    {
        if(map.ContainsKey("local_only")||!map.ContainsKey("cells"))
            throw new InvalidOperationException("Cannot bake an incomplete discovery halo");
        var scope=map["cell"].AsVector2I();
        foreach(var value in map["entrances"].AsGodotArray())
        {
            var mouth=value.AsGodotDictionary();
            // A single resource path is owned by the entrance's home region.
            // The payload is valid only for that exact canonical halo.
            if(mouth["region"].AsVector2I()!=scope)continue;
            var columns=mouth["columns"].AsGodotDictionary();
            if(columns.Count is 0 or >64) continue;
            var surface=BuildEntranceSurface(map,columns);
            if(!Get(surface,"valid",false).AsBool())continue;
            using var resource=new Resource();
            resource.SetMeta("columns",columns);
            // Preserve the canonical numerical payload rather than relying on
            // ResourceSaver to re-encode every nested Variant and packed array.
            // Its exact byte representation is shared with streamed output.
            byte[] cells=GD.VarToBytes(surface["cells"]);
            resource.SetMeta("cells_bytes",cells);
            resource.SetMeta("cells_sha256",Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(cells)));
            resource.SetMeta(CaveEntranceMaterialEncoding.Metadata,CaveEntranceMaterialEncoding.Current);
            resource.SetMeta("geometry_revision",EntranceGeometryRevision);
            resource.SetMeta("signature",signature);
            resource.SetMeta("scope",scope);
            var point=mouth["point"].AsVector3();
            resource.SetMeta("mouth",point);
            string path=EntrancePath(point);
            if(ResourceSaver.Save(resource,path,ResourceSaver.SaverFlags.Compress)!=Error.Ok)
                throw new InvalidOperationException("Failed to save entrance "+point);
        }
        ClearSurface();
    }
    internal static A? ReadEntranceCells(Resource resource)
    {
        var cells=ReadStoredEntranceCells(resource);
        if(cells is null)return null;
        var version=resource.GetMeta(CaveEntranceMaterialEncoding.Metadata,CaveEntranceMaterialEncoding.Legacy);
        if(version.VariantType!=Variant.Type.Int||version.AsInt64() is <int.MinValue or >int.MaxValue)return null;
        return CaveEntranceMaterialEncoding.TryConvert(cells,version.AsInt32())?cells:null;
    }

    // Raw asset integrity remains independent from runtime material units.
    // Each call decodes a fresh private graph; no shared Resource or caller's
    // existing decoded graph is changed by the subsequent version adapter.
    internal static A? ReadStoredEntranceCells(Resource resource)
    {
        CaveJobCancellation.Checkpoint();
        if(!resource.HasMeta("cells_bytes")||!resource.HasMeta("cells_sha256"))return null;
        var encoded=resource.GetMeta("cells_bytes");
        if(encoded.VariantType!=Variant.Type.PackedByteArray)return null;
        byte[] bytes=encoded.AsByteArray();
        if(bytes.Length==0||bytes.Length>512*1024*1024)return null;
        if(!StringComparer.Ordinal.Equals(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)),
            resource.GetMeta("cells_sha256").AsString()))return null;
        CaveJobCancellation.Checkpoint();
        var decoded=GD.BytesToVar(bytes);
        CaveJobCancellation.Checkpoint();
        if(decoded.VariantType!=Variant.Type.Array)return null;
        var cells=decoded.AsGodotArray();
        if(cells.Count is 0 or >512)return null;
        foreach(var item in cells)
        {
            CaveJobCancellation.Checkpoint();
            if(item.VariantType!=Variant.Type.Dictionary)return null;
            var cell=item.AsGodotDictionary();
            if(!cell.ContainsKey("key")||!cell.ContainsKey("groups")||!cell.ContainsKey("collision_faces"))return null;
        }
        CaveJobCancellation.Checkpoint();
        if(!bytes.AsSpan().SequenceEqual(GD.VarToBytes(cells)))return null;
        CaveJobCancellation.Checkpoint();
        return cells;
    }

    internal static D ReadEntranceCache(D request,Action? afterResourceLoad=null)
    {
        CaveJobCancellation.Checkpoint();
        string reason="no covering mouth";
        var signature=request["signature"].AsString();
        if(signature.Length==0)return new D{["valid"]=false,["reason"]="no canonical bake signature"};
        var scope=request["scope"].AsVector2I();var sourceColumns=request["source_columns"].AsGodotDictionary();
        foreach(var value in request["mouths"].AsGodotArray())
        {
            CaveJobCancellation.Checkpoint();
            var mouth=value.AsGodotDictionary();var point=mouth["point"].AsVector3();string path=EntrancePath(point);
            if(!ResourceLoader.Exists(path)){reason="missing entrance bake";continue;}
            // A bake is an immutable Resource containing numeric metadata, not
            // scene nodes/materials. This mirrors ReadStartupMap's worker-owned
            // CacheMode.Ignore load and releases it on every cancellation path.
            using var resource=ResourceLoader.Load<Resource>(path,"",ResourceLoader.CacheMode.Ignore);
            afterResourceLoad?.Invoke();CaveJobCancellation.Checkpoint();
            if(resource is null||resource.GetMeta("signature","").AsString()!=signature)
            {reason="bake signature mismatch";continue;}
            if(!HasCurrentEntranceGeometry(resource))
            {reason="outdated entrance geometry";continue;}
            if(!resource.HasMeta("scope")||resource.GetMeta("scope").AsVector2I()!=scope)
            {reason="canonical halo scope mismatch";continue;}
            var bakedColumns=resource.GetMeta("columns",new D()).AsGodotDictionary();
            if(!resource.HasMeta("mouth")||resource.GetMeta("mouth").AsVector3()!=point||
                !bakedColumns.RecursiveEqual(mouth["columns"].AsGodotDictionary()))
            {reason="canonical mouth metadata mismatch";continue;}
            var cached=ReadEntranceCells(resource);
            var retained=cached is null?null:CaveOpeningFootprint.CachedCells(cached,bakedColumns,sourceColumns);
            if(retained is null||retained.Count==0){reason="invalid or incomplete baked cells";continue;}
            CaveJobCancellation.Checkpoint();
            return new D{["valid"]=true,["cells"]=retained,["mouth"]=point,["material_columns"]=bakedColumns};
        }
        return new D{["valid"]=false,["reason"]=reason};
    }

    internal D PrepareEntranceSurface(D map,D request,bool append,bool allowBuild)
    {
        entranceOperation="reading and verifying entrance bake";
        try
        {
            long began=System.Diagnostics.Stopwatch.GetTimestamp();
            var result=ReadEntranceCache(request);bool cached=result["valid"].AsBool();
            double cacheMilliseconds=System.Diagnostics.Stopwatch.GetElapsedTime(began).TotalMilliseconds;
            string miss=cached?"":result["reason"].AsString();
            var columns=request["columns"].AsGodotDictionary();
            var sourceColumns=request["source_columns"].AsGodotDictionary();
            if(!cached&&allowBuild){entranceOperation="extracting entrance cells";result=BuildEntranceSurfacePart(map,columns,sourceColumns,true);}
            if(cached)
            {
                // A successful cache read already has a worker-owned terrain
                // snapshot. Sample only the newly owned columns before its
                // geometry is uploaded, just as the fresh extraction does.
                entranceOperation="sampling cached entrance water mask";
                result["owned_columns"]=sourceColumns;
                result["ocean_ground_columns"]=SampleEntranceOceanColumns(sourceColumns);
            }
            result["cache_hit"]=cached;result["cache_miss"]=miss;result["cache_read_ms"]=cacheMilliseconds;
            result["columns"]=columns;
            result["source_columns"]=sourceColumns;
            result["append"]=append;
            if(!cached){result["material_columns"]=sourceColumns;result["mouth"]=request["focus"];}
            CaveJobCancellation.Checkpoint();return result;
        }
        finally {entranceOperation="idle";}
    }
    private volatile string entranceOperation="idle";
    internal string EntranceOperation=>entranceOperation;

    internal D BuildEntranceSurface(D map,D columns)
        =>BuildEntranceSurfacePart(map,columns,new D(),true);

    // Each part retains the entire canonical parent snapshot. Only the cave
    // columns owned by this part are extracted, so interpolation at a part
    // boundary uses exactly the same surface as the serial extraction.
    internal D BuildEntranceSurfacePart(D map,D columns,D owned,bool prepareGround,CaveEntranceParentSnapshot? sharedParents=null)
    {
        bool trace=OS.GetCmdlineUserArgs().Contains("trace");
        ulong started=trace?Time.GetTicksUsec():0;
        A? BuildParents()
        {
        var geometry=new TerrainRingMeshGeometry(new TerrainRingTopology()) { GenerateShapeRefinement=false };
            var records=new A();
            var terrainBuilder=(TerrainMeshBuilder)builder;
            bool standardSurface=true;
            foreach(var raw in columns.Keys)
            {
                CaveJobCancellation.Checkpoint();
                var column=raw.AsVector2I();
                var patch=new TerrainRingLayout.Patch(new Vector3I(column.X,column.Y,0),64,default);
                var data=geometry.Build(terrainBuilder,patch,32,surfaceOnly:true);
                standardSurface &= data.ExtensionData.Length==0 && data.AlienFlow.Length==0 && data.LocalWater.Count==0;
                records.Add(new D{["id"]=column.ToString(),["origin"]=new Vector3(column.X*64,0,column.Y*64),
                    ["span"]=64.0,["resolution"]=32,["arrays"]=data.Arrays,["ground_faces"]=Array.Empty<Vector3>(),
                    ["canonical_surface"]=true,["extension_normalization"]=false});
            }
            return standardSurface?records:null;
        }
            var records=sharedParents is null?BuildParents():sharedParents.GetOrBuild(BuildParents);
            if(records is null)return new D();
            ulong parentReady=trace?Time.GetTicksUsec():0;
            var surface=portal(map,columns,records,owned,prepareGround);
            if(trace)GD.Print($"CAVE_ENTRANCE_PART owned={owned.Count} columns={columns.Count} parent_ms={(parentReady-started)/1000.0:F1} portal_ms={(Time.GetTicksUsec()-parentReady)/1000.0:F1} cells={Get(surface,"cells",new A()).AsGodotArray().Count} valid={Get(surface,"valid",false).AsBool()} reason={Get(surface,"reason","")}");
            return surface;
    }
    public D discover_step(Vector2I cell)=>discover_step(cell,1,0);
    /// <summary>
    /// Build a bounded sequence of graph products on one worker. The caller must
    /// keep this worker between partial results; otherwise its cursor is lost.
    /// The one-step overload remains the exact deterministic reference.
    /// </summary>
    public D discover_step(Vector2I cell,int maxOperations,double maxMilliseconds)
        => DiscoverStep(cell,maxOperations,maxMilliseconds,null);
    internal D DiscoverStep(Vector2I cell,int maxOperations,double maxMilliseconds,System.Collections.Generic.HashSet<Vector2I>? regionsInFlight)
    {
        if(network is null)return new D{["error"]="Cave network is not configured"};
        if(maxOperations<1||maxOperations>16||!double.IsFinite(maxMilliseconds)||
            maxMilliseconds<0||maxMilliseconds>100)
            return new D{["error"]="Invalid bounded cave discovery allowance"};
        if(discovery is null||discovery.Cell!=cell)
        {
            network.CancelPendingRegion();
            discovery=new Discovery(cell,Registry.Call("discovery_halo").AsInt32());
        }
        var cursor=discovery;int total=cursor.Width*cursor.Width;
        ulong began=Time.GetTicksUsec();
        for(int operation=0;operation<maxOperations;operation++)
        {
            CaveJobCancellation.Checkpoint();
            if(operation>0&&(Time.GetTicksUsec()-began)/1000.0>=maxMilliseconds)
                return Pending();
            if (PublishLocalEntrances && !cursor.PublishedLocal)
            {
                cursor.PublishedLocal = true;
                // An independently verified full-halo bake can complete
                // discovery immediately. An uncached single-region sketch
                // must never publish provisional cave meshes or cut terrain.
                var cached=ReadStartupMap(cell);
                if(cached is not null&&use_bundle(cached))
                {
                    DiscoveryBytes=TerrainPayloadMemory.Estimate(cached);
                    discovery=null;
                    return cached;
                }
                // Continue bounded canonical discovery without a speculative
                // local field. The terrain remains intact until publication.
                continue;
            }
            if(cursor.RegionIndex<total)
            {
                var nextRegion=cursor.At(cursor.RegionIndex);
                // Another worker owns this region. Do not start a second,
                // expensive copy just because the coordinator reached it
                // during the same batch. The caller imports the completed
                // product before resuming the canonical cursor.
                if(regionsInFlight is not null && regionsInFlight.Contains(nextRegion) &&
                    !network._regions.ContainsKey(nextRegion))
                {
                    var waiting=Pending();waiting["awaiting_region"]=nextRegion;return waiting;
                }
                double remaining=maxMilliseconds<=0?0:Math.Max(.01,maxMilliseconds-(Time.GetTicksUsec()-began)/1000.0);
                if(!network.TryRegion(nextRegion,remaining,out var region))return Pending();
                cursor.RegionIndex++;
                cursor.OrderedRegions[cursor.RowMajorSlot(nextRegion)]=region;
                continue;
            }
            if(cursor.ConnectionIndex<total)
            {
                if(cursor.ConnectionIndex==0)
                    foreach(var region in cursor.OrderedRegions)
                    {
                        cursor.Regions.Add(region);
                        AppendEntrances(region,cursor.Entrances);
                    }
                var here=cursor.RowMajorAt(cursor.ConnectionIndex++);
                foreach(var offset in new[]{Vector2I.Right,Vector2I.Down})
                {
                    var other=here+offset;
                    if(other.X>cell.X+cursor.Halo||other.Y>cell.Y+cursor.Halo)continue;
                    cursor.Edges.AddRange(network.connections(here,other));
                }
                continue;
            }
            if(cursor.Bundle is null)
            {
                cursor.Bundle=Stamp(new D{["cell"]=cell,["regions"]=cursor.Regions,
                    ["connections"]=cursor.Edges,["entrances"]=cursor.Entrances});
                if(Registry.Get("enabled").AsBool())
                    cursor.Bundle["cave_biome_regions"]=Regions.combine(cursor.Regions,
                        cursor.Edges,Registry.Get("fallback_biome_id").AsString());
                if(!use_bundle(cursor.Bundle))
                {
                    discovery=null;
                    return new D{["error"]="Cave bundle exceeds numeric field bounds"};
                }
                cursor.Bundle["cells"]=new A(field.Get("chunks").AsGodotDictionary().Keys);
                continue;
            }
            if(cursor.EntranceIndex<cursor.Entrances.Count)
            {
                var entry=cursor.Entrances[cursor.EntranceIndex++].AsGodotDictionary();
                entry["columns"]=exposed_columns(entry);
                continue;
            }
            var finished=cursor.Bundle;
            DiscoveryBytes=TerrainPayloadMemory.Estimate(finished);
            discovery=null;return finished;
        }
        return Pending();
        D Pending()=>new(){["discovery_pending"]=true,
            ["regions_ready"]=cursor.RegionIndex,["regions_total"]=total,
            ["connections_ready"]=cursor.ConnectionIndex,
            ["entrances_measured"]=cursor.EntranceIndex,["region_stage"]=network.GenerationStage,
            ["regional_yields"]=network.RegionalSlices};
    }
    internal bool PublishLocalEntrances;
    internal bool IndexLiveMeshes;
    internal CaveCompiledFields? CompiledFields{get;set;}
    private long compiledBundleId=-1;
    private D? unstampedBundle;
    private D Stamp(D bundle)=>CompiledFields?.Stamp(bundle)??bundle;
    public bool use_bundle(D bundle)
    {
        if (field == null || !bundle.ContainsKey("cell") || !bundle.ContainsKey("regions") || !bundle.ContainsKey("connections")) return false;
        long id=CompiledFields is not null&&bundle.TryGetValue(CaveCompiledFields.BundleId,out var stamp)?stamp.AsInt64():-1;
        // An unstamped region coordinate does not identify a compiled field:
        // single-owner, expanded and full-halo maps share that coordinate.
        if(id>=0?compiledBundleId==id:compiledBundleId<0&&ReferenceEquals(unstampedBundle,bundle))return true;
        var regions=bundle["regions"].AsGodotArray();var connections=bundle["connections"].AsGodotArray();
        bool Compile()
        {
            var assignment=Registry.Get("enabled").AsBool()
                ?id>=0&&bundle.TryGetValue("cave_biome_regions",out var combined)
                    ?combined.AsGodotDictionary()
                    :Regions.combine(regions,connections,Registry.Get("fallback_biome_id").AsString())
                :new D();
            if(!Get(assignment,"valid",true).AsBool())return false;
            return field is CaveField native?native.compile(regions,Height,connections,assignment):
                field.Call("compile",regions,Height,connections,assignment).AsBool();
        }
        bool valid=id>=0&&field is CaveField target?CompiledFields!.Use(id,target,Height,Compile):Compile();
        if(!valid){bundle_key=new(int.MaxValue,int.MaxValue);compiledBundleId=-1;unstampedBundle=null;return false;}
        compiledBundleId=id;unstampedBundle=id<0?bundle:null;_regions=regions;bundle_key=bundle["cell"].AsVector2I();_water_cache.Clear();return true;
    }
    internal bool PrepareMembership(D bundle)
    {
        if(!use_bundle(bundle)||field is not CaveField native||CompiledFields is null||
            !bundle.TryGetValue(CaveCompiledFields.BundleId,out var stamp)||stamp.AsInt64()!=compiledBundleId)return false;
        // This worker may still own exactly this bundle after the bounded
        // shared cache evicts it. Restore that immutable geometry without
        // recompiling it, so the main thread can adopt it without blocking.
        return CompiledFields.Use(compiledBundleId,native,Height,()=>true);
    }
    // HUD queries reuse an idle worker's canonical field instead of rebuilding
    // the complete halo and sampling terrain on the main/render thread.
    internal string location_name(D bundle,Vector3 point)
    {
        if(!use_bundle(bundle)||field is not CaveField native)return "";
        bool wasPortal=native is PortalCaveField {include_surface_air:true};
        double oldCover=native.opening_rock_cover;
        if(native is PortalCaveField portal)portal.include_surface_air=false;
        native.opening_rock_cover=0;
        try
        {
            if(native.sample(point)>=0)return "";
            var ids=native.biome_ids_for_cell((Vector3I)(point/64).Floor());
            string best=Registry.Get("fallback_biome_id").AsString();float highest=0;
            for(int offset=0;offset<ids.Count;offset+=4)
            {
                var group=new A();for(int j=offset;j<Math.Min(offset+4,ids.Count);j++)group.Add(ids[j]);
                var weights=native.biome_weights_at(point,group);
                for(int j=0;j<group.Count;j++)if(weights[j]>highest){highest=weights[j];best=group[j].AsString();}
            }
            foreach(var raw in Registry.Get("definitions").AsGodotArray())
            {
                var definition=raw.AsGodotObject();
                if(definition.Get("biome_id").AsString()==best)return definition.Get("display_name").AsString();
            }
            return "Cave";
        }
        finally
        {
            native.opening_rock_cover=oldCover;
            if(native is PortalCaveField restore)restore.include_surface_air=wasPortal;
        }
    }
    private static void AppendEntrances(D region,A output)
    {
        if(!region["valid"].AsBool())return;
        // Surface failures exist independently of whether a walking route
        // can be derived from their walls. Their complete bounds participate
        // in the same terrain/entrance publication transaction.
        foreach(var value in Get(region,"natural_surface_openings",new A()).AsGodotArray())
        {
            var opening=value.AsGodotDictionary().Duplicate();opening["region"]=region["id"];output.Add(opening);
        }
        foreach(var value in region["edges"].AsGodotArray())
        {
            var edge=value.AsGodotDictionary();
            if(!edge["entrance"].AsBool())continue;
            output.Add(new D{["region"]=region["id"],["point"]=edge["points"].AsVector3Array()[0],["access"]=edge});
        }
    }
    // Canonical exposed columns remain serialized exactly as before. Streaming
    // can reduce their conservative reservation without rewriting cave caches.
    internal static D FootprintColumns(D entrance,A regions)=>CaveOpeningFootprint.Columns(entrance,regions);
    public D exposed_columns(D entrance)
    {
        var columns = new D();
        if(Get(entrance,"natural_surface_opening",false).AsBool())
        {
            var bounds=entrance["bounds"].AsAabb();
            int firstX=Mathf.FloorToInt(bounds.Position.X/64),lastX=Mathf.FloorToInt(bounds.End.X/64);
            int firstZ=Mathf.FloorToInt(bounds.Position.Z/64),lastZ=Mathf.FloorToInt(bounds.End.Z/64);
            for(int z=firstZ;z<=lastZ;z++)for(int x=firstX;x<=lastX;x++)columns[new Vector2I(x,z)]=true;
            return columns;
        }
        var edge = entrance["access"].AsGodotDictionary(); var points = edge["points"].AsVector3Array(); double minimum = double.PositiveInfinity;
        double width = edge["half_width"].AsDouble(), room = edge["headroom"].AsDouble();
        var surface=Height;var sampleHeight=CaveHeightSampler.Bind(surface);bool shortCircuit=CaveHeightSampler.CanShortCircuit(surface);var offsets=new[]{-width,0,width};
        for (int i = 0; i < points.Length - 1; i++)
        {
            var a = points[i]; var b = points[i+1]; bool exposed = false;
            foreach (double fraction in EntranceFractions)
            {
                var p = a.Lerp(b, (float)fraction);
                // Exposure is an OR over height-only probes. Once true, later
                // probes cannot change column ownership or the measured floor.
                foreach (double dx in offsets)
                {
                    foreach(double dz in offsets)if(sampleHeight(p.X+dx,p.Z+dz)<p.Y+room+4){exposed=true;if(shortCircuit)break;}
                    if(shortCircuit&&exposed)break;
                }
                if(shortCircuit&&exposed)break;
            }
            if (!exposed) continue;
            minimum = Math.Min(minimum, Math.Min(a.Y,b.Y));
            // Pad the actual tunnel extent by two portal mesh samples. Padding
            // by a whole 64 m column made a small mouth rebuild acres of beach.
            double margin = width + 4;
            int firstX = (int)Math.Floor((Math.Min(a.X,b.X)-margin)/64), lastX = (int)Math.Floor((Math.Max(a.X,b.X)+margin)/64);
            int firstZ = (int)Math.Floor((Math.Min(a.Z,b.Z)-margin)/64), lastZ = (int)Math.Floor((Math.Max(a.Z,b.Z)+margin)/64);
            for (int z = firstZ; z <= lastZ; z++) for (int x = firstX; x <= lastX; x++) columns[new Vector2I(x,z)] = true;
        }
        entrance["minimum_exposed_floor"] = minimum; return columns;
    }
    private void ClearSurface()
    { field.Get("surface_columns").AsGodotDictionary().Clear(); field.Get("surface_limits").AsGodotDictionary().Clear(); field.Set("top_height", default(Callable)); if(field is PortalCaveField portal)portal.CanonicalBoundary=false; }
    public A build(Vector3I key) => build(key, false);
    public A build(Vector3I key, bool capture_frontiers)
    {
        PrepareInterior(capture_frontiers);
        if(field==null)return new();
        return FinishInterior(mesher.build(field,key,2),key,capture_frontiers);
    }
    private void PrepareInterior(bool capture_frontiers)
    {
        if (field != null) { ClearSurface(); field.Set("include_surface_air", false); field.Set("opening_rock_cover", 6.0); }
        _last_frontiers = new(); _last_biome_ids = new(); _last_valid = true;
        mesher.capture_boundary_values=capture_frontiers;mesher.GpuLattice=ComputePipeline is null?GpuLattice:null;mesher.ComputePipeline=ComputePipeline;mesher.ComputePriority=ComputePriority;mesher.CaptureComputeDiagnostics=CaptureGenerationDiagnostics||configuration is SharedCaveSettings {cave_diagnostics_enabled:true};
    }
    private A FinishInterior(A arrays,Vector3I key,bool capture_frontiers)
    {
        if (capture_frontiers) _last_frontiers = Frontiers.BuildCollision(field,key,mesher.boundary_values);
        var bound = SurfaceBiomes.bind(decorated(arrays,key),field,key); _last_biome_ids = bound["ids"].AsGodotArray(); _last_valid = bound["valid"].AsBool();
        return bound["arrays"].AsGodotArray();
    }
    public A decorated(A arrays, Vector3I key)
    {
        if (arrays.Count == 0 || Number("formation_density") <= 0) return arrays;
        var regionId = new Vector2I((int)Math.Floor((double)key.X/24),(int)Math.Floor((double)key.Z/24)); long style = 0;
        foreach (var item in _regions) { var region = item.AsGodotDictionary(); if (region["id"].AsVector2I() == regionId) { style = Get(region,"geology",0).AsInt64(); break; } }
        using var formations = new CaveFormations(); var detail = formations.build(field,key,_seed,(int)style,Number("formation_density"));
        return formations.join(arrays,detail["arrays"].AsGodotArray());
    }
    public D water_cell(Vector3I key)
    {
        if (_water_cache.ContainsKey(key)) return _water_cache[key].AsGodotDictionary();
        var result = field != null ? Basins.water_cell(_regions,field,key) : new D { ["arrays"] = new A(), ["ids"] = new A(), ["rejected"] = new A() };
        if (result["arrays"].AsGodotArray().Count > 0) { if (_water_cache.Count >= 8) _water_cache.Remove(_water_cache.Keys.First()); _water_cache[key] = result; }
        return result;
    }
    public D build_cell(Vector3I key)
    {
        var arrays = build(key,Enabled("seal_stream_frontiers"));return FinishCell(key,arrays);
    }
    internal async Task<D> BuildCellAsync(Vector3I key,CancellationToken token)
    {
        long cellStarted=Stopwatch.GetTimestamp();
        bool capture=Enabled("seal_stream_frontiers");
        bool diagnostics=CaptureGenerationDiagnostics||configuration is SharedCaveSettings {cave_diagnostics_enabled:true};
        D? preparationReport=diagnostics?new D():null;
        await Task.Run(()=>
        {
            using var cancellation=CaveJobCancellation.Enter(token);token.ThrowIfCancellationRequested();
            var measurement=new CaveWorkerMeasurement(diagnostics);
            try{PrepareInterior(capture);}finally{measurement.Write(preparationReport,"cell_setup");}
        },token).ConfigureAwait(false);
        var raw=field is null?new A():await mesher.BuildAsync(field,key,2,token).ConfigureAwait(false);
        return await Task.Run(()=>
        {
            using var cancellation=CaveJobCancellation.Enter(token);token.ThrowIfCancellationRequested();
            var report=mesher.ComputeReport;
            if(preparationReport is not null)foreach(var pair in preparationReport)report[pair.Key]=pair.Value;
            long interiorStarted=Stopwatch.GetTimestamp();var interiorMeasurement=new CaveWorkerMeasurement(diagnostics);
            var arrays=field is null?raw:FinishInterior(raw,key,capture);
            double interiorMilliseconds=Stopwatch.GetElapsedTime(interiorStarted).TotalMilliseconds;
            interiorMeasurement.Write(report,"frontiers_decorations_and_biomes");
            long productStarted=Stopwatch.GetTimestamp();var productMeasurement=new CaveWorkerMeasurement(diagnostics);
            var product=FinishCell(key,arrays);productMeasurement.Write(report,"water_features_and_collision_arrays");
            report["finish_interior_ms"]=interiorMilliseconds;
            report["finish_cell_ms"]=Stopwatch.GetElapsedTime(productStarted).TotalMilliseconds;
            report["total_cell_ms"]=Stopwatch.GetElapsedTime(cellStarted).TotalMilliseconds;
            product["generation"]=report;return product;
        },token).ConfigureAwait(false);
    }
    private D FinishCell(Vector3I key,A arrays)
    {
        var result = new D { ["key"] = key, ["arrays"] = arrays, ["water"] = water_cell(key), ["valid"] = _last_valid };
        // A sea-level cave cell cannot be published until the ocean exclusion
        // has its ground samples. Produce them on this cell's existing worker
        // so publication does not synchronously evaluate 64 terrain heights.
        if(builder is TerrainMeshBuilder terrain && network is not null &&
            double.IsFinite(network.OceanLevel) && (double)key.Y*64<=network.OceanLevel &&
            ((double)key.Y+1)*64>=network.OceanLevel)
        {
            var samples=new float[64];bool valid=true;
            for(int z=0;z<8&&valid;z++)for(int x=0;x<8;x++)
            {
                double h=terrain._get_height(key.X*64.0+x*8+4,key.Z*64.0+z*8+4,false);
                if(!double.IsFinite(h)){valid=false;break;}
                samples[x+z*8]=(float)h;
            }
            if(valid)result["ocean_ground_samples"]=samples;
        }
        if(IndexLiveMeshes&&arrays.Count>0)
        {
            var indexed=CaveRenderIndex.Weld(arrays,out var faces);
            if(!ReferenceEquals(indexed,arrays)){result["arrays"]=indexed;result["collision_faces"]=faces;}
        }
        if (Enabled("seal_stream_frontiers")) result["frontiers"] = _last_frontiers;
        if (_last_biome_ids.Count > 0)
        {
            result["biome_ids"] = _last_biome_ids; var features = Features.build(field,key,_seed,_regions,Registry,result["water"].AsGodotDictionary());
            if (!features["valid"].AsBool()) { result["valid"] = false; result["reason"] = features["reason"]; }
            else if (features["batches"].AsGodotArray().Count > 0) result["features"] = features["batches"];
        }
        return result;
    }
    public D portal(D bundle, D columns, A parents) => portal(bundle,columns,parents,new D(),true);
    public D portal(D bundle, D columns, A parents, D owned_columns) => portal(bundle,columns,parents,owned_columns,true);
    public D portal(D bundle, D columns, A parents, D owned_columns, bool prepare_ground)
    {
        if (!use_bundle(bundle)) return Failure($"Invalid portal bundle (fields={bundle.Count}, regions={Get(bundle,"regions",new A()).AsGodotArray().Count})");
        var extraction = owned_columns.Count == 0 ? columns : owned_columns;
        foreach (var column in extraction.Keys) if (!columns.ContainsKey(column)) return Failure("Owned column outside complete surface mask");
        mesher.capture_boundary_values=false; mesher.GpuLattice=GpuLattice; if (!context.configure(parents,Height)) return Failure("Invalid immutable surface snapshot");
        bool canonical=parents.All(value=>Get(value.AsGodotDictionary(),"canonical_surface",false).AsBool());
        if(field is PortalCaveField portalField)portalField.CanonicalBoundary=canonical;
        field.Set("top_height",new Callable(context,canonical ? nameof(CaveSurfaceContext.grid_height) : nameof(CaveSurfaceContext.height_at))); field.Set("include_surface_air",true); field.Set("opening_rock_cover",0.0);
        bool trace=OS.GetCmdlineUserArgs().Contains("trace");
        ulong meshUsec=0,decorationUsec=0,surfaceUsec=0,biomeUsec=0,frontierUsec=0,groundUsec=0;
        // Every exit releases the snapshot callable; build() restores ordinary underground extraction settings.
        try
        {
            ulong measureStart=trace?Time.GetTicksUsec():0;
            if (!field.Call("measure_surface",extraction).AsBool()) return Failure("Invalid measured surface bounds");
            if(trace)GD.Print($"CAVE_PORTAL_MEASURE ms={(Time.GetTicksUsec()-measureStart)/1000.0:F1} columns={extraction.Count}");
            field.Set("surface_columns",columns.Duplicate());
            var result = new A();
            foreach (var item in extraction.Keys)
            {
                CaveJobCancellation.Checkpoint();
                var column = item.AsVector2I(); var limits = field.Get("surface_limits").AsGodotDictionary()[column].AsVector2();
                for (int y = (int)Math.Floor((double)limits.X/64)-1; y <= (int)Math.Floor((double)limits.Y/64); y++)
                {
                    CaveJobCancellation.Checkpoint();
                    var key = new Vector3I(column.X,y,column.Y);ulong phase=trace?Time.GetTicksUsec():0;
                    var rawArrays=mesher.build(field,key,2);if(trace)meshUsec+=Time.GetTicksUsec()-phase;
                    phase=trace?Time.GetTicksUsec():0;var arrays=decorated(rawArrays,key);if(trace)decorationUsec+=Time.GetTicksUsec()-phase;
                    phase=trace?Time.GetTicksUsec():0;
                    var groups = Enabled("indexed_entry_payload") ? context.surfaces_indexed(arrays,(Vector3)key*64) : context.surfaces(arrays,(Vector3)key*64);
                    if(trace)surfaceUsec+=Time.GetTicksUsec()-phase;
                    if (!groups["valid"].AsBool()) return groups;
                    groups["key"] = key; groups["water"] = water_cell(key); var ids = field.Call("biome_ids_for_cell",key).AsGodotArray();
                    if (ids.Count > 4) return Failure("More than four surface biome overlaps at portal");
                    if (ids.Count > 0)
                    {
                        phase=trace?Time.GetTicksUsec():0;
                        groups["biome_ids"] = ids;
                        var biomeWeights = new System.Collections.Generic.Dictionary<Vector3, Vector4>();
                        foreach (var entry in groups["groups"].AsGodotDictionary().Values) { var group = entry.AsGodotDictionary(); group["arrays"] = SurfaceBiomes.BindWithCache(group["arrays"].AsGodotArray(),field,key,ids,biomeWeights)["arrays"]; }
                        var features = Features.build(field,key,_seed,_regions,Registry,groups["water"].AsGodotDictionary());
                        if (!features["valid"].AsBool()) return Failure(features["reason"].AsString());
                        if (features["batches"].AsGodotArray().Count > 0) groups["features"] = features["batches"];
                        if(trace)biomeUsec+=Time.GetTicksUsec()-phase;
                    }
                    if (Enabled("seal_stream_frontiers"))
                    {
                        phase=trace?Time.GetTicksUsec():0;
                        groups["frontiers"] = Frontiers.BuildCollision(field,key,new A());
                        if(trace)frontierUsec+=Time.GetTicksUsec()-phase;
                    }
                    result.Add(groups);
                }
            }
            var ground = new D();
            ulong groundStart=trace?Time.GetTicksUsec():0;
            if (prepare_ground) foreach (var item in parents)
            {
                var parent = item.AsGodotDictionary(); var original = parent["ground_faces"].AsVector3Array();
                if (original.Length == 0) original = Collision.surface_faces(parent["arrays"].AsGodotArray(),parent["resolution"].AsInt32());
                var cut = SurfaceCut.ground(original,parent["origin"].AsVector3(),columns); ground[parent["id"]] = cut;
                if (!cut["valid"].AsBool()) return Failure("Original ground subtraction failed");
            }
            if(trace){groundUsec=Time.GetTicksUsec()-groundStart;GD.Print($"CAVE_PORTAL_TOTAL mesh_ms={meshUsec/1000.0:F1} decoration_ms={decorationUsec/1000.0:F1} surface_ms={surfaceUsec/1000.0:F1} biome_ms={biomeUsec/1000.0:F1} frontier_ms={frontierUsec/1000.0:F1} ground_ms={groundUsec/1000.0:F1} cells={result.Count} refined={mesher.GeologicalRefinementEvaluations} gpu_samples={mesher.GpuLatticeSamples}");}
            // Prepare the mask heights on this already-admitted worker. Each
            // parallel part owns distinct columns; the main thread can retain
            // the previous mask while it incorporates these exact samples.
            var oceanSamples=SampleEntranceOceanColumns(extraction);
            return new D { ["valid"] = true, ["cells"] = result, ["ground"] = ground, ["columns"] = columns, ["owned_columns"] = extraction,["ocean_ground_columns"]=oceanSamples };
        }
        finally { ClearSurface(); }
    }

    private D SampleEntranceOceanColumns(D columns)
    {
        var samples=new D();
        if(builder is not TerrainMeshBuilder terrain)return samples;
        foreach(var item in columns.Keys)
        {
            CaveJobCancellation.Checkpoint();
            var column=item.AsVector2I();var heights=new float[64];bool valid=true;
            for(int z=0;z<8&&valid;z++)for(int x=0;x<8;x++)
            {
                double height=terrain._get_height(column.X*64.0+x*8+4,column.Y*64.0+z*8+4,false);
                if(!double.IsFinite(height)){valid=false;break;}
                heights[x+z*8]=(float)height;
            }
            if(valid)samples[column]=heights;
        }
        return samples;
    }
}
