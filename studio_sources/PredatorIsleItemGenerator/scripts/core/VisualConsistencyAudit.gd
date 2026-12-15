extends RefCounted
## Non-destructive audit of actual renderable geometry. It distinguishes
## fatal data defects from visual review signals (not a realism classifier).
static func inspect(root:Node3D)->Dictionary:
 var report:Dictionary={"meshes":0,"surfaces":0,"triangles":0,"degenerate_triangles":0,"opposed_normal_triangles":0,"missing_materials":0,"missing_uv_surfaces":0,"missing_pbr_surfaces":0,"errors":[],"review":[]}
 _walk(root,report,true)
 if report.meshes==0:report.errors.append("No visible item mesh")
 return report

static func _review(report:Dictionary,label:String)->void:
 if report.review.size()<24:report.review.append(label)

static func _walk(node:Node,report:Dictionary,parent_visible:bool)->void:
 if bool(node.get_meta("preview_only",false)) or bool(node.get_meta("coverage_preview",false)):return
 var visible:bool=parent_visible
 if node is Node3D:
  visible=visible and node.visible
  if not node.transform.origin.is_finite() or not node.transform.basis.x.is_finite() or not node.transform.basis.y.is_finite() or not node.transform.basis.z.is_finite():
   report.errors.append(str(node.name)+": nonfinite transform")
 if not visible:return
 if node is MeshInstance3D and node.mesh:
  report.meshes+=1
  var mesh:Mesh=node.mesh
  for si in mesh.get_surface_count():
   var label:String=str(node.name)+"/"+str(si)
   var arrays:=mesh.surface_get_arrays(si)
   report.surfaces+=1
   if arrays.size()!=Mesh.ARRAY_MAX or not arrays[Mesh.ARRAY_VERTEX] is PackedVector3Array:
    report.errors.append(label+": invalid vertex array");continue
   var vertices:PackedVector3Array=arrays[Mesh.ARRAY_VERTEX]
   if vertices.is_empty():report.errors.append(label+": empty surface");continue
   var normals:PackedVector3Array=arrays[Mesh.ARRAY_NORMAL] if arrays[Mesh.ARRAY_NORMAL]!=null else PackedVector3Array()
   var uv:PackedVector2Array=arrays[Mesh.ARRAY_TEX_UV] if arrays[Mesh.ARRAY_TEX_UV]!=null else PackedVector2Array()
   var tangent:PackedFloat32Array=arrays[Mesh.ARRAY_TANGENT] if arrays[Mesh.ARRAY_TANGENT]!=null else PackedFloat32Array()
   var malformed:bool=false
   for point in vertices:
    if not point.is_finite():malformed=true;break
   if not normals.is_empty() and normals.size()!=vertices.size():malformed=true
   if not uv.is_empty() and uv.size()!=vertices.size():malformed=true
   if not tangent.is_empty() and tangent.size()!=vertices.size()*4:malformed=true
   for normal in normals:
    if not normal.is_finite():malformed=true;break
   for point in uv:
    if not point.is_finite():malformed=true;break
   for value in tangent:
    if not is_finite(value):malformed=true;break
   if malformed:
    report.errors.append(label+": inconsistent or nonfinite mesh attributes");continue
   var material:Material=node.get_active_material(si)
   if not material:
    report.missing_materials+=1;_review(report,label+": missing material")
   elif material is StandardMaterial3D:
    if material.albedo_texture and uv.is_empty() and not material.uv1_triplanar:
     report.missing_uv_surfaces+=1;_review(report,label+": textured surface lacks UVs")
    if material.has_meta("material_id") and material.transparency==BaseMaterial3D.TRANSPARENCY_DISABLED and (not material.albedo_texture or not material.normal_texture or not material.roughness_texture):
     report.missing_pbr_surfaces+=1;_review(report,label+": incomplete material maps")
   var topology:=Mesh.PRIMITIVE_TRIANGLES
   if mesh is ArrayMesh:topology=mesh.surface_get_primitive_type(si)
   if topology!=Mesh.PRIMITIVE_TRIANGLES:continue
   var indices:PackedInt32Array=arrays[Mesh.ARRAY_INDEX] if arrays[Mesh.ARRAY_INDEX]!=null else PackedInt32Array()
   var count:int=indices.size() if not indices.is_empty() else vertices.size()
   if count%3!=0:report.errors.append(label+": invalid triangle count");continue
   var invalid_index:bool=false
   for index in indices:
    if index<0 or index>=vertices.size():invalid_index=true;break
   if invalid_index:report.errors.append(label+": index outside vertex array");continue
   report.triangles+=count/3
   var degenerate_before:int=report.degenerate_triangles;var opposed_before:int=report.opposed_normal_triangles
   for j in range(0,count,3):
    var a:int=indices[j] if not indices.is_empty() else j
    var b:int=indices[j+1] if not indices.is_empty() else j+1
    var c:int=indices[j+2] if not indices.is_empty() else j+2
    var cross:Vector3=(vertices[b]-vertices[a]).cross(vertices[c]-vertices[a])
    if cross.length_squared()<1e-20:report.degenerate_triangles+=1;continue
    if normals.size()==vertices.size() and cross.dot(normals[a]+normals[b]+normals[c])>1e-10:report.opposed_normal_triangles+=1
   var degenerate:int=report.degenerate_triangles-degenerate_before;var opposed:int=report.opposed_normal_triangles-opposed_before
   if degenerate>0 or opposed>0:_review(report,label+": "+str(degenerate)+" degenerate, "+str(opposed)+" opposed-normal triangles")
 for child in node.get_children():_walk(child,report,visible)
