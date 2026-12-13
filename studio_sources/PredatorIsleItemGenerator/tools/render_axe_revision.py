import bpy,math
from pathlib import Path
from mathutils import Vector
root=Path('/workspace/scratch/395fe8e91353/PredatorIsleItemGenerator')
bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False)
variants=['wood_metal_rope','bamboo_metal_leather','horn_stone_rope','wood_stone_steel','wood_metal_seed2','wood_metal_seed3']
for i,name in enumerate(variants):
 before=set(bpy.data.objects);bpy.ops.import_scene.gltf(filepath=str(root/'reports/axe_revision_exports'/f'{name}.glb'))
 new=set(bpy.data.objects)-before
 for obj in new:
  if obj.parent is None:obj.location.x+=(i%3)*.40-.40;obj.location.y+=(i//3)*.55
world=bpy.data.worlds.new('Studio') if not bpy.data.worlds else bpy.data.worlds[0];bpy.context.scene.world=world;world.use_nodes=True;world.node_tree.nodes['Background'].inputs[0].default_value=(.25,.25,.25,1);world.node_tree.nodes['Background'].inputs[1].default_value=.8
for pos,power,size in [((1,-3,3),600,4),((-2,1,2),800,3),((0,2,3),450,2)]:
 bpy.ops.object.light_add(type='AREA',location=pos);o=bpy.context.object;o.data.energy=power;o.data.shape='DISK';o.data.size=size;o.rotation_euler=(Vector((0,.2,.4))-o.location).to_track_quat('-Z','Y').to_euler()
bpy.ops.object.camera_add(location=(1.15,-2.8,1.8));cam=bpy.context.object;cam.rotation_euler=(Vector((0,.28,.38))-cam.location).to_track_quat('-Z','Y').to_euler();cam.data.type='ORTHO';cam.data.ortho_scale=1.75;bpy.context.scene.camera=cam
scene=bpy.context.scene;scene.render.engine='CYCLES';scene.cycles.samples=32;scene.cycles.use_denoising=False;scene.render.resolution_x=1500;scene.render.resolution_y=1100;scene.render.resolution_percentage=100;scene.render.image_settings.file_format='PNG';scene.render.filepath=str(root/'reports/axe_revision_actual.png');scene.view_settings.view_transform='AgX';bpy.ops.render.render(write_still=True)
