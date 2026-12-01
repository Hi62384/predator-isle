# Source audit of the existing island throughput cohort

Status: independent source review completed; no concrete capture, guard, or acceptance-rule defect found. This is not native execution or performance acceptance. Parent reported run `46754407439`, job `143025917349`, completed with failure during the six-run capture step; this review did not fetch its logs or infer which sample or gate failed.

## Pinned scope

- Administrative commit: `d634bec69f2a6b3eabebdf58d9410856a91c3e92`; tree `bffe4432afce05736e35f8767a22a852f28de4a7`.
- Original baseline: `d222ebe6b6aa3db531c5f249e13c26a6a14044e6`; tree `9ea51d6ac1970c3a5589f7f3b8f7c2fe834fc325`.
- Candidate: `b2d0ee5d4bf2c3201663266adc9c04170d20b3f7`; tree `032152837b7b50c7bb5e1d3b9715003549162a9b`.
- Binder: `eb9724e83440f74288f0ebd391219c646a9f185f`.
- Binding controls: `3976ffacfb21bf95ca7e78a5b80814dd144ae089`.
- Workflow: `cde11ab91791669076f8026857c6b602baef08f8`.

Recursive tree comparison proves that the candidate differs from d222 only at `scripts/csharp/terrain/TerrainIslands.cs`: original `f9a8a239638450c2cb0d91f31c95360390597200` to candidate `7a6096c2e45b6cd7f85f73c7442163fd20721c4e`. The administrative tree adds nine controller/workflow/documentation files beyond that one runtime change. No transition, ownership, cliff, instrumentation, or functional-fixture overlay enters either measured runtime.

## Reused exact implementation

| File | Git blob |
|---|---|
| Program.cs | `70bad1fbfbba4cda0d39b7f30d8076ab5cb92f56` |
| CohortChecks.cs | `85c9cca8ccf7196c309429ee3a2a357193416904` |
| ThroughputCapture.cs | `ec5f1e087aaeaeaa3e2d5f137acbcd92b98407dc` |
| ThroughputCohort.csproj | `39f93db357e97fd31412f79689f63b0b29aea0fa` |
| run-cohort.py | `7cedfeebf45f8e123d652500f462c767dcf28852` |

These five blobs are byte-identical to the frozen original matched cohort. Relative to binder `4580c9f8c51ab2b8bfc5c4d1a2db1a70996c3c0e` and controls `25ba9eeeaf880d8ee45685c99cc1a68cf2a09b73`, the adaptations change the explicit contract, source identities, one-file delta, labels, and scope text. All 28 original binding-control meanings remain. Owner rules, required shared input hashes, profiling exclusions, and native validation are unchanged.

The workflow from its build step through artifact preservation is byte-identical to `01fec17fc193ee7977a1481163ab88979e4c61ee` after only replacing the `transition-throughput` directory/name with `island-throughput`. The preceding checkout change obtains the exact baseline and candidate as detached worktrees with separate indexes and build/import outputs. The shared Git object store does not substitute one role's build products for the other's.

## Preserved protocol and limits

The original B1,C1,C2,B2,B3,C3 order, three captures per role, fixed 420-metre workload, four workers, engine/SDK pins, source/configuration/PE/freshness/error/lifecycle guards, native 180-second and 2 GiB limits, outer 240-second bound, and all six allowance rules remain unchanged. There are no extra game warmups, measurement retries, owner normalization, or pooled historical samples. Failed transport/aggregation remains failure; final checks and artifact preservation still run.

This source review does not prove that the authored 28 controls or any native capture passed in the actual run. Parent is preserving the original outcomes separately. No failed result is reclassified here.

## Provenance and interpretation limits

This exact d222-to-runtime-only-b2d0 cohort is distinct from the separately prepared five-common-fixture-overlay proposal using measured candidate `0317925d` and administrative parent `58abe55b`. It does not execute that proposal's hash-bound functional-result activation gate. Its README references successful functional run `46751943612`; this administrative difference alone neither validates nor invalidates the strict native receipts.

The unchanged fixture does not prove loaded assembly MVID, exclude transient between-snapshot file changes, or independently prove terminal-position settlement. Three samples per role describe variability; even all allowance gates passing would not establish simultaneous improvement of generation, frame tails, CPU, and memory. The older rejected af0 matched cohort remains rejected.

Review actions were limited to exact source/tree reads and pure in-memory comparisons. No build, engine, CI retrieval/activation, commit, or ref mutation was performed.
