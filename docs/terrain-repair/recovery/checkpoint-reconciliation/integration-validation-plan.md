# dcc1 workflow coverage and coherent validation plan

Source-only audit of commit `dcc1a766bb1b5d8a1c4ea173142cb38d3421c132`, tree `6d8bc3c8b2ee32ee50c7bff14a03082234510ec1`, direct parent `d615d285a0663b809749a3ace75b12b2b16d8f99`. No CI metadata, logs or artifacts were retrieved; no workflow, commit or ref was changed or launched.

The current specification is unchanged blob `b8a6eed0443fda7bc56360996e7558565d8bd0a3` at `docs/terrain-repair/specification.md`. Sections11 and13 require realistic C# regression coverage, repeated equivalent performance measurements, actual grass/material checks, stability and platform evidence, targeted-before-comprehensive verification, preserved strictness, and meaningful improvements before completion. Compilation or existing passing checks alone are insufficient.

## Existing ordinary workflows

Every listed workflow declares `workflow_dispatch`.

| Workflow / exact blob | Automatic triggers | Existing coverage |
|---|---|---|
| godot-csharp-build.yml / `23f628de68dfb7a221d60cca8aec8be6d544314d` | main push; PR with C# or project paths | Game and launcher compile with warnings as errors. |
| terrain-native-validation.yml / `9e34ef3676acd78034be335a0e99878eef54f4fb` | main or dev/streaming-final-verification push; PR to main | Linux headless generation/rings/collision/authority, all surface and cave biomes, full repair and resource ownership, live surface/deep cave, Compatibility materials/GPU/grass/restart. Separate Windows standalone lifetime/resource/restart job. |
| terrain-frame-pacing.yml / `100e3eb19f2f854aefd3b94f24d1458aa5461cf4` | PR to main | Worker/ring/collision gates; queues and GPU material parity; saved-scene flight, long-turn/settle and distance startup. Separate historical-baseline throughput job. Full-world software-rendered motion remains diagnostic with continue-on-error. |
| terrain-vulkan-validation.yml / `b20e9365a83f1b317ea270ad9db8123b8f208db3` | main push; PR to main | Forward+ and Mobile, each terrain/ordinary-cave/mixed-cave suites; production grass distance checks. Six hosted matrix jobs; software Mesa scope. |
| cave-startup-rebuild.yml / `59aed470eb4c82cd51089f73054481df09ef5513` | PR to main | Verify existing canonical startup payloads, extended quality survey, actual live entrance/deep collision, graph export. Despite its filename, this ordinary workflow invokes verification, not bake-startup-caves. |

The sixth file, `cave-facet-diagnostics.yml` blob `599687381893314e560ac77a5577a553ba3df804`, is a separate geology-candidate workflow. Its special push branch is `codex/geology-first-cave-terrain`; it has resource regeneration and a conditional publish job. It is not the minimal validation route for this repair and should not be activated to obtain broader test counts.

## Concrete source gaps

1. **The current generic runner is older than the isolated strict runner.** Program blob `55309f118bc20591771b7cad311d189e181ae448` retains actual native exit, fresh semantic mode/PE checks and its existing limits, but scans only stdout/stderr for ERROR/Assertion/Parse Error. It neither scans the completed engine log nor rejects warning-only leaks through the later shared classifier. It does not capture before/after input maps or write the later native lifecycle/guard receipts. `NativeCheckGuards.cs` and `NativeCheckGuardChecks.cs` are absent from this tree. This finding does not retrospectively reject the separately preserved ownership evidence; its actual capture contract must be assessed from those receipts.

   Smallest coherent correction: port the already reviewed d222 generic guard integration, preserving dcc1's current mode mappings and ownership changes. Reuse exact shared guard policy rather than inventing exclusions. Run its91 pure controls and the unchanged74 throughput controls. Add scoped `*.guard.json` and `*.inputs-before.json`/`*.inputs-after.json` to existing hidden-artifact paths, alongside receipts, logs and semantic reports.

2. **`all` is not comprehensive.** It omits explicit repair/lifetime/resource/live-cave/flight modes. The native workflow's explicit lists already cover most of these; retain those lists rather than replacing them with `all`.

3. **The newer missing controls are not present in dcc1.** The strong terrain-stop verifier/oracle and island differential fixture are absent. `TerrainWorkerSettingsChecks.cs` exists as `f7b7ec7128f376921c5fc05d3980f5ddc502821d`, but the current MigrationChecks and runner have no route to it. The existing `worker` mode tests cave workers. When integrating an accepted island change, carry its exact passed differential fixture and explicit awaited terrain-worker-settings route, without overwriting the ownership changes. Carry the accepted stronger stop/cave-endpoint control where required; ordinary turn/settle must not be described as that stronger proof.

