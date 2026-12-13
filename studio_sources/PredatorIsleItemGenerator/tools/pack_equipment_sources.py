import bpy
from pathlib import Path
P=Path(__file__).resolve().parents[1]
for path in [P/'assets/equipment/Predator_Isle_Equipment.blend',P/'assets/crystal/Predator_Isle_Crystal_Equipment.blend']:
 bpy.ops.wm.open_mainfile(filepath=str(path));bpy.ops.file.pack_all();bpy.ops.wm.save_as_mainfile(filepath=str(path));print('PACKED',path.name)
