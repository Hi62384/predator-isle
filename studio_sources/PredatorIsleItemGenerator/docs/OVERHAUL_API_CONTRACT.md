# Overhaul integration contract — schema3

One public catalog:32 equipment families +48 firearm definitions. Existing repaired generators become private profile backends. No second public legacy catalog.

## Public registry (scripts/core/BlueprintRegistry.gd)
- `all() -> Array[Dictionary]`:80 public definitions.
- `get_blueprint(id) -> Dictionary`.
- `profiles(id) -> Array[Dictionary]`.
- `profiles_for_method(id, method) -> Array[Dictionary]`: uses each profile's explicit construction method, falling back to the family method. The browser filter includes families with matching profiles and selects a matching profile when opened.
- `default_config(id, profile_id="") -> Dictionary`:canonical schema3 config.
- `retired_reason(id) -> String`:clear compatibility messages.
A definition includes `id,name,category,kind` (equipment/firearm), `method`, `description`, `profiles`, and separate `registered,geometry_available,visually_verified,availability` fields.
A profile includes `id,name,backend_id,available,parameters,components,attachments`.
Each parameter has `id,label,min,max,default,step,unit` or `options` for discrete choices; count/class domains additionally declare `value_type: integer` and reject fractional imported values. Slider step alone does not imply integer semantics. No editable derived-stat sliders.
Each component has `id,label,required,enabled_default,materials,default_material`, plus optional purpose/help metadata.
Each attachment reference includes `id,label,socket_id,available,reason`.

## Canonical saved configuration
```
{
 "schema_version":3,"generator_version":"0.3.0",
 "blueprint_id":"axe","profile_id":"felling","seed":731,
 "components":{"head":{"enabled":true,"material_id":"steel"},"handle":{"enabled":true,"material_id":"hardwood"}},
 "parameters":{},"attachments":{},"condition":0.92,"quality":0.8,"lod":1,
 "body":{},"appearance":{}
}
```
Optional built-in components (grip wrap,guard,etc) live only in `components`, NOT attachments. Attachments are independently removable definitions mounted at compatible sockets. Values may be false or dictionaries with `enabled,definition_id,socket_id,parameters`.

## Public generation API (scripts/core/ItemGenerator.gd)
- `normalize(config) -> Dictionary`:canonical schema3; old0.1/0.2 configs migrate here.
- `validate(config) -> {valid,errors,warnings}`.
- `generate(config) -> {status,root,triangles,generation_ms,stats,validation,config,design_plan}`.
- `clear_cache()`.

Persistence is provided by `scripts/core/ItemIO.gd`, not ItemGenerator:
- `save_config(config, path) -> Error`: validates and saves the canonical schema3 wrapper plus a derived statistics snapshot.
- `load_config(path) -> Dictionary`: returns validated canonical configuration or an `error` field.
- `export_item(result, path) -> Dictionary`: regenerates a pristine model for GLB/Godot export.
Status distinguishes ready technical geometry from missing_asset/unsupported_profile/invalid; never substitutes another asset.

`DesignPlan` separates components, design, assembly, secondary detail, material, attachments and optimization stages. Backends retain their existing geometry implementation until each specialized builder exposes finer stages; report combined stages honestly, not as separate completed work.

## Internal reusable backend boundary
The current registry/config/generation implementation moves to `ProfileBackendRegistry.gd` + `GenerationBackend.gd` with `definitions/profile_backends.json`. These are internal adapters, not a public catalog. Geometry builders continue receiving flat `cfg.materials,cfg.parameters,cfg.attachments` compiled from the canonical plan. Existing source fixes remain unchanged.

For generator owners: new explicit profile selection is passed as `cfg.profile_id`; optional construction decisions are `cfg.optional_components`. Support only actually implemented profile shapes. Register missing profiles but do not stretch substitutes. Tests of low-level builders use ProfileBackendRegistry/default_backend data; public tests use canonical configs.

## Viewer/UI ownership
Reuse ItemViewer.gd. Main.gd editor becomes separate Components,Design,Attachments,Materials,Stats tabs. Show only active profile controls, units, availability and relevant material selectors. Keep camera/save/load/export interactions. Use existing MeshExporter APIs; export generated root preserving pivots, metadata and canonical config. Material appearance controls must actually affect allowed surfaces.

## Materials
New canonical material IDs and aliases will be supplied by material owner. MaterialLibrary remains shared and backward-compatible with private backend IDs; aliases are migration aids, not duplicate public choices. Compatibility distinguishes constructible, viable and effective; warnings do not falsely forbid renderable experimental materials.

## Acceptance
Registration is not geometry availability; availability is not visual verification. Both must be separately reported in UI/docs and tests. Missing manufactured variants are disabled. All firearms are exterior game assets, never fabrication/mechanical engineering.

### Runtime cache and derived balance (revision in validation)

The public generator maintains a process-local LRU of at most four procedural
results and 100,000 cached triangles. The normalized configuration is the cache
key; profile, seed, material/component state, design parameters, attachments,
condition, quality, and LOD are included. A hit returns private editable mesh
and material resources, not the cached template. Immutable texture resources
remain shared. Fixed authored assets use their separate bounded import cache.
`ItemGenerator.clear_cache()` clears generated-result templates. `cache_hit`
and `generation_ms` distinguish a repeated configuration from new construction.

`center_of_mass_m` is a derived approximation in generated-root coordinates.
Closed triangle volumes supply centroids; explicit shell-volume and thin-sheet
estimates use each component's bounding-box center. Material density and nested
transforms are included; preview mannequins are excluded. This is not measured
physical balance or engineering certification. `center_of_mass_basis` records
these assumptions. Nominal fixed-item total mass does not claim a measured mass
distribution. Values are regenerated, not user-editable stat sliders.

### Resource lifetime for sequential generation
`generate()` is synchronous and returns an owned root. The caller must free roots
it no longer needs. Batch preview/export tools should yield normal process frames
between completed items so Godot can release deferred rendering resources; do not
accumulate the entire catalog in one frame. The interactive editor already yields
before generation and releases the previous preview on replacement. Generated
mesh templates and authored scene/finish caches are bounded; existing instances
own their material copies. Keeping many distinct high-resolution authored weapons
alive simultaneously retains their texture resources by design and is not covered
by a one-item preview memory budget. See stress receipts for measured cloud limits;
no average-Windows performance guarantee is implied.
