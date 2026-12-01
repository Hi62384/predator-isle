using Godot;
using A = Godot.Collections.Array;
using D = Godot.Collections.Dictionary;

namespace PredatorIsle.Terrain;

public partial class ChunkTerrain
{
    // Called only after worker joins, cave restoration, and sampler/scope release.
    // Materials, meshes, textures, and exported settings can have other owners.
    // Drop this world's generated references without disposing those products or
    // mutating a previously returned collection/snapshot.
    private void ReleaseGeneratedTerrainReferences()
    {
        _terrain_material = null!;
        _swamp_water_material = null!;
        _lod_materials = new D();
        _extension_materials = new();
        _feature_materials = new();
        _cliff_array = null;
        _cliff_uniform_cache = new D();
        _cliff_texture_cache = new A();
        _ground_uniform_cache = new D();
        _settings_snapshot = null!;

        flightMask = middleMask = oceanLand = null;
        flightTexture = middleTexture = oceanLandTexture = null;
        seamMaterial = null;
        oceanCaveColumns = null;
        oceanColumnsToSample.Clear();
        previousEntranceSupports.Clear();
        ringNext = new D();
        authoritySurfaceCut.ReleaseCachedReferences();
        // An interrupted diagnostic tick may leave its source snapshot open.
        previewDiagnosticFrame = null;

        _extension_mesh_tiles = new D();
        _badlands_mesh_tiles = new D();
        _tropical_mesh_tiles = new D();
        _coast_mesh_tiles = new D();
        _mountain_mesh_tiles = new D();
        _swamp_mesh_tiles = new D();
        _jungle_mesh_tiles = new D();
        _forest_mesh_tiles = new D();
        _savanna_mesh_tiles = new D();

        // The scene tree owns these nodes and frees their native resources.
        // These assignments release managed aliases; they do not free nodes.
        _water = null;
        previewSeams = null;
        ringDebugMap = null;
    }
}
