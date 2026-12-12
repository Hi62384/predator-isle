extends RefCounted
## Shared physics-free surface BVH for conforming groom/painting/sculpt picking.
## Cache bounded by mesh RID; it is invalidated when the actual body mesh changes.
static var _cache:Dictionary={}
static var builds:=0
static func for_mesh(mesh:Mesh):
 var key=mesh.get_rid().get_id()
 if _cache.has(key):return _cache[key]
 var faces=PackedVector3Array()
 for surface in mesh.get_surface_count():
  var arrays=mesh.surface_get_arrays(surface);var v:PackedVector3Array=arrays[Mesh.ARRAY_VERTEX];var indices:PackedInt32Array=arrays[Mesh.ARRAY_INDEX]
  if indices.is_empty():faces.append_array(v)
  else:
   for index in indices:faces.append(v[index])
 var bvh=from_faces(faces)
 if bvh==null:return null
 if _cache.size()>=2:_cache.erase(_cache.keys()[0])
 _cache[key]=bvh;builds+=1
 return bvh
static func project(bvh,point:Vector3,outward:Vector3,reach:float=.035)->Dictionary:
 if bvh==null:return {}
 var hit=bvh.intersect_segment(point+outward*reach,point-outward*reach)
 if hit.is_empty():return hit
 if hit.normal.dot(outward)<0.:hit.normal=-hit.normal
 if hit.normal.dot(outward)<.25:return {}
 return hit
static func for_arrays(arrays:Array,revision:int):
 var key='full:'+str(revision)
 if _cache.has(key):return _cache[key]
 var faces=PackedVector3Array();var vertices:PackedVector3Array=arrays[Mesh.ARRAY_VERTEX]
 for index in arrays[Mesh.ARRAY_INDEX]:faces.append(vertices[index])
 var bvh=from_faces(faces)
 if bvh==null:return null
 if _cache.size()>=2:_cache.erase(_cache.keys()[0])
 _cache[key]=bvh;builds+=1;return bvh

class ConditionedSurface extends RefCounted:
 var tree:TriangleMesh
 func intersect_segment(from:Vector3,to:Vector3)->Dictionary:
  var hit=tree.intersect_segment(from*100.,to*100.)
  if not hit.is_empty():hit.position/=100.
  return hit
 func intersect_ray(from:Vector3,direction:Vector3)->Dictionary:
  var hit=tree.intersect_ray(from*100.,direction)
  if not hit.is_empty():hit.position/=100.
  return hit

static func from_faces(faces:PackedVector3Array):
 # Conditioning is private to picking; no rendered mesh, transform or export
 # changes units. Godot's absolute determinant epsilon drops millimetre faces.
 var scaled=faces.duplicate()
 for i in scaled.size():scaled[i]*=100.
 var tree=TriangleMesh.new()
 if not tree.create_from_faces(scaled):return null
 var query=ConditionedSurface.new();query.tree=tree;return query

static func ray_triangle(origin:Vector3,direction:Vector3,a:Vector3,b:Vector3,c:Vector3):
 var e1=b-a;var e2=c-a;var h=direction.cross(e2);var determinant=e1.dot(h)
 var scale=sqrt(e1.length_squared()*e2.length_squared()*direction.length_squared())
 if scale<=1.e-25 or absf(determinant)<=scale*1.e-7:return null
 var inverse=1./determinant;var relative=origin-a;var u=relative.dot(h)*inverse
 if u<-.000001 or u>1.000001:return null
 var q=relative.cross(e1);var v=direction.dot(q)*inverse
 if v<-.000001 or u+v>1.000001:return null
 var t=e2.dot(q)*inverse
 return origin+direction*t if t>1.e-8 else null
