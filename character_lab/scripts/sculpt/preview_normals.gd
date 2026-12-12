extends RefCounted
## Selected coarse-display normals, separate from exact fitting fields.
static var topology_cache={}
static func evaluate(vertices:PackedVector3Array,previous:PackedVector3Array,indices:PackedInt32Array,map,changed=null)->Dictionary:
 var key=hash([indices,map]);var topology:Dictionary=topology_cache.get(key,{})
 if topology.is_empty():
  var incident={};var members={}
  for f in range(0,indices.size(),3):
   for k in 3:
    var i=int(indices[f+k]);var w=int(map[i])
    if not incident.has(w):incident[w]={};members[w]={}
    incident[w][f]=true;members[w][i]=true
  topology={'incident':incident,'members':members}
  if topology_cache.size()>=10:topology_cache.erase(topology_cache.keys()[0])
  topology_cache[key]=topology
 var groups={}
 if changed==null:groups=topology.members
 else:
  var moved={}
  for i in changed:moved[int(map[i])]=true
  for w in moved:
   for f in topology.incident.get(w,{}):
    for k in 3:groups[int(map[int(indices[f+k])])]=true
 var result=previous.duplicate();var actual={};var face_normals={}
 for w in groups:
  var sum_=Vector3.ZERO
  for f in topology.incident.get(w,{}):
   if not face_normals.has(f):
    var a=int(indices[f]);var b=int(indices[f+1]);var c=int(indices[f+2]);face_normals[f]=(vertices[c]-vertices[a]).cross(vertices[b]-vertices[a])
   sum_+=face_normals[f]
  var normal=sum_.normalized()
  for i in topology.members.get(w,{}):
   if result[i]!=normal:result[i]=normal;actual[i]=true
 return {'normals':result,'changed':actual}
static func prepare(arrays:Array,ids:PackedInt32Array,shapes:Array)->void:
 var D=load('res://character_lab/scripts/sculpt/dense_surface.gd');var map=PackedInt32Array()
 for i in ids:map.append(int(D.data.normal_map[i]))
 arrays[Mesh.ARRAY_NORMAL]=evaluate(arrays[Mesh.ARRAY_VERTEX],arrays[Mesh.ARRAY_NORMAL],arrays[Mesh.ARRAY_INDEX],map).normals
 for shape in shapes:shape[Mesh.ARRAY_NORMAL]=evaluate(shape[Mesh.ARRAY_VERTEX],shape[Mesh.ARRAY_NORMAL],arrays[Mesh.ARRAY_INDEX],map).normals
