# Geological cave generation and acceptance

## Delivery status

Implementation and verification are in progress. This document does **not** certify the overhaul as complete. Graphical Godot, GPU execution, rendered 60 FPS, and normal-lighting visual acceptance must be reported separately from the headless checks. The comparison baseline is GitHub `main` at `4ef20db9581a622cb3b62d5e7ad74ba0f319fdc1`.

A later desktop capability check found that the Linux graphical desktop can access this checkout and its Godot .NET runtime. It runs OpenGL 4.5 through Mesa llvmpipe; Vulkan initialization fails because the required surface extension is unavailable. Actual renderer checks are therefore possible here, but software rendering is not evidence of hardware 60 FPS. The first graphical GPU run stopped at the mixed geological/support fixture because conservative sign screening recomputed every lattice sample on the CPU. The revised interval proof passed 613,958 field assertions, including 66,930 certified signs among 235,824 mixed-field probes, all checked against the canonical scalar. The subsequent real graphical run passed all 342 assertions across 12 GPU fixtures with byte-identical meshes and chunk frontiers; every fixture consumed GPU topology and saved canonical scalar work. Windows remains disconnected, and Vulkan parity remains unverified.

The latest verified development checkpoint is `1dbd7b1e5183b65bf7c200eadd13daecd0831c3b` on the already-existing `codex/geology-first-cave-terrain` branch. It has the same tree as local checkpoint `516b5b3a6c11952f77991e99a4934ed66c015dc1`; GitHub `main` has not yet been updated. Later changes and their final evidence are still being checked.

The first broad candidate survey found a production-world shared-face mismatch and stopped after 45/48 cases during a native .NET resource finalizer failure. The exact seam fixture now passes after welding the complete canonical endpoint, and retained fixture source resources have allowed the full 48-case baseline to finish in one process. The final candidate survey still needs the same uninterrupted run. A 64-region exploration check has also passed with stable post-collection native object counts. None of these focused results substitutes for the pending full candidate run.

The earlier moving-world misses were real physics coverage defects: a visible preview did not always have committed collision. The bounded current/ahead support fix passed a subsequent isolated 105 m/s headless flight with 2,439 physics rays and 33,921 visual ownership samples, with no misses. That run measured 7.17 ms mean, 12.03 ms p95 and 21.48 ms p99 moving wall-frame intervals, with an 84.08 ms maximum. A later exact-cut/direct-face candidate **failed** with 289/1,359 missed physics probes, 22.23 ms mean, 376.14 ms p99 and 2,359.28 ms maximum wall-frame intervals. Its measured GC pause reached 1,489.67 ms while prepared native collision attachment remained below 0.1 ms. Source regression versus host scheduling/memory pressure is being isolated with crossed frozen variants; the failed report is retained. Neither run establishes rendered FPS or final performance acceptance.

Stronger complete-route triangle checks have exposed protected-floor extraction defects. The frozen extraction fixtures now pass, but an additional non-entrance route has a real field-level defect: a tight hairpin overlaps its own finite support strips at different heights. The self-compatibility admission fix is integrated. The frozen 32 synthetic plus eight actual-world diagnostic now passes after the support-depth correction described below; the next changed formation still needs its own strict run.

The complete actual 2 m mesh of ordinary seed `132837763`, region `(-3,-2)`, fails visual acceptance: its 748 indexed chunks and 2,000,990 triangles predominantly form isolated rounded source bodies with radial narrow fingers. The tapered material faces and uneven lower bed improve local geometry but do not resolve this network-scale pattern. Final broad visual capture, morphology acceptance and persistent rebaking are held pending correction of hydraulic transport and formation exposure. No quality result is waived because a region is ordinary or visually weak.

The failing [ordinary full-region view](evidence/checkpoint2/ordinary-network-132837763.png) and the localized [basal-floor correction](evidence/checkpoint2/basal-floor-209475.png) are retained with their exporter JSON metadata in the same directory. These are neutral offline renders of production triangles, not game screenshots. The original extraction paths in the metadata identify intermediate files; the checked-in images and source/DLL guards preserve the reviewable result without committing large raw PLY meshes.

