class_name PredatorLabCharacterUnderwear
extends RefCounted
## Topology-anchored fitted briefs and optional bra. No separate body rig.
static var _templates:Dictionary={}
static var use_precompiled_templates:=true
static var _precompiled:Dictionary={}
static var _precompiled_checked:=false
const Wearables=preload("res://character_lab/scripts/wearables/wearables.gd")
static func needs_bra(config:Dictionary)->bool:
 if config.get("body_template","")=="Female":return true
 var choice=str(config.get("underwear",{}).get("coverage","Automatic"))
 if choice=="Underwear + bra":return true
 if choice=="Underwear only":return false
 if config.has("body_template"):return false # Explicit custom coverage, never an implicit gender threshold.
 var morphs:Dictionary=config.get("morphs",{})
 if float(morphs.get("body_feminine",0.0))>float(morphs.get("body_masculine",0.0)) and float(morphs.get("body_feminine",0.0))>0.1:return true
 for key in morphs:
  if "breast" in str(key) and float(morphs[key])>0.05:return true
 return false
static func build(character:Node3D,config:Dictionary)->Node3D:
 var info:Dictionary=character.get_meta("anatomy")
 var body:MeshInstance3D=info.body
 var cache_key=str(body.get_meta('anatomy_base_mesh').get_instance_id())+('bra' if needs_bra(config) else 'briefs')
 if _templates.has(cache_key):return _apply_template(character,config,_templates[cache_key],cache_key)
 if use_precompiled_templates:
  if not _precompiled_checked:
   _precompiled_checked=true
   if FileAccess.file_exists('res://character_lab/assets/anatomy/underwear_projection.bin'):
    var loaded=bytes_to_var(FileAccess.get_file_as_bytes('res://character_lab/assets/anatomy/underwear_projection.bin'))
    if loaded is Dictionary and loaded.get('surface_sha256','')==FileAccess.get_sha256('res://character_lab/assets/anatomy/muscle_surface.res'):_precompiled=loaded
  var coverage_key='bra' if needs_bra(config) else 'briefs'
  if _precompiled.has(coverage_key) and int(_precompiled.get('body_vertices',0))==info.arrays[Mesh.ARRAY_VERTEX].size():
   _templates[cache_key]=_precompiled[coverage_key]
   return _apply_template(character,config,_templates[cache_key],cache_key)
 var garment_templates=[]
 var arr:Array=info.arrays.duplicate()
 arr[Mesh.ARRAY_INDEX]=body.get_meta("full_indices")
 var reference:PackedVector3Array=body.get_meta("anatomy_base_mesh").surface_get_arrays(0)[Mesh.ARRAY_VERTEX]
 var h:float=body.get_meta("anatomy_base_mesh").get_aabb().size.y
 var floor_y:float=body.get_meta("anatomy_base_mesh").get_aabb().position.y
 var indices:PackedInt32Array=arr[Mesh.ARRAY_INDEX]
 var root=Node3D.new();root.name="FittedUnderwear";character.add_child(root)
 var mat=StandardMaterial3D.new();mat.albedo_color=Color(str(config.get("underwear",{}).get("color","#303743")));mat.roughness=0.91;mat.cull_mode=BaseMaterial3D.CULL_DISABLED
 mat.albedo_texture=load("res://character_lab/assets/appearance/fabric_detail.png")
 mat.normal_enabled=true;mat.normal_texture=load("res://character_lab/assets/appearance/fabric_normal.png");mat.normal_scale=0.18
 var hidden:Dictionary={}
 var regions=["briefs"]
 if needs_bra(config):regions.append("bra");regions.append("straps")
 for region in regions:
  var st=SurfaceTool.new();st.begin(Mesh.PRIMITIVE_TRIANGLES);var count=0;var projection_refs=[];var projection_weights=[]
  for i in range(0,indices.size(),3):
   var poly:Array=[];var complete=true;var torso_weight=0.0
   for j in 3:
    var vi:int=indices[i+j];var v:Dictionary=Wearables._vertex_data(arr,vi)
    v.refs={vi:1.0}
    v.q=Vector3(reference[vi].x/h,(reference[vi].y-floor_y)/h,reference[vi].z/h)
    v.t=0.0
    for k in 4:
     var bone_name=str(body.skin.get_bind_name(v.b[k]))
     if "spine" in bone_name or "breast" in bone_name:v.t+=v.w[k]
    poly.append(v)
    torso_weight+=v.t/3.0
    if region=="bra" and v.t<0.35:complete=false
    if not _inside(v.q,region):complete=false
   if complete:hidden[i]=true
   for plane in range(5 if region=="bra" else 4):poly=_clip(poly,region,plane)
   if poly.size()<3:continue
   for j in range(1,poly.size()-1):
    for v in [poly[0],poly[j],poly[j+1]]:
     Wearables._emit(st,v,v.p+v.n*0.0025);count+=1
     var vr=[];var vw=[]
     for ref in v.refs:vr.append(int(ref));vw.append(float(v.refs[ref]))
     projection_refs.append(vr);projection_weights.append(vw)
  if count>0:
   var mesh=st.commit();var title="Underwear" if region=="briefs" else "Bra"+region.capitalize()
   Wearables._add_mesh(root,body,mesh,title,mat)
   assert(mesh.surface_get_arrays(0)[Mesh.ARRAY_VERTEX].size()==projection_refs.size())
   garment_templates.append({'arrays':mesh.surface_get_arrays(0),'refs':projection_refs,'weights':projection_weights,'title':title})
 # Cull exactly enclosed original triangles, keeping partial boundary skin beneath cloth.
 var visible=PackedInt32Array()
 for i in range(0,indices.size(),3):
  if not hidden.has(i):visible.append_array(indices.slice(i,i+3))
 var body_arrays:Array=body.mesh.surface_get_arrays(0);body_arrays[Mesh.ARRAY_INDEX]=visible
 var shaped=ArrayMesh.new();shaped.blend_shape_mode=body.mesh.blend_shape_mode
 for i in body.mesh.get_blend_shape_count():shaped.add_blend_shape(body.mesh.get_blend_shape_name(i))
 shaped.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,body_arrays,body.mesh.surface_get_blend_shape_arrays(0));shaped.surface_set_material(0,body.mesh.surface_get_material(0));body.mesh=shaped
 _templates[cache_key]={"garments":garment_templates,"visible":visible}
 _remember_dependencies(root,_templates[cache_key],info)
 body.set_meta("underwear_visible_indices",visible);body.set_meta("underwear_active_coverage",cache_key)
 root.set_meta("coverage","underwear_and_bra" if needs_bra(config) else "underwear")
 return root
