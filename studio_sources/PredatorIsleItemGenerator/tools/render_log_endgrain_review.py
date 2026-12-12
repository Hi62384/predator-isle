import bpy
from pathlib import Path
from mathutils import Vector
R=Path(__file__).resolve().parents[1]
bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.gltf(filepath=str(R/'reports/revision/shelter_transport_exports/log_raft.glb'))
meshes=[o for o in bpy.context.scene.objects if o.type=='MESH'];points=[o.matrix_world@Vector(c) for o in meshes for c in o.bound_box];lo=Vector([min(p[i] for p in points) for i in range(3)]);hi=Vector([max(p[i] for p in points) for i in range(3)]);center=(lo+hi)/2;extent=max(hi-lo)
world=bpy.data.worlds.new('Restrained neutral review');bpy.context.scene.world=world;world.use_nodes=True;world.node_tree.nodes['Background'].inputs[0].default_value=(.2,.22,.25,1);world.node_tree.nodes['Background'].inputs[1].default_value=.25
for direction,power in [((2,-3,4),82.5),((-3,-1,2),45),((1,3,3),63)]:
 bpy.ops.object.light_add(type='AREA',location=center+Vector(direction)*extent*.7);light=bpy.context.object;light.data.energy=power*extent*extent;light.data.size=extent*2;light.rotation_euler=(center-light.location).to_track_quat('-Z','Y').to_euler()
s=bpy.context.scene;s.render.engine='CYCLES';s.cycles.samples=40;s.cycles.use_denoising=False;s.render.resolution_x=900;s.render.resolution_y=750;s.render.resolution_percentage=100;s.view_settings.view_transform='AgX';bpy.ops.object.camera_add();cam=bpy.context.object;s.camera=cam;cam.data.type='ORTHO'
ends=[o for o in meshes if o.name.startswith('CutEnd') and '_-1' in o.name];target=sorted(ends,key=lambda o:abs(sum((o.matrix_world@Vector(c)).x for c in o.bound_box)/8-center.x))[0];ep=[target.matrix_world@Vector(c) for c in target.bound_box];tc=sum(ep,Vector())/8;out=(tc-center).normalized()
for name,focus,scale,direction in [('oblique',center,extent*1.3,Vector((2,-3,2))),('detail',tc,.62,out+Vector((.15,0,.25)))]:
 cam.data.ortho_scale=scale;cam.location=focus+direction*extent;cam.rotation_euler=(focus-cam.location).to_track_quat('-Z','Y').to_euler();s.render.filepath=str(R/'reports/revision'/f'log_endgrain_v2_{name}.png');bpy.ops.render.render(write_still=True)
print('LOG_ENDGRAIN_ACTUAL_RENDER_COMPLETE')
