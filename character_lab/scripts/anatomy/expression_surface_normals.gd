extends RefCounted
## Actual customized expression normals, limited to the changed topological patch.
## Source groups weld UV duplicates without merging unrelated touching lips.
var cache:Dictionary={}
func topology(base:ArrayMesh,source_map:Array)->Dictionary:
 var key=base.get_instance_id()
 if cache.has(key):return cache[key]
 var arrays=base.surface_get_arrays(0);var count=arrays[Mesh.ARRAY_VERTEX].size();var indices:PackedInt32Array=arrays[Mesh.ARRAY_INDEX]
 var groups=PackedInt32Array();groups.resize(count);var members={};var incident={}
 for i in count:
  var group=int(source_map[i]) if source_map.size()==count else i
  groups[i]=group
  if not members.has(group):members[group]=[];incident[group]=[]
  members[group].append(i)
 for f in range(0,indices.size(),3):
  # Keep corner multiplicity: matches the existing welded area-weighted normals.
  for corner in 3:incident[groups[indices[f+corner]]].append(f)
 var data={'groups':groups,'members':members,'incident':incident,'indices':indices};cache[key]=data;return data
func update(base:ArrayMesh,source_map:Array,positions:PackedVector3Array,base_normals:PackedVector3Array,changed:PackedInt32Array)->Dictionary:
 var data=topology(base,source_map);var affected={};var changed_faces={}
 for vertex in changed:
  for face in data.incident[data.groups[vertex]]:changed_faces[face]=true
 for face in changed_faces:
  for corner in 3:affected[data.groups[data.indices[face+corner]]]=true
 var face_normals={};var normals=base_normals.duplicate();var touched=PackedInt32Array()
 for group in affected:
  var sum=Vector3.ZERO
  for face in data.incident[group]:
   if not face_normals.has(face):
    var a:int=data.indices[face];var b:int=data.indices[face+1];var c:int=data.indices[face+2]
    face_normals[face]=(positions[c]-positions[a]).cross(positions[b]-positions[a])
   sum+=face_normals[face]
  if sum.length_squared()<1.e-20:continue
  var normal=sum.normalized()
  for vertex in data.members[group]:normals[vertex]=normal;touched.append(vertex)
 return {'normals':normals,'indices':touched}

func update_tangents(base:ArrayMesh,arrays:Array,previous:PackedFloat32Array,changed:PackedInt32Array)->PackedFloat32Array:
 var key=base.get_instance_id();var data:Dictionary=cache[key]
 if not data.has('vertex_incident'):
  var faces=[];faces.resize(arrays[Mesh.ARRAY_VERTEX].size())
  for i in faces.size():faces[i]=[]
  for f in range(0,data.indices.size(),3):
   for corner in 3:faces[data.indices[f+corner]].append(f)
  data.vertex_incident=faces
 var result=previous.duplicate();var positions:PackedVector3Array=arrays[Mesh.ARRAY_VERTEX];var uv:PackedVector2Array=arrays[Mesh.ARRAY_TEX_UV];var face_frames={}
 for i in changed:
  var tangent=Vector3.ZERO;var bitangent=Vector3.ZERO
  for f in data.vertex_incident[i]:
   if not face_frames.has(f):
    var a=int(data.indices[f]);var b=int(data.indices[f+1]);var c=int(data.indices[f+2]);var e1=positions[b]-positions[a];var e2=positions[c]-positions[a];var u1=uv[b]-uv[a];var u2=uv[c]-uv[a];var determinant=u1.x*u2.y-u1.y*u2.x
    face_frames[f]=[Vector3.ZERO,Vector3.ZERO] if absf(determinant)<1.e-12 else [(e1*u2.y-e2*u1.y)/determinant,(e2*u1.x-e1*u2.x)/determinant]
   tangent+=face_frames[f][0];bitangent+=face_frames[f][1]
  var normal:Vector3=arrays[Mesh.ARRAY_NORMAL][i];tangent=(tangent-normal*normal.dot(tangent)).normalized()
  if tangent.length_squared()<.5:continue
  result[i*4]=tangent.x;result[i*4+1]=tangent.y;result[i*4+2]=tangent.z;result[i*4+3]=-1. if normal.cross(tangent).dot(bitangent)<0. else 1.
 return result
