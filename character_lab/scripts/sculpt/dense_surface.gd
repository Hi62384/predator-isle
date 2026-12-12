extends RefCounted
## Cached single-step Loop stencil evaluation. Dense editable display path; the coarse control cage remains authoritative for morphs.
static var data={}
static var refs:Array=[]
static var weights:Array=[]
static var stencil_offsets=PackedInt32Array()
static var stencil_refs=PackedInt32Array()
static var stencil_weights=PackedFloat32Array()
static var attributes:Array=[]
static var visibility_cache:Dictionary={}
static func initialize()->void:
 if not data.is_empty():return
 data=JSON.parse_string(FileAccess.get_file_as_string('res://character_lab/assets/anatomy/dense_stencils.json'))
 for row in data.stencils:
  var r=PackedInt32Array();var w=PackedFloat32Array()
  for entry in row:r.append(int(entry[0]));w.append(float(entry[1]))
  refs.append(r);weights.append(w)
  stencil_offsets.append(stencil_refs.size());stencil_refs.append_array(r);stencil_weights.append_array(w)
 stencil_offsets.append(stencil_refs.size())
 data.erase('stencils')
static func evaluate(coarse:PackedVector3Array)->PackedVector3Array:
 initialize();var result=PackedVector3Array();result.resize(refs.size())
 for i in refs.size():
  var p=Vector3.ZERO
  for j in range(stencil_offsets[i],stencil_offsets[i+1]):p+=coarse[stencil_refs[j]]*stencil_weights[j]
  result[i]=p
 return result
static func visible_topology(visible:PackedInt32Array,strict:bool=false)->PackedInt32Array:
 initialize();var signature=hash([visible,strict])
 if visibility_cache.has(signature):return visibility_cache[signature]
 var shown={};var boundary={}
 for index in visible:boundary[int(index)]=true
 for i in range(0,visible.size(),3):
  var a=int(visible[i]);var b=int(visible[i+1]);var c=int(visible[i+2]);var lo=mini(a,mini(b,c));var hi=maxi(a,maxi(b,c))
  shown[Vector3i(lo,a+b+c-lo-hi,hi)]=true
 var indices=PackedInt32Array();var authored:PackedInt32Array=PackedInt32Array(data.indices)
 # Expand by authored parent triangle IDs, not a current mesh-list ordinal.
 # Filtered/prosthetic/reordered lists do not share i*4 with the full atlas.
 for i in range(0,authored.size(),12):
  var a=int(authored[i]);var b=int(authored[i+3]);var c=int(authored[i+6]);var lo=mini(a,mini(b,c));var hi=maxi(a,maxi(b,c))
  if shown.has(Vector3i(lo,a+b+c-lo-hi,hi)) or (not strict and (boundary.has(a) or boundary.has(b) or boundary.has(c))):indices.append_array(authored.slice(i,i+12))
 if visibility_cache.size()>=8:visibility_cache.erase(visibility_cache.keys()[0])
 visibility_cache[signature]=indices;return indices
static func local_vertices(coarse:PackedVector3Array,current:PackedVector3Array,changed_welds:Dictionary,required:Dictionary={})->Dictionary:
 initialize();var selected={};var result=current.duplicate()
 if changed_welds.size()>int(data.source_vertices)*.55:
  for i in (required.keys() if not required.is_empty() else range(refs.size())):selected[int(i)]=true
 elif not required.is_empty() and changed_welds.size()>required.size()/6:
  for i in required:
   for j in refs[i]:
    if changed_welds.has(int(data.normal_map[j])):selected[int(i)]=true;break
 else:
  for w in changed_welds:
   for i in data.reverse.get(str(w),[]):
    if required.is_empty() or required.has(int(i)):selected[int(i)]=true
 for i in selected.keys():
  var p=Vector3.ZERO
  for j in range(stencil_offsets[i],stencil_offsets[i+1]):p+=coarse[stencil_refs[j]]*stencil_weights[j]
  if p==current[i]:selected.erase(i)
  else:result[i]=p
 return {'vertices':result,'changed':selected}
static func compact_vertices(coarse:PackedVector3Array,current:PackedVector3Array,changed_welds:Dictionary,render_reverse:Dictionary)->Dictionary:
 initialize();var selected={};var result=current.duplicate()
 # A low-quality expression mesh needs only its compact render vertices, not
 # a new 59,384-entry full-field copy for each of 52 expression targets.
 for w in changed_welds:
  for original in data.reverse.get(str(w),[]):
   var index=int(original)
   if render_reverse.has(index):selected[index]=int(render_reverse[index])
 var changed={}
 for original in selected:
  var p=Vector3.ZERO
  for j in refs[original].size():p+=coarse[refs[original][j]]*weights[original][j]
  var index:int=selected[original];result[index]=p;changed[index]=true
 return {'vertices':result,'changed':changed}
