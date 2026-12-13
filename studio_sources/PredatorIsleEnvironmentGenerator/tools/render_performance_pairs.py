"""Blender CPU contact-sheet renderer for actual exported Godot GLBs.
Run inside tools/run_guarded.py; no GUI/X socket required. This is not a Godot UI screenshot.
"""
import bpy, sys, math, json
from pathlib import Path
from mathutils import Vector
args=sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else []
manifest_path=Path(args[0]); output=Path(args[1]); output.mkdir(parents=True,exist_ok=True)
manifest=json.loads(manifest_path.read_text())
pairs=manifest['pairs'] if isinstance(manifest,dict) else manifest
files=[]
for pair in pairs:
 for version,key in [('094','before_glb'),('095','after_glb')]:
  files.append((pair,version,Path(pair[key])))

scene=bpy.context.scene
scene.render.engine='CYCLES'; scene.cycles.device='CPU'; scene.cycles.samples=24
scene.cycles.use_denoising=False; scene.render.threads_mode='FIXED'; scene.render.threads=2
scene.render.resolution_x=600; scene.render.resolution_y=600; scene.render.resolution_percentage=100
scene.world.color=(0.035,0.045,0.055)
scene.view_settings.view_transform='AgX'
def aim(obj,target): obj.rotation_euler=(Vector(target)-obj.location).to_track_quat('-Z','Y').to_euler()
records=[]
bounds={}
def clear_scene():
 bpy.ops.object.select_all(action='SELECT'); bpy.ops.object.delete(use_global=False)
 for collection in [bpy.data.meshes,bpy.data.materials,bpy.data.images]:
  for data in list(collection):
   if data.users==0: collection.remove(data)
# Fixed union bounds per pair make changes visible without rescaling either side.
for pair,version,path in files:
 clear_scene()
 bpy.ops.import_scene.gltf(filepath=str(path))
 pts=[o.matrix_world@Vector(p) for o in scene.objects if o.type=='MESH' for p in o.bound_box]
 assert pts, f'No mesh in {path}'
 key=(pair['prop_id'],pair['quality'],pair['seed'])
 low=Vector(tuple(min(p[i] for p in pts) for i in range(3))); high=Vector(tuple(max(p[i] for p in pts) for i in range(3)))
 if key in bounds:
  old_low,old_high=bounds[key]
  low=Vector(tuple(min(low[i],old_low[i]) for i in range(3)))
  high=Vector(tuple(max(high[i],old_high[i]) for i in range(3)))
 bounds[key]=(low,high)
for pair,version,path in files:
 clear_scene()
 bpy.ops.import_scene.gltf(filepath=str(path))
 meshes=[o for o in scene.objects if o.type=='MESH']
 if not meshes: records.append({'file':path.name,'error':'no meshes'});continue
 pts=[o.matrix_world@Vector(p) for o in meshes for p in o.bound_box]
 low,high=bounds[(pair['prop_id'],pair['quality'],pair['seed'])]
 target=(low+high)/2; extent=max((high-low).length,0.3)
 bpy.ops.mesh.primitive_plane_add(size=extent*5,location=(target.x,target.y,low.z-extent*.005))
 plane=bpy.context.object; plane.name='QA_STUDIO_GROUND_NOT_EXPORTED'
 mat=bpy.data.materials.new('QA_ground');mat.diffuse_color=(.105,.135,.14,1);mat.use_nodes=True
 mat.node_tree.nodes.get('Principled BSDF').inputs['Base Color'].default_value=(.105,.135,.14,1)
 mat.node_tree.nodes.get('Principled BSDF').inputs['Roughness'].default_value=.9
 plane.data.materials.append(mat)
 bpy.ops.object.camera_add(location=target+Vector((.86,-1.3,.72))*extent)
 camera=bpy.context.object;camera.data.type='ORTHO';camera.data.ortho_scale=extent*1.18;aim(camera,target);scene.camera=camera
 for name,pos,power,size,color in [('Key',(1,-1.3,2.1),80,1.6,(1,.88,.72)),('Fill',(-1,-.3,.9),45,1.7,(.72,.86,1)),('Rim',(.1,1.4,1.7),90,1.1,(.85,1,.91))]:
  bpy.ops.object.light_add(type='AREA',location=target+Vector(pos)*extent)
  light=bpy.context.object;light.name=name;light.data.energy=power*extent*extent;light.data.shape='DISK';light.data.size=size*extent;light.data.color=color;aim(light,target)
 stem='%s_q%d_seed%d_%s' % (pair['prop_id'],pair['quality'],pair['seed'],version)
 scene.render.filepath=str(output/(stem+'.png'))
 bpy.ops.render.render(write_still=True)
 records.append({'file':str(path),'image':stem+'.png','version':version,'prop_id':pair['prop_id'],'quality':pair['quality'],'seed':pair['seed'],'mesh_objects':len(meshes),'bounds':[list(low),list(high)],'materials':len({m.name for o in meshes for m in o.data.materials if m})})
 # Release orphan mesh/image datablocks between assets to bound memory.
 for collection in [bpy.data.meshes,bpy.data.materials,bpy.data.images]:
  for data in list(collection):
   if data.users==0: collection.remove(data)
(output/'render_manifest.json').write_text(json.dumps({'engine':'Blender Cycles CPU; actual exported Godot GLBs','samples':24,'files':records},indent=2))
