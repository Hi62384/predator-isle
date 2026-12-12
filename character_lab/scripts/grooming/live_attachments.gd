extends RefCounted
## Immutable drag snapshots and pure worker deformation. No per-input mesh builds.
const D=preload('res://character_lab/scripts/sculpt/dense_surface.gd')
const Hair=preload('res://character_lab/scripts/grooming/hair_mesh_layers.gd')
static func capture(roots:Array,coarse:PackedVector3Array,dense:PackedVector3Array,dense_indices:PackedInt32Array=PackedInt32Array())->Dictionary:
 var records=[];var seen={}
 for root in roots:
  if not is_instance_valid(root):continue
  for node in root.find_children('*','MeshInstance3D',true,false):
   if seen.has(node.get_instance_id()) or node.mesh==null:continue
   seen[node.get_instance_id()]=true
   var arrays:Array=node.get_meta('skin_attachment_base_arrays',node.get_meta('groom_base_arrays',[]))
   if arrays.is_empty():continue
   var has_live=node.has_meta('live_attachment_vertices')
   var points:PackedVector3Array=node.get_meta('live_attachment_vertices',arrays[Mesh.ARRAY_VERTEX]).duplicate();var refs=[];var weights=[];var field='dense'
   if node.has_meta('skin_attachment_refs'):
    refs=node.get_meta('skin_attachment_refs');weights=node.get_meta('skin_attachment_weights')
    var fine:PackedVector3Array=node.get_meta('skin_attachment_offsets',PackedVector3Array())
    if not has_live and fine.size()==points.size():
     for i in points.size():points[i]+=fine[i]
   elif node.has_meta('root_vertex_indices'):
    field='coarse';var flat:PackedInt32Array=node.get_meta('root_vertex_indices');var ws:PackedFloat32Array=node.get_meta('root_vertex_weights')
    if flat.size()!=points.size()*3:continue
    for i in points.size():refs.append(flat.slice(i*3,i*3+3));weights.append(ws.slice(i*3,i*3+3))
   else:continue
   if refs.size()!=points.size():continue
   # Keep only the referenced attachment surface, not a full body copy per strand.
   var body:PackedVector3Array=dense if field=='dense' else coarse;var anchors=PackedVector3Array();anchors.resize(points.size());var valid=true
   for i in points.size():
    for j in refs[i].size():
     var vi=int(refs[i][j])
     if vi<0 or vi>=body.size():valid=false;break
     anchors[i]+=body[vi]*float(weights[i][j])
   if not valid:continue
   var dependencies={}
   for row in refs:
    for vi in row:dependencies[int(vi)]=body[int(vi)]
   var reverse={};var incident={};var mesh_indices:PackedInt32Array=arrays[Mesh.ARRAY_INDEX]
   for i in refs.size():
    for vi in refs[i]:
     if not reverse.has(int(vi)):reverse[int(vi)]=[]
     reverse[int(vi)].append(i)
   for f in range(0,mesh_indices.size(),3):
    for corner in 3:
     var vi:int=mesh_indices[f+corner]
     if not incident.has(vi):incident[vi]=[]
     incident[vi].append(f)
   var names=[];var shapes:Array=node.mesh.surface_get_blend_shape_arrays(0)
   for i in node.mesh.get_blend_shape_count():names.append(node.mesh.get_blend_shape_name(i))
   var stable_refs:Array=node.get_meta('brow_stable_refs',[]);var stable_weights:Array=node.get_meta('brow_stable_weights',[]);var stable_anchors=PackedVector3Array();var stable_dependencies={};var stable_reverse={}
   if stable_refs.size()==points.size():
    stable_anchors.resize(points.size())
    for i in stable_refs.size():
     for j in stable_refs[i].size():
      var vi=int(stable_refs[i][j]);stable_anchors[i]+=coarse[vi]*float(stable_weights[i][j]);stable_dependencies[vi]=coarse[vi]
      if not stable_reverse.has(vi):stable_reverse[vi]=[]
      stable_reverse[vi].append(i)
   var projection_indices=PackedInt32Array();var projection_dependencies={}
   if str(node.name)=='AuthoredBrows' and field=='dense':
    if dense_indices.is_empty():D.initialize();dense_indices=PackedInt32Array(D.data.indices)
    projection_indices=load('res://character_lab/scripts/grooming/brow_surface.gd').patch_indices(dense,dense_indices,points)
    for index in projection_indices:projection_dependencies[int(index)]=dense[index]
   var hair_asset=str(node.get_meta('hair_asset',''));var attachment_normals=Hair.normals(points,arrays[Mesh.ARRAY_INDEX])
   if not hair_asset.is_empty():attachment_normals=Hair.smooth_seam_normals(hair_asset,attachment_normals)
   records.append({'hair_asset':hair_asset,'projection_indices':projection_indices,'projection_dependencies':projection_dependencies,'root_expression_refs':node.get_meta('root_vertex_indices',PackedInt32Array()),'root_expression_weights':node.get_meta('root_vertex_weights',PackedFloat32Array()),'follow_all_expressions':node.get_meta('follow_all_expressions',false),'stable_refs':stable_refs,'stable_weights':stable_weights,'stable_anchors':stable_anchors,'stable_dependencies':stable_dependencies,'stable_reverse':stable_reverse,'arrays':arrays,'shape_names':names,'shapes':shapes,'material':node.mesh.surface_get_material(0),'lods':node.get_meta('groom_lods',{}),'reverse':reverse,'incident':incident,'previous_changed':{},'dependencies':dependencies,'id':node.get_instance_id(),'vertices':points,'normals':attachment_normals,'indices':arrays[Mesh.ARRAY_INDEX],'refs':refs,'weights':weights,'anchors':anchors,'field':field,'aabb':node.custom_aabb})
 var dense_dependencies={}
 for record in records:
  if record.field!='dense':continue
  for index in record.dependencies:dense_dependencies[int(index)]=true
  for index in record.projection_dependencies:dense_dependencies[int(index)]=true
 return {'records':records,'dense_dependencies':dense_dependencies}
