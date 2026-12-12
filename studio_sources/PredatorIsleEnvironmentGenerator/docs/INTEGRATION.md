# Terrain, resources and instance integration

The generator never builds or alters terrain/cave geometry. `TerrainPropIntegration` accepts world context and **caller-owned sampled surfaces**. It returns reconstructable placement records; a caller resolves cached meshes using `prop_id` and `dna`.

## Data and availability

- `definitions/props.json`: 870 selectable definitions, presets and cross-cutting harvest aliases. This is not 870 distinct handcrafted models or a claim of botanically exact species fidelity.
- `definitions/biomes.json`: all 20 surface and 16 cave definitions, with explicit `prop_ids` and inverse prop `biome_tags`.
- `definitions/resources.json`: 28 requested mineral resources plus Erythra, Prismatic, peat and silt; independent host/mineral/hardness/formation information.
- `definitions/geology.json`: example region profiles, deliberately separate from environmental biome rules.
- `definitions/premade_assets.json`: 174 unique required external assets. They are **missing**, not modeled substitutes. Import/assign real `.glb`, `.gltf` or `.tscn` content through the app.
- Original reusable foliage/petal components under `assets/hybrid_components` are present, explicitly authored for this project rather than falsely attributed to Blender or supplied game assets.

`select_eligible(context)` excludes missing models/components by default. `include_missing_assets: true` is an inspection-only option; it does not authorize exporting substitutes. `reload_asset_assignments()` refreshes an adapter after new user asset assignments. Premade and hybrid resolution stays in `PremadeAssetRegistry`.

The default adapter also restricts placement to the 184 retained grouped presets
in the curated catalog. All original IDs remain in `by_id` for exact configuration
compatibility, but removed/unfinished forms cannot reappear in normal scatter.
`include_legacy_catalog: true` explicitly opts into the original registry for
inspection or compatibility. This is independent of the missing-assets flag.
A caller-supplied catalog is used as supplied and is not implicitly pruned.

## Public terrain API

```gdscript
const Adapter = preload("res://scripts/integration/TerrainPropIntegration.gd")
var adapter = Adapter.new()
var context = {
    "world_seed": 785,
    "chunk_coordinate": [0, 0, 0],
    "chunk_size": [32, 32, 32],
    "biome_weights": {"surface_forest": 0.7, "surface_grass": 0.3},
    "geological_region": {
        "region_id": "copper_ridge_01",
        "tags": ["hydrothermal"],
        "host_rocks": ["granite", "quartz"],
        "resource_weights": {"copper": 0.2, "quartz": 0.15}
    },
    "temperature": 18.0,
    "humidity": 0.7,
    "elevation": 120.0,
    "slope": 12.0,
    "water_proximity": 40.0,
    "water_depth": 0.0,
    "surface_material_type": "soil",
    "underground": false,
    "placement_density_context": {"density_multiplier": 0.75},
    "exclusion_zones": [{"center": [10, 120, 10], "radius": 3.0}]
}
# Supply samples AND a halo at least adapter.required_halo_spacing(context).
# Sample positions are world coordinates; no heightmap/voxel representation is required.
var samples = [
    {"position": Vector3(4, 120, 8), "normal": Vector3.UP, "attachment": "floor"},
    {"position": Vector3(12, 121, 8), "normal": Vector3.UP, "attachment": "floor"}
]
var placements = adapter.plan_chunk(context, samples)
for placement in placements:
    # Use your cached generation pipeline to resolve placement.prop_id + placement.dna.
    print(placement.world_persistence_id, placement.transform)
```

All environmental inputs can be overridden per sample, including `biome_weights`, `geological_region`, temperature, humidity, elevation, slope, light, water proximity/depth, material, density and site tags. A sample can use `attachment: "ceiling"`, `"wall"`, `"water"` or `"prop"`; supply the **outward attachment normal** into the free space. Ceiling-hanging props grow into the room along that normal. Explicit slope is in degrees; absent slope is inferred from ground normal, or zero relative slope for explicitly attached wall/ceiling surfaces.

