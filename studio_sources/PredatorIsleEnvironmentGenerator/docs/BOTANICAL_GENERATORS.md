# Botanical geometry and component provenance

## Implementation

The five botanical families are CPU-only GDScript generators. They return packed vertex, unit-normal, UV and clockwise triangle-index arrays; region material dictionaries; and optional reusable component placements. They do not allocate scene-tree nodes or GPU resources. Private `RandomNumberGenerator` instances derive solely from DNA seed, so calls do not depend on global RNG state.

- **Tree:** curved, tapered and fluted trunk/branch/root sweeps; decurrent broadleaf crowns with heavy irregular scaffold boughs, divergent secondary leaders and dense attached terminal shoots; conifer-specific excurrent growth; phyllotactic component placement. Deciduous, conifer, palm, willow, acacia, baobab, mangrove and bamboo growth have different silhouette rules. Oak, maple, birch and beech have structural proportions, not only color changes. Forks, aerial wrapping roots, buttress changes, a lower hollow-tree opening, and fallen damage state are supported.
- **Plant:** folded curved grass ribbons, attached seed heads and cattails, woody shrub branching, flowers assembled from stems/leaves/petals, bipinnate fern growth using paired tapered compound pinnae, broadleaf petioles, rosettes, ribbed branching cacti and flattened prickly-pear pads, floating split lily pads, and kelp fronds. No water surface is generated.
- **Fungus:** irregular parametric rolled caps and stalks; separate cap, stalk, gill and spore regions; geometric underside gill folds; shelf profiles, puffball pores, coral branching, club profiles, mycelial networks and hanging strands. Luminous tissue is a localized material property.
- **Root/vine:** logs use a shared noncircular tapered shell and eccentric cavity, recessed jagged end profiles, unequal fracture bundles, and broad asymmetric broken branch collars. UVs remain continuous around the shell and along the centerline. Stumps, spreading roots, root curtains, surface networks and winding vines retain their separate rules. Roots, vines and leaves are attached to their source centerlines. World-surface attachment remains the terrain integration layer's responsibility.
- **Debris:** deterministic scatters of original leaf/petal/frond components, branched twigs, curved bark strips, simple seed/pod profiles and moss fibers. Complex shells/anatomy and realistic fruit/pinecones are not substituted by these simple shapes.

Meshes use intersecting embedded branch sweeps, not volumetric unions. They are game-rendering meshes; they are **not guaranteed manifold solids for manufacturing or watertight Boolean editing**. Foliage is intentionally double-sided. LODs regenerate bounded simpler versions rather than performing mesh-decimation at runtime.

## Authored components

`assets/hybrid_components/components.json` maps eleven component IDs to included OBJ resources. `author_components.py` reproduces the original low-poly, UV-mapped leaves, needle spray, pinnate palm frond and petal. These are **original mathematical authoring**, not Blender-authored licensed plant models or downloaded packs. Every generated placement is flattened by the production assembly path into compatible mesh surfaces for export and preview; there is no node per leaf.

## Parameters

Common DNA fields: `seed`, `size`, `variation`, `detail`, `weathering`, `damage`, `quality` (0–2), `params`. Definition parameters are overridden by DNA `params`.

| Family | Effective family parameters |
|---|---|
| Tree | `growth_form`, `species`, `branching_pattern`, `canopy_dimensions`, `age`, `environmental_adaptation`, `height`, `trunk_radius`, `trunk_taper`, `trunk_curvature`, `curve`, `branch_count`, `branch_angle` (radians from vertical), `branch_angle_degrees` optional alias, `branch_length` (meters), `canopy_density`, `leaf_density`, `leaf_size`, `leaf_shape`, `root_density`, `buttress_intensity`, `alive`, `dead`, `hollow`, `damage_level` |
| Plant | `growth_form`, `height`, `blade_count`, `blade_width`, `blade_curvature`, `seed_head_probability`, `branch_count`, `density`, `leaf_size` (.28 nominal), `age`, `wind_response` (grass rest-bend and host metadata), `flower_color` |
| Fungus | `growth_form`, `height`, `count` / `cluster_count` / `cluster_density`, `cap_radius_ratio`, `cap_width` multiplier, `hollow`, `luminescence` |
| Root/vine | `growth_form`, `length` / `height`, `radius` / `trunk_radius`, `decay`, `hollow`, `split` |
| Debris | `growth_form`, `count` |

