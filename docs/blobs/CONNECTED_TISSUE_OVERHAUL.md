# Connected tissue blob overhaul

## Visual goal

The approved reference shows irregular, grounded biological heaps with tissue
that grows across neighboring masses. Earlier generated specimens exposed too
many smooth inflated lobes, complete hands, repeated membrane fins and isolated
round cavities. This revision changes the anatomy and its surface construction
together. Lighting and camera rules in the existing diagnostic gallery remain
unchanged so changes can be judged against the previous seed sheet.

## Generator changes

Automatic DNA version 5 selects four deterministic growth architectures: a low
heap, a draped mass, a folded knot or a heap with an elevated crest. Primary
lobes overlap around a common core and share several uneven supporting pads.
Sacs and faces are more deeply assimilated, with flatter surrounding tissue.
Most ordinary specimens have no recognizable hands. Explicit limb locomotion,
selected specimens and high limb controls can still generate them. Explicit
profiles, body plans and rolling remain available. Zero limb and tentacle
controls also disable locomotion-driven anatomical minimums.

Broad folds alter the real extracted shell. Their amplitude is bounded by local
feature size and extraction resolution, and their displacement participates in
the field acceleration bounds. Local cavity patches now connect neighboring
openings with raised, irregular septa in the same closed mesh.

Surface networks add branches seated on existing trunks, ribs seated on actual
membrane vertices and two-ended, sagging mucus bridges. Perforated membranes use
warped thin layers with rounded irregular aperture rings and closed rim walls.
The openings are geometry, rather than painted dark spots or an alpha mask.
Static bridges share the continuous body deformation at both ends. Dynamic
forks and their webs inherit the same parent motion field.

Rest support comes from the body, or actual supporting legs in limb locomotion.
Decorative strands no longer lift the entire creature. Mucus bridge drips select
the hanging portion of the bridge instead of requiring a freely moving tip.

## Materials and cost controls

The shared atlas remains 22 mipmapped 256 by 256 RGBA layers. Warped fold and
fiber fields replace repeated stripes, the palette is less saturated, and
rough tissue remains visible underneath localized wet film. Membranes use
thickness, fibers and vascular patterns to vary opacity and roughness. All
three tissue shaders receive the same material controls.

The existing limits remain in force:

- 104 network pieces and 16,500 network triangles per organism.
- No more than 240 triangles in an individual network piece.
- Closed double-layer membrane meshes with two or three through-openings.
- The existing body extraction and local-refinement budgets.
- Shared textures, shared deformation, merged render groups and near-detail
  distance culling; no individual material or texture per strand.
- Six active biological sources per blob and 42 globally, with bounded droplet
  and filament pools.

These bounds constrain allocations; they are not a hardware frame-rate claim.

## Verification

`BlobVisualChecks` retains the original numerical and graphical gates and adds:

- Deterministic architectures, explicit controls, sparse exposed extremities
  and conservative folded-field owner queries.
- Atlas memory, seam continuity, neutral bounded normals and separation of
  membrane, liquid and exterior relief.
- Actual shader uniform reflection in a graphics renderer.
- Connected membrane topology and its Euler characteristic, physical aperture
  rings, support-triangle membership and deformation of both bridge ends.
- Body rest support after switching locomotion modes.

The workflow builds C# with warnings treated as errors, imports assets, runs
geometry/runtime checks, renders in Compatibility and Forward+, and optionally
renders the same 40 ordinary seeds as the reference comparison. Numerical
checks establish structural and runtime invariants. Artistic fidelity still
requires inspecting the actual images; no numeric similarity score is claimed.

The verification results and evidence links are recorded in the implementation
report after the checks complete.
