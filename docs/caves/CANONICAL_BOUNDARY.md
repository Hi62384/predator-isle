# Canonical terrain and cave boundary

This records the boundary implementation and its development evidence for the
traversable cave overhaul. It is not the final integrated release acceptance.

## Confirmed defects

The old cave surface sampled a two-metre bilinear height field while the fine
terrain used one-metre triangles. These are different surfaces even when they
share corner samples. The fixed test cohort measures discrepancies up to
0.931239 m on its hillside and 1.728690 m on its mountain. Post-upload border
fitting and corrective bridge triangles then changed cave rendering without
changing the corresponding collision mesh. Their result depended on which
preview surface happened to be present.

The original rendered baseline did not publish its entrance: it timed out
waiting for the required fine terrain rim. Consequently, this work does not
claim a captured reproduction of the user's exact original striped frame.
The surface mismatch, render/collision divergence, and deadlocked rim demand
were independently established from production code and executable fixtures.

The stricter replacement tests exposed additional numerical defects at roughly
10 km from the origin. A float triangle centroid could round onto the next
64 m ownership column and discard a triangle. Independently rounded ground
intersections could also produce a vertical sliver, an exact opposite pair of
zero-volume triangles, or a missing collinear intermediate vertex. The saved
failure reports retain these witnesses; none of their manifold gates was waived.

## Geometry contract

`CaveSurfaceContext` evaluates the same one-metre, anti-diagonal triangle
interpolation as the authoritative fine terrain. Its integer corner heights
are represented as floats before interpolation, matching actual mesh vertices.
The portal field identifies this canonical mode explicitly.

`CaveMesher.Portal` retains the normal two-metre cave lattice away from the
ground. A one-metre band around the ground uses the terrain's triangulation.
Shared transition-face patterns include refinement from both face and edge
neighbors, so a refined neighboring cell cannot leave an unmatched midpoint.
The frontier extractor visits these same face patterns.

Ground-controlled intersections use the actual terrain plane rather than a
clamped scalar approximation. Their Y coordinate is evaluated at the final
float X/Z position. Ground vertices and original shared-face intersections
remain pinned through relaxation. Shared-face provenance is retained when
float height rounding moves a vertex a few millimetres from a horizontal
chunk plane.

At distant coordinates, canonical zero-area topology is repaired using existing
vertices. Oppositely oriented coincident zero-volume faces cancel; collapsed
terrain faces are retriangulated only with their actual adjacent terrain face,
with positive projected area and no duplicate diagonal. A zero-area outer-cut
polyline can be dropped without removing terrain coverage. No vertex offset,
endpoint relocation, isolated face reversal, double-sided material, or visual
fog workaround is involved. Column ownership uses a double-precision centroid.

Rendering and collision consume the same final triangle arrays. The publication
system can partition those arrays for bounded uploads, but it does not fit or
stretch the finished geometry afterward.

## Ownership and streaming integration

Each published entrance keeps a bounded set of exact one-metre terrain rim
cells. These are independent immutable terrain products, retained while the
entrance is visible. The nested terrain ring layout is preserved. Its ordinary
preview and coarse layers use the existing ownership masks to suppress their
overlap with the exact rim and the committed cave replacement.

Rim demand is registered for reserved entrance columns before worker admission,
including the first stationary entrance before a cut or lookahead request
exists. Readiness still requires actual attached, visible, unmorphed fine
meshes; there is no headless exemption. A transaction publishes the complete
terrain/cave ownership change only after its mesh and collision dependencies
are ready. Retired meshes are checked before restoring a material override.

The default preview-seam path now updates ownership and cheap material flags.
It does not scan and refit whole cave meshes or create corrective bridges.
The old classification helpers remain available only for explicit diagnostics
and compatibility tests.

Temporary frontiers close only unloaded underground air. Canonical daylight
and ground-controlled faces are excluded, including numerical slivers whose
centroids resolve to the exterior surface. Actual cave frontiers retain matching
wall intersections and native collision until their neighboring cells publish.

## Focused verification

`tools/csharp/cave_canonical_boundary_check.tscn` runs the production portal
mesher against independently sampled terrain. The fixed cohort covers flat,
hillside, cliff, mountain, coast, adjacent actual openings, a cliff at
`(10432, 0, 512)`, and a mountain around `(-10688, 64, 8960)`.

