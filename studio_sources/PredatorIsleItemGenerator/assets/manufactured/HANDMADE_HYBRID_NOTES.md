# Handmade firearm visual foundations

The six handmade definitions use the existing original Predator Isle authored exterior game meshes as their hybrid foundations. `HandmadeFirearmGenerator.gd` does not generate operational mechanisms or expose construction specifications.

Runtime customization is a bounded, continuous deformation of exterior regions, not selection from a static gallery or uniform whole-model scaling. Fore-end length appearance, housing width, grip girth and long-gun stock drop change the relevant mesh regions. All contacting surfaces use the same spatial deformation, and animation pivot origins follow it. Normals use the deformation Jacobian's inverse transpose; tangent frames are re-orthogonalized.

Original wood surfaces are separated into an actual `AuthoredFurniture` child mesh without changing their source topology. Body and animated part hierarchies are retained. Default steel/hardwood preserve original textures; alternative compatible materials use the shared material library. Cosmetic condition changes are per-instance, without mutating imported cached resources.

Grip wrapping follows cross-sections of the actual deformed furniture rather than floating around an unrelated cylinder. Long-gun slings hang between furniture mounting regions. Small sidearm carrying loops are cosmetic exterior details. These features are visual equipment representations only.

These are game-art approximations, not scans. No animation clips, internal mechanisms, skin rigs or source LODs are supplied by the original pack. Moving parts retain named visual pivots. The original asset README and manifest remain alongside the GLBs for provenance.

Headless regression tests: `godot --headless --path . --script res://tests/TestHandmade.gd`. Native multi-angle art review remains a separate acceptance gate.
