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
