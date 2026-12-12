"""Render actual production GLB, no substitute concept geometry."""
import bpy,math
from mathutils import Vector
from pathlib import Path
P=Path(__file__).resolve().parents[1]
bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False)
bpy.ops.import_scene.gltf(filepath=str(P/'assets/fieldgear/insect_repellent_container.glb'))
s=bpy.context.scene;s.render.engine='CYCLES';s.cycles.samples=48;s.cycles.use_denoising=False;s.render.resolution_x=700;s.render.resolution_y=850;s.render.resolution_percentage=100
s.world.color=(.12,.12,.12)
# glTF importer restores Z-up Blender coordinates.
for pos,power,size in [((.28,-.35,.4),2,.3),((-.2,-.1,.22),1,.2),((.12,.20,.35),2.5,.2)]:
 bpy.ops.object.light_add(type='AREA',location=pos);o=bpy.context.object;o.data.energy=power;o.data.shape='DISK';o.data.size=size;o.rotation_euler=(Vector((0,0,.08))-o.location).to_track_quat('-Z','Y').to_euler()
bpy.ops.object.camera_add();cam=bpy.context.object;s.camera=cam;cam.data.type='ORTHO';cam.data.ortho_scale=.19
s.view_settings.view_transform='AgX';s.render.image_settings.file_format='PNG';s.render.film_transparent=False
for name,pos in [('front',(.16,-.32,.18)),('back',(-.18,.32,.19)),('side',(.34,-.06,.14))]:
 cam.location=pos;cam.rotation_euler=(Vector((0,0,.075))-cam.location).to_track_quat('-Z','Y').to_euler();s.render.filepath=str(P/'reports/revision'/('repellent_'+name+'.png'));bpy.ops.render.render(write_still=True)
