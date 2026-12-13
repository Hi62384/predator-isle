# Botanical visual review — actual generated exports

## Evidence and method

All screenshots discussed here are Blender CPU renders of the **actual production Godot GLBs**, exported through the same `PropGenerator.build_result` and `PropExporter` used by the application. They are not AI illustrations, mockups, or Godot GUI screenshots. Godot display-render validation remains separate. CPU tests alone were not accepted as visual proof.

Actual public photo pixels were downloaded to a temporary reference directory and inspected, not just search descriptions:

- [English oak, Hampson Park, Wikimedia Commons](https://commons.wikimedia.org/wiki/File:1._English_Oak_(Quercus_robur)_(3607652442).jpg): uneven rounded crown, fine-scale overlapping lobed leaves, shaded interior and varied leaf orientations.
- [Male fern, Natural History Museum Vienna](https://flora.nhm-wien.ac.at/Seiten-Arten/Dryopteris-filix-mas.htm): strongly tapering feather fronds, closely paired pinnae, rounded/serrated internal pinnules and varied arching postures.

Reference photographs are **not included as game assets**. Leaf meshes and the two alpha masks are original authored geometry/texture code; no reference pixels were traced, sampled or redistributed.

## Corrections prompted by rendered failures

1. The first oak looked like a sparse tiered conifer. Its architecture was replaced with a decurrent trunk, irregular major boughs, divergent secondary leaders and connected terminal foliage shoots. Three independent seeds were rendered. A visible amputated trunk tip was replaced by a continuous first leader, and the star-like root flare shortened.
2. The first fern was a sparse set of lance leaves, then an overly transparent fine net. Paired compound pinnae, proper transverse pinnule widths and tissue fill now create recognizable feather fronds. A high-density default was rejected: medium and low now use original curved alpha-masked pinnae.
3. Alive pine was almost leafless despite 55k triangles. Original needle-spray masks now provide visible needle volume with much lower mesh cost. Spray origins are sampled directly from generated twig centerlines; the texture stem reaches the card base, small woody petioles overlap the origin, and spray direction follows its supporting twig.
4. Oak blades were too flat and uniform. The authored lobed mesh is now asymmetric, cupped and twisted, with three bounded seeded material tint groups. Plant frond lengths, widths and roll vary coherently.
5. Palm fronds were excessively broad and identical. Width and tone vary, crown dimensions are narrower, and root fibers no longer use a large oak-like flare.
6. Initial logs remained a visibly primitive hollow tube even after adding stubs and fibers. That version was rejected after the new PBR surface rerender. The reopened log pass replaces the independent tubes and circular annulus with shared asymmetric shell/cavity grids, uneven wall thickness, deep recessed end tears, short flared broken collars, and clustered unequal split fragments. Bark tiling is calibrated around 2.0 rather than 9.3. Actual-view acceptance of this reopened pass is recorded below. Debris position and orientation remain independently seeded to avoid a radial starburst arrangement.

## Latest relevant image sets

- `reports/botanical_realism_rendered/00_oak.png`: reference-guided curled/asymmetric oak foliage and three-tone canopy.
- `reports/botanical_last_rendered/00_pine.png`: visible attached needle foliage and overlapping twig supports.
- `reports/botanical_last_rendered/01_coconut_palm.png`: narrower varied pinnate fronds and fibrous base.
- `reports/botanical_last_rendered/02_hollow_logs.png`: actual hollow interior, branch stubs and split end.
- `reports/botanical_last_rendered/03_ferns.png`: efficient default-medium alpha-pinna fern.
- `reports/botanical_realism_rendered/03_ferns.png`: close-up high geometry fern.
- `reports/botanical_crown_rendered_v2/`: three-seed architecture comparison before final material/atlas refinements.

## Honest remaining visual limits

These are grounded reusable game-prop generators, **not proof that every registered plant species is a finished realistic asset**. The rendered representative silhouettes improved materially, but:

- Oak leaf-to-tree proportions and maturity profiles remain approximate; this is not a species-exact mature English oak reconstruction.
- Conifer twig/needle arrangement is a generic conifer family, not distinct anatomically exact pine, spruce and fir models.
- Palm leaflets lack species-specific tearing, old frond scars and fruit anatomy.
- Branch intersections use overlapping sweeps and can show seams close up. Log split fibers and cut stubs remain simplified, not arbitrary volumetric fractures.
- Root curtains are generated in canonical surface coordinates (+Y outward); a ceiling transform is needed for their hanging orientation.
- Snow/frost is a material treatment; specialized alien/crystal/fungal tree coatings and realistic fruits are not fully assembled botanical variants.
- Leaf masks and bark shading are authored procedural approximations, not photographic scans. The surface-material worker owns subsequent PBR refinement.

The 52 representative numerical checks and 45 parameter-effect checks passed after these changes. Assembled imported-component LOD counts are recorded in `reports/botanical_lod.json`. They complement, not replace, the pixel review above.

## Reopened hollow-log pass (after the immutable 0.9.3 checkpoint)

Reference pixels inspected: [NPS Fallen Log, Muir Woods, photograph credited to Brenna Cruz](https://www.nps.gov/places/000/fallen-log.htm). Its longitudinal tears, stepped broken wood bundles and uneven decayed shell informed the algorithm, not a texture copy. The photograph is temporary reference only and is not redistributed. The former perfectly circular hollow rim, isolated peg-like stubs and uniformly aligned comb fibers were rejected as insufficiently realistic.

Production source: `scripts/generators/RootVineGenerator.gd`. This bounded pass changes logs only; other root/vine growth forms keep their previous implementation. Final verification: 52 botanical geometry cases, 45 parameter-effect checks and nine dedicated 3-seed × 3-LOD shell tests all pass. Hollow-log triangle counts are 606 / 1,489 / 3,156 (low/medium/high). The final two views in `reports/botanical_log_frozen_pixels/00_hollow_log.png` and `01_hollow_log.png` were inspected after burying the entire first collar ring, removing its exposed skirt edge. These show the two ends of the same actual exported specimen. Source, GLB and preview SHA-256 hashes plus the terminal guarded receipt are recorded in `reports/botanical_log_final_evidence.json`. The job completed with exit 0 and cleanup confirmed. This is a grounded weathered game-prop baseline, not a photographic scan or a fully volumetric fracture simulator.
