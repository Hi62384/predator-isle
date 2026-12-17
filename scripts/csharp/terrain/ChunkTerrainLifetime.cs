using Godot;
using System.Collections.Generic;
using A = Godot.Collections.Array;
using D = Godot.Collections.Dictionary;

namespace PredatorIsle.Terrain;

public partial class ChunkTerrain
{
    // Called only after cave rollback and every terrain/cave native query joins.
    // Release body references, not shared Shape3D wrappers: a previously
    // borrowed numerical product or resource remains valid after scene stop.
    private void ReleaseLiveTerrainCollision()
    {
        var seen=new HashSet<ulong>();
        void Release(MeshInstance3D? node)
        {
            if(node is null||!GodotObject.IsInstanceValid(node)||!seen.Add(node.GetInstanceId()))return;
            _collision.release(node);
            TerrainCollision.DetachFlightGround(node);
        }
        foreach(var collection in new[]{_active_chunks,_staged})
        {
            using var values=(A)collection.Values;
            for(int i=0;i<values.Count;i++)
            {
                using var value=values[i];Release(value.As<MeshInstance3D>());
            }
        }
        foreach(var node in _chunk_pool)Release(node);
    }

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

        flightMask = middleMask = oceanLand = oceanLookup = null;
        flightTexture = middleTexture = oceanLandTexture = oceanLookupTexture = null;
        seamMaterial = null;
        oceanCaveSamples.Clear();
        oceanPublishedCells.Clear();
        oceanCaveSlots.Clear();LastCaveOceanTilesWritten=0;
        // Pending requests may have been borrowed by a diagnostic reader.
        // Replace the holder rather than modifying that immutable request.
        oceanCavePending=new D();oceanCavePendingReady=false;oceanCaveNeedsRefresh=false;
        oceanReconcileColumns.Clear();oceanMaskMaterialId=0;oceanMaskLookupSize=0;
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
        oceanBaseMaterial=oceanRefractedMaterial=oceanFarMaterial=null;
        oceanShoreRenderer=null;oceanShorePlan=null;oceanShoreNextScan=0;oceanShoreLastFocus=Vector2.Inf;
        oceanShoreField=null;oceanShoreImage=null;oceanShoreTexture=null;
        waveDepthTexture=null;
        oceanShoreFieldNextScan=oceanShoreFieldLastScan=0;oceanShoreFieldBound=oceanShoreConstraintBound=false;
        if(oceanPresentationTime>0&&DisplayServer.GetName()!="headless"&&!authority_only)
            RenderingServer.GlobalShaderParameterSet("predator_ocean_time",-1f);
        oceanPresentationTime=oceanShoreFieldPreviousTime=0;
        previewSeams = null;
        ringDebugMap = null;
    }
}