static func prepare_attributes(coarse:Array)->Array:
 initialize()
 if not attributes.is_empty():return attributes.duplicate()
 var arrays=[];arrays.resize(Mesh.ARRAY_MAX);var uv=PackedVector2Array();var bones=PackedInt32Array();var bone_weights=PackedFloat32Array()
 for item in data.uv:uv.append(Vector2(item[0],item[1]))
 for i in refs.size():
  var totals={}
  for j in refs[i].size():
   var index=refs[i][j]
   for k in 4:
    var bone=coarse[Mesh.ARRAY_BONES][index*4+k];totals[bone]=totals.get(bone,0.)+coarse[Mesh.ARRAY_WEIGHTS][index*4+k]*weights[i][j]
  var keys=totals.keys();keys.sort_custom(func(a,b):return totals[a]>totals[b]);var sum_=0.
  for k in mini(4,keys.size()):sum_+=totals[keys[k]]
  for k in 4:bones.append(keys[k] if k<keys.size() else 0);bone_weights.append(totals[keys[k]]/maxf(sum_,.000001) if k<keys.size() else 0.)
 arrays[Mesh.ARRAY_TEX_UV]=uv;arrays[Mesh.ARRAY_BONES]=bones;arrays[Mesh.ARRAY_WEIGHTS]=bone_weights;arrays[Mesh.ARRAY_INDEX]=PackedInt32Array(data.indices);attributes=arrays;return arrays.duplicate()
static func arrays(coarse:Array,anatomy)->Array:
 var output=prepare_attributes(coarse);output[Mesh.ARRAY_VERTEX]=evaluate(coarse[Mesh.ARRAY_VERTEX]);output[Mesh.ARRAY_NORMAL]=anatomy._normals(output[Mesh.ARRAY_VERTEX],output[Mesh.ARRAY_INDEX],data.normal_map)
 return output
static func upload_positions(mesh:ArrayMesh,vertices:PackedVector3Array,changed:Dictionary)->Dictionary:
 var ids=changed.keys();ids.sort();var calls=0;var bytes=0
 if ids.is_empty():return {'calls':0,'bytes':0}
 var first=int(ids[0]);var last=first;var ranges=[]
 for item in ids.slice(1):
  var i=int(item)
  if i-last>8:ranges.append(Vector2i(first,last));first=i
  last=i
 ranges.append(Vector2i(first,last))
 var format=mesh.surface_get_format(0);var stride=RenderingServer.mesh_surface_get_format_vertex_stride(format,vertices.size());assert(stride==12)
 for pair in ranges:
  var buffer=vertices.slice(pair.x,pair.y+1).to_byte_array()
  mesh.surface_update_vertex_region(0,pair.x*12,buffer);calls+=1;bytes+=buffer.size()
 return {'calls':calls,'bytes':bytes}

static var vertex_buffers={}
static func upload_normals(mesh:ArrayMesh,normals:PackedVector3Array,changed:Dictionary)->Dictionary:
 var format=mesh.surface_get_format(0);var offset=RenderingServer.mesh_surface_get_format_offset(format,normals.size(),Mesh.ARRAY_NORMAL);var stride=RenderingServer.mesh_surface_get_format_normal_tangent_stride(format,normals.size());var key=mesh.get_rid().get_id()
 if stride==4:
  var sorted=changed.keys();sorted.sort();var groups=[];var calls=0
  if sorted.is_empty():return {'calls':0}
  var start=int(sorted[0]);var end=start
  for index in sorted:
   if index-end>8:groups.append(Vector2i(start,end));start=index
   end=index
  groups.append(Vector2i(start,end))
  for group in groups:
   var packed=PackedByteArray();packed.resize((group.y-group.x+1)*4)
   for index in range(group.x,group.y+1):
    var oct=normals[index].octahedron_encode();var at=(index-group.x)*4;packed.encode_u16(at,int(clampf(oct.x*65535.,0.,65535.)));packed.encode_u16(at+2,int(clampf(oct.y*65535.,0.,65535.)))
   mesh.surface_update_vertex_region(0,offset+group.x*4,packed);calls+=1
  return {'calls':calls}
 if not vertex_buffers.has(key):
  if vertex_buffers.size()>=8:vertex_buffers.erase(vertex_buffers.keys()[0])
  vertex_buffers[key]=RenderingServer.mesh_get_surface(mesh.get_rid(),0).vertex_data
 var original:PackedByteArray=vertex_buffers[key];var ids=changed.keys();ids.sort();var calls=0;var ranges=[]
 if ids.is_empty():return {'calls':0}
 var first=int(ids[0]);var last=first
 for index in ids:
  if index-last>8:ranges.append(Vector2i(first,last));first=index
  last=index
  var oct=normals[index].octahedron_encode();original.encode_u16(offset+index*stride,int(clampf(oct.x*65535.,0.,65535.)));original.encode_u16(offset+index*stride+2,int(clampf(oct.y*65535.,0.,65535.)))
 ranges.append(Vector2i(first,last));vertex_buffers[key]=original
 for pair in ranges:mesh.surface_update_vertex_region(0,offset+pair.x*stride,original.slice(offset+pair.x*stride,offset+(pair.y+1)*stride));calls+=1
 return {'calls':calls}

static func invalidate_skin_cache(node:MeshInstance3D)->void:
 # Compatibility caches transformed vertex buffers independently of the source
 # buffer. A regional upload does not invalidate that cache (Godot 4.6 GLES3
 # mesh_storage.cpp). Reattach this instance only; no pose/mesh rebuild.
 if node==null or node.skin==null:return
 var reference=node.get_skin_reference()
 if reference==null:return
 var skeleton_rid:RID=reference.get_skeleton()
 if not skeleton_rid.is_valid():return
 RenderingServer.instance_attach_skeleton(node.get_instance(),RID())
 RenderingServer.instance_attach_skeleton(node.get_instance(),skeleton_rid)
