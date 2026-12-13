extends RefCounted
## Compact render buffers only. Authoring arrays keep their stable dense IDs.
static var layouts={}
static func pack(source:Array,shapes:Array,indices:PackedInt32Array)->Dictionary:
 var key=hash(indices);var layout:Dictionary=layouts.get(key,{})
 if layout.is_empty():
  var used={}
  for index in indices:used[int(index)]=true
  var sorted=used.keys();sorted.sort();var ids=PackedInt32Array(sorted);var reverse={};var remapped=PackedInt32Array();remapped.resize(indices.size())
  for i in ids.size():reverse[int(ids[i])]=i
  for i in indices.size():remapped[i]=reverse[int(indices[i])]
  layout={'ids':ids,'reverse':reverse,'indices':remapped}
  if layouts.size()>=8:layouts.erase(layouts.keys()[0])
  layouts[key]=layout
 var arrays=select_arrays(source,layout.ids);arrays[Mesh.ARRAY_INDEX]=layout.indices;var targets=[]
 for shape in shapes:targets.append(select_arrays(shape,layout.ids))
 return {'arrays':arrays,'shapes':targets,'ids':layout.ids,'reverse':layout.reverse}
static func select_arrays(source:Array,ids:PackedInt32Array)->Array:
 var out=[];out.resize(Mesh.ARRAY_MAX)
 for slot in [Mesh.ARRAY_VERTEX,Mesh.ARRAY_NORMAL,Mesh.ARRAY_TANGENT,Mesh.ARRAY_COLOR,Mesh.ARRAY_TEX_UV,Mesh.ARRAY_TEX_UV2,Mesh.ARRAY_BONES,Mesh.ARRAY_WEIGHTS]:
  if source[slot]==null or source[slot].is_empty():continue
  var stride=4 if slot in [Mesh.ARRAY_TANGENT,Mesh.ARRAY_BONES,Mesh.ARRAY_WEIGHTS] else 1
  var buffer=source[slot].slice(0,0);buffer.resize(ids.size()*stride)
  for i in ids.size():
   for k in stride:buffer[i*stride+k]=source[slot][ids[i]*stride+k]
  out[slot]=buffer
 return out