Cave context uses `underground: true` and `cave_biome: "cave_fungal"` (or a cave `biome_weights` blend). Manufactured objects additionally require `site_tags: ["human_presence"]`. Exclusion zones accept center/radius spheres or world-space min/max boxes. Definitions may require surface-material or exclusion tags.

### Determinism contract

- Placement seeds derive from fixed world seed, surface ID and millimeter-quantized world coordinates—not sample order or chunk coordinate.
- Use stable, globally consistent surface sample locations. Distinct stacked cave surfaces should provide distinct `surface_id` strings.
- Ownership uses half-open X/Z chunk boundaries. Set `chunk_3d: true` for X/Y/Z cave chunks. Negative coordinates use floor division.
- Include neighbor surface samples in a halo at least the maximum possible spacing. The adapter performs order-independent local-priority suppression using spatial buckets, then returns only the current chunk's owned placements.
- At biome/geology boundaries, shared halo samples must carry the same per-sample environment in both chunks. Different information cannot produce identical cross-border decisions.
- No resource is unlocked by a biome alone. An ore requires its explicit `resource_weights` or `resources` declaration; `GeologicalDistribution.region_from_profile` is an explicit opt-in helper, not an automatic biome-to-ore conversion.

A placement contains a transform, generation/placement seeds, variant-pool index, cache key, reconstructable DNA, material tint/coatings, source method, collision profile, LOD profile, persistent resource state and lightweight interaction metadata. `instantiate_plan(plan, resolver)` is an optional callback adapter; a missing renderer remains an error/null result.

## Resource state

```gdscript
const State = preload("res://scripts/integration/ResourceState.gd")
var state = State.create(definition, seed, persistent_world_id)
var action = State.apply_harvest(state, 10.0, "mining", 2.0, world_time)
if action.ok:
    state = action.state
    # Deliver action.yield_amount through the game's existing inventory authority.
    # Resolve a PREPARED cached damage variant using action.visual_damage.
var saved_json = State.serialize(state)
var restored = State.restore(saved_json)
```

Harvest actions reject wrong methods, insufficient tool power, invalid amounts and repeated depletion. They return new snapshots rather than mutating the supplied state. State includes condition, damage stage, remaining/max amounts, depletion, persistent removal and revision. Explicit renewal rules are processed by `regenerate`; mineral nodes do not regenerate. No inventory, crafting, terrain excavation or multiplayer authority is implemented here. The game must authoritatively validate and replicate state, using `world_persistence_id` and `revision`.

## Spatial batching and promotion

`PropInstancing.build_batches(parent, placements, cached_meshes, region_size)` builds separate `MultiMeshInstance3D` batches by spatial region, mesh/cache identity and compatible material. It never fills a missing mesh with a primitive. Color variation is per instance. Supply prebuilt high/medium/low meshes as `cached_meshes[placement.mesh_cache_key] = {"mesh": high_mesh, "lod_meshes": {0: low_mesh, 1: medium_mesh, 2: high_mesh}}`. Call `update_lod(camera.global_position)` after camera movement (or at a modest update interval). It **swaps each region batch's actual `MultiMesh.mesh`**, sets `visible_instance_count` to zero past its configured cull distance, and restores visibility/mesh detail when approached. It uses the distance to region bounds rather than just its origin. No generation, resource upload, per-instance traversal or material reconstruction happens in this update. Triangle counts are cached when batches are built. Missing LODs use the closest supplied level and are reported as fallback batches, never falsely reported as three levels.

