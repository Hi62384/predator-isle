extends RefCounted
const Query=preload("res://character_lab/scripts/surface_query.gd")
## Mutable face-AABB grid: local refits instead of rebuilding a BVH every dab.
## Large triangles are checked separately, never dropped from picking.
const CELL=.04
var bins:Dictionary={}
var cells:Array=[]
var incident:Array=[]
var indices:PackedInt32Array
var large:Dictionary={}
var bounds:AABB
func initialize(arrays:Array)->void:
 var vertices:PackedVector3Array=arrays[Mesh.ARRAY_VERTEX];indices=arrays[Mesh.ARRAY_INDEX]
 bounds=AABB(vertices[0],Vector3.ZERO);bins.clear();cells.clear();incident.clear();large.clear()
 for i in vertices.size():incident.append([])
 for face in range(0,indices.size(),3):
  cells.append([])
  for corner in 3:incident[indices[face+corner]].append(face/3)
  _insert(face/3,vertices)
func _insert(face:int,vertices:PackedVector3Array)->void:
 var a=vertices[indices[face*3]];var box=AABB(a,Vector3.ZERO)
 for corner in range(1,3):box=box.expand(vertices[indices[face*3+corner]])
 box=box.grow(.00001);bounds=bounds.merge(box)
 var low=Vector3i((box.position/CELL).floor());var high=Vector3i((box.end/CELL).floor());var span=high-low+Vector3i.ONE
 if span.x*span.y*span.z>512:large[face]=true;return
 for x in range(low.x,high.x+1):
  for y in range(low.y,high.y+1):
   for z in range(low.z,high.z+1):
    var key=Vector3i(x,y,z)
    if not bins.has(key):bins[key]={}
    bins[key][face]=true;cells[face].append(key)
func update(vertices:PackedVector3Array,changed:Dictionary)->void:
 var faces={}
 for index in changed:
  for face in incident[index]:faces[int(face)]=true
 for face in faces:
  for key in cells[face]:
   bins[key].erase(face)
   if bins[key].is_empty():bins.erase(key)
  cells[face]=[];large.erase(face);_insert(face,vertices)
func _intersection(face:int,origin:Vector3,direction:Vector3,arrays:Array)->Dictionary:
 var v:PackedVector3Array=arrays[Mesh.ARRAY_VERTEX];var normals:PackedVector3Array=arrays[Mesh.ARRAY_NORMAL]
 var ia=indices[face*3];var ib=indices[face*3+1];var ic=indices[face*3+2];var a=v[ia];var b=v[ib];var c=v[ic]
 var hit=Query.ray_triangle(origin,direction,a,b,c)
 if hit==null:return {}
 var e0=b-a;var e1=c-a;var e2:Vector3=hit-a;var d00=e0.dot(e0);var d01=e0.dot(e1);var d11=e1.dot(e1);var denominator=d00*d11-d01*d01
 if absf(denominator)<1.e-16:return {}
 var u=(d11*e2.dot(e0)-d01*e2.dot(e1))/denominator;var w=(d00*e2.dot(e1)-d01*e2.dot(e0))/denominator
 return {'position':hit,'normal':(normals[ia]*(1.-u-w)+normals[ib]*u+normals[ic]*w).normalized(),'face_index':face,'distance':origin.distance_to(hit)}
func pick(origin:Vector3,direction:Vector3,arrays:Array)->Dictionary:
 var near=0.;var far=100.
 for axis in 3:
  if absf(direction[axis])<1.e-8:
   if origin[axis]<bounds.position[axis] or origin[axis]>bounds.end[axis]:return {}
  else:
   var a=(bounds.position[axis]-origin[axis])/direction[axis];var b=(bounds.end[axis]-origin[axis])/direction[axis];near=maxf(near,minf(a,b));far=minf(far,maxf(a,b))
 if far<near:return {}
 var result={};var best=INF;var checked={}
 for face in large:
  var hit=_intersection(face,origin,direction,arrays);checked[face]=true
  if not hit.is_empty() and float(hit.distance)<best:result=hit;best=hit.distance
 var point=origin+direction*(near+.000001);var cell=Vector3i((point/CELL).floor());var step=Vector3i.ZERO;var next=Vector3(INF,INF,INF);var delta=Vector3(INF,INF,INF)
 for axis in 3:
  if absf(direction[axis])<1.e-8:continue
  step[axis]=1 if direction[axis]>0. else -1
  next[axis]=((float(cell[axis])+(1. if step[axis]>0 else 0.))*CELL-origin[axis])/direction[axis];delta[axis]=CELL/absf(direction[axis])
 var time=near
 while time<=far+.00001 and time<=best:
  for face in bins.get(cell,{}):
   if checked.has(face):continue
   checked[face]=true;var hit=_intersection(face,origin,direction,arrays)
   if not hit.is_empty() and float(hit.distance)<best:result=hit;best=hit.distance
  var axis=0 if next.x<=next.y and next.x<=next.z else (1 if next.y<=next.z else 2)
  if not is_finite(next[axis]):break
  time=next[axis];cell[axis]+=step[axis];next[axis]+=delta[axis]
 return result
