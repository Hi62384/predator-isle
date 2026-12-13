# Organic environment QA — 2026-10-27

## Latest high-quality follow-through — 17:39 UTC

The source working tree now includes the parent-requested high-quality follow-up.
The immutable `build/release_snapshot_0_9_3` checkpoint was not altered.
All four images in `reports/organic_realism_rendered_high/` were individually
inspected. Their source GLBs are in `reports/organic_realism_glb_high/`.

**Actual application setting: HIGH (`quality=2`), detail 0.7, weathering 0.14.**
No offline subdivision, sculpting or replacement mesh was used. The export
manifest labels each specimen's quality and exact seed. CPU lighting/camera is
unchanged from the medium evidence. This is not a pure LOD-only before/after:
the targeted source corrections below also changed the mound and sponge.

- **Mound**, seed 785122: 7,392 triangles, 2 regions. Unequal summits are now
  clipped into irregular broken/blunt ridges, not single needle apexes. Soil
  tint remains continuous. The basal apron is still relatively smooth.
- **Sponge**, seed 785237: 34,313 triangles, 2 regions. Rounded SDF pore lips,
  smoother structural noise, and shared normals across material regions remove
  the conspicuous voxel-grid cuts. Cavity darkness comes from actual depth and
  occlusion, not arbitrary dark voxel patches. Curved voids read substantially
  better; some very thin lips still look angular at close inspection.
- **Cocoons**, seed 785145: 26,970 triangles, 2 regions. Dry fibrous material is
  retained; large wraps still look slightly cord-like.
- **Membrane**, seed 785283: 11,951 triangles, 3 regions. Torn tissue is finer,
  but the thick major supports still read too much like rods. Higher resolution
  alone does not resolve that remaining art-direction limitation.

Current sponge topology was explicitly tested at all actual quality levels:
LOW 9,032 / MEDIUM 19,631 / HIGH 34,313 triangles (SDF grids 18 / 26 / 34).
The focused suite now validates those three outputs and a 50,000-triangle sponge
budget in addition to the 77 procedural forms and existing integration checks.

Successful latest receipts (exit 0, cleanup complete):

- `reports/organic_high_tests_guard_02.json`: 8.04 s, 110.0 MB peak RSS.
- `reports/organic_high_export_guard_02.json`: 3.76 s, 155.0 MB peak RSS.
- `reports/organic_high_render_guard_02.json`: 45.46 s, 308.0 MB peak RSS.
- `reports/organic_high_evidence.json`: exact source/GLB/PNG hashes and counts.

An independent reviewer inspected the actual high-detail mound, sponge and
membrane PNGs at 17:42 UTC and accepted them as a representative realistic-game-
prop baseline. The reviewer specifically retained the rod-like support limit
and made no scan-fidelity or all-definitions visual claim. The coordinated
whole-catalog numeric sweep remains a separate project-level gate.

The first high test attempt stopped on a concurrently edited RootVine parser
error, not an organic geometry failure. The owning worker corrected it and the
complete focused suite passed on the next run. The high working source is a
reviewed follow-up candidate, not a claim of scan-level photorealism or blanket
visual acceptance of every registered environmental prop.

## 0.9.3 medium-quality checkpoint — 17:32 UTC

The medium checkpoint evidence is `reports/organic_realism_rendered/`, exported through the
current normal-fidelity-corrected exporter and rendered with Blender Cycles CPU.
All four PNGs were inspected after the final successful render. They are real
exported-prop renders, **not Godot UI screenshots and not generated concept art**.

| Specimen | Geometry | Pixel assessment |
| --- | ---: | --- |
| Giant termite mound | 3,840 triangles / 2 regions | One continuous irregular earthen mass, granular soil finish and uneven spires. A hard per-quad dark patch artifact was found visually and corrected with continuous per-position color. Sharp summits and a smooth basal apron remain more stylized than the reference. |
| Cocoon cluster | 19,170 triangles / 2 regions | Dry fibrous shading and crossed irregular silk wrapping. Larger wrap strands still read somewhat like cord. |
| Sponge-like tissue | 21,442 triangles / 2 regions | Actual lobulated three-dimensional mass with varied connected voids, not a flat cellular tile. Pore rims remain visibly polygonal at this medium LOD. |
| Membrane wall | 8,248 triangles / 3 regions | Unequal torn bays, multiple non-radial support junctions and fine veins. Major supports remain too rod-like for close-up photorealism. |

These are meaningful geometry/material improvements, but **not acceptance of a
finished photorealistic pack**. The remaining limitations above were reported to
the parent for honest preview delivery. Four specimens are not proof that every
registered type has received individual visual review. No third-party reference
photograph was included as a texture or copied into the delivered project.

Current successful terminal receipts (all exit 0, cleanup complete):

- `reports/organic_realism_tests_guard_03.json`: 7.02 s, 109.4 MB peak RSS;
  all 77 base procedural forms plus anatomy, infection and extreme-DNA checks.
