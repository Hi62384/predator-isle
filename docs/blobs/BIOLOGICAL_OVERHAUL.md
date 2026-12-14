# Biological blob reference overhaul

This development pass follows the user's forty-specimen gray/mauve organic
reference and the four supplied close-ups. It targets swollen connected mass,
porous tissue, irregular translucent webs and viscous hanging slime.

## Implemented first checkpoint

- Continuous seeded cystic, porous, webbed, fibrous and collapsed tendencies
  vary the ordinary population while retaining explicit profile controls.
- Primary tissue has less regular support spacing, broader blending, smoother
  swollen sacs, and folds concentrated in loaded lower regions.
- Local face and cavity apertures are rounded without changing their closed
  topology; every planar contour adjustment rejects inverted/sliver triangles.
- Supported membranes retain their rail parameters, with rounded holes and
  thicker rims. Network sheets use mixed three/four-hole structures, physically
  thicker opening rims and bounded curved sampling.
- Finer cords use fewer rings so the existing network budget can support more
  branching and dependent mucus strands. Parent deformation is inherited.
- Tube collars preserve tangential width while hiding outward cap sectors;
  secondary branch roots respect the tapering parent's radius.
- Material response separates smoother wet sacs, rougher porous/fibrous tissue,
  thin translucent membranes and pooled mucus. Shared texture budgets remain.
- Hanging liquid develops a narrowing neck and loaded bead before detaching.
  Existing emitter, filament and detached-drop limits remain.
- A focused `review-render` validation mode captures ordinary and reference
  studio lighting for several default seeds, including close-up evidence.

## Second checkpoint: rendered shape corrections

- Body shell vertices receive bounded tangential relaxation and projection
  to the original tissue field; verified field derivatives improve shading
  without global subdivision. Displacement remains below 0.28 grid cells.
- Porous mantles are smaller, more deeply embedded and less circular. Large
  cavities can form unequal paired chambers; surrounding pores form irregular
  clusters, with varied chamber depths and blended collars.
- Cavity and face backs use thin conforming tissue geometry. A cavity may
  span an opening in the host; only its collar requires burial in real host
  tissue. This restores organs that an over-conservative interval test omitted.
- Free limb ends are rounded inside their existing mesh allocation, preserving
  occupied bulb connections and a numeric floor for very small closing fans.
- Lower sacs and wider basal contacts add weight. Secondary branches sag more,
  and hanging tissue has a fuller cross-section.
- Every network sheet has four actual openings. Narrower connecting ligaments
  and rounded junctions replace broad triangular panels. Small sheets have
  232 triangles; marked broad sheets have a 296-triangle local allocation.
  The complete network remains capped at 104 pieces and 16,500 triangles.
- Diagnostic views isolate the body, modules, appendages and networks, with
  feature identity maps and source hashes. Tests retain population checks so
  silently omitting detailed anatomy cannot count as a successful mesh build.

## Verification record

The first published checkpoint, `5ae874140ce82577f64be4cac72ad2b568463e29`,
passed the C# warnings-as-errors build, 52,965 local geometry assertions,
9,804 four-seed render assertions, and GitHub Actions run `49180593096`.

Subsequent art reviews identified and corrected real exposed caps, rejected
cavity modules, and broad flat network panels. The two-seed art capture after
those changes passed 4,942 engine assertions with clean shutdown. A closure
simplification landed during that capture, so its manifest correctly records
the source mismatch: these images are art-review evidence, not the final
source-consistent validation receipt. The complete frozen revision will be
rebuilt and checked before completion.

The remaining review target at this checkpoint is the broad, rigid appearance
of some body curtains. Source-field bounds and their visible silhouette are
being investigated. This is recoverable progress, not a claim of an exact
reference match. No application export is required.
