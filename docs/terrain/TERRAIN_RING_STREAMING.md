# Terrain ring implementation

The main scene now explicitly selects `nested_rings = true`. The retained quadtree
implementation remains available by disabling this property on the Terrain node.
Both paths use the native C# world generators. No Hoogie code or textures are used.

## Configuration

Edit `config/world/terrain_rings.tres`, then restart the scene. The default is
Medium: 32 m fine patches, 1 m nearby visual spacing, four nested scales,
a 23,328 m configured render distance, up to four terrain/cave workers shared
with the main controller, 1.5 ms upload budget and a 128 MiB numerical LRU cache. The controller's existing `worker_count`
remains an upper limit; a profile cannot silently increase that limit.

Select a profile and click **Apply selected profile** in the resource Inspector.
`TerrainRingSettings.apply_profile(0..3)` also fills Low, Medium, High and Ultra
settings from C#. A launch argument such as `-- terrain-profile=low` applies the selected
profile to a private copy, leaving the saved resource unchanged. Low selects
2 m visual spacing, a shorter outer coverage distance and conservative budgets;
Ultra selects 0.5 m visual spacing and a longer distance. Visual spacing, render
distance, shader quality, worker allowance, upload time and cache memory can also
be edited separately. The four production tile sizes are fixed. The saved
resource uses automatic numerical backend selection. An optional grassland generator uses a fragment
shader and numerical readback in Compatibility; it does not require compute
shaders. See [GPU terrain generation](GPU_TERRAIN_GENERATION.md) for its scope,
backend controls and performance limits.

Worker allowance and upload limits follow the configured profile. Generation
does not stop merely because rendering is slow. Distant visual detail bands use
anchor-relative distance and a deadband; a retained anchor keeps its bands stable. Low shader quality reduces
medium cliff-normal work and distant microtexture sampling; the higher profiles
extend material detail distance. The current terrain shader has been exercised by
rendered CPU and shared-grid startup checks; this does not certify every scenic outcome.

## Geometry and publication

| Ring | Tile width | Base resident window | Recenter trigger |
| --- | ---: | --- | --- |
| 1 | 32 m | 5×5 | Two tile steps from its anchor |
| 2 | 160 m | 5×5 | Two tile steps from its anchor |
| 3 | 800 m | 5×5 | Two tile steps from its anchor |
| 4 | 4,000 m | 5×5 minimum, extended to render distance | Two tile steps from its anchor |

Each anchor changes independently only at the third layer (outer border of the
5×5 window); ordinary movement within its center and second layer does not
schedule generation. Distant tiles never exceed 4 km. Their square coverage
includes a margin for anchor hysteresis. Negative coordinates use floor
division, not truncation. Fully covered coarse owners are omitted, while
partially covered owners use a 25-bit mask. Requested and committed cuts are
separate; unchanged products remain resident across replacements.

Explicit fifth-boundary knots, uniform aligned coarse subdivisions and
coarse-to-fine edge stitching prevent cracks without giant skirts. Fine edges
follow coarse polylines and normals. Spatial stitching is implemented; temporal
animation of entire LOD replacements is not. Distant normals/curvature derive
from the emitted nonuniform mesh rather than additional canonical probes.

The scheduler retains unchanged source patches, reuses worker-local generators,
cancels obsolete work and caches canonical arrays and fixed collision data.
Final stitching and water preparation run on a worker. Immutable product identities
and finalized coarse-edge dependencies replace whole-mesh hashing. Unchanged cuts
reuse their numerical products and uploaded meshes, including material/water/collision
invalidation through the source product identity. Uploads are spread across frames.
During movement, complete local overlap/boundary closures can replace nearby owners
while distant owners remain published. Equal area, exact coverage, non-overlap and
5:1 edge guards remain required. Teleports retain the full destination/cave gate.
Worker or upload failure retains the committed cut and exposes an error.

Far terrain uses footprint-sized height filtering with continuous protection for
shorelines, peaks, valleys and sharp escarpments. Cave entrance support always
requests fine coverage. Local refinement splits only affected child ownership
cells, balances shared edges to at most one five-to-one level and rejects plans
exceeding 4096 patches. Topology, height-filter and source
caches have finite limits. Cache allowance is not a limit on total process memory:
active meshes, wanted source patches, physics, materials and worker caches also
occupy memory.

Local water, material atlases, geological structures, protected portal sites and
terrain ownership use the same patch masks. Existing biome material banks,
structure admission/model guards and cave transaction checks remain in use.

