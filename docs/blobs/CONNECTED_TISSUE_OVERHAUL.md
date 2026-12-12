# Connected tissue blob overhaul

## Visual goal

The approved reference shows irregular, grounded biological heaps with tissue
that grows across neighboring masses. Earlier generated specimens exposed too
many smooth inflated lobes, complete hands, repeated membrane fins and isolated
round cavities. This revision changes the anatomy and its surface construction
together. Lighting and camera rules in the existing diagnostic gallery remain
unchanged so changes can be judged against the previous seed sheet.

## Generator changes

With default automatic controls, DNA version 5 selects four deterministic growth
architectures, including a dense heap and three raised forms. Adjacent seed
selection uses an avalanched hash rather than an affine bit slice that produced long runs of one
architecture. Raised forms have a smaller elevated core, three substantial
irregular tissue supports and contact pads beneath those supports. One or two
bounded subtractive corridors reserve real open space below the upper mass.
Explicit `mass_count` values of one, two or three disable raised canopy construction.
Sacs and faces are more deeply assimilated, with flatter surrounding tissue.
Most ordinary specimens have no recognizable face; occasional faces are small,
shallow and partially buried. High face controls and explicit facial profiles
remain available. Most ordinary specimens have no recognizable hands. Limb
locomotion retains active support chains; selected high-exposure specimens and
high limb controls can still generate hands. Explicit profiles and body plans
bypass automatic architecture replacement, and explicit rolling remains
available. Zero limb and tentacle controls also disable locomotion-driven
anatomical minimums.

Broad folds alter the real extracted shell. Their amplitude is bounded by local
feature size and extraction resolution, and their displacement participates in
the field acceleration bounds. Local cavity patches now connect neighboring
openings with raised, irregular septa in the same closed mesh. With default
lattice controls, three or four porous host regions are distributed around
ordinary bodies; lattice values of 0.35 or less remove that minimum. Cavity floors
follow their narrow throats instead of being raised to the outer cavity wall.

Surface networks add branches seated on existing trunks, ribs seated on actual
membrane vertices and two-ended, sagging mucus bridges. Perforated membranes use
warped thin layers with rounded irregular aperture rings and closed rim walls.
The openings are geometry, rather than painted dark spots or an alpha mask.
Static bridges share the continuous body deformation at both ends. Dynamic
forks and their webs inherit the same parent motion field.

Automatic pointed membrane fins are replaced by webs between body regions.
Their supporting ribs are seated at both ends on the final extracted shell
before tubes, sheets and deformation bindings are built. Surface veils bridge
gaps between supported sides instead of following every intervening depression.
Selected bodies also grow closed tissue arches above the solid shell with
perforated bands and sagging connections. Their openings expose space beyond
the body's outline. This allocation replaces smaller secondary cords inside
the existing network budget.

Rest support comes from the body, or actual supporting legs in limb locomotion.
Decorative strands no longer lift the entire creature. Mucus bridge drips select
the hanging portion of the bridge instead of requiring a freely moving tip.

## Materials and cost controls

The shared atlas remains 22 mipmapped 256 by 256 RGBA layers. Warped fold and
fiber fields replace repeated stripes, the palette is less saturated, and
rough tissue remains visible underneath localized wet film. Membranes use
thickness, fibers and vascular patterns to vary opacity and roughness. All
three tissue shaders receive the same material controls. Actual folded lobes
contribute regional connective material, slack sacs receive wrinkles, and
structural veils have enough opacity for their fibers and rims to remain visible.
Porous color fields are confined to their actual regions, while solid tissue
between pore cores retains coarser folds and vascular detail. Explicit smooth
profiles and zero fold controls disable the additional structural folding.

The existing limits remain in force:

- 104 network pieces and 16,500 network triangles per organism.
- No more than 240 triangles in an individual network piece.
- Closed double-layer network membranes with three or four through-openings.
- The existing body extraction and local-refinement budgets.
- Shared textures, shared deformation, merged render groups and near-detail
  distance culling; no individual material or texture per strand.
- Six active biological sources per blob and 42 globally, with bounded droplet
  and filament pools.

These component budgets constrain allocations. They do not define an overall
organism triangle cap, a generation-time cap, or a hardware frame-rate claim.

## Verification

`BlobVisualChecks` retains the topology, deformation, budget and graphics gates,
updates the expected default anatomy, and adds:

- Deterministic architectures, explicit controls, sparse exposed extremities
  and conservative folded-field owner queries.
- Diversity across consecutive seed windows, clear corridor samples after late
  growth, and independent segment tests against the actual final body triangles.
- Atlas memory, seam continuity, neutral bounded normals and separation of
  membrane, liquid and exterior relief.
- Actual shader uniform reflection in a graphics renderer.
- Actual material bindings for folds, roughness, veins, detail and translucency.
- Connected membrane topology and its Euler characteristic, physical aperture
  rings, support-triangle membership and deformation of both bridge ends.
- Both published inter-lobe rib endpoints agree with their final body-triangle
  seats; explicit face controls still generate the requested anatomy.
- Body rest support after switching locomotion modes.

The workflow builds C# with warnings treated as errors, imports assets, runs
geometry/runtime checks, renders in Compatibility and Forward+, and optionally
renders the same 40 ordinary seeds as the reference comparison. Numerical
checks establish structural and runtime invariants. Artistic fidelity still
requires inspecting the actual images; no numeric similarity score is claimed.

The verification results and evidence links are recorded in the implementation
report after the checks complete.
