extends RefCounted
## Rebase only affected absolute expression targets off the interaction thread.
static func rebuild(snapshot:Dictionary)->Dictionary:
 var started=Time.get_ticks_usec();var arrays:Array=snapshot.arrays.duplicate();var vertices:PackedVector3Array=arrays[Mesh.ARRAY_VERTEX];var normals:PackedVector3Array=arrays[Mesh.ARRAY_NORMAL]
 var temp=ArrayMesh.new();temp.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,arrays);var surface=SurfaceTool.new();surface.create_from(temp,0);surface.generate_tangents();arrays[Mesh.ARRAY_TANGENT]=surface.commit_to_arrays()[Mesh.ARRAY_TANGENT]
 # Rebase from the customized expression surface, not original source normals.
 var reference=arrays.duplicate();reference[Mesh.ARRAY_VERTEX]=snapshot.reference_vertices;reference[Mesh.ARRAY_NORMAL]=snapshot.reference_normals
 var reference_mesh=ArrayMesh.new();reference_mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,reference)
 var affected=snapshot.changed.duplicate()
 for i in snapshot.normal_changed:affected[i]=true
 var transport=load('res://character_lab/scripts/anatomy/expression_transport.gd').new()
 var frames=transport.frames(reference_mesh,vertices,normals,[],[],PackedInt32Array(affected.keys()))
 var surface_normals=load('res://character_lab/scripts/anatomy/expression_surface_normals.gd').new()
 var shapes=[]
 for shape_index in snapshot.shapes.size():
  var shape:Array=snapshot.shapes[shape_index].duplicate();var positions:PackedVector3Array=shape[Mesh.ARRAY_VERTEX].duplicate();var target_normals:PackedVector3Array=shape[Mesh.ARRAY_NORMAL].duplicate();var tangents:PackedFloat32Array=shape[Mesh.ARRAY_TANGENT].duplicate()
  for i in affected:
   var delta:Vector3=shape[Mesh.ARRAY_VERTEX][i]-snapshot.reference_vertices[i]
   positions[i]=vertices[i]+(transport.delta(frames,i,delta) if transport.has_frame(frames,i) else delta)
   var reference_normal:Vector3=snapshot.reference_normals[i]
   var change:Vector3=shape[Mesh.ARRAY_NORMAL][i]-reference_normal
   if transport.has_frame(frames,i):change=transport.normal_delta(frames,i,reference_normal,change)
   var normal=(normals[i]+change).normalized();target_normals[i]=normal
   var t=Vector3(arrays[Mesh.ARRAY_TANGENT][i*4],arrays[Mesh.ARRAY_TANGENT][i*4+1],arrays[Mesh.ARRAY_TANGENT][i*4+2]);t=(t-normal*t.dot(normal)).normalized()
   tangents[i*4]=t.x;tangents[i*4+1]=t.y;tangents[i*4+2]=t.z;tangents[i*4+3]=arrays[Mesh.ARRAY_TANGENT][i*4+3]
  var actual=surface_normals.update(reference_mesh,snapshot.get('normal_map',[]),positions,target_normals,PackedInt32Array(affected.keys()))
  target_normals=actual.normals
  for i in actual.indices:
   var normal:Vector3=target_normals[i];var t=Vector3(tangents[i*4],tangents[i*4+1],tangents[i*4+2]);t=(t-normal*t.dot(normal)).normalized()
   tangents[i*4]=t.x;tangents[i*4+1]=t.y;tangents[i*4+2]=t.z
  shape[Mesh.ARRAY_VERTEX]=positions;shape[Mesh.ARRAY_NORMAL]=target_normals;shape[Mesh.ARRAY_TANGENT]=tangents;shapes.append(shape)
 var display=arrays.duplicate();display[Mesh.ARRAY_INDEX]=snapshot.visible_indices;var mesh=ArrayMesh.new();mesh.blend_shape_mode=Mesh.BLEND_SHAPE_MODE_NORMALIZED
 for name_ in snapshot.names:mesh.add_blend_shape(name_)
 mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,display,shapes,{},Mesh.ARRAY_FLAG_USE_DYNAMIC_UPDATE);mesh.surface_set_material(0,snapshot.material)
 return {'mesh':mesh,'arrays':arrays,'shapes':shapes,'revision':snapshot.revision,'worker_ms':(Time.get_ticks_usec()-started)/1000.}
