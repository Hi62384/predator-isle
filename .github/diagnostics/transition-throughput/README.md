# Matched d222 to af0 transition comparison

This isolated workflow measures the already verified transition-output reuse change against its exact repaired-runtime parent. It does not change either game checkout or the saved benchmark fixture.

## Pinned comparison

- Baseline: `d222ebe6b6aa3db531c5f249e13c26a6a14044e6`.
- Candidate: `af0afb981fc2652bcc3914bdfe13890a8fda025d`, whose direct parent is d222.
- Runtime difference: `TerrainRingTransitions.cs` and three scalar profile fields in `TerrainRingStream.cs`.
- Remaining eight-path commit delta: unused additive lifecycle checks/registration/runner mappings and validation workflow/documentation. The four shape-ownership changes from deba are excluded.
- The fixed `TerrainThroughputCheck.cs`/scene, all settings, shaders, saved world and cave resources are unchanged.

The C# binder compares the full Git tree delta against the eight exact reviewed blobs, checks tracked working bytes, rejects unexpected guarded inputs (apart from generated UID sidecars for tracked C# scripts), and records fresh complete expected input maps and actual game/controller/validator PE hashes. It never launches Godot. The internal validator role named `main` identifies the pinned d222 baseline; it does not refer to the repository's primary branch.

## Preserved workload and validation

The order is B1, C1, C2, B2, B3, C3, with three fresh processes per role and no retries, substitute samples, extra warmup, cache deletion or regeneration. Both targets are built and imported before the first capture. All processes use one verified Godot 4.6.1 .NET Linux executable and SDK 8.0.428 on one Ubuntu 24.04 runner. The existing environment preserves four terrain workers and `LP_NUM_THREADS=2`; this does not assert a total of two operating-system threads.

The unchanged fixture loads the saved scene with seed 73921, render distance 23328 m, base patches 32 m, nearby vertices 1 m, profile 1, shader quality 0, backend 0, GPU grids disabled, upload budget 1.5 ms and cache 128 MiB. It travels 420 m in +X at 35 m/s. The strict capture's native 180 s deadline and 2 GiB sampled-private-memory bound are unchanged. The outer transport has a separate 240 s bound followed by bounded process-group cleanup; that does not extend the native deadline.

The six original median allowances remain:

| Metric | Maximum candidate median |
| --- | --- |
| First visible | baseline ×1.15 +150ms |
| First complete terrain partition | baseline ×1.10 +250ms |
| Current complete terrain and discovery before flight | baseline ×1.10 +250ms |
| Cave discovery | baseline ×1.10 +250ms |
| Movement streaming P95 | baseline ×1.10 +1ms |
| Movement streaming P99 | baseline ×1.10 +2ms |

Native zero alone is insufficient. Every capture needs complete owned exit/drain receipts, strict error/leak-free logs, exactly one fresh result, full 420 m/zero-hole coverage, correct unchanged before/after source/config/PE/fixture/engine/controller guards and the original limits. Outer receipts/logs live under `captures/launcher/`, avoiding the historical native-prefix collision. C# preflight and `validate-one` run around each capture. The first unclean outcome stops all later labels; rejected/partial cohorts receive no accepted median summaries.

The recovered validator's original e6-only `main==300` owner rule remains its default. The new explicit `transition-d222-af0-v1` contract requires the exact two refs/trees and 36 fixed shared identities. For these repaired runtimes only, both roles retain the previous candidate coverage requirements: render width 60000 m, at least 300 initial requested owners, and active==requested. No count is fabricated, reduced or forced equal: initial/final counts remain individual observations. Source does not establish a timing-independent common initial owner count, so the workflow does not invent one.

## Reused code and additive controls

`CohortChecks.cs` is byte-identical to the recovered 93-control suite (blob85c9cca8ccf7196c309429ee3a2a357193416904). The standalone contract is the unchanged `ThroughputCapture.cs` blobec5f1e087aaeaeaa3e2d5f137acbcd92b98407dc. The baseline strict runner executes its existing 74 capture-controller checks.

`HostedBindingChecks.cs` adds 28 pure controls for original/repaired owner policies, exact ref/tree/shared-input restrictions, unnormalized observations, unrelated/missing/wrong source deltas and ASCII/UTF8 Git blob hashing. These controls launch no engine or metadata child. The original numerical rules and 93 existing cases are unchanged.

Only the recovered validator entry points, explicit contract hook, owner-policy dispatch and truthful scope text are adapted in `Program.cs`. `validator-program.patch` records the exact narrow diff. The Python transport performs process orchestration and saves receipts; it does not implement native-result parsing or numerical acceptance.

The original seven source/protocol files were recovered once from the pinned checkpoint13 archive by run 46689481944/job 142792587524. Every original member's bytes/SHA256 was independently rechecked before this proposal. The old transport was the original stale-prefix version; this transport parameterizes the frozen plan and uses the already verified `launcher/` layout.

## Reporting limits

Report all six individual rows and per-role median/min/max without pooling earlier cohorts or frame samples. Preserve ungated streaming worst/P50, generation endpoints, allocations, worker/stage/upload counts, process CPU and both sampled memory measures. Three samples on one hosted machine are descriptive; allowance success alone does not establish simultaneous generation/frame/CPU/memory improvement.

Movement coverage is the unchanged nine logical visible-ground checks per callback. Initial nearby readiness checks native collision shape presence. This adds no physical-ray or settlement fixture. The original throughput end-revision oracle can finish before a subsequent terminal-position plan; the separately passed stronger stop check supplies different functional evidence.

The unchanged fixture does not emit the candidate's three exact-reuse counters. Do not infer measured reuse hit counts from these captures. The fixture also emits no loaded MVID. File/PE snapshots are endpoint identities and cannot exclude transient mutation or prove loaded runtime identity. Private memory and working set are distinct 500 ms sampled quantities, not instantaneous maxima or VRAM.

No profiler, EventPipe, diagnostic-port, automatic crash-dump environment or observer overlay is enabled in accepted runs. The unresolved separate native-finalizer investigation is neither included nor declared fixed by this experiment.

## Review and activation

The parent reviewed the complete C# binding and additive controls, transport, workflow, and the exact narrow validator delta before activation. It independently matched all 36 shared input hashes against the recovered original plan and all eight changed paths against the exact d222/af0 Git trees. The original93-control source, capture contract, and project bytes were rechecked against their archived SHA-256 identities.

This checkpoint activates one hosted comparison on the dedicated development branch. The new binding has not yet been compiled or executed at publication. All74 existing capture controls, all93 original offline controls, all28 additive binding controls, and the six captures require this run's own receipts. Earlier success is not substituted. The workflow stops at the first unclean outcome and preserves its rejection; no automatic retry is defined.
