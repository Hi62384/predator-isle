extends RefCounted
## Authored scalp/brow anchors follow the independent fine skin field.
static func collect(root:Node)->Array:
 var out=[]
 if root is MeshInstance3D and root.has_meta('skin_anchor_positions') and root.has_meta('skin_attachment_base_arrays'):out.append(root)
 for child in root.get_children():out.append_array(collect(child))
 return out
static func fit(node:MeshInstance3D,display,rebase:bool=true,changed:Dictionary={})->void:
 if rebase and node.has_meta('fine_attachment_reverse'):node.remove_meta('fine_attachment_reverse')
 var brow=str(node.name)=='AuthoredBrows'
 if not brow and not display.head_detail and not node.has_meta('skin_attachment_offsets'):return # Baseline authored geometry already fits the coarse morph cage.
 var K=load('res://character_lab/scripts/sculpt/dense_detail_kernel.gd');var D=load('res://character_lab/scripts/sculpt/dense_surface.gd');var base:Array=node.get_meta('skin_attachment_base_arrays');var roots:PackedVector3Array=node.get_meta('skin_anchor_positions')
 if brow and (rebase or not node.has_meta('skin_attachment_refs')):
  var support:Dictionary=node.get_meta('brow_fitted_support',{})
  var surface:Array=display.paint_arrays()
  if support.get('surface_hash',0)!=hash([surface[Mesh.ARRAY_VERTEX],surface[Mesh.ARRAY_INDEX]]):support=load('res://character_lab/scripts/grooming/brow_surface.gd').fit(surface,roots)
  node.set_meta('skin_attachment_refs',support.refs);node.set_meta('skin_attachment_weights',support.weights)
  if node.has_meta('fine_attachment_reverse'):node.remove_meta('fine_attachment_reverse')
 if not node.has_meta('skin_attachment_refs'):
  var binding=_bind_missing_refs(roots,display,K)
  node.set_meta('skin_attachment_refs',binding.refs);node.set_meta('skin_attachment_weights',binding.weights)
 var refs:Array=node.get_meta('skin_attachment_refs');var weights:Array=node.get_meta('skin_attachment_weights');var selected={}
 var local_update=not rebase and not changed.is_empty() and node.has_meta('skin_attachment_offsets')
 if local_update:
  if not node.has_meta('fine_attachment_reverse'):
   var reverse={}
   for i in refs.size():
    for ref in refs[i]:
     if not reverse.has(int(ref)):reverse[int(ref)]=[]
     reverse[int(ref)].append(i)
   node.set_meta('fine_attachment_reverse',reverse)
  var reverse:Dictionary=node.get_meta('fine_attachment_reverse')
  for index in changed:
   for i in reverse.get(int(index),[]):selected[i]=true
  if selected.is_empty():return
 var current:Array=base.duplicate()
 if local_update:
  current[Mesh.ARRAY_VERTEX]=node.get_meta('live_attachment_vertices',base[Mesh.ARRAY_VERTEX])
  current[Mesh.ARRAY_NORMAL]=node.get_meta('live_attachment_normals',base[Mesh.ARRAY_NORMAL])
 var vertices:PackedVector3Array=current[Mesh.ARRAY_VERTEX].duplicate()
 var offsets:PackedVector3Array=node.get_meta('skin_attachment_offsets').duplicate() if local_update else PackedVector3Array()
 offsets.resize(vertices.size());var all={}
 var targets=selected.keys() if local_update else range(vertices.size())
 for i in targets:
  var offset=Vector3.ZERO
  for j in refs[i].size():
   var index=refs[i][j];offset+=(display.arrays[Mesh.ARRAY_VERTEX][index]-(roots[i] if brow else display.fine_base_vertices[index]))*weights[i][j]
  offsets[i]=offset;vertices[i]=base[Mesh.ARRAY_VERTEX][i]+offset;all[i]=true
 var arrays=current.duplicate();arrays[Mesh.ARRAY_VERTEX]=vertices;var normal_changed=all
 var Hair=load('res://character_lab/scripts/grooming/hair_mesh_layers.gd')
 if local_update:
  var result=Hair.local_normals('fine_attachment_'+str(node.get_instance_id()),vertices,current[Mesh.ARRAY_NORMAL],arrays[Mesh.ARRAY_INDEX],all)
  arrays[Mesh.ARRAY_NORMAL]=result.normals;normal_changed=result.changed
 else:arrays[Mesh.ARRAY_NORMAL]=Hair.normals(vertices,arrays[Mesh.ARRAY_INDEX])
 var shapes:Array=node.get_meta('skin_attachment_base_shapes',[])
 if rebase and not shapes.is_empty():
  var rebased=[];var rotations=[]
  for i in vertices.size():
   var old_normal:Vector3=base[Mesh.ARRAY_NORMAL][i].normalized();var new_normal:Vector3=arrays[Mesh.ARRAY_NORMAL][i].normalized()
   rotations.append(Basis(Quaternion(old_normal,new_normal)) if old_normal.length_squared()>.5 and new_normal.length_squared()>.5 and old_normal.dot(new_normal)>-.7 else Basis.IDENTITY)
  for shape in shapes:
   var target:Array=shape.duplicate();var points:PackedVector3Array=shape[Mesh.ARRAY_VERTEX].duplicate();var ns:PackedVector3Array=shape[Mesh.ARRAY_NORMAL].duplicate()
   for i in points.size():
    points[i]=vertices[i]+rotations[i]*(points[i]-base[Mesh.ARRAY_VERTEX][i])
    ns[i]=(rotations[i]*ns[i]).normalized()
   target[Mesh.ARRAY_VERTEX]=points;target[Mesh.ARRAY_NORMAL]=ns;rebased.append(target)
  var mesh=ArrayMesh.new();mesh.blend_shape_mode=Mesh.BLEND_SHAPE_MODE_NORMALIZED
  for i in node.mesh.get_blend_shape_count():mesh.add_blend_shape(node.mesh.get_blend_shape_name(i))
  mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,arrays,rebased,node.get_meta('groom_lods',{}),Mesh.ARRAY_FLAG_USE_DYNAMIC_UPDATE);mesh.surface_set_material(0,node.mesh.surface_get_material(0));node.mesh=mesh
 else:D.upload_positions(node.mesh,vertices,all);D.upload_normals(node.mesh,arrays[Mesh.ARRAY_NORMAL],normal_changed);D.invalidate_skin_cache(node)
 if node.has_meta('hair_mesh_layer'):
  var controls:PackedVector3Array=node.get_meta('hair_layer_control_base').duplicate()
  for i in controls.size():controls[i]+=offsets[i]
  node.set_meta('hair_layer_base',controls);node.set_meta('hair_layer_arrays',arrays)
 node.set_meta('skin_attachment_offsets',offsets)
 node.set_meta('live_attachment_vertices',vertices);node.set_meta('live_attachment_normals',arrays[Mesh.ARRAY_NORMAL])
