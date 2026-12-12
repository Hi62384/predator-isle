import bpy,sys,argparse
from pathlib import Path
from mathutils import Vector
p=argparse.ArgumentParser();p.add_argument('--ids',nargs='+');p.add_argument('--input');p.add_argument('--output',default='baseline_previews');p.add_argument('--samples',type=int,default=16);p.add_argument('--view',default='both');args=p.parse_args(sys.argv[sys.argv.index('--')+1:]);ROOT=Path(__file__).resolve().parent.parent;INPUT=Path(args.input) if args.input else ROOT.parent;ids=args.ids;(ROOT/args.output).mkdir(exist_ok=True)
for ident in ids:
 bpy.ops.wm.read_factory_settings(use_empty=True)
 bpy.ops.import_scene.gltf(filepath=str(INPUT/(ident+'.glb')))
 scene=bpy.context.scene;coords=[o.matrix_world@v.co for o in bpy.context.scene.objects if o.type=='MESH' for v in o.data.vertices];lo=[min(v[k] for v in coords) for k in range(3)];hi=[max(v[k] for v in coords) for k in range(3)]
 mid=Vector([(a+b)/2 for a,b in zip(lo,hi)]);length=hi[1]-lo[1];height=hi[2]-lo[2];span=max(length,height*1.7,.2)
 scene.render.engine='CYCLES';scene.cycles.device='CPU';scene.cycles.samples=args.samples;scene.cycles.use_denoising=False;scene.cycles.use_adaptive_sampling=True;scene.cycles.adaptive_threshold=.025
 scene.render.threads_mode='FIXED';scene.render.threads=2;scene.render.resolution_x=640;scene.render.resolution_y=360 if length>.5 else 480;scene.render.resolution_percentage=100;scene.render.image_settings.file_format='PNG';scene.render.film_transparent=True
 scene.use_nodes=True;nt=scene.node_tree;nt.nodes.clear();rl=nt.nodes.new('CompositorNodeRLayers');over=nt.nodes.new('CompositorNodeAlphaOver');over.inputs[1].default_value=(.065,.065,.065,1);nt.links.new(rl.outputs['Image'],over.inputs[2]);out=nt.nodes.new('CompositorNodeComposite');nt.links.new(over.outputs['Image'],out.inputs['Image']);scene.view_settings.view_transform='AgX'
 try:scene.view_settings.look='AgX - Medium High Contrast'
 except:pass
 world=bpy.data.worlds.new('Neutral reference studio');scene.world=world;world.use_nodes=True;world.node_tree.nodes['Background'].inputs[0].default_value=(.22,.22,.22,1);world.node_tree.nodes['Background'].inputs[1].default_value=.22
 scale=span/.30
 for name,offset,energy,sz,sy in [('Large neutral key',(.4,-.20,.48),6,.48,.65),('Narrow edge softbox',(-.36,.10,.30),8,.20,.50),('Low fill',(.3,.35,.02),3,.45,.30)]:
  bpy.ops.object.light_add(type='AREA',location=mid+Vector(offset)*scale);o=bpy.context.object;o.name=name;o.data.energy=energy*scale*scale;o.data.shape='RECTANGLE';o.data.size=sz*scale;o.data.size_y=sy*scale;o.rotation_euler=(mid-o.location).to_track_quat('-Z','Y').to_euler()
 bpy.ops.object.camera_add();cam=bpy.context.object;scene.camera=cam;cam.data.type='ORTHO';cam.data.ortho_scale=max(length*1.28,height*scene.render.resolution_x/scene.render.resolution_y*1.28)
 for view,offset in [('threequarter',(1.3,-.40,.23)),('side',(1.3,0,.02))]:
  if args.view!='both' and args.view!=view:continue
  if ident in ('DoubleBarrelShotgun','SawedOffDoubleBarrel') and view=='threequarter':offset=(1.0,-.85,.30)
  cam.location=mid+Vector(offset)*scale;cam.rotation_euler=(mid-cam.location).to_track_quat('-Z','Y').to_euler();scene.render.filepath=str(ROOT/args.output/(ident+'_'+view+'.png'));bpy.ops.render.render(write_still=True);print('RENDERED '+ident+' '+view,flush=True)
