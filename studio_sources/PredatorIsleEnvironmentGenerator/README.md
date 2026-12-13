# Predator Isle — Environmental Prop Studio

A standalone Godot 4.6 environmental-prop workbench. It does **not** edit Predator Isle's terrain, caves, creature generator, or existing game repository.

Working source: **0.9.7 visual repair checkpoint**. See `docs/CHECKPOINT_STATUS.json` for its exact verified coverage and remaining limits. See `docs/RELEASE_0_9_7.md` for the repair summary. Historical performance evidence does not certify this version; current build measurements and limits accompany the release. The curated catalog contains 58 base forms and 174 grouped presets; the advanced registry preserves original IDs. Native Windows launch and performance on your computer still require local verification.

## Open the application

- **Windows build:** when supplied, run the standalone `PredatorIslePropStudio.exe` directly; its game data is embedded. The optional Windows ZIP also includes notices and verification reports. A newly edited source folder is not automatically a newly verified EXE.
- **Source project:** import `project.godot` in Godot 4.6.3 and press **F6/F5** (main scene is `scenes/Main.tscn`). No Blender installation is needed to run this project.
- **Linux command line:** `godot --path /path/to/PredatorIsleEnvironmentGenerator`.

The first import prepares the included original reusable botanical components, foliage atlases and PBR surface maps. The studio uses Compatibility rendering for broad GPU support. Source and texture maps are included. Generated objects are independent reusable meshes, not fixed demonstration scenes.

## Everyday workflow

1. Search or filter **Category**, **Surface / cave biome**, and **Generation method**. The catalogue includes all 20 surface and 16 cave biomes.
2. Choose one of the **curated base forms**, then use the variant selector for related materials, growth conditions and shapes (grouped presets, including bases). Missing external models and unfinished attachment templates are not normal catalog choices. The Advanced / legacy catalog preserves original IDs and optional imports without supplying substitute geometry.
3. Change the seed, size, shape, surface detail, material variation, weathering, damage, quality, or relevant family parameters. Untouched tree controls follow species and seeded age/growth forms; intentional edits pin overrides. Reset defaults removes these pins. Generation runs in a background job; rapid edits keep only the latest queued preview.
4. Drag to orbit, wheel to zoom, middle-drag or Shift-drag to pan, and **Frame** to reset. Textured, clay, and true triangle-edge wireframe views are inspection modes, not destructive material edits.
5. **Save config** stores reconstructable JSON. **Load config** restores the selected definition and its parameters. Unknown parameters remain preserved rather than silently discarded.
6. **Export** produces GLB, Godot scene, geometry-only OBJ, or Godot mesh resource. Studio lights/ground/grid are never included. Godot scenes preserve gameplay metadata and inactive collision proxies. GLB preserves supported standard PBR materials; OBJ intentionally contains geometry only.
7. **Batch variants + 3 LODs** builds low/medium/high meshes for each seed and writes GLBs, configuration JSON, and a batch manifest. This is unavailable for premade models without supplied LOD assets.

Saved files default to Godot's application user-data directory under `exports`; **Open exports folder** opens it. File dialogs can save elsewhere. Cancellation retains the last good preview and cancels queued work; a worker already running finishes safely before shutdown.

## Important content distinction

A **registered definition is not a supplied model**. The exact count and coverage are recorded in the reproducible catalogue reports. Manufactured objects and recognizable anatomical models are intentionally registered as missing until their actual assets are supplied. The source includes original mathematically authored reusable leaf/petal OBJ components, not claims of externally supplied Blender artwork. There are no fake computers, vehicles, skulls, or pagodas made from placeholder primitives.

All authored component provenance is in `assets/hybrid_components/README.md`. Source requirements and missing inputs are tracked in `docs/requirements_matrix.json` and `docs/requirements_checklist.md`.

## Import a Blender / premade model

