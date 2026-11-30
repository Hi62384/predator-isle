# Geological cave generation and acceptance

## Delivery status

Implementation and verification are in progress. This document does **not** certify the overhaul as complete. Graphical Godot, GPU execution, rendered 60 FPS, and normal-lighting visual acceptance must be reported separately from the headless checks. The comparison baseline is GitHub `main` at `4ef20db9581a622cb3b62d5e7ad74ba0f319fdc1`.

The first development checkpoint builds without warnings. Its broad candidate survey is **not passing**: it found a production-world shared-face mismatch and stopped after 45/48 cases during a native .NET resource finalizer failure. Those reports are retained during investigation. A later focused 16-worker lifetime test passes with stable post-collection native object counts after retaining the reused source resource graph for the fixture lifetime. The full survey must still pass in one process. The latest moving-world diagnostic also retains four missed physics probes. These findings are open requirements, not waived checks.

## Formation before navigation

`CaveGeology` samples continuous, seeded three-dimensional material conditions: hardness, density, mineral composition, solubility, bedding and its normal, fracture density and orientation, anisotropy, hydraulic head and historical discharge, weakness, collapse and expansion. These quantities are shared in world coordinates; a streaming chunk does not get a separate geological seed.

`CaveErosionPlan` chooses separated recharge sources from those conditions and advances bounded hydraulic fronts through neighbouring material cells. Transmission depends on permeability, joint and bedding alignment, head differences and transport distance. Each source has finite erosion work. The plan uses sparse 56 m material cells and short three-dimensional dissolution sweeps, not a dense voxel world. Radius and height respond to dissolution, transport and expansion. Connected fronts share actual open inlet axes. Stronger material retained across the eroded volume forms solid ribs, beds and pillars; it participates in the same collision field as the walls.

Local material face measurements constrain each dissolved cross-section independently on its roof, floor and two fault sides. Those constraints retain material within the admitted sweep; they do not select a cave template. A bounded world-space deformation and small geometric detail act on both air and retained rock. The nearest two interacting natural surfaces receive a 2 m fillet, with a bounded displacement independent of the number or ordering of features.

Only after this field exists does `CaveRegionGrowth` derive landmarks and walking surfaces. `CaveGeologicalNavigation` searches the compiled field for supported floors, lateral clearance, headroom and grade. It can raise a narrow supported walking strip by at most 1.7 m. It does not carve a connection through a solid barrier or fill a chasm. Failed walking connections leave the surrounding geological spaces intact. Surface access routes are admitted afterward against the actual terrain and existing biome entrance guards. Regions may have several independent aquifers, no nearby surface entrance, or optional spaces outside the mandatory return component.

The old room/route-seeded `GrowCavernComplexes` implementation has been removed. Biological excavations remain an explicit specialized addition for insect and hive environments. Their metadata flag is necessary for the compiler to distinguish real biome excavation from a geological landmark; changing an ordinary landmark's chamber dimensions must not change terrain.

## Field, mesh and persistence contracts

- The canonical C# field implements dissolved space, retained rock, protected support, rock cover, surface access and the configured depth boundary. The absolute lower bed may intersect naturally deep erosion. Hydraulic axes stay above the reserved bed, while the canonical field prevents air below the configured floor; no descending route is inserted to achieve depth.
- Geological section normals must be finite unit vectors and their limits must be finite positive values. Compiled snapshots retain the deformation seed and section data, and copy-on-write mutations cannot change an already shared field.
- Spatial padding includes the complete deformation, anisotropic positive scalar band and fillet influence. Conservative sign proofs return uncertainty near unsupported combinations or a possible crossing. Uncertain GPU results, crossings and shared boundaries use the canonical CPU evaluator.
- The GPU layout retains five `vec4` records per feature. Natural volumes reuse route-only slots for bed/fault normals and four material limits. The shader uses the same hash, deformation, section intersections and nearest-two fillets. CPU fallback remains available outside supported GPU bounds.
- Production extraction remains at 2 m. Canonical edge refinement addresses changes of the controlling geological surface without refining every edge. Shared chunk faces and frontier collision caps use the same refined cut. Surface relaxation must retain triangle orientation and shared boundaries.
- `cave-layout-17-geological-csg` invalidates previous startup maps and entrance bakes. Verification must regenerate maps and compare regenerated entrance meshes, materials, collision and frontiers byte-for-byte with persisted payloads.

## Streaming and native physics

An entrance is needed by horizontal terrain interest even when the observer is far above or below its mouth. Publication still uses the terrain/cave surface transaction, so removing surface ground and publishing its replacement remain one coherent operation.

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
