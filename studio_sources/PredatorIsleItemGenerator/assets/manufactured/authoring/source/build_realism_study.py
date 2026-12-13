import bpy,sys,json,math,hashlib,bmesh,importlib
from pathlib import Path
from mathutils import Vector
sys.path.insert(0,str(Path(__file__).resolve().parent))
from realism_api import RealismAPI,STUDY
bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False)
scene=bpy.context.scene;scene.unit_settings.system='METRIC';scene.unit_settings.scale_length=1
api=RealismAPI();importlib.import_module('lane_m1911_realism').build_all(api)
for m in list(bpy.data.materials):
 if m.users==0:bpy.data.materials.remove(m)
for im in list(bpy.data.images):
 if im.users==0:bpy.data.images.remove(im)
record=api.records[0];aid=record['id'];col=bpy.data.collections[aid];root=bpy.data.objects[aid+'__ROOT'];meshes=[o for o in col.objects if o.type=='MESH']
coords=[o.matrix_world@v.co for o in meshes for v in o.data.vertices];lo=[min(v[k] for v in coords) for k in range(3)];hi=[max(v[k] for v in coords) for k in range(3)];mid=Vector([(a+b)/2 for a,b in zip(lo,hi)])
qa=[]
for o in meshes:
 bm=bmesh.new();bm.from_mesh(o.data);q={'mesh':o.name,'nonmanifold_edges':sum(not e.is_manifold for e in bm.edges),'degenerate_faces':sum(f.calc_area()<1e-12 for f in bm.faces)};bm.free()
 uv=o.data.uv_layers.active;bad=0
 for f in o.data.polygons:
  pts=[uv.data[i].uv for i in f.loop_indices];a=abs(sum(pts[j].x*pts[(j+1)%len(pts)].y-pts[(j+1)%len(pts)].x*pts[j].y for j in range(len(pts))))*.5
  if a<1e-12:bad+=1
 q['uv_degenerate_faces']=bad;q['invalid_material_indices']=sum(f.material_index>=len(o.data.materials) for f in o.data.polygons);q['origin_local_m']=list(o.location);q['scale']=list(o.scale);q['motion']=o.get('motion');q['axis']=o.get('motion_axis');assert not any(q[k] for k in ['nonmanifold_edges','degenerate_faces','uv_degenerate_faces','invalid_material_indices']),q;o.data.calc_loop_triangles();q['triangles']=len(o.data.loop_triangles);qa.append(q)