Species can be overridden using DNA params; leaf/template selection and growth taxonomy then follow that species. Canopy dimensions are a three-number meter array. Branching patterns include irregular, alternate, opposite and whorled. Age changes trunk/crown proportions; wind/dry/wet adaptation changes lean/canopy/root behavior.

Tree/fungus detail adjusts geometry resolution; small-plant/root/debris detail adjusts material relief or surface-pattern frequency (leaf UV veins stay at one atlas tile). Quality adjusts structural resolution/counts. Component counts are bounded (tree broadleaf 260/800/1800 terminal-leaf caps for decurrent broadleaf trees and conifer 70/160/360 caps); branch/root growth and recursive fungi are bounded. Small clutter is appropriate for downstream regional MultiMesh batching.

## Honest coverage limits

A registered species is not a species-exact botanical model. Catalog definitions reuse family rules and selected proportion/material/leaf profiles. Some named plants are still growth-family approximations; exotic flower anatomy, fruit on trees, latex/resin collectors are not implemented as specialized visible structures. Grass `wind_response` controls coherent directional rest-bend and transferable susceptibility metadata; no global weather or animated wind simulation is claimed. Snow/frost foliage currently uses material tint, not geometric snow. Crystal/alien/fungal tree infection is not cross-family coating assembly. Those catalog labels must not be described as separately completed visual assets merely because their names or colors differ. The same caveat applies to all additional metadata not listed in the effective parameter table.

Generated branch intersections can show seams under extreme close inspection. The hollow-tree cavity is a low-cost opened and lined trunk, not volumetric remeshing. Prepared damage is inexpensive shape/foliage/break-state variation, not live cutting simulation.

## Verification

`tests/BotanicalTests.gd` runs 52 representative CPU checks across all growth forms: identical-seed reproducibility, different-seed variation, finite data, attribute sizes, valid indices, normalized normals, clockwise winding, no degenerate triangles, component existence and monotonic low/high raw mesh triangle budgets. Actual imported component triangles are measured by the common production assembly tests, not the raw CPU triangle count.

`tests/BotanicalVisual.gd` exports eight real production assets through `PropGenerator.build_result` and `PropExporter` for bounded Blender CPU pixel QA. This does **not** claim a Godot GUI screenshot or runtime-render validation. The shared coordinator owns test/render execution and reports current outcomes in `reports/`.

`tests/BotanicalParameterTests.gd` passes 45 explicit checks and additionally checks explicit family controls and common shape/detail/damage controls. `tests/BotanicalCrownVisual.gd` exports three distinct seed examples each for the revised oak and fern architecture.

Assembled fern LOD budgets (including imported templates): low 368 triangles, default medium 1,888 triangles, close-up high 35,080 triangles at the representative catalog definition. Medium/low use a curved 4-triangle alpha-masked whole-pinna component; high uses compound pinna geometry. The original mask includes individually drawn pinnules and veins. Conifers use original crossed 12-triangle needle-spray masks instead of spending tens of thousands of triangles on visually invisible needles. `author_foliage_textures.py` reproducibly authors both masks. No photograph pixels are sampled. Explicit atlas paths and alpha-scissor materials survive production GLB export.

### Reopened log realism verification

`tests/BotanicalLogTests.gd` validates nine seed/LOD combinations for shared UV seam closure, positive and varied cavity-wall thickness, nonplanar broken rims, determinism and a 6k-triangle upper budget. Actual hollow log uses 606 / 1,489 / 3,156 triangles. `tests/BotanicalLogVisual.gd` exports the production mesh from multiple orientations. The two final inspected previews and exact hashes are recorded in `reports/botanical_log_final_evidence.json`. Other root/vine forms were not redesigned in this pass.
