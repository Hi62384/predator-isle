extends RefCounted
## Padding compresses only between actual opposing finger surfaces. Full fit
## range remains available on palm/back/cuff. No body motion or hidden geometry.
const K=preload('res://character_lab/scripts/sculpt/dense_detail_kernel.gd')
static var data={}
static var checked=false
static var rows={}
static var faces:Array=[]

static func initialize()->bool:
 if checked:return not data.is_empty()
 checked=true
 var path='res://character_lab/assets/clothing/fit/glove_corridors.json'
 if not FileAccess.file_exists(path):return false
 var loaded=JSON.parse_string(FileAccess.get_file_as_string(path))
 if not loaded is Dictionary or loaded.get('dense_surface_sha256','')!=FileAccess.get_sha256('res://character_lab/assets/anatomy/dense_sculpt_surface.json') or loaded.get('dense_stencils_sha256','')!=FileAccess.get_sha256('res://character_lab/assets/anatomy/dense_stencils.json'):return false
 data=loaded
 for row in data.rows:rows[int(row[0])]=PackedInt32Array(row[1])
 for face in data.faces:faces.append(Vector3i(int(face[0]),int(face[1]),int(face[2])))
 return true

static func support(layout:Dictionary)->bool:
 if not initialize():push_error('Glove corridor authoring is missing or stale.');return false
 K.initialize();var active={};var maxima={};var needed={};var reverse={};var face_reverse={};var root_welds={}
 for component in layout.components:
  for i in component.refs.size():
   var coeff:Vector3=component.coefficients[i];var maximum=absf(component.offsets[i].z)+.003+coeff.x*.0015+coeff.y*.007
   for j in 3:
    var root=int(component.refs[i][j])
    if float(component.weights[i][j])<=0. or not rows.has(root):continue
    active[root]=rows[root];maxima[root]=maxf(float(maxima.get(root,0.)),maximum)
 for root in active:
  var weld=int(K.data.normal_vertex_map[root])
  if not root_welds.has(weld):root_welds[weld]=[]
  root_welds[weld].append(root)
  for face in active[root]:
   needed[face]=true;var ids:Vector3i=faces[face]
   for index in [ids.x,ids.y,ids.z]:
    layout.evaluation_dependencies[index]=true
    if not reverse.has(index):reverse[index]={};face_reverse[index]={}
    reverse[index][root]=true;face_reverse[index][face]=true
 layout.corridor_support={'rows':active,'maxima':maxima,'faces':needed,'reverse':reverse,'face_reverse':face_reverse,'root_welds':root_welds}
 return true

static func _field(points:PackedVector3Array,dirty:Dictionary,previous:Dictionary)->Dictionary:
 var result=previous
 if result.is_empty():
  for key in ['a','e1','e2','center']:var values=PackedVector3Array();values.resize(faces.size());result[key]=values
  var radii=PackedFloat64Array();radii.resize(faces.size());result.radius=radii
 var aa:PackedVector3Array=result.a;var ee:PackedVector3Array=result.e1;var ff:PackedVector3Array=result.e2;var cc:PackedVector3Array=result.center;var rr:PackedFloat64Array=result.radius
 for face in dirty:
  var ids:Vector3i=faces[face];var a=points[ids.x];var b=points[ids.y];var c=points[ids.z];var center=(a+b+c)/3.;aa[face]=a;ee[face]=b-a;ff[face]=c-a;cc[face]=center;rr[face]=maxf(a.distance_to(center),maxf(b.distance_to(center),c.distance_to(center)))
 result.a=aa;result.e1=ee;result.e2=ff;result.center=cc;result.radius=rr;return result

