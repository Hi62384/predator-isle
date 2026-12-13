# Preview lighting calibration

The built-in viewer uses one neutral white directional key (energy1.0, shadows on) and white ambient energy0.12, with no fill directional light. Filmic tonemapping and exposure are unchanged.

This bounded Compatibility-preview calibration was reviewed on native Godot front and reverse views on 2026-10-27. It avoids the earlier clipped/neon appearance while retaining contact shadows and readable backfaces. It is not an engine-wide rendering fix.

Exported PBR material textures, colors and roughness are unchanged by the viewer lighting. The actual tested backend was Compatibility/OpenGL3 on llvmpipe; a requested Mobile run fell back to Compatibility and does not establish Mobile or native Windows behavior. Re-light exported assets in the target game.

## Small-prop contact correction

The old viewer placed its reference floor a fixed 2cm below each model's minimum. Independent world-transformed GLB component checks confirmed all13 acorns touchedY=0, while that preview-only floor gap made them appear airborne. The floor now uses a bounded scale-aware epsilon (1micrometre to0.5mm); assets are not translated to conceal the issue. Directional shadow range follows the framed bounds. The reference floor and grid do not cast shadows; the floor still receives shadows from actual assets. Native reassessment of this later preview change is tracked separately from asset geometry validation.