static func prepare(snapshot:Dictionary,coarse:PackedVector3Array,dense:PackedVector3Array)->Array:
 var result=[]
 for record in snapshot.get('records',[]):
  var body:PackedVector3Array=dense if record.field=='dense' else coarse;var affected={}
  for vi in record.get('dependencies',{}):
   if body[vi]!=record.get('last_dependencies',record.dependencies)[vi]:
    for vertex in record.reverse[vi]:affected[vertex]=true
  for vi in record.get('stable_dependencies',{}):
   if coarse[vi]!=record.get('last_stable_dependencies',record.stable_dependencies)[vi]:
    for vertex in record.stable_reverse[vi]:affected[vertex]=true
  var latest_dependencies={};var latest_stable={}
  for vi in record.dependencies:latest_dependencies[vi]=body[vi]
  for vi in record.stable_dependencies:latest_stable[vi]=coarse[vi]
  record.last_dependencies=latest_dependencies;record.last_stable_dependencies=latest_stable
  var projection_changed=false;var next_projection={}
  for vi in record.get('projection_dependencies',{}):
   next_projection[vi]=dense[vi]
   if dense[vi]!=record.get('last_projection_dependencies',record.projection_dependencies)[vi]:projection_changed=true
  record.last_projection_dependencies=next_projection
  if projection_changed:
   for i in record.vertices.size():affected[i]=true
  if affected.is_empty():continue
  var points:PackedVector3Array=record.get('previous_vertices',record.vertices).duplicate()
  for i in affected:
   var anchor=Vector3.ZERO
   for j in record.refs[i].size():anchor+=body[int(record.refs[i][j])]*float(record.weights[i][j])
   var delta:Vector3=anchor-record.anchors[i]
   if record.stable_refs.size()==record.vertices.size() and not record.stable_refs[i].is_empty():
    var stable=Vector3.ZERO
    for j in record.stable_refs[i].size():stable+=coarse[int(record.stable_refs[i][j])]*float(record.stable_weights[i][j])
    var stable_delta:Vector3=stable-record.stable_anchors[i]
    delta.x=stable_delta.x;delta.y=stable_delta.y
   points[i]=record.vertices[i]+delta
  if not record.get('projection_indices',PackedInt32Array()).is_empty():load('res://character_lab/scripts/grooming/brow_surface.gd').clear_surface(dense,record.projection_indices,points,affected)
  var normal_indices={}
  for i in affected:
   for f in record.incident.get(i,[]):
    for corner in 3:normal_indices[int(record.indices[f+corner])]=true
  var normals:PackedVector3Array=record.get('previous_normals',record.normals).duplicate();var faces={}
  for i in normal_indices:
   var sum=Vector3.ZERO
   for f in record.incident.get(i,[]):
    if not faces.has(f):
     var a:int=record.indices[f];var b:int=record.indices[f+1];var c:int=record.indices[f+2]
     faces[f]=(points[c]-points[a]).cross(points[b]-points[a])
    sum+=faces[f]
   normals[i]=sum.normalized()
  if not str(record.get('hair_asset','')).is_empty():normals=Hair.smooth_seam_normals(record.hair_asset,normals,normal_indices)
  record.previous_vertices=points;record.previous_normals=normals
  result.append({'id':record.id,'vertices':points,'normals':normals,'changed':affected,'normal_changed':normal_indices})
 return result
