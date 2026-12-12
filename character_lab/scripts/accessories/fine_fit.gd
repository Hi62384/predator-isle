extends RefCounted
## One real dense-surface triangle per root, authored once in the worker.
## Runtime attachments only evaluate that triangle's barycentric displacement.
## The neutral baseline remains explicit; current-fitted constructors rebase it.
static func _closest_barycentric(p:Vector3,a:Vector3,b:Vector3,c:Vector3)->Vector3:
 var ab=b-a;var ac=c-a;var ap=p-a;var d1=ab.dot(ap);var d2=ac.dot(ap)
 if d1<=0. and d2<=0.:return Vector3(1,0,0)
 var bp=p-b;var d3=ab.dot(bp);var d4=ac.dot(bp)
 if d3>=0. and d4<=d3:return Vector3(0,1,0)
 var vc=d1*d4-d3*d2
 if vc<=0. and d1>=0. and d3<=0.:
  var v=d1/maxf(d1-d3,1.e-20);return Vector3(1.-v,v,0)
 var cp=p-c;var d5=ab.dot(cp);var d6=ac.dot(cp)
 if d6>=0. and d5<=d6:return Vector3(0,0,1)
 var vb=d5*d2-d1*d6
 if vb<=0. and d2>=0. and d6<=0.:
  var w=d2/maxf(d2-d6,1.e-20);return Vector3(1.-w,0,w)
 var va=d3*d6-d5*d4
 if va<=0. and d4-d3>=0. and d5-d6>=0.:
  var w=(d4-d3)/maxf(d4-d3+d5-d6,1.e-20);return Vector3(0,1.-w,w)
 var inverse=1./maxf(va+vb+vc,1.e-20);var v=vb*inverse;var w=vc*inverse
 return Vector3(1.-v-w,v,w)
static func _binding(point:Vector3,normal:Vector3,snapshot:Dictionary,bins:Dictionary)->Dictionary:
 var fine:PackedVector3Array=snapshot.base;var normals:PackedVector3Array=snapshot.normals;var center=Vector3i((point/.012).floor());var nearest=[]
 # Candidate vertices only identify nearby incident triangles. They are never
 # themselves blended as an unrelated nearest-three point cloud.
 for x in range(center.x-2,center.x+3):
  for y in range(center.y-2,center.y+3):
   for z in range(center.z-2,center.z+3):
    for index in bins.get(Vector3i(x,y,z),[]):
     var distance_=fine[index].distance_squared_to(point)
     if distance_>.0009 or (normal.length_squared()>.1 and normals[index].dot(normal)<.1):continue
     if nearest.size()<12:nearest.append(Vector2(distance_,index));nearest.sort_custom(func(a,b):return a.x<b.x)
     elif distance_<nearest[-1].x:nearest[-1]=Vector2(distance_,index);nearest.sort_custom(func(a,b):return a.x<b.x)
 var faces={};var vertex_map=snapshot.vertex_map;var incident:Array=snapshot.incident;var indices:PackedInt32Array=snapshot.indices
 for pair in nearest:
  for face in incident[int(vertex_map[int(pair.y)])]:faces[int(face)]=true
 var best=.0009;var result={'refs':PackedInt32Array(),'weights':PackedFloat32Array(),'triangle':-1}
 for face in faces:
  var ids=PackedInt32Array([indices[face],indices[face+1],indices[face+2]]);var a=fine[ids[0]];var b=fine[ids[1]];var c=fine[ids[2]]
  if (b-a).cross(c-a).length_squared()<1.e-20:continue
  var weights=_closest_barycentric(point,a,b,c);weights=Vector3(maxf(0.,weights.x),maxf(0.,weights.y),maxf(0.,weights.z));weights/=maxf(weights.x+weights.y+weights.z,1.e-20);var n=normals[ids[0]]*weights.x+normals[ids[1]]*weights.y+normals[ids[2]]*weights.z
  # A nearby opposite-facing lip/finger/back surface is not a valid root.
  if normal.length_squared()>.1 and n.normalized().dot(normal)<.1:continue
  var closest=a*weights.x+b*weights.y+c*weights.z;var distance_=point.distance_squared_to(closest)
  if distance_>=best:continue
  best=distance_;result={'refs':ids,'weights':PackedFloat32Array([weights.x,weights.y,weights.z]),'triangle':int(face/3)}
 return result
static func prepare(base:Array,roots:PackedVector3Array,snapshot:Dictionary,root_normals:PackedVector3Array=PackedVector3Array(),authored:Array=[])->Dictionary:
 if snapshot.is_empty():return {}
 var fine:PackedVector3Array=snapshot.base;var current:PackedVector3Array=snapshot.current;var bins:Dictionary=snapshot.get('bins',{})
 if bins.is_empty():
  for index in snapshot.representatives:
   var key=Vector3i((fine[index]/.012).floor())
   if not bins.has(key):bins[key]=[]
   bins[key].append(index)
  snapshot.bins=bins
 var refs=[];var weights=[];var triangles=PackedInt32Array();var cache:Dictionary=snapshot.get('root_cache',{});snapshot.root_cache=cache;var points:PackedVector3Array=base[Mesh.ARRAY_VERTEX].duplicate();var offsets=PackedVector3Array();offsets.resize(points.size())
 for i in roots.size():
  var normal=root_normals[i] if root_normals.size()==roots.size() else Vector3.ZERO;var key=hash([roots[i],normal]);var binding:Dictionary=authored[i] if authored.size()==roots.size() and not authored[i].is_empty() else cache.get(key,{})
  if binding.is_empty():
   binding=_binding(roots[i],normal,snapshot,bins)
   if cache.size()<65536:cache[key]=binding
  var ids:PackedInt32Array=binding.refs;var values:PackedFloat32Array=binding.weights
  for j in ids.size():offsets[i]+=(current[ids[j]]-fine[ids[j]])*values[j]
  refs.append(ids);weights.append(values);triangles.append(binding.triangle);points[i]+=offsets[i]
 var arrays=base.duplicate();arrays[Mesh.ARRAY_VERTEX]=points;arrays[Mesh.ARRAY_NORMAL]=load('res://character_lab/scripts/grooming/hair_mesh_layers.gd').normals(points,arrays[Mesh.ARRAY_INDEX])
 load('res://character_lab/scripts/accessories/components.gd').tangent_arrays(arrays)
 return {'arrays':arrays,'refs':refs,'weights':weights,'offsets':offsets,'triangles':triangles}
