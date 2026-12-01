# Terrain performance, streaming, rendering, and stability repair

The repair separates live terrain priorities from ring recentering, allows independent safe terrain publication, makes existing cave discovery resumable, and keeps material identity stable as shader detail fades. Native collision preparation and scene shutdown now have explicit ownership and cancellation boundaries. The verification below includes actual saved-world movement, native collision, interrupted restarts, and production-texture rendering.

**Report status:** build14 passes the current live entrance, ownership, canonical-layout, and 24-cycle restart checks. Two earlier build13 process failures remain unexplained and block stability acceptance. The first nine-run performance cohort shows faster startup but worse movement streaming tails than starting main; that regression is being investigated. GitHub CI and integration also remain pending. A checkpoint or a successful compilation does not establish completion of the full task.

## Scope and recovery

| Item | Reference |
| --- | --- |
| Repository | [Hi62384/predator-isle](https://github.com/Hi62384/predator-isle) |
| Development branch | `dev/terrain-streaming-repair` |
| Target branch | `main`; final integration status is recorded below |
| Verified starting revision | [`e6cee6926a680ca4d77893204673d366150698a2`](https://github.com/Hi62384/predator-isle/commit/e6cee6926a680ca4d77893204673d366150698a2) |
| Immediate pre-overhaul comparison | [`4ef20db9581a622cb3b62d5e7ad74ba0f319fdc1`](https://github.com/Hi62384/predator-isle/commit/4ef20db9581a622cb3b62d5e7ad74ba0f319fdc1) |
| Published recovery checkpoints, verified on GitHub | [`e7d4018`](https://github.com/Hi62384/predator-isle/commit/e7d4018), [`2517466`](https://github.com/Hi62384/predator-isle/commit/2517466), [`fe56ee7`](https://github.com/Hi62384/predator-isle/commit/fe56ee7), [`2a8f483`](https://github.com/Hi62384/predator-isle/commit/2a8f483), [`2ad1e1f`](https://github.com/Hi62384/predator-isle/commit/2ad1e1f) |
| Local engine/runtime | Godot 4.6.1 .NET, .NET 8, Linux |
| Full requirements | [specification.md](specification.md) |
| Investigation and design decisions | [investigation.md](investigation.md) |

All new runtime implementations and checks use C#; shader changes use Godot shader code. No Hoogie code or assets were used. Procedural cave topology, entrance design, chamber generation, geological morphology, and traversability redesign remain outside this repair.

## Confirmed causes and implemented fixes

### Terrain order, worker allocation, and publication

| Confirmed problem | Implemented behavior |
| --- | --- |
| Ring admission combined round-robin selection, forced distant turns, and distances retained from the last recenter. | Admission uses the current player position. The half-open owner beneath the player has first priority, followed by nearby work and its publication dependencies. Reprioritization does not change ring anchors or cache identity. |
| A replacement could be ready but blocked by unrelated startup owners or one global entrance-support group. | Replacement ownership and seam requirements form local dependency components. Members inherit the closest member's urgency. Disconnected entrances use separate support groups; unrelated ready components can publish independently. |
| Cave discovery or entrance work could consume the shared allowance while urgent terrain was missing. | Shared admission reserves a lane for urgent terrain. A lower-priority numerical task can release capacity, while completed products and active native collision preparation are retained. Lower priorities continue when higher-priority demand permits. |
| An unopened mouth could block ordinary solid terrain parents in `partition_ready`, even though no opening had been committed. | Intact solid ground can publish while a new entrance prepares. Existing open cuts still require matching lining, collision, and current parent bindings before an atomic commit. Prepared results are checked against the actual active parent snapshot. |
| Deep exploration could defer an exit's terrain rim before the mouth was admitted, creating a circular dependency. | The nearest eligible blocked mouth exposes its pending footprint and existing 32 m rim. Requested owners supporting that rim, plus their replacement dependencies, remain eligible. Unrelated horizon work remains deferred. |
| A ready intervening mouth could hide a later missing rim, delaying support requests until earlier entrances committed. | After admitting one mouth, lookahead skips already-covered rims and requests the first actually missing rim. It does not add another mouth to the current publication. |
| A completed entrance could release its worker slot to interior extraction before the next entrance poll. An admitted preview could also wait behind queued interior tasks. | Successful commit immediately admits the next bounded entrance request. Entrance-preview tasks have queue priority within the same shared worker allowance; total capacity is unchanged. |
| Promoting the remaining actor in an authority scene could enable client-style distant deferral and park required collision. | Authority collision requests are exempt from horizon deferral. The two-actor floor, join-retention, promotion, and cleanup regression passes. |

The old terrain stays visible until a complete local replacement is ready. Terrain openings, cave lining, and replacement collision still publish together. Essential-support membership is cached separately from live distance, so movement does not repeat unchanged mouth/owner intersection work. The implementation is in [TerrainRingStream.cs](../../scripts/csharp/terrain/TerrainRingStream.cs), [TerrainWorkScheduling.cs](../../scripts/csharp/terrain/TerrainWorkScheduling.cs), [TerrainLocalPublication.cs](../../scripts/csharp/terrain/TerrainLocalPublication.cs), and [ChunkTerrainRings.cs](../../scripts/csharp/terrain/ChunkTerrainRings.cs); [scheduling-verification.json](scheduling-verification.json) records the exercised behaviors.

### Cave execution, membership, and temporary boundaries

An individual discovery operation could previously generate a whole geological region before its budget was checked again. Existing formation, path, entrance-survey, and weathering operations now run as resumable stages, preserving their ordered numerical operations and random draws. Cancellation reaches discovery, field compilation, extraction, and GPU waits; incomplete regions cannot enter the canonical cache. Independent complete-region hashes from the original revision remain the output oracle. A requested time slice remains a cooperative target: the full repair probe observed a 36.14 ms maximum slice, so this is not a hard real-time guarantee. See [investigation.md](investigation.md#cave-execution-and-underground-interest) and the full cave repair evidence identified in the test matrix.

Underground interest now requires membership in the current compiled canonical cave field. A vertical height comparison alone cannot stop all terrain processing. Unknown membership, known outside space, and confirmed deep membership are distinct. Cached fields must match the current world/region; an evicted field is restored through the bounded worker allowance. Completed terrain collection and publication continue while distant admission is deferred.

The frontier system does intentionally draw dark occlusion surfaces with safety collision where neighboring cave cells are absent. Neighbor demand is prioritized and deduplicated; queued-for-deletion cells are unavailable, while a completed empty cell is a valid neighbor. Visibility and collision for the temporary seal are removed together when the neighbor becomes ready. This identifies one source of dark surfaces, without claiming that every reported black or blue face had the same cause. Mesh and frontier checks are separate from the live-physics checks in the matrix.

### Startup, resource ownership, and native collision

`WorldStartup` could resume an awaited continuation after its Control had been freed. It now owns a cancellation lifetime checked after each suspension. Shader preparation shares cancellation and always releases its temporary viewport. Terrain and cave shutdown stop submissions, cancel or resolve pending work, join active workers, and then release retained native and scene resources. The terrain worker exception path no longer disposes an unpublished native shape from that worker; main-thread cleanup owns it.

Cave cell attachment also caused a measurable main-thread native compilation cost. An isolated saved production cell with 10,918 triangles took approximately 8–10 ms to attach without preparation; preparation reduced attachment to approximately 0.02–0.03 ms on this Linux host. Cell upload now uses the existing bounded preparation lane and retains detached resources until visual and collision publication can complete together. These timings diagnose that operation; they are not whole-game frame-rate measurements.

Reading, verifying, and decoding a saved entrance bake previously ran on the scene thread; one measured read took 221.5 ms. That work now uses the existing bounded entrance-preview worker, with cancellation checkpoints and exact signature, canonical halo, mouth, column, and payload verification. Collection and consumption reject stale generations, bundles, and cut requests. Overlapping entrances reuse only the exact missing baked cells while preserving their material-source mapping and the already-published cut. The first native cell is queued before spare slots can fill with interior work.

The next exact cached entrance can be decoded while the current entrance is still hidden and uploading. This uses the existing single preview slot and leaves one bounded native-preparation slot available. Forecasting does not change the real terrain cut, publication state, rim demand, or canonical geometry. The result is usable only after its exact predecessor has committed; a changed cut or bundle rejects it, and speculative cache misses do not start extraction.

A completed preview could still release its lane to ordinary interior jobs before the following preview was admitted. Admission now keeps that one existing lane available only while a valid completed cache result has an exact, eligible successor with covered terrain support. Final mouths, blocked rims, stale results, paused uploads, and small capacities release the reservation. Current and protected actor traversal cells bypass it, including a required cell behind an ordinary queue head. The worker limit and number of decoded cache buffers are unchanged.

A live run also exposed an invalid managed handle during numeric terrain-setting reads. Current configuration owners now retain both managed wrappers and native references until their consumers finish; replaced scopes release old graphs, and failed numeric getters produce explicit diagnostics. Godot does not deliver predelete notifications to C# reference-counted scripts, so worker-owned cleanup now uses explicit disposal. The targeted regression passed 2,476 assertions, including 58,697 numeric comparisons under forced collection, disposal with native owners still present, and surviving shared geometry. **Broader cleanup verification is not complete:** two of six focused processes failed, including a captured `Dictionary.Finalize` / `Disposable not registered` error. The exact results and outstanding uncertainty are in [resource-ownership-verification.json](resource-ownership-verification.json).

Subsequent diagnostic controls did not reproduce or identify that finalizer failure: six processes with only helper disposal temporarily omitted, three with forced collection at phase boundaries, and six with phase labels alone exited cleanly. The original helper disposal was restored. Standard focused, full-layout, lifetime, and native-preparation checks then also passed without diagnostic flags. Those observations preserve the original failure as an unresolved stability blocker. Optional lifetime markers now distinguish test phases, evidence serialization, writer cleanup, and final collection; the CI runner checks process exit, engine errors, a fresh report, and the exact tested assembly together.

Native preparation remains restricted to the supported Jolt/default physics-thread configuration. Its private space is created inactive on the main thread, is not stepped, and is queried serially; unsupported configurations retain the exact synchronous fallback. The ownership review and pinned engine-source references are in [investigation.md](investigation.md#jolt-preparation-boundaries).

The changes address confirmed code defects and lifetime risks. **They do not establish the exact cause of the original Windows embedded-editor F5 crash.** The Linux lifecycle evidence below and persistent journals make the remaining Windows investigation more actionable.

### Material identity, lighting controls, and GPU payloads

Grass used distance- and slope-dependent blends into hard-coded averages that did not follow the production textures' terminal mip or renderer colour conversion. Material means now come from the actual mipmaps. Fine normal detail and secondary sampling can fade while inexpensive real texture colour retains material identity.

Material classification is separated from filtered geometric lighting normals. Curvature is expressed as a world-space Laplacian; the non-mountain material slope uses an existing float32 control lane, with drainage retained at 12-bit precision and decoded before interpolation. Shared terrain boundaries receive consistent finalized controls. This adds no per-vertex canonical height probes. Mountain's occupied legacy control layout remains supported.

GPU varying/control packing was checked across the shared shader. Frozen cave coordinates now use the spare world-position component instead of colliding with the component reserved for canonical material slope. The 68-float cave payload layout is unchanged. CPU/GPU payload and rendered composition checks cover the interaction, including the frozen/crystal/magma hive case. Details and renderer-specific evidence are in [material-verification.json](material-verification.json).

## Preserved behavior and cache compatibility

- Physical terrain tiles remain **32 / 160 / 800 / 4,000 m**. Additional distance layers use the same 4 km tile size. Independent ring recenter thresholds, configured render distance, mesh subdivisions, collision coverage, and quality presets were retained.
- Live reprioritization does not recenter rings, change request generations, discard completed meshes, or invalidate immutable numerical products. Cached movement returns exercise zero new numerical jobs in the native collision fixture.
- Cave generation algorithms and intended layouts remain unchanged. One synthetic complete payload under seed 17 and three active production-region complete payloads under seed 73921 match independent original-revision hashes; canonical map serialization and cache-layout versions were retained.
- Surface and cave biomes, water and biome features, authority collision, renderer fallbacks, debug controls, and configuration remain part of the shared architecture. The tests cover representative production and controlled fixtures rather than claiming exhaustive exploration of every generated world.
- Runtime natural-mouth reservations can shrink only within the original canonical portal-cut mask. Recognized paired geological sweeps provide a conservative influence bound; legacy or unknown data retains its original rectangle. Retained baked cells keep their exact mesh/material/collision payload bytes.

### Opening-reservation measurement

The saved production sample contains 43 natural mouths. Canonical reservations total 266 columns; the runtime mask totals **262 columns**: four mouths shrink by one column, none expand, and 39 are unchanged. All 43 have exact primitive associations and all 43 masks remain compatible with their canonical baked columns. This introduces no mask-driven bake invalidation; it does not assert that all 43 resource files were physically present in a local cache.

The approximately **1.5% reduction** is specific to this saved sample. Synthetic diagonal fixtures reduce 36 to 20 and 42 to 22 columns. A shallow/wide fixture retains all 16 canonical columns even though its full mathematical influence envelope spans 20. Full-envelope containment, checked against 9,047 actual air/fillet samples, is separate from the assertion that runtime selection preserves every affected column in the original authorized domain. The exact figures and evidence identity are in [scheduling-verification.json](scheduling-verification.json).

## Local verification matrix

These are functional and rendered correctness results, not one combined timing experiment. Several correctness suites ran concurrently. **Rows identify their executed assembly separately**: they include earlier source states and were not all retested against one final PE. In particular, the cave-field lifetime row and both restart rows predate the later `TerrainResourceScope` ownership changes and effective `CaveField`/`CaveWorkload` disposal; their results do not validate that newer cleanup. Hash prefixes below resolve to the full SHA-256 identities in the linked compact reports; they are assembly hashes, not Git commits. Assertion counts that include per-frame checks can vary with execution timing.

| Area | Verified result | Executed assembly SHA-256 prefix | Evidence |
| --- | --- | --- | --- |
| Canonical samplers and sampling | 1,358,580 and 31,737 assertions passed | `69215ea2c2a2` | [core](core-verification.json) |
| Headless numerical GPU-pipeline plumbing and exact collision checks | 118,220 and 223 assertions passed; the pipeline count does not represent rendered GPU execution | `69215ea2c2a2` | [core](core-verification.json) |
| Cave integration and terrain-parent clipping | 35,500 and 76 assertions passed | `69215ea2c2a2` | [core](core-verification.json) |
| Mesh integrity | 437,225 assertions passed; 16,919 triangles, zero inconsistent winding edges, interior unpaired edges, or nonmanifold edges | `69215ea2c2a2` | [core](core-verification.json) |
| Cave field lifetime | 395 assertions passed over 16 recreate/dispose cycles, including forced collection | `69215ea2c2a2` | [core](core-verification.json) |
| Native rings and live support reprioritization | 6,573,403 assertions passed, including no-recenter focus updates and support-cache invalidation | `86ee0e8ee47d` | [scheduling](scheduling-verification.json) |
| Native collision streaming | 502 assertions passed: initial load, movement, cached return, source change, cancellation and publication-latency accounting | `6f53b41623b4` | [scheduling](scheduling-verification.json) |
| Actual-world surface movement | 35 m/s; 712/712 observed coverage-ready frames, 6,408 samples, zero uncovered samples and zero unstitched frames; this run did not cross an entrance | `785cfd7cb3db` | [core](core-verification.json) |
| Outer-distance completion and old-ground retention | Required outer layers completed; 25 retained ground cells checked 17,400 times; four-worker cap and physical ring sizes retained | `785cfd7cb3db` | [core](core-verification.json) |
| Resumable cave repair and final footprints | 163,459 assertions passed; complete original production-region hashes executed and matched | `67b1cde3951c` | [scheduling footprint record](scheduling-verification.json), raw `csharp_check_cave-streaming-repair_latest.json` |
| Two-actor authority | 13,916 assertions passed: independent peer payloads, actual floor rays, retention, primary promotion and cleanup | `6f53b41623b4` | Raw `csharp_check_cave-authority_latest.json` |
| Concurrent headless restart | 24-cycle process: 584 assertions; simultaneous 6-cycle process: 136 assertions; separate complete journals | `6f53b41623b4` | [restart](restart-verification.json) |
| Rendered restart, Compatibility | 58 assertions: six active-world restarts, four startup interruptions, three shader-warm-up interruptions | `6f53b41623b4` | [material](material-verification.json) |
| Production material distance, all three renderers | 16,541 assertions per renderer, all four presets, CPU/GPU paths, five production sites, 30–80,000 m | `785cfd7cb3db` | [material](material-verification.json) |
| Matched historical shader/control comparison | 19,179 assertions, exact original shader/include tree (17 files) on the same current geometry/textures/light | `86ee0e8ee47d` | [material](material-verification.json) |
| Complete shared shader, 18 material owners | 1,167 assertions per renderer; spatial images differ by at most one output byte | Per-run module identity; see note below | [material](material-verification.json) |
| Cave GPU payload and maximum mixed spatial case | 895 assertions and 204 all-68-lane cases per tested method, zero byte difference; maximum mixed shader draw also zero difference | Compatibility `785cfd7cb3db`; Forward+ `86ee0e8ee47d` | [material](material-verification.json) |

The all-biome Mobile and Forward+ runs retain their executed module IDs but could not match a PE on disk after a concurrent assembly replacement. The report deliberately leaves their PE hash empty instead of assigning the later file's hash. Compatibility has a matching `ad0e33e15d08…` PE identity. Other rows retain their own matching PE identities or explicitly identified earlier evidence. Final CI is expected to rebuild and test integrated source and is tracked separately below.

### Restart observations

Both headless processes returned to **two scene nodes and zero orphan nodes after every cycle**. Native resource counts stayed at 148–149 and finished at 148. The slowest stop was 438.48 ms. In the 24-cycle process, managed memory settled around 3.3 MiB in the second half; after allocator warm-up, the last ten working-set observations were approximately 509–546 MiB. Separate process journals ended at `terrain shutdown completed`, demonstrating that one launch did not rotate away another's evidence. The rendered run likewise returned to two nodes, zero orphans and 148 resources, with a maximum stop of 159.13 ms. These are bounded observations of assembly `6f53b41623b4…`, before the later configuration-ownership and effective worker-disposal changes. They neither validate that newer cleanup nor prove long-duration leak freedom. See [restart-verification.json](restart-verification.json) and [material-verification.json](material-verification.json).

### Current live-cave and restart results

The two planned fresh deep processes and surface process pass on assembly `81c9cd8b605eb3b852e122232e9eac8779d42354fdc2df8fd3eba6f74d70620d` (build14). The deep fixture still starts beneath 371.326 m of actual rock cover and targets the same fourth eligible mouth, rather than a nearer or easier exit. The original 3,000 ms limit after first visible ground is unchanged.

| Fresh process | First visible ground | Entrance published | Opening gap | Stable LOD frames / dropouts | Floor ready |
| --- | ---: | ---: | ---: | ---: | ---: |
| Deep, first | 2,103 ms | 4,597 ms | **2,494 ms** | 180 / 0 | 418 ms |
| Deep, repeat | 2,126 ms | 4,349 ms | **2,223 ms** | 180 / 0 | 519 ms |
| Surface | 274 ms | 1,047 ms | **773 ms** | 180 / 0 | 604 ms |

All three processes exit with code zero, no engine errors, and fresh reports matching the executed assembly. The surface process also verifies 44 solid-ground physics rays before the cut. Frontier and completed-cell checks pass in each case. The earlier 3,060 ms failed repeat, diagnostic trace, and other development failures remain in [cave-verification.json](cave-verification.json); they are not replaced by these later successes.

Build14's 24-cycle actual-world restart passes 520 assertions. Terrain work was active at all 24 stops and cave work at 12. Every cycle returned to two scene nodes, zero orphan nodes, and 148 native resources; the slowest shutdown was 333.09 ms. This exercises the current resource/disposal changes, separately from the earlier restart rows above. [Current restart evidence](restart-verification.json)

Build15 changes only the restart report's platform wording. Its two new launcher mappings pass focused repair (163,522 assertions) and cave lifetime (395 assertions), with exact assembly `e1599a4d19d9008b70cbb71b33dc59eca8dd7470387688a0cd624f892c2ead54`. These clean results do not explain the earlier exit139 and exit134 failures; stability acceptance remains blocked.

## Rendering measurements and the remaining LOD approximation

Actual production textures were sampled at the four reported X/Z positions, `(-7598, 3709)`, `(-7675, 3688)`, `(-7704, 3682)`, and `(-8153, 3081)`, plus verified flat grass at `(-7408, 3600)`, using repository seed 73921. The four-preset **base-colour distance sweep** uses level-0 meshes, Low/Medium/High/Ultra settings with 16/32/32/64 near subdivisions, and both CPU ArrayMesh and GPU grid paths. Its 14 distances span 30–80,000 m, including the 35–70 m and 120–240 m transition bands. Fixed orthographic framing isolates the shader distance transition.

The other checks cover separate axes. Lit output, the material diagnostic, geometric normals, and mapped normals are compared at 30 m and 80,000 m on both vertex paths, using Low/16, High/32, and Ultra/64; Medium has its own base-colour sweep but no separate endpoint-output run. Spatial LOD comparisons use CPU ArrayMesh at a fixed 300 m camera distance, resolutions 16/32/64, and levels 0/1/2 (32/160/800 m). Level 3 (4 km) is not part of these rendered LOD comparisons. The matched historical shader/control comparison uses Low/16 and Medium/32 on Compatibility. These are distinct checks, not every combination of preset, vertex path, LOD, and output. See the [material protocol](material-verification.json).

The fields named `material_weights` and `*_weight_drift` measure a **false-colour RGB material diagnostic**, formed from weighted material-ID colours and a cliff-colour overlay, then captured in RGBA8. They do not contain the raw per-layer weight vector. Reported mean drift is the largest absolute RGB-component difference between image means over the sampled centre or common visible centre pixels. It measures image-level stability; it does not bound individual layer-weight changes or pointwise material-boundary movement.

| Rendering method | Maximum mean base-colour drift from camera distance, RGB 0–1 | Maximum CPU/GPU channel difference |
| --- | ---: | ---: |
| Compatibility | 0.000226 | 1 byte |
| Mobile | 0.000306 | 1 byte |
| Forward+ | 0.000195 | 1 byte |

Holding canonical material inputs fixed while substituting actual ring lighting normals changes the material-weight diagnostic by zero bytes; the old geometric-normal control changes it by as much as 83 bytes. Material slope, drainage, and curvature remain bit-identical when real distant visual filtering is enabled or disabled.

**Different spatial LOD lattices still approximate the field differently.** At the steep `(-7675, 3688)` site, the matched Compatibility comparison with the original shader and original control conventions gives:

| Near preset, compared with level 2 | Original mean weight-diagnostic RGB drift | Repaired drift | Original mean base-colour drift | Repaired drift |
| --- | ---: | ---: | ---: | ---: |
| Low, 16 cells | 0.212420 | 0.151540 | 0.071392 | 0.049510 |
| Medium, 32 cells | 0.135260 | 0.128125 | 0.045630 | 0.041701 |

The Low residual decreases by 28.7% in the weight diagnostic and 30.7% in base colour. Both tested presets also improve at level 1. This demonstrates a pre-existing approximation reduced by the repair; it does not establish complete geographic material invariance. The residual is substantially larger than the camera-distance drift and is reported separately. Mountain retains its legacy geometric-slope fallback. A fully fixed-scale material-field design would be additional work, separate from these repairs. [Matched measurements and scope](material-verification.json)

All local rendered results use **Mesa llvmpipe, LLVM 19.1.7, Linux/X11, with `LP_NUM_THREADS=2`**. They verify shader behavior on Compatibility, Mobile, and Forward+ but do not establish target-GPU frame rates. The 18-owner identity fixture binds controlled synthetic art; the distance matrix and nine-layer terminal-mip comparison use actual production textures.

## Controlled performance comparison

<!-- FINAL_PERFORMANCE_RESULTS: root fills after the sequential nine-run cohort. Keep raw traces in an artifact; summarize results and tradeoffs here. -->

**Initial nine-run cohort complete; movement-tail regression under investigation.** Three sequential fresh processes per revision give candidate versus starting-main medians of 1,534 versus 2,546 ms for first ground, and 8,460 versus 10,560 ms for full initial completion. Movement streaming P95 is 12.801 versus 10.421 ms and P99 is 25.228 versus 18.320 ms. Every run has zero coverage holes. The faster startup is not accepted as a complete performance repair while these tails regress. Full aggregation and the next measured correction will replace the pending table below; all original observations are retained.

| Revision | Runs | First visible ground | Nearby collider readiness | Full initial terrain + cave discovery | Movement P50 / P95 / P99 / worst | Peak working set / allocations |
| --- | ---: | --- | --- | --- | --- | --- |
| Pre-overhaul `4ef20db9` | 3 planned | Pending | Pending | Pending | Pending | Pending |
| Starting main `e6cee692` | 3 planned | Pending | Pending | Pending | Pending | Pending |
| Repair candidate — exact commit/PE to record | 3 planned | Pending | Pending | Pending | Pending | Pending |

Use the same [TerrainThroughputCheck.cs](../../tools/csharp/TerrainThroughputCheck.cs) in all three checkouts. It retains the saved render distance and production world/cave resources, caps workers at four, waits for current terrain and discovery completion, then flies 420 m at 35 m/s and waits for settling. It records startup and movement frame/streaming percentiles, process CPU time, sampled working set, allocations, canonical evaluations, cache/reuse counters, and coverage holes. Startup progress is sampled every 500 ms. Individual publication records are deduplicated by key/source/generation and captured at the startup-to-flight boundary; absent historical fields remain absent rather than becoming invented zeros.

The startup clock begins in the fixture's `_Ready` immediately before loading `main.tscn`. It measures scene generation, excluding process launch, resource import, and the separate `WorldStartup` shader warm-up. Nearby readiness checks nine visible fine tiles with enabled collision layers and nonnull heightfield shapes; the separate native tests supply actual physics-ray evidence. Frame percentiles use Godot `_Process(delta)`, not an uncapped monotonic callback-interval measurement. Streaming CPU wall time is measured separately. `terrain_complete_ms` records the first completed partition; `initial_complete_ms` records the current complete partition plus discovery and is the full-startup comparison endpoint.

The completed summary must discuss generation throughput **and** frame-time behavior, including any regression or remaining publication wait. Per-chunk `generation_ms`, `ready_to_publication_ms`, and `requested_to_publication_ms` should be reported separately. Headless process/streaming timings do not measure real GPU utilization or hardware FPS; software-renderer validation must remain identified as such.

## Diagnostics and reproduction

### Finding why a nearby tile is missing

Call `get_ring_progress()` on the live `ChunkTerrain` instance through the existing debug interface. Its on-demand snapshot includes:

| Question | Relevant fields |
| --- | --- |
| Is the request still current, and where is it relative to the player? | `generation`, `priority_focus`, per-ring anchors/progress, `pending_work` key/distance/priority/dependency group |
| Is it generating, preparing collision, or waiting to publish? | `job_stages`, `pending_work`, `pending_publication`, `publication_wait`, `seconds_since_publication` |
| Which local dependency is missing? | `pending_publication` missing keys/stages/ages, required-surface-dependency flag, current preparation state |
| Are cave jobs consuming capacity or is horizon work deliberately deferred? | `shared_worker_capacity`, `terrain_worker_allowance`, `cave_active_jobs`, `distant_surface_deferred`, `cave_interest` state/cover/required rim columns |
| Is reuse effective or work being cancelled? | `profile`, cache hits/misses/bytes, ground-cell cache counters, shared sample counts, prefetch and cancellation counters |
| Which stage is expensive? | Worker stage elapsed times, `main_stage_timings`, streaming timings, native preparation/attachment counters, GPU readback/upload/cache counters |
| Which renderer/settings produced the observation? | `renderer`, `display`, `shader_quality`, generation backend and GPU availability/failure fields |

The runtime keeps at most 256 recent per-chunk publication records. `generation_ms` includes native terrain collision preparation; `ready_to_publication_ms` ends after scene visibility and collision activation, not at early numerical acknowledgement. Cache hits are marked and do not acquire fictitious generation time. Formatting diagnostic dictionaries is on demand; no per-frame file logger was added. See [scheduling-verification.json](scheduling-verification.json) for the endpoint assertions.

### Capturing an interrupted launch

Startup prints the exact journal path under `user://diagnostics/terrain-startup-*.jsonl`. Records are flushed at initialization/teardown milestones and include sequence, last completed stage, elapsed time, process ID, renderer, display server, physics configuration, managed memory and working set. Each process owns a distinct journal; the newest sixteen and older active journals are retained. Preserve the relevant journal with the engine log, crash dump if available, seed/configuration, and whether the launch was embedded F5 or standalone.

The remaining Windows verification should exercise both launch modes, stop/restart while terrain and cave jobs are active, interrupt shader warm-up, and repeat with the same world and settings. A passing Linux restart or a last journal stage alone cannot identify a Windows native crash's cause.

### Running the targeted checks

Use a Godot 4.6.1 .NET executable and .NET 8. Restore, build with warnings treated as errors, and import resources before running checks. Keep the built assembly unchanged for each run so evidence can match the executed module to the PE on disk. These commands are from the repository root; set `GODOT_BIN` to the installed engine executable.

```bash
dotnet restore PredatorIsle.csproj --nologo
dotnet build PredatorIsle.csproj --no-restore --configuration Debug --nologo -warnaserror
"$GODOT_BIN" --headless --editor --path . --import --quit

"$GODOT_BIN" --headless --path . --audio-driver Dummy res://tools/csharp/migration_checks.tscn -- rings-only
"$GODOT_BIN" --headless --path . --audio-driver Dummy res://tools/csharp/terrain_collision_stream_check.tscn
"$GODOT_BIN" --headless --path . --audio-driver Dummy res://tools/csharp/migration_checks.tscn -- cave-streaming-repair-only
"$GODOT_BIN" --headless --path . --audio-driver Dummy res://tools/csharp/migration_checks.tscn -- cave-authority-only
"$GODOT_BIN" --headless --path . --audio-driver Dummy res://tools/csharp/terrain_restart_checks.tscn -- restart-cycles=24
"$GODOT_BIN" --headless --path . --audio-driver Dummy --max-fps 60 res://tools/csharp/terrain_flight_check.tscn -- frame-pacing frame-pacing-fixture warm audit-ground
"$GODOT_BIN" --headless --path . --audio-driver Dummy --max-fps 60 res://tools/csharp/terrain_flight_check.tscn -- five-layers
```

`cave-streaming-focused-only` provides a quick repeat of the focused repair/footprint checks but deliberately skips regeneration of the three original production-region golden cases; it is not a substitute for `cave-streaming-repair-only`. The live acceptance modes are `live-procedural-cave` and `live-cave-from-deep` on the same migration scene.

The material fixture requires a working graphical display and graphics readback; do not use `--headless`. Use `opengl3` for Compatibility and `vulkan` for Mobile/Forward+. For example:

```bash
PREDATOR_ISLE_TEST_RENDER_METHOD=gl_compatibility "$GODOT_BIN" --rendering-method gl_compatibility --rendering-driver opengl3 --path . --audio-driver Dummy --windowed --resolution 320x180 res://tools/csharp/terrain_material_distance.tscn
PREDATOR_ISLE_TEST_RENDER_METHOD=mobile "$GODOT_BIN" --rendering-method mobile --rendering-driver vulkan --path . --audio-driver Dummy --windowed --resolution 320x180 res://tools/csharp/terrain_material_distance.tscn
PREDATOR_ISLE_TEST_RENDER_METHOD=forward_plus "$GODOT_BIN" --rendering-method forward_plus --rendering-driver vulkan --path . --audio-driver Dummy --windowed --resolution 320x180 res://tools/csharp/terrain_material_distance.tscn
```

The optional `material-lod-baseline` scene argument requires `PREDATOR_ISLE_MATERIAL_BASELINE_ROOT` to point to a directory containing the complete original `shaders` tree exported from `e6cee692`. It loads the original includes separately from current shader helpers. The regular material fixture needs no historical export. Full mode inventories and CI commands are in the existing validation workflows; the compact JSON reports retain exact evidence identities rather than duplicating their large raw case arrays here.

## Remaining limits and unresolved provenance

- **Original Windows F5 crash:** Windows embedded and standalone execution were unavailable locally. Confirmed lifetime fixes and Linux evidence do not prove that crash's native cause or establish a Windows pass.
- **Live cave acceptance:** the unchanged deep entrance latency gate is unresolved in the evidence available to this draft. The dedicated paragraph above must be replaced with final measured surface/deep outcomes; an older successful run cannot certify the current candidate.
- **Hardware performance:** local rendered tests used software Mesa. Controlled headless comparisons and shader readbacks do not establish discrete/integrated target-GPU utilization, hardware FPS, or every supported driver.
- **Remaining LOD approximation:** coarse spatial derivative footprints still change material classification, particularly at steep Low-quality terrain. The original-control comparison demonstrates a reduction, not elimination. Mountain retains its legacy slope fallback.
- **Cross-halo append provenance:** no cross-halo append defect was demonstrated. Checks reject wrong-halo/stale-signature cache input and verify exact retained payloads for overlapping same-halo append. Retained patches do not carry a runtime bundle stamp, so those checks do not establish equivalent field/material provenance for every older retained cut combined with newly appended geometry from another discovery halo. This pre-existing unverified case is retained as a limit rather than a claimed root cause or a reason to invalidate canonical caches speculatively.
- **Finite fixture coverage:** the repository default seed is available; the reporter's local saved-world seed was not. The tests do not identify every reported black/blue face, certify unrestricted all-world traversal, or prove arbitrary long-duration memory stability. No cave design changes were made to bypass those limits.

## GitHub verification and integration record

<!-- FINAL_CI_AND_MERGE_RESULTS: root fills after the final checkpoint, PR checks, and requested integration. Do not infer merge from a local build or intermediate checkpoint. -->

**Pending final record.** Add the final development commit, PR URL, exact tested commit, applicable workflow run URLs and conclusions, artifact links, and final `main` integration commit/status. Preserve failed or platform-limited checks with their disposition. The published checkpoint links at the top establish recovery points; this section is the authority for final CI and integration status.

Relevant workflow definitions include [C# build validation](../../.github/workflows/godot-csharp-build.yml), [native validation](../../.github/workflows/terrain-native-validation.yml), [Vulkan validation](../../.github/workflows/terrain-vulkan-validation.yml), and [frame pacing](../../.github/workflows/terrain-frame-pacing.yml). Their final run results are intentionally not inferred from the local matrix.