The original nested-terrain specification explicitly stops nesting at 4,000 m: the physical sizes remain 32, 160, 800 and 4,000 m, and all farther terrain uses 4,000 m tiles. The earlier interpretation of “layers 4 and 5” as another physical nesting level was incorrect. An uncommitted 20 km grouping experiment was removed without changing the verified streaming fixes. The corrected startup check measures outer distance bands 4 and 5 within the existing 4 km far window, separately recording job admission and visible publication. The actual main-scene check now passes: band 5 starts at ordinal 36 immediately after the inner-three completion count of 35 (2.718 ms later), instead of ordinal 41 / 52.366 ms. Physical Ring 4 publication coincides with Ring 3 completion; all 24 dimension and scheduling assertions pass.

### Findings after the second checkpoint

The live terrain loop did not call its existing camera-follow/prefetch API. After integrating it, two additional scheduling defects became visible: movement could still be classified as stationary startup, and full middle previews were admitted despite existing visible ground. The corrected strict 27-second diagonal 105 m/s run passed 2,169 physics rays, 29,502 visual ownership samples and 3,278 near-detail frames without misses. It produced 105 fine cells and 60/9 newly visible middle/outer tiles. Headless wall intervals were 8.244 ms mean, 42.394 ms p99 and 149.559 ms maximum, with about 976 MB peak RSS and a 58.609 ms maximum recorded GC pause. Coverage is improved; stable 60 FPS remains unverified and these intervals still fail that pacing target.

An actual OpenGL main-scene flight on seed `73921` passed 237 focused checks over 213 frames and three `CaveCollision` floor samples. Its [in-game capture](evidence/checkpoint3/live-entrance-73921.png), with [provenance](evidence/checkpoint3/live-entrance-73921.json), exposes a roughly 420 m uniform access tunnel. This is retained as a visual failure. The software renderer showed 3–5 FPS; that is not a hardware performance result.

The entrance candidate now surveys natural upper floors and ledges and distinguishes a short surface breach from the already-existing void beyond it. The compiler stops adding entrance excavation at that boundary. However, all 16 fixed actual-world survey regions currently lack an admissible short entrance. That failed cohort is retained. It must not be hidden by silently rebaking empty entrance maps or restoring the long-drilling fallback. The complete formation audit found 15 active regions with only four natural walking edges. Of 1,260 fixed ordinary columns, 1,202 have 8 m headroom, but only 168 meet the 8 m-wide support test; median actual floor grade is 0.629. The nearest shallow floor is still 34.02 m below the surface. The unintended projection of bedding planes along hydraulic axes and universal near-surface caprock admission are confirmed blockers. Fixed-plane variants that collapsed the networks into small disconnected voids were rejected and remain outside the live core.

The stronger 40-case route diagnostic retained 50 failures: 44 entrance-mesh failures and six references to one relaxed vertex below Y = -1000. All eight actual-world cases completed their sampled routes without collision failures. The candidate correction increases only the narrow protected support's underside to 4 m so supported grades through 0.5 remain resolved at the unchanged 2 m extraction grid; its scalar, shader, overlap and indexing contracts are updated together. A relaxation clamp addresses the absolute-depth leak. The isolated frozen 40-case diagnostic then passed all 477,543 assertions with zero failures, preserving all 32 synthetic cases (26 admitted, six inactive) and eight actual-world cases. It measured 48 routes, 9.197 km, 5,403 stations and 32,418 collision-source rays, with 2,821 exact lower-bed vertices and none below Y = -1000. This run deliberately retains the earlier long entrances to prove the correction independently; it does not certify the newer natural-opening formation. The integrated build separately passed 279,171 mesh-integrity assertions, 613,958 field assertions and all 342 real OpenGL GPU assertions on DLL SHA-256 `ca5e83e8b68aecd5b4f9b6da0fdffc05ab70d050c2a76bab39ed46ff789dcb28`.

## Formation before navigation

`CaveGeology` samples continuous, seeded three-dimensional material conditions: hardness, density, mineral composition, solubility, bedding and its normal, fracture density and orientation, anisotropy, hydraulic head and historical discharge, weakness, collapse and expansion. These quantities are shared in world coordinates; a streaming chunk does not get a separate geological seed.

`CaveErosionPlan` chooses separated recharge sources from those conditions and advances bounded hydraulic fronts through neighbouring material cells. Transmission depends on permeability, joint and bedding alignment, head differences and transport distance. Each source has finite erosion work. The plan uses sparse 56 m material cells and short three-dimensional dissolution sweeps, not a dense voxel world. Radius and height respond to dissolution, transport and expansion. Connected fronts share actual open inlet axes. Stronger material retained across the eroded volume forms solid ribs, beds and pillars; it participates in the same collision field as the walls.

