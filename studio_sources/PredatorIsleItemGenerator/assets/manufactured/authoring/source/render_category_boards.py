import bpy,json,sys,math
from pathlib import Path
from mathutils import Vector
R=Path(__file__).resolve().parents[1];name=sys.argv[-1];bpy.ops.wm.open_mainfile(filepath=str(R/'output'/(name+'.blend')))
# Keep the opening gallery display unchanged, with safe default render resolution.
bpy.data.scenes['Gallery'].render.resolution_x=1600;bpy.data.scenes['Gallery'].render.resolution_y=1200
bpy.ops.wm.save_as_mainfile(filepath=str(R/'output'/(name+'.blend')),compress=True)
records=json.loads((R/'output'/(name+'_manifest.json')).read_text())['weapons']
hand={'PipePistol','ScrapRevolver','Glock17','Glock19','M1911_RealismStudy','BerettaM9','DesertEagle','FNFiveSeven','SmithWesson686','ColtPython','RugerSuperRedhawk','SnubNoseRevolver'}
shot={'ScrapShotgun','DoubleBarrelShotgun','SawedOffDoubleBarrel','Remington870','Mossberg500','BenelliM4'}
groups=[('Handguns',[r for r in records if r['id'] in hand],4),('Shotguns',[r for r in records if r['id'] in shot],3),('Rifles_and_Historical',[r for r in records if r['id'] not in hand|shot],4)]
labelmat=bpy.data.materials.get('Gallery label')
for title,items,cols in groups:
 scene=bpy.data.scenes.new('BOARD_'+title);bpy.context.window.scene=scene;rows=(len(items)+cols-1)//cols
 for i,r in enumerate(items):
  col=bpy.data.collections[r['id']];b=r['bounds_m'];sz=b['size'];center=Vector([(a+c)*.5 for a,c in zip(b['min'],b['max'])]);scale=min(1.5/sz[1],.64/sz[2]);cell=Vector((0,(i%cols)*1.85,(rows-1-i//cols)*.95))
  o=bpy.data.objects.new(title+' '+r['id'],None);o.instance_type='COLLECTION';o.instance_collection=col;o.scale=(scale,)*3;o.location=cell-center*scale;scene.collection.objects.link(o)
  t=bpy.data.curves.new('Label '+r['id'],'FONT');t.body=r['label'].split('—')[0].strip();t.size=.06;t.align_x='CENTER';t.align_y='CENTER';t.materials.append(labelmat)
  o=bpy.data.objects.new('LABEL '+r['id'],t);scene.collection.objects.link(o);o.location=(.05,cell.y,cell.z-.43);o.rotation_euler=(math.pi/2,0,math.pi/2)
 target=Vector((0,(cols-1)*.925,(rows-1)*.475-.1));d=bpy.data.cameras.new('Board camera');cam=bpy.data.objects.new('Board camera',d);scene.collection.objects.link(cam);cam.location=target+Vector((12,0,.03));cam.rotation_euler=(target-cam.location).to_track_quat('-Z','Y').to_euler();d.type='ORTHO';d.ortho_scale=cols*1.85+.3;scene.camera=cam
 for label,offset,power,size in [('key',(5,-2,6),1200,7),('fill',(5,5,2),400,6),('rim',(-4,0,5),950,5)]:
  l=bpy.data.lights.new(title+label,'AREA');o=bpy.data.objects.new(title+label,l);scene.collection.objects.link(o);o.location=target+Vector(offset);l.energy=power;l.size=size;o.rotation_euler=(target-o.location).to_track_quat('-Z','Y').to_euler()
 world=bpy.data.worlds.new(title+' neutral');scene.world=world;world.use_nodes=True;world.node_tree.nodes['Background'].inputs[0].default_value=(.065,.065,.065,1);world.node_tree.nodes['Background'].inputs[1].default_value=.5
 scene.render.engine='CYCLES';scene.cycles.device='CPU';scene.cycles.samples=24;scene.cycles.use_denoising=False;scene.cycles.use_adaptive_sampling=True;scene.cycles.adaptive_threshold=.04;scene.render.threads_mode='FIXED';scene.render.threads=2;scene.render.resolution_x=1600;scene.render.resolution_y=1100 if rows>=4 else 900;scene.render.resolution_percentage=100;scene.render.image_settings.file_format='PNG';scene.view_settings.view_transform='AgX';scene.render.filepath=str(R/'previews'/('Predator_Isle_'+title+'_Overview.png'))
 bpy.ops.render.render(write_still=True);print('BOARD_RENDERED '+title,flush=True)
 # Release board-only objects/scene between renders; canonical meshes stay untouched.
 bpy.context.window.scene=bpy.data.scenes['Gallery']
 for o in list(scene.objects):bpy.data.objects.remove(o,do_unlink=True)
 bpy.data.scenes.remove(scene)
print('CATEGORY_BOARDS_COMPLETE',flush=True)