static func _ray(origin:Vector3,direction:Vector3,candidates:PackedInt32Array,field:Dictionary,maximum:float)->float:
 var nearest=INF;var reach=maximum*direction.length();var aa:PackedVector3Array=field.a;var ee:PackedVector3Array=field.e1;var ff:PackedVector3Array=field.e2;var cc:PackedVector3Array=field.center;var rr:PackedFloat64Array=field.radius
 for face in candidates:
  if origin.distance_squared_to(cc[face])>pow(reach+rr[face],2.):continue
  var e1=ee[face];var e2=ff[face];var h=direction.cross(e2);var determinant=e1.dot(h)
  # Authored outward normal is e2 x e1. Only an entering opposing surface
  # constrains padding; an exit/back-facing plane cannot create a false cap.
  if determinant>=-1.e-13:continue
  var inverse=1./determinant;var s=origin-aa[face];var u=s.dot(h)*inverse
  if u<-.000001 or u>1.000001:continue
  var q=s.cross(e1);var v=direction.dot(q)*inverse
  if v<-.000001 or u+v>1.000001:continue
  var distance=e2.dot(q)*inverse
  if distance>.00001 and distance<maximum:nearest=minf(nearest,distance)
 return nearest

static func evaluate(context:Dictionary,source:Array,changed:Dictionary,affected_welds:Dictionary,full:bool)->void:
 var support:Dictionary=context.get('corridor_support',{});context.corridor_changed={}
 if support.is_empty():return
 var limits:PackedFloat64Array=context.get('corridor_limits',PackedFloat64Array());var dirty={};var dirty_faces={}
 if limits.size()!=source[Mesh.ARRAY_VERTEX].size():limits.resize(source[Mesh.ARRAY_VERTEX].size());limits.fill(INF);full=true
 if full:dirty=support.rows;dirty_faces=support.faces
 else:
  for index in changed:
   for root in support.reverse.get(int(index),{}):dirty[root]=true
   for face in support.face_reverse.get(int(index),{}):dirty_faces[face]=true
  for weld in affected_welds:
   for root in support.root_welds.get(weld,[]):dirty[root]=true
 if dirty.is_empty():return
 context.corridor_neutral=_field(source[Mesh.ARRAY_VERTEX],dirty_faces,context.get('corridor_neutral',{}));context.corridor_relaxed=_field(context.points,dirty_faces,context.get('corridor_relaxed',{}))
 if context.get('corridor_rig_key',-1)!=context.rig_key:
  var inverses={}
  for root in support.rows:
   var blend:Transform3D=context.blends[root];inverses[root]=blend.affine_inverse() if absf(blend.basis.determinant())>.01 else Transform3D.IDENTITY
  context.corridor_inverses=inverses;context.corridor_rig_key=context.rig_key
 # Immutable row identities do not assume shared UV/weld roots have equal
 # live rays. The memo is invocation-local: updated opposing faces cannot
 # leave a stale cached result across edits, rig changes or partial updates.
 if not context.has('corridor_query_ids'):
  var distinct={};var identities={}
  for root in support.rows:
   var row:PackedInt32Array=support.rows[root]
   if not distinct.has(row):distinct[row]=distinct.size()
   identities[root]=int(distinct[row])
  context.corridor_query_ids=identities
 var memo={};var queried=0;var reused=0
 var changed_roots={};var points:PackedVector3Array=context.points;var normals:PackedVector3Array=context.normals
 for root in dirty:
  var normal=normals[root].normalized();var inverse:Transform3D=context.corridor_inverses[root];var maximum=float(support.maxima[root])/(.45*.65);var candidates:PackedInt32Array=support.rows[root]
  var neutral_origin=inverse*points[root];var neutral_direction=inverse.basis*normal
  var key=[int(context.corridor_query_ids[root]),maximum,neutral_origin,neutral_direction,points[root],normal];var limit:float
  if memo.has(key):limit=float(memo[key]);reused+=1
  else:
   var neutral=_ray(neutral_origin,neutral_direction,candidates,context.corridor_neutral,maximum);var relaxed=_ray(points[root],normal,candidates,context.corridor_relaxed,maximum);limit=minf(neutral,relaxed)*.45;memo[key]=limit;queried+=1
  if limits[root]!=limit:limits[root]=limit;changed_roots[root]=true
 context.corridor_limits=limits;context.corridor_changed=changed_roots;context.corridor_memo_counts={'queries':queried,'reused':reused}

static func distance(requested:float,limit:float)->float:
 if not is_finite(limit) or requested<=limit*.65:return requested
 # C1 soft knee: same slope at first contact, smoothly compress toward an
 # allotted45% of the actual gap instead of clipping a whole slider's range.
 var knee=limit*.65;var span=maxf(limit*.35,1.e-9)
 return knee+span*(1.-exp(-(requested-knee)/span))
