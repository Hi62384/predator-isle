"""Original exterior-only schema3 component modules; never overwrites older packs."""
from pathlib import Path
import bpy,bmesh,importlib.util,json,math,sys,hashlib
from mathutils import Vector
P=Path(__file__).resolve().parents[1];OUT=P/'assets/modules/devices';OUT.mkdir(parents=True,exist_ok=True)
spec=importlib.util.spec_from_file_location('original_equipment',P/'tools/build_equipment_assets.py');E=importlib.util.module_from_spec(spec);spec.loader.exec_module(E)
C={'__file__':str(P/'tools/build_crystal_assets.py'),'__name__':'device_crystal_helpers'}
exec(compile((P/'tools/build_crystal_assets.py').read_text().split('manifest=[]')[0],C['__file__'],'exec'),C)
rows=[('flashlight','flashlight',False),('headlamp','headlamp',False),('lantern','lantern',False),('floodlight','portable_floodlight',False),('defensive','high_intensity_defensive_lamp',True),('radio','radio',False),('motion_alarm','motion_alarm',False),('mineral_scanner','field_research_scanner',False),('crystal_detector','crystal_detector',True),('crystal_beacon','portable_crystal_beacon',True),('portable_research','crystal_research_apparatus',True)]
selection=set(sys.argv[sys.argv.index('--')+1:]) if '--' in sys.argv else set()
unknown=selection-{row[0] for row in rows}
if unknown:raise ValueError('Unknown selective profiles: '+str(unknown))
prior=json.loads((OUT/'manifest.json').read_text()) if (OUT/'manifest.json').exists() else []
non_target={p.name:hashlib.sha256(p.read_bytes()).hexdigest() for p in OUT.glob('*.glb') if selection and p.stem not in selection}
manifest=[entry for entry in prior if selection and entry['profile'] not in selection]
polish_spec=importlib.util.spec_from_file_location('device_polish',P/'tools/device_exterior_polish.py');polish=importlib.util.module_from_spec(polish_spec);polish_spec.loader.exec_module(polish)
def role(name,light):
 n=name.lower()
 if 'auxiliary' in n:return 'secondary_emitter'
 if any(k in n for k in ['speaker','crystalmodule','sample stage','measurement head','annular sensor','optical sensor','rear sensing','fresnel','lens facet']):return 'power' if light and 'crystal' in n else 'functional_module'
 if any(k in n for k in ['lens','diffuser','coated glass']):return 'lens' if light else 'functional_module'
 if any(k in n for k in ['led','emitter']):return 'emitter'
 if any(k in n for k in ['display','status','control','switch','button','dial','key','speaker','sound port']):return 'controls'
 if any(k in n for k in ['battery','power pod']):return 'power'
 if 'reflector' in n:return 'reflector'
 if 'auxiliary' in n:return 'secondary_emitter'
 if 'antenna' in n:return 'antenna'
 if any(k in n for k in ['headband','strap lug']):return 'head_strap'
 if any(k in n for k in ['tripod','stand column','folding foot','rubber foot','stabilizing leg','instrument mast']):return 'support'
 if 'connector' in n:return 'connectors'
 return 'housing'
