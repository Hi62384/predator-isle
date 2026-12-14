extends RefCounted
## Conservative static visual mesh repair. Original imported resources, node
## transforms, material identity, vertex positions, UVs and pivot hierarchy
## are never edited in place. No new functional/model geometry is authored.

static func apply(root:Node)->Dictionary:
 var report:Dictionary={"meshes_rebuilt":0,"degenerate_removed":0,"winding_corrected":0,"normal_corners_repaired":0,"unsupported":[]}
 _walk(root,report,{})
 root.set_meta("visual_mesh_cleanup",report.duplicate(true))
 return report

static func _walk(node:Node,report:Dictionary,cache:Dictionary)->void:
 if bool(node.get_meta("preview_only",false)) or bool(node.get_meta("coverage_preview",false)):return
 if node is MeshInstance3D and node.mesh is ArrayMesh and not node.skin:
  var original:ArrayMesh=node.mesh
  var key:int=original.get_instance_id()
  if not cache.has(key):cache[key]=repair_mesh(original)
  var result:Dictionary=cache[key]
  if result.get("unsupported",false) and report.unsupported.size()<20:report.unsupported.append(str(node.name))
  if result.has("mesh"):
   var overrides:Array=[]
   for i in original.get_surface_count():overrides.append(node.get_surface_override_material(i))
   node.mesh=result.mesh
   for i in overrides.size():
    if overrides[i]:node.set_surface_override_material(i,overrides[i])
   report.meshes_rebuilt+=1
   for name in ["degenerate_removed","winding_corrected","normal_corners_repaired"]:report[name]+=int(result[name])
 for child in node.get_children():_walk(child,report,cache)

static func repair_mesh(source:ArrayMesh)->Dictionary:
 var counts:Dictionary={"degenerate_removed":0,"winding_corrected":0,"normal_corners_repaired":0}
 if source.get_blend_shape_count()>0:return {"unsupported":true}
 var rows:Array=[]
 for i in source.get_surface_count():
  var arrays:Array=source.surface_get_arrays(i)
  if arrays.size()!=Mesh.ARRAY_MAX:return {"unsupported":true}
  for slot in [Mesh.ARRAY_BONES,Mesh.ARRAY_WEIGHTS,Mesh.ARRAY_CUSTOM0,Mesh.ARRAY_CUSTOM1,Mesh.ARRAY_CUSTOM2,Mesh.ARRAY_CUSTOM3]:
   if arrays[slot]!=null and arrays[slot].size()>0:return {"unsupported":true}
  var topology:int=source.surface_get_primitive_type(i)
  var old_count:int=int(counts.degenerate_removed)+int(counts.winding_corrected)+int(counts.normal_corners_repaired)
  var repaired:Array=arrays.duplicate(true)
  if topology==Mesh.PRIMITIVE_TRIANGLES:
   if not _clean_surface(repaired,counts):return {"unsupported":true}
  var raw:Dictionary=RenderingServer.mesh_get_surface(source.get_rid(),i)
  # Decode the original LOD index buffers using their original index width;
  # original vertex indices remain valid even when a corner is duplicated.
  var lods:Dictionary={}
  var vertex_count:int=arrays[Mesh.ARRAY_VERTEX].size()
  var raw_index_count:int=int(raw.get("index_count",0))
  var index_bytes:PackedByteArray=raw.get("index_data",PackedByteArray())
  var index_stride:int=index_bytes.size()/raw_index_count if raw_index_count>0 else (2 if vertex_count<=65536 else 4)
  for lod in raw.get("lods",[]):
   var data:PackedByteArray=lod.get("index_data",PackedByteArray())
   if index_stride not in [2,4] or data.size()%index_stride!=0:return {"unsupported":true}
   var indices:=PackedInt32Array()
   for offset in range(0,data.size(),index_stride):indices.append(data.decode_u16(offset) if index_stride==2 else data.decode_u32(offset))
   lods[float(lod.get("edge_length",0))]=indices
  var changed:bool=old_count!=int(counts.degenerate_removed)+int(counts.winding_corrected)+int(counts.normal_corners_repaired)
  rows.append({"arrays":repaired if changed else arrays,"topology":topology,"lods":lods,"material":source.surface_get_material(i),"name":source.surface_get_name(i)})
 if int(counts.degenerate_removed)+int(counts.winding_corrected)+int(counts.normal_corners_repaired)==0:return {}
 var mesh:=ArrayMesh.new()
 for row in rows:
  mesh.add_surface_from_arrays(row.topology,row.arrays,[],row.lods)
  if mesh.get_surface_count()==0:return {"unsupported":true}
  var i:int=mesh.get_surface_count()-1
  mesh.surface_set_material(i,row.material)
  mesh.surface_set_name(i,row.name)
 if mesh.get_surface_count()!=source.get_surface_count():return {"unsupported":true}
 mesh.resource_name=source.resource_name
 mesh.custom_aabb=source.custom_aabb
 for key in source.get_meta_list():mesh.set_meta(key,source.get_meta(key))
 # A source shadow mesh may depend on old indices. The repaired render mesh
 # supplies shadows instead; do not retain an incompatible shadow proxy.
 counts["mesh"]=mesh
 return counts

