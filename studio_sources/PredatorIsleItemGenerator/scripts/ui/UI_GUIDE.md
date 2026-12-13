# Item Studio controls

- Choose a blueprint in the left browser. Search, category, generation method, availability, favorites and recent filters can be combined.
- The browser distinguishes available blueprints from registered items whose required model or generator is missing. Missing items display no substitute geometry, and export is disabled.
- Adjust the right-hand materials, dimensions, condition, construction quality, and compatible attachments. Dragging controls waits briefly before regenerating to avoid repeated work.
- A seed reproduces a design. Reset Defaults restores the blueprint; Random Seed creates a different deterministic variation.
- Orbit with left/right drag. Pan with Shift-left drag or the middle mouse button. Zoom with the wheel. Frame resets composition; F reframes.
- Textured, clay and wireframe modes are inspection views, not exported material changes. Sockets shows attachment locations.
- Armor exposes full-set and piece-isolation views, a mannequin toggle, and inspection poses. Inspection poses are rigid-pivot checks, not a claim of final skinning or animation clips.
- Save / Ctrl-S stores procedural configuration. Load / Ctrl-O reconstructs it. Invalid files leave the current item unchanged.
- Export / Ctrl-E writes a GLB and matching item-data sidecar. Exports regenerate the pristine rest configuration, so clay, isolation, wireframe, sockets, and inspection poses cannot leak into the asset.
- Statistics are configurable game estimates, not engineering or protective-equipment certifications. Generation time measures model generation, not loading, rendering, export, or performance on every computer.

## Automated UI coverage

`tests/UIWorkflowTest.gd` exercises search/filter resets, rapid blueprint changes, preview modes, camera controls, save cancellation, save/load, invalid input, real GLB export, and missing-asset recovery. Native rendered appearance and pointer interaction still require visual review in the real application.
