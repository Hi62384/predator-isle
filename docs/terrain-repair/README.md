# Terrain performance, streaming, rendering, and stability repair

The repair separates live terrain priorities from ring recentering, allows independent safe terrain publication, makes existing cave discovery resumable, and keeps material identity stable as shader detail fades. Native collision preparation and scene shutdown now have explicit ownership and cancellation boundaries. The verification below includes actual saved-world movement, native collision, interrupted restarts, and production-texture rendering.

**Checkpoint 13 status: hidden cave-border preparation and private cliff-reference cleanup.** Border classification now runs while the corresponding cave cell is hidden, then transfers only its compact, exact-source border record into the active cache. Cancellation, replacement, exposure and unrelated transactions preserve their existing ownership boundaries. A separate reproduced cliff-refresh defect retained 64 private native collection wrappers and 32 extra native references to each of six saved textures over sixteen unchanged reads. The two-file cleanup reduces both measurements to zero while preserving old public cache aliases, borrowed textures, custom/subclass dispatch and material values. [Border preparation evidence](cave-border-preparation-verification.json) · [Cliff lifetime comparison](cliff-refresh-lifetime-verification.json)

Build 37 passed **17 strict local native processes**, including complete canonical layouts, live cave entry and deep traversal, six headless and six rendered world restarts, flight, the existing turn/settle fixture, distance startup, 16,541 Compatibility material checks and one complete 420 m throughput integration. A further fresh six-process main/candidate cohort completed with clean native exits and exact input guards. Its standalone C# evidence validator passed **93 pure self-checks** and every existing numerical allowance. The measured streaming P95/P99 medians improve, but full generation is 1.3% slower, CPU time is 8.8% higher and sampled working set is 14.2% higher. **Simultaneous generation/frame improvement and native-crash acceptance remain open; passing allowances is not completion of the task.** [All six runs and limitations](performance-build37-verification.json)

Checkpoint 12's corrected Windows suite now passes **12/12** strict standalone processes. Its frame workflow still contains a flight process that passed 1,647 semantic assertions, then exited **139** with two leaked Jolt shape RIDs. Its six historical throughput processes exited cleanly, but the unchanged P99 allowance failed: 18.295 ms versus a 17.8664 ms maximum. These are checkpoint 12 results, separate from the later build 37 runtime. The isolated debugger cohort also completed all six fixed historical/checkpoint11 captures cleanly, yielding no fatal stack or crash-cause proof. [Checkpoint 12 CI](ci-checkpoint12-verification.json) · [Bounded native diagnostic](native-throughput-diagnostic-verification.json)

**Checkpoint 11 evidence remains separate.** That continuation added exact cave-border classification and fitting reuse, cache-free live entrance queries, and bounded diagnostics. Across builds 32 and 33, **23 of 24 strict local processes passed**. The remaining build 32 turn-and-settle process passed its semantic assertions, then exited 139 with one leaked Jolt shape. A fresh build 33 performance cohort stopped after its third process was rejected for an ObjectDB exit-leak warning; it has no accepted medians or allowance result. [Local process evidence](checkpoint11-local-verification.json) · [Incomplete performance cohort](performance-checkpoint11-verification.json)