The latest retained strict runs passed 3,577,172 headless checks and 3,577,188
rendered checks. Their reports contain matching executed module identity and
on-disk assembly SHA-256. These are development builds, not a claim that later
uncompiled source edits were tested by those runs.

The checks include:

- Exact matching intersections across neighboring X/Y/Z cells and terrain rims.
- No internal unpaired, multiply incident, or inconsistently oriented edges.
- Positive terrain winding and independently evaluated vertex/triangle planes.
- Shared vertex normals in the appropriate visible hemisphere.
- No phantom frontiers on pure daylight terrain.
- Actual Godot native collision rays across terrain and cave boundaries.
- Actual native cave frontier shapes and floor rays for adjacent openings.
- A stationary entrance requesting and retaining its exact rim outside the
  ordinary moving preview's initial radius.

The recorded maximum ground-vertex error is 0.0000076294 m. The largest
triangle-centre discrepancy is 0.002963 m in the distant steep fixture, where
float query position error is amplified by the slope. The largest measured
native collision height error is 0.0002633 m. The adjacent-opening fixture
checked 1,644 frontier triangles, 200 matching wall vertices, and two native
frontier shapes.

The generic geological normal probe samples across neighboring one-metre
terrain planes on the sharpest mountain. Its disagreement count is reported;
the terrain-specific positive winding and plane tests remain strict.

## Evidence and visual scope

`evidence/overhaul/canonical-*-before.json` preserves ownership, projection,
opposite-face and collinear-topology failures. The corresponding headless and
rendered `canonical-boundary-*-after.json` reports retain the passing matrix.

The canonical viewport uses actual production meshes, backface culling, neutral
materials, and independently built surrounding one-metre terrain. This is an
adversarial continuity fixture rather than a natural cave character survey.
The first mountain camera was discovered to be below its rising terrain;
those images are explicitly excluded as usable visual proof. The latest
rendered run passed a camera-height guard for all eight views. Its corrected
local and distant mountain views, cliff, and adjacent openings were inspected.
The first camera report remains retained separately.

`evidence/overhaul/live-shallow-snapshot.json` records the first actual
main-scene production-material survey at seed 73921 and exact eye
`(1066.47, -19.97, 631.41)`. Its four normal and four neutral views had one
resident cell and eleven cells pending. Native rays identify the black planes
as safe temporary frontier occluders, including one 8.59 m behind the eye.
The baseline frontier occluder material is intentionally two-sided; the cave
surface and neutral inspection materials retain backface culling. The guards
are not used as evidence of correct cave-surface winding.
These images prove early publication and material/collision behavior, not a
fully published surrounding interior. The snapshot tool now waits for the
production local-interest readiness predicate before its representative views;
if that wait fails it preserves the exact eye, image, and scheduler diagnostics.

The subsequent `live-shallow-settled-snapshot.json` passed 4,920 checks with
99 resident cells, all 95 requested cells ready, and no pending cells. All four
normal views and one neutral view were inspected. The nearby black closures
are gone; continuous cave surfaces extend through the passage and toward the
distant daylight return. Every cardinal physics ray hits a cave collision
surface. This long entrance corridor still has conspicuous coarse facets and
a repeating wall/floor junction shape; it cannot alone establish natural
interior variety. Its software-rendered wait is retained in the report rather
than presented as acceptable gameplay latency.

Complete live LOD movement, representative fully published natural interiors,
final generation traversal, saved bakes, and controlled performance acceptance
remain integration gates owned by the broader overhaul. Software Mesa captures
are functional rendering evidence and do not measure physical GPU frame rates.

## Reproduction

Build the project with Godot 4.6.1 .NET and .NET 8, treating warnings as errors.
Run the canonical scene once with `--headless`, then with a graphical renderer.
The latter writes `data/cave-canonical-*.png` and the same structured report.

For an actual recorded production eye, run
`res://tools/csharp/cave_live_inspection.tscn` graphically with:

```text
-- seed=73921 region=0,0 eye=1066.47,-19.97,631.41
look=0.36,-0.05,-0.932 snapshot
capture-dir=res://data/overhaul-shallow-settled terrain-cave-gpu=off
```

An eye that is no longer inside the canonical cave is rejected and retained as
a failure. It is never silently moved to make a view pass. Reports identify
the actual renderer, exact eye, field samples, collision hits, publication
counts, source checksums, and executed assembly identity.
