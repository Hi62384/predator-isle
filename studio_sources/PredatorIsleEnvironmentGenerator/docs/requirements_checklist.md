# Predator Isle — source-backed acceptance checklist

This is a review checklist, **not a completion report**. All implementation/test statuses initially remain **not assessed**. The authoritative detail and exact original labels are in `requirements_matrix.json`.

## Scope and priorities

The user has authorized building the application. The brief requires a real working Godot 4 project, with visual quality, procedural diversity and generation efficiency prioritized. It supplies **no staged MVP or reduced acceptance**. A standalone project is allowed when no existing project is provided. Windows-runnable output and editable source are the current delivery target communicated by the parent.

Parsed: **695 catalog entries across 40 groups** (includes duplicates, resource/material concepts and harvestable definitions; **not** a finished-asset count), **20 surface + 16 cave biomes**, **99 feature checks**, and **31 original final checklist items**.

## Release gates (P0: establish first, not a scope reduction)

- [ ] Godot launches; main desktop scene works; Windows build and editable source are packaged honestly.
- [ ] Universal registry dispatches procedural, hybrid and premade definitions correctly.
- [ ] Every source-listed type and every biome eligibility concept maps to a definition or explicit alias.
- [ ] Actual procedural meshes are generated; no disguised primitive substitutes or fixed-scene demonstrations.
- [ ] Missing assets show expected paths and assignment workflow; no missing model/proxy is exported as finished content.
- [ ] All result/resource metadata is valid; seeds reproduce results.
- [ ] Save/load round-trips; mesh export and supported GLB export reimport correctly.
- [ ] Cache/pool reuse is real; different relevant parameters invalidate cache.
- [ ] Automated full catalog and 36-biome sweeps pass; actual rendered assets have been inspected.
- [ ] Delivery distinguishes registered, implemented, tested, missing and externally unverified capabilities.

## Complete implementation and acceptance

- [ ] Trees/grass/shrubs/flowers/specialized/aquatic vegetation: species-aware growth, reusable components, appropriate material regions.
- [ ] Wood, roots, vines: curved variable-radius geometry, branching/decay/damage and attachment.
- [ ] Rocks/ores/crystals/speleothems: geologically appropriate morphologies; all resources/shapes; rare Rainbow/Prismatic crystals.
- [ ] Fungi/insect structures/alien growth/debris: distinct morphologies, region materials and deterministic assemblies.
- [ ] Anatomical/manufactured assets use real imported models; asset-dependent absent families remain truthfully missing.
- [ ] All 20 surface and 16 cave biomes work; biome and geology selection are independent.
- [ ] Harvesting interaction data, resource depletion, prepared visual damage, persistent IDs and light-sensitivity metadata.
- [ ] Configurable variant pools, complete cache keys, regional MultiMesh, actual high/medium/low LOD, clutter culling.
- [ ] Lightweight instance promotion activates collision/state; background-safe work keeps UI responsive.
- [ ] Chunk API accepts all source context fields, floor/wall/ceiling placement and deterministic borders without terrain internals.
- [ ] Actual benchmark evidence: generation time, triangles, memory, cache, batch, dense vegetation/rock, MultiMesh and LOD.
- [ ] Documentation: launch, dependencies, controls, adding definitions, importing Blender models and integration contracts.

## Exact UI checklist

- [ ] Controls: category, prop type, surface/cave biome, generation method, seed, size, shape variation, surface detail, material variation, weathering, damage, geometry quality; irrelevant controls hidden/disabled.
- [ ] Viewport: orbit, zoom, pan, reset, automatic framing, neutral studio light, ground plane, textured/clay/wireframe modes.
- [ ] Selection: any registered prop, biome/method/category filters, name search, biome-constrained random selection, new seed variation.
- [ ] Actions: Randomize Seed, Regenerate, Save/Load Prop Configuration, Export Generated Mesh, supported GLB export, Asset Library Browser, Missing Premade Assets List, Batch Generate Variants, Generation Statistics.
- [ ] Stats: triangle count, generation time, bounds, generator family, asset source, resource type where applicable.

## Save/export negative and round-trip tests

- [ ] Config round-trip reproduces mesh/parameters/seed; corrupt or unsupported files report errors without crashing.
- [ ] Exported mesh/GLB reimports in a clean project with expected geometry, bounds, materials and transforms.
- [ ] Export excludes preview cameras/lights/ground and editor-only proxies.
- [ ] Missing premade/hybrid dependency never yields false successful export; valid asset assignment recovers correctly.
- [ ] Batch uses requested count/seeds, reports progress/partial failures and returns actual cached usable variants.

## Exclusions and dependencies

Do **not** rebuild terrain/cave passages, global weather/water/lava, the alien-creature generator or an entire inventory/crafting system. Local prop effects and integration interfaces are in scope.

Unavailable premade Blender models are explicitly permitted **only as truthfully missing definitions with a working loader**. Canonical Erythra/crystal lore, existing creature art and existing terrain integration cannot be called verified without their source inputs. Overlapping catalog terms must be normalized without losing coverage. Quantitative performance budgets are unspecified: record measurements and chosen test environment instead of inventing targets.

## Exact biome roster

**Surface:** Grass, Desert, Snow, Forest, Jungle, Savanna, Mountain range, Swamp, Rocky coast, Coastal dunes / beaches, Tropics, Badlands, Quarry, Wise Chinese Mountains, Volcanic, Spore forest, Radiation wasteland, Crystal wastes, Insect colony land, Alien infected biome.

**Cave:** Crystal, Magma, Sunken, Sulfur, Salt, Abyssal rift, Fungal, Rootbound, Lush, Giant insect, Fossil, Tar, Alien hive, Sand, Underwater, Bioluminescent.
