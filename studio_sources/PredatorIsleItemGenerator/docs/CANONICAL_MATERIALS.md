# Canonical material database (schema 3)

`definitions/materials.json` is the sole runtime material catalog: **72 public materials**, including exactly **15 metals/alloys**. `material_pools.json` groups them into the eight brief pools. `material_aliases.json` maps legacy saves/private backends onto canonical IDs; aliases are not additional public choices.

Rebuild with `python tools/build_materials.py` (the old definitions/build_materials.py entry point delegates to it). `tools/material_legacy_seeds.json` is an offline appearance/property seed for reproducibility, not another runtime registry.

## API
- `MaterialLibrary.canonical_id(id)` resolves migration names.
- `definitions()` returns only canonical public definitions.
- `get_definition(id)` and `make(id, condition, seed, quality)` accept canonical IDs or migration aliases.
- `material_family(id)` returns the pool: metals, wood_plants, stone, biological_solids, cordage, flexible, manufactured_solids, special.
- `compatibility(id, component_role, intended_use)` independently returns constructible, viable, effective, warnings. Rigid unusual materials are not forbidden merely because they are poor performers. Dedicated modules such as electronics/batteries/crystals are not offered as general structural stock.

Each definition includes density (kg/m³), normalized hardness/toughness/strength/stiffness/flexibility/wear/heat/corrosion, appearance, processing requirements and processing-quality threshold, geometry class, structural-selectability. Values are plausible relative **game balancing**, not engineering, manufacturing or protective-equipment specifications. Fictional alien/crystal values do not establish powers. Gold and tungsten are deliberately not universal upgrades: density, softness/brittleness and processing penalties remain.

Gathered coal, sulfur, ores, quartz and salt do not appear as selectable structural entries. Legacy `quartz` constructed-prop saves migrate to quartzite; this does not redefine the gathered quartz resource.

## Appearance and portability
Original 1k CC0 wood/leather maps and provenance are preserved, with metric tiling for metric-UV meshes. Bamboo retains its original muted fibre texture. Canonical material metadata survives generated surfaces. All metal presets have distinct tint/roughness combinations; low-condition steel/iron/spring steel/tool steel/cable rust, resistant metals scuff instead. Full-resolution condition composites remain bounded by 24 material and 48 wear-image caches. Authored GLBs keep their existing source maps through the separate loader path.

Glass and tempered glass use portable StandardMaterial3D alpha glass, not refraction shaders. Surface materials export to GLB. This is a material system, not proof that every geometry backend supports each construction family or that all 72 appearances have passed native closeup art review.

## Verification
`tests/OverhaulMaterialTest.gd`: pool count, required bounded properties, all aliases, canonical metadata/cache reuse, experimental-material warnings, no ore leakage.
`tests/OverhaulMetalExportTest.gd`: 15 distinct metal presets, GLB roundtrip with standard materials.
Existing condition/authored-map/photographic-scale/memory/export regressions remain applicable. Exact run receipts and results are under reports/revision/overhaul_material*. Native multi-material closeup review remains a separate visual gate.
