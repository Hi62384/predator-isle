"""Actual Blender geometry/material render for internal art review, no image synthesis."""
import bpy,sys,math
from pathlib import Path
from mathutils import Vector
ROOT=Path(__file__).resolve().parents[1]
args=sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else ['anvil_station']
id=args[0];folder='utility' if id in {'woodworking_plane','wrench','pliers','portable_drill','multi_tool'} else 'stations'
bpy.ops.wm.open_mainfile(filepath=str(ROOT/'assets'/folder/(id+'.blend')))
scene=bpy.context.scene;scene.render.engine='CYCLES';scene.cycles.device='CPU';scene.cycles.samples=16;scene.cycles.use_denoising=False
scene.render.resolution_x=640;scene.render.resolution_y=640;scene.render.resolution_percentage=100
scene.world.color=(.18,.18,.18)
verts=[o.matrix_world@Vector(v) for o in scene.objects if o.type=='MESH' for v in o.bound_box]
mins=Vector([min(p[i] for p in verts) for i in range(3)]);maxs=Vector([max(p[i] for p in verts) for i in range(3)]);center=(mins+maxs)/2;size=max(maxs-mins)
bpy.ops.mesh.primitive_plane_add(size=size*15,location=(0,0,mins.z-.004));ground=bpy.context.object
m=bpy.data.materials.new('Neutral studio floor');m.diffuse_color=(.16,.17,.18,1);ground.data.materials.append(m)
bpy.ops.object.camera_add(location=center+Vector((1.55,-2.4,1.25))*size);camera=bpy.context.object;camera.rotation_euler=(center-camera.location).to_track_quat('-Z','Y').to_euler();camera.data.type='ORTHO';camera.data.ortho_scale=size*1.50;scene.camera=camera
for name,offset,power,shape in [('Key',(-2,-3,4),650,3),('Fill',(3,-1,2),300,3),('Rim',(0,3,3),500,2)]:
    bpy.ops.object.light_add(type='AREA',location=center+Vector(offset)*size);light=bpy.context.object;light.name=name;light.data.energy=power*size*size;light.data.shape='DISK';light.data.size=shape*size;light.rotation_euler=(center-light.location).to_track_quat('-Z','Y').to_euler()
scene.view_settings.view_transform='AgX';scene.render.image_settings.file_format='PNG';scene.render.filepath=str(ROOT/'reports'/f'{id}_blender_study.png')
bpy.ops.render.render(write_still=True)
