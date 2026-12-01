# Checkpoint 13 recovery and pending validation

## Verified runtime recovery point

The tested development branch is `dev/terrain-streaming-repair` at **d615d285a0663b809749a3ace75b12b2b16d8f99** (tree `4e6b2292dc064cb811bc9dcaee185f0eedd4f329`, parent `a645d5726873226d88ae516330cc3f7c8fc263a9`). The main branch remains `e6cee6926a680ca4d77893204673d366150698a2`. Draft PR #8 is open; no merge is authorized for this stage.

Remote commit/ref/tree/parent verification and the local same-tree adoption completed before the execution workspace became unavailable. The adoption preserved all 15 modified/untracked generated-data files and their hashes/mtimes. The next local read/cleanup commands failed before process creation, so no additional cleanup or build occurred.

Checkpoint13 contains the hidden-border preparation and verified cliff-reference fixes, all 17 successful local strict processes on exact build37, the complete six-run matched original-versus-build37 performance cohort, and four complete round-trip-verified evidence archives. Build37 PE SHA256 is `de89d0033892f2195cadc6522b7a6f644f83c2780c9af335560c466fcd457552`; MVID is `30111708-e0ef-46de-98b4-93183659f033`.

The exact compiled/verified performance report is [performance-build37-verification.json](../../performance-build37-verification.json), SHA256 `4b34584a11aa51ac5c71a83235564996e42f8d7a4595f051a19141d846021238`. All six local numerical allowances passed, but full initial terrain was 1.31% slower, process CPU 8.84% higher, working set 14.20% higher, and sampled private memory 9.90% higher. Streaming P95/P99 improved 7.27%/5.34%. This does not meet the goal of simultaneous generation and frame-time improvement.

## Newly retrieved CI evidence

The adjacent [ci-followup.json](ci-followup.json) preserves the query scope, workflow/job identities, exact logged medians and unchanged allowances. Full decoded logs are attached alongside it. These are job-log and metadata observations; the new raw artifact receipts have not yet been independently downloaded and audited.

- Checkpoint12 Linux native finished successfully, with 67 strict runner PASS lines. Its native workflow and all six Vulkan jobs finished successfully. The separately preserved frame crash and throughput P99 failure remain failed.
- Checkpoint13 Windows finished successfully with 13 strict runner PASS lines, including cliff-refresh-lifetime, exact cave layout validation and six standalone active-world restarts.
- Checkpoint13 historical throughput completed all six strict native captures with exit 0, but **first-visible terrain failed**: candidate median 1,810 ms versus baseline 1,442 ms; unchanged limit 1,808.3 ms. The 1.7-ms excess is retained as failure. Other derived allowances are recorded without changing the job outcome.
- Checkpoint13 build succeeded. Other jobs were still running in the recorded inventory. Do not turn partial workflow metadata into an overall pass.

The historical CI baseline/settings differ from the matched local original-`e6cee692` comparison. The two cohorts must not be pooled or substituted.

## Recovered stop-settlement proposal

The three `.txt` files in this directory hold source reconstructed from successful write-call history after the execution environment became unavailable. [stop-settlement-reconstruction.json](stop-settlement-reconstruction.json) records the exact two proposed insertions, protected inputs, original scratch hashes and remaining work. These copies are inert, uncompiled and unexecuted. Their byte identity against the inaccessible frozen scratch files has not been established.

Original frozen scratch patch: `verification/proposed-stop-settlement/deployment.patch`, 38,283 bytes, SHA256 `60799484d7ed3eaa9d21596ff4a75abb8c03f432a121a33465a4eba6a0214ee5`; frozen manifest SHA256 `8ef78565c2e9ef2cb00ee0bfecd57d8242dbdbcc071ef340afff3bb593012095`.

The proposed additive mode retains the original long-turn route, coverage assertions, 90-second stop deadline and 300-second native process bound. It observes the actual stopped endpoint, requires no pending layout recenter, exact Requested/Committed plan and source identity, complete actual patch/mask/node/mesh ownership, two consecutive completed terrain ticks, and later physical coverage with final revalidation.

**Additional root-review finding:** v1's physical check only requires a terrain-descendant collider. Exact checkpoint13 source shows that a temporary flight-support collider can remain when the requested owner's real collision is absent even though numerical coverage is complete. The candidate must be strengthened to reject that false positive before activation. The recovered v1 files are retained as prior unbuilt source, not accepted test code. Ordinary hits should bind to the actual requested owner's current collision; legitimate current cave parent/replacement collision needs an explicit ownership path.

The old turn/settle and throughput `settle_after_flight_ms` results do not prove the stronger property. The source-supported old-plan interleaving is not a claim that every prior run was actually unsettled.

## Shape metadata lifetime investigation