Local material face measurements constrain each dissolved cross-section independently on its roof, floor and two fault sides. Existing folded bed phase and mineral composition also produce cemented strata, increasing resistance and reducing permeability and solubility. Flow transmits through the combined matrix, bedding plane and fracture plane permeability, so it is not restricted to one fault direction. Those constraints retain material within the admitted sweep; they do not select a cave template. A bounded world-space deformation and small geometric detail act on both air and retained rock. The nearest two interacting natural surfaces receive a 2 m fillet, with a bounded displacement independent of the number or ordering of features.

Neutral mesh review exposed a weakness in the first development checkpoint: many 85–101 m hydraulic spans still had nearly constant 10 m radii and inactive material faces. Their surfaces were confirmed as geological features, not entrance routes. The current implementation carries actual upstream/downstream hydraulic apertures and stronger material-face retention through the canonical CPU and GPU fields. A tapered envelope is evaluated analytically without adding primitives or lowering mesh resolution. This correction still requires fixed-view and full-cohort visual verification.

At the absolute lower limit, a spatially coherent impermeable bed retains up to 18 m of uneven material according to formation resistance and historical dissolution. Natural fully eroded windows can still reach Y = -1000. This applies only to the geological union, before any protected access geometry; the absolute lower boundary remains authoritative and legacy scalar geometry is unchanged.

Only after this field exists does `CaveRegionGrowth` derive landmarks and walking surfaces. `CaveGeologicalNavigation` searches the compiled field for supported floors, lateral clearance, headroom and grade. It can raise a narrow supported walking strip by at most 1.7 m. It does not carve a connection through a solid barrier or fill a chasm. Failed walking connections leave the surrounding geological spaces intact. Surface access routes are admitted afterward against the actual terrain and existing biome entrance guards. Regions may have several independent aquifers, no nearby surface entrance, or optional spaces outside the mandatory return component.

The old room/route-seeded `GrowCavernComplexes` implementation has been removed. Biological excavations remain an explicit specialized addition for insect and hive environments. Their metadata flag is necessary for the compiler to distinguish real biome excavation from a geological landmark; changing an ordinary landmark's chamber dimensions must not change terrain.

## Field, mesh and persistence contracts

- The canonical C# field implements dissolved space, retained rock, protected support, rock cover, surface access and the configured depth boundary. The absolute lower bed may intersect naturally deep erosion. Hydraulic axes stay above the reserved bed, while the canonical field prevents air below the configured floor; no descending route is inserted to achieve depth.
- Geological section normals must be finite unit vectors and their limits must be finite positive values. Compiled snapshots retain the deformation seed and section data, and copy-on-write mutations cannot change an already shared field.
- Spatial padding includes the complete deformation, anisotropic positive scalar band and fillet influence. Conservative sign proofs return uncertainty near unsupported combinations or a possible crossing. Uncertain GPU results, crossings and shared boundaries use the canonical CPU evaluator.
- The GPU layout uses six `vec4` records per feature. Natural volumes explicitly store bed/fault normals, four material limits and the hydraulic aperture at both endpoints. The shader uses the same hash, deformation, tapered envelope, section intersections and nearest-two fillets. CPU fallback remains available outside supported GPU bounds.
- Production extraction remains at 2 m. Canonical edge refinement addresses changes of the controlling geological surface without refining every edge. Shared chunk faces and frontier collision caps use the same refined cut. Surface relaxation must retain triangle orientation and shared boundaries.
- `cave-layout-20-natural-surface-breach` invalidates previous startup maps and entrance bakes, including material-field caches from the published development checkpoint. Verification must regenerate maps and compare regenerated entrance meshes, materials, collision and frontiers byte-for-byte with persisted payloads and after complete neighbouring-region discovery. Rebaking is held while natural entrance formation fails its fixed cohort.

## Streaming and native physics

An entrance is needed by horizontal terrain interest even when the observer is far above or below its mouth. Multiple nearby mouths are admitted into the existing bounded 64-column surface budget; a candidate that does not fit cannot suppress a later small mouth. Publication still uses the terrain/cave surface transaction, so removing surface ground and publishing its replacement remain one coherent operation.

