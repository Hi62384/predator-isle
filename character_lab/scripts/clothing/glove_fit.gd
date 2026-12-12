extends RefCounted
## A small bind-space envelope correction for the rig's relaxed finger curl.
## The source is the actual current skin and its triangle normals, not a padded
## glove or a pose-dependent mesh swap. Ordinary shared-skeleton skinning and
## exported weights remain authoritative. Only the retained hand support is read.
const K=preload('res://character_lab/scripts/sculpt/dense_detail_kernel.gd')
const Corridor=preload('res://character_lab/scripts/clothing/glove_corridor.gd')
static func extend_dependencies(layout:Dictionary)->bool:return Corridor.support(layout)
static func distance(requested:float,limit:float)->float:return Corridor.distance(requested,limit)

# Same ordered rest/bind identity used by prepare(). Canonical joint changes
# can alter this rig while every retained dense hand position stays unchanged.
static func current_rig_key(skin:Skin,skeleton:Skeleton3D)->int:
 if skin==null or skeleton==null:return 0
 var rest=[]
 for i in skeleton.get_bone_count():rest.append(skeleton.get_bone_rest(i))
 for i in skin.get_bind_count():rest.append(skin.get_bind_pose(i))
 return hash(rest)

static func _global_curl(index:int,skeleton:Skeleton3D,cache:Dictionary)->Transform3D:
 if cache.has(index):return cache[index]
 var local:Transform3D=skeleton.get_bone_rest(index);var name_=skeleton.get_bone_name(index)
 if name_.begins_with('finger'):
  var digit=int(name_.substr(6,1));var joint=int(name_.substr(8,1))
  var curl=(.10 if digit==1 else .19)+(.07 if joint==2 else 0.)
  local.basis=local.basis*Basis(Quaternion(Vector3.RIGHT,curl))
 var parent=skeleton.get_bone_parent(index)
 cache[index]=_global_curl(parent,skeleton,cache)*local if parent>=0 else local
 return cache[index]

static func _blend(arrays:Array,index:int,transforms:Array)->Transform3D:
 var x=Vector3.ZERO;var y=Vector3.ZERO;var z=Vector3.ZERO;var origin=Vector3.ZERO
 for j in 4:
  var weight=float(arrays[Mesh.ARRAY_WEIGHTS][index*4+j])
  if weight<=0.:continue
  var transform:Transform3D=transforms[int(arrays[Mesh.ARRAY_BONES][index*4+j])]
  x+=transform.basis.x*weight;y+=transform.basis.y*weight;z+=transform.basis.z*weight;origin+=transform.origin*weight
 return Transform3D(Basis(x,y,z),origin)

