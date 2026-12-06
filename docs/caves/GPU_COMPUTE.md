# Cave compute extraction

The live cave backend is independent of terrain GPU generation. `cave_generation_backend` selects CPU (0), GPU (1), or Automatic (2). Automatic is the default. The current production renderer is Mobile; a global `RenderingDevice` is required for compute. Headless and Compatibility rendering retain CPU extraction with an explicit reason.

User arguments after Godot's `--` may override the setting with `cave-generation=cpu`, `cave-generation=gpu`, or `cave-generation=auto`. Automatic deliberately selects CPU for adapters reported as software/CPU devices. On a hardware device it compares complete extraction latency, including preparation, queueing, readback, canonical correction and final relaxation. Hardware performance has not been measured in this environment.

## What executes where

| Stage | Execution and contract |
| --- | --- |
| Field planning, route graph, biome selection | CPU; the same immutable compiled field supplies either backend. |
| Input packing | CPU; deduplicated features and 216 local spatial bins, plus exact physical-face scalar values. |
| Interior scalar lattice | GPU; sparse feature evaluation, geological deformation, material field and retained walking supports. At the 2 m grid, 29,791 of 35,937 samples execute on GPU; the 6,146 physical-face samples remain canonical CPU values. |
| Tetrahedron sign cases and counts | GPU for every candidate cube. |
| Prefix/compaction offsets | GPU; a bounded scan determines compact output offsets and detects capacity overflow. |
| Shared edge roots | GPU, with nonlinear refinement. CPU replaces exact face roots, roots of thin triangles and roots of nearly tied quad diagonals. Replacement is cached by lattice-edge identity for every use throughout the cell. |
| Triangle assembly | GPU; nearly tied internal quad diagonals receive the same canonical CPU decision before relaxation. The patch cannot change a shared tetrahedron or cell face. |
| Normals | GPU finite differences when final surface relaxation is disabled. Production relaxed surfaces calculate final normals on CPU, so their GPU normal pass is skipped. |
| Final surface relaxation | CPU; unchanged common constraints preserve protected support floors, boundaries and topology. Large-coordinate safeguards also apply to the CPU reference. |
| Canonical terrain portals, exact roof intersections, precise shores and chamber relief | CPU fallback with a specific per-cell reason. Portal extraction retains the canonical 1 m terrain boundary and its adaptive transition mesh. |
| Frontiers, decorations, biome binding, water, feature batches and collision arrays | CPU; `BuildCellAsync` includes these stages in completed-cell telemetry. |
| Native meshes, collision shapes and scene attachment | Main-thread publication through the existing bounded streamer stages. These costs are not included in the numerical cell-completion timing. |

This path consumes actual GPU-extracted vertices and topology. It does not substitute a GPU noise result into otherwise unchanged CPU extraction. The CPU correction stages are reported separately and preserve the common geometry contract.

## Queue, memory and lifetime

`CaveComputePipeline` uses the engine's global rendering device. All device resource access occurs on the render thread. Admitted workers await the two asynchronous readbacks without parking a worker thread: first the 16-byte output header, then exactly the compact vertex payload. A readback callback queues its continuation for the next render pump; it never starts a second download while Godot is iterating the current callback list.

The queue uses the streamer's player-relative priority and a stable sequence number. Defaults are three in-flight slots and 24 queued requests, with hard configurable maxima of four and 64. Each pump submits at most two new cells. Cancellation or the bounded deadline completes the awaiting request promptly; dispatched device resources remain owned until their completion callback makes reuse safe. Changing the backend to CPU drains queued requests with an explicit result. Shutdown completes outstanding requests and releases the retained device resources on the render thread.

Each request has a 4 MiB packed-input limit and a 393,216-vertex output limit. The 32-byte vertex record carries its source edge IDs as well as position and normal. Per-slot buffers grow to a power-of-two capacity and are reused. Uniform sets are released before a backing buffer grows, avoiding stale dependent RIDs. The two-slot rendered regression retained 43,614,208 bytes of device buffers and verified byte-identical results from concurrent slots.

The streamer retains its conservative shared admission reservation while a GPU request is pending. It does not release that reservation and then admit an unbounded CPU finalization phase.

## Precision and backend parity

World trigonometric phases are reduced in double precision before upload. Geological seeds are packed by their exact uint bit pattern. The shader includes the existing kind-6 walking support semantics. Source-scoped chamber relief is checked per feature: a positive local override selects CPU, while an explicit empty override cannot inherit relief from a distant region.

Two independently reproduced precision cases require canonical correction:

- A production chamber's raw CPU/GPU surfaces differed by at most 2.35 mm, but nearly tied quad diagonals changed the incident faces used by relaxation. The final discrepancy reached 57.043 mm. Canonicalizing ambiguous quad roots and decisions reduced it to 1.656 mm under the unchanged 40 mm gate.
- Removing thin-triangle root correction reintroduced far-coordinate nonmanifold/orientation defects and a 105 mm natural-CSG discrepancy. Restoring it passed the strict topology and collision checks. All uses of a corrected edge receive the same root, including tetrahedra that did not themselves request correction.

The complete successful isolated run retained 69.3–77.5% of the four production cells' unique crossings directly from GPU before the common relaxation. The remaining crossings included both mandatory physical-face roots and precision-sensitive repairs. In the problematic chamber, 405 of 2,325 quads were treated as ambiguous, and 18 actually changed diagonal. Counts for each stage are available in the generation report.

## Measurements and verification

The reproducible test entry point is:

```sh
godot --path . --rendering-method mobile --rendering-driver vulkan \
  res://tools/csharp/migration_checks.tscn -- gpu-cave-compute-only
```

`gpu-focused` narrows diagnostic coverage; the normal CI mode does not supply it. `gpu-failing-cell` is a historical single-cell diagnostic for the earlier production fixture and is not an acceptance mode.

The archived [isolated verification](evidence/overhaul/gpu-isolated-verified.json) passed 12,177 checks with no engine errors or warnings. Its MVID is `f953602f-f1bd-4ebc-bbb2-8f0367b121a0`; the report verifies that its assembly SHA-256 matches the executed module and records all runtime/configuration/shader source hashes. It covers eight arch styles, actual generated tunnel/chamber cells, canonical adjacent faces, distant coordinates, natural CSG, 2 m and 4 m grids, actual native collision ray pairs, two concurrent device slots, queue bounds, priorities, cancellation before/after dispatch, buffer reuse, backend changes, dense bins, relief/shore/roof fallbacks, Automatic decisions and a rendered interior.

| Isolated production fixture | Maximum final surface difference | Maximum native collision hit difference |
| --- | ---: | ---: |
| Tunnel `(29,-15,16)` | 0.259 mm | 0.136 mm |
| Tunnel `(29,-15,15)` | 0.723 mm | 0.183 mm |
| Chamber `(43,-15,12)` | 0.975 mm | 0.299 mm |
| Chamber `(40,-15,16)` | 1.656 mm | 0.492 mm |

The two production tunnel cells had 22 identical shared-face vertices. The distant fixture at `(262144,-512,-262144)` differed by 37.921 mm with strict topology/orientation gates clean. The 17-volume natural-CSG fixture differed by 4.088 mm. The 4 m lattice fixture differed by 0.244 mm.

The earlier fixed production map contained 1,633 indexed cells. Input eligibility was 1,518 cells (92.96%); all 115 rejections were the exact near-surface roof fallback. That census measures input eligibility, not successful execution of every cell. Representative production cells executed actual GPU extraction and native collision comparisons. This map had no intersecting precise-shore or relief fallback cells; separate fixtures verify those reasons.

All GPU measurements here use llvmpipe software Vulkan with `LP_NUM_THREADS=2`. Sequential full-cell CPU/GPU pairs for the same prepared tunnel measured 170.45/151.63 ms on their first pair and 31.32/98.53 ms on repetition, including decoration, water, features and collision-array preparation. Cache warming and concurrent project work make the first pair unsuitable for a speedup claim. The repeated GPU job spent 25.87 ms inside its device timestamp interval and 66.75 ms from command submission through readback. Automatic correctly selected CPU on both first/repeated service requests, without allocating or initializing a compute pipeline. These are software-adapter measurements, not predictions for a hardware GPU.

Diagnostics are opt-in. `CaptureGenerationDiagnostics` records actual same-thread CPU time and managed allocations for synchronous worker phases; it never subtracts thread clocks across an await. `CaptureGpuTimings` adds GPU timestamps and render-thread CPU/allocation measurements. `render_thread_dispatch_ms` is elapsed command-recording time, including allocation and driver calls; `render_thread_dispatch_cpu_ms` is actual thread CPU. `compute_and_readback_ms` is end-to-end device-job latency. GPU timestamp intervals use nanoseconds from the Godot 4.6 device backend, converted to milliseconds. Missing device timestamps are null.

The [precision history](evidence/overhaul/gpu-production-precision.json) preserves the failing measurements and the thin-face removal experiment. Historical failure logs do not claim a retained matching binary. The complete isolated success is distinct from the final integrated main/layout-31 validation, which must be run after the coordinated source rebuild.