static func apply(results:Array)->void:
 for result in results:
  var node=instance_from_id(int(result.id))
  if not is_instance_valid(node) or not node is MeshInstance3D or node.mesh==null:continue
  if node.mesh.surface_get_array_len(0)!=result.vertices.size():continue
  var changed:Dictionary=result.get('changed',{});var bounds=node.custom_aabb
  if not result.has('changed'):
   bounds=AABB(result.vertices[0],Vector3.ZERO)
   for i in result.vertices.size():changed[i]=true
  for i in changed:bounds=bounds.expand(result.vertices[i]+Vector3.ONE*.003).expand(result.vertices[i]-Vector3.ONE*.003)
  _sync_hair_authoring(node,result.vertices,result.normals,changed)
  node.set_meta('live_attachment_vertices',result.vertices);node.set_meta('live_attachment_normals',result.normals)
  D.upload_positions(node.mesh,result.vertices,changed);D.upload_normals(node.mesh,result.normals,result.get('normal_changed',changed));D.invalidate_skin_cache(node);node.custom_aabb=bounds
static func restore(snapshot:Dictionary)->void:
 apply(snapshot.get('records',[]))
 for record in snapshot.get('records',[]):
  var node=instance_from_id(int(record.id))
  if is_instance_valid(node) and node is MeshInstance3D:node.custom_aabb=record.aabb

