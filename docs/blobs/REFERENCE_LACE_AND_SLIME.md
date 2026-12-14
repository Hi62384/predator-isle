# Reference lace and contact slime refinement

This follow-up builds on the verified `ea9879a` overhaul. Its visual targets
are the remaining broad smooth tissue regions, repeated rectangular web
patterns, painted-looking pigment, and weak contact slime accumulation.

## Implemented changes

- Five or six unequal pores replace the repeated four-pane membrane layout.
  Adjacent tension cells merge horizontally and vertically, internal junctions
  drift, and a bounded annulus triangulator preserves each physical opening.
  Curved surface sampling and smoothed rim normals retain the supported rails.
- Most local lace patches are smaller. Repeated middle reinforcement ropes
  are removed, while occasional border reinforcement and surface vessels sit
  more deeply in the supporting tissue. Sling shoulders have smoother slopes.
- Late secondary sacs bud from exposed load-bearing masses without covering
  existing faces, mantles or subtractive openings. They use the existing
  implicit body field and are capped at six additions per specimen.
- Raised skin grafts now use conforming backs and occupied-interval collar
  seating. Their former fixed rear offset could cross a thin supporting host.
- Shared mucus fields concentrate gloss in channels and pools. Swollen sacs
  keep their own hydrated response. Veins and connective pigment have softer
  contrast, with cloudy inclusions below the wet surface instead of more bump
  noise. Thin membrane centers are clearer than their dense ligaments.
- Nearby dry impacts coalesce into a bounded deposit. The contact pool keeps
  its original supporting plane, its footprint and load saturate, and it lasts
  longer. A shared small grid gives the meniscus actual thickness; normals
  account for footprint scale and the fading height. Water ripples stay separate.

## Retained limits

Complete networks retain the 104-piece / 16,500-triangle ceiling. Small lace
patches use 240 triangles and broad patches 296. Texture atlas dimensions and
sampler counts remain unchanged. Contact feedback retains four marks and
twelve drops per actor, with at most eight active actor pools; the shared
meniscus plane has 81 vertices and 128 triangles.

## Verification at the implementation checkpoint

The preceding `ea9879a` checkpoint passed GitHub Actions run `49185321266`,
including all three rendering methods. The new annulus algorithm independently
passed 6,000 randomized planar layouts with valid triangles, closed topology
and the exact intended triangle counts.

The warnings-as-errors build passed with zero warnings and zero errors in
13.21 seconds. Production and validation edits are frozen for an actual
engine comparison of seeds 22, 23 and 28. The review also records
camera position, floor clearance and how many body vertices belong to each
new secondary sac. Live contact residue is captured separately: static rest
inspection deliberately disables moving effects. The final regression results
and visual assessment will be recorded here after those runs complete.

## Final implementation pass

The earlier checkpoint's initial render review exposed cut-sheet-looking
membranes and stain-like contact deposits. The follow-up changes the actual
geometry and effect lifecycle rather than only increasing gloss:

- Elliptical asymmetric physical pores and thicker variable rims, with ten
  rim samples on broad sheets and a conservative annulus retry. The broad
  sheet limit is 328 triangles; small sheets remain capped at 240. The
  complete 104-piece / 16,500-triangle network budget is unchanged.
- Reserved close-detail lace spans two different published tissue supports.
  It selects exposed rim/cord vertices, rejects independent flexible
  motion, checks exterior and ground clearance at intermediate samples,
  and inherits the common deformation field. At most five draft or eight
  detailed lace links are attempted within the existing allocation.
- Nine-ring mucus strings allow up to sixteen draft or twenty detailed
  fringe pieces while using no more reserved triangles than the former
  twelve-/sixteen-piece allocation. Roots spread across different supports,
  respect local tissue thickness and retain parent motion. Secondary
  strands reject buried paths.
- Free connective ends round off, thin sheet faces retain distinct normals,
  and the attachment finish also blends translucent tube collars without
  changing their liquid category or optical thickness.
- A continuous clear film over the skin is modeled in the shared dielectric
  material, not a duplicate body mesh. Contact deposits have a sharper wet
  meniscus, pooled clots, and grazing reflectance. Idle grounded organisms
  also exude slime at solved support points without creating spray.
  The four-mark/twelve-drop/eight-pool limits remain unchanged.
- Regression checks cover supported lace, motion inheritance, membrane
  topology and allocations; the original contact pool and renderer checks
  remain enabled.

This revision includes the previously prepared merge of main at 7dae7a9.
Final engine compilation, full gallery renders, artistic assessment, and
target GPU performance remain to be verified against this exact revision.
No new local Godot render or build is claimed for this pass.
