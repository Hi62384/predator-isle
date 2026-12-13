"""Close-up QA of unmodified production GLBs. Blender CPU, NOT Godot screenshots.
Usage blender -b --python-exit-code 1 -P this.py -- manifest.json output_dir
Manifest {glb, label, views?}. Render all tree parts, or hide only named foliage.
Fixed meter camera targets can be supplied to make before/after truly comparable.
"""
import bpy,sys,json,math,hashlib
from pathlib import Path
from mathutils import Vector
args=sys.argv[sys.argv.index('--')+1:]; manifest=json.loads(Path(args[0]).read_text()); out=Path(args[1]);out.mkdir(parents=True,exist_ok=True)
p=Path(manifest['glb']); bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False);bpy.ops.import_scene.gltf(filepath=str(p))
s=bpy.context.scene; meshes=[o for o in s.objects if o.type=='MESH']; assert meshes
# Cycles ignores the viewport backface-culling flag. Explicit transparent backs
# emulate the source glTF/Godot cull behavior; otherwise broken reversed faces
# can look watertight in offline review. Double-sided foliage remains double-sided.
cull_records=[]
for mat in bpy.data.materials:
 if not mat.use_nodes: continue
 cull=bool(mat.use_backface_culling)
 cull_records.append({'name':mat.name,'source_backface_culling':cull})
 if not cull: continue
 nodes=mat.node_tree.nodes;links=mat.node_tree.links
 output=next((n for n in nodes if n.type=='OUTPUT_MATERIAL' and n.is_active_output),None)
 if output is None or not output.inputs['Surface'].is_linked:continue
 old=output.inputs['Surface'].links[0].from_socket
 geom=nodes.new('ShaderNodeNewGeometry');geom.name='QA_SOURCE_CULL_BACKFACING'
 transparent=nodes.new('ShaderNodeBsdfTransparent');mix=nodes.new('ShaderNodeMixShader')
 links.new(geom.outputs['Backfacing'],mix.inputs[0]);links.new(old,mix.inputs[1]);links.new(transparent.outputs[0],mix.inputs[2]);links.new(mix.outputs[0],output.inputs['Surface'])
points=[o.matrix_world@Vector(p) for o in meshes for p in o.bound_box]; low=Vector([min(p[i] for p in points) for i in range(3)]); high=Vector([max(p[i] for p in points) for i in range(3)]); height=high.z-low.z; center=(low+high)/2
s.render.engine='CYCLES';s.cycles.device='CPU';s.cycles.samples=int(manifest.get("samples",24));s.cycles.use_denoising=False;s.render.threads_mode='FIXED';s.render.threads=2;s.render.resolution_x=int(manifest.get("resolution",900));s.render.resolution_y=int(manifest.get("resolution",900));s.render.resolution_percentage=100
s.view_settings.view_transform='Standard';s.view_settings.look='Medium High Contrast' if 'Medium High Contrast' in [i.identifier for i in s.view_settings.bl_rna.properties['look'].enum_items] else 'None';s.view_settings.exposure=float(manifest.get('exposure',0));s.view_settings.gamma=1
# Hard directional key/fill approximate source viewer directions/energy; color management
# differs from Godot filmic. Do not recolor or replace any model material or texture.
w=bpy.data.worlds.new('QA_dark_background');s.world=w;w.use_nodes=True;bg=w.node_tree.nodes.get('Background');bg.inputs['Color'].default_value=(.15,.19,.22,1);bg.inputs['Strength'].default_value=.52
calibrated=bool(manifest.get('godot_gles_directional_reference',False))
def linear(c):return c/12.92 if c<=.04045 else ((c+.055)/1.055)**2.4
if calibrated:
 # Godot GLES nonphysical directional energy is multiplied by PI internally.
 # Separate camera background from diffuse ambient. Still NOT native pixel parity.
 wn=w.node_tree.nodes;wl=w.node_tree.links;bg.inputs['Color'].default_value=tuple(linear(c/255) for c in (184,201,210))+(1,)
 camera_bg=wn.new('ShaderNodeBackground');camera_bg.inputs['Color'].default_value=tuple(linear(c/255) for c in (24,35,43))+(1,);camera_bg.inputs['Strength'].default_value=1
 lp=wn.new('ShaderNodeLightPath');mix=wn.new('ShaderNodeMixShader');wl.new(lp.outputs['Is Camera Ray'],mix.inputs[0]);wl.new(bg.outputs[0],mix.inputs[1]);wl.new(camera_bg.outputs[0],mix.inputs[2]);wl.new(mix.outputs[0],wn.get('World Output').inputs['Surface'])
