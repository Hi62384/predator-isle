"""Editable scene recovery from exact validated material-only GLB candidates."""
from pathlib import Path
import bpy
R=Path(__file__).resolve().parents[2]/'assets/manufactured/authoring'
for name in ['Uzi','MAC10']:
 bpy.ops.wm.read_factory_settings(use_empty=True)
 bpy.ops.import_scene.gltf(filepath=str(R/'output/glb'/f'{name}.glb'))
 bpy.ops.file.pack_all()
 bpy.context.scene['source_note']='Editable scene imported from exact validated Item Studio GLB; original geometry/UV/pivot digest preserved, material-only correction.'
 bpy.ops.wm.save_as_mainfile(filepath=str(R/'output/individual'/f'{name}.blend'))
