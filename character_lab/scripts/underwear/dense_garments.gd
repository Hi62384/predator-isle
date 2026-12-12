extends RefCounted
## Indexed shells on actual dense skin triangles, not offsets on a coarse cage.
## The authored attachment coordinates remain fixed while the skin deforms.
const CLEARANCE:=.0025
static var projection:Dictionary={}
static var checked:=false
static var layouts:Dictionary={}

static func _load()->bool:
 if checked:return not projection.is_empty()
 checked=true
 var path='res://character_lab/assets/anatomy/dense_garment_projection.json'
 if not FileAccess.file_exists(path):return false
 var data=JSON.parse_string(FileAccess.get_file_as_string(path))
 if not data is Dictionary:return false
 if data.get('surface_sha256','')!=FileAccess.get_sha256('res://character_lab/assets/anatomy/muscle_surface.res') or data.get('dense_sha256','')!=FileAccess.get_sha256('res://character_lab/assets/anatomy/dense_stencils.json'):
  push_warning('Dense garment projection is stale; recompile its authored attachment data.');return false
 projection=data;return true

static func _layout(title:String,display)->Dictionary:
 if not _load() or not projection.garments.has(title):return {}
 if int(projection.dense_vertices)!=display.arrays[Mesh.ARRAY_VERTEX].size():return {}
 var key=str(display.source.get_meta('anatomy_base_mesh').get_instance_id())+':'+title
 if layouts.has(key):return layouts[key]
 var authored:Dictionary=projection.garments[title];var refs:Array=authored.refs;var weights:Array=authored.weights
 var source:Array=display.arrays;var uv=PackedVector2Array();var bones=PackedInt32Array();var skin_weights=PackedFloat32Array();var reverse={}
 for i in refs.size():
  var tex=Vector2.ZERO;var totals={}
  for j in refs[i].size():
   var index=int(refs[i][j]);var weight=float(weights[i][j]);tex+=source[Mesh.ARRAY_TEX_UV][index]*weight
   if not reverse.has(index):reverse[index]=[]
   reverse[index].append(i)
   for k in 4:
    var bone=int(source[Mesh.ARRAY_BONES][index*4+k]);totals[bone]=float(totals.get(bone,0.))+float(source[Mesh.ARRAY_WEIGHTS][index*4+k])*weight
  uv.append(tex)
  var keys=totals.keys();keys.sort_custom(func(a,b):return totals[a]>totals[b]);var total=0.
  for j in mini(4,keys.size()):total+=float(totals[keys[j]])
  for j in 4:
   bones.append(int(keys[j]) if j<keys.size() else 0);skin_weights.append(float(totals[keys[j]])/maxf(total,.000001) if j<keys.size() else 0.)
 var arrays=[];arrays.resize(Mesh.ARRAY_MAX);arrays[Mesh.ARRAY_TEX_UV]=uv;arrays[Mesh.ARRAY_BONES]=bones;arrays[Mesh.ARRAY_WEIGHTS]=skin_weights;arrays[Mesh.ARRAY_INDEX]=PackedInt32Array(authored.indices)
 # Low-quality rendering may omit a neighboring dense edge point. Keep the
 # actual incident triangles available to reconstruct cloth-anchor normals.
 var K=load('res://character_lab/scripts/sculpt/dense_detail_kernel.gd');K.initialize();var evaluation={};var welded={}
 for index in reverse:
  evaluation[int(index)]=true;welded[int(K.data.normal_vertex_map[int(index)])]=true
 for w in welded:
  for face in K.incident[w]:
   for corner in 3:evaluation[int(K.data.indices[face+corner])]=true
 var layout={'arrays':arrays,'refs':refs,'weights':weights,'reverse':reverse,'dependencies':PackedInt32Array(reverse.keys()),'evaluation_dependencies':PackedInt32Array(evaluation.keys())}
 layouts[key]=layout;return layout

static func attach(target:MeshInstance3D,title:String,display)->Dictionary:
 var layout=_layout(title,display)
 if layout.is_empty():return {}
 var arrays:Array=layout.arrays.duplicate();var points=PackedVector3Array();var normals=PackedVector3Array();points.resize(layout.refs.size());normals.resize(layout.refs.size())
 arrays[Mesh.ARRAY_VERTEX]=points;arrays[Mesh.ARRAY_NORMAL]=normals
 var item={'node':target,'original':target.mesh,'original_aabb':target.custom_aabb,'arrays':arrays,'refs':layout.refs,'weights':layout.weights,'reverse':layout.reverse,'dependencies':layout.dependencies,'evaluation_dependencies':layout.evaluation_dependencies,'bounds':AABB()}
 _evaluate(item,display,{})
 var mesh=ArrayMesh.new();mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,item.arrays,[],{},Mesh.ARRAY_FLAG_USE_DYNAMIC_UPDATE);target.mesh=mesh;target.custom_aabb=item.bounds
 return item

static func _evaluate(item:Dictionary,display,selected:Dictionary)->Dictionary:
 var all=selected.is_empty();var points:PackedVector3Array=item.arrays[Mesh.ARRAY_VERTEX];var normals:PackedVector3Array=item.arrays[Mesh.ARRAY_NORMAL]
 var source:PackedVector3Array=display.arrays[Mesh.ARRAY_VERTEX];var skin_normals:PackedVector3Array=display.arrays[Mesh.ARRAY_NORMAL]
 var indices=range(item.refs.size()) if all else selected.keys()
 var touched={};var bounds:AABB=item.bounds;var first=all
 for i in indices:
  var p=Vector3.ZERO;var n=Vector3.ZERO
  for j in item.refs[i].size():
   var ref=int(item.refs[i][j]);var weight=float(item.weights[i][j]);p+=source[ref]*weight;n+=skin_normals[ref]*weight
  n=n.normalized();p+=n*CLEARANCE;points[i]=p;normals[i]=n;touched[int(i)]=true
  if first:bounds=AABB(p,Vector3.ZERO);first=false
  else:bounds=bounds.expand(p)
 item.arrays[Mesh.ARRAY_VERTEX]=points;item.arrays[Mesh.ARRAY_NORMAL]=normals;item.bounds=bounds
 return touched

static func update(item:Dictionary,display,changed:Dictionary={},normal_changed:Dictionary={})->void:
 if not is_instance_valid(item.node):return
 var selected={};var full=changed.is_empty() and normal_changed.is_empty()
 if not full:
  for index in changed:
   for vi in item.reverse.get(int(index),[]):selected[int(vi)]=true
  for index in normal_changed:
   for vi in item.reverse.get(int(index),[]):selected[int(vi)]=true
  if selected.is_empty():return
 var touched=_evaluate(item,display,selected);var D=load('res://character_lab/scripts/sculpt/dense_surface.gd')
 D.upload_positions(item.node.mesh,item.arrays[Mesh.ARRAY_VERTEX],touched);D.upload_normals(item.node.mesh,item.arrays[Mesh.ARRAY_NORMAL],touched);D.invalidate_skin_cache(item.node)
 # Dynamic vertex uploads do not recompute ArrayMesh bounds. Keep pulled cloth
 # visible without scanning the whole garment after each local brush sample.
 item.node.custom_aabb=item.bounds
