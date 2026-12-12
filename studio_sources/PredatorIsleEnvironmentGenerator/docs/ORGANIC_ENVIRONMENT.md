# Organic environment implementation

This lane builds environment props, not creatures, cave passages, or terrain.

## CPU-only generation

- `InsectNestGenerator.generate(definition, dna)`
- `AlienGrowthGenerator.generate(definition, dna)`
- `AlienGrowthGenerator.infection_overlay(definition, dna, host_bounds, host_parts)`

Each returns `parts`, `components`, and `metadata`; each part contains packed
vertices, normals, UVs, indices, optional vertex colors and a material descriptor.
No scene-tree nodes, meshes, images, textures or GPU resources are created by these
generators. The application performs resource upload on the main thread.

`OrganicGeometry` builds hollow double-walled profiles with open lumens, folded
parametric tissue, cracked shells, tensioned membranes, branching centerlines,
and contiguous cellular patches with actual open pores. Low/medium/high quality
changes segment counts, and geometry density remains bounded. The seed controls
repeatable macrostructure. Size, variation, detail, weathering and prepared damage
states affect appropriate forms without per-frame mesh regeneration.

## Colony architecture

Implemented procedural grammar groups:

- Fluted, buttressed termite towers, low entrance mounds and open ventilation
  chimneys; exterior mud, dark interior lining and resin seams are separate.
- Attachable cellular lining/wall modules and independent tunnel-mouth rims.
  These objects never carve or supply a cave chamber.
- Egg/cocoon arrangements with supporting resin roots, close-fitting silk wraps,
  double-walled ruptured casings and prepared rupture states.
- Radial spider webs, cylindrical web linings, hanging strand curtains and
  catenary silk bridges. Web capture loops can be removed by damage.
- Resin pools, hanging drips, droplets, fungal-garden decorations and small
  discrete debris/chitin/root/silk fragments.

Recognizable molted exoskeletons, mandibles, wings and body-shell remains are
**not** recreated. Their imported component references must resolve; missing
anatomy produces an explicit incomplete/error result with no substitute mesh.
Other registry-assigned hybrid/premade remains are handled by the asset loader.

## Hive architecture

Implemented grammar groups:

- Bilobed folded neural masses and rooted neural junctions.
- Branching vascular networks, tendrils, nerve curtains and bundled conduits.
- Braided support columns, biological archways and narrow tissue bridges.
- Sacs, rooted nodules, pod/incubation arrangements and rupture states.
- Tensioned membrane panels and surface-lining modules with structural ribs.
- Actual hollow pores, open cellular tissue and hollow organic columns.
- Protected/retracted sensory receptors, layered surface plates and wet slime.

Flesh/root/neural/armor/membrane/slime/sensory regions use distinct roughness and
optical response. The beige/brown/pale family follows the existing
`alien_generator_v2` palette, rather than introducing an unrelated purple species.
Metadata reports light sensitivity, shade/underground/membrane shielding and
local-effect descriptors. Effect descriptors are integration data, not a new
world-weather system or a claim of simulated pulsing physiology.

## Infection overlays

Generate the original host first, then pass its local-space raw triangles and
bounds into `infection_overlay`. For an imported model, extract mesh arrays with
its node transforms applied before this call. The overlay never fabricates a
missing machine, ruin, container or anatomical host.

The host triangles are sampled with a bounded budget. Vascular centerline samples
are projected onto actual selected host triangles. `infection` or
`infection_intensity` in generation parameters controls network/nodule coverage.
The returned tissue contains no copy of the host. At low intensity the host is
preserved; higher intensity increases surface growth, not host replacement.
Bounds without host triangles deliberately return an attachment error rather
than a floating envelope proxy. This is a mesh overlay, not a manifold boolean
union, tissue simulation or destruction mesh.

## Validation

`tests/OrganicTests.gd` exercises every exact procedural structure in brief
Parts 11 and 12, buffer validity, finite values, winding, normal lengths,
determinism, meaningful seed changes, quality reduction, explicit missing
anatomy, prepared damage and host-preserving attachment. It writes
`reports/organic_tests.json`.

`tests/OrganicVisual.gd` renders twelve representative medium-quality assets in
Godot to `reports/organic_gallery_1.png` and `organic_gallery_2.png`.
The graphical harness is optional on an authorized user machine. In this
execution environment, actual visual QA instead used `OrganicExportVisual.gd`
and the permitted headless Blender CPU renderer. See
`docs/ORGANIC_VISUAL_QA.md` and `reports/organic_rendered_final/` for the inspected
exported-prop evidence. It is not a Godot viewport/UI screenshot.

All heavy scripts must run through the project's serialized resource guard.
Their presence alone is not evidence of passing; consult generated reports and
visual review notes for the actual terminal verification outcome.
