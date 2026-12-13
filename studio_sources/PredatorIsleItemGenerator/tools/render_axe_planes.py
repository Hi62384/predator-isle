import bpy, math
from pathlib import Path
from mathutils import Vector
root=Path(__file__).resolve().parents[1]
bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False)
for i,name in enumerate(['hatchet','felling','bearded','double_bit']):
 before=set(bpy.data.objects);bpy.ops.import_scene.gltf(filepath=str(root/'reports/revision/axe_planes_exports'/f'{name}.glb'))
 for obj in set(bpy.data.objects)-before:
  if obj.parent is None:obj.location.x+=(i-1.5)*.34
world=bpy.data.worlds.new('Studio');bpy.context.scene.world=world;world.use_nodes=True;world.node_tree.nodes['Background'].inputs[0].default_value=(.18,.21,.25,1);world.node_tree.nodes['Background'].inputs[1].default_value=.65
for pos,power,size in [((1,-2,3),350,2),((-2,-1,1),160,2),((0,2,2),300,2)]:
 bpy.ops.object.light_add(type='AREA',location=pos);o=bpy.context.object;o.data.energy=power;o.data.size=size;o.rotation_euler=(Vector((0,0,.4))-o.location).to_track_quat('-Z','Y').to_euler()
bpy.ops.object.camera_add(location=(0,-3,.72));cam=bpy.context.object;cam.data.type='ORTHO';cam.data.ortho_scale=1.55;bpy.context.scene.camera=cam
scene=bpy.context.scene;scene.render.engine='CYCLES';scene.cycles.samples=20;scene.cycles.use_denoising=False;scene.render.resolution_x=1200;scene.render.resolution_y=850;scene.render.resolution_percentage=100;scene.render.image_settings.file_format='PNG';scene.view_settings.view_transform='AgX'
for view,pos,target in [('front',(0,-3,.55),(0,0,.42)),('oblique',(1.2,-3,1.3),(0,0,.45))]:
 cam.location=pos;cam.rotation_euler=(Vector(target)-cam.location).to_track_quat('-Z','Y').to_euler();scene.render.filepath=str(root/'reports/revision'/f'axe_planes_{view}.png');bpy.ops.render.render(write_still=True)