1. In Blender, apply scale, choose metres, clean material assignments and normals, and export glTF 2.0 **GLB**. Godot uses +Y as up. Retain appropriate UVs, PBR textures and separate optional modules.
2. Open **Asset library** or **Missing assets**, select the definition/dependency, and choose **Assign imported model**. Accepted formats are `.glb`, `.gltf` and static, script-free `.tscn`.
3. Assignments are persisted in `user://asset_assignments.json`. No original source model is modified. External GLB/GLTF imports use the runtime GLTF loader; no editor reimport is required.
4. For a project-portable model, place it in `assets/blender_premade/` and use its `res://` path in `definitions/premade_assets.json` / the definition. For hybrid modules, set `required_components` and the appropriate component path. Preserve recognizable imported anatomy instead of reconstructing it procedurally.
5. Invalid, empty, unsupported or missing assets produce an error. Static `.tscn` imports use a bounded static node/resource allowlist, reject scripts, signal connections and active animation nodes, and inspect nested text dependencies before loading. GLB is recommended for untrusted model sources.

## Portable material export

GLB embeds PBR images and foliage alpha masks. Godot scene/mesh exports clone the resource graph and embed decoded image pixels, so imported PNG textures do not depend on the originating `.godot` cache. Preview clay/wireframe never replaces source materials in exports. The exporter also preserves matching UV transforms across PBR slots and corrects Godot 4.6 normal-map PNG encoding for both supplied materials and imported maps up to 4096 pixels per side. Export has explicit input/output/combined-pixel safety budgets; unsupported oversized inputs fail with an actionable error rather than saving knowingly incorrect normals. Actual 1K, 2K and 4K GLB/GLTF pixel-parity tests and Blender imports pass. Source-independent texture, strict glTF JSON/pixel and actual Blender import regressions are included.

## Add a definition or generator

`definitions/props.json` is a JSON array. Every definition has a stable `prop_id`, display name, category, generation method/family, biome/geology tags, material and collision profiles, placement rules, resource and damage information, LOD profile, and reconstructable generation parameters. `tools/build_catalog.py` regenerates the supplied source-backed registry. Add custom definitions directly only if you are not about to rerun that builder, or extend the builder first.

Reuse an existing family whenever possible. Generators implement:

```gdscript
static func generate(definition: Dictionary, dna: Dictionary) -> Dictionary
```

The returned payload contains pure CPU buffers in `parts` (`vertices`, `normals`, `uvs`, `indices`, optional `colors`, material descriptor), optional component instances (`component_id`, `Transform3D`, optional material), and metadata. **Do not create Nodes or upload GPU resources in worker generation.** `PropGenerator.build_result()` assembles ArrayMeshes, imported components, materials and collision proxies on the main thread.

DNA contains `seed`, `size`, `variation`, `detail`, `material_variation`, `weathering`, `damage`, `quality` (0/1/2) and `params`. Generators apply size themselves. Same definition, generator version and DNA yield reconstructable geometry. Bump `PropDNA.GENERATOR_VERSION` when algorithms change to invalidate old cached results.

## Terrain / cave integration

See `scripts/integration/TerrainPropIntegration.gd`, `ResourceState.gd`, and `scripts/performance/PropInstancing.gd`.

The terrain system supplies world seed, chunk coordinate/size, sampled world positions and normals, weighted biome context, geological context, temperature/humidity/elevation/slope, water and surface material context, underground/cave state and density. The API **does not generate or modify terrain**.

`select_eligible(context)` separates biome decoration eligibility from geological ore-region eligibility. `plan_chunk(context, surface_samples)` returns deterministic cached-variant identifiers, transforms and gameplay state. Border ownership and halo spacing avoid duplicate placement across adjacent chunks. Provide the same world-space samples and halo on both sides. Ceiling/wall attachments align local +Y growth to the supplied surface normal.

`PropInstancing` groups compatible meshes/materials into region-bounded MultiMeshes. `ResourceState` provides harvesting method/tool checks, depletion, serializable persistence and optional regeneration. Promote an instance to an interactive node only near a player or upon interaction; do not make every piece of ground clutter a live physics body. Supplied collision proxies are inactive until promoted. Godot scene LOD assembly uses real geometry-quality variants and visibility ranges.

The game still owns inventory, replication, terrain excavation, weather, water, lava and large-scale cave geometry. World persistence IDs should be derived from the authoritative placement ID, not the workbench's preview ID.

## Caching, performance and safety