static func prepare(source:Array,skin:Skin,skeleton:Skeleton3D,layout:Dictionary,previous:Dictionary={},changed:Dictionary={},normal_changed:Dictionary={})->Dictionary:
 if skin==null or skeleton==null:return {}
 var started=Time.get_ticks_usec();K.initialize();var rig_key=current_rig_key(skin,skeleton);var initialize=previous.is_empty();var reset=initialize or int(previous.get('rig_key',0))!=rig_key;var result=previous
 if initialize:
  var roots={};var welds={}
  for component in layout.get('all_components',layout.components):
   for refs in component.refs:
    for index in refs:roots[int(index)]=true;welds[int(K.data.normal_vertex_map[int(index)])]=true
  var faces=PackedInt32Array();var face_index={};var weld_faces={}
  for weld in welds:
   var incident=PackedInt32Array()
   for face in K.incident[weld]:
    if not face_index.has(int(face)):face_index[int(face)]=faces.size();faces.append(int(face))
    incident.append(int(face_index[int(face)]))
   weld_faces[weld]=incident
  var points=PackedVector3Array();points.resize(source[Mesh.ARRAY_VERTEX].size());var normals=PackedVector3Array();normals.resize(points.size());var face_normals=PackedVector3Array();face_normals.resize(faces.size());var rigid_binds={}
  for index in layout.evaluation_dependencies:
   for j in 4:
    if float(source[Mesh.ARRAY_WEIGHTS][int(index)*4+j])==1.:
     var sole=true
     for k in 4:
      if k!=j and float(source[Mesh.ARRAY_WEIGHTS][int(index)*4+k])!=0.:sole=false;break
     if sole:rigid_binds[int(index)]=int(source[Mesh.ARRAY_BONES][int(index)*4+j])
     break
  result={'roots':roots,'welds':welds,'points':points,'normals':normals,'dependencies':layout.evaluation_dependencies,'normal_faces':faces,'normal_face_index':face_index,'weld_faces':weld_faces,'face_normals':face_normals,'rigid_binds':rigid_binds,'corridor_support':layout.get('corridor_support',{})}
 var structure_done=Time.get_ticks_usec()
 if reset:
  var transforms=[];var globals={}
  for i in skin.get_bind_count():
   var bone=skeleton.find_bone(skin.get_bind_name(i));transforms.append(_global_curl(bone,skeleton,globals)*skin.get_bind_pose(i) if bone>=0 else Transform3D.IDENTITY)
  var blends={}
  for index in result.dependencies:blends[int(index)]=transforms[int(result.rigid_binds[index])] if result.rigid_binds.has(index) else _blend(source,int(index),transforms)
  result.transforms=transforms;result.blends=blends;result.rig_key=rig_key
 var blends_done=Time.get_ticks_usec();var full=reset or (changed.is_empty() and normal_changed.is_empty());var points:PackedVector3Array=result.points;var normals:PackedVector3Array=result.normals;var affected={};var dirty_faces={}
 for index in result.dependencies if full else changed:
  if result.blends.has(int(index)):points[int(index)]=result.blends[int(index)]*source[Mesh.ARRAY_VERTEX][int(index)]
 var points_done=Time.get_ticks_usec()
 if full:
  affected=result.welds
  # Immutable ordered adjacency preserves original incident-face summation and
  # UV-weld scattering without per-full-update dictionaries/Variant lookups.
  # A different layout must use a fresh context (including this topology cache).
  if not result.has('packed_normal_topology'):
   var triangles=PackedInt32Array();var adjacency=PackedInt32Array();var spans=PackedInt32Array();var root_ids=PackedInt32Array();var root_spans=PackedInt32Array()
   for face in result.normal_faces:
    triangles.append(int(K.data.indices[face]));triangles.append(int(K.data.indices[face+1]));triangles.append(int(K.data.indices[face+2]))
   for weld in result.welds:
    spans.append(adjacency.size());adjacency.append_array(result.weld_faces[weld]);root_spans.append(root_ids.size())
    for index in K.duplicates[weld]:
     if result.roots.has(int(index)):root_ids.append(int(index))
   spans.append(adjacency.size());root_spans.append(root_ids.size())
   result.packed_normal_topology={'triangles':triangles,'adjacency':adjacency,'spans':spans,'roots':root_ids,'root_spans':root_spans}
  var topology:Dictionary=result.packed_normal_topology;var triangles:PackedInt32Array=topology.triangles;var adjacency:PackedInt32Array=topology.adjacency;var spans:PackedInt32Array=topology.spans;var root_ids:PackedInt32Array=topology.roots;var root_spans:PackedInt32Array=topology.root_spans
  var face_normals:PackedVector3Array=result.face_normals
  for fi in face_normals.size():
   var base=fi*3;var a=triangles[base];var b=triangles[base+1];var c=triangles[base+2];face_normals[fi]=(points[c]-points[a]).cross(points[b]-points[a])
  for wi in spans.size()-1:
   var normal=Vector3.ZERO
   for j in range(spans[wi],spans[wi+1]):normal+=face_normals[adjacency[j]]
   normal=normal.normalized()
   for j in range(root_spans[wi],root_spans[wi+1]):normals[root_ids[j]]=normal
  result.face_normals=face_normals
 else:
  for index in normal_changed:
   var weld=int(K.data.normal_vertex_map[int(index)])
   if result.welds.has(weld):affected[weld]=true
  for index in changed:
   for face in K.incident[int(K.data.normal_vertex_map[int(index)])]:
    if result.normal_face_index.has(int(face)):dirty_faces[int(result.normal_face_index[int(face)])]=true
    for corner in 3:
     var weld=int(K.data.normal_vertex_map[int(K.data.indices[face+corner])])
     if result.welds.has(weld):affected[weld]=true
  # Retain immutable topology across rest-rig changes and evaluate every posed
  # triangle's area normal once, not independently at each of its three corners.
  var face_normals:PackedVector3Array=result.face_normals
  for index in dirty_faces:
   var face=int(result.normal_faces[index]);var a=int(K.data.indices[face]);var b=int(K.data.indices[face+1]);var c=int(K.data.indices[face+2]);face_normals[index]=(points[c]-points[a]).cross(points[b]-points[a])
  for weld in affected:
   var normal=Vector3.ZERO
   for face_index in result.weld_faces[weld]:normal+=face_normals[face_index]
   normal=normal.normalized()
   for index in K.duplicates[weld]:
    if result.roots.has(int(index)):normals[int(index)]=normal
  result.face_normals=face_normals
 result.points=points;result.normals=normals;result.rig_changed=reset;result.prepare_stages={'structure_ms':(structure_done-started)/1000.,'blend_ms':(blends_done-structure_done)/1000.,'point_ms':(points_done-blends_done)/1000.,'normal_ms':(Time.get_ticks_usec()-points_done)/1000.,'reset_rig':reset,'initialized_topology':initialize}
 var corridor_start=Time.get_ticks_usec();Corridor.evaluate(result,source,changed,affected,full);result.prepare_stages.corridor_ms=(Time.get_ticks_usec()-corridor_start)/1000.
 return result

