"""Unaltered studio renders of actual generated/exported GLBs, not concept art."""
import bpy,math
from pathlib import Path
from mathutils import Vector
P=Path(__file__).resolve().parents[1]
import sys
files=sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else ['compound_bow_hunting','compound_crossbow_hunting','backpack_bag_pouch','backpack_bag_satchel','backpack_bag_small_backpack']
for name in files:
 bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False)
 source=P/'reports/revision/review_correction_exports'/f'{name}.glb'
 if not source.is_file():raise RuntimeError('Missing exact canonical export '+str(source))
 bpy.ops.import_scene.gltf(filepath=str(source))
 meshes=[o for o in bpy.context.scene.objects if o.type=='MESH'];bpy.context.view_layer.update()
 points=[o.matrix_world@Vector(c) for o in meshes for c in o.bound_box]
 lo=Vector([min(v[i] for v in points) for i in range(3)]);hi=Vector([max(v[i] for v in points) for i in range(3)]);center=(lo+hi)/2;extent=max(hi-lo)
 scene=bpy.context.scene;scene.render.engine='CYCLES';scene.cycles.samples=24;scene.cycles.use_denoising=False;scene.render.resolution_x=850;scene.render.resolution_y=1000;scene.render.resolution_percentage=100;scene.world.color=(.18,.18,.18);scene.view_settings.view_transform='AgX'
 for loc,power,size in [((2,-3,3),220,3),((-2,-1,1),180,2),((1,3,2),280,2)]:
  bpy.ops.object.light_add(type='AREA',location=center+Vector(loc)*extent);light=bpy.context.object;light.data.energy=power*extent*extent;light.data.shape='DISK';light.data.size=size*extent;light.rotation_euler=(center-light.location).to_track_quat('-Z','Y').to_euler()
 bpy.ops.object.camera_add();cam=bpy.context.object;scene.camera=cam;cam.data.type='ORTHO';cam.data.ortho_scale=extent*1.2
 for angle,delta in [('oblique',(2.6,-4,1.7)),('reverse',(-2.7,4,1.2))]:
  cam.location=center+Vector(delta)*extent;cam.rotation_euler=(center-cam.location).to_track_quat('-Z','Y').to_euler();scene.render.filepath=str(P/'reports/revision'/f'corrected_{name}_{angle}.png');bpy.ops.render.render(write_still=True)
print('ARCHERY_ACTUAL_GLB_RENDERS_COMPLETE')
