extends RefCounted
const Query=preload("res://character_lab/scripts/surface_query.gd")
## Rest-space spatial bins with conservative displacement padding. No per-stroke BVH rebuild.
const CELL=.04
var bins={}
var vertex_cells={}
var bounds:AABB
var display_indices:=PackedInt32Array()
var display_incident:Dictionary={}
var K=preload('res://character_lab/scripts/sculpt/dense_detail_kernel.gd')
func initialize(vertices:PackedVector3Array,selected:PackedInt32Array=PackedInt32Array())->void:
 bins.clear();vertex_cells.clear()
 K.initialize();bounds=AABB(vertices[0],Vector3.ZERO);var selected_welds={}
 for index in selected:selected_welds[int(K.data.normal_vertex_map[index])]=true
 for w in (selected_welds.keys() if not selected.is_empty() else range(K.representatives.size())):
  var p=vertices[K.representatives[w]];bounds=bounds.expand(p);var key=Vector3i((p/CELL).floor())
  if not bins.has(key):bins[key]=[]
  bins[key].append(w);vertex_cells[w]=key
 bounds=bounds.grow(.025)
func update(vertices:PackedVector3Array,changed:Dictionary)->void:
 for w in changed:
  var p=vertices[K.representatives[int(w)]];var key=Vector3i((p/CELL).floor());var old=vertex_cells.get(w,key)
  bounds=bounds.expand(p+Vector3.ONE*.005).expand(p-Vector3.ONE*.005)
  if old==key:continue
  if bins.has(old):bins[old].erase(w)
  if not bins.has(key):bins[key]=[]
  bins[key].append(w);vertex_cells[w]=key
func nearby(point:Vector3,radius:float)->Dictionary:
 var out={};var low=Vector3i(((point-Vector3.ONE*(radius+.025))/CELL).floor());var high=Vector3i(((point+Vector3.ONE*(radius+.025))/CELL).floor())
 for x in range(low.x,high.x+1):
  for y in range(low.y,high.y+1):
   for z in range(low.z,high.z+1):
    for w in bins.get(Vector3i(x,y,z),[]):out[w]=true
 return out
func set_topology(indices:PackedInt32Array)->void:
 display_indices=indices;display_incident={}
 for face in range(0,indices.size(),3):
  for corner in 3:
   var w=int(K.data.normal_vertex_map[indices[face+corner]])
   if not display_incident.has(w):display_incident[w]=[]
   display_incident[w].append(face)
func pick(origin:Vector3,direction:Vector3,arrays:Array)->Dictionary:
 var near=0.;var far=100.
 for axis in 3:
  if absf(direction[axis])<.000001:
   if origin[axis]<bounds.position[axis] or origin[axis]>bounds.end[axis]:return {}
  else:
   var a=(bounds.position[axis]-origin[axis])/direction[axis];var b=(bounds.end[axis]-origin[axis])/direction[axis];near=maxf(near,minf(a,b));far=minf(far,maxf(a,b))
 if far<near:return {}
 var checked={};var best=INF;var result={};var vertices:PackedVector3Array=arrays[Mesh.ARRAY_VERTEX];var normals:PackedVector3Array=arrays[Mesh.ARRAY_NORMAL];var t=near
 while t<=far+.02 and t<best+.08:
  var selected=nearby(origin+direction*t,.025)
  for w in selected:
   for face in display_incident.get(w,[]) if not display_indices.is_empty() else K.incident[w]:
    if checked.has(face):continue
    checked[face]=true;var index_buffer=display_indices if not display_indices.is_empty() else K.data.indices
    var ia=int(index_buffer[face]);var ib=int(index_buffer[face+1]);var ic=int(index_buffer[face+2]);var a=vertices[ia];var b=vertices[ib];var c=vertices[ic];var hit=Query.ray_triangle(origin,direction,a,b,c)
    if hit==null:continue
    var distance_=origin.distance_to(hit)
    if distance_>=best:continue
    best=distance_;var e0=b-a;var e1=c-a;var e2=hit-a;var d00=e0.dot(e0);var d01=e0.dot(e1);var d11=e1.dot(e1);var den=maxf(d00*d11-d01*d01,.000000000001);var v=(d11*e2.dot(e0)-d01*e2.dot(e1))/den;var z=(d00*e2.dot(e1)-d01*e2.dot(e0))/den;var n=(normals[ia]*(1.-v-z)+normals[ib]*v+normals[ic]*z).normalized()
    result={'position':hit,'normal':n,'face_index':face/3}
  t+=CELL
 return result
