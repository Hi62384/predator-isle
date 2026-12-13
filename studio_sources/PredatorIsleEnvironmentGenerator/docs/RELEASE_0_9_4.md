# Release 0.9.4 — verification summary

This is the standalone Environmental Prop Studio application, not an installation into an existing Predator Isle game repository. Open `PredatorIslePropStudio.exe`; its application resources are embedded, so the executable needs no adjacent PCK or asset directory.

## Coverage

- 870 selectable definitions, mapping all 695 original catalogue entries and all 36 biomes.
- 500 procedural and 186 assembled-hybrid definitions produced actual meshes at each tested quality. These share specialized growth/shape families; the count is **not** 686 independently authored or individually art-reviewed models.
- 184 definitions depend on 174 missing external manufactured/anatomical models. They remain explicitly unavailable until real models are assigned; no primitive substitutes are presented as completed art.
- All 11 generator families, seed/configuration controls, asynchronous preview, cache, GLB/scene/mesh export, terrain-placement adapters, resource persistence and region MultiMesh integration are included.

## Exact-snapshot checks

- All 870 definitions at low, medium and high: 686 generated/assembled, 184 explicitly missing, zero generation failures or array/normal/UV/tangent warnings; source hashes unchanged.
- 60 headless UI/lifecycle assertions; four active-scene import safety assertions; 12 persisted-assignment/visible-mesh boundary assertions.
- 84 core assertions, 26 malformed-input/cache/version-warning assertions, 370 terrain/resource/instancing assertions.
- 13,879 dense-scene assertions: 12,500 instances, 108 region batches, three cached geometry LODs, culling, promotion, harvesting and persistence. This measures CPU/data behavior, **not GPU FPS**.
- 158 material-resource assertions, strict GLB/GLTF image/UV/JSON checks, actual 1K/2K/4K imported-normal parity and Blender imports. Oversized unsupported export inputs fail explicitly rather than silently emitting incorrect normals.
- The exact embedded Windows PCK was opened by matching Linux Godot from an empty working directory with fresh profiles. Oak, pine, fern and copper generated and exported readable embedded PBR images; foliage masks survived.

## Visual review

Actual exported meshes were rendered with Blender CPU, inspected, and refined against natural-form references. The final four-model board shows the revised hollow log, integrated copper ore, high-quality porous organic tissue and high-quality termite mound, with their seeds and geometry quality stated. These are representative realistic game-prop baselines, not scanned photorealistic assets or a claim that every catalogue variant received individual visual approval. The images are not Godot application screenshots.

## Remaining verification boundaries

Native Windows launch, visible Godot UI rendering, GPU throughput and integration into the user's existing game source were not verified in this environment. The executable is unsigned; follow normal security policies rather than disabling protection. The source, exact hashes, test reports, component provenance and engine licenses are included for inspection and rebuilding.

Configuration files retain their parameters across compatible schema versions. Loading a configuration saved by a different generator version now warns that appearance may change; 0.9.4 uses its own cache namespace.
