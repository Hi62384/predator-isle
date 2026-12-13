# Historical / hunting rifle lane

## Integration

`rifles.build_all(api, only=None)` builds nine deterministic exterior game-art props. `only` accepts a set/list of exact asset IDs. The first five builders are the starter priorities.

- Coordinates: real-world metres, Blender Z up, forward -Y, right +X.
- Uses the lead's `asset_api.py` for mesh creation/materials, mesh cleanup, actual UV unwrap, per-weapon joining, material slots and visual pivots.
- No native Blender process was launched by the rifle lane. Native build, render, UV and export validation belongs to the assembly lead.
- `qa/check_rifles_source.py` is a **pure-Python mock contract smoke check**, not a substitute for native Blender QA. It checks geometry indices/finite vertices, IDs/filtering and moving-part pivot coverage, and records source geometry extents/triangle estimates in `qa/rifles_source_smoke.json`.
- All sources are custom authored. No third-party model downloads, traced manufacturing plans, functional internals, rifling or chamber models.

## Fixed choices and approximate visual lengths

| ID | Configuration | Approx. overall length |
|---|---|---:|
| SingleShotSurvivalRifle | Fictional rough handmade single-shot, patched wood stock, salvage steel, fixed open irons | 0.946 m |
| Musket | Brown Bess / Long Land-style long flintlock, full wood forestock, brass furniture, ramrod, no bayonet | 1.486 m |
| BoltActionHuntingRifle | Original classic walnut sporter, pistol wrist, fixed open irons | 1.100 m |
| LeeEnfield | No.4 Mk I-style exposed muzzle, full wood handguards, rear aperture, box magazine | 1.137 m |
| WinchesterLeverActionRifle | Model 94 Short Rifle-style straight stock, forearm cap, full tube magazine, semi-buckhorn/bead irons | 0.970 m |
| Blunderbuss | Generic European-style wood/brass flintlock with broad trumpet-mouth silhouette | 0.751 m |
| SingleShotBreakActionRifle | Original classic sporting break action, exposed hammer, fixed open irons | 1.045 m |
| DragunovSVD | Classic wood-furniture SVD silhouette, open skeleton stock, actual side handguard vents; fixed iron-only variant | 1.203 m |
| AWMSniperRifle | Classic olive AW-family thumbhole-stock silhouette; deliberately fixed iron-only adaptation | 1.213 m |

**AWM and SVD are intentionally unscoped game configurations.** AWM's simple fixed irons are an explicit game-art assumption and are not claimed to be its standard factory issue. SVD's normal optical configuration is likewise not implied by this unscoped model. No optics, suppressors, bipods, alternate parts, detachable attachment packs or hidden configuration variants are supplied.

Pivot meshes are visual animation conveniences only. They do not reproduce functional mechanism geometry or teach construction. Each fixed gun remains complete in its closed/rest configuration.

## Primary external reference pages

References were used for historical identification, exterior material language and silhouette/proportion—not internal construction.

- National Army Museum, Long Land Pattern flintlock musket, NAM.1974-03-130-1: https://collection.nam.ac.uk/detail.php?acc=1974-03-130-1
- National Army Museum, Lee-Enfield No.4 Mk I (1943), NAM.1982-04-759-4: https://collection.nam.ac.uk/detail.php?acc=1982-04-759-4
- Winchester manufacturer, Model 94 Short Rifle: https://www.winchesterguns.com/products/rifles/model-94/model-94-short-rifle.html
- National Army Museum, Dragunov (1979), NAM.1992-06-157-1: https://collection.nam.ac.uk/detail.php?acc=1992-06-157-1
- London Museum, blunderbuss B817/3 (wood/steel/brass historic type): https://www.londonmuseum.org.uk/collections/v/object-123858/blunderbuss/
- National Army Museum, flintlock blunderbuss NAM.1964-11-35-10 (type context, not a copied individual specimen): https://collection.nam.ac.uk/detail.php?acc=1964-11-35-10
- Accuracy International, manufacturer history (AW family context; **not** confirmation of the nonstandard iron-only variant): https://www.accuracyinternational.com/about-us

The handmade survival rifle, hunting sporter and break-action rifle are original generic shapes, not asserted as museum or manufacturer replicas. Exact factory dimensions or markings are not claimed.

## Visual review / known verification boundary

- First native Winchester perspective and side images were reviewed. This exposed a receiver that read too tall and an overlay loading gate that read as a badge.
- Source refinement lowers/shortens the receiver, changes it to a genuinely recessed closed loading-gate mesh, slims hammer/lever hinge, and articulates the wrist/comb with less wedge-shaped butt drop.
- SVD forearm refinement uses a closed shell with actual negative ventilation openings; SVD and AWM stock openings are real annulus geometry, not black decals.
- Shared wood material color was awaiting the lead's darker walnut pass at the first render review.
- Final beauty, manifold/UV, pivot and export claims must come from the assembly lead's final native Blender tests on this exact source version.

### Native review follow-through

The lead's `Review_All27_Revision` run built all nine rifles. Native triangle counts at that checkpoint were 8,608–18,046. The native validator showed zero boundary/nonmanifold edges for the rifle meshes, but found tiny degenerate/UV-degenerate pole caps on some custom ellipsoids. This was not treated as a pass: `_ellipsoid` was changed to single pole vertices with proper triangle fans, avoiding those caps at source. The lead is also cleaning the already-saved scene's tiny degenerate vertex sets before final assembly.

The second Winchester side/perspective images were visually reviewed: receiver scale, real recessed loading gate, wrist/comb and darker walnut improved. The upper tang was then lowered to seat on the revised stock surface. These source changes are bounded; no further silhouette edits are pending.

Frozen `rifles.py` SHA-256 after these fixes:
`df8498292221bd9f7878c8bb484a73b5e199744bbf69c25b257ea99fa95a2d6e`

Final native/UV/export QA is still owned by the assembly lead. Do not substitute the prior checkpoint or the mock smoke check for that final result.

### Final rifle-cohort validation (2026-10-26)

The lead rebuilt this frozen source as `Review_Rifles_Final`; `qa/rifles_final_receipt.json` records exit code 0 / completed. I independently inspected `qa/Review_Rifles_Final_mesh_validation.json`: all **35 meshes across 9 assets** have zero boundary edges, nonmanifold edges, degenerate faces, UV-degenerate faces and invalid material indices, with UV layers present. The final Winchester perspective render was reviewed and its seated tang accepted. No rifle source fixes remain pending.

This validates the rifle cohort and the reviewed Winchester view; it does not assert visual inspection of unrendered rifle views or final master-pack export/import tests, which remain assembly-lead responsibilities.