## Canonical ground and world changes

Ground collision is independent of visual spacing and stitching. The fine ring
and a two-fine-cell halo around it use canonical one-metre collision samples.
Other second-ring cells have four-metre interiors and one-metre boundary knots
with canonical heights; higher visual rings do not receive walking ground.
Cave detail retains the exact collision sampling where needed. Cached cell
samples survive coverage changes, and numerical workers prepare physics shapes
before the main-thread publication. Authoritative actor/server ground stays at
one metre. Visible coarse surfaces may differ from exact nearby physics, especially
at steep slopes; actual-device scenic and playability testing remains valuable.

Launch with `-- terrain-ring-debug-map` or enable `show_ring_debug_map` on the
Terrain node for the optional overhead view. `get_ring_progress()` reports
requested/committed anchors, layer, tile coverage, recenter counts, retained and
incoming owners, cache/build/remask counters, worker statistics and upload time.

`TerrainConfiguration.terrain_changes` stores an ordered array of
`Vector4(world_x, world_z, radius_metres, height_delta_metres)`. Changes use a
smooth compact radial falloff. Up to 1024 finite changes are accepted, with
radius and absolute delta bounded to 512 m. A spatial index avoids scanning the
whole change list for every height sample. These changes enter canonical height,
normal, collision, structure foundation and cave generation queries. Restart or
reconfigure generation to apply a changed snapshot; this is not a live editing UI.

`ChunkTerrain.get_world_identity()` returns a SHA-256 identity and normalized
snapshot of seed, water, terrain/cave settings, engine version and generator
assembly. Visual ring/profile settings are excluded. Networking code should
compare identities and distribute the same ordered world-change snapshot before
admitting players. This provides terrain integration data, not network transport,
RPCs, authentication or a multiplayer lobby.

## Server residency

The `terrain-server` user argument or the `dedicated_server` export feature opens
`scenes/terrain_server.tscn` and skips visual shader warmup. The scene has no camera
or distant visual rings. Its terrain is hidden; nearby numerical/material arrays
are still produced for compatibility with the existing cave projection pipeline.
It does not require GPU compute or a camera clipmap.

Server-approved actor nodes are registered through
`register_collision_actor(player_id, actor)` and removed through
`unregister_collision_actor(player_id)`. The default radius is 64 m per actor;
overlapping terrain cells are shared. Up to 16 actors and 4096 patches are allowed.
Required cave support can extend the resident footprint. Each actor's cave stream
shares the same total worker allowance, with rotating dispatch order. Joining
another player retains existing streams. Ground subtraction combines committed
cave columns from all streams so one entrance cannot restore ground over another.

Wait for `collision_actor_ready(player_id)` before releasing an actor into newly
requested terrain. The service deliberately generates nothing while no actors
are registered. Actor registration and world replication must be connected by
the game's networking layer; no networking layer existed in the supplied runtime.

## Verification status

### Current overhaul and historical evidence

The 5:1 overhaul has separate residency, mask, terrain-ground, nonuniform-normal
and biome-root checks. The GitHub native, Vulkan, cave-quality and frame-pacing
workflows run against the actual branch revision. Throughput uses three fresh
processes per revision with unchanged acceptance thresholds. Historical reports
below describe the earlier 3:1 system and are not evidence of the new layout.

### Earlier nearby loading request (historical checkpoint)

`data/near_terrain_optimization_current.json` records the comparison checkpoints.
Local replacement transactions, dependency-based transition reuse, numerical height
reuse, reusable GPU grids, CPU cave fallback, bounded predictive prefetch and yielding
cave discovery are implemented. Acceptance of the complete request is still open.

`NEAR_TERRAIN_LOAD_REQUEST.txt` records the earlier loading specification. The
following comparison checkpoint was collected against `2a001cf` plus the
then-uncommitted C# changes. The active path is `main.tscn` → native `ChunkTerrain` →
`TerrainRingStream` → `TerrainRingMeshGeometry`, using Compatibility rendering.

`TerrainSharedSamples` coalesces immutable canonical heights and controls across
patch workers. Sparse 16 m numerical pages fill only requested lattice samples;
off-grid coordinates retain exact keys. Collision and derivative queries also reuse
the worker's typed height cache populated by surface sampling. Eviction replaces
whole-cache clearing. Eight MiB is reserved from the stream's numerical cache allowance
when shared sampling is enabled. Source revisions use separate cache instances, so
cancelled old work cannot repopulate the new source. The shared cache remains an
explicit development option (`terrain-shared-samples=on`) until measured gains justify
making it the default. Worker-local distant filtering remains bounded and cached.

