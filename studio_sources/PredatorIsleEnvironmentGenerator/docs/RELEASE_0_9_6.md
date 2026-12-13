# Predator Isle Prop Studio 0.9.6

This is a repaired procedural environmental-prop application, not a claim that every seed is a photorealistic or botanically exact asset. The authoritative final verification is in `CHECKPOINT_STATUS.json` and `reports/repair096_acceptance.json`.

## Main changes

- Simplified normal catalog: 58 base forms and 174 grouped presets. Original IDs remain in the advanced registry; unavailable imported models are not disguised as working normal choices.
- Species-driven tree branching and seeded growth stages. Maple and beech no longer share the same crown recipe; willow hanging foliage follows visible curved supporting branches. Coconut palms use corrected trunk/frond proportions and paired leaflets.
- Repaired woody junctions, hollow geometry, stump faces, cactus grounding and connected arms. Added banana clumps and visibly attached moss/fungal growth.
- Reworked geological shapes, UV/material continuity, restrained copper coloration and crystal facet shading.
- Portable PBR textures and alpha foliage in exports, actual three-level geometry budgets, and lower-detail optimizations without arbitrary budget increases.
- Calibrated Compatibility preview lighting, scale-aware floor contact, and corrected floor/grid shadow behavior. Preview lighting and floor are excluded from exported assets.
- Corrected old-config tree-default migration, intentional parameter overrides, cache behavior, cancellation and curated terrain eligibility.

## Open and test

Run `PredatorIslePropStudio.exe` on Windows, or extract the source ZIP and import `project.godot` in Godot 4.6.3. Run the built-in performance benchmark on your computer. Test exported GLBs in your actual game lighting and scale before mass placement.

The standalone EXE embeds the game data. It is unsigned; native Windows execution has not been verified in this cloud environment. Its embedded package is separately tested using matching Godot in an isolated source-free directory. Do not disable security protections to run it.

The source project contains all runtime textures and meshes. High-resolution original texture masters are optional authoring inputs supplied separately; ordinary generation and export do not need them.

## Verification scope

The repair matrix covers all 174 retained presets at three detail levels plus representative and previously troublesome seeds. A narrowly bounded final log topology correction uses explicit composite evidence: unaffected dispatch routes retain their dependency-identical exports, while the entire affected root/vine family is regenerated and audited. The final report identifies the counts and source hashes; it does not pretend that stale tests were rerun.

CPU times measured on the cloud host are not a guarantee of under-one-second generation on every average computer. GPU upload, rendering FPS, first startup/import and export are separate costs. The existing Predator Isle game project, terrain and multiplayer systems are not modified by this standalone workbench.
