import bpy,sys
from pathlib import Path
from mathutils import Vector
R=Path(__file__).resolve().parents[1]
mode=sys.argv[-1]
names=['torch_small','torch_wall'] if mode=='torch' else ['fishing_rod_manufactured','fishing_rod_primitive']
for name in names:
 bpy.ops.wm.read_factory_settings(use_empty=True)
 bpy.ops.import_scene.gltf(filepath=str(R/'reports/revision/light_fishing_exports'/f'{name}.glb'))
 objects=[o for o in bpy.context.scene.objects if o.type=='MESH']
 def bounds(items):
  corners=[o.matrix_world@Vector(v) for o in items for v in o.bound_box]
  return Vector(tuple(min(v[i] for v in corners) for i in range(3))),Vector(tuple(max(v[i] for v in corners) for i in range(3)))
 low,high=bounds(objects)
 if name.startswith('torch'):
  focus=Vector(((low.x+high.x)/2,0,high.z-.10));views=[('head',focus,.32)]
 else:
  rod=[o for o in objects if o.name.startswith('TaperedRod')];rl,rh=bounds(rod)
  views=[('grip',Vector((0,0,.19)),.49),('tip',Vector((rh.x,0,rh.z-.14)),.56)]
  selected=[]
  for o in objects:
   p=o.parent
   while p:
    if p.name=='LineGuide0':selected.append(o);break
    p=p.parent
  if selected:
   gl,gh=bounds(selected);views.append(('guide',(gl+gh)*.5,.12))
 world=bpy.data.worlds.new('Neutral material inspection');bpy.context.scene.world=world;world.use_nodes=True;world.node_tree.nodes['Background'].inputs[0].default_value=(.14,.16,.18,1);world.node_tree.nodes['Background'].inputs[1].default_value=.65
 scene=bpy.context.scene;scene.render.engine='CYCLES';scene.cycles.samples=20;scene.cycles.use_denoising=False;scene.render.resolution_x=900;scene.render.resolution_y=750;scene.render.resolution_percentage=100;scene.render.image_settings.file_format='PNG';scene.view_settings.view_transform='AgX'
 for tag,center,extent in views:
  for o in list(bpy.data.objects):
   if o.type in {'LIGHT','CAMERA'}:bpy.data.objects.remove(o,do_unlink=True)
  for direction,power in [((2,-3,4),450),((-3,-1,2),270),((1,3,3),350)]:
   bpy.ops.object.light_add(type='AREA',location=center+Vector(direction)*extent*.7);light=bpy.context.object;light.data.energy=power*extent*extent;light.data.size=extent*1.7;light.rotation_euler=(center-light.location).to_track_quat('-Z','Y').to_euler()
  bpy.ops.object.camera_add(location=center+Vector((1.5,-3,1.1))*extent);camera=bpy.context.object;camera.data.type='ORTHO';camera.data.ortho_scale=extent;camera.rotation_euler=(center-camera.location).to_track_quat('-Z','Y').to_euler();scene.camera=camera
  scene.render.filepath=str(R/'reports/revision'/f'light_fishing_polish_v2_{name}_{tag}.png');bpy.ops.render.render(write_still=True)
print('LIGHT_FISHING_POLISH_RENDER_COMPLETE',mode)
