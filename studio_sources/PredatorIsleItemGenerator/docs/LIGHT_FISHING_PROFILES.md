# Torch and fishing-rod exterior asset profiles

Original authored modules are rebuilt with `tools/author_light_fishing_modules.gd` and stored as PackedScenes in `assets/modules/light_fishing/`. The bundled modules are a continuous bound textile head, rounded guide exterior, display hook, and reel exterior. They are not mechanical simulations or fabrication templates.

Torch profiles: small hand, large hand, wall-mounted. Handles vary by wood, segmented bamboo, shaped bone and straight metal. Separate retaining collar, optional guard/cage, carry loop and wall bracket are construction-specific. The head remains unlit. No simulated burn duration or light-output sliders are claimed.

Fishing profiles: primitive pole, short rod, long rod, manufactured rod. Length, taper, display bend, grip length, section collars and reel position affect visible geometry. Display bend is a static presentation curve, not a measured flexibility or load rating. Reel position is inactive without the optional reel. The reel is a built-in optional module rather than a duplicate attachment control. Line capacity is not fabricated from the decorative module.

Meshes have closed surfaces with back-face culling, metre-scale UVs for generated parts, named components and assembly metadata. Authored modules are fixed original exterior art, awaiting actual visual review. Registration and geometry availability are not realism approval.

## Current verification and review artifacts

- Canonical public generation and GLB export: all seven profiles passed via `LightFishingVisualExport.gd`.
- Fixed exterior head construction uses two authored variants: a continuous thin textile ribbon and a continuous cord winding. Covering material selects the construction; it is not a metal/cloth recolor of rope geometry.
- The carry loop has its own fixed braided-fiber material and never inherits metallic retaining hardware or cloth head material.
- Rod bamboo nodes and section collars follow the actual displayed curved rod surface. Reel-position range is bounded to remain within the shortest permitted grip.
- Full-object fishing views and manufactured grip/reel close-up: `reports/revision/light_fishing_fishing_rod_*.png`.
- Current torch visual evidence: `reports/revision/light_fishing_ribbon_torch_small_detail.png` and `light_fishing_ribbon_torch_wall_oblique.png`. Earlier `light_fishing_torch_*` and `light_fishing_fit_*` images are historical rejected/iterated snapshots, not the latest head construction.
- Current source is technically available but **not visually approved by the owner**. Clean unlit textile appearance, reel exterior fidelity, and in-app material rendering still warrant native review. No flame effect, simulation, fishing gameplay, line-capacity calculation, or mechanical assembly instructions are provided.

## Local material and close-up refinement (2026-10-28)
Torch textile strips are thin closed ribbon meshes with preserved authored crease
normals under scaling; local original weave/edge-weathering textures use an atlas,
not the generic cloth material UV scale. The shader uses the shared custom-surface
preservation hook and remains condition/quality aware. Parent inspected the exact
v2 exported-head images and accepted that bounded unlit cloth appearance.

The reel exterior now separates the coated gearbox, cover, spool, flange edges,
line pack and crank. Alloy/polymer casing choices remain distinct; rubber knob
and line pack retain fixed appropriate exterior semantics. This is not a
mechanical simulation. Current direct gates cover 56 configurations and 1,312 meshes,
47 mutations/determinism checks, plus 7 canonical public GLB exports. Actual
manufactured and primitive grip/guide/tip closeups are recorded in the handoff.
