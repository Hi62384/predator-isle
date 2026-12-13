"""Build and inspect one external game-art asset in an isolated bounded process."""
import sys,json,math,hashlib,importlib,argparse,bpy,bmesh
from pathlib import Path
from mathutils import Vector
SRC=Path(__file__).resolve().parent;ROOT=SRC.parent;sys.path.insert(0,str(SRC))
from pack_realism_api import PackRealismAPI
p=argparse.ArgumentParser();p.add_argument('--module',required=True);p.add_argument('--id',required=True);p.add_argument('--render',action='store_true');p.add_argument('--samples',type=int,default=64);p.add_argument('--view',default='both');args=p.parse_args(sys.argv[sys.argv.index('--')+1:])
bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False)
scene=bpy.context.scene;scene.unit_settings.system='METRIC';scene.unit_settings.scale_length=1
overrides=json.loads((SRC/'build_overrides.json').read_text()) if (SRC/'build_overrides.json').exists() else {}
args.module=overrides.get(args.id,args.module)
api=PackRealismAPI();importlib.import_module(args.module).build_all(api,only={args.id});assert len(api.records)==1,(args.id,len(api.records));record=api.records[0]
col=bpy.data.collections[args.id];root=bpy.data.objects[args.id+'__ROOT'];root.location=(0,0,0);meshes=[o for o in col.objects if o.type=='MESH'];bpy.context.view_layer.update()
# Revolver cylinder follows its crane during swing-out, while keeping independent spin.
crane=next((o for o in meshes if o.get('part_role')=='crane'),None)
cylinder=next((o for o in meshes if o.get('part_role')=='cylinder'),None)
if crane and cylinder:
 world=cylinder.matrix_world.copy();cylinder.parent=crane;cylinder.matrix_world=world;cylinder['animation_dependency']='crane swing-out + independent cylinder spin';bpy.context.view_layer.update()
# Repack the reserved bake UVs across all animation pieces as one weapon atlas.
bpy.ops.object.select_all(action='DESELECT')
for o in meshes:o.select_set(True);o.data.uv_layers.active_index=1
bpy.context.view_layer.objects.active=meshes[0];bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT');bpy.ops.uv.select_all(action='SELECT');bpy.ops.uv.pack_islands(rotate=True,margin=.015);bpy.ops.object.mode_set(mode='OBJECT')
for o in meshes:o.data.uv_layers.active_index=0;o.data.uv_layers[0].active_render=True
# Repair projection singularities only: narrow bevel faces may be edge-on to
# the directional surface UV projection. Give those faces a local planar UV.
uv_projection_repairs=0
for o in meshes:
 for layer in o.data.uv_layers:
  for f in o.data.polygons:
   pts=[layer.data[i].uv.copy() for i in f.loop_indices]
   area=abs(sum(pts[j].x*pts[(j+1)%len(pts)].y-pts[(j+1)%len(pts)].x*pts[j].y for j in range(len(pts))))*.5
   if area>=1e-12:continue
   candidates=[]
   for axes in ((0,1),(0,2),(1,2)):
    co2=[(o.data.vertices[o.data.loops[i].vertex_index].co[axes[0]],o.data.vertices[o.data.loops[i].vertex_index].co[axes[1]]) for i in f.loop_indices]
    a2=abs(sum(co2[j][0]*co2[(j+1)%len(co2)][1]-co2[(j+1)%len(co2)][0]*co2[j][1] for j in range(len(co2))))
    candidates.append((a2,co2))
   coords2=max(candidates,key=lambda a:a[0])[1]
   center=[sum(q[k] for q in coords2)/len(coords2) for k in range(2)]
   extent=max(max(q[k] for q in coords2)-min(q[k] for q in coords2) for k in range(2));scale=max(5.0,.001/max(extent,1e-8))
   for li,co in zip(f.loop_indices,coords2):layer.data[li].uv=((co[0]-center[0])*scale+.5,(co[1]-center[1])*scale+.5)
   uv_projection_repairs+=1
print('UV_PROJECTION_REPAIRS',uv_projection_repairs,flush=True)
qa=[];coords=[]
for o in meshes:
 coords.extend(o.matrix_world@v.co for v in o.data.vertices);o.data.calc_loop_triangles();bm=bmesh.new();bm.from_mesh(o.data)
 q={'mesh':o.name,'triangles':len(o.data.loop_triangles),'nonmanifold_edges':sum(not e.is_manifold for e in bm.edges),'degenerate_faces':sum(f.calc_area()<1e-12 for f in bm.faces),'invalid_material_indices':sum(f.material_index>=len(o.data.materials) for f in o.data.polygons),'scale':list(o.scale),'origin':list(o.location),'parent':o.parent.name if o.parent else None,'motion':o.get('motion'),'axis':o.get('motion_axis'),'role':o.get('part_role')};bm.free()
 q['uv_degenerate_faces']=0
 for uv in o.data.uv_layers:
  for f in o.data.polygons:
   pts=[uv.data[i].uv for i in f.loop_indices];area=abs(sum(pts[j].x*pts[(j+1)%len(pts)].y-pts[(j+1)%len(pts)].x*pts[j].y for j in range(len(pts))))*.5
   if area<1e-12:
    q['uv_degenerate_faces']+=1
    print('UV_BAD',o.name,uv.name,f.index,list(f.normal),f.area,[list(v) for v in pts],flush=True)
 q['invalid_pivot']=int((o.parent!=root and not (q['role']=='cylinder' and o.parent==crane)) or (q['role']!='fixed' and (q['motion'] in (None,'unspecified') or q['axis'] not in ('X','Y','Z'))))
 qa.append(q)
