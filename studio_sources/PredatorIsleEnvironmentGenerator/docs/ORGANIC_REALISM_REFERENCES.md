# Reference-informed organic realism pass

## References actually inspected

The following public photographs were downloaded to a temporary, non-delivery
reference directory and their actual pixels were inspected. The first two
attempted source endpoints returned 404/403, so different publicly identified
photographs were used; no blocked resource or private asset was accessed.
No reference photograph was imported as a prop texture or mesh.

- [African Tales — termite mound photograph](https://chrisndale.wordpress.com/2014/12/16/african-tales-termite-tunnels-termite-mounds/)
  — the viewed mound has a broad connected soil body, unequal blunt spires,
  coalesced shoulders, broken upper cavities and granular eroded surfaces.
- [ERR — marine sponge photograph](https://novaator.err.ee/1609097507/kasnad-hoiavad-infot-laheduses-ujunud-kaladest)
  — the viewed close-up has genuinely three-dimensional connected voids, very
  unequal pore diameters/depths, uneven wall thickness and fine surface porosity.
- [San Diego Zoo Wildlife Alliance — wing membrane close-up](https://sandiegozoowildlifealliance.org/story-hub/2024/09/20/local-heroes)
  — the viewed tissue shows nonuniform branching vessels, finely wrinkled
  translucent bays and unequal support thickness. This is a material/tension
  reference, not a request to recreate a bat or its anatomy.

## Original procedural changes

1. Termite-mound geometry now uses a continuous bounded multi-peak earthen mass
   with broad shoulders, anisotropic unequal peaks, localized upper erosion,
   multi-scale irregularity and soil-region variation. It is an individual prop,
   not a terrain modification. Dedicated chimney definitions still retain real
   open lumens.
2. Sponge tissue now uses a bounded three-dimensional signed-distance field:
   blended irregular lobes minus 35 unequal cavities and connecting canals.
   Marching tetrahedra extract actual surfaces of the resulting connected void
   network. It is no longer a flat perforated lattice or a grid of repeated cups.
3. Membrane architecture now has multiple differently rooted branching junctions
   and seven unequal tissue bays, fine secondary veins and localized tears. It
   no longer shares a radial umbrella hub or a rectangular closed frame.
4. Cocoon body response uses dry fibrous silk rather than smooth egg-shell
   shading. The separate silk wraps remain crossed and seed-varied.
5. Continuous shape UVs replace repeated per-quad UV resets for bulb/casing,
   chimney, neural-lobe and membrane surfaces; mound and volume surfaces have
   coherent mapped coordinates so exported PBR textures do not rely on Godot's
   triplanar-only behavior.

## Verification contract

The earlier `organic_rendered_final` gallery is retained as a **pre-realism
baseline**, not the final evidence for the revised mound, sponge and membrane.
The post-reference candidate is exported with:

`godot --headless --path . --script res://tests/OrganicExportVisual.gd -- --realism`

This creates four actual GLBs in `reports/organic_realism_glb/`. Render them with
the permitted CPU pipeline to `reports/organic_realism_rendered/`, under the
shared guard, and inspect the pixels before accepting the correction.

Consult the corresponding export/render manifests and guarded terminal receipts
for actual verification state. Numerical validity alone is not evidence of
realism. Fictional hive structures should read as plausible grown material;
this does not imply that every fictional variant is photorealistic or that every
registered type has received individual art review.

## High-quality follow-through

After actual pixel review, the mound's unequal summits were clipped into broad
broken tops. Sponge tissue received rounded SDF pore lips and normals shared
across material regions; equal base color across regions avoids voxel-grid
patches while physical roughness still differs. High uses the actual generator
quality setting, not renderer-only subdivision. The renderer inspected those
GLBs at 34,313 sponge triangles and 7,392 mound triangles. Exact counts, quality
labels, remaining visual limits and terminal receipts are in
`ORGANIC_VISUAL_QA.md` and `reports/organic_high_evidence.json`.
