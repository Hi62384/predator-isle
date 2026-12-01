# Investigation and implementation decisions

This repair starts from `e6cee6926a680ca4d77893204673d366150698a2`.
The task specification is preserved in [specification.md](specification.md).
The verification report will distinguish measurements of the final source from
intermediate diagnostic runs.

## Launch, cancellation, and native lifetime

`WorldStartup._Ready` previously continued after its awaited frame even if its
Control had been freed. That could access invalid native nodes or change the
current scene after the caller had cancelled launch. The startup now owns a
cancellation token and checks it after every suspension. Shader preparation
uses the same token and always frees its temporary viewport.

The terrain worker failure path could dispose an unpublished native shape on
the worker. Its existing main-thread completion/disposal path now owns that
cleanup. Shutdown stops GPU submission and resolves queued requests before
joining workers, cancels geological discovery and extraction, then clears
retained terrain, preview, cave, and collision references. Cave shutdown is
idempotent because a child may leave the tree before its terrain parent.

The small flushed journals at `user://diagnostics/terrain-startup-*.jsonl` record
initialization and teardown stages, elapsed time, process ID, managed memory,
working set, renderer, display server, and physics configuration. Each process
owns a timestamped journal; simultaneous editor/client/authority launches cannot
rotate away each other's records. The most recent sixteen journals and any
older still-active journals are retained. The exact path is printed at startup.
This is deliberately not a per-frame file logger.

An earlier headless lifecycle probe (`6f53b41623b4…`) ran 24 saved-world restarts
alongside a second six-restart process. Both passed, with separate complete journals. Every
cycle returned to two scene nodes and zero orphan nodes after collection.
Resource counts stayed at 148–149 and finished at 148. The slowest stop was
438.5 ms across those processes. Managed memory
in the 24-cycle process stabilized around 3.3 MiB in its second half; working
set rose during allocator warm-up and fluctuated around 509–546 MiB over the
last ten cycles. Stable object counts and this bounded observation are useful
leak evidence for that assembly, not proof of every long-duration or native-driver
lifetime. These restarts and the earlier 395-assertion cave-field lifetime run
(`69215ea2c2a2…`) predate the later `TerrainResourceScope` ownership changes and
effective `CaveField`/`CaveWorkload` disposal; they do not validate that newer cleanup.

These are independently identified lifecycle defects and risks. They do not
establish the cause of the reported Windows embedded-editor F5 crash. Windows
execution was unavailable in this workspace. Linux headless and rendered
restart checks exercise the lifetime paths present in their recorded assemblies; Windows embedded
and standalone launch still require platform verification.

### Jolt preparation boundaries

The existing native preparation service remains restricted to Jolt with the
default physics-server thread mode. Its private space is created inactive on
the main thread, never populated or stepped, and queried by one worker at a
time. Shapes are initialized on the main thread and immutable during the
query. The service is disposed only after its workers finish. Unsupported
physics configurations keep the existing synchronous exact-shape fallback.

