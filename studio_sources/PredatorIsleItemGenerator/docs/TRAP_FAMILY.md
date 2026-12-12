# Trap family — static exterior game props

Four intentionally distinct assemblies: woven barrel fish enclosure, framed cage,
slack hoop-net sack, and weatherproof alarm exterior. These are nonfunctional
visual game assets: no capture, injury, triggering or mechanism simulation.

Original authored closure modules live in `assets/modules/traps`; reproduce with
`tools/build_trap_modules.gd`. Rounded opening collars have actual open centers;
framed panels have inset exterior bars, not painted-on grid images.

Frame selection dispatches squared timber, nodal bamboo, or regular manufactured
round framing. Enclosure selection dispatches broad woven strips for plant/fabric
and round rope/wire construction. Dimensional and mesh-spacing controls affect
actual geometry. Fish seeds vary woven-barrel contour; cage seeds vary structural
grid layout; net seeds vary gathered sack drape; alarm seeds vary rain-hood width.
None changes selected material or simulates functionality.

Cage supports optional canvas cover, diagonal braces and camouflage strips,
plus separate holder, marker and alarm exterior attachments. Other incompatible
modules remain explicitly unavailable, not silently substituted. Capacity is an
approximate exterior-volume-derived display statistic, not an editable slider or
real-world capture rating. No live bait or animal models included.

Validation reports and actual rendered previews are under reports/revision/trap*.
Availability and visual verification remain separate; technical generation does
not certify photoreal quality. Public integration/export checks pending at this
checkpoint. Geometry LOD changes radial resolution; no real-world safety ratings.

## Verified source checkpoint
- 99 generated construction cases: all exposed compatible component materials,
  default/minimum/maximum dimensions, multiple seeds and all three LOD levels.
- 8,007 mesh checks: finite triangles, Godot clockwise normal agreement,
  closed welded-edge incidence with opposite signed pairing, outward signed
  volume, plus declared assembly contact checks. Zero errors.
- 35 mutation checks: repeatability and non-inert dimensions, mesh spacing,
  entrance collar class, seeds, available optional components and attachments.
- Maximum tested geometry: 25,560 triangles; common cage is far smaller.
- All material IDs and exact premade-module dependencies resolve locally.

These checks establish technical construction, not final artistic approval.

Final public gate passed: four canonical default GLBs plus the fully equipped
cage exported through ItemIO; four saved configurations loaded and regenerated
successfully. Two additional actual full-cage views show the cover, braces,
camouflage strips, removable holder, marker and alarm together. Independent
native artistic review remains pending; registry visual verification is false.