4. **Some ordinary checks bypass the generic launcher.** Cave startup verification/extended quality/live/graph export and frame trail/rendered motion use direct Godot commands. Startup verification and cave-quality already write mode-specific semantic evidence and can use finite strict C# mappings without changing their arguments. Graph export currently has no MigrationEvidence report, so it must not be silently mapped to a nonexistent semantic file. The diagnostic rendered-motion continue-on-error result is not a required stability/FPS pass.

5. **Existing renderer/platform limits remain explicit.** Windows is standalone headless, not embedded editor F5. Mesa/Lavapipe/llvmpipe evidence is not physical-GPU performance. The Mobile terrain matrix deliberately omits the comprehensive gpu-sampler mode and logs that remaining limitation. Existing material/compiler modes use their predeclared bounded5GiB allowance; ordinary gameplay/headless checks retain2GiB. No allowance should be raised to make a new failure pass.

6. **The ordinary frame throughput job is historical.** It still uses baseline `1ff1a3e442d60d494f7ef89961827d5c12ad5b9a` plus the fixed two-file fixture overlay. Preserve its existing gate/result as historical coverage. Do not reinterpret it as the runtime-only d222-to-b2d0 island cohort, pool samples, normalize owner counts, or use a green allowance result alone as proof of simultaneous generation/frame/CPU/memory improvement.

## Minimum coherent execution sequence

1. Preserve the accepted ownership results and finish each pending change's existing focused proof before integration. Island: exact independent numerical/cache lifecycle and all56 payload hashes, actual terrain-worker snapshot parity and original cave goldens. Cliff: its original-runtime control and candidate functional/native-layer/lifetime checks, then the actual rendered-motion check. Curvature seam: the renderer's frozen failing-control and candidate geometry/material/collision oracle once its evidence exists. Do not combine af0 transition reuse or an unaccepted runtime merely because its source appears safe.

2. Build one coherent integration checkpoint containing only accepted runtime changes and their necessary C# registrations, plus the reused strict generic runner guard. Keep world seed, rings, distance, quality, native bounds, original assertions and canonical goldens unchanged. Run the focused modes first on that exact game PE. Existing ownership modes include terrain-saved-configuration-owner, terrain-resource-scope, cave-saved-configuration, cliff-refresh-lifetime, cave-stopped-stream and terrain-stopped-flight-references; use the new component modes only after their exact schemas are frozen.

3. Run the **five ordinary workflows once** on the same integrated ref after targeted verification. Their complementary native/Windows, frame, cave-persistence and renderer coverage should remain separate in the report. Avoid launching the geology publishing workflow. Avoid triggering both the native special push and its PR workflow for the same checkpoint. Preserve every failed native exit, error/leak signature, guard and semantic result; no overall green claim when one required job is missing or rejected.

4. Evaluate the already executed island cohort only from recovered strict receipts. Do not replay an unchanged workload merely to obtain a pass. Once there is a new accepted causal runtime change, use the already reviewed strict C# matched-cohort implementation for the required repeated comparison, with exact runtime/config/fixture identities and all original limits/allowances. Record first/near/full latency, per-chunk ready/publication stages, P50/P95/P99/worst, CPU, allocations, memory and cache/owner counts. Keep hardware-rendered performance and Windows embedded F5 as separate evidence where available.

## Activation mechanism and missing-run interpretation

A push to an ordinary development branch does not by itself match most of these push filters. A matching PR-to-main event should cover the five ordinary workflows; the build workflow accepts PRs without a base-branch restriction. This source audit cannot establish why a particular PR event did not create runs.

The ordinary PR workflows use default checkout behavior, which tests the synthetic merge ref. Preserve its actual GITHUB_SHA/tree and both PR source identities; do not label that game PE as the raw head commit unless an explicit head checkout proves it. A deliberately pinned manual branch run or reviewed exact-head checkout can supply exact-head evidence without changing any runtime/test assertions.

All six expose manual dispatch. GitHub's official documentation supports Actions UI, CLI or REST dispatch and a chosen branch/ref, subject to the workflow's default-branch availability. Example for a deliberately frozen existing integration branch: `gh workflow run terrain-native-validation.yml --repo Hi62384/predator-isle --ref BRANCH`. This is an instruction for a later authorized action, not an executed command.

The currently exposed connector inventory contains run-read and rerun capabilities, but no create-workflow-dispatch tool. Its `fetch_commit_workflow_runs` wrapper explicitly filters to pull-request-triggered runs; an empty response would not establish the absence of push/manual runs. GitHub also documents special behavior for events produced using a workflow's GITHUB_TOKEN. Token/event provenance would need observation before attributing the missing run to it.

Official references:
- https://docs.github.com/en/actions/how-tos/manage-workflow-runs/manually-run-a-workflow
- https://docs.github.com/en/actions/concepts/security/github_token
- https://docs.github.com/en/actions/reference/workflows-and-actions/events-that-trigger-workflows

No merge or completion recommendation follows from this source plan. Specification13 still requires all applicable verification and meaningful production improvement, with remaining uncertainties reported.