lo=[min(v[k] for v in coords) for k in range(3)];hi=[max(v[k] for v in coords) for k in range(3)];record['bounds_m']={'min':lo,'max':hi,'size':[hi[k]-lo[k] for k in range(3)]};record['triangles']=sum(q['triangles'] for q in qa);record['mesh_count']=len(meshes);record['status']='Reference-led revised external game prop; technical verification and visual review required';record['source_sha256']=hashlib.sha256((SRC/(args.module+'.py')).read_bytes()).hexdigest()
(ROOT/'qa'/(args.id+'_mesh_validation.json')).write_text(json.dumps(qa,indent=2));(ROOT/'output/individual'/(args.id+'_manifest.json')).write_text(json.dumps(record,indent=2))
errors=sum(q[k] for q in qa for k in ('nonmanifold_edges','degenerate_faces','uv_degenerate_faces','invalid_material_indices','invalid_pivot'));print('QA_TOTAL '+str(errors),flush=True)
# Save candidate even on failure for diagnosis, but never export failed geometry.
for m in list(bpy.data.materials):
 if m.users==0:bpy.data.materials.remove(m)
 else:m.use_backface_culling=True
for im in list(bpy.data.images):
 if im.users==0:bpy.data.images.remove(im)
bpy.ops.wm.save_as_mainfile(filepath=str(ROOT/'output/individual'/(args.id+'.blend')),compress=True)
assert errors==0,(args.id,'QA failure',errors)
bpy.ops.object.select_all(action='DESELECT')
for o in col.objects:o.select_set(True)
bpy.ops.export_scene.gltf(filepath=str(ROOT/'output/glb'/(args.id+'.glb')),export_format='GLB',use_selection=True,export_apply=True,export_animations=False,export_extras=True,export_yup=True,export_cameras=False,export_lights=False)
if args.render:
 mid=Vector([(a+b)/2 for a,b in zip(lo,hi)]);length=hi[1]-lo[1];height=hi[2]-lo[2];span=max(length,height*1.7,.2)
 scene.render.engine='CYCLES';scene.cycles.device='CPU';scene.cycles.samples=args.samples;scene.cycles.use_denoising=False;scene.cycles.use_adaptive_sampling=True;scene.cycles.adaptive_threshold=.025
 scene.render.threads_mode='FIXED';scene.render.threads=2;scene.render.resolution_x=1500;scene.render.resolution_y=800 if length>.5 else 1100;scene.render.resolution_percentage=100;scene.render.image_settings.file_format='PNG';scene.render.film_transparent=True
 scene.use_nodes=True;nt=scene.node_tree;nt.nodes.clear();rl=nt.nodes.new('CompositorNodeRLayers');over=nt.nodes.new('CompositorNodeAlphaOver');over.inputs[1].default_value=(.065,.065,.065,1);nt.links.new(rl.outputs['Image'],over.inputs[2]);out=nt.nodes.new('CompositorNodeComposite');nt.links.new(over.outputs['Image'],out.inputs['Image']);scene.view_settings.view_transform='AgX'
 try:scene.view_settings.look='AgX - Medium High Contrast'
 except:pass
 world=bpy.data.worlds.new('Neutral reference studio');scene.world=world;world.use_nodes=True;world.node_tree.nodes['Background'].inputs[0].default_value=(.22,.22,.22,1);world.node_tree.nodes['Background'].inputs[1].default_value=.22
 scale=span/.30
 for name,offset,energy,sz,sy in [('Large neutral key',(.4,-.20,.48),6,.48,.65),('Narrow edge softbox',(-.36,.10,.30),8,.20,.50),('Low fill',(.3,.35,.02),3,.45,.30)]:
  bpy.ops.object.light_add(type='AREA',location=mid+Vector(offset)*scale);o=bpy.context.object;o.name=name;o.data.energy=energy*scale*scale;o.data.shape='RECTANGLE';o.data.size=sz*scale;o.data.size_y=sy*scale;o.rotation_euler=(mid-o.location).to_track_quat('-Z','Y').to_euler()
 bpy.ops.object.camera_add();cam=bpy.context.object;scene.camera=cam;cam.data.type='ORTHO';cam.data.ortho_scale=max(length*1.15,height*scene.render.resolution_x/scene.render.resolution_y*1.15)
 for view,offset in [('threequarter',(1.3,-.40,.23)),('side',(1.3,0,.02))]:
  if args.view!='both' and args.view!=view:continue
  if args.id in ('DoubleBarrelShotgun','SawedOffDoubleBarrel') and view=='threequarter':offset=(1.0,-.85,.30)
  cam.location=mid+Vector(offset)*scale;cam.rotation_euler=(mid-cam.location).to_track_quat('-Z','Y').to_euler();scene.render.filepath=str(ROOT/'previews'/(args.id+'_'+view+'.png'));bpy.ops.render.render(write_still=True);print('RENDERED '+args.id+' '+view,flush=True)
print('ASSET_COMPLETE '+args.id+' '+str(record['triangles']),flush=True)
