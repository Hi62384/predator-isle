import bpy
from pathlib import Path
P=Path(__file__).resolve().parents[1]
file=P/'assets/fieldgear/Predator_Isle_Fieldgear_Consumables.blend'
bpy.ops.wm.open_mainfile(filepath=str(file))
roots=[o for o in bpy.data.objects if o.type=='EMPTY' and o.name.endswith('__ROOT')]
for root in roots:
 id=root.name[:-6]; col=bpy.data.collections.get(id)
 if col is None:col=bpy.data.collections.new(id);bpy.context.scene.collection.children.link(col)
 for obj in [root]+list(root.children_recursive):
  for owner in list(obj.users_collection):owner.objects.unlink(obj)
  col.objects.link(obj)
 col.hide_viewport=id!='portable_stove';col.hide_render=id!='portable_stove'
bpy.ops.wm.save_as_mainfile(filepath=str(file))
