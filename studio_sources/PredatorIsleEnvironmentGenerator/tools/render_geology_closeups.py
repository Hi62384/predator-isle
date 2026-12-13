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
s.render.engine='CYCLES';s.cycles.device='CPU';s.cycles.samples=16;s.cycles.use_denoising=False;s.render.threads_mode='FIXED';s.render.threads=2;s.render.resolution_x=768;s.render.resolution_y=768;s.render.resolution_percentage=100
s.view_settings.view_transform='Standard';s.view_settings.look='Medium High Contrast' if 'Medium High Contrast' in [i.identifier for i in s.view_settings.bl_rna.properties['look'].enum_items] else 'None';s.view_settings.exposure=float(manifest.get('exposure',0));s.view_settings.gamma=1
# Hard directional key/fill approximate source viewer directions/energy; color management
# differs from Godot filmic. Do not recolor or replace any model material or texture.
w=bpy.data.worlds.new('QA_dark_background');s.world=w;w.use_nodes=True;bg=w.node_tree.nodes.get('Background');bg.inputs['Color'].default_value=(.15,.19,.22,1);bg.inputs['Strength'].default_value=.52
for name,pos,power,color in [('key',(1,-1,1.5),1.5,(1,.94,.86)),('fill',(-1,1,.5),.65,(.71,.85,.93))]:
 bpy.ops.object.light_add(type='SUN',location=center+Vector(pos)*height);l=bpy.context.object;l.name='QA_'+name;l.data.energy=power;l.data.angle=math.radians(1);l.data.color=color;l.rotation_euler=(-Vector(pos)).to_track_quat('-Z','Y').to_euler()
bpy.ops.object.camera_add();camera=bpy.context.object;camera.data.type='ORTHO';s.camera=camera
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
checker=bpy.data.materials.new('QA_METRIC_CHECKER');checker.use_nodes=True;checker.use_backface_culling=True
n=checker.node_tree.nodes;l=checker.node_tree.links;bs=n.get('Principled BSDF');bs.inputs['Roughness'].default_value=.9
tex=n.new('ShaderNodeTexChecker');tex.inputs['Color1'].default_value=(.07,.07,.07,1);tex.inputs['Color2'].default_value=(.7,.7,.7,1);tex.inputs['Scale'].default_value=12
coord=n.new('ShaderNodeTexCoord');l.new(coord.outputs['UV'],tex.inputs['Vector']);l.new(tex.outputs['Color'],bs.inputs['Base Color'])
g=n.new('ShaderNodeNewGeometry');t=n.new('ShaderNodeBsdfTransparent');m=n.new('ShaderNodeMixShader');l.new(g.outputs['Backfacing'],m.inputs[0]);l.new(bs.outputs[0],m.inputs[1]);l.new(t.outputs[0],m.inputs[2]);l.new(m.outputs[0],n.get('Material Output').inputs['Surface'])
original_meshes={o.name:o.data for o in meshes}
flat_meshes={}
for o in meshes:
 flat=bpy.data.meshes.new('QA_FLAT_'+o.name)
 flat.from_pydata([tuple(v.co) for v in o.data.vertices],[],[tuple(p.vertices) for p in o.data.polygons]);flat.update()
 flat_meshes[o.name]=flat
original_smooth={o.name:[p.use_smooth for p in o.data.polygons] for o in meshes}
records=[]
for v in views:
 for o in meshes:
  o.data=flat_meshes[o.name] if v.get('clay') else original_meshes[o.name]

 for o in meshes:
  o.data.materials.clear()
  for m in ([checker] if v.get('checker') else ([clay] if v.get('clay') else original_materials[o.name])):o.data.materials.append(m)

 for o in foliage:o.hide_render=bool(v.get('bare'))
 target=Vector(v['target']);a=math.radians(v['azimuth']);e=math.radians(v['elevation']);direction=Vector((math.cos(a)*math.cos(e),math.sin(a)*math.cos(e),math.sin(e)));camera.location=target+direction*height*3;camera.rotation_euler=(-direction).to_track_quat('-Z','Y').to_euler();camera.data.ortho_scale=v['span'];s.render.filepath=str(out/(v['name']+'.png'));bpy.ops.render.render(write_still=True);assert Path(s.render.filepath).exists();records.append(v)
(out/'manifest.json').write_text(json.dumps({'mode':'Blender Cycles CPU production GLB closeups; not Godot UI','label':manifest.get('label'),'glb':str(p),'glb_sha256':hashlib.sha256(p.read_bytes()).hexdigest(),'views':records,'bounds':[list(low),list(high)],'hidden_foliage_names':[o.name for o in foliage],'model_materials_unmodified':not any(v.get('clay') for v in views),'flat_clay_rebuilt_without_custom_normals':True,'diagnostic_clay_views':[v['name'] for v in views if v.get('clay')],'exposure':float(manifest.get('exposure',0)),'viewer_lighting_approximation':True,'cycles_backface_culling_emulation':cull_records},indent=2))
