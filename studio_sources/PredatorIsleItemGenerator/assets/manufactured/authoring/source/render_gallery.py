import bpy,json,sys,math
from pathlib import Path
from mathutils import Vector
R=Path(__file__).resolve().parents[1];name=sys.argv[-1];bpy.ops.wm.open_mainfile(filepath=str(R/'output'/(name+'.blend')));scene=bpy.data.scenes['Gallery'];bpy.context.window.scene=scene
records=json.loads((R/'output'/(name+'_manifest.json')).read_text())['weapons'];studio=bpy.data.collections.new('GALLERY_LABELS_AND_STUDIO');scene.collection.children.link(studio)
white=bpy.data.materials.new('Gallery label');white.diffuse_color=(.8,.8,.8,1);white.use_nodes=True;bs=white.node_tree.nodes.get('Principled BSDF');bs.inputs['Base Color'].default_value=(.7,.7,.7,1);bs.inputs['Emission Color'].default_value=(.5,.5,.5,1);bs.inputs['Emission Strength'].default_value=.4
for i,r in enumerate(records):
 t=bpy.data.curves.new('Label '+r['id'],'FONT');t.body=r['label'].split('—')[0].strip();t.size=.065;t.align_x='CENTER';t.align_y='CENTER';t.space_character=1.0
 o=bpy.data.objects.new('LABEL '+r['id'],t);studio.objects.link(o);o.location=(.05,(i%5)*1.85-.1,(i//5)*.95-.43);o.rotation_euler=(math.pi/2,0,math.pi/2);t.materials.append(white)
rows=(len(records)+4)//5;target=Vector((0,3.6,(rows-1)*.475-.07))
camdat=bpy.data.cameras.new('Gallery Camera');cam=bpy.data.objects.new('Gallery Camera',camdat);studio.objects.link(cam);cam.location=target+Vector((12,0,.03));cam.rotation_euler=(target-cam.location).to_track_quat('-Z','Y').to_euler();camdat.type='ORTHO';camdat.ortho_scale=9.25;scene.camera=cam
for label,loc,power,size in [('Gallery key',(5,1,8),1500,8),('Gallery fill',(5,8,3),500,7),('Gallery rim',(-4,2,7),1200,6)]:
 d=bpy.data.lights.new(label,'AREA');o=bpy.data.objects.new(label,d);studio.objects.link(o);o.location=loc;d.energy=power;d.size=size;o.rotation_euler=(target-o.location).to_track_quat('-Z','Y').to_euler()
world=bpy.data.worlds.new('Gallery neutral');scene.world=world;world.use_nodes=True;world.node_tree.nodes['Background'].inputs[0].default_value=(.065,.065,.065,1);world.node_tree.nodes['Background'].inputs[1].default_value=.5
scene.render.engine='CYCLES';scene.cycles.device='CPU';scene.cycles.samples=24;scene.cycles.use_denoising=False;scene.cycles.use_adaptive_sampling=True;scene.cycles.adaptive_threshold=.04;scene.render.threads_mode='FIXED';scene.render.threads=2
scene.render.resolution_x=2400;scene.render.resolution_y=1800;scene.render.resolution_percentage=100;scene.render.image_settings.file_format='PNG';scene.render.film_transparent=False;scene.view_settings.view_transform='AgX'
scene.render.filepath=str(R/'previews'/(name+'_Overview.png'));bpy.ops.wm.save_as_mainfile(filepath=str(R/'output'/(name+'.blend')),compress=True);bpy.ops.render.render(write_still=True);print('GALLERY_RENDER_COMPLETE',flush=True)