static func _plane(q:Vector3,region:String,plane:int)->float:
 if region=="briefs":
  match plane:
   0:return 0.57-q.y
   1:return q.y-(0.438+minf(absf(q.x)/0.10,1.0)*0.067)
   2:return 0.18-q.x
   3:return 0.18+q.x
 if region=="bra":
  match plane:
   0:return 0.785-q.y
   1:return q.y-0.685
   2:return 0.145-q.x
   3:return 0.145+q.x
 # Narrow shoulder straps follow actual front/back skin, connected across shoulders.
 match plane:
  0:return 0.873-q.y
  1:return q.y-0.775
  2:return 0.067-absf(q.x)
  3:return absf(q.x)-0.049
 return -1.0
static func _inside(q:Vector3,region:String)->bool:
 for plane in 4:
  if _plane(q,region,plane)<0:return false
 return true
static func _clip(poly:Array,region:String,plane:int)->Array:
 if poly.is_empty():return []
 var result:Array=[]
 for i in poly.size():
  var a:Dictionary=poly[i];var b:Dictionary=poly[(i+1)%poly.size()]
  var da:float=a.t-0.35 if plane==4 else _plane(a.q,region,plane);var db:float=b.t-0.35 if plane==4 else _plane(b.q,region,plane)
  if da>=0:result.append(a)
  if (da>=0)!=(db>=0):
   var t:float=da/(da-db);var blend:Dictionary={}
   for k in 4:
    blend[a.b[k]]=float(blend.get(a.b[k],0))+a.w[k]*(1-t)
    blend[b.b[k]]=float(blend.get(b.b[k],0))+b.w[k]*t
   var keys=blend.keys();keys.sort_custom(func(x,y):return blend[x]>blend[y])
   var bones=PackedInt32Array([0,0,0,0]);var weights=PackedFloat32Array([0,0,0,0]);var total=0.0
   for k in mini(4,keys.size()):bones[k]=keys[k];weights[k]=blend[keys[k]];total+=weights[k]
   for k in 4:weights[k]/=maxf(total,0.000001)
   var refs:Dictionary={}
   for ref in a.refs:refs[ref]=float(refs.get(ref,0.))+float(a.refs[ref])*(1.-t)
   for ref in b.refs:refs[ref]=float(refs.get(ref,0.))+float(b.refs[ref])*t
   result.append({"refs":refs,"p":a.p.lerp(b.p,t),"q":a.q.lerp(b.q,t),"t":lerpf(a.t,b.t,t),"n":a.n.lerp(b.n,t).normalized(),"uv":a.uv.lerp(b.uv,t),"b":bones,"w":weights})
 return result

