"""Opposite-angle geological validation, derived from the shared GLB renderer.
Run inside tools/run_guarded.py; no GUI/X socket required. This is not a Godot UI screenshot.
"""
import bpy, sys, math, json
from pathlib import Path
from mathutils import Vector
args=sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else []
source=Path(args[0]); output=Path(args[1]); output.mkdir(parents=True,exist_ok=True)
files=sorted(source.glob('*.glb'))
if len(args)>2: files=[p for p in files if p.stem in args[2].split(',')]
scene=bpy.context.scene
scene.render.engine='CYCLES'; scene.cycles.device='CPU'; scene.cycles.samples=24
scene.cycles.use_denoising=False; scene.render.threads_mode='FIXED'; scene.render.threads=2
scene.render.resolution_x=600; scene.render.resolution_y=600; scene.render.resolution_percentage=100
scene.world.color=(0.035,0.045,0.055)
scene.view_settings.view_transform='AgX'
def aim(obj,target): obj.rotation_euler=(Vector(target)-obj.location).to_track_quat('-Z','Y').to_euler()
records=[]
for path in files:
 bpy.ops.object.select_all(action='SELECT'); bpy.ops.object.delete(use_global=False)
 bpy.ops.import_scene.gltf(filepath=str(path))
 meshes=[o for o in scene.objects if o.type=='MESH']
 if not meshes: records.append({'file':path.name,'error':'no meshes'});continue
 pts=[o.matrix_world@Vector(p) for o in meshes for p in o.bound_box]
 low=Vector(tuple(min(p[i] for p in pts) for i in range(3))); high=Vector(tuple(max(p[i] for p in pts) for i in range(3)))
 target=(low+high)/2; extent=max((high-low).length,0.3)
 bpy.ops.mesh.primitive_plane_add(size=extent*5,location=(target.x,target.y,low.z-extent*.005))
 plane=bpy.context.object; plane.name='QA_STUDIO_GROUND_NOT_EXPORTED'
 mat=bpy.data.materials.new('QA_ground');mat.diffuse_color=(.105,.135,.14,1);mat.use_nodes=True
 mat.node_tree.nodes.get('Principled BSDF').inputs['Base Color'].default_value=(.105,.135,.14,1)
 mat.node_tree.nodes.get('Principled BSDF').inputs['Roughness'].default_value=.9
 plane.data.materials.append(mat)
 bpy.ops.object.camera_add(location=target+Vector((-1.1,0.85,.62))*extent)
 camera=bpy.context.object;camera.data.type='ORTHO';camera.data.ortho_scale=extent*1.18;aim(camera,target);scene.camera=camera
 for name,pos,power,size,color in [('Key',(1,-1.3,2.1),80,1.6,(1,.88,.72)),('Fill',(-1,-.3,.9),45,1.7,(.72,.86,1)),('Rim',(.1,1.4,1.7),90,1.1,(.85,1,.91))]:
  bpy.ops.object.light_add(type='AREA',location=target+Vector(pos)*extent)
  light=bpy.context.object;light.name=name;light.data.energy=power*extent*extent;light.data.shape='DISK';light.data.size=size*extent;light.data.color=color;aim(light,target)
 scene.render.filepath=str(output/(path.stem+'.png'))
 bpy.ops.render.render(write_still=True)
 records.append({'file':path.name,'image':path.stem+'.png','mesh_objects':len(meshes),'bounds':[list(low),list(high)],'materials':len({m.name for o in meshes for m in o.data.materials if m})})
 # Release orphan mesh/image datablocks between assets to bound memory.
 for collection in [bpy.data.meshes,bpy.data.materials,bpy.data.images]:
  for data in list(collection):
   if data.users==0: collection.remove(data)
(output/'render_manifest.json').write_text(json.dumps({'engine':'Blender Cycles CPU; actual exported Godot GLBs','samples':24,'files':records},indent=2))
