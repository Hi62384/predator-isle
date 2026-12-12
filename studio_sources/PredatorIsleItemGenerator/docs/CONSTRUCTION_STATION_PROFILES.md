# Construction and station profile integration

This is a visual game-asset implementation, not real construction or equipment specifications.

## Building module

`ConstructionStationProfiles.gd` implements eleven distinct profiles through one explicit private backend: foundation, wall, floor, roof, ramp, stairs, fence, door, gate, raised platform, bridge. This replaces invalid `wooden_*`/`bridge_section` aliases. Platform includes support piers and cross braces; it is not a renamed floor.

Separate material roles are frame, panels, connectors and supports where present. Timber uses planked panels, masonry/ceramic uses tile courses, metal/polymer uses broad sheet sections. Bamboo frames have round culms and raised nodes. Frame spacing changes joist count; seed varies timber board layout without changing requested dimensions. Dimensions remain in metres. Roof slope is degrees and tread count is integral. Wall window sections are real voids with sill/header/jambs, not painted rectangles. Unsupported light/alarm/cable, insulation and machinery accessories are not advertised as implemented.

Scene export uses the public building family's static-collision capability. Snap socket positions are explicit module edges. The source scene is static and does not claim structural simulation or movable doors.

## Crafting stations

Two profiles use the exclusive station_profile_backend: workbench and woodworking. They have separate work surface, frame and connectors, plus a real optional lower shelf. Seed changes tabletop board divisions while keeping dimensions, materials and the shelf selection fixed. The woodworking variant reuses the recovered vise/dogs/tool-trough detail with metric UVs. Five profiles load fixed authored equipment: sewing_station, armor_assembly_bench, forge, anvil_station, resource_processing_station. Their public controls omit unsupported size/module/count controls. Metal-surface finish changes retain original wood/fabric material identities. Workbench and woodworking have actual width/depth/work-height controls; woodworking retains its distinct vise/storage details.

## Gates and limitations

`ConstructionStationProfilesTest.gd` checks default and parameter extrema, wood/bamboo/metal, LOD configurations, finite outward-normal agreement and welded directed-edge pairing. Its bounds-based component adjacency check is conservative and is not a substitute for visual connection inspection. `ConstructionStationPublicTest.gd` generates all 18 through the canonical public pipeline, exports their actual GLBs, and reloads every building profile's Godot scene to verify actual StaticBody3D collision exists. `render_construction_profiles.py` renders canonical exported assets, not replacement concept imagery.

Geometry availability and visual verification are separate. The 117-case direct geometry gate plus six bench seed-layout cases passed with no errors. All18 canonical public models exported successfully; all11 building scenes reloaded with actual static collision. Seven further canonical exports cover fresh benches plus material/window/shelf variants. Visual review is an independent gate; visual verification remains false until scoped native review. Fixed assets have no new procedural structural variation or authoring-level LOD generation implied by these profiles.

## Hybrid station revision — candidate stage (2026-10-28)

New extraction script `tools/extract_station_modules.py` reads the original station
`.blend` files and writes only `assets/modules/stations/`. Explicit semantic
object allowlists preserve authored machine/module geometry and texture identities;
source SHA256 and names/bounds/mount plane are recorded in its manifest. Original
whole stations are not rebuilt or overwritten. Candidate sewing and armor profiles
are isolated in `tools/station_hybrid_candidates.json` until their direct gates and
actual render inspection pass; public registry still uses the prior profiles.

The sewing machine and treadle stay fixed-size; only their support furniture is
parametric. Its lower shelf is deliberately unavailable because that would occupy
the treadle volume. The armor assembly keeps its seated hammer, protective panel
stack, tray/rivets and torso form as a single authored module. Stone/composite tops
use a continuous slab, metal tops folded sheet, timber tops individual planks.
Module count, operational capacity, interchangeable machinery, lighting and other
unimplemented attachments are not exposed as working controls.

Construction-only timber sampling now uses each member's local long axis, seeded
per-board offsets and a restrained texel-density range. This changes only UV
sampling, never selected material, color, geometry, shared material library or
weapon finish. `ConstructionGrainTest.gd` verifies all three axes, identical mesh
vertices/indices, differing board samples and seed determinism.

The extracted authored surfaces now use `MaterialLibrary.age_authored` by exact
original material name (blackened iron, satin tool steel, walnut, saddle leather,
work cloth, brass, enamel coating, painted steel). Each generated root owns its
editable materials; original image resources are not overwritten. Original normal
and roughness maps are preserved. Cold charcoal is the only unmapped deliberately
fixed finish. A condition/quality four-way test verifies independent appearance
changes, shared-map isolation and exportability. No module shape changes with age.

Purpose-specific candidates additionally include an anvil pedestal (height means
actual anvil working face), a processing stand with an open drum clearance and
attached crank hub/collection supports, and a cold decorative hearth with fixed
hood/blower on compatible masonry/metal support. Forge frame choices are limited
to metal and its support surface to stone/metal; combustible frame/top choices are
not indiscriminately exposed. These are visual game props, not operating machinery.

## Integrated hybrid checkpoint (2026-10-28 21:34 UTC)

All seven public crafting profiles now use component-aware construction: two
procedural benches and five hybrids. `generation_method` distinguishes them. Each
hybrid's required module list is profile-local; missing sewing machinery does not
hide a working forge or workbench. The optional processing tray has its own selected
component dependency; disabling a missing tray leaves the bare station usable.

Verified on exact integrated source:
- 180 hybrid default/min/max × allowed frame/worktop combinations: strict procedural
  clockwise normals, closed signed edges, connected support AABBs, named mounting
  surface contact, and crank clearance against work surfaces/side rails.
- 117 original construction/bench combinations plus six seeded bench instances.
- 25 independent mutations preserve fixed module vertex/index data; dimensions,
  bamboo frame construction and optional storage change actual generated parts.
- Four authored condition/quality combinations preserve original normal/roughness
  map identities while producing independent albedo/finish changes. Per-node
  material lifetime references protect teardown and cache eviction.
- 18 canonical public GLB exports; all 11 building static-collision scenes reload.
- Five missing-profile-module/cache fixtures and selected/unselected optional tray
  fixtures pass without renaming or deleting production assets.
- Three-axis timber UV test proves mesh positions/indices unchanged and seeded
  board sampling distinct/repeatable. Original full-station authoring assets remain
  byte-identical to extraction inputs.

Limits: no arbitrary extra machinery or operational capacity simulation; one fixed
functional module per profile. Sewing lower shelf is incompatible with its treadle.
Connections currently expose compatible steel/bronze fittings, not a complete
wooden joinery system. Armor/anvil/forge/processing seed changes finish rather than module
shape. Low-quality differences on fixed authored modules are surface workmanship,
not distorted mechanics. Charcoal keeps its authored appearance. Contact tests are
visual-assembly checks, not structural certification. Parent native/art approval is
separate from these technical passes; `visually_verified` remains false.

Final canonical render caught and fixed an omitted-default shelf on the sewing profile. The generator now hard-excludes that incompatible shelf; canonical5 export/contact and missing-asset fixtures pass after the repair. Final180-case contact/clearance and25-mutation exact-source replay also pass. All actual render jobs completed; source is frozen for parent review.
