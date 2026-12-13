"""Actual imported GLB review render; original pixels from current deliverable."""
import bpy,sys
from pathlib import Path
from mathutils import Vector
P=Path(__file__).resolve().parents[1]
id=sys.argv[sys.argv.index('--')+1]
bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False)
asset=P/'assets/fieldgear'/(id+'.glb')
if not asset.exists():asset=P/'assets/consumables'/(id+'.glb')
bpy.ops.import_scene.gltf(filepath=str(asset))
scene=bpy.context.scene;scene.render.engine='CYCLES';scene.cycles.device='CPU';scene.cycles.samples=16;scene.cycles.use_denoising=False
scene.render.resolution_x=720;scene.render.resolution_y=720;scene.render.resolution_percentage=100
verts=[o.matrix_world@Vector(v) for o in scene.objects if o.type=='MESH' for v in o.bound_box]
low=Vector([min(p[i] for p in verts) for i in range(3)]);hi=Vector([max(p[i] for p in verts) for i in range(3)]);c=(low+hi)/2;s=max(hi-low)
scene.world.color=(.18,.18,.18)
bpy.ops.mesh.primitive_plane_add(size=s*15,location=(0,0,low.z-.003));m=bpy.data.materials.new('Neutral background');m.diffuse_color=(.13,.15,.16,1);bpy.context.object.data.materials.append(m)
bpy.ops.object.camera_add(location=c+Vector((1.3,-2.8,1.5))*s);cam=bpy.context.object;cam.rotation_euler=(c-cam.location).to_track_quat('-Z','Y').to_euler();cam.data.type='ORTHO';cam.data.ortho_scale=s*1.45;scene.camera=cam
for offset,power in [((-2,-3,4),650),((3,-1,2),300),((0,3,3),500)]:
 bpy.ops.object.light_add(type='AREA',location=c+Vector(offset)*s);o=bpy.context.object;o.data.energy=power*s*s;o.data.shape='DISK';o.data.size=s*3;o.rotation_euler=(c-o.location).to_track_quat('-Z','Y').to_euler()
scene.view_settings.view_transform='AgX';scene.render.image_settings.file_format='PNG';scene.render.filepath=str(P/'reports'/(id+'_refined_actual.png'));bpy.ops.render.render(write_still=True)
