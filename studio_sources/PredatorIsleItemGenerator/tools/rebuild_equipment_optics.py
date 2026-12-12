import bpy,importlib.util,json
from pathlib import Path
P=Path(__file__).resolve().parents[1]
spec=importlib.util.spec_from_file_location('equipment',P/'tools/build_equipment_assets.py');E=importlib.util.module_from_spec(spec);spec.loader.exec_module(E)
ids=['solar_power_unit','surveillance_camera','field_research_scanner']
updates={}
for id in ids:
 E.BUILDERS[id]();updates[id]=E.export_asset(id);col=bpy.data.collections[id]
 for obj in [E.root]+list(E.root.children_recursive):
  for current in list(obj.users_collection):current.objects.unlink(obj)
  col.objects.link(obj)
bpy.ops.file.pack_all();patch=P/'assets/equipment/Equipment_Optical_Revision.blend';bpy.ops.wm.save_as_mainfile(filepath=str(patch))
full=P/'assets/equipment/Predator_Isle_Equipment.blend';bpy.ops.wm.open_mainfile(filepath=str(full))
positions={}
for id in ids:
 col=bpy.data.collections.get(id)
 for obj in list(col.objects):
  if obj.parent is None:positions[id]=obj.location.copy()
  bpy.data.objects.remove(obj,do_unlink=True)
 bpy.data.collections.remove(col)
with bpy.data.libraries.load(str(patch),link=False) as (src,dst):dst.collections=ids
for col in dst.collections:
 bpy.context.scene.collection.children.link(col)
 for obj in col.objects:
  if obj.parent is None:obj.location=positions[col.name]
bpy.ops.file.pack_all();bpy.ops.wm.save_as_mainfile(filepath=str(full))
m=P/'assets/equipment/manifest.json';data=json.loads(m.read_text())
for row in data:
 if row['id'] in updates:row['polygon_faces']=updates[row['id']]
m.write_text(json.dumps(data,indent=2))
print('OPTICAL_REVISION_DONE',updates)
