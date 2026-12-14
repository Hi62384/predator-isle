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