No production edit or fixture execution occurred during this audit. Saved but unfinished scratch drafts existed for:

| Runtime path | Exact checkpoint13 base SHA256 |
| --- | --- |
| `scripts/csharp/terrain/ChunkTerrainUploads.cs` | `aae04df4b2747011328305ed94c01c1c7135e65e6f7c7289539f7c35d4842479` |
| `scripts/csharp/terrain/TerrainCollision.cs` | `c59d4115cd80de24f37044c0369ba0206fa7ed9e7b9b5bccc04db4b414bd2b00` |
| `scripts/csharp/terrain/TerrainGpuGrids.cs` | `e5416ee46433ebd6149cce55e322a7d4eb8793622424892db4d20e7ac4c70414` |
| `scripts/csharp/caves/CaveSurfaceTransaction.cs` | `6f0c06eb03ed9999daf994c7819bf753e2c8d0469e676cbf2fcd4bf356fa9fc1` |

The fixture, registration, patches, modified-source hashes and manifest were not written before the outage. Draft location: `verification/proposed-shape-metadata-lifetime/{base,modified}`. Preliminary review found no concrete blocker, but did not approve a frozen/tested change.

Specific private lifetime paths to measure:

1. Implicit shape Variant in `UploadSurface`'s `SetMeta("ring_ground_shape", shape)`.
2. Returned shape Variant in `InstallRingGround`'s `GetMeta(...).As<ConcavePolygonShape3D>()`.
3. Returned metadata Variant in GPU-to-CPU metadata transfer, plus private CPU-payload conversion views.
4. Shape-valued cave-record construction/indexer values, selected shapes in `SetParentState`, and private Array element/Dictionary views of shape-bearing records.

Pinned Godot 4.6.1 Variant, VariantUtils, Array and Dictionary bindings are already archived under checkpoint13 runtime captures. The generated GetMeta/SetMeta binding still needs exact source or runtime control.

The required fixture-only failing control must use actual upload, stage/release, GPU transfer and cave apply/reset/successor paths. Count native references before/after, bracket all three automatic GC counters, and fail an interval affected by collection. Keep legitimate mesh metadata, colliders, escaped baseline-record aliases and successor owners intact. Then apply only the focused lifetime fix and execute the identical fixture. No forced GC, finalizer wait, global tracker mutation, shared Shape3D disposal or clearing public record aliases.

The historical native139 flight failures and leaked Jolt shape identities have not been causally linked to these temporary holders. Existing unpublished ticket cancellation/query ownership was reviewed separately; it does not justify disposing shared published shapes.

## Transition-product attribution

A completed scratch attribution report existed at `verification/build37-performance-attribution.json`, 59,784 bytes, SHA256 `62471f0d0df4082d8f4c5e42b909c6f0dc78ecf03bca75039fb7f56c54da09b7`. That full file is not recovered here; this section preserves the agent's findings.

- Fresh numerical builds: 387 on both sides.
- Completed jobs: 439 to 441; reused jobs: 52 to 54.
- Canonical evaluations: 787,265 to 789,709 (about 0.31%).
- Required initial owners: 300 versus 312; keep all required fallback coverage.
- Parent readiness median: 466.757 to 128.686 ms.
- Upload calls median: 817 to 1,104; accumulated upload wall time: 225.030 to 311.296 ms. The approximately 86-ms difference does not by itself explain the 3,780-ms process CPU increase.
- Worker surface-sampling totals of 12.719–13.705 seconds versus 16.318–20.267 seconds are concurrent elapsed times, not worker CPU.

A source-supported counterexample candidate uses an unchanged fine product whose neighbor changes a water flag or a coarse interior vertex outside sampled edges. A revision-keyed transition cache can mint a fresh fine fingerprint despite identical resolved fine output, forcing another upload. The actual redundant count and performance benefit remain unproven.

The submitted scratch test write had unconfirmed completion and was never compiled/run. Reconstruct a fixture-only numerical proof with full CPU/GPU output-channel equality, changed-owner invalidation and a genuinely changed sampled edge control. Any eventual reuse must be bounded to the prior cut and require the same immutable own source and exact resolved edge values while retaining all dependency, cancellation, water, collision, material and publication semantics.

## Continuing execution

GitHub remains available. Targeted hosted validation can proceed on isolated development branches after source review, while the tested repair branch stays at checkpoint13 until verified work is ready. Preserve each new source tree, real native exit, logs and original thresholds. No main merge.

When local execution returns, first inspect HEAD/index/generated data and running processes before retrying any operation. Check free disk space. Build36 duplicate retirement completed only after all bytes were verified in the published checkpoint13 archive. The later proposed retirement of cohort self-check/CI copies did not start; do not assume it happened. Unique source and failed-process evidence must remain recoverable.
