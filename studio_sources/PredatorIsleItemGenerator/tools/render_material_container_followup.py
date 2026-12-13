"""Actual canonical GLB renders; no pixel edits. Small selectable batches."""
import bpy,sys
from pathlib import Path
from mathutils import Vector
R=Path(__file__).resolve().parents[1]
names=sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else ['primitive','sinew','insect_silk','synthetic','cable']
for name in names:
 bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False)
 for block in [bpy.data.meshes,bpy.data.materials,bpy.data.images]:
  for value in list(block):
   if value.users==0:block.remove(value)
 bpy.ops.import_scene.gltf(filepath=str(R/'reports/revision/material_followup_exports'/f'{name}.glb'))
 points=[o.matrix_world@Vector(c) for o in bpy.context.scene.objects if o.type=='MESH' for c in o.bound_box]
 lo=Vector([min(p[i] for p in points) for i in range(3)]);hi=Vector([max(p[i] for p in points) for i in range(3)]);center=(lo+hi)/2;extent=max(hi-lo)
 scene=bpy.context.scene;world=bpy.data.worlds.new('Neutral material studio');scene.world=world;world.use_nodes=True;world.node_tree.nodes['Background'].inputs[0].default_value=(.25,.25,.25,1);world.node_tree.nodes['Background'].inputs[1].default_value=.65
 for loc,power,size in [((2,-3,3),220,3),((-2,-1,1),180,2),((1,3,2),280,2)]:
  bpy.ops.object.light_add(type='AREA',location=center+Vector(loc)*extent);light=bpy.context.object;light.data.energy=power*extent*extent;light.data.shape='DISK';light.data.size=size*extent;light.rotation_euler=(center-light.location).to_track_quat('-Z','Y').to_euler()
 bpy.ops.object.camera_add();cam=bpy.context.object;scene.camera=cam;cam.data.type='ORTHO';cam.data.ortho_scale=extent*1.35;cam.location=center+Vector((1.3,2,1.3) if name=='small_backpack' else (1.3,-2,1.3))*extent;cam.rotation_euler=(center-cam.location).to_track_quat('-Z','Y').to_euler()
 scene.render.engine='CYCLES';scene.cycles.samples=24;scene.cycles.use_denoising=False;scene.render.resolution_x=800;scene.render.resolution_y=800;scene.render.resolution_percentage=100;scene.view_settings.view_transform='AgX';scene.render.filepath=str(R/'reports/revision'/f'material_followup_{name}.png');bpy.ops.render.render(write_still=True)
print('MATERIAL_FOLLOWUP_ACTUAL_RENDERS_COMPLETE')
