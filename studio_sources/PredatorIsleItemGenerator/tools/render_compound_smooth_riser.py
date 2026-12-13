"""Actual public GLB with its exported split normals; no smoothing in Blender."""
import bpy
from pathlib import Path
from mathutils import Vector
P=Path(__file__).resolve().parents[1]
bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False)
bpy.ops.import_scene.gltf(filepath=str(P/'reports/revision/compound_shading_exports/compound_bow_hunting.glb'))
objects=[o for o in bpy.context.scene.objects if o.type=='MESH' and ('Riser' in o.name or 'GripPanels' in o.name or 'LimbPocket' in o.name)]
points=[o.matrix_world@Vector(c) for o in objects for c in o.bound_box]
lo=Vector([min(v[i] for v in points) for i in range(3)]);hi=Vector([max(v[i] for v in points) for i in range(3)]);center=(lo+hi)/2;extent=max(hi-lo)
s=bpy.context.scene;s.render.engine='CYCLES';s.cycles.samples=32;s.cycles.use_denoising=False;s.render.resolution_x=850;s.render.resolution_y=1000;s.render.resolution_percentage=100;s.world.color=(.18,.18,.18);s.view_settings.view_transform='AgX'
for loc,power,size in [((2,-3,3),220,3),((-2,-1,1),180,2),((1,3,2),280,2)]:
 bpy.ops.object.light_add(type='AREA',location=center+Vector(loc)*extent);light=bpy.context.object;light.data.energy=power*extent*extent;light.data.shape='DISK';light.data.size=size*extent;light.rotation_euler=(center-light.location).to_track_quat('-Z','Y').to_euler()
bpy.ops.object.camera_add();cam=bpy.context.object;s.camera=cam;cam.data.type='ORTHO';cam.data.ortho_scale=extent*1.18
for label,delta in [('oblique',(2.6,-4,1.7)),('reverse',(-2.7,4,1.2))]:
 cam.location=center+Vector(delta)*extent;cam.rotation_euler=(center-cam.location).to_track_quat('-Z','Y').to_euler();s.render.filepath=str(P/'reports/revision'/f'compound_smooth_riser_{label}.png');bpy.ops.render.render(write_still=True)
print('EXACT_EXPORTED_NORMALS_RISER_RENDER_COMPLETE')