static func _apply_template(character:Node3D,config:Dictionary,template:Dictionary,cache_key:String)->Node3D:
 var info:Dictionary=character.get_meta('anatomy');var body:MeshInstance3D=info.body
 var source:PackedVector3Array=info.arrays[Mesh.ARRAY_VERTEX];var source_normals:PackedVector3Array=info.arrays[Mesh.ARRAY_NORMAL]
 var root=Node3D.new();root.name='FittedUnderwear';character.add_child(root)
 var mat=StandardMaterial3D.new();mat.albedo_color=Color(str(config.get('underwear',{}).get('color','#303743')));mat.roughness=.91;mat.cull_mode=BaseMaterial3D.CULL_DISABLED
 mat.albedo_texture=load('res://character_lab/assets/appearance/fabric_detail.png');mat.normal_enabled=true;mat.normal_texture=load('res://character_lab/assets/appearance/fabric_normal.png');mat.normal_scale=.18
 for g in template.garments:
  var arrays:Array=g.arrays.duplicate();var vertices=PackedVector3Array();var normals=PackedVector3Array();vertices.resize(g.refs.size());normals.resize(g.refs.size())
  for i in g.refs.size():
   var p=Vector3.ZERO;var n=Vector3.ZERO
   for j in g.refs[i].size():p+=source[int(g.refs[i][j])]*float(g.weights[i][j]);n+=source_normals[int(g.refs[i][j])]*float(g.weights[i][j])
   n=n.normalized();vertices[i]=p+n*.0025;normals[i]=n
  arrays[Mesh.ARRAY_VERTEX]=vertices;arrays[Mesh.ARRAY_NORMAL]=normals
  var mesh=ArrayMesh.new();mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,arrays);Wearables._add_mesh(root,body,mesh,g.title,mat)
 if body.get_meta('underwear_active_coverage','')!=cache_key:
  var arrays=body.mesh.surface_get_arrays(0);arrays[Mesh.ARRAY_INDEX]=template.visible
  var mesh=ArrayMesh.new();mesh.blend_shape_mode=body.mesh.blend_shape_mode
  for i in body.mesh.get_blend_shape_count():mesh.add_blend_shape(body.mesh.get_blend_shape_name(i))
  mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,arrays,body.mesh.surface_get_blend_shape_arrays(0));mesh.surface_set_material(0,body.mesh.surface_get_material(0));body.mesh=mesh
 body.set_meta('underwear_visible_indices',template.visible);body.set_meta('underwear_active_coverage',cache_key)
 _remember_dependencies(root,template,info)
 root.set_meta('coverage','underwear_and_bra' if needs_bra(config) else 'underwear');root.set_meta('cached_projection',true)
 return root

static func _remember_dependencies(root:Node3D,template:Dictionary,info:Dictionary)->void:
 for g in template.garments:
  if not g.has('reverse'):
   var reverse={}
   for i in g.refs.size():
    for index in g.refs[i]:
     var vi=int(index)
     if not reverse.has(vi):reverse[vi]=[]
     reverse[vi].append(i)
   g.reverse=reverse
  var node=root.get_node_or_null(NodePath(str(g.title)))
  if node is MeshInstance3D:
   node.set_meta('underwear_projection_arrays',node.mesh.surface_get_arrays(0));node.set_meta('underwear_projection_bounds',node.mesh.get_aabb())
 if not template.has('dependencies'):
  var unique={}
  for g in template.garments:
   for refs in g.refs:
    for vi in refs:unique[int(vi)]=true
  template.dependencies=PackedInt32Array(unique.keys())
 root.set_meta('projection_template',template);root.set_meta('projection_dependencies',template.dependencies);root.set_meta('projection_positions',info.arrays[Mesh.ARRAY_VERTEX]);root.set_meta('projection_normals',info.arrays[Mesh.ARRAY_NORMAL])

