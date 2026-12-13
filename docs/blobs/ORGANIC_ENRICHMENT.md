# Organic enrichment and close-up corrections

Base: main at 5471aaf, following the user-approved surface-realism merge.
The in-game screenshots reported squared supported-sheet cutouts, stepped
facial/cavity apertures, outward teeth, sparse biological clutter, uniform
gray materials, small localized fluid effects, and slow loaded seed 22.
The supplied forty-specimen reference remains the visual target.

## Geometry
- Chain-supported sheets retain their actual deformation parameters and
  sealed two-layer topology. The former rectangular cutouts receive
  curved irregular 16–20 point rims and annular triangulation.
- Facial and cavity-nest grid openings acquire a rounded inner contour
  through validated annular triangles. Where a concave grid boundary cannot
  accept the contour, local relaxation preserves triangle orientation.
- Teeth use the actual fitted aperture and real wall seat, point inward,
  and are shortened or omitted when the whole tooth cannot fit.
- Additional rootlets, secondary forks, tissue knots and thin-necked sacs
  seat on published body or network triangles, retain shared deformation,
  respect existing controls, and are culled with close-range detail.

## Costs and materials
The structural network retains its prior 16,500-triangle allocation.
A separate 4,500-triangle allowance is shared by extra mucus and up to
32 secondary pieces, with a hard total of 21,000 triangles and 144 pieces.
At most six new sacs are translucent, and their combined surface-area
proxy is limited to 0.86 times squared body size; overflow remains opaque.
Veins, regional pustules, muted bruised violet/mauve pigmentation and
roughness variation break up the gray surface while retaining wet
dielectric shading. Clear slime strands skip atlas sampling, and opaque
membranes share the ordinary opaque render batch.

## Fluid effects
Ordinary specimens reserve up to 12 draft or 16 detailed permanent
fringes. Live source capacity rises from six to ten per actor, retaining
the global 42-source limit and one mist source per actor. Detached
drops use a 24-instance bounded pool; strand segments remain bounded by
10 * 3 * 5. Larger strings, drops, and pulsating secretion beads use
pooled geometry; native effect-transform updates are capped at 30 Hz of
simulation time.

## Verification and manual use
Blob Lab provides a transparency isolation switch, FPS, CPU simulation
step timing, transparent triangle/area counts and effect counts. Compare
detailed seeds 22 and 28 with transparency, effects and exact-rest mode.
The render fixture profiles the actual loaded default detailed seeds
22 and 28 in rest, animation, live effects and transparency-hidden modes.
Post-draw wall timing on the software renderer diagnoses relative costs;
physical GPU performance and the original FPS spike remain unverified.
Existing topology, attachment, material, interactive lab and both
renderer gates and the 40-seed gallery remain active. Artistic parity
must be assessed from actual Godot renders.

A numerical 2D contour sweep covered 120 varied synthetic aperture grids at
resolutions 32, 34, 44, 52 and 54. All 120 accepted an inset ring with
orientation-preserving annular triangles (12,474 triangle checks). The
production path also rejects nonadjacent intersections and outer-boundary
crossings. These independent numeric exercises do not replace Godot 3D
mesh, renderer or gameplay verification. A previous rectangular-sheet
parameter-space sweep passed 5,400 triangle winding checks. Only stale
validation runs on this dedicated enrichment branch may be superseded by
its newer checkpoints; other branches retain their CI concurrency policy.

## Compact-growth regression correction

Run 49065367431 compiled and passed interactive/geometry tests, but
render population validation found exactly one extra rootlet and no
translucent sacs per ordinary specimen. Compact shapes use a 2.4 or
3.3-radius centerline; the common vine validator demanded more than five
radii. A failed compact attempt did not advance the accepted-piece-based
schedule, so subsequent candidates repeatedly tried the same impossible
shape. The correction retains the original strand rules, validates compact
sweeps with their real variable radii, forward direction, curvature and
neck/end taper, and schedules families by eligible attempt rather than
successful piece count. It logs rejection categories and occupied sectors.
The same minimum population requirement now runs in the early geometry
stage, with independent compact-profile regression checks and real mesh
bladder cross-section checks. No triangle, transparency or emitter caps
were raised to fix the failure.

## Final visual review and distribution correction

Reviewed the actual run-46 gallery and original neutral/Forward+ studio
close-ups from c3f7338 against the supplied reference. All ordinary drafts
had 24 secondary growths, all eleven detailed specimens had 32, but
only 16/40 draft specimens had translucent sacs. Rejection diagnostics
showed many zero-sac specimens had no compact rejection at all: network
roots consumed the allocation before lower-ranked shell sites were
considered. The new shell-first compact pass reserves preferred sites
for two draft or three detailed sacs without increasing the existing
piece, triangle or transparent-area caps. The population gate now requires
at least eight of eleven draft specimens and at least 75% of the rendered
ordinary population to have a physical translucent sac. The reviewed
images also exposed excessive magenta saturation. Muted mauve pigment
constants and a shared linear-color saturation adjustment preserve
regional variation while avoiding the saturated pink/purple cast.
Actual reference parity remains an artistic goal, not a numeric guarantee.

## Runtime allocation and deformation cost

The detailed seed-22 benchmark showed a recurring CPU step cost of roughly
15–17 ms on the software-rendered runner, independent of the isolated
3.8-second Forward+ frame. Chain QA previously copied every packed edge,
face and offset array on each candidate pose, and rebuilt per-vertex frame
maps on every retry. Runtime chains now cache immutable QA arrays, parameter
slots and reusable scratch buffers at configuration time; every original
edge and face check remains. Public inspection still reads its supplied
QA dictionary. Body support now maps each sample once per solve and reuses
its computed ground gap. Irrelevant gait modes skip traction evaluation,
and identity deformation terms avoid redundant exponential/square-root work.
Added regressions compare cached and uncached full-mesh guard decisions
and the independent two-pass ground contact calculation. These are CPU
cost reductions, not a claim about the original hardware-specific spike.

## Effect initialization and frame-stall diagnostics

The old detailed seed-22 Forward+ run recorded an isolated 3817.07 ms
frame during live effects. Its cause was not measured. Godot's official
pipeline-compilation guidance describes late instancing of particle and
mesh effects as a possible source of stutter. The runtime now instantiates
one hidden, non-emitting, disabled template of the actual drop, filament
and mist factories during full blob generation on RenderingDevice backends.
The template is owned by the workshop/validation scene, consumes no live
emitter slots, and is not duplicated. Compatibility is intentionally not
claimed to precompile hidden nodes. The loaded-blob benchmark includes a
second effect activation, measures first and steady frames, separates CPU
simulation from effects, and reports mesh/surface/draw/specialization
pipeline compilation deltas during the stage and the peak frame.
Reference: https://docs.godotengine.org/en/stable/tutorials/performance/pipeline_compilations.html

Integration base is now main 329990d (25 commits newer than 5471aaf),
with all 18 enrichment file changes preserved by exact Git-tree comparison.
The new revision must pass the full renderer and gallery workflow before
merging. Hardware-specific FPS and visual parity still require real review.
