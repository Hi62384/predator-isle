# Procedural animal lab

Open the project with **Godot 4.6.1 .NET**, build the C# solution, and open
`scenes/labs/procedural_animal_lab.tscn`. Press F6 to run this isolated studio.
The main world and existing labs are unchanged.

The lab loads the existing 36 authored animal source models in
`models/animals/`. These are Blender scenes. Install a compatible Blender
version, enable Blender scene import in Godot, and allow imports to complete.
A same-basename imported GLB, if produced by the asset pipeline, takes
precedence. If an asset is unavailable, the lab reports it rather than
substituting a primitive or pretending a model was generated.

## Controls

- Select a species, enter a seed and click **Generate seed**, or click
  **Randomize** for a new individual. The same species and seed produce the
  same recipe.
- Edit reference size (longest authored resting dimension in meters), body
  condition, limb proportions and horn/tusk scale where applicable.
- Choose an authored coat/skin pattern and adjust its natural species-specific
  tone. No unrestricted RGB picker; the forest wolf catalog excludes Arctic
  coats. The existing normal, roughness, alpha and material data are retained.
- Adjust health, speed or stamina multipliers. Mass scales with size cubed and
  condition; strength, health, speed and stamina follow bounded game-design
  curves. Values are illustrative gameplay balancing, not zoological data.
- Click **Apply variation** after editing. The source model remains unchanged;
  every mesh edit is rebuilt from the source. **Reset** restores the base recipe.
- Preview Rest, Idle, Walk, Run or Flight where supported by the imported rig.
  Imported animation clips are also available if present.
- Orbit with the left mouse button; scroll to zoom. **Fit view** reframes the model.
- Save/load the applied individual to `user://procedural_animal_lab_recipe.json`.
  Saving writes only a small recipe, not modified source assets.

## Scope and limitations

This is a laboratory, not animal AI or spawning integration. The preview
selects the highest visible explicitly named LOD and giant variant when named
small/giant groups coexist. Morph edits preserve indices, UVs, skin data and
material slots; normals and tangents are transformed with the local deformation
Jacobian. Shape-key meshes are left unchanged instead of discarding animation
keys. Generated preview meshes do not reproduce the imported LOD chain.

Regional deformation uses smooth bounded anatomy masks. It is not random
surface displacement. Limb length/scale and horn scale additionally use
recognizable named bones; separate named horn meshes can be adjusted. If a
fused/unlabeled horn, coiled serpent, unidentified rig or incompatible body
atlas cannot be safely edited, the lab reports the limitation. Authored
animation playback may override rig-scale poses. Procedural motion is a basic
gait preview, not terrain foot IK, physics, or behavior AI. Some species have
only the authored base coat and natural tint where no confidently associated
alternate atlas is available.

## Validation

After building and importing:

```sh
godot --headless --path . res://tools/csharp/animal_lab_checks.tscn
godot --headless --path . res://tools/csharp/animal_lab_checks.tscn -- real-assets
godot --headless --path . res://tools/csharp/animal_lab_checks.tscn -- all-assets
```

Use the Godot .NET executable in place of `godot`. The first check uses an
in-memory mesh and skeleton, checks recipe determinism and bounds, actual
mesh deformation/UV/index retention, coat isolation and repeated edits.
The second requires imported wolf, deer, corn snake and wolf spider sources.
The third checks every catalog asset and may need substantially more time and
memory. Tests fail rather than report success when required assets or
compatible coat mappings are missing.

Manual review: compare several forest wolf seeds (especially dark/gray coats),
deer/moose horns, lean/heavy body shapes, a snake pattern, and an insect.
Check attachment seams, original material detail, motion, and the reported
unsupported parts. Verify other labs and the world are unaffected. No visual
acceptance is implied by compiling or passing numerical checks.
