import bpy
from pathlib import Path
root=Path(__file__).resolve().parent.parent
bpy.ops.wm.open_mainfile(filepath=str(root/'output/individual/DoubleBarrelShotgun.blend'))
o=bpy.data.objects['DoubleBarrelShotgun__Body']
for f in o.data.polygons:
 if f.area<1e-12:print('SUSPECT',f.index,f.area,list(f.normal),o.data.materials[f.material_index].name,[list(o.data.vertices[v].co) for v in f.vertices],flush=True)
