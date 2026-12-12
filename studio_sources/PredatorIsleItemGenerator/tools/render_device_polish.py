import bpy,math,sys
from pathlib import Path
from mathutils import Vector
R=Path(__file__).resolve().parents[1]
profiles=['flashlight','headlamp','lantern','floodlight','defensive','radio','motion_alarm','mineral_scanner','crystal_detector','crystal_beacon','portable_research']
rear=False
if '--' in sys.argv:
 selected=sys.argv[sys.argv.index('--')+1:];rear='--rear' in selected;selected=[x for x in selected if x!='--rear']
 if selected:profiles=selected
for name in profiles:
 bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False)
 for block in [bpy.data.meshes,bpy.data.materials,bpy.data.images]:
  for value in list(block):
   if value.users==0:block.remove(value)
 bpy.ops.import_scene.gltf(filepath=str(R/'reports/revision/device_exports'/f'{name}.glb'))
 points=[o.matrix_world@Vector(c) for o in bpy.context.scene.objects if o.type=='MESH' for c in o.bound_box]
 minimum=Vector(tuple(min(p[i] for p in points) for i in range(3)));maximum=Vector(tuple(max(p[i] for p in points) for i in range(3)));center=(minimum+maximum)/2;extent=max(maximum-minimum)
 world=bpy.data.worlds.new('Device studio');bpy.context.scene.world=world;world.use_nodes=True;world.node_tree.nodes['Background'].inputs[0].default_value=(.18,.21,.25,1);world.node_tree.nodes['Background'].inputs[1].default_value=.65
 for pos,power,size in [((1,-2,3),250,2),((-2,-1,1),100,2),((0,2,2),200,2)]:
  bpy.ops.object.light_add(type='AREA',location=pos);o=bpy.context.object;o.data.energy=power;o.data.size=size;o.rotation_euler=(center-o.location).to_track_quat('-Z','Y').to_euler()
 bpy.ops.object.camera_add(location=center+Vector((1.3,2 if rear else -2,1.35))*extent);cam=bpy.context.object;cam.data.type='ORTHO';cam.data.ortho_scale=extent*1.65;cam.rotation_euler=(center-cam.location).to_track_quat('-Z','Y').to_euler();bpy.context.scene.camera=cam
 s=bpy.context.scene;s.render.engine='CYCLES';s.cycles.samples=16;s.cycles.use_denoising=False;s.render.resolution_x=800;s.render.resolution_y=800;s.render.resolution_percentage=100;s.render.image_settings.file_format='PNG';s.view_settings.view_transform='AgX';s.render.filepath=str(R/'reports/revision'/f'device_polish_{name}_{"rear" if rear else "oblique"}.png');bpy.ops.render.render(write_still=True)
print('DEVICE_ACTUAL_RENDERS_COMPLETE')