static func _clean_surface(arrays:Array,counts:Dictionary)->bool:
 if not arrays[Mesh.ARRAY_VERTEX] is PackedVector3Array:return false
 var vertices:PackedVector3Array=arrays[Mesh.ARRAY_VERTEX]
 var normals:PackedVector3Array=arrays[Mesh.ARRAY_NORMAL] if arrays[Mesh.ARRAY_NORMAL]!=null else PackedVector3Array()
 var tangents:PackedFloat32Array=arrays[Mesh.ARRAY_TANGENT] if arrays[Mesh.ARRAY_TANGENT]!=null else PackedFloat32Array()
 var indices:PackedInt32Array=arrays[Mesh.ARRAY_INDEX] if arrays[Mesh.ARRAY_INDEX]!=null else PackedInt32Array()
 var source_count:int=vertices.size()
 if indices.is_empty():
  indices.resize(source_count)
  for i in source_count:indices[i]=i
 if indices.size()%3!=0:return false
 if not normals.is_empty() and normals.size()!=source_count:return false
 if not tangents.is_empty() and tangents.size()!=source_count*4:return false
 for slot in [Mesh.ARRAY_COLOR,Mesh.ARRAY_TEX_UV,Mesh.ARRAY_TEX_UV2]:
  if arrays[slot]!=null and not arrays[slot].is_empty() and arrays[slot].size()!=source_count:return false
 var next:=PackedInt32Array()
 for j in range(0,indices.size(),3):
  var a:int=indices[j];var b:int=indices[j+1];var c:int=indices[j+2]
  if mini(a,mini(b,c))<0 or maxi(a,maxi(b,c))>=source_count:return false
  var cross:Vector3=(vertices[b]-vertices[a]).cross(vertices[c]-vertices[a])
  if not cross.is_finite():return false
  if cross.length_squared()<1e-20:
   counts.degenerate_removed+=1;continue
  if normals.size()>=source_count and cross.dot(normals[a]+normals[b]+normals[c])>1e-10:
   var face:Vector3=-cross.normalized()
   if face.dot(normals[a])<-.25 and face.dot(normals[b])<-.25 and face.dot(normals[c])<-.25:
    # All three normals agree that the face has reversed winding.
    next.append_array(PackedInt32Array([a,c,b]));counts.winding_corrected+=1;continue
   # Ambiguous local shading: preserve winding, split only these corners,
   # keep their positions/UVs/colors and use the actual face normal.
   for id:int in [a,b,c]:
    next.append(vertices.size());vertices.append(vertices[id]);normals.append(face)
    for slot in [Mesh.ARRAY_COLOR,Mesh.ARRAY_TEX_UV,Mesh.ARRAY_TEX_UV2]:
     if arrays[slot]!=null and not arrays[slot].is_empty():
      var attribute=arrays[slot];attribute.append(attribute[id]);arrays[slot]=attribute
    if not tangents.is_empty():
     var old:=Vector3(tangents[id*4],tangents[id*4+1],tangents[id*4+2])
     var t:Vector3=old-face*old.dot(face)
     if t.length_squared()<1e-10:t=face.cross(Vector3.UP if absf(face.y)<.9 else Vector3.RIGHT)
     t=t.normalized()
     tangents.append_array(PackedFloat32Array([t.x,t.y,t.z,tangents[id*4+3]]))
    counts.normal_corners_repaired+=1
   continue
  next.append_array(PackedInt32Array([a,b,c]))
 if next.is_empty():return false
 arrays[Mesh.ARRAY_VERTEX]=vertices
 if not normals.is_empty():arrays[Mesh.ARRAY_NORMAL]=normals
 if not tangents.is_empty():arrays[Mesh.ARRAY_TANGENT]=tangents
 arrays[Mesh.ARRAY_INDEX]=next
 return true