This restriction matters: Godot's general physics/scene APIs are not a promise
that arbitrary live-world calls are safe on workers. The review used the
[Godot 4.6 thread-safety documentation](https://docs.godotengine.org/en/4.6/tutorials/performance/thread_safe_apis.html)
and the pinned 4.6.1 implementation of
[Jolt shape queries](https://github.com/godotengine/godot/blob/4.6.1-stable/modules/jolt_physics/spaces/jolt_physics_direct_space_state_3d.cpp)
and [shape construction](https://github.com/godotengine/godot/blob/4.6.1-stable/modules/jolt_physics/shapes/jolt_shape_3d.cpp).
The latter serializes lazy shape construction with its shape mutex. This
source inspection supports the narrow service design, not general off-thread
scene mutation or Windows crash certification.

## Admission, dependencies, and publication

The old scheduler mixed ring round-robin admission, a forced distant startup
reservation, and distances captured at the last ring recenter. It could admit
a distant owner while ground beneath the current player was still missing.
The replacement calculates priorities from the live player position and
preserves the separate request/cache identity. Updating priority does not
recenter a ring or discard completed numerical work.

The half-open owner containing the player has first priority. Other nearby
missing owners follow actual distance. Owners that jointly replace an old
mesh form a local dependency group and inherit that group's most urgent
priority. Prefetch and distant work follow essential ground. A distant
numerical task can be cancelled to release one urgent lane; completed
products and active native collision preparation are retained.

Disconnected entrances no longer share one mandatory terrain support group.
Initial publication no longer requires completed cave discovery or a distant
owner. Safe disjoint products can publish separately while old ground remains
visible until its replacement is ready. The 32 / 160 / 800 / 4000 metre layout,
distance layers, and independent recenter thresholds are unchanged.

A second external stall was found in `CaveStreamer.partition_ready`: an
unopened mouth could block a changed terrain parent even though all ground was
still intact. Solid terrain can now publish while that entrance prepares.
Prepared entrances are checked against the actual current parent snapshot
before commit. Already-open mouths retain their strict atomic terrain-cut,
lining, and collision rebind requirement.

Worker allocation is shared between terrain and caves. Cave discovery or an
entrance preparation cannot take every numerical lane while urgent ground is
missing. Once higher-priority demand is satisfied, the lower-priority work
continues. Collection and publication continue even when distant surface
admission is deferred.

The deep-cave integration test exposed a circular dependency: an undisplayed
exit waited for its terrain rim, while deep exploration deferred that terrain
because the mouth had not been admitted yet. The nearest eligible blocked
mouth now exposes its exact required columns plus the existing 32 m rim.
Intersecting requested owners and their local replacement dependencies remain
eligible. This updates priority only; it does not recenter rings, request a
different ownership cut, or admit an opening before its rim is ready.

Authority collision plans never use client horizon deferral. When one actor
left a multi-actor authority test, the remaining actor previously enabled deep
deferral and left required collision owners parked forever. Both actor floor
rays and the single-actor promotion now pass. Required-support membership is
cached independently from live distance, so moving the focus does not repeat
unchanged mouth/owner intersection tests.

## Cave execution and underground interest

An individual discovery operation previously generated an entire geological
region before its budget could be checked again. The existing ordered
algorithms now execute through resumable formation, path, entrance-survey, and
weathering stages. Cancellation propagates through those stages, field
compilation, mesh extraction, and GPU waits. Partial regions never enter the
canonical result cache.

The implementation preserves the existing random draws, numerical operations,
and generated layouts. Independent serialized-region hashes from the unchanged
starting revision are regression oracles for one synthetic case and three
active production regions under seed 73921. The cache layout/version is not
changed to conceal output differences. Cooperative budgets are measured;
existing indivisible operations mean a two-millisecond target is not a hard
real-time deadline.

Underground interest now requires actual compiled cave-field membership.
Simply being below an approximate height no longer pauses the entire terrain
stream. Deep membership can defer unrelated far-surface admission, while
nearby terrain, exits, collision, completed products, and entrance dependencies
continue. Entry/exit does not discard useful surface caches.

Unknown membership and known space outside caves are different states. A
buried authoritative actor waits for its current canonical field and collision;
ordinary above-ground movement can proceed while discovery is unknown. A
previous region's field cannot certify the current region or trigger deep
deferral. If a revisited map outlives its bounded compiled-field cache entry, a
worker restores that immutable field through the shared allowance. It does
not synchronously rebuild the field on the scene thread.

Natural-mouth reservations use the exact paired geological sweeps where their
serialized identity and bounds can be verified. The conservative horizontal
projection includes bounded warp, anisotropic scalar expansion, fillets and
mesh support. Unrecognized or legacy data keeps its rectangle fallback. This
avoids refining empty corners of long diagonal rectangles without changing
canonical maps or geological output. Runtime selection is the intersection of
that conservative influence envelope with the original serialized opening
mask. It retains every originally reserved column that could be affected; it
does not enlarge the existing opening or unnecessarily invalidate its bake.
A narrower baked entrance reuses the exact retained cell payloads. The full
mathematical envelope's field containment and the runtime mask's preservation
of its original domain are separate assertions.

## Temporary cave surfaces and collider attachment

The frontier implementation explicitly renders a very dark occlusion surface
where an adjacent cave cell is not resident. Those surfaces have matching
safety collision; the material's existence verifies that some black surfaces
are intentional streaming boundaries. It does not identify every user-visible
black or blue face without a captured location and state.

The repair prioritizes adjacent cells, deduplicates pending work, and treats a
queued-for-deletion neighbor as unavailable. A completed empty cell is a valid
neighbor. Frontier visibility and collision are removed in the same main-thread
update when the real neighbor is ready. Safety seals are retained while needed.
Existing mesh integrity checks independently cover winding, shared crossings,
normals, manifold edges, and collision support.

A probe of the largest cell in the saved production entrance
`entrance_-131_198.res` separated face assignment, native compilation, and live
attachment. Its 10,918 triangles took roughly 8–10 ms to attach without prior
native compilation; preparation reduced attachment to roughly 0.02–0.03 ms on
this Linux host. This is an isolated diagnostic, not a hardware frame-rate
claim. Cell upload therefore uses the existing bounded native preparation
lane, retaining detached immutable resources until visual and collision
publication can occur together.

## Material identity and distance detail

Grass formerly blended actual production textures into hard-coded averages.
The distant texture path also depended on the geometric normal's up component,
so hillsides could select a different average from flat ground. Those constants
did not track the production textures' terminal mip or renderer colour space.

Material means now come from actual texture mipmaps in the renderer's normal
colour conversion path. Grass retains inexpensive real texture colour while
normal detail and secondary texture work fade with distance. The shared mean
sampling correction also applies to the other material families.

Height curvature is a world-space Laplacian in inverse metres: height divided
by squared sample distance. Non-mountain material slope travels
separately from filtered geometric lighting normals in an existing float32
vertex lane, with drainage preserved at 12-bit precision. It is decoded before
interpolation. Shared terrain boundaries use the same finalized material
control owner. Legacy scalar drainage and existing cave payloads remain
readable; mountain's occupied control encoding is preserved.

This separates material classification from visual height filtering without
adding four expensive height queries per vertex. A coarse grid still samples
a real hillside at a different spatial resolution. Tests report that
approximation separately and isolate the same material controls under actual
LOD lighting normals; they do not claim that different meshes are numerically
identical terrain.

The production texture fixture uses all four reported world positions, seed
73921, and a nearby flat grass site at (-7408, 3600), whose canonical normal-Y
is 0.99735. Its base-colour distance sweep uses level-0 meshes with
Low/Medium/High/Ultra settings (16/32/32/64 near cells), CPU/GPU vertex paths,
and distances 30, 35, 50, 70, 120, 180, 240, 300, 650, 1200, 5000, 18000,
23328, and 80000 metres. Fixed orthographic framing excludes atmospheric
and changing-pixel-footprint effects from the distance-colour assertion.
Separate lit-output, material-diagnostic, geometric-normal and mapped-normal
checks compare 30 m and 80000 m on both paths for Low/16, High/32 and Ultra/64;
Medium is covered separately by the base-colour sweep. Spatial LOD images use
CPU ArrayMesh only at a fixed 300 m camera distance, resolutions 16/32/64, and
levels 0/1/2 (32/160/800 m), with no level-3 (4000 m) comparison. The historical
shader/control comparison separately uses Low/16 and Medium/32 on Compatibility.
These checks do not cover every combination of the listed axes.

The existing `material_weights` and `*_weight_drift` result fields measure
the shader's RGBA8 false-colour diagnostic: weighted material-ID RGB colours
with a cliff-colour overlay. They do not expose the raw per-layer weight vector.
Mean drift is the largest absolute RGB-component difference between image means
over the sampled centre or common visible centre pixels. It does not bound
individual layer-weight changes or pointwise material-boundary movement.

All three software rendering methods pass 16,541 checks each. Maximum average
base-colour drift over that camera-distance range is 0.000226 in Compatibility,
0.000306 in Mobile, and 0.000195 in Forward+ (RGB output range 0–1). CPU/GPU
vertex-path differences are at most one byte per output channel. Substituting
the actual three ring lighting normals while holding canonical material inputs
fixed changes the material-weight diagnostic by zero bytes; the old geometric
normal control changes it by as much as 83 bytes. Real far meshes with visual
filtering enabled or disabled retain bit-identical material slope, drainage,
and curvature channels.

This does not make the coarse world lattice equivalent to the fine lattice.
The largest spatially matched near-to-distant difference is the steep
(-7675, 3688) site in the Low preset: mean material-weight diagnostic drift
0.152 and mean base-colour drift 0.0495 in Compatibility (about 0.031 and
0.030 base-colour drift in Mobile and Forward+). Material derivatives still
approximate the canonical field at the ring's spacing, and mountain terrain
retains its occupied control encoding and geometric-slope fallback. These
remaining spatial approximations are measured separately from the repaired
camera-distance colour switch and filtering-driven material changes.

An additional 19,179-check Compatibility comparison renders the original
`e6cee692` shader and every original include against the repaired shader on
the **same current geometry**, production textures, framing, and lighting.
It reconstructs the original scalar drainage and curvature conventions, and
checks that the geometric-normal images are unchanged. At that steep site,
the spatially matched near-to-level-2 measurements are:

| Near preset | Original mean weight-diagnostic RGB drift | Repaired mean weight-diagnostic RGB drift | Original mean base-colour drift | Repaired mean base-colour drift |
| --- | ---: | ---: | ---: | ---: |
| Low (16 cells) | 0.212420 | 0.151540 | 0.071392 | 0.049510 |
| Medium (32 cells) | 0.135260 | 0.128125 | 0.045630 | 0.041701 |

The Low residual decreases by 28.7% for the weight diagnostic and 30.7% for
base colour; Medium also improves, as does level 1 at both presets. This
establishes that the measured residual predates these shader/control repairs
and is reduced by them. It does not establish complete geographic material
invariance or compare total historical world performance. Removing the
remaining spatial approximation would require a separate fixed-scale
material-field design; this repair adds no runtime canonical height probes
and does not lower terrain detail.

The optional diagnostic uses `material-lod-baseline` after the scene arguments
and requires `PREDATOR_ISLE_MATERIAL_BASELINE_ROOT` to name a directory containing
the `shaders` tree exported by `git archive e6cee692 shaders`. This keeps every
historical include separate from current shader helpers. The regular fixture
needs no historical export. Compact measurements and executed-assembly
identities are retained in [material-verification.json](material-verification.json).

Frozen cave texture coordinates also require a spare interpolator component.
They now use world-position W instead of the mountain-control W component
reserved for canonical material slope. The 68-float cave payload layout is
unchanged; adapter checks and a maximum frozen/crystal/magma hive shader draw
verify that this composition retains its original output. Compatibility and
Forward+ both compare all 68 payload lanes in 204 rendered cases with zero
byte difference. The maximum triple-biome/hive/shared-projection spatial draw
also has zero difference on both methods. The complete terrain shader passes
the 18-owner material matrix on all three methods (165,888 spatial pixels per
method); these controlled identity fixtures bind synthetic art, while the
distance fixture above uses the production texture arrays.

## Measurement discipline

The live throughput fixture retains the saved 60 km view width, four workers,
production seed/settings, collision, cave discovery, and a 420 metre flight.
The same fixture is copied into comparison worktrees. It records first visible
ground, nearby visible collider readiness, full completion, startup and movement
P50/P95/P99/worst times, allocations, cache counters, sampled working set,
process CPU consumption, and a bounded startup publication timeline.

The comparison includes the starting main revision and immediate pre-overhaul
revision `4ef20db9581a622cb3b62d5e7ad74ba0f319fdc1`; neither is inferred from the
older benchmark quoted in the task. Timed runs execute sequentially without
concurrent builds or other checks. Mesa Compatibility/Mobile/Forward+ results
are explicitly software-renderer validation. Headless streaming timings do not
establish GPU utilization or hardware FPS.

The scene-generation clock starts in the fixture's `_Ready` before loading
`main.tscn`; process launch, import and `WorldStartup` shader preparation are
outside that measurement. Nearby readiness checks visible nodes, enabled
collision layers and nonnull shapes; separate native checks supply ground-ray
evidence. Frame percentiles use Godot's `_Process(delta)`, which is not an
uncapped monotonic callback interval. Streaming durations use elapsed wall time.
The full-startup endpoint is `initial_complete_ms`, since the first completed
partition in `terrain_complete_ms` can precede a discovery-driven replan.

The `4ef` whole-revision comparison retains its original cave bakes; `e6` and
the repair candidate share the same canonical baked resources. The existing
historical CI baseline `1ff` has different ring, backend and shader settings and
is retained as a separate full-scene regression gate. Its completion allowance
is unchanged, and now also applies to the current fully completed partition
plus discovery rather than only the first completed partition.

**Pinned runtime shutdown audit (Godot 4.6.1).** The focused fixture completes
`Run`, writes its evidence, and prints its pass message before `Finish` awaits
a frame, calls `GC.Collect`/`GC.WaitForPendingFinalizers`, awaits another frame,
and defers quit. In the pinned [engine cleanup](https://github.com/godotengine/godot/blob/4.6.1-stable/main/main.cpp)
and [C# language finalization](https://github.com/godotengine/godot/blob/4.6.1-stable/modules/mono/csharp_script.cpp)
sources, the global disposable sweep occurs later, after main-loop deletion
and worker language-thread exit. The [disposable tracker](https://github.com/godotengine/godot/blob/4.6.1-stable/modules/mono/glue/GodotSharp/GodotSharp/Core/DisposablesTracker.cs)
has no separate `OnUnloading`/`DisposeAll` implementation; its `OnUnloading`
reference is only a comment. Thus the normal fixture sequence does not overlap
its explicit collection with the main-thread shutdown sweep, although later
automatic finalizers can still run during teardown. The opt-in
`cave-lifetime-markers` and `cave-lifetime-phases` flags now bracket evidence
serialization/disposal and the existing final collection/quit request with
flushed console markers; the writer and `Finish` markers add no collections or
awaits. Godot's `--verbose` output separately brackets the global sweep. This
source finding does not identify the cause of the observed dictionary
double-unregister/segmentation failures; those failures remain unresolved.
