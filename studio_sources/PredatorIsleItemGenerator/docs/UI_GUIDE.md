# Family/profile editor

The editor uses one public catalog of equipment families and firearm definitions. A registered name is not a promise that geometry or an authored variant is available.

1. Choose a family or firearm in the left browser, then choose a design profile.
2. **Components:** choose each structural part's material. Optional built-in parts have their own switches; they are not removable equipment attachments.
3. **Design:** change relevant dimensions, shape controls, workmanship and procedural detail. Units and bounded ranges are shown. Randomize or Generate Variation changes the deterministic seed within the chosen profile; fixed authored models preserve their base design.
4. **Attachments:** add only compatible independent equipment. Missing visual modules are disabled, with a reason. Supported attachment settings appear only when the attachment is enabled.
5. **Materials:** change condition and any implemented profile-specific appearance settings. Material identity is selected in Components.
6. **Stats:** inspect derived values; these are not editable design sliders.

Drag to orbit, Shift-drag or middle-drag to pan, and scroll to zoom. Front/back/side and Frame are available above the preview. Textured, clay and wireframe modes affect inspection only. The component selector isolates actual generated components; armor additionally provides rest/inspection poses and mannequin visibility. When an actual protective-mesh overlay exists, Coverage colors those surfaces independently of the mannequin. This is not a certified hazard or injury-protection map, and preview overlays are excluded from export.

Save writes the complete canonical configuration. Load validates and migrates supported older configurations before reconstruction; retired or unsupported definitions produce an explicit message. Export regenerates a pristine item so temporary clay/wireframe/isolation/pose inspection does not contaminate the asset. GLB and Godot scene exports retain supported hierarchy and metadata.

Unavailable profiles clear the old preview and disable export. No substitute model is displayed. Geometry availability and visual verification are shown separately.

Keyboard: Ctrl/Cmd+S Save, Ctrl/Cmd+O Load, Ctrl/Cmd+E Export, F Frame (when not typing in a field).

This guide describes implemented editor controls. Full live-registry, native layout and end-to-end export verification remain tracked separately during the overhaul.

## Automated verification

`Schema3EditorControlTest.gd` checks optional versus required construction, compatible attachment controls, conditional controls and missing-asset lifecycle. `Schema3EditorIntegrationTest.gd` exercises the actual public registry, v3 save/load, recomputed derived statistics, actual GLB export, available-attachment toggling and missing-model recovery. `Schema3AllProfileEditorTest.gd` constructs controls for every registered profile; this is not geometry or visual approval. Native layout and material appearance are reviewed separately.
