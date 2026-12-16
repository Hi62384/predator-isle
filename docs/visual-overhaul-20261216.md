# Visual overhaul — baseline and acceptance gates (2026-12-16)

Development branch: `dev/visual-overhaul-ocean-terrain-caves-clouds-icons-20261216`.

This is an **inspection checkpoint, not a completed rendering fix**. No visual acceptance is asserted without reproducible Godot 4.6.1 .NET renderer screenshots and moving-camera captures. The branch was created from `2d83f6602c2f0f4b54484746e74aa057ef622630`.

## Repository constraints

- No `AGENTS.md` exists in the complete default-branch tree checked at this checkpoint.
- The active gameplay engine is Godot **4.6.1 .NET** with authoritative C# runtime under `scripts/csharp/`. The GDScript counterparts are compatibility/comparison code; edits to GDScript alone do not modify the active game.
- Keep cave ingress, dry traversal, collision support, and the -1000m world-floor guarantees intact.
- Do not silently mark task tracker entries completed while implementation/render validation is outstanding.

## Ocean

The project already implements a deterministic, time-evolving **CPU FFT** with three cascaded 64/128/128 grids, two inverse transforms, streamed snapshots and shared displacement/slope/crest data (see `docs/dynamic-ocean-spectrum.md`). This is not a simple collection of static sine waves. Compare actual upstream GPU spectrum compute, inverse FFT, clipmap and whitecap/Jacobian methods from [2Retr0/GodotOceanWaves](https://github.com/2Retr0/GodotOceanWaves), rather than replacing this working simulation without performance or renderer compatibility evidence.

The upstream project uses **MIT License, copyright (c) 2024 Ethan Truong**. Include its entire license and attribution with any adapted upstream code or substantial portion. Verify CPU-vs-GPU behavior and compatibility/Forward+ paths, overlapping transparent surfaces, depth reads, clipmap derivatives, wave LODs, high/low frequency normal mixing and temporal foam evolution.

## Terrain materials

Reproduce at `(-3193, 339, 934)`. Diagnose discontinuities in canonical world-space coordinates, mesh normals, per-vertex biome weights and materials/LOD shader variant selection at camera-near positions. Compare pixel samples across triangle edges **inside** single terrain meshes, as well as across ring boundaries.

## Inventory icons

Inspect all active C# pickup, inventory, crafting and hotbar paths. Produce original transparent-background source illustrations, not screenshots or render-to-texture model captures; share one stable item-to-icon atlas/catalog and preload/cache the textures. Include small-slot readability checks and consistent padding. An image asset cannot be considered generated or integrated unless the actual asset exists in the branch.

## Caves

The current cave system already has bounded natural cross-section geometry (`CavePassageProfile`), curved routes (`CaveNaturalRouting`), conservative clearance checks and optional natural chamber erosion volumes. Improve **geometry and topology**, not just surface shading, while retaining dry support and depth guarantees. Reproduce at `(-3382, -2, 1040)`; measure walkable height, width, path curvature, branch/loop frequencies and grade over multiple seeds.

## Clouds and horizon

Review the active C# sky/cloud material, cloud march interval and scene-depth compositing across altitudes `(-2956, 1402, 698)`, `(-2956, 1969, 698)`, `(-4220, 718, -1064)`, and `(-4220, 1093, -1064)`. Capture static and camera-rotation sequences, the cloud terrain-occlusion order, depth cutoffs and distant ocean/sky horizon transition.

## Acceptance gates

1. Run targeted native checks, then comprehensive runner and CI workflows. Do not equate a green unit test with visual quality.
2. Save **real engine** comparison screenshots and camera motion sequences for multiple seeds, altitudes, weather and graphics profiles; include frame times, peak allocations and GPU constraints.
3. Inspect imagery against user observations and realistic visual references. Remediate every confirmed regression before promotion.
4. Push coherent branch checkpoints, verify each on GitHub, and merge only on explicit request.