`terrain-render=grid` selects the implemented GPU renderer; `terrain-render=cpu`
selects the existing CPU renderer. Shared GPU grids are now the saved default;
the numerical generation backend is selected separately. GPU instances share actual vertex/index buffers by masked
topology. Nearest RGBA32F pages carry emitted heights, normals and packed controls;
categorical fields are never bilinearly averaged. Grid coordinates reproduce the
existing ternary lattice. Per-instance displaced bounds and shadows are retained.
The per-patch carrier has no render layers, so it does not add a duplicate draw.
Ordinary GPU patches retain typed CPU fallback buffers without eagerly materializing
Godot render arrays. Cave capture/transactions materialize the original CPU geometry
before clipping. Grid rendering itself does not require GPU readback for walking
collision. When the optional GPU numerical generator is selected, its decoded
samples also feed the fixed physics grid, as described in the GPU terrain notes.

The earlier implementation's prefetch predicted incoming rows from velocity and measured near-build latency, retained
a reversal margin, caps its local candidate set at 24 patches and uses the existing
worker/cache limits. The 5×5 movement loop no longer calls that speculative path. Current requested work has priority. Completed cave discoveries
are cached independently within a 16 MiB/eight-bundle bound per immutable stream world
snapshot. Region/connection/exposure discovery yields between products while preserving
the complete deterministic graph and existing entrance transaction gates. This is not
yet a claim that every entrance can be admitted without broad network completion.

Serialization-based patch-size accounting is replaced by conservative numerical
storage estimates. Worker diagnostics report stage durations, cumulative managed
allocations, completed/cancelled jobs and shared-sample hits/misses. Stage totals
sum parallel worker time and must not be described as application wall time.

Fresh comparison artifacts are under `.godot/near_load_comparison/`. These use
the saved seed, camera, lighting and materials on Ryzen 7 6800H / 16 GB installed
RAM / RTX 3060 Laptop graphics, Compatibility. They are uncontrolled-cache runs,
not cold-start results or proof on weaker hardware. The agreed working target is
1080p, a six-core CPU, 16 GB RAM and RTX 3060-class graphics; that target machine
has not been separately tested. Some measured one-row moves reached 100–250 ms;
larger uncached destinations and initial loading have not reached that target.

Still required: end-to-end optimization/acceptance of paged and filtered products,
finer essential/supplementary separation, local entrance admission independent of
broad discovery, cold-shader latency, broader stage telemetry and the specified
quality/entrance/long-duration visual acceptance. Frame/GPU timestamps, continuous
movement, prefetch consumption and atomic uncached/cached teleports now have a separate
`startup-path` check. GPU timing queries run only in that profiling mode.
No existing cave, collision or 3:1 ownership guard has been removed to publish sooner.

The later loading implementation in `data/loading_optimization_current.json`
replaces generic callbacks with direct C# sampling on known native providers,
stops conclusive canonical height-only entrance/chamber probes early, and avoids
rebuilding an unchanged game at every launcher invocation. It compiles with zero
warnings/errors. Subsequent focused gameplay and timing runs are retained in
`.godot/csharp_checks`; historical 15-group receipts retain their original source
scope and must not be relabeled as proof of later changes.

The user has now requested runtime testing. The current C# build passes, and
the checks run with the bundled Godot 4.6.1 .NET executable. Run the full suite:

```powershell
dotnet build PredatorIsle.csproj --no-restore
dotnet run --project tools/csharp-runner/PredatorIsle.Checks.csproj -- all
```

The current aggregate result is `data/csharp_runner_latest.json`; each mode has
its own source-bound `data/csharp_check_<mode>_latest.json`. The runner continues
after failures, rejects engine errors and stale reports, and limits each owned
child to 180 seconds and 2 GiB sampled private memory. Other sessions are untouched.
Ring tests cover negative coordinates, corner ownership, masked triangles,
refinement, 3:1 seams and profile controls. The real saved launch test requires
all initial patches, nearby collision and cave discovery, then moves 115 m and
returns with physical ground queries. It saves `data/startup_verified_render.png`.
Server tests cover overlapping actors, installed ground, the 16-actor cap,
departure of all actors and rejoining. Blob tests build the default draft organism,
check closed topology, and simulate eight movement modes. The remaining modes
compare biome, water, cave and material behavior with preserved references.

