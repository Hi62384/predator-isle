PREDATOR ISLE — FIXED-CONFIGURATION FIREARM ART PACK

OPEN
Open the .blend file in Blender 4.3 or newer. Textures are packed into the project.
The Gallery scene shows separate normalized-size display instances for easy review. The Asset_Library scene holds
one collection per weapon at canonical origin. Gallery offsets and presentation scales never enter GLB exports.

GODOT
Copy the glb folder into your Godot project and let the editor import the files.
Each file is one complete weapon with its ROOT and named moving-part mesh hierarchy.
No alternate attachments, interchangeable assemblies, optics or suppressor packs.
The Blender coordinates are metres, Z up and -Y forward. GLB converts to Y up and
+Z forward. If your gameplay convention aims along -Z, rotate the weapon root 180
degrees about Y in its parent scene. Do not rescale the meshes to compensate.

ANIMATION
Meshes are separated only where visual motion is needed. Pivot/motion metadata is
included. Revolver cylinders follow their cranes while retaining independent spin.
There are no animation clips, armatures or gameplay scripts in this art pack.
Create animations on the named nodes in Blender or Godot. Preserve the root and
moving-part hierarchy when making first-person or third-person scenes.

MATERIALS / UVS
Simple reusable Principled PBR materials use packed original texture maps.
SurfaceUV carries material-aligned shared tileable color, roughness and normal maps.
These are not photographic scans or a unique baked texture atlas per weapon.
The revised assets also include BakeAtlas: a separate packed non-overlapping unwrap
across that weapon's moving and fixed meshes, reserved for later custom texturing.
The user-approved M1911 retains its original study meshes/materials/UVs unchanged.
Wood grain is aligned along the furniture; manufactured and improvised finishes
are intentionally different. There are no external photo files required at runtime.

SCOPE / LIMITS
These are original external visual game props with recognizable family silhouettes,
not engineering replicas or functional internal mechanisms. Manufacturer/museum
images were consulted as visual references only and are not distributed.
The AWM and SVD follow the requested fixed iron-only game configurations; especially
the AWM is a game-specific sight arrangement rather than the usual scoped loadout.
No logos or branded markings are added. There is no modular attachment system.
Collision shapes, LOD variants, rigging and first-person hands are not included.
Use the manifest and QA reports for actual per-weapon counts and import checks.
