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

## Validation at the first checkpoint

The integrated C# build passes with warnings treated as errors under .NET8
and Godot4.6.1 .NET. Geometry, renderer and visual comparison checks are in
progress. This checkpoint is recoverable implementation progress, not a claim
that the reference has been matched or that all tests have passed.

The final report in this file will record exact verification and remaining
limitations after rendered review. No application export is required.