Testing exposed and repaired diagonal corner ownership that could stop outer
rings, repeated startup refinement that delayed their publication, excessive
height/filter queries, adaptive startup worker starvation, worker property access
errors, and an unparented blob UI control that leaked a popup viewport on exit.
Editor builds now retain compiler optimization. The inspected saved-launch capture
has no debug overlay. Full cave discovery remains much slower than nearby terrain;
the timings in the current report are uncontrolled-cache observations, not a cold
or isolated benchmark. Original scenic/art gates and long underground traversal
acceptance remain outstanding; historical receipts keep their original scope.

## Original-scope reconciliation

The original requests describe procedural scenic outcomes, not an obligation to
add a separate hand-authored scene or new generator for each named view. Source
coverage for the named scenery families is present:

| Requested family | Current implementation paths |
| --- | --- |
| Surface provinces, eroded landforms and transitions | Native biome samplers, `TerrainRegions`, `TerrainHeightField`, shared hydrology and existing biome material includes |
| Giant insect mounds, vents and clay surfaces | `InsectColonySampler`, `InsectMoundProfiles`, `InsectVentGeometry`, `BiomeStructureGeometry`, existing earth material |
| Alien conduits, biological junctions, struts and membranes | `AlienInfectedSampler`, `AlienCarapaceGeometry`, `AlienJunctionGeometry`, `AlienMembraneGeometry`, existing tissue materials |
| Default and Frozen connected caves | Shared `CaveNetwork`/`CaveField`, regional selection/blending, `CaveFormations`, `FrozenCaveFeatures` and `FrozenCaveGeometry` |
| Crystal scenic A–J and M: quartz, amethyst/geodes, selenite, smoky minerals, tall/dense/sparse chambers, veins, ravines and broken deposits | `CrystalCaveFeatures`, connected chamber profiles, `CrystalCaveGeometry`, `CrystalCorridorFeatures` and `CrystalVeinExposure` |
| Crystal K, L and N: mineral lake, Default transition and rare luminous mineral | `CrystalLakeChambers`, shared graph-aware blending and `CrystalLuminous` |
| Magma A, D, H and J: cooled tubes, hardened-flow passages, fissures and collapsed tubes | `MagmaCaveTubes`, chamber profiles, cooled surface/feature materials and floor deposits |
| Magma B, E–G, K, M and O: basalt halls, rough deposits, columnar rock, obsidian, ash, dormant chambers and connected complexes | `MagmaCaveFeatures`, `MagmaCaveGeometry`, shared connected graph and cooled material |
| Magma C, I, L and N: molten lake, crusted molten chamber, channels and Default transition | `MagmaLakeChambers`, `MagmaCascades`, retained basin/water infrastructure, source heat, dedicated molten material and shared blending |

This is a source mapping, not proof that every combination is reachable at the
requested scale, frequency or visual quality. It does not turn the historical
22 Magma runs/16 contexts into 56 distinct scenic cases. Diagnostic probabilities
are not normal-occurrence evidence. Disabled saved surface coverages remain
disabled; adding their implementations does not silently change world settings.

No additional concrete absent generator/asset was identified in this focused
comparison. The exact open criteria are:

- Convincing surface silhouettes, distinctive materials, natural geological
  transitions and all requested ground/medium/aerial scenic outcomes, including
  the previously recorded Badlands banding and alien join/hierarchy concerns.
- Crystal scenic A–N and Magma scenic A–O occurring in ordinary procedural worlds
  with their requested scale, composition and variety. Rare lake/luminous/molten
  outcomes need normal-setting occurrence evidence, not only forced examples.
- Readable Default/Frozen/Crystal/Magma transitions; rock, ice and minerals that
  resemble their references; restrained transmission/emission; lake-fitting
  banks and genuinely safe connected routes.
- Current moving-ring continuity, nearby detail and preservation of cliffs,
  ridges, shelves, channels, coasts and cave entrances. Ground/profile consistency
  and multi-actor cave ownership must be accepted against the new default mode.
- Comparable startup and streaming improvement, acceptable publication spikes,
  uninterrupted traversal and compliance with the existing RAM/resource limits.
- Godot import and appearance of the latest shader-only Badlands material edit.

These are outstanding acceptance criteria beyond the focused checks above.
The implementation-first test deferral was superseded by the user's explicit
request to test every feature. Further art edits require a specific observed mismatch; generic
unfinished-art labels alone do not identify a justified new implementation.
