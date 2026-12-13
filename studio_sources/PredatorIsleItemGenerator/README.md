# Predator Isle Item Studio

> **Version 0.3:** 32 equipment families and 48 firearm definitions provide 220 profile combinations: 206 available and 14 explicitly missing exact firearm models. All 34 existing firearm assets are exact-hash reviewed derivatives. See `BRIEF_OVERHAUL.md` and `RELEASE_REPORT.md` for coverage and testing limits.

A separate, standalone Godot 4 equipment-authoring application. This project does not modify or integrate itself into the Environmental Prop Studio or the Predator Isle game project.

## Run

- Windows standalone: run `PredatorIsleItemStudio.exe`. Godot and Blender are not required for this build. The executable is unsigned; no signing or native Windows acceptance test is implied.
- Source project: install Godot **4.6.3**, import `project.godot`, allow the initial texture/model import to finish, then run the main scene. Self-contained GLBs regenerate their import resources during first import. The source ZIP includes a file manifest; exported executable content is independently checked against the source catalog. Blender is not required to run the app; authoring scripts are included; the optional `Predator_Isle_Item_Studio_BlenderAuthoring.zip` adds all34 exact editable firearm `.blend` scenes into the same project folder for editing authored components; some scenes are reconstructed from the exact GLB rather than original modeling history.
- Renderer: Compatibility/OpenGL. A real graphics driver is needed. Large initial source imports are not item generation time.

## Workflow

1. Choose a category and blueprint, or search by name. The browser distinguishes an available generator from a registered blueprint whose authored model is missing.
2. Set a seed, relevant dimensions, component materials and compatible optional attachments. Changes regenerate after a short debounce. Quality and condition are normalized game parameters.
3. Orbit, zoom or pan the preview. Use front/back/side, reset, clay, wireframe and socket inspection. Armor has full-set/piece inspection and demonstration poses.
4. Save the deterministic `.item.json` configuration, then reload it later.
5. Export `.glb` or a Godot `.tscn`/`.scn` plus its `.item.json` metadata. Exports regenerate a clean rest-pose item, so preview clay, isolated pieces, mannequin or inspection poses are not baked into the result.

The source `docs/UI_GUIDE.md` gives controls and shortcuts.

## What is procedural versus authored

Procedural tools use shared profile, loft, sweep, shell and fitting algorithms. Their actual vertex positions change with dimensions and seed where appropriate. They are not merely a gallery of scaled finished assets.

Hybrid assemblies combine those algorithms with reusable original Blender-authored fittings or authored surface foundations. Handmade firearms are fictional exterior game props with bounded visual deformation and separate moving-node pivots. Their appearance controls are not construction instructions or mechanical specifications.

Manufactured firearms load fixed, model-specific authored GLBs. Item Studio revisions preserve original source history and logical moving-part hierarchies. The current surface control is explicitly **Original authored finish**: condition/workmanship affect appropriate original material identities, but arbitrary alloy replacements and unsupported modular geometry are not exposed. Missing complex models are reported, never replaced silently by a box or another unrelated model.

Armor is generated as a coordinated complete set with named torso, arms, legs, hands, feet and headgear assemblies. Preview articulation is an inspection aid, not a finished character skinning/animation system. The mannequin is excluded from exported geometry. Coverage and protection values are simplified gameplay metadata, not protective-equipment certification or universal immunity.

## Deterministic data and multiplayer integration

Schema-3 configurations contain schema/generator versions, family blueprint ID, profile ID, seed, component states/materials, bounded parameters, attachment selections, condition, quality and detail level. Validation rejects unknown blueprints, incompatible materials/attachments, out-of-range values and non-finite numbers. A saved configuration can reconstruct the same model with the same generator version.

Use the generator locally and transmit configuration data rather than whole meshes. In the eventual multiplayer game, the server must validate crafting requirements and authoritatively own inventory, costs, statistics and damage. This standalone application does not implement a network server or game integration.

## Statistics and scale

Geometry is in metres, Y up. Component volume metadata and material-density profiles provide estimated mass; flexible equipment uses shell material volume rather than enclosed body volume. Fixed authored equipment can use explicit nominal game-balancing mass. Handling, durability, task performance and exposure ratings are deliberately simplified and configurable. They are not engineering calculations, ballistics, medical advice or real-world equipment certification.

## Extending the system

- `definitions/families.json` and `definitions/profiles.json`: public family/profile schema, real components, compatible materials, parameters, attachments and exact asset dependencies.
- `definitions/profile_backends.json`: private implementation routing; not a second public catalog.
- `definitions/materials.json`: relative properties, appearance maps and game-balancing multipliers. Crystal effects are configurable, not invented permanent game canon.
- `scripts/generation/ProceduralGeometry.gd`: shared geometry primitives used as modeling operations, not finished placeholder assets.
- `scripts/equipment/`: family-specific assembly rules, armor and bounded handmade firearm visuals.
- `scripts/core/ItemGenerator.gd`: normalization, validation, routing and generation report.
- `scripts/core/ItemIO.gd`: configuration persistence and portable model exports.
- `scripts/core/PremadeAssetLoader.gd`: fixed asset loading with per-instance cosmetic overrides.

To add a blueprint, define its data, implement or reuse the appropriate family, add a supported ID, then test dimensions/materials/attachments, save-load determinism, mesh validity, exports, performance and actual multi-angle appearance. Adding a registry entry alone does not make an item visually complete. `docs/CONNECTION_VALIDATION.md` documents endpoint-to-surface checks that supplement assembly-name validation and actual visual review.

## Quality and testing

Automated reports and actual native preview screenshots are under `reports/` in the source package. Exact final coverage and verification results are recorded in the release report, not inferred from the size of the catalog. Generation measurements are CPU timings from the build machine; they do not guarantee average-computer performance, rendering FPS, import speed or Windows launch behavior.

Building-component Godot scene exports include a tested static triangle collider matching the visible geometry. GLB building exports instead carry an explicit collision recipe in their sidecar; create the physics body in Godot. These static concave shapes are not suitable for moving rigid bodies, and character-controller traversal still needs game-specific testing.

The app exports static geometry and logical moving-part hierarchies. Selected archery modules include explicitly illustrative external inspection motion; this is not functioning feeding or mechanics. Firearms have no supplied animation clips or skin rigs. Fixed manufactured meshes do not yet have dedicated reduced LODs. Automatic collision decomposition, universal skin rigging, mechanical simulation and finished integration into the game are not supplied. UVs are reusable material-aligned layouts, not unique baked texture atlases.

## Licenses and provenance

See `assets/materials/` provenance notices, authored component notes and `assets/manufactured/ORIGINAL_README.txt`. Original game-asset inputs remain attributed to their project source. Any included CC0 photographic texture derivatives retain source provenance. Do not infer a license for external assets that are not included.

## Build and tests

The included `tools/run_guarded.py` serializes heavy jobs using a temporary lock, applies bounded resource controls and writes completion receipts. It is a build/test helper, not a runtime dependency.

Current technical gates are orchestrated by `tools/run_schema3_checks.py`, with additional focused family tests and actual visual review. Legacy v0 counts and scripts do not certify the overhaul. Export with the Windows Desktop preset after installing Godot 4.6.3 export templates. Do not confuse a passing Linux headless export test with a native Windows launch test.