static func finalize(snapshot:Dictionary,body_mesh:ArrayMesh=null)->Array:
 var result=[]
 for record in snapshot.get('records',[]):
  if not record.has('previous_vertices'):continue
  var arrays:Array=record.arrays.duplicate();arrays[Mesh.ARRAY_VERTEX]=record.previous_vertices;arrays[Mesh.ARRAY_NORMAL]=record.previous_normals
  var shapes=[]
  for original in record.shapes:
   var shape:Array=original.duplicate();var vertices:PackedVector3Array=original[Mesh.ARRAY_VERTEX].duplicate()
   for i in vertices.size():vertices[i]+=record.previous_vertices[i]-record.vertices[i]
   shape[Mesh.ARRAY_VERTEX]=vertices
   shape[Mesh.ARRAY_NORMAL]=Hair.normals(vertices,record.indices)
   shapes.append(shape)
  var names:Array=record.shape_names
  if body_mesh!=null and not record.get('root_expression_refs',PackedInt32Array()).is_empty():
   var action_data=load('res://character_lab/scripts/grooming/groom_builder.gd')._root_expression_shapes(arrays,body_mesh,record.root_expression_refs,record.root_expression_weights,bool(record.get('follow_all_expressions',false)))
   shapes=action_data.shapes;names=action_data.names
  if not str(record.get('hair_asset','')).is_empty():
   for shape in shapes:shape[Mesh.ARRAY_NORMAL]=Hair.smooth_seam_normals(record.hair_asset,shape[Mesh.ARRAY_NORMAL])
  var mesh=ArrayMesh.new();mesh.blend_shape_mode=Mesh.BLEND_SHAPE_MODE_NORMALIZED
  for name_ in names:mesh.add_blend_shape(name_)
  mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,arrays,shapes,record.lods,Mesh.ARRAY_FLAG_USE_DYNAMIC_UPDATE)
  mesh.surface_set_material(0,record.material)
  var base_shapes=[]
  for original in shapes:
   var shape:Array=original.duplicate();var points:PackedVector3Array=original[Mesh.ARRAY_VERTEX].duplicate();var normals:PackedVector3Array=original[Mesh.ARRAY_NORMAL].duplicate()
   for i in points.size():
    points[i]+=record.arrays[Mesh.ARRAY_VERTEX][i]-record.previous_vertices[i]
    normals[i]=(normals[i]+record.arrays[Mesh.ARRAY_NORMAL][i]-record.previous_normals[i]).normalized()
   shape[Mesh.ARRAY_VERTEX]=points;shape[Mesh.ARRAY_NORMAL]=normals;base_shapes.append(shape)
  result.append({'id':record.id,'mesh':mesh,'vertices':record.previous_vertices,'normals':record.previous_normals,'base_shapes':base_shapes})
 return result
static func commit_final(results:Array)->void:
 for result in results:
  var node=instance_from_id(int(result.id))
  if is_instance_valid(node) and node is MeshInstance3D:
   node.mesh=result.mesh
   node.set_meta('skin_attachment_base_shapes',result.base_shapes);node.set_meta('live_attachment_normals',result.normals)
   if node.mesh.get_blend_shape_count()>0:node.set_meta('expression_source_pending',false)
   _sync_hair_authoring(node,result.vertices,result.normals,{});node.set_meta('live_attachment_vertices',result.vertices)

static func _sync_hair_authoring(node:MeshInstance3D,points:PackedVector3Array,normals:PackedVector3Array,changed:Dictionary)->void:
 if not node.has_meta('hair_layer_arrays'):return
 var arrays:Array=node.get_meta('hair_layer_arrays').duplicate();var previous:PackedVector3Array=arrays[Mesh.ARRAY_VERTEX]
 if previous.size()!=points.size():return
 var selected=changed.keys() if not changed.is_empty() else range(points.size())
 var roots:PackedVector3Array=node.get_meta('skin_anchor_positions',PackedVector3Array()).duplicate()
 var base:PackedVector3Array=node.get_meta('hair_layer_base').duplicate();var control:PackedVector3Array=node.get_meta('hair_layer_control_base').duplicate()
 var attachment:Array=node.get_meta('skin_attachment_base_arrays',arrays).duplicate();var unfit:PackedVector3Array=attachment[Mesh.ARRAY_VERTEX].duplicate()
 for i in selected:
  var delta:Vector3=points[i]-previous[i];base[i]+=delta;control[i]+=delta;unfit[i]+=delta
  if roots.size()==points.size():roots[i]+=delta
 arrays[Mesh.ARRAY_VERTEX]=points;arrays[Mesh.ARRAY_NORMAL]=normals;attachment[Mesh.ARRAY_VERTEX]=unfit;attachment[Mesh.ARRAY_NORMAL]=normals
 if roots.size()==points.size():node.set_meta('skin_anchor_positions',roots)
 node.set_meta('hair_layer_arrays',arrays);node.set_meta('hair_layer_base',base);node.set_meta('hair_layer_control_base',control);node.set_meta('skin_attachment_base_arrays',attachment)
 node.set_meta('hair_layer_revision',int(node.get_meta('hair_layer_revision',0))+1)
 if node.has_meta('hair_pick_grid'):
  var affected=changed.duplicate()
  if affected.is_empty():
   for i in selected:affected[i]=true
  node.get_meta('hair_pick_grid').update(points,affected)