static func _bind_missing_refs(roots:PackedVector3Array,display,K)->Dictionary:
 # Repeated strip/strand vertices share an exact root. Query/sort once per
 # identical point within this immutable fit call, never across body revisions.
 var refs=[];var weights=[];var root_bindings={}
 for point in roots:
  if not root_bindings.has(point):
   var selected=[]
   for w in display.spatial.nearby(point,.025):
    var index=K.representatives[w];var d=display.fine_base_vertices[index].distance_squared_to(point)
    if d<.004:selected.append(Vector2(d,index))
   selected.sort_custom(func(a,b):return a.x<b.x);var indices=PackedInt32Array();var ws=PackedFloat32Array();var total=0.
   for item in selected.slice(0,3):indices.append(int(item.y));var value=1./maxf(item.x,.0000001);ws.append(value);total+=value
   for i in ws.size():ws[i]/=maxf(total,.000001)
   root_bindings[point]={'refs':indices,'weights':ws}
  var binding:Dictionary=root_bindings[point]
  refs.append(binding.refs.duplicate());weights.append(binding.weights.duplicate())
 return {'refs':refs,'weights':weights}

static func restore(node:MeshInstance3D)->void:
 if node.has_meta('live_attachment_normals'):node.remove_meta('live_attachment_normals')
 if node.has_meta('fine_attachment_reverse'):node.remove_meta('fine_attachment_reverse')
 if node.has_meta('live_attachment_vertices'):node.remove_meta('live_attachment_vertices')
 if node.has_meta('skin_attachment_offsets'):node.remove_meta('skin_attachment_offsets')
 var arrays:Array=node.get_meta('skin_attachment_base_arrays');var shapes:Array=node.get_meta('skin_attachment_base_shapes',[]);var mesh=ArrayMesh.new();mesh.blend_shape_mode=Mesh.BLEND_SHAPE_MODE_NORMALIZED
 for i in node.mesh.get_blend_shape_count():mesh.add_blend_shape(node.mesh.get_blend_shape_name(i))
 mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,arrays,shapes,node.get_meta('groom_lods',{}),Mesh.ARRAY_FLAG_USE_DYNAMIC_UPDATE);mesh.surface_set_material(0,node.mesh.surface_get_material(0));node.mesh=mesh
 if node.has_meta('hair_mesh_layer'):node.set_meta('hair_layer_arrays',arrays);node.set_meta('hair_layer_base',node.get_meta('hair_layer_control_base'))
