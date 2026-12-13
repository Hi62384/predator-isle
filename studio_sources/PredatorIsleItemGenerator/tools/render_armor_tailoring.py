import bpy, sys
from pathlib import Path
from mathutils import Vector
root=Path(__file__).resolve().parents[1]
bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False)
group=sys.argv[sys.argv.index('--')+1] if '--' in sys.argv else 'cloth'
names={'cloth':['light_cloth','quilted','heavy_padded','insulated'],'leather':['hunter','reinforced','layered','long_coat'],'bone':['bone','insect_shell','mixed_scavenger','alien_shell'],'rigid':['wood','stone','steel','heavy_segmented'],'technical':['diving','chemical_biological','radiation','alien_contamination'],'metal':['bronze','iron','titanium'],'field':['tactical','heavy','cave','cold_weather']}[group]
for i,name in enumerate(names):
 before=set(bpy.data.objects);bpy.ops.import_scene.gltf(filepath=str(root/'reports/revision/armor_tailoring_exports'/f'{name}.glb'))
 for obj in set(bpy.data.objects)-before:
  if obj.parent is None:obj.location.x+=(i-(len(names)-1)*.5)*1.05
world=bpy.data.worlds.new('Studio');bpy.context.scene.world=world;world.use_nodes=True;world.node_tree.nodes['Background'].inputs[0].default_value=(.18,.21,.25,1);world.node_tree.nodes['Background'].inputs[1].default_value=.7
for pos,power,size in [((2,-4,5),550,4),((-3,-2,2),320,3),((0,3,4),400,3)]:
 bpy.ops.object.light_add(type='AREA',location=pos);o=bpy.context.object;o.data.energy=power;o.data.size=size;o.rotation_euler=(Vector((0,0,1))-o.location).to_track_quat('-Z','Y').to_euler()
bpy.ops.object.camera_add();cam=bpy.context.object;cam.data.type='ORTHO';cam.data.ortho_scale=4.8;bpy.context.scene.camera=cam
scene=bpy.context.scene;scene.render.engine='CYCLES';scene.cycles.samples=16;scene.cycles.use_denoising=False;scene.render.resolution_x=1600;scene.render.resolution_y=1000;scene.render.resolution_percentage=100;scene.render.image_settings.file_format='PNG';scene.view_settings.view_transform='AgX'
labels=[]
for i,name in enumerate(names):
 bpy.ops.object.text_add(location=((i-(len(names)-1)*.5)*1.05,0,1.98));t=bpy.context.object;t.data.body=name.replace('_',' ');t.data.align_x='CENTER';t.data.size=.065;labels.append(t)
for view,pos in [('front',(0,5,1.0)),('oblique',(2,5,2.5))]:
 cam.location=pos;cam.rotation_euler=(Vector((0,0,.95))-cam.location).to_track_quat('-Z','Y').to_euler();scene.render.filepath=str(root/'reports/revision'/f'armor_tailoring_{group}_{view}.png')
 for label in labels:label.rotation_euler=cam.rotation_euler
 bpy.ops.render.render(write_still=True)
