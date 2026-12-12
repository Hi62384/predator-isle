# Six handmade/historical firearm candidate pass

This is exterior game art only. It contains no functional interiors, simulation, fabrication specification or interchangeable attachment system. Fixed default configurations and original visual-animation roots/pivots are retained. Original Library pack and runtime production GLBs are not changed by this module.

## Inspected evidence
- All six actual `authoring/baseline_previews/*_threequarter.png` images inspected 2026-10-28.
- Parent native review pages 57–58: `reports/revision/NATIVE_REVIEW_20261028_2053.md`.
- Royal Museums Greenwich AAA2515 exterior photograph, https://www.rmg.co.uk/collections/objects/rmgc-object-2513 ; inspected local study copy `reports/revision/handmade_references/rmg_AAA2515.jpg`. Copyright reference image is study-only, not used as a texture or included in the distributable asset.
- National Army Museum NAM.1994-06-2-1 catalogue https://collection.nam.ac.uk/detail.php?acc=1994-06-2-1 ; text checked, image transfer unavailable during first pass, so no claim of image comparison.

## Candidate intent
Replace uniform log forearms with tapered elliptical contours seated below the receiver; replace the scrap shotgun's pinched disconnected-looking timber blocks with one curved shoulder stock; reduce oversized pistol guard depth; preserve bounded handcrafted irregularities instead of random displacement. Replace coarse orange timber with the existing fine-grained wood maps, whose provenance remains in `assets/materials/photographic/provenance.json`. Replace near-black metal with restrained satin ferrous surfaces and muted brass, avoiding emissive or glossy toy finishes.

## Gate
Source compile is not art approval. Every model must pass the unchanged `tools/firearms/validate_checkpoint.py` culling/normals/degenerate/manifold/volume checks, source UV/pivot checks, and actual side/opposite/muzzle/three-quarter image review. Candidate outputs remain pending until these complete. Never repair visibility by double-sided materials.