static func bind(component:Dictionary,context:Dictionary)->void:
 component.glove_fit=context
 if context.is_empty():return
 if int(component.get('glove_rig_key',-1))==int(context.rig_key):return
 if not component.has('glove_weight_groups'):
  # Exact immutable bone/weight tuples, not rounded weights or hash-only IDs.
  # Common rigid finger groups and UV duplicates share one inverse matrix.
  var groups={}
  for index in component.refs.size():
   var key=[]
   for j in 4:key.append(int(component.arrays[Mesh.ARRAY_BONES][index*4+j]));key.append(float(component.arrays[Mesh.ARRAY_WEIGHTS][index*4+j]))
   if not groups.has(key):groups[key]=[]
   groups[key].append(index)
  component.glove_weight_groups=groups.values()
 var inverses:Array=component.get('glove_inverse',[]);inverses.resize(component.refs.size())
 for group in component.glove_weight_groups:
  var transform=_blend(component.arrays,int(group[0]),context.transforms);var inverse=transform.affine_inverse() if absf(transform.basis.determinant())>.01 else Transform3D.IDENTITY
  for index in group:inverses[index]=inverse
 component.glove_inverse=inverses;component.glove_rig_key=context.rig_key

static func point(component:Dictionary,index:int,rest_root:Vector3,uncorrected:Vector3)->Vector3:
 var context:Dictionary=component.get('glove_fit',{})
 if context.is_empty():return uncorrected
 var root=Vector3.ZERO;var normal=Vector3.ZERO
 for j in 3:
  var ref=int(component.refs[index][j]);var weight=float(component.weights[index][j]);root+=context.points[ref]*weight;normal+=context.normals[ref]*weight
 if normal.length_squared()<.1:return uncorrected
 var limit=INF;var limits:PackedFloat64Array=context.get('corridor_limits',PackedFloat64Array())
 if not limits.is_empty():
  for j in 3:
   if float(component.weights[index][j])>0.:limit=minf(limit,limits[int(component.refs[index][j])])
 return component.glove_inverse[index]*(root+normal.normalized()*distance(uncorrected.distance_to(rest_root),limit))