- Cache key: complete definition, DNA and generator version. Memory is bounded; disk meshes are stored in `user://mesh_cache` and pruned to a 512 MiB budget. Clear cache never deletes saved configurations or exports.
- Cache data uses object-free Variant deserialization. Invalid cache payloads are discarded and rebuilt.
- Generated assets are reusable variant pools, not thousands of uniquely generated per-frame meshes.
- Material templates/textures are cached and reused; the material cache has a bounded retention count. Sixteen original 256/512-pixel PBR surface sets provide albedo, normal and roughness maps, using portable mesh UVs rather than preview-only triplanar shading.
- UI management of cache waits for queued/running jobs to finish. Stale previews cannot replace a newer selection.

## Tests and evidence

Run headless scripts from the project folder:

```sh
godot --headless --path . --script tests/test_geology.gd
godot --headless --path . --script tests/BotanicalTests.gd
godot --headless --path . --script tests/OrganicTests.gd
godot --headless --path . --script tests/test_integration.gd
godot --headless --path . --script tests/CoreTests.gd
godot --headless --path . --script tests/test_ui_lifecycle.gd
python3 tests/test_catalog.py
```

`reports/` records test results, measured geometry budgets, generation times, cache evidence, round-trip exports and visual evidence. Tests intentionally distinguish **headless application lifecycle**, **actual exported-mesh rendering**, and **native platform execution**. A headless pass alone is not evidence of rendered UI quality or Windows-native execution. Optional Godot graphical visual scripts can be run on a machine with a permitted display; Blender CPU contact sheets inspect actual exported GLBs when a display is unavailable.

`tools/run_guarded.py` is a test/render coordinator for the build environment: two CPU affinity slots, 950 MiB process-group RSS ceiling, timeout and a shared heavy-render lock. It does not ship as part of the Windows app runtime. `tools/render_gallery.py` renders exported GLBs with Blender; it does not invent asset geometry.

## Current status

See `docs/CHECKPOINT_STATUS.json` and the latest reports. This is an engineering workbench and environmental population foundation, not a claim that external premade art, unknown established crystal definitions, every game's production integration, or all native platform tests were supplied. Missing dependencies and unverified acceptance criteria remain explicit.

## Performance and polygon budgets

**Medium · game default** is the ordinary reusable game-asset preset. **High · optional close-up** is for sparse hero assets, not dense vegetation populations. Quality selects actual geometry LODs, not just shader detail. Per-family triangle/material-surface targets appear as warnings; imported content is never silently decimated. The warning is a planning aid, not proof of GPU performance.

The preview now reports **CPU pipeline** timing: the current worker operation (fresh generation or actual memory/disk cache access, validation and cache write) plus scene/resource assembly (hybrid components, materials, meshes, tangents, collision proxies, metadata). It does not reuse a historical generation timer for a cache hit. Queue delay, startup/import, rendered frames and export are excluded. A subsecond asset build is **not** hitch-free per-frame regeneration; build variants asynchronously at loading boundaries and reuse them through the spatial MultiMesh/LOD system.

Choose **Benchmark this computer…** to run a separate headless probe without installing anything else. The report contains the CPU, engine, seeds, triangle counts, fresh full-pipeline elapsed times and separate memory/disk cache results. The default probe uses representative medium-quality props with three seeds. Close other heavy applications for a cleaner measurement. No claims about an “average computer” follow from cloud timings.

Command-line equivalents (the output directory must already exist):

```bat
PredatorIslePropStudio.exe --headless -- --benchmark-performance "%USERPROFILE%\Desktop\prop_performance.json"
```

For a complete catalogue probe, add `--benchmark-all`. This takes longer and records unavailable external assets separately, without substituting geometry. The source-project equivalent is:

```sh
godot --headless --path . -- --benchmark-performance /absolute/path/report.json --benchmark-all
```

Each fresh benchmark case reconstructs the generator, material and component caches and bypasses existing mesh variants. Engine-level imported resources can remain warm within the process; the report states this explicitly. A new dedicated temporary mesh-cache directory is used and only that directory is cleaned. Cache-hit measurements include resource rebuilding. GPU FPS, alpha-card overdraw, shadow cost, active collision cost and target-game integration must still be profiled on the target machine. Collision proxies remain inactive until the game explicitly enables/configures them.

Keep the four `assets/hybrid_components/*.obj.txt` companion files: they preserve the exact authored leaf/petal source in exported standalone builds. Original `.obj` files remain the editable source; custom replacements bypass bundled compaction.
