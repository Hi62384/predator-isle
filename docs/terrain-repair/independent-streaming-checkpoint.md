# Independent terrain streaming overhaul — checkpoint 1

Baseline: d9a5a5f44bdd83cdad686a5ae4d701178bf3888c (verified main).

## Confirmed from production source

- Full replacement components inherited the minimum numerical priority. This made a distant member eligible at the same tier as the actual player owner. Components now remain publication/essential-support metadata rather than blanket numerical promotions.
- Preemption returned immediately when any urgent job was running, and a separate flight path could cancel work without accounting for shared capacity or native collision preparation. Worker cancellation now counts distinct runnable urgent demand and already cancelling slots.
- Startup required central readiness and included a coalescing delay. Initial additions now use the same one-seed ownership transaction selection as movement, preserving source revision and cave-group atomicity.
- Disjoint obsolete owners had no retirement-only path until complete coverage. The selector now removes owners that have no overlap or tile identity in the requested partition.

AuthorityPlan is the only production creator of nonempty CollisionInterests in the inspected planning path; ordinary camera streaming uses the live focus. Existing authority collision interests are retained.

## Verification status

Added C# regression assertions for preemption capacity, independent ready publication selection and retirement-only cuts. These assertions are not a substitute for native execution. The current chat environment has no Godot/.NET installation or direct GitHub network access; changes are delivered through the authenticated GitHub connector. No performance numbers or rendered verification are claimed.

## Remaining work before merging

Local transfer of individual child cells from a coarse parent, actual native collision/seam-safe remasks, independent admission of ready transactions when an entrance transaction is blocked, incremental stitching, safe movement-aware transaction preservation, preview retirement and actual scene inventory, full ownership diagnostics/export and matched rendered movement benchmarks. Do not treat this checkpoint as completion of the overhaul.

## Checkpoint 2: immediate-parent cell ownership

Added a bounded temporary remask inventory (one pending mask per immediate parent, at most four in total). An ordinary full child can transfer its exact parent cell while the parent retains its other cells, using the established numerical-product reuse, collision preparation and atomic scene publication paths. The selector rejects nonadjacent LOD boundaries and overlapping other owners, and routes known entrance/rim support through the conservative transaction path. Added regression assertions for mask and actual topology index ownership at positive and negative coordinates. The final native geometry, collision and movement verification remains required. This implementation deliberately handles full immediate children first; partial children and multi-level replacement closures still use the general selector. No change is made to cave generation.

### Third checkpoint: actual scene residency and diagnostics

- Retire redundant previews and reset stale ahead focus when flight interest stops. Preserve collision and cave-rim fallback. Partially owned previews still use the existing shader coverage masks.
- Revalidate intermediate parent transfers against current neighbors and cave support; use the actual committed parent's lattice where available.
- Record exact per-ring requested/committed agreement. The ring debug map distinguishes requested, committed, fallback, staged and preview tiles; with the overlay enabled, Ctrl+Shift+F9 exports user://terrain-streaming-report.json, including actual scene inventory. Counts are visible ArrayMesh surface/vertex/index totals, not GPU draw calls or effective shader-clipped triangles. The JSON also includes off-window nodes.
- Existing turn-and-settle flight fixture now checks actual scene canonical ownership, retained fallback and staging. Runtime and rendered validation remain necessary.

Remaining limitations: one prepared/staged cut can still wait for cave collision, movement can still cancel a safe preparation, and whole-cut seam reconciliation is not yet incremental. No matched benchmark or hardware performance result is claimed.

### Continuation: correct retirement and movement-aware publication

Checkpoint 7254c2dc compiled and passed the procedural cave workflow. The frame-pacing workflow failed the original distant-flight fallback assertion and the old 63-owner throughput baseline. Its three candidate samples published 300 requested owners (not workload-equivalent to that older baseline). Candidate median complete time was 15,922 ms versus 8,569 ms, and the candidate spent several seconds publishing already-ready owners one at a time. Keep that evidence rather than changing the old throughput gate.

The conservative selector retains distant old coverage until destination support exists. Retirement is now an explicit bounded, non-cave transaction after nearby coverage and separate from new additions. Already-ready ordinary owners can share the existing bounded upload budget without waiting for a batch; protected cave closures are separate. Valid staged and in-flight publications can survive compatible request changes if the delta still covers all removed portions of the latest requested cut and every new exact owner remains requested. A source/resolution change, teleport, obsolete owner or uncovered target invalidates the transaction. The old 1.25-second upload-driven recenter hold is removed; the existing 100 ms unsettled planning throttle remains. Added C# selector and stale-delta regression assertions. Full actual runtime testing still required.

### Local seam certificates and upload priority

- The production transition cache now identifies unchanged same-level neighborhoods from the nine raw product identities and reconciles only dirty neighborhoods. Coarse-edge visits are skipped when the normalized product and all possible coarser/lower-density neighbors have unchanged finalized identities. Nonuniform level sizes use the original exhaustive path. Tests compare exact emitted arrays, water and borrowed collision identities against that exhaustive path after repeats, removals and source revisions; the existing exhaustive/scratch tests remain intact.
- Sort changed mesh uploads by live distance to owned regions, while filling reused node references first. Existing upload limits and atomic collision activation remain in place.
- Fix the null-stream lifetime regression exposed by both Windows and Linux stopped-flight tests. The pending-teleport terminal fixture must still release its retained render and cave references without requiring a live scheduler.

### Independent publication during a parked cave transaction

The original staged cave cut remains intact. A separate bounded seam task can prepare an unrelated local transaction against the committed cut, then rebase the parked cut with that delta. It excludes protected/adjacent parked changes and requires exact merged geometry identities, followed by a fresh main-thread check that all affected cave parent node identities remain unchanged. Independent meshes activate without cancelling the parked cave native tickets or releasing its staged nodes. The existing atomic cave commit path still runs for the parked cut. If no independent proof succeeds, the parked cut continues normally. New C# tests simulate two ready arrivals while a native parent remains blocked and reject adjacent interference; these are numerical/transaction checks, not evidence of native runtime execution until CI completes.

### Preview index coverage and actionable diagnostics

Middle preview geometry now omits triangles whose entire conservative closed base-cell envelope is masked. Exact boundary triangles remain shader-clipped, and the raw lattice/collision stays intact for seam sampling. A wrapped-mask alias check rejects distinct world cells sharing the same texel. The C# regression oracle exhaustively compares every retained triangle against closed-envelope ownership across both preview sizes and five resolutions. Canonical meshes still use their existing shader safety masks during transient preview overlap; this avoids invalidating cave parent geometry or physics for a rendering-only optimization.

The debug overlay is toggled with Ctrl+Shift+F8; Ctrl+Shift+F9 exports a report even with the overlay off. Enable the map or terrain-streaming-history before reproducing to capture bounded numerical start/ready/publish/cancel history and publication transactions. The report now separates current per-ring inventories, actual scene node/triangle counts, canonical owner overlap and uncovered area, intentional preview-mask overlap, and scene-wide GPU frame counters. Publication identifiers are unique across multiple cuts in a single request generation.