static func refresh_changed(character:Node3D,config:Dictionary,changed:Dictionary,normal_changed:Dictionary)->void:
 # Coarse sculpt uses actual attachment IDs, never the current hit's location.
 # Pulled cloth may lie far outside its original hip/chest bounding box.
 var info:Dictionary=character.get_meta('anatomy');var root=character.get_node_or_null('FittedUnderwear')
 if root==null or not root.has_meta('projection_template'):
  refresh(character,config);return
 if info.body.has_meta('dense_underwear_display'):
  var owner:WeakRef=info.body.get_meta('dense_underwear_display')
  if owner.get_ref()!=null:return # The current dense display updates its own exact anchors.
 var template:Dictionary=root.get_meta('projection_template');var points:PackedVector3Array=info.arrays[Mesh.ARRAY_VERTEX];var normals:PackedVector3Array=info.arrays[Mesh.ARRAY_NORMAL];var D=load('res://character_lab/scripts/sculpt/dense_surface.gd')
 for g in template.garments:
  var node=root.get_node_or_null(NodePath(str(g.title)))
  if not node is MeshInstance3D:continue
  var selected={}
  for index in changed:
   for i in g.reverse.get(int(index),[]):selected[int(i)]=true
  for index in normal_changed:
   for i in g.reverse.get(int(index),[]):selected[int(i)]=true
  if selected.is_empty():continue
  var arrays:Array=node.get_meta('underwear_projection_arrays');var vertices:PackedVector3Array=arrays[Mesh.ARRAY_VERTEX];var out_normals:PackedVector3Array=arrays[Mesh.ARRAY_NORMAL];var bounds:AABB=node.get_meta('underwear_projection_bounds')
  for i in selected:
   var p=Vector3.ZERO;var n=Vector3.ZERO
   for j in g.refs[i].size():
    var index=int(g.refs[i][j]);var weight=float(g.weights[i][j]);p+=points[index]*weight;n+=normals[index]*weight
   n=n.normalized();vertices[i]=p+n*.0025;out_normals[i]=n;bounds=bounds.expand(vertices[i])
  arrays[Mesh.ARRAY_VERTEX]=vertices;arrays[Mesh.ARRAY_NORMAL]=out_normals;node.set_meta('underwear_projection_arrays',arrays);node.set_meta('underwear_projection_bounds',bounds)
  D.upload_positions(node.mesh,vertices,selected);D.upload_normals(node.mesh,out_normals,selected);D.invalidate_skin_cache(node);node.custom_aabb=bounds
 root.set_meta('projection_positions',points);root.set_meta('projection_normals',normals)

static func refresh(character:Node3D,config:Dictionary)->Node3D:
 var old=character.get_node_or_null('FittedUnderwear');var info:Dictionary=character.get_meta('anatomy')
 var coverage='underwear_and_bra' if needs_bra(config) else 'underwear'
 if old and old.get_meta('coverage','')==coverage and old.has_meta('projection_dependencies'):
  var before:PackedVector3Array=old.get_meta('projection_positions');var normals:PackedVector3Array=old.get_meta('projection_normals');var points:PackedVector3Array=info.arrays[Mesh.ARRAY_VERTEX];var after_normals:PackedVector3Array=info.arrays[Mesh.ARRAY_NORMAL]
  var unchanged=true
  for vi in old.get_meta('projection_dependencies'):
   if before[vi]!=points[vi] or normals[vi]!=after_normals[vi]:unchanged=false;break
  if unchanged:
   for child in old.get_children():
    if child is MeshInstance3D and child.material_override is StandardMaterial3D:child.material_override.albedo_color=Color(str(config.get('underwear',{}).get('color','#303743')))
   return old
 if old:old.free()
 var result=build(character,config)
 # Coverage changes can replace these nodes while the dense sculpt display
 # stays alive. Bind the new cloth to that same current fine skin immediately.
 if info.body.has_meta('dense_underwear_display'):
  var binding:WeakRef=info.body.get_meta('dense_underwear_display');var display=binding.get_ref()
  if display!=null:display.rebind_underwear()
 return result
