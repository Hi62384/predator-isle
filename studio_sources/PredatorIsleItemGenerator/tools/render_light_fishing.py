import bpy
from pathlib import Path
from mathutils import Vector
R=Path(__file__).resolve().parents[1]
for name in ['torch_small','torch_large','torch_wall','fishing_rod_primitive','fishing_rod_short','fishing_rod_long','fishing_rod_manufactured']:
 bpy.ops.wm.read_factory_settings(use_empty=True)
 bpy.ops.import_scene.gltf(filepath=str(R/'reports/revision/light_fishing_exports'/f'{name}.glb'))
 objects=[o for o in bpy.context.scene.objects if o.type=='MESH'];corners=[o.matrix_world@Vector(v) for o in objects for v in o.bound_box]
 low=Vector(tuple(min(v[i] for v in corners) for i in range(3)));high=Vector(tuple(max(v[i] for v in corners) for i in range(3)));center=(low+high)*.5;size=high-low;extent=max(size)
 world=bpy.data.worlds.new('Soft neutral studio');bpy.context.scene.world=world;world.use_nodes=True;world.node_tree.nodes['Background'].inputs[0].default_value=(.2,.22,.25,1);world.node_tree.nodes['Background'].inputs[1].default_value=.65
 for direction,power in [((2,-3,4),550),((-3,-1,2),300),((1,3,3),420)]:
  bpy.ops.object.light_add(type='AREA',location=center+Vector(direction)*extent*.7);light=bpy.context.object;light.data.energy=power*extent*extent;light.data.size=extent*2;light.rotation_euler=(center-light.location).to_track_quat('-Z','Y').to_euler()
 bpy.ops.mesh.primitive_plane_add(size=extent*20,location=(center.x,center.y,low.z-.006));plane=bpy.context.object;mat=bpy.data.materials.new('Neutral ground');mat.diffuse_color=(.12,.14,.16,1);plane.data.materials.append(mat)
 bpy.ops.object.camera_add();camera=bpy.context.object;camera.data.type='ORTHO';camera.data.ortho_scale=extent*1.35;bpy.context.scene.camera=camera
 scene=bpy.context.scene;scene.render.engine='CYCLES';scene.cycles.samples=20;scene.cycles.use_denoising=False;scene.render.resolution_x=900;scene.render.resolution_y=750;scene.render.resolution_percentage=100;scene.render.image_settings.file_format='PNG';scene.view_settings.view_transform='AgX'
 for angle,vector in [('oblique',(2,-3,2)),('reverse',(-2,3,1.7))]:
  camera.location=center+Vector(vector)*extent;camera.rotation_euler=(center-camera.location).to_track_quat('-Z','Y').to_euler();scene.render.filepath=str(R/'reports/revision'/f'light_fishing_{name}_{angle}.png');bpy.ops.render.render(write_still=True)
print('LIGHT_FISHING_RENDER_COMPLETE')
# Separate close-ups retain the exact imported public-export meshes and materials.
for name in ['torch_small','fishing_rod_manufactured']:
 bpy.ops.wm.read_factory_settings(use_empty=True)
 bpy.ops.import_scene.gltf(filepath=str(R/'reports/revision/light_fishing_exports'/f'{name}.glb'))
 objects=[o for o in bpy.context.scene.objects if o.type=='MESH'];corners=[o.matrix_world@Vector(v) for o in objects for v in o.bound_box];low=Vector(tuple(min(v[i] for v in corners) for i in range(3)));high=Vector(tuple(max(v[i] for v in corners) for i in range(3)))
 extent=.40 if name.startswith('torch') else .65;center=Vector((0,0,high.z-.13 if name.startswith('torch') else .21))
 world=bpy.data.worlds.new('Detail studio');bpy.context.scene.world=world;world.use_nodes=True;world.node_tree.nodes['Background'].inputs[0].default_value=(.20,.22,.25,1);world.node_tree.nodes['Background'].inputs[1].default_value=.7
 for direction,power in [((2,-3,4),550),((-3,-1,2),300),((1,3,3),420)]:
  bpy.ops.object.light_add(type='AREA',location=center+Vector(direction)*extent*.7);light=bpy.context.object;light.data.energy=power*extent*extent;light.data.size=extent*2;light.rotation_euler=(center-light.location).to_track_quat('-Z','Y').to_euler()
 bpy.ops.object.camera_add(location=center+Vector((2,-3,1.2))*extent);camera=bpy.context.object;camera.data.type='ORTHO';camera.data.ortho_scale=extent;camera.rotation_euler=(center-camera.location).to_track_quat('-Z','Y').to_euler();bpy.context.scene.camera=camera
 scene=bpy.context.scene;scene.render.engine='CYCLES';scene.cycles.samples=20;scene.cycles.use_denoising=False;scene.render.resolution_x=900;scene.render.resolution_y=750;scene.render.resolution_percentage=100;scene.render.image_settings.file_format='PNG';scene.view_settings.view_transform='AgX';scene.render.filepath=str(R/'reports/revision'/f'light_fishing_{name}_detail.png');bpy.ops.render.render(write_still=True)
