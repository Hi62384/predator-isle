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

## Architectural opening regression

CI run [49192047950](https://github.com/Hi62384/predator-isle/actions/runs/49192047950)
passed the build, import, interactive lab (109 assertions), geometry (61,468),
Compatibility (34,674), Forward+ (6,093), and Mobile (6,093). The 40-seed
render stopped at seed 38: the extracted body retained its opening, but the
combined opaque local modules capped every sampled sightline.

The follow-up reserves a finite inner strip in each actual extracted passage
where possible, falling back to a narrower strip or the original exact
sightline for exceptionally thin geometry. Completed module triangles are
checked atomically across the reserved passages before a face publishes child
seats or a nest claims individual cavities. A conflicting decorative graft
retries at 80% and 64% of its planar footprint; a conflicting nest leaves its
individual cavities eligible. A patch that cannot preserve an opening is
explicitly omitted, rather than publishing invalid anatomy. The underlying
body and its carved openings are not changed. The same surviving strip is
protected across full, medium and far index levels, with a finer-index fallback
only when a coarser level would obstruct it. The report records rejected
attempts, open strips and LOD fallbacks. The original independent body and
module sightline checks remain and now also inspect all published LODs.

Regression coverage includes synthetic cumulative obstructions, rotated
passages, finite strip intersection, rejected-candidate rollback and LOD
fallbacks, plus seed 38 at all three quality levels and seed 40 at draft.
The full 40-seed gallery is requested again. The correction is not yet
certified by a fresh engine run; the failed run's successful stages apply to
its original revision only. Desktop GPU performance and visual comparison
against the supplied reference still require real rendered evidence.


## Free-edge and basal contact refinement

The actual engine artifact from [49200834490](https://github.com/Hi62384/predator-isle/actions/runs/49200834490) was reviewed. Its geometry log reports 71,563 passing assertions, Compatibility 34,700, Forward+ 6,098, Mobile 6,098 and the 40-seed gallery 94,859. The studio close-up of seed 28 still shows straight membrane hems, narrow folded-looking ligaments and a perched silhouette.

This follow-up subdivides the free cross-edges of each sheet (up to two small/four broad), without changing its supported side rails or physical aperture rings. The new samples follow the curved midsurface, with bounded deviation and an orientation-preserving fallback. Interior extrusion axes follow the local sheet surface, while the paired thickness tapers against the shortest midsurface edge. The per-piece limits are now 248/344 triangles; the global 104-piece / 16,500-triangle reservation is unchanged. Raised body pads have a horizontal load plane, slightly wider outward footprints and a bounded adjustment toward a common low datum. Reserved central passages remain independently checked. Pure liquid fragments skip skin microtexture and fiber atlas reads that cannot contribute to their final shading. All ordinary render captures now record actual body/appendage floor clearance and near-floor vertex count by renderer. Regression checks inspect the real closed split edges, paired thickness, and authored gravity-aligned support pads. Fresh C# compilation, engine renders, full gallery and regression gates must pass before this revision is approved. No desktop GPU performance or new visual quality result is claimed.

The same artifact's coalesced contact-pool render showed a straight clipping edge. Numerical reproduction of the shader found nonzero original coverage at 12,899 of 100,000 randomized plane-boundary samples (maximum 0.9871). A radial safety envelope makes coverage and displaced height zero before the mesh boundary; the new formula produced zero nonzero boundary samples in the same trial. The optical center is less opaque while the loaded rim retains gloss. The rendered contact-pool fixture now also freezes unrelated geometry and compares 44 edge-margin pixels and 25 interior pixels in an orthographic view against the same empty plane. This is an actual shader-path regression, not a substitute for the pending engine run. A separate numerical check of the new sheet split guard passed 200,000 randomized 3-D triangle candidates (129 conservative chord fallbacks); closed paired annuli gained exactly four triangles per split while preserving directed edge incidence and Euler characteristic. These are independent mathematical checks, not Godot build results.
