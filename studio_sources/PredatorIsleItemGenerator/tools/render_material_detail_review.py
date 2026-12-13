"""Actual exported canonical materials, isolated component detail; no texture/image retouching."""
import bpy
from pathlib import Path
from mathutils import Vector
P=Path(__file__).resolve().parents[1]
for name in ['rope_grip','leather_grip','quality_high','quality_low']:
 bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False)
 bpy.ops.import_scene.gltf(filepath=str(P/'reports/revision/material_detail_exports'/f'{name}.glb'))
 meshes=[o for o in bpy.context.scene.objects if o.type=='MESH']
 targets=[o for o in meshes if ('GripWrap' in o.name or 'GripSleeve' in o.name) if name.endswith('grip')] if name.endswith('grip') else [o for o in meshes if 'Head' in o.name and 'Retention' not in o.name]
 if not targets:raise RuntimeError('No actual inspection mesh '+name+' '+str([o.name for o in meshes]))
 for o in meshes:o.hide_render=o not in targets
 bpy.context.view_layer.update();points=[o.matrix_world@Vector(c) for o in targets for c in o.bound_box]
 lo=Vector([min(v[i] for v in points) for i in range(3)]);hi=Vector([max(v[i] for v in points) for i in range(3)]);center=(lo+hi)/2;extent=max(hi-lo)
 scene=bpy.context.scene;scene.render.engine='CYCLES';scene.cycles.samples=32;scene.cycles.use_denoising=False;scene.render.resolution_x=760;scene.render.resolution_y=760;scene.render.resolution_percentage=100;scene.world.color=(.16,.16,.16);scene.view_settings.view_transform='AgX'
 for loc,power,size in [((2,-3,3),220,3),((-2,-1,1),180,2),((1,3,2),280,2)]:
  bpy.ops.object.light_add(type='AREA',location=center+Vector(loc)*extent);light=bpy.context.object;light.data.energy=power*extent*extent;light.data.shape='DISK';light.data.size=size*extent;light.rotation_euler=(center-light.location).to_track_quat('-Z','Y').to_euler()
 bpy.ops.object.camera_add();cam=bpy.context.object;scene.camera=cam;cam.data.type='ORTHO';cam.data.ortho_scale=extent*1.12;cam.location=center+Vector((1.5,-4,1))*extent;cam.rotation_euler=(center-cam.location).to_track_quat('-Z','Y').to_euler();scene.render.filepath=str(P/'reports/revision'/f'material_detail_{name}.png');bpy.ops.render.render(write_still=True)
print('MATERIAL_DETAIL_RENDERS_COMPLETE')