for profile,original,is_crystal in rows:
 if selection and profile not in selection:continue
 lib=C['E'] if is_crystal else E
 (C['BUILDERS'][original] if is_crystal else E.BUILDERS[original])()
 root=lib.root;light=profile in ['flashlight','headlamp','lantern','floodlight','defensive']
 if profile=='flashlight':
  for o in list(root.children_recursive):
   if o.name in ['Reflector','LED lens','Bezel','Head shoulder']:bpy.data.objects.remove(o,do_unlink=True)
  # Closed annular housing: no solid cap occluding the optical recess.
  shell=[(.027,.167),(.027,.199),(.030,.201),(.030,.214),(.024,.214),(.023,.201),(.018,.194),(.018,.167)]
  sv=[];sf=[]
  for radius,z in shell:
   for i in range(40):a=i*math.tau/40;sv.append((radius*math.cos(a),radius*math.sin(a),z))
  for j in range(len(shell)):
   for i in range(40):sf.append((j*40+i,j*40+(i+1)%40,((j+1)%len(shell))*40+(i+1)%40,((j+1)%len(shell))*40+i))
  sm=bpy.data.meshes.new('Closed annular optical housing');sm.from_pydata(sv,[],sf);sm.update();so=bpy.data.objects.new('Hollow bezel housing',sm);bpy.context.collection.objects.link(so);bpy.context.view_layer.objects.active=so;bpy.ops.object.select_all(action='DESELECT');so.select_set(True);lib.finish(so,'Hollow bezel housing','Graphite anodized alloy')
  for face in so.data.polygons:face.use_smooth=True
  vertices=[];faces=[]
  for radius,z in [(.024,.215),(.021,.209),(.014,.201),(.005,.198)]:
   for i in range(40):a=i*math.tau/40;vertices.append((radius*math.cos(a),radius*math.sin(a),z))
  for ring in range(3):
   for i in range(40):faces.append((ring*40+i,ring*40+(i+1)%40,(ring+1)*40+(i+1)%40,(ring+1)*40+i))
  mesh=bpy.data.meshes.new('Actual concave optical bowl');mesh.from_pydata(vertices,[],faces);mesh.update();o=bpy.data.objects.new('Recessed reflector',mesh);bpy.context.collection.objects.link(o);bpy.context.view_layer.objects.active=o;bpy.ops.object.select_all(action='DESELECT');o.select_set(True);lib.finish(o,'Recessed reflector','Lamp reflector')
  for face in o.data.polygons:face.use_smooth=True
  lib.cyl('Seated LED emitter',(0,0,.199),.004,.002,'Warm LED',vertices=24,bevel=.0002)
  lib.cyl('Clear protective lens',(0,0,.216),.024,.0007,'Clear protective glass',vertices=40,bevel=.0001)
 polish.apply(profile,lib,root)
 if profile=='floodlight':lib.box('Lamp protective lens',(0,-.044,.47),(.212,.001,.142),'Clear protective glass',.001)
 objects=[x for x in root.children_recursive if x.type=='MESH']
 points=[o.matrix_world@Vector(v) for o in objects for v in o.bound_box]
 mn=Vector([min(v[i] for v in points) for i in range(3)]);mx=Vector([max(v[i] for v in points) for i in range(3)]);size=mx-mn
 # Physically seated rear power interface and capped connector, not floating markers.
 if not any(role(o.name,light)=='power' for o in objects):
  targets=[o for o in objects if role(o.name,light)=='housing' and any(k in o.name.lower() for k in ['body','housing','base','chassis','enclosure','instrument','plinth'])]
  targets=targets or [o for o in objects if 'grip control' in o.name.lower()]
  target=max(targets,key=lambda o:o.dimensions.x*o.dimensions.y*o.dimensions.z) if targets else objects[0]
  corners=[target.matrix_world@Vector(v) for v in target.bound_box];cy=max(v.y for v in corners);cx=sum(v.x for v in corners)/8;cz=sum(v.z for v in corners)/8
  w=min(.065,target.dimensions.x*.65);h=min(.085,target.dimensions.z*.65)
  battery=lib.box('Seated rear battery module',(cx,cy+.006,cz),(w,.018,h),'Charcoal rubber',.002);battery['contact_target']=target.name;battery['contact_point']=[cx,cz,-cy]
 # The cap is seated on a real casing/battery face, not the overall antenna/handle extent.
 targets=[o for o in root.children_recursive if o.type=='MESH' and role(o.name,light) in ['housing','power'] and any(k in o.name.lower() for k in ['body','housing','base','chassis','enclosure','battery','instrument'])]
 target=max(targets,key=lambda o:o.dimensions.x*o.dimensions.y*o.dimensions.z) if targets else objects[0]
 corners=[target.matrix_world@Vector(v) for v in target.bound_box];cy=max(v.y for v in corners);cx=sum(v.x for v in corners)/8;cz=sum(v.z for v in corners)/8
 cap=lib.cyl('Connector weather cap',(cx,cy+.002,cz),min(.008,target.dimensions.x*.07),.008,'Charcoal rubber','Y',20,.001);cap['contact_target']=target.name;cap['contact_point']=[cx,cz,-cy]
 if not any(role(o.name,light)=='controls' for o in objects):
  targets=[o for o in objects if role(o.name,light)=='housing' and any(k in o.name.lower() for k in ['housing','shell','crown','cap','chassis','base'])]
  target=max(targets,key=lambda o:o.dimensions.x*o.dimensions.y*o.dimensions.z) if targets else objects[0]
  corners=[target.matrix_world@Vector(v) for v in target.bound_box];x=min(v.x for v in corners);y=sum(v.y for v in corners)/8;z=sum(v.z for v in corners)/8
  control=lib.cyl('Seated side control selector',(x-.002,y,z),.007,.006,'Charcoal rubber','X',20,.001);control['contact_target']=target.name;control['contact_point']=[x,z,-y]
 if light and not any(role(o.name,light)=='emitter' for o in objects):
  # Emitter is a real seated external optical array surface, not a particle effect.
  candidates=[o for o in objects if role(o.name,light)=='lens']
  if candidates:
   lens=candidates[0];o=lens.copy();o.data=lens.data.copy();bpy.context.collection.objects.link(o);o.parent=root;o.name='Emitter seated backing';o.scale*=.90;o.location.y+=.0003;o.data.materials.clear();o.data.materials.append(lib.M['Warm LED'])
 groups={}
 for o in list(root.children_recursive):
  if o.type!='MESH':continue
  r=role(o.name,light);o['component_id']=r;o['device_role']=r;o['original_part_name']=o.name
  if r=='housing':o['material_selectable']=True
  groups.setdefault(r,[]).append(o.name)
  uv=o.data.uv_layers.active or o.data.uv_layers.new(name='Metric surface UV')
  for face in o.data.polygons:
   if o.get('preserve_surface_uv',False):continue
   axis=max(range(3),key=lambda i:abs(face.normal[i]))
   for loop_index in face.loop_indices:
    co=o.data.vertices[o.data.loops[loop_index].vertex_index].co
    uv.data[loop_index].uv=(co.y,co.z) if axis==0 else (co.x,co.z) if axis==1 else (co.x,co.y)
  o['uv_units']='metres'
  if any(token in o.name.lower() for token in ['tripod leg','stabilizing leg','folding foot','instrument mast','stand column','measurement bridge','carry bail','sensor shaft','flexible antenna']):
   for face in o.data.polygons:
    if len(face.vertices)==4:face.use_smooth=True
  # Normalize face winding and smooth cylindrical sides, keeping engineered flats.
  bm=bmesh.new();bm.from_mesh(o.data);bmesh.ops.recalc_face_normals(bm,faces=bm.faces);bm.to_mesh(o.data);bm.free()
 root['profile_id']=profile;root['original_authoring_source']=original;root['exterior_only']=True
 bpy.ops.object.select_all(action='DESELECT');root.select_set(True)
 for o in root.children_recursive:o.select_set(True)
 for material in bpy.data.materials:material.use_backface_culling=True
 path=OUT/(profile+'.glb');bpy.ops.export_scene.gltf(filepath=str(path),export_format='GLB',use_selection=True,export_extras=True,export_yup=True,export_apply=True)
 manifest.append({'profile':profile,'source':original,'path':'res://assets/modules/devices/'+profile+'.glb','roles':groups,'geometry':'actual unbatched meshes, not marker-only objects','visual_approval':False})
 for o in [root]+list(root.children_recursive):bpy.data.objects.remove(o,do_unlink=True)
for name,expected in non_target.items():
 assert hashlib.sha256((OUT/name).read_bytes()).hexdigest()==expected,'Non-target changed: '+name
(OUT/'manifest.json').write_text(json.dumps(manifest,indent=2)+'\n')
print('DEVICE_MODULES_COMPLETE',len(manifest))
