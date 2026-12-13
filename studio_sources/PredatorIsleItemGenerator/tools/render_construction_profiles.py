import bpy,math,sys
from pathlib import Path
from mathutils import Vector
R=Path(__file__).resolve().parents[1]
profiles=['foundation','wall','floor','roof','ramp','stairs','fence','door','gate','platform','bridge','workbench','woodworking','sewing','armor','forge','anvil','processing','wall_window','platform_bamboo','roof_metal','wall_stone','bench_metal_frame']
oblique_only="--oblique-only" in sys.argv
if "--" in sys.argv:profiles=[v for v in sys.argv[sys.argv.index("--")+1:] if v!="--oblique-only"]
for name in profiles:
 bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False)
 for block in [bpy.data.meshes,bpy.data.materials,bpy.data.images]:
  for value in list(block):
   if value.users==0:block.remove(value)
 bpy.ops.import_scene.gltf(filepath=str(R/'reports/revision/construction_exports'/f'{name}.glb'))
 points=[o.matrix_world@Vector(c) for o in bpy.context.scene.objects if o.type=='MESH' for c in o.bound_box]
 minimum=Vector(tuple(min(p[i] for p in points) for i in range(3)));maximum=Vector(tuple(max(p[i] for p in points) for i in range(3)));center=(minimum+maximum)/2;extent=max(maximum-minimum)
 world=bpy.data.worlds.new('Construction studio');bpy.context.scene.world=world;world.use_nodes=True;world.node_tree.nodes['Background'].inputs[0].default_value=(.18,.21,.25,1);world.node_tree.nodes['Background'].inputs[1].default_value=.65
 for pos,power,size in [((1,-2,3),250,2),((-2,-1,1),100,2),((0,2,2),200,2)]:
  bpy.ops.object.light_add(type='AREA',location=center+Vector(pos)*extent);o=bpy.context.object;o.data.energy=power*extent*extent;o.data.size=size*extent;o.rotation_euler=(center-o.location).to_track_quat('-Z','Y').to_euler()
 bpy.ops.object.camera_add(location=center+Vector((1.3,-2,1.35))*extent);cam=bpy.context.object;cam.data.type='ORTHO';cam.data.ortho_scale=extent*1.65;cam.rotation_euler=(center-cam.location).to_track_quat('-Z','Y').to_euler();bpy.context.scene.camera=cam
 s=bpy.context.scene;s.render.engine='CYCLES';s.cycles.samples=64;s.cycles.use_denoising=False;s.render.resolution_x=700;s.render.resolution_y=700;s.render.resolution_percentage=100;s.render.image_settings.file_format='PNG';s.view_settings.view_transform='AgX';s.render.filepath=str(R/'reports/revision'/f'construction_{name}_oblique.png');bpy.ops.render.render(write_still=True)
 if not oblique_only and name in ['wall','door','roof','ramp','stairs','platform','workbench','woodworking']:
  cam.location=center+Vector((-1.3,2,1.0))*extent;cam.rotation_euler=(center-cam.location).to_track_quat('-Z','Y').to_euler();s.render.filepath=str(R/'reports/revision'/f'construction_{name}_reverse.png');bpy.ops.render.render(write_still=True)
print('CONSTRUCTION_ACTUAL_RENDERS_COMPLETE')