record['bounds_m']={'min':lo,'max':hi,'size':[b-a for a,b in zip(lo,hi)]};record['triangles']=sum(q['triangles'] for q in qa)
record['status']='UNAPPROVED one-gun realism study after user rejected prototype style'
record['study_revision']='v2.1 bounded frame-corner correction / v2 calibrated PBR / strict targeted cleanup'
record['source_sha256']=hashlib.sha256((Path(__file__).parent/'lane_m1911_realism.py').read_bytes()).hexdigest()
record['helper_sha256']=hashlib.sha256((Path(__file__).parent/'realism_api.py').read_bytes()).hexdigest()
record['material_map_sha256']={f.name:hashlib.sha256(f.read_bytes()).hexdigest() for f in (STUDY/'textures').glob('*.png')}
record['material_provenance']={'walnut_albedo':'AI-generated original surface texture; not a scan and not a gun render','roughness_normal_maps':'Original deterministic technical maps with restrained fine-scale variation','photographic_references':'Official Springfield exterior photos used only for shape/material reference; not projected onto the gun.'}
(STUDY/'qa'/'mesh_qa.json').write_text(json.dumps(qa,indent=2));(STUDY/'output'/'M1911_RealismStudy_manifest.json').write_text(json.dumps(record,indent=2))
bpy.ops.object.select_all(action='DESELECT')
for o in col.objects:o.select_set(True)
bpy.ops.export_scene.gltf(filepath=str(STUDY/'output'/'M1911_RealismStudy.glb'),export_format='GLB',use_selection=True,export_apply=True,export_animations=False,export_extras=True,export_yup=True)
scene.render.engine='CYCLES';scene.cycles.device='CPU';scene.cycles.samples=128;scene.cycles.use_denoising=False;scene.cycles.use_adaptive_sampling=True;scene.cycles.adaptive_threshold=.018
scene.render.threads_mode='FIXED';scene.render.threads=2;scene.render.resolution_x=1800;scene.render.resolution_y=1150;scene.render.resolution_percentage=100
scene.render.image_settings.file_format='PNG';scene.render.image_settings.color_mode='RGBA';scene.render.film_transparent=True
scene.use_nodes=True;nt=scene.node_tree;nt.nodes.clear();rl=nt.nodes.new('CompositorNodeRLayers');over=nt.nodes.new('CompositorNodeAlphaOver');over.inputs[1].default_value=(.065,.065,.065,1);nt.links.new(rl.outputs['Image'],over.inputs[2]);comp=nt.nodes.new('CompositorNodeComposite');nt.links.new(over.outputs['Image'],comp.inputs['Image'])
scene.view_settings.view_transform='AgX'
try:scene.view_settings.look='AgX - Medium High Contrast'
except:pass
world=bpy.data.worlds.new('Calibrated neutral studio');scene.world=world;world.use_nodes=True;world.node_tree.nodes['Background'].inputs[0].default_value=(.22,.22,.22,1);world.node_tree.nodes['Background'].inputs[1].default_value=.22
studio=bpy.data.collections.new('STUDY_PHOTOGRAPHIC_STUDIO');scene.collection.children.link(studio)
def put(o):
 for c in list(o.users_collection):c.objects.unlink(o)
 studio.objects.link(o)
for name,loc,energy,size,size_y in [('Large neutral key',(.4,-.20,.48),6,.48,.65),('Narrow edge softbox',(-.36,.10,.30),8,.20,.50),('Low fill',(.3,.35,.02),3,.45,.30)]:
 bpy.ops.object.light_add(type='AREA',location=loc);o=bpy.context.object;o.name=name;o.data.energy=energy;o.data.shape='RECTANGLE';o.data.size=size;o.data.size_y=size_y;o.rotation_euler=(mid-o.location).to_track_quat('-Z','Y').to_euler();put(o)
bpy.ops.object.camera_add();cam=bpy.context.object;cam.name='Product photography camera';cam.data.type='ORTHO';put(cam);scene.camera=cam
clay=bpy.data.materials.new('Reference clay');clay.use_nodes=True;bs=clay.node_tree.nodes.get('Principled BSDF');bs.inputs['Base Color'].default_value=(.22,.22,.22,1);bs.inputs['Roughness'].default_value=.66
views=[('side',(1.3,0,0),.29),('front_threequarter',(1.3,-.58,.29),.30),]
cam.location=mid+Vector(views[1][1]);cam.rotation_euler=(mid-cam.location).to_track_quat('-Z','Y').to_euler();cam.data.ortho_scale=.30
bpy.ops.wm.save_as_mainfile(filepath=str(STUDY/'output'/'M1911_RealismStudy.blend'),compress=True)
print('REALISM_NATIVE_SAVED '+str(record['triangles']),flush=True)
for name,offset,scale in views:
 cam.data.type='ORTHO' if name=='side' else 'PERSP';cam.data.lens=85
 cam.location=mid+(Vector(offset) if name=='side' else Vector(offset).normalized()*.72);cam.rotation_euler=(mid-cam.location).to_track_quat('-Z','Y').to_euler();cam.data.ortho_scale=scale
 scene.render.filepath=str(STUDY/'previews'/('M1911_'+name+'.png'));bpy.ops.render.render(write_still=True);print('RENDERED '+name,flush=True)
 if name=='side':
  scene.view_layers[0].material_override=clay;scene.cycles.samples=64;scene.render.filepath=str(STUDY/'previews'/'M1911_side_clay.png');bpy.ops.render.render(write_still=True);scene.view_layers[0].material_override=None;scene.cycles.samples=128
print('REALISM_STUDY_COMPLETE',flush=True)