for name,pos,power,color in [('key',(1,-1,1.5),1.5,(1,.94,.86)),('fill',(-1,1,.5),.65,(.71,.85,.93))]:
 bpy.ops.object.light_add(type='SUN',location=center+Vector(pos)*height);l=bpy.context.object;l.name='QA_'+name;l.data.energy=power*(math.pi if calibrated else 1);l.data.angle=math.radians(1);l.data.color=tuple(linear(c/255) for c in ((255,241,220) if name=='key' else (181,216,237))) if calibrated else color;l.rotation_euler=(-Vector(pos)).to_track_quat('-Z','Y').to_euler()
bpy.ops.object.camera_add();camera=bpy.context.object;camera.data.type='ORTHO';s.camera=camera
if manifest.get('ground',False):
 bpy.ops.mesh.primitive_plane_add(size=max((high-low).length,1)*5,location=(center.x,center.y,0))
 ground=bpy.context.object;ground.name='QA_ONLY_GROUND_Z0_NOT_EXPORTED'
 gm=bpy.data.materials.new('QA_ONLY_GROUND_GRAY');gm.use_nodes=True;gb=gm.node_tree.nodes.get('Principled BSDF');gb.inputs['Base Color'].default_value=(.18,.20,.22,1);gb.inputs['Roughness'].default_value=.95;ground.data.materials.append(gm)
foliage=[o for o in meshes if any(t in o.name.lower() for t in ['foliage','leaf','needle','frond'])]
views=manifest.get('views') or [
 {'name':'whole','target':list(center),'span':height*1.1,'azimuth':-55,'elevation':12,'bare':False},
 *[{'name':'bare_fork_'+str(a),'target':[center.x,center.y,low.z+height*.43],'span':height*.40,'azimuth':a,'elevation':7,'bare':True} for a in [-55,65,185]],
 {'name':'leaf_crown','target':[center.x,center.y,low.z+height*.78],'span':height*.31,'azimuth':-55,'elevation':30,'bare':False}]
original_materials={o.name:list(o.data.materials) for o in meshes}
clay=bpy.data.materials.new('QA_DIAGNOSTIC_CLAY_NOT_EXPORTED');clay.use_nodes=True
bsdf=clay.node_tree.nodes.get('Principled BSDF');bsdf.inputs['Base Color'].default_value=(.45,.45,.45,1);bsdf.inputs['Roughness'].default_value=.8
clay.use_backface_culling=True
cn=clay.node_tree.nodes;cl=clay.node_tree.links;cg=cn.new('ShaderNodeNewGeometry');ct=cn.new('ShaderNodeBsdfTransparent');cm=cn.new('ShaderNodeMixShader');co=cn.get('Material Output')
cl.new(cg.outputs['Backfacing'],cm.inputs[0]);cl.new(bsdf.outputs[0],cm.inputs[1]);cl.new(ct.outputs[0],cm.inputs[2]);cl.new(cm.outputs[0],co.inputs['Surface'])
records=[]
for v in views:
 for o in meshes:
  o.data.materials.clear()
  for m in ([clay] if v.get('clay') else original_materials[o.name]):o.data.materials.append(m)

 for o in foliage:o.hide_render=bool(v.get('bare'))
 target=Vector(v['target']);a=math.radians(v['azimuth']);e=math.radians(v['elevation']);direction=Vector((math.cos(a)*math.cos(e),math.sin(a)*math.cos(e),math.sin(e)));camera_distance=max((high-low).length,float(v["span"]),.1)*3;camera.location=target+direction*camera_distance;camera.data.clip_start=.001;camera.data.clip_end=camera_distance*4+10;camera.rotation_euler=(-direction).to_track_quat('-Z','Y').to_euler();camera.data.ortho_scale=v['span'];s.render.filepath=str(out/(v['name']+'.png'));bpy.ops.render.render(write_still=True);assert Path(s.render.filepath).exists();records.append(v)
(out/'manifest.json').write_text(json.dumps({'mode':'Blender Cycles CPU production GLB closeups; not Godot UI','label':manifest.get('label'),'glb':str(p),'glb_sha256':hashlib.sha256(p.read_bytes()).hexdigest(),'views':records,'bounds':[list(low),list(high)],'hidden_foliage_names':[o.name for o in foliage],'model_materials_unmodified':not any(v.get('clay') for v in views),'diagnostic_clay_views':[v['name'] for v in views if v.get('clay')],'exposure':float(manifest.get('exposure',0)),'viewer_lighting_approximation':True,'godot_gles_directional_reference':calibrated,'calibration_scope':'Godot GLES directional energy times PI and sRGB light decode; approximate ambient, not native pixel equivalence','qa_ground_at_world_z0':bool(manifest.get('ground',False)),'cycles_backface_culling_emulation':cull_records},indent=2))