The verified checkpoint 11 recovery point is [`ed550658e3e44e44a0da7ded630e9eb74fcf1623`](https://github.com/Hi62384/predator-isle/commit/ed550658e3e44e44a0da7ded630e9eb74fcf1623). Its latest CI observations pass C# compilation, cave quality, Vulkan, and all eleven strict frame-verification processes. Historical throughput stopped when the third `1ff1a3e` baseline process exited 139; there is no completed aggregate or third candidate result. Windows native CI passed eleven of twelve processes, with only the older platform-golden assertion failing. Linux native validation completed successfully: all 67 strict processes across 27 batches exited 0, with fresh reports and no error or leak signatures; all 677 guarded files match the published checkpoint. The overall native workflow remains failed because of the Windows assertion. [Checkpoint 11 CI evidence](ci-checkpoint11-verification.json)

Independent original-versus-candidate diagnostics pass on both Linux and Windows. They show that the cross-platform region `(0,0)` difference already exists in original `e6cee692`. The checkpoint 12 correction changes only exact platform baseline selection; build 34 passes the full and focused cave checks locally, and ordinary Windows CI now verifies the corrected suite. **Main remains unchanged; native stability, performance acceptance, stronger endpoint-settlement verification and original embedded-editor F5 verification remain open.** [Platform baseline proof and build 34](canonical-layout-platform-verification.json) · [Windows execution evidence](ci-checkpoint12-verification.json) · [Preserved checkpoint 10 outcomes](ci-checkpoint10-verification.json)

## Scope and recovery

| Item | Reference |
| --- | --- |
| Repository | [Hi62384/predator-isle](https://github.com/Hi62384/predator-isle) |
| Development branch | `dev/terrain-streaming-repair` |
| Target branch | `main`; final integration status is recorded below |
| Verified starting revision | [`e6cee6926a680ca4d77893204673d366150698a2`](https://github.com/Hi62384/predator-isle/commit/e6cee6926a680ca4d77893204673d366150698a2) |
| Immediate pre-overhaul comparison | [`4ef20db9581a622cb3b62d5e7ad74ba0f319fdc1`](https://github.com/Hi62384/predator-isle/commit/4ef20db9581a622cb3b62d5e7ad74ba0f319fdc1) |
| Published recovery checkpoints, verified on GitHub | [`e7d4018`](https://github.com/Hi62384/predator-isle/commit/e7d4018), [`2517466`](https://github.com/Hi62384/predator-isle/commit/2517466), [`fe56ee7`](https://github.com/Hi62384/predator-isle/commit/fe56ee7), [`2a8f483`](https://github.com/Hi62384/predator-isle/commit/2a8f483), [`2ad1e1f`](https://github.com/Hi62384/predator-isle/commit/2ad1e1f), [`0fdc765`](https://github.com/Hi62384/predator-isle/commit/0fdc765), [`0521a59`](https://github.com/Hi62384/predator-isle/commit/0521a59c559a393ae09b457aa5e81ffb955eca0f), [`b45c364`](https://github.com/Hi62384/predator-isle/commit/b45c36464b0dd290e33df0d55a9f9299517f8864), [`c47dca7`](https://github.com/Hi62384/predator-isle/commit/c47dca78ac754cab70c69e5d7935b832438ef14a), [`02a0535`](https://github.com/Hi62384/predator-isle/commit/02a05351d30a07bbcb7a902ec0674329dc23cffe), [`ed550658`](https://github.com/Hi62384/predator-isle/commit/ed550658e3e44e44a0da7ded630e9eb74fcf1623), [`a645d572`](https://github.com/Hi62384/predator-isle/commit/a645d5726873226d88ae516330cc3f7c8fc263a9) |
| Review | [Draft pull request #8](https://github.com/Hi62384/predator-isle/pull/8) |
| Separate diagnostic branch | `dev/terrain-native-diagnostics`, initial verified revision [`fab3261`](https://github.com/Hi62384/predator-isle/commit/fab3261); separate from repair acceptance |
| Debugger tooling branch | `dev/terrain-debugger-tools`, initial verified checkpoint [`632d105`](https://github.com/Hi62384/predator-isle/commit/632d105); the first package job failed, and later local initialization/ptrace limits are recorded below |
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

The later movement trace isolated another dependency inversion: completed terrain still counted as needing a numerical worker while awaiting its own clipped-parent collision. Its cave stream's one ordinary lane was occupied by a long entrance preview, so a ready native ticket waited 4,993.667 ms before 5.299 ms of actual work. Admission now reserves at most one existing free slot for an exact current publication dependency, before distant numerical refills and generic cave work. Urgent ground, numerical progress, single-worker fairness, all active cave jobs, native FIFO order, and stale-input guards remain enforced. In the build21 host trace, two such dependencies completed after 21.320 and 26.606 ms while the same preview was still running. The targeted suites passed 201,195 allocation/streaming checks and 123 actual parent/cell collision checks. These observations validate the dependency fix; they do not measure rendered FPS, guarantee a global thread count, or prove completion of the still-running preview. [Publication dependency evidence](publication-dependency-verification.json)

### Measured repeated work during movement

The initial cohort exposed a movement-tail regression despite faster startup. A separate diagnostic then measured a 58.861 ms `preview_seams` frame and repeated ownership decoding during parent-readiness retries. The seam stage includes fitting and mesh upload as well as extraction, so this does not assign its entire cost to one operation.

Parent comparison now inspects ownership geometry only for node identities added or removed in the current synchronous call. It retains no readiness result across frames; changed geometry, transforms and transaction preparation still have their existing validation. The exhaustive comparison oracle passes 1,944 cases. In the 300-owner, 32-retry fixture, calling-thread allocation falls from 14,692,280 to 2,162,432 bytes in the focused run; this is an isolated operation measurement, not the total process-allocation change.

Cave-border extraction now skips interior columns before reading mesh arrays and caches each retained source's ordered local boundary candidates. Exposed sides, world translation and terrain-cell splits are applied anew. The original geometry remains separate from the fitted display mesh, and source replacement or retirement releases the old cache. All 288 exact comparisons against the former native-array traversal pass, including large negative coordinates, every exposure mask, six cell sizes, replacement and ordering. Ground-payload membership and source geometry are immutable in the inspected production paths; live visual uniforms can still change.

A signed, covering canonical entrance request also retains its precise preparation intent while shared worker capacity is unavailable. Its detail demand, pending rim and retries remain active. The actual saved-spawn planner stays at 300 owners while waiting, and an actual joined rejection still forces the required 312-owner fallback, including twelve fine owners and four remasked parents. This does not assume that a foreign-halo bake can be reused or that the real canonical build succeeds. [Source contracts, exact results and preserved fixture failures](streaming-cost-verification.json)

### Cave execution, membership, and temporary boundaries

An individual discovery operation could previously generate a whole geological region before its budget was checked again. Existing formation, path, entrance-survey, and weathering operations now run as resumable stages, preserving their ordered numerical operations and random draws. Cancellation reaches discovery, field compilation, extraction, and GPU waits; incomplete regions cannot enter the canonical cache. Independent complete-region hashes from the original revision remain the output oracle. The later Linux and Windows captures each preserve exact original-versus-candidate payloads; build 34 selects only the independently verified original cohort for its exact runtime identity. A requested time slice remains a cooperative target: the full repair probe observed a 36.14 ms maximum slice, so this is not a hard real-time guarantee. See [investigation.md](investigation.md#cave-execution-and-underground-interest) and the full cave repair evidence identified in the test matrix.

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

## Configuration lifetime and allocation continuation

The cached-source constructor failure reproduced before the production fix with `Handle is not initialized` and a native released-GCHandle assertion. Per-world ownership alone did not cover the interval before a new terrain owner acquired its saved defaults. A tracked Godot owner now retains the finite 24-path saved configuration catalog and its persistent C# resource children, with native textures treated as leaves. It loads lazily, preserves exported overrides and independent clones, refreshes both existing Replace paths, and releases its private holders through the engine lifecycle. It adds no runtime GC. The focused regression passes 242 assertions, including eight changed-child refreshes with exact restoration, bounded current references, and zero retained Image views. The original full repair passes both traced and ordinary processes with the temporary diagnostic owner disabled. This supports the reproduced constructor fix; it does not prove the separate historical post-shutdown exit139 or original Windows F5 cause. [Exact owner evidence](saved-configuration-owner-verification.json)

A second real-world regression retained a stopped terrain wrapper and found its generated material still reachable. Terminal cleanup now drops generated materials, image/texture references, cache collections and scene-node aliases after workers and cave restoration finish. It preserves saved configuration, borrowed products and old returned collections. The failing control and six-cycle headless/rendered passes check the actual first world before the pre-existing test GC. Optional resources absent at that early stop are listed as unobserved. [Terminal ownership evidence](terminal-terrain-holder-verification.json)

Named allocation samples identified repeated priority-map/closure allocations and per-patch seam scratch. The new production implementation reuses private priority scratch and per-call seam buffers, retaining the original decisions and numerical operations. The C# comparison consumes the exact passing pre-change receipt and checks unchanged workload/order/channel hashes before requiring lower allocation:

| Focused operation, four warmed rounds | Before | After | Reduction |
| --- | ---: | ---: | ---: |
| Moving-priority ranks | 15,319,040 bytes | 77,824 bytes | 99.49% |
| Pending-lattice queue drain | 2,650,528 bytes | 96 bytes | 99.996% |
| Mixed-hit seam processing | 1,903,264 bytes | 1,518,752 bytes | 20.20% |
| All-hit seam processing | 502,304 bytes | 190,176 bytes | 62.14% |

The comparison passes 9,422 assertions, including late cancellation/recovery, exact retained product identity and populated/empty/cache-hit patch sequences. These calling-thread measurements do not establish whole-game frame-time or memory improvement. The fresh controlled cohort below remains a separate acceptance gate. [Allocation evidence and limits](allocation-hotspot-verification.json) · [Checkpoint9 CI](ci-checkpoint9-verification.json) · [Build27 local verification](checkpoint10-local-verification.json)

### Fresh build27 performance cohort

All six new processes pass exact input/PE checks, clean exit, unchanged 420 m route and zero coverage holes. Earlier cohorts remain separate. Median main → candidate results are first visible 1,688 → 1,542 ms, nearby 1,778 → 1,645 ms, complete generation 9,171 → 9,553 ms, streaming P95 10.483 → 11.187 ms, P99 18.076 → 19.333 ms and worst 30.534 → 51.421 ms. Working set is 796,024,832 → 927,145,984 bytes; total managed allocation is 1,779,922,624 → 1,826,881,608 bytes; process CPU is 44,640 → 48,430 ms. The existing numerical allowances pass, but these increases remain performance acceptance blockers. The focused allocation wins do not establish simultaneous whole-workload throughput/frame-time improvement. [All individual runs, medians, identities and limitations](performance-checkpoint10-verification.json)

## Seam fitting and live-proximity continuation

The exact worst moving frame in build 28 was 47.397 ms, including 20.390 ms of cave work and 24.579 ms in the broad preview-seam phase. Diagnostics, disabled by default, separated cold border extraction, profile sampling, vertex fitting and native upload. The record created six fitted meshes and changed 3,022 vertex heights; it did not support skipping fitting or publication. A later build 31 diagnostic completed the same 420 m route without holes. Its different publication time and position prevent treating the difference between individual frames as a controlled speedup.

The runtime now classifies immutable native cave vertices once during their existing border readback and retains ascending integer fitting indices on the existing active mesh record. Boundary tolerances, side and triangle order, normal thresholds, fitting math, source bytes, uploaded channels and materials are preserved. Replacement and retirement use the original cache lifecycle; decoded vertex and normal arrays are not newly retained. Private fitted-surface and fine-edge array wrappers are released after synchronous upload. The middle-preview wrapper that escapes its method remains owned by its existing record.

| Identical seam fixture | Baseline build 30 | Optimized build 31 | Change |
| --- | ---: | ---: | ---: |
| Cold border extraction plus fitting allocation | 6,285,120 bytes | 5,486,112 bytes | −12.713% |
| Cached fitting allocation | 33,214,464 bytes | 16,611,840 bytes | −49.986% |
| Fitting vertex visits | 345,612 | 104,064 | −69.890% |
| Repeated fitting normal-array decodes | 24 | 0 | Removed |

The strict comparison passes 806 checks and retains the prior 288 ordered native-border comparisons. The exact fitted vertex hash is unchanged. This synthetic cache adds 34,688 bytes of integer payload plus array headers. Cold classification itself allocates more, while measured combined extraction and fitting allocate less. The report preserves those tradeoffs and a later diagnostic slice with an observed GC pause. These controls establish exact output and operation-level allocation savings, without establishing whole-game timing or memory improvement. [Seam comparison and execution evidence](cave-border-fit-verification.json)

Live entrance queries now return immediately for an empty published cut and traverse live dictionaries without materializing key arrays or LINQ closures. They preserve the 96 m and 128 m radii, 64 m column geometry, whole-mouth key overlap, false-valued key presence, and same-count in-place mutations. The final overlap loop probes the published mask from each mouth's columns. This reduces probes in the fixed fixture with 64 published columns and two columns per mouth; a smaller partial published mask may require fewer probes in the original direction.

Across 256 warmed queries per scenario, allocation changes are 3,887,104 → 0 bytes for an empty published cut, 3,887,104 → 3,162,112 bytes without overlap, and 4,608,000 → 3,620,864 bytes for each published-distance scenario. The overlap reversal itself adds no further measured allocation savings. Builds 29 and 32 each pass 8,783 checks against the unchanged original oracle and baseline receipt. The 8,658 oracle comparisons already include the 12 live-mutation cases, which are not counted twice. No timing or speedup claim follows from these rows. [Three-build proximity evidence](cave-entrance-proximity-verification.json)

The frame diagnostics are enabled only by `terrain-thread-cpu`; normal execution creates no diagnostic frame or source set. Completed frames release their source set before serialization. Build 33 changes only `ChunkTerrainLifetime.cs` from build 32, clearing an unfinished optional diagnostic frame if an instrumented tick throws and the world stops before another tick. That exceptional-path ownership correction is not an identified native-crash fix. [Build 33 diagnostic scope](seam-diagnostic-build33-verification.json)

Moving border classification into hidden-cell staging was first tested in build 35, outside checkpoint 12's active runtime. Its texture-cleanup failure remains preserved and has not been attributed to prewarm. Checkpoint 13 includes those exact six prewarm files plus the separately reproduced private cliff-reference repair. Build 37 passes all 18 staged-border comparisons, the 288 original ordered-border comparisons, and the full 937-assertion comparison against the unchanged build 30 baseline. Exact fitted output and all uploaded channels/materials remain unchanged; the integer fitting-index payload is still 34,688 bytes. The later live, restart and complete controlled-cohort results are recorded without erasing the failed build 35 process. [Preparation, source boundaries and follow-up](cave-border-preparation-verification.json)

### Checkpoint 11 strict local results

| Exact-source process group | Strict result | Executed assembly SHA-256 prefix |
| --- | --- | --- |
| Build 32 focused comparisons and ownership checks | 5 of 5 passed | `b86592f3242c` |
| Build 32 broader regression | 13 of 14 passed; turn-and-settle failed native teardown | `b86592f3242c` |
| Build 33 targeted checks | 4 of 4 passed | `38e1da14f1e8` |
| Build 33 Compatibility rendered restart | Passed 150 checks over six cycles, with four startup interruptions and three shader-warm-up interruptions | `38e1da14f1e8` |

Together these are **23 passes from 24 strict processes across two separately identified builds**. The build 32 turn-and-settle report passed 3,240 semantic checks before exit 139 and one leaked `JoltShape3D` allocation. That process remains failed. The distinct build 29 live-surface crash occurred before a semantic result and also remains unresolved. Passing restarts and operation-level comparisons do not override either failure. [Exact local receipts, source guards and failed turn evidence](checkpoint11-local-verification.json) · [Build 29 live-surface failure](live-procedural-build29-crash-verification.json)

### Independent platform baselines and build 34

The isolated v2 diagnostic compiled exact original `e6cee692` and candidate `02a0535` sources with the identical probe. Both Linux processes and both Windows processes passed strict exit/log/source/loaded-assembly checks. Within each platform, all four complete region binaries and all 75 sampled terrain inputs matched original to candidate exactly. Across platforms, only production region `(0,0)` differs: both payloads are 172,428 bytes, with 513 differing bytes; Linux uses `C330EC…` and Windows uses `DCB33C…`. The synthetic payload and other two production regions are identical across platforms. Both environments used .NET 8.0.34 and the same official Godot 4.6.1 revision. The samples also differ across platforms, but these observations do not establish the numerical cause.

The test correction touches only [CaveCanonicalBaselines.cs](../../tools/csharp/CaveCanonicalBaselines.cs) and [CaveStreamingRepairChecks.cs](../../tools/csharp/CaveStreamingRepairChecks.cs). It selects exactly one OS/X64/Godot build/.NET 8.0.34 cohort, retains every Linux expected hash, and takes the Windows value from the independently executed original Windows payload. Complete SHA-256 and byte length must both match. Unsupported identities fail clearly; there is no tolerance, cross-platform hash allowlist, or fallback. The focused selector assertions reject unsupported keys, the other platform's origin hash, malformed hashes, and an incorrect payload length. Synchronous/sliced/cancelled byte comparisons and all three production-region checks remain intact.

Build 34 compiled with zero warnings or errors and unchanged source during compilation. Its 422-file source manifest is identified in the report; the executed assembly is `38aee156f8b5b5885564336b9baf23b0ccce1d3e70111956e0ce85e839630875`. Full repair passed **201,203** assertions and focused repair passed **201,195**, both with native exit 0 and clean logs, in a combined 17.030 seconds. Evidence records the exact selected key, original commit, PE/MVID/report identity, and expected lengths. The report preserves all 85 raw capture files in a verified compressed archive and both strict build 34 results. **Ordinary Windows CI on checkpoint 12 subsequently passed all twelve strict processes.** No generation algorithm, layout, canonical asset, or production runtime source changed. [Independent platform proof, raw captures and build 34](canonical-layout-platform-verification.json)

### Strict throughput controller

The former inline CI capture scanned a limited set of errors, inferred native zero from shell control flow, and skipped its automatic post-run input checks after an engine failure. The new C# controller owns the actual process and preserves its PID, native exit, complete stdout/stderr, parsed raw result and before/after input snapshots. It requires a clean joined exit, complete pipe drain, exactly one fresh full-route result, zero holes, finite comparison inputs, unchanged guarded inputs and no error, fatal or leak signatures before writing an accepted aggregate input. A failed process stops the cohort. Failed launches and termination-request errors also retain failure receipts and post-run guards.

The controller’s 74 self-checks cover clean capture and rejected leak, nonzero exit after semantic success, duplicate/malformed result, stale output, changed/added/deleted input, stale assembly, unsupported compile contract, override, timeout, memory-bound and launch-failure cases. These use temporary data and short-lived .NET children. In the real build 35 integration, Godot printed one complete 420 m result, reported six leaked texture RIDs, six late ImageTexture destruction errors and an ObjectDB leak during cleanup, and ultimately exited 0. The controller preserved all 1,272 unchanged input guards and withheld the accepted aggregate JSON. This is successful rejection evidence, not a passing game process or performance result; build 35’s six uncommitted prewarm changes are distinct from checkpoint 12’s runtime. An exact archived build 34 control then passed through the same controller with native exit 0, clean logs and all 1,270 guarded files unchanged. Its accepted result validates the positive capture path; one clean control and one failed build 35 process do not establish fault causality or comparative performance.

The fixture, historical CI revision, six-run order, 180-second deadline, aggregate calculations and numerical allowances are unchanged. The controller adds the existing runner’s standard 2-GiB sampled private-memory bound. It does not claim a loaded managed-module identity, exhaustive art-asset coverage, or a successful performance cohort. [Exact controller source, self-checks and integration failure](throughput-controller-verification.json)

### Incomplete build 33 performance cohort

The planned order was main 1, candidate 1, candidate 2, main 2, main 3, candidate 3. The first two processes produced individually validated JSON. The third printed one full 420 m result with zero observed holes, then emitted `ObjectDB instances leaked at exit`; strict validation rejected it. The launcher stopped, and the remaining three processes were not started.

The third native exit code is inferred as zero from the preserved sequential `set -euo pipefail` launcher reaching its validator, not from a separate fresh process receipt. Validation rejected the warning before its automatic post-run input checks. A later read-only check matched the saved build 33 assembly, all 421 source hashes, the fixture and all 31 configuration entries. That retrospective check does not replace the missing automatic receipt or make the rejected process acceptable. **There are no accepted cohort medians, allowance results or comparative performance claims.** The failed raw result, including its 107.187 ms worst streaming slice, is preserved alongside the two validated processes; no clean rerun substitutes for it. [Incomplete cohort evidence and input identities](performance-checkpoint11-verification.json)

## Preserved behavior and cache compatibility

- Physical terrain tiles remain **32 / 160 / 800 / 4,000 m**. Additional distance layers use the same 4 km tile size. Independent ring recenter thresholds, configured render distance, mesh subdivisions, collision coverage, and quality presets were retained.
- Live reprioritization does not recenter rings, change request generations, discard completed meshes, or invalidate immutable numerical products. Cached movement returns exercise zero new numerical jobs in the native collision fixture.
- Cave generation algorithms and intended layouts were not redesigned. Independent Linux and Windows original-versus-candidate captures each match one synthetic complete payload under seed 17, three active production-region complete payloads under seed 73921, and 75 terrain samples exactly. The cross-platform `(0,0)` difference is also present in the original revision; the test-only selector requires the full original hash and length for its exact verified platform identity. Canonical map serialization and cache-layout versions were retained. Ordinary Windows CI subsequently passed all twelve strict processes on checkpoint 12; this does not certify embedded-editor F5 or cross-platform bit identity. [Platform baseline evidence](canonical-layout-platform-verification.json)
- Surface and cave biomes, water and biome features, authority collision, renderer fallbacks, debug controls, and configuration remain part of the shared architecture. The tests cover representative production and controlled fixtures rather than claiming exhaustive exploration of every generated world.
- Runtime natural-mouth reservations can shrink only within the original canonical portal-cut mask. Recognized paired geological sweeps provide a conservative influence bound; legacy or unknown data retains its original rectangle. Retained runtime cells preserve their complete decoded payload; legacy material encoding is adapted as described below.

### Saved entrance material encoding

Strict startup verification exposed a technical compatibility issue after curvature changed to world-space units. All 21 saved entrances used the legacy fixed 64 m / 32-cell grid encoding: material component 62 divided by its 2 m step rather than the squared step. A diagnostic preserved the original failures and compared every serialized field. Multiplying only that component by 0.5 made all 21 complete payloads byte-identical to fresh generation: 617,456 float values across 172 atlases. Geometry, normals, other material lanes, collision, frontiers, water, padding and metadata already matched.

The loader now validates the original hash and exact binary codec, decodes a private graph, and applies a separately versioned material adapter. Missing version metadata denotes legacy encoding; newly created bakes declare version 2; current data stays identical and unknown or malformed versions are rejected. Repeated reads remain independent. No cave-layout signature, stored resource, generation algorithm or cache file was changed.

Build21 passed 134 focused adapter assertions and the whole-payload startup gate's 1,222 checks across nine regions, 21 entrances, 274 cells and 2,652,739 collision triangles. Both processes exited 0 without engine errors. All 30 saved map/entrance resources match starting main and checkpoint7. This is exact compatibility evidence for the current asset cohort and fixed legacy encoding contract, rather than a claim about arbitrary historical formats. [Entrance material compatibility evidence](entrance-material-compatibility-verification.json)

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
| Outer-distance completion and old-ground retention | Required outer layers completed; 25 retained ground cells checked 17,400 times; configured four-worker allowance and physical ring sizes retained | `785cfd7cb3db` | [core](core-verification.json) |
| Resumable cave repair and final footprints | 163,459 assertions passed on Linux; complete original production-region hashes executed and matched | `67b1cde3951c` | [scheduling footprint record](scheduling-verification.json), raw `csharp_check_cave-streaming-repair_latest.json` |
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

The two planned fresh deep processes and surface process pass on assembly `150ebe85fe9856547bad88f4e03ba5224eb768062c0373f63a6c80e58d887f5e` (build17). The deep fixture still starts beneath 371.326 m of actual rock cover and targets the same fourth eligible mouth. The original 3,000 ms limit after first visible ground is unchanged.

| Fresh process | First visible ground | Entrance published | Opening gap | Stable LOD frames / dropouts | Floor ready |
| --- | ---: | ---: | ---: | ---: | ---: |
| Deep, first | 1,829 ms | 4,091 ms | **2,262 ms** | 180 / 0 | 413 ms |
| Deep, repeat | 1,882 ms | 4,157 ms | **2,275 ms** | 180 / 0 | 348 ms |
| Surface | 315 ms | 856 ms | **541 ms** | 180 / 0 | 477 ms |

All three processes exit with code zero, no engine errors, and fresh reports matching the executed assembly. The surface process verifies solid-ground physics rays before the cut; its first fine collider appears at 316 ms. Frontier and completed-cell checks pass in each case. The earlier 3,060 ms failed repeat, diagnostic trace, build14 successes and other development failures remain in [cave-verification.json](cave-verification.json); they are not replaced by these later successes.

Build14's 24-cycle actual-world restart passes 520 assertions. Terrain work was active at all 24 stops and cave work at 12. Every cycle returned to two scene nodes, zero orphan nodes, and 148 native resources; the slowest shutdown was 333.09 ms. This exercises the current resource/disposal changes, separately from the earlier restart rows above. [Current restart evidence](restart-verification.json)

Build15 changes only the restart report's platform wording. Its two new launcher mappings pass focused repair (163,522 assertions) and cave lifetime (395 assertions), with exact assembly `e1599a4d19d9008b70cbb71b33dc59eca8dd7470387688a0cd624f892c2ead54`. These clean results do not explain the earlier exit139 and exit134 failures; stability acceptance remains blocked.

Build17 adds six headless and six Compatibility rendered world restarts, both with four startup interruptions; the rendered process also interrupts three shader warm-ups. Every cycle returns to two scene nodes, zero orphan nodes and 148 native resources. Maximum shutdown times are 299.85 ms headless and 122.06 ms rendered. Both processes exit cleanly with no engine errors; the rendered process stays within the unchanged 2 GiB sampled-private-memory bound. These are current Linux lifecycle observations, separate from build14's 24-cycle evidence and from Windows embedded execution. [Restart evidence](restart-verification.json)

### Continuation: terminal shutdown and build22

A regression that deliberately keeps a stopped cave streamer alive reproduced retained transaction, snapshot and material-cache references in build21. Parent terrain was restored and workers were joined, but the stream still retained one transaction record, one patch, its cut mask and its material cache. Terminal shutdown now drops those owner references after restoration and joins. It also releases completed generated/forecast products, map/configuration/host references and per-instance shader/palette caches. Shared dictionaries and borrowed Resources remain intact; transaction rollback remains a separate operation.

Build22's extended stopped-stream fixture passes 29 assertions without requiring collection to empty the holders. It checks shared successor records, masks, materials and shapes; valid borrowed resources; unchanged completed payload bytes; rejection of release before native work finishes; and repeated shutdown/release. This fixes the reproduced retention defect. Its connection to the earlier CI and finalizer failures remains unproven.

The game and strict runner build without warnings or errors. On game assembly `4a9032d0874117d43c8f5ea71a345a8426592b3d80c8ecb685b803186f623bfd`, focused encoding/streaming/integration/lifetime checks pass, as do full canonical streaming, 6,582,773 ring assertions, 2,476 resource-scope assertions and actual parent-native preparation. The default nonverbose flight, turn and distance-startup processes exit cleanly. Flight and turn record 4,986 physics samples with no misses, 22,689 ground samples with no holes, and 2,521/2,521 near-coverage frames. The turn crosses the 800 m recenter boundary and publishes 18 new 160 m tiles and three new 800 m tiles.

Those two flight routes record zero entrance-audit frames, so their clean exits are separate evidence from the committed-cut regression and dedicated cave traversal. Current live traversal, authority, restart outcomes and exact source/process identities are recorded in [terminal-shutdown-verification.json](terminal-shutdown-verification.json). The old CI failures remain in [frame-exit-verification.json](frame-exit-verification.json); these new controls do not retroactively turn them into passes.

### Continuation: cached constructors, middle-preview release, and journal sharing

The checkpoint8 native Linux failure is now reproduced locally. The earliest error occurs in Godot's `SwapGCHandleForType` while a real detached `ChunkTerrain` constructor or its generated default-property getter reloads saved configuration. The audited preceding phases do not explicitly dispose borrowed saved settings. This identifies a concrete cached-resource binding boundary before `_Ready`; it does not identify the individual fatal resource or explain every earlier shutdown failure.

A same-build control keeps five fixed saved configuration roots and their recursive storage graph alive across the existing repair sequence. Without the owner, build23 aborts after 5.63 s with released-handle errors. With it, the unchanged repair phases pass 201,205 assertions and the process exits 0 without engine errors. The separate 589-assertion ownership test spans eight actual detached-host creation/release intervals and deliberate test-only collections. It checks fixed identities, exact storage bytes, native reference counts, deep-clone independence, a constant 51-resource graph including six textures, and non-destructive owner release. The control also preloads resources and changes allocation timing; by itself, that pair supports the ownership hypothesis rather than proving a complete production fix. Its temporary owner ends when `Run` returns. The later production saved-configuration owner and its independent regressions are implemented and documented above in [saved-configuration-owner-verification.json](saved-configuration-owner-verification.json). These earlier instrumented durations are not performance measurements.

A different regression proves that `middleState` retained an obsolete render dictionary and cave transaction after `committedRender` changed. The pre-fix test fails its third assertion while deliberately keeping the host and borrowed native products alive. `ReleaseFlightReferences` now clears `middleState` alongside the other terminal references. Build24 passes all six regression assertions, including unchanged borrowed shape/material/mask resources and repeated release, without requiring collection. Existing resource-scope (2,476), stopped-cave-stream (29), and six-cycle restart checks also pass with clean exits. This fixes the demonstrated holder; its connection to CI exit139 remains unproven. Three fresh default nonverbose flight, turn and distance-startup processes also exit cleanly on build24: 4,959 physical samples with no misses, 22,644 ground samples with no holes, and 2,516/2,516 near-coverage frames. These routes contain no entrance-audit frames, and the clean local exits do not establish the cause or cure of intermittent CI teardown failures.

The earlier Windows restart failure was a fixture defect: its intentionally live writer permits readers, but `File.ReadAllText` does not reciprocally permit the existing writer on Windows. The fixture now opens an explicit `FileShare.ReadWrite` reader and verifies a flushed production append while that reader remains open, preserving the existing milestones and last stage. Linux six-cycle checks passed in builds 23 and 24. Windows standalone checkpoint 9 CI subsequently passed both live reader/writer assertions and six restart cycles with 144 checks; checkpoint 10 also passed its restart process with 216 checks. This closes the journal-sharing fixture issue, without certifying embedded F5 behavior or the independent native failures. [Original journal controls](lifetime-continuation-verification.json) · [Windows checkpoint 9 evidence](ci-checkpoint9-verification.json) · [Windows checkpoint 10 evidence](ci-checkpoint10-verification.json)

### Actual editor launch attempts

Three actual Linux editor attempts reached environmental blockers before any game process was observed. The first was blocked by a hidden Blender-import configuration dialog during filesystem scanning. The next failed on unavailable D-Bus autolaunch. An authenticated private loopback D-Bus session resolved the bus connection, but the third attempt failed on the missing desktop portal's appearance setting. Pinned Godot 4.6.1 source calls that portal setting independently of the theme preferences, so changing those preferences does not remove the query. Forced cleanup and resulting errors remain recorded as failures; all modified preferences/project state were restored exactly. Windows local access was unavailable. These attempts neither reproduce nor fix the original F5 game crash. [Editor evidence and source references](editor-f5-verification.json)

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

**Initial nine-run cohort complete; movement-tail regression under investigation.** The candidate is [`0fdc765`](https://github.com/Hi62384/predator-isle/commit/0fdc765ca3e755465526d78002301f5142d925d4), executed assembly `e1599a4d19d9008b70cbb71b33dc59eca8dd7470387688a0cd624f892c2ead54`. All nine fresh processes exited cleanly and recorded zero coverage holes over the full 420 m route. Values below are medians of three runs; startup ranges are minimum–maximum. Full rows, hashes, protocol, and limitations are in [performance-verification.json](performance-verification.json).

| Revision | Runs | First visible ground, ms | Nearby collider readiness, ms | Full initial terrain + discovery, ms | Movement streaming P50 / P95 / P99 / worst, ms | Sampled peak working set / total process allocations |
| --- | ---: | --- | --- | --- | --- | --- |
| Pre-overhaul `4ef20db9` | 3 | 2,471 (2,054–2,492) | 2,620 (2,166–2,742) | 10,911 (10,398–11,249) | 0.221 / 13.391 / 28.367 / 50.902 | 666.4 MiB / 2.024 GiB |
| Starting main `e6cee692` | 3 | 2,546 (1,836–3,128) | 2,647 (1,903–3,228) | 10,560 (9,997–10,600) | 0.476 / 10.421 / 18.320 / 32.547 | 766.2 MiB / 1.690 GiB |
| Candidate `0fdc765` | 3 | 1,534 (1,479–2,221) | 1,593 (1,578–2,271) | 8,460 (8,246–9,973) | 0.654 / 12.801 / 25.228 / 49.375 | 844.9 MiB / 1.825 GiB |

Relative to starting main, the candidate improves first ground by 39.7%, nearby collider readiness by 39.8%, and full initial completion by 19.9%. It also regresses movement streaming P95 by 22.8%, P99 by 37.7%, median worst streaming time by 51.7%, sampled peak working set by 10.3%, and total process allocations by 8.0%. Process CPU time decreases only 2.0% (45.85 to 44.92 seconds). These tradeoffs remain visible: the faster startup is not a complete simultaneous throughput-and-frame-time repair.

The baseline plans finish startup with 300 owners; the candidate finishes with 312, including twelve additional 32 m owners around one nearby canonical entrance and four numerically reused 160 m parent remasks. All three revisions finish the movement route at 299 requested owners and retain the 60 km view width. The candidate therefore did not obtain its startup gain by requesting fewer owners or reducing detail. Capacity-deferred canonical preparation exposes a possible unnecessary-refinement path in source, but this cohort does not record the private admission/cache outcomes needed to assign the twelve owners or a measured time penalty to that particular branch.

Per-chunk diagnostics are available only in the candidate revision. For movement, the medians of each run's P50/P95/P99 are 33.486/71.419/90.621 ms for generation, 201.930/697.080/862.090 ms from ready to publication, and 232.878/1,042.217/1,261.498 ms from request to publication. These describe the bounded observed record window, including dependency and budget waits; missing historical metrics remain absent. Headless engine-delta P95 is approximately 16.67 ms in every cohort because this is a capped run, and is not evidence of improved target-GPU FPS.

Use the same [TerrainThroughputCheck.cs](../../tools/csharp/TerrainThroughputCheck.cs) in all three checkouts. It retains the saved render distance and production world/cave resources, caps workers at four, waits for current terrain and discovery completion, then flies 420 m at 35 m/s and waits for settling. It records startup and movement frame/streaming percentiles, process CPU time, sampled working set, allocations, canonical evaluations, cache/reuse counters, and coverage holes. Startup progress is sampled every 500 ms. Individual publication records are deduplicated by key/source/generation and captured at the startup-to-flight boundary; absent historical fields remain absent rather than becoming invented zeros.

The startup clock begins in the fixture's `_Ready` immediately before loading `main.tscn`. It measures scene generation, excluding process launch, resource import, and the separate `WorldStartup` shader warm-up. Nearby readiness checks nine visible fine tiles with enabled collision layers and nonnull heightfield shapes; the separate native tests supply actual physics-ray evidence. Frame percentiles use Godot `_Process(delta)`, not an uncapped monotonic callback-interval measurement. Streaming CPU wall time is measured separately. `terrain_complete_ms` records the first completed partition; `initial_complete_ms` records the current complete partition plus discovery and is the full-startup comparison endpoint.

Runs used the same fixture SHA-256 `17328028636535855599711b86c149f80af6aac4c2cdc367faac493e11d17b6d` and ran sequentially without overlapping engines, builds, or rendered checks. Resources were already imported, each process was fresh, and the OS filesystem cache was not flushed. The first four baseline runs have cohort-level identity notes; later runs have per-process pre/post file hashes. Exact identity limitations, including a corrected malformed hash transcription, are retained in the report. Three observations per revision are descriptive measurements, not a statistical guarantee for every machine.

### Follow-up after the measured cost fixes

The separate six-run cohort alternates three build17 candidates with three fresh starting-main controls, preserving the same fixture, configuration, worker cap and 420 m route. All six processes exit cleanly with zero holes. Each has exact pre/post PE, fixture and configuration hashes; the candidate's compiled-source manifest was captured before measurement and verified unchanged afterward. The original nine observations are preserved in their original report. [Complete follow-up data and identities](performance-followup-verification.json)

| Revision | First visible ground, ms | Nearby collider readiness, ms | Full initial terrain + discovery, ms | Movement streaming P50 / P95 / P99 / worst, ms | Sampled peak working set / total process allocations |
| --- | --- | --- | --- | --- | --- |
| Starting main `e6cee692`, three fresh controls | 1,812 (1,577–2,246) | 1,877 (1,646–2,331) | 10,283 (9,075–10,488) | 0.497 / 11.468 / 17.236 / 32.043 | 767.8 MiB / 1.680 GiB |
| Candidate build17, three fresh processes | 1,511 (1,465–2,084) | 1,596 (1,515–2,134) | 9,173 (8,068–10,196) | 2.664 / 11.327 / 18.949 / 44.749 | 893.2 MiB / 2.051 GiB |

Values remain medians, with startup minimum–maximum ranges. Compared with these contemporaneous controls, first ground improves 16.6%, nearby readiness 15.0%, and full initial completion 10.8%. Movement P95 improves 1.2%, but P99 increases 9.9%, median worst time 39.7%, sampled working set 16.3%, total allocations 22.0%, and process CPU time 8.2% (46.25 to 50.03 seconds). Two candidate runs spend roughly seven seconds with the final terrain generation ready but waiting for parent/cave publication, repeatedly executing readiness work. This remaining dependency and allocation cost is under investigation; the result does not establish a complete simultaneous performance repair.

The median worst seam stage decreases from 39.07 ms in the earlier candidate cohort to 18.60 ms here, while readiness retry counts vary markedly. This is a combined, noncontemporaneous candidate comparison, so it does not isolate the seam cache's contribution. Every new candidate still requests 312 initial owners and every new baseline 300; all finish at 299 owners and retain the 60 km view width. The capacity-intent fix therefore does not eliminate the observed 312-owner startup outcome. This workload does not record which cache/build branch produced that refinement.

The report also applies the existing CI ratio/additive allowances to the local starting-main medians as a separate diagnostic calculation. Those allowances pass, but the actual historical-`1ff` CI comparison has not run and uses different baseline settings. A local allowance pass does not erase the P99, memory, allocation or worst-frame increases above and is not overall performance acceptance.

### Third controlled cohort after the dependency fix

Six additional fresh processes compare build22 with starting main: three runs per revision, in order main/candidate/candidate/main/main/candidate. The fixture, world, render distance, quality, core settings and numerical allowances remain unchanged. Every process exits 0 with no engine errors and no uncovered samples; sources, assemblies and configurations are verified through the cohort. Earlier cohorts remain separate and unchanged.

| Median measurement | Starting main | Build22 | Change |
| --- | ---: | ---: | ---: |
| First visible terrain | 2,376 ms | 1,597 ms | −32.8% |
| Nearby terrain ready | 2,443 ms | 1,649 ms | −32.5% |
| Complete initial load | 10,425 ms | 9,779 ms | −6.2% |
| Streaming P50 | 0.486 ms | 0.596 ms | +22.6% |
| Streaming P95 | 10.088 ms | 9.483 ms | −6.0% |
| Streaming P99 | 15.932 ms | 16.748 ms | +5.1% |
| Worst streaming slice per run | 24.478 ms | 43.087 ms | +76.0% |
| Sampled peak working set | 758.2 MiB | 903.3 MiB | +19.1% |
| Managed process allocations | 1,818.3 MB | 1,974.3 MB | +8.6% |
| Process CPU time | 46.25 s | 48.76 s | +5.4% |

The local median comparison passes the existing numerical CI allowances. **Worst spikes and memory remain regressions requiring further investigation; this is not full performance acceptance.** The worst-slice row is the median of three per-process maxima, not an overall maximum or a percentile. Configured `peak_workers` is not a global thread measurement: the pipeline intentionally permits one bounded concurrent publication task in addition to ordinary shared capacity when capacity exceeds one.

These are actual main-thread streaming wall times in the existing capped headless fixture, not rendered hardware FPS. Three observations are descriptive, and several combined changes prevent assigning the improvements to a single operation. Full raw results, min/max ranges, stage counters, source identities and unchanged allowance calculations are in [performance-checkpoint8-verification.json](performance-checkpoint8-verification.json).

### Sampled allocation attribution

A separate file-based .NET diagnostic recovered named C# stacks for 14,526 of 14,532 allocation samples; 99.11% of sampled byte weight includes a project frame. The parsed prefix associates roughly 23.19 MB with live priority reranking and 10.31 MB with pending-lattice scans on the scene thread. The latter samples occur during loading, so they do not explain the movement tail. Worker seam normalization/stitching also repeatedly allocates per-patch containers. Those samples identified the priority-map, pending-scan and per-call seam-buffer changes now implemented and measured in [allocation-hotspot-verification.json](allocation-hotspot-verification.json). The capture remains evidence from the earlier source state, not a post-change allocation measurement.

Large sampler and cave-extraction rows also occur in source unchanged from starting main, so absolute allocation weight is not evidence of a regression. Allocation ticks are sampled weights, not an exact object census. Both captured files end without a valid closing sequence; the decoder preserves partial-EOF status and unresolved frames rather than repairing the files or claiming complete rundown. The first verbose capture also overlaps a decoder build and has severe instrumentation overhead; neither capture enters an acceptance cohort. Exact identities, actual caller stacks, thread/depth accounting and correlation limits are in [allocation-profile-verification.json](allocation-profile-verification.json).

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

Use a Godot 4.6.1 .NET executable and .NET 8. The canonical original-baseline checks currently support only the independently verified official Godot 4.6.1 build on Linux/Windows X64 with .NET 8.0.34; an unmeasured identity fails explicitly. Restore, build with warnings treated as errors, and import resources before running checks. Keep the built assembly unchanged for each run so evidence can match the executed module to the PE on disk. These commands are from the repository root; set `GODOT_BIN` to the installed engine executable.

```bash
dotnet restore PredatorIsle.csproj --nologo
dotnet build PredatorIsle.csproj --no-restore --configuration Debug --nologo -warnaserror
bash .github/scripts/import-godot.sh "$GODOT_BIN" . data/ci-godot-import.log
dotnet build tools/csharp-runner/PredatorIsle.Checks.csproj --nologo -warnaserror
dotnet run --project tools/csharp-runner/PredatorIsle.Checks.csproj --no-build -- cave-material-encoding cave-stopped-stream terrain-stopped-flight-references cave-saved-configuration cave-entrance-proximity cave-border-fit

"$GODOT_BIN" --headless --path . --audio-driver Dummy res://tools/csharp/migration_checks.tscn -- rings-only
"$GODOT_BIN" --headless --path . --audio-driver Dummy res://tools/csharp/terrain_collision_stream_check.tscn
"$GODOT_BIN" --headless --path . --audio-driver Dummy res://tools/csharp/migration_checks.tscn -- cave-streaming-repair-only
"$GODOT_BIN" --headless --path . --audio-driver Dummy res://tools/csharp/migration_checks.tscn -- cave-authority-only
"$GODOT_BIN" --headless --path . --audio-driver Dummy res://tools/csharp/terrain_restart_checks.tscn -- restart-cycles=24
"$GODOT_BIN" --headless --path . --audio-driver Dummy --max-fps 60 res://tools/csharp/terrain_flight_check.tscn -- frame-pacing frame-pacing-fixture warm audit-ground
"$GODOT_BIN" --headless --path . --audio-driver Dummy --max-fps 60 res://tools/csharp/terrain_flight_check.tscn -- five-layers
```

The Linux import helper temporarily disables the unused Blender authoring importer, rejects engine errors even after exit 0, and restores the exact original project file before runtime checks. Windows CI uses the corresponding reviewed PowerShell sequence. The strict C# runner checks fresh reports, process exits, engine errors, assembly identity and bounded memory together for its registered modes.

`cave-streaming-focused-only` provides a quick repeat of the focused repair/footprint checks but deliberately skips regeneration of the three original production-region golden cases; it is not a substitute for `cave-streaming-repair-only`. The live acceptance modes are `live-procedural-cave` and `live-cave-from-deep` on the same migration scene.

The material fixture requires a working graphical display and graphics readback; do not use `--headless`. Use `opengl3` for Compatibility and `vulkan` for Mobile/Forward+. For example:

```bash
PREDATOR_ISLE_TEST_RENDER_METHOD=gl_compatibility "$GODOT_BIN" --rendering-method gl_compatibility --rendering-driver opengl3 --path . --audio-driver Dummy --windowed --resolution 320x180 res://tools/csharp/terrain_material_distance.tscn
PREDATOR_ISLE_TEST_RENDER_METHOD=mobile "$GODOT_BIN" --rendering-method mobile --rendering-driver vulkan --path . --audio-driver Dummy --windowed --resolution 320x180 res://tools/csharp/terrain_material_distance.tscn
PREDATOR_ISLE_TEST_RENDER_METHOD=forward_plus "$GODOT_BIN" --rendering-method forward_plus --rendering-driver vulkan --path . --audio-driver Dummy --windowed --resolution 320x180 res://tools/csharp/terrain_material_distance.tscn
```

The optional `material-lod-baseline` scene argument requires `PREDATOR_ISLE_MATERIAL_BASELINE_ROOT` to point to a directory containing the complete original `shaders` tree exported from `e6cee692`. It loads the original includes separately from current shader helpers. The regular material fixture needs no historical export. Full mode inventories and CI commands are in the existing validation workflows; the compact JSON reports retain exact evidence identities rather than duplicating their large raw case arrays here.

## Remaining limits and unresolved provenance

- **Original Windows F5 crash:** actual embedded-editor play, stop and restart remain unverified. Windows standalone CI now passes the journal-reader and restart fixture, but does not certify embedded F5 or rendered Windows behavior. Three actual Linux editor attempts were blocked before a game process launched by editor environment dependencies. [Editor attempts](editor-f5-verification.json) · [Latest Windows CI evidence](ci-checkpoint12-verification.json)
- **Native and finalizer failures:** the saved-configuration owner and private cliff-reference repairs each have reproduced failing controls and passing focused regressions. They do not establish the cause of the older `Dictionary.Finalize` failure, checkpoint 10 flight/turn exits, pre-result build 29 live-surface crash, build 32 turn exit139, build 33 ObjectDB leak, or checkpoint 12 flight exit139 with two leaked Jolt shapes. Build 35's texture-cleanup failure also remains preserved. All17 build37 prerequisite processes and its three fresh candidate comparison processes exited cleanly; the isolated six-process debugger cohort produced no fatal stack. These finite passes do not erase the intermittent native failures. [Cliff repair and current runs](cliff-refresh-lifetime-verification.json) · [Checkpoint12 flight failure](ci-checkpoint12-verification.json) · [Native diagnostic](native-throughput-diagnostic-verification.json)
- **Windows platform-baseline follow-up:** ordinary checkpoint 12 Windows validation now passes all twelve strict processes, including full repair, focused repair and six standalone restarts. The independent four-region/75-sample original proof and exact platform selector remain enforced. These results do not certify all-world cross-platform numerical identity or embedded-editor F5. [Windows execution](ci-checkpoint12-verification.json) · [Independent original proof](canonical-layout-platform-verification.json)
- **Performance acceptance:** the fresh build37 cohort has six clean, independently validated captures and passes the six unchanged numerical allowances. Main/candidate medians are full initial generation8899/9016ms, P9510.580/9.811ms and P9917.749/16.801ms. Generation, worst streaming slice, CPU and memory still increase; three observations per side do not establish simultaneous generation/frame improvement or long-duration behavior. Earlier complete and incomplete cohorts remain separate. Checkpoint12's historical CI also completed six clean captures but failed its P99 allowance; its original1ff extent/renderer settings and63-owner workload differ from the local e6 counterpart. [Current complete cohort](performance-build37-verification.json) · [Checkpoint12 historical comparison](ci-checkpoint12-verification.json) · [Preserved incomplete build33 attempt](performance-checkpoint11-verification.json)
- **Endpoint settlement oracle:** the unchanged throughput fixture can report zero settlement time before the terminal position receives a terrain tick. The existing turn fixture waits for a later tick, but source review identified a possible stale-plan acceptance when planning is deferred while an older upload commits. Previous assertion passes are retained with their original scope. A separate stronger check of the actual endpoint layout, requested/committed ownership, consecutive completed ticks and physical coverage is being prepared; no current result is relabeled as that stronger proof.
- **Hardware performance:** local rendered tests used software Mesa. Controlled headless comparisons and shader readbacks do not establish discrete or integrated target-GPU utilization, hardware FPS, or every supported driver.
- **Remaining LOD approximation:** coarse spatial derivative footprints still change material classification, particularly at steep Low-quality terrain. The original-control comparison demonstrates a reduction, not elimination. Mountain retains its legacy slope fallback.
- **Cross-halo append provenance:** no cross-halo append defect was demonstrated. Checks reject wrong-halo or stale-signature cache input and verify exact retained payloads for overlapping same-halo append. Retained patches do not carry a runtime bundle stamp, so those checks do not establish equivalent field and material provenance for every older retained cut combined with newly appended geometry from another discovery halo. This pre-existing unverified case remains a limit; it does not justify speculative canonical-cache invalidation.
- **Finite fixture coverage:** the repository default seed is available; the reporter's local saved-world seed was not. The tests do not identify every reported black or blue face, certify unrestricted all-world traversal, or prove arbitrary long-duration memory stability. No cave design changes were made to bypass those limits.

## GitHub verification and integration record

<!-- FINAL_CI_AND_MERGE_RESULTS: root fills after the final checkpoint, PR checks, and requested integration. Do not infer merge from a local build or intermediate checkpoint. -->

### Checkpoint7: completed validation, no merge

The tested development head is `0521a59c559a393ae09b457aa5e81ffb955eca0f`, through pull request #8. GitHub tested PR merge revision `113508c`; its game assembly has SHA256 `439abe019e5ebd478c72adca679fb118baa8681309ffa164e63aad0e430ada84` and MVID `1d076921-875f-41e3-957e-353f8513ee82`. Starting `main` remains `e6cee6926a680ca4d77893204673d366150698a2`; there is no integration commit.

| Workflow | Recorded result |
| --- | --- |
| [C# build](https://github.com/Hi62384/predator-isle/actions/runs/46584355286) | Passed. |
| [Frame pacing and throughput](https://github.com/Hi62384/predator-isle/actions/runs/46584355277) | Historical-baseline throughput passed. Production flight assertions passed but native-resource errors failed the runner; turn assertions passed but the process exited 139 after shutdown. Overall failed. |
| [Vulkan validation](https://github.com/Hi62384/predator-isle/actions/runs/46584355266) | All six jobs passed, including Mobile and Forward+ terrain and ordinary/mixed cave rendering. |
| [Cave validation](https://github.com/Hi62384/predator-isle/actions/runs/46584355300) | Extended survey, live collision and export passed. Strict startup-bake comparison failed. Overall failed. |
| [Native validation](https://github.com/Hi62384/predator-isle/actions/runs/46584355315) | Linux validation passed. Windows builds passed; import failed on unavailable Blender configuration, so Windows runtime steps were skipped. Overall failed. |

The throughput workflow compared against historical revision `1ff1a3e442d60d494f7ef89961827d5c12ad5b9a`, which requested 63 patches and a different actual extent. It did not compare against starting `main`'s 299-patch architecture. The separate local comparisons above retain their own fixtures, identities and conclusions.

The flight failure reported 28 Jolt shapes, 26 dummy textures, four meshes, five materials, one shader and 41 resources still in use at exit. The turn failure occurred after its semantic report and completed shutdown journal, with no native backtrace. Two later verbose Linux controls exited cleanly; they do not explain or resolve either failure. Full job/artifact identities and the bounded follow-up evidence are in [ci-checkpoint7-verification.json](ci-checkpoint7-verification.json) and [frame-exit-verification.json](frame-exit-verification.json).

**Final acceptance and integration remain pending.** Preserve these failed and platform-limited outcomes when adding later checkpoint results. A clean local process, a compilation, or a successful individual CI job is not a complete stability or performance acceptance result.

Relevant workflow definitions include [C# build validation](../../.github/workflows/godot-csharp-build.yml), [native validation](../../.github/workflows/terrain-native-validation.yml), [Vulkan validation](../../.github/workflows/terrain-vulkan-validation.yml), and [frame pacing](../../.github/workflows/terrain-frame-pacing.yml). Their final run results are intentionally not inferred from the local matrix.

### Checkpoint8: completed validation, no merge

GitHub verified development head `b45c36464b0dd290e33df0d55a9f9299517f8864`, tree `bdd850b91a889cda5398dbf94c1a35556512f68b`, and parent `0521a59c559a393ae09b457aa5e81ffb955eca0f`. Pull request #8 tested merge revision `dbb3907b01bf1858756e99340c2428fdc73d7145`. Linux test assembly SHA256 is `f3369aec23c69581012b6ac4d7e6f3040ae3d604833a114cad7629886ba67c90`; Windows assembly SHA256 is `1e90c74c7a07d12580f7d75ff5f1e7119a0e77af8a48fe620a7d891652423ef2`. Both use .NET 8.0.34.

| Workflow | Recorded result |
| --- | --- |
| [C# build](https://github.com/Hi62384/predator-isle/actions/runs/46596763144) | Passed. |
| [Cave quality/live verification](https://github.com/Hi62384/predator-isle/actions/runs/46596763212) | Passed, including the strict saved-payload comparison repaired by the versioned material adapter. |
| [Vulkan validation](https://github.com/Hi62384/predator-isle/actions/runs/46596763186) | All six jobs passed. |
| [Frame pacing and throughput](https://github.com/Hi62384/predator-isle/actions/runs/46596763141) | Historical-baseline throughput passed. Flight and turn exited 139 after successful semantics and completed shutdown; distance startup passed. Overall failed. |
| [Native Linux/Windows validation](https://github.com/Hi62384/predator-isle/actions/runs/46596763156) | Imports passed on both platforms. Linux passed 60/61 processes; full cave repair aborted 134. Windows passed 4/5 processes; six restart cycles completed before the final journal read failed. Overall failed. |

The flight report has 1,665 physical samples with no misses, 6,453 ground samples with no holes, and 717/717 near-coverage frames, yet native teardown reported leaked Jolt shapes and a missing physics-server singleton. Turn reports 3,339 physical samples with no misses, 16,074 ground samples with no holes, and 1,786/1,786 near-coverage frames, then native shape/texture/material/shader leaks and exit139. Both have zero entrance-audit frames. Their passing semantic reports do not override the failed native process exits. The full cave repair fatal occurs before its semantic report.

[ci-checkpoint8-verification.json](ci-checkpoint8-verification.json) preserves completed job results, downloaded artifact hashes, actual process receipts, errors and platform distinctions. The three controlled local performance cohorts remain separate from the historical-baseline throughput gate. `main` has not been merged.


### Checkpoint 10: final recorded CI outcomes, no merge

The published recovery point is [`02a05351d30a07bbcb7a902ec0674329dc23cffe`](https://github.com/Hi62384/predator-isle/commit/02a05351d30a07bbcb7a902ec0674329dc23cffe). The completed workflow metadata and available per-process artifacts have the following outcomes; cancelled or failed work is not counted as verified. These results precede the local checkpoint 11 continuation above.

| Workflow | Recorded result |
| --- | --- |
| [C# build](https://github.com/Hi62384/predator-isle/actions/runs/46613437081) | Passed. |
| [Native validation](https://github.com/Hi62384/predator-isle/actions/runs/46613437067) | Linux passed, including the previously failing full cave and active-world step. Windows passed 9 of 10 strict processes, including ownership and restart; the full cave process failed its production-layout golden assertion. Overall failed. |
| [Vulkan validation](https://github.com/Hi62384/predator-isle/actions/runs/46613437156) | Passed. |
| [Frame pacing and throughput](https://github.com/Hi62384/predator-isle/actions/runs/46613437145) | The historical-baseline throughput job passed. Frame validation passed 9 of 11 strict processes; flight and turn exited 139 after semantic success. Overall failed. |
| [Cave quality and live validation](https://github.com/Hi62384/predator-isle/actions/runs/46613436999) | Cancelled; the uncompleted workflow is not accepted as verified. |

[ci-checkpoint10-verification.json](ci-checkpoint10-verification.json) preserves the exact platform assemblies, receipts, errors and source boundaries. The passing Windows journal and configuration-owner checks close those specific verification questions. They do not turn the separate production-hash or native-teardown failures into passes. The successful historical-baseline throughput job also does not replace the fresh-main cohorts or the rejected build 33 attempt.

### Separate native diagnostics: recovery preserved, causes still open

On `dev/terrain-native-diagnostics`, isolated revision [`fab3261`](https://github.com/Hi62384/predator-isle/commit/fab3261) ran the Linux GDB flight and turn controls with exit 0 and zero captured fatal signals. They did not reproduce the crashes or produce a fatal backtrace. The first Windows payload-comparison probe failed while accessing `Assembly.Location`, before any region generation. The corrected v2 probe then passed strictly on both Linux and Windows, with exact original-versus-candidate payloads on each platform. Those completed platform results and the later test-only correction are recorded separately from the preserved v1 failure. [Original diagnostic receipts](native-diagnostic-followup-verification.json) · [Completed platform proof](canonical-layout-platform-verification.json)

The separate `dev/terrain-debugger-tools` branch preserves its initial checkpoint [`632d105`](https://github.com/Hi62384/predator-isle/commit/632d105). [Tooling workflow 46627507735](https://github.com/Hi62384/predator-isle/actions/runs/46627507735) failed while parsing package-owner metadata and produced no usable bundle. Later private GDB initialization passed locally, but a separate local ptrace capability probe was denied. No Godot native capture followed, and no workaround was attempted. A clean CPU/verbose control and failure to repeat the exit leak do not identify or cure the preserved native faults. [Diagnostic capability and exact limits](native-diagnostic-capability-verification.json)

### Checkpoint 11: published recovery and latest CI observation

Recovery commit [`ed550658e3e44e44a0da7ded630e9eb74fcf1623`](https://github.com/Hi62384/predator-isle/commit/ed550658e3e44e44a0da7ded630e9eb74fcf1623) is published and verified on `dev/terrain-streaming-repair`. These observations precede publication of the build 34 test-only baseline correction and do not replace the earlier failed evidence.

| Checkpoint 11 check | Latest recorded outcome |
| --- | --- |
| C# compilation | Passed. |
| Cave quality and live validation | Passed. |
| Vulkan validation | Passed. |
| Frame verification | All eleven strict processes passed with native exit 0. |
| Historical throughput | Failed when baseline run 3 at `1ff1a3e` exited 139 after producing its 420 m result. That historical baseline requested 63 owners. No completed aggregate or candidate run 3 exists. |
| Windows native validation | Eleven of twelve processes passed; the only failure was the older Linux-only canonical golden assertion. The later independent Windows proof and working-tree correction are separate evidence. |
| Linux native validation | Passed: all 67 strict processes across 27 batches exited 0. Fresh report modes, PE/MVID, all 677 source guards and complete error/leak scans were verified against `ed550658`. The overall native workflow still failed because of the Windows assertion. |

The historical baseline crash does not identify a new production-code culprit, and the successful frame controls do not resolve the previously observed exits. **Native stability, complete performance acceptance and integration into `main` remain blocked.** [Checkpoint 11 CI receipts and status scope](ci-checkpoint11-verification.json)