Call `promote(id, parent)` when approaching/interacting to hide one batched instance, create its rendered interactive node and activate collision/state. `demote` returns an intact instance to its batch. `update_proximity` provides hysteresis. `harvest` requires promotion, updates persistent state and removes depleted props. `replace_promoted_mesh` accepts a prepared damaged mesh; the caller owns generation/caching of those variants. Import saved state **before** building batches. `export_persistence`/`import_persistence` cover local state transfer, not network synchronization. Imports validate every state before committing, reject malformed numeric/collection types and preserve the last-good state on failure.

Scene-tree changes, mesh uploads and promotion belong on the main thread. Eligibility/planning is data work and can be scheduled off-thread once catalogs are loaded; do not share a mutable adapter or scene nodes between threads.

## Verification

Run `python tests/test_catalog.py` for exact source registration/schema/inverse-biome checks, and Godot `--headless --path . --script res://tests/test_integration.gd` for actual API resource/planning/instancing checks. Tests deliberately distinguish registration from imported-asset availability and rendered visual quality. Broader generator/render tests are separate.

## Dense-world benchmark and graphical fixture

The 0.9.6 runnable distribution intentionally omits previously generated dense
benchmark scenes: they duplicate meshes/textures and can contain outdated art.
Recreate a current fixture from the included script with
`godot --headless --path . --script res://tests/dense_scene_benchmark.gd`.
This optional stress test is not needed to run the workbench or generate props.

`tests/dense_scene_benchmark.gd` constructs 10,000 grass, 2,000 stones and 500 shrubs from four reusable seed variants per type, each generated through the actual core at low/medium/high quality. It measures variant-pool generation/build/cache time, warm and disk-cache hits, actual triangle budgets, mesh-buffer estimates, actual MultiMesh buffer bytes, region construction, runtime cached LOD/culling, 50 promotions, harvesting/depletion/demotion and persistent reconstruction. The external guarded-run receipt separately measures process RSS.

The output `reports/dense_scene_benchmark.json` is a **headless CPU/data benchmark, not GPU FPS or draw throughput**. The exported `scenes/DenseSceneBenchmark.tscn` (or binary `.scn` if needed to stay below 20 MiB) is a real graphical scene for a device-specific rendering test. Open it and press F6: Space pauses the orbit and the mouse wheel approaches/retreats. Its controller rebinds saved cached LOD resources via `attach_existing_batches`; it never regenerates props. The flat preview ground is a viewing aid, not a generated terrain asset.

### Headless buffer verification and final measured scope

The final dense run passed 13,879 checks. It measured 12,500 props in 108 spatial batches, with 36 actual generated LOD meshes (12 seed variants). The 0.9.3 rerun measured pool generation/build/cache at about 608 ms, batching about 389 ms, and runtime LOD updates about 0.80–1.27 ms in this environment. These are CPU timings, not frame-rate promises. The external guard measured roughly 381 MB peak RSS.

The manager keeps packed CPU instance buffers and validates equality with the actual `MultiMesh.buffer` resource property. It serializes those buffers in scene metadata and restores/uploads them when a saved scene is attached. This is necessary because a headless engine may retain CPU buffer caches while its transform getters/drawing operations return dummy results. The benchmark explicitly identifies `DisplayServer.get_name() == "headless"`; GPU transform readback and rendering are not claimed. The buffer layout follows the [official RenderingServer specification](https://docs.godotengine.org/en/stable/classes/class_renderingserver.html#class-renderingserver-method-multimesh-set-buffer).

The final fixture roundtrip retains all 12,500 transforms/colors (800,000 packed bytes) and all 108 batches. Ten depleted objects remain zero-scale in both authoritative submission buffers and actual serialized MultiMesh resource buffers. Earlier failed diagnostic reports are preserved with their headless-readback diagnosis; they are superseded by the final passing report, not omitted.

For offline visual inspection, `reports/dense_scene_visual_glb/dense_pooled_patch.glb` contains a clearly labeled 277-prop subset (129,168 real low-LOD triangles). It is not the full 12,500-instance test and should not be presented as GPU performance evidence.