- `reports/organic_realism_export_guard_04.json`: 3.51 s, 143.1 MB peak RSS.
- `reports/organic_realism_render_guard_04.json`: 45.22 s, 291.6 MB peak RSS;
  two CPU threads, 24 samples, 600 × 600 pixels, shared 950 MiB guard.
- `reports/organic_realism_glb/export_manifest.json`: actual GLB counts/seeds.
- `reports/organic_realism_evidence.json`: source, GLB and PNG SHA-256 hashes.

The final mound tint correction was made at approximately 17:31 UTC and retested.
The earlier `organic_rendered_final` directory is retained as historical baseline,
not the latest result for mound, cocoon, sponge or membrane. The membrane and
sponge shape/material changes are documented in `ORGANIC_REALISM_REFERENCES.md`.

## Earlier eight-specimen baseline — superseded for four specimens

`OrganicExportVisual.gd` generated actual Godot mesh/material resources and
exported eight GLBs through the application's `PropGenerator` and `PropExporter`.
`tools/render_gallery.py` imported those files and rendered them with Blender
Cycles CPU under the shared two-CPU, 950 MiB process-tree guard.

**These PNGs are actual exported-prop render evidence, not screenshots of Godot's
UI or its renderer.** No graphical Godot/X-server access was attempted in this
lane after the environment's display restriction was reported.

- GLBs and export manifest: `reports/organic_visual_glb/`
- Earlier pixel evidence and render manifest: `reports/organic_rendered_final/`
- Successful export receipt: `reports/organic_export_guard_02.json`
- Successful render receipt: `reports/organic_render_guard_02.json`
- Focused test report with exact source hashes: `reports/organic_tests.json`

## Pixel review and revisions

All eight earlier baseline images were inspected individually:

1. **Termite mound:** open vent lumens, fused-looking earthen buttress profiles,
   irregular multi-scale erosion and separate exterior/interior/resin regions.
   Replaced the initial overly periodic fluting and symmetrical buttresses.
2. **Cocoons:** seed-varied cluster proportions, crossed variable-pitch silk
   wrapping, and low contact filaments. Replaced equal parallel spiral wraps.
3. **Web tunnel:** open hourglass/funnel-shaped silk lining, capture rings,
   connecting axial strands and secondary diagonal ties. No cave is generated.
4. **Egg casing:** a real hollow double wall with an irregular broken rim.
   Removed the initial unnecessary leg-like support strands.
5. **Neural mass:** asymmetric lobes, actual surface sulci, short irregular
   joining folds and clustered ground-contact roots. Replaced regular
   pole-to-pole noodle tracks and evenly radial needle roots.
6. **Porous tissue:** actual open pores in a raised, domain-warped cellular
   surface. Removed the initial flat hexagonal board and decorative radial ribs.
7. **Sac:** smooth swollen body, branching variable-length surface veins and
   clustered roots rather than equal meridians and a four-point pedestal.
8. **Membrane:** irregular scalloped tensioned tissue bays on branching ribs,
   fine veins and a rooted attachment. Replaced the initial rectangular
   frame-like layout and horizontal bars.

No missing-anatomy stand-ins, terrain meshes, creature bodies or manufactured
host substitutes were exported. The eight reviewed examples are representative
coverage, **not a claim that every registered variant has been manually viewed**.
These are procedural environmental foundation assets; production art direction
can still refine surface finish and species-specific detail.

## Performance and functional checks

The earlier eight-file headless export completed successfully in approximately
1.76 seconds, with a measured peak process-tree RSS of 131.5 MB. The earlier CPU
render pass completed successfully in approximately 90.46 seconds, with a peak
RSS of 281.0 MB. Both receipts confirm cleanup and shared-lock release.

The focused suite covers all 77 exact procedural Part 11/12 structures, valid
buffer sizes and indices, finite values, scale-invariant triangle degeneracy,
clockwise normals, normal length, repeatable seeds, cross-seed differences,
quality reduction, count responsiveness, missing versus referenced authored
anatomy, three real infected-host types, prepared damage, and extreme DNA at
high quality/minimum size. See the latest report/receipt for the actual terminal
result; earlier failure logs are retained as diagnostic history.

An independent full-catalog review found three initial insect LOD plateaus.
Those were corrected with real quality-dependent subdivisions for silk bridges,
silk fragments and excavated-root fragments. This did not change the eight
rendered specimen branches.

## Deliberate limits

- Recognizable anatomy remains an authored-asset requirement. The family returns
  component references for declared anatomy; the core asset loader must resolve
  them, and missing inputs remain explicit failures.
- Infection preserves and projects onto real host geometry; it is not a boolean
  fusion, tissue simulation or terrain excavation operation.
- Light/shielding and local drip/emission descriptions are integration metadata.
  They do not claim to implement global weather or simulated organ physiology.
- Hollow/cellular/branching parts can intersect internally. They are renderable
  game meshes, not guaranteed watertight fabrication solids.