Preparing a Godot `ConcavePolygonShape3D` face array does not itself prepare Jolt's native acceleration structure. `TerrainPhysicsPreparation` builds that exact structure with an inactive private-space query before live attachment. This is enabled only for the supported Jolt/default-thread configuration, with a bounded lease pool and explicit main-thread ownership of spaces and shape initialization. Other physics modes retain the original path. Worker preparation latency, live attachment latency, streaming throughput, frame intervals and memory are separate measurements.

The stronger moving-world observer measures both visible terrain ownership and actual physics rays. A visually present preview is not evidence that physical ground exists. Preview collision, clipped-parent preparation, cancellation and shutdown are required parts of final streaming verification.

## Reproducible checks

Build with Godot 4.6.1 .NET and .NET 8:

```sh
dotnet build PredatorIsle.csproj --nologo -warnaserror
godot --headless --path . res://tools/csharp/migration_checks.tscn -- geological-field-only
godot --headless --path . res://tools/csharp/migration_checks.tscn -- mesh-integrity-only
godot --headless --path . res://tools/csharp/migration_checks.tscn -- field-only
godot --headless --path . res://tools/csharp/migration_checks.tscn -- network-only
godot --headless --path . res://tools/csharp/migration_checks.tscn -- worker-only
godot --headless --path . res://tools/csharp/migration_checks.tscn -- cave-integration-only
godot --headless --path . res://tools/csharp/migration_checks.tscn -- cave-authority-only
godot --headless --path . res://tools/csharp/migration_checks.tscn -- cave-exploration-only
godot --headless --path . res://tools/csharp/migration_checks.tscn -- bake-startup-caves
godot --headless --path . res://tools/csharp/migration_checks.tscn -- verify-startup-caves
```

Run `cave_geometry_survey.tscn -- cases=32 actual-world=16` for the fixed schedule of 32 synthetic and 16 production-terrain cases. Rejected regions and failing cases remain in the report. It samples actual scalar geometry and production meshes: volume, depth distribution, widths and heights, asymmetry, floor and ceiling relief at physical distances, curvature, sightlines, local connectivity/loops/retained rock, repetitive corridor traces and similarity of geometric distributions. The baseline and candidate must use the same instrument version. These are bounded estimators, with sampling limits recorded in each report, not a proof about every world location.

`cave_mesh_evidence_export.tscn` exports actual production mesh vertices and source metadata for neutral review. Offline renders of those vertices must be labelled as offline geometry evidence. They are not in-game screenshots and cannot establish material blending, lighting transitions, rendered seams or GPU frame pacing.

## Acceptance ledger

Final evidence and exact results will be recorded here after the current verification runs. Required gates include:

| Requirement | Evidence required before acceptance |
|---|---|
| Geology controls shape | Route-removal and landmark-mutation counterfactuals; formation determinism; ordinary neutral mesh review |
| Diverse geometry | Fixed-cohort baseline distributions and representative network/interior/cross-section views, including weak cases |
| Safe traversal | Full protected-route floor/head/shoulder checks against extracted triangles; live physics at generated locations |
| Depth and cover | Real generated contact with Y = -1000, no air below it, conservative caprock checks and varied depth distributions |
| Continuity and integrity | Shared face values and cuts; independent region/discovery order; oriented manifold meshes and matching collision/frontiers |
| All biomes | Specialized crystal, frozen, magma, insect, hive and default behavior through the live field and payload pipeline |
| Cache safety | New signatures, regenerated startup maps/entrances, fresh-process byte comparisons and cache eviction/restart checks |
| Multiplayer authority | Canonical peer identity/payload equality, actual underground actor collision, join/promotion/removal retention |
| Streaming and lifetime | Near-first rings, immediate layer 4/5 scheduling, moving visual and physical coverage, bounded queues/caches, cancellation/shutdown |
| Performance | Separate stationary/moving frame percentiles, generation latency, throughput and memory; rendered 60 FPS at 105 m/s |
| Visual finish | Dozens of ordinary regions, normal lighting/materials, entrances from both sides, high-speed loading and no seams/flashing |

Unavailable graphical or GPU checks remain explicitly unverified. A passing headless suite alone is not full acceptance.

### Publishing size gate

The repository-wide 50 MiB check reports four already-published animal `.blend` files (lion, cougar, polar bear and tiger). Their staged blob IDs are identical to the baseline. They are unrelated to this work and remain unchanged. Every added/modified cave, terrain and verification file in the first checkpoint is below 50 MiB (largest 72,861 bytes). The existing full-snapshot gate has not been weakened or reported as passing.
