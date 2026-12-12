extends RefCounted
## CPU cached subdivision of a complete absolute-expression mesh. Worker-only preparation.
static func build(snapshot:Dictionary)->Dictionary:
 var cancelled:Callable=snapshot.get('cancelled',Callable())
 if cancelled.is_valid() and cancelled.call():return {'cancelled':true}
 var started=Time.get_ticks_usec();var D=load('res://character_lab/scripts/sculpt/dense_surface.gd');D.initialize()
 var coarse:Array=snapshot.arrays;var arrays=D.prepare_attributes(coarse);var previous:Dictionary=snapshot.get('previous',{});var reuse=not previous.is_empty() and bool(previous.get('coarse_field_current',true)) and previous.get('quality',4)==snapshot.get('quality',4) and previous.get('coarse_vertices',PackedVector3Array())==coarse[Mesh.ARRAY_VERTEX] and previous.get('detail_hash',-1)==hash(snapshot.get('detail',{})) and previous.get('visibility_key',hash([snapshot.visible_indices,bool(snapshot.get('strict_visibility',false))]))==hash([snapshot.visible_indices,bool(snapshot.get('strict_visibility',false))])
 var vertices:PackedVector3Array=previous.fine_base_vertices.duplicate() if reuse else D.evaluate(coarse[Mesh.ARRAY_VERTEX]);var normals:PackedVector3Array=previous.fine_base_normals.duplicate() if reuse else D.evaluate(coarse[Mesh.ARRAY_NORMAL])
 var required:Dictionary=previous.get('required_indices',{}) if reuse else {}
 if not reuse:
  for i in normals.size():normals[i]=normals[i].normalized()
 arrays[Mesh.ARRAY_VERTEX]=vertices;arrays[Mesh.ARRAY_NORMAL]=normals
 # Low-quality expressions use compact render buffers. Saved fine strokes
 # additionally retain the full authored normal-support halo; authoring data
 # and explicit quality-4 export remain full resolution.
 if int(snapshot.get('quality',4))<4:
  if load('res://character_lab/scripts/sculpt/dense_detail_kernel.gd').enabled(snapshot.get('detail',{})):return _build_compact_fine(snapshot,arrays,previous,reuse,started)
  return _build_compact(snapshot,arrays,previous,reuse,started)
 var shapes=[];var map=snapshot.normal_map
 for shape in snapshot.shapes:
  if cancelled.is_valid() and cancelled.call():return {'cancelled':true}
  var changed={};var normal_changed={}
  for i in coarse[Mesh.ARRAY_VERTEX].size():
   if shape[Mesh.ARRAY_VERTEX][i]!=coarse[Mesh.ARRAY_VERTEX][i]:changed[int(map[i])]=true
   if shape[Mesh.ARRAY_NORMAL][i]!=coarse[Mesh.ARRAY_NORMAL][i]:normal_changed[int(map[i])]=true
  var positions=D.local_vertices(shape[Mesh.ARRAY_VERTEX],vertices,changed,required);var ns=D.local_vertices(shape[Mesh.ARRAY_NORMAL],normals,normal_changed,required)
  for i in ns.changed:ns.vertices[i]=ns.vertices[i].normalized()
  var target=[];target.resize(Mesh.ARRAY_MAX);target[Mesh.ARRAY_VERTEX]=positions.vertices;target[Mesh.ARRAY_NORMAL]=ns.vertices;shapes.append(target)
 var fine_base_vertices=vertices.duplicate();var fine_base_normals=normals.duplicate();var K=load('res://character_lab/scripts/sculpt/dense_detail_kernel.gd');K.initialize()
 var head_detail=false
 var detail=snapshot.get('detail',{'version':1,'active':0,'layers':[]})
 if K.enabled(detail):
  var changed=K.local_sum(detail)
  for w in changed:
   if K.canonical(w).y>1.4 and changed[w]!=Vector3.ZERO:head_detail=true;break
  vertices=K.apply(vertices,normals,detail);normals=K.update_normals(vertices,normals,changed);arrays[Mesh.ARRAY_VERTEX]=vertices;arrays[Mesh.ARRAY_NORMAL]=normals
  var affected={}
  for w in changed:
   for index in K.duplicates[w]:affected[index]=true
  var normal_affected={}
  for face in K.local_faces(changed):
   for corner in 3:
    var w=int(K.data.normal_vertex_map[int(K.data.indices[face+corner])])
    for index in K.duplicates[w]:normal_affected[index]=true
  # Fine strokes retain their interactive local upload path. Once the worker
  # refines, carry existing expression offsets through the edited normal frame
  # instead of leaving lid/lip actions pointing along the pre-sculpt surface.
  var rotations={}
  if head_detail:
   for index in normal_affected:
    var old_normal:Vector3=fine_base_normals[index].normalized();var new_normal:Vector3=normals[index].normalized()
    if old_normal.length_squared()>.5 and new_normal.length_squared()>.5 and old_normal.dot(new_normal)>-.7:rotations[index]=Basis(Quaternion(old_normal,new_normal))
  for shape in shapes:
   if cancelled.is_valid() and cancelled.call():return {'cancelled':true}
   for index in affected:shape[Mesh.ARRAY_VERTEX][index]+=vertices[index]-fine_base_vertices[index]
   for index in normal_affected:
    if rotations.has(index):
     var rotation:Basis=rotations[index]
     var neutral:Vector3=vertices[index] if affected.has(index) else fine_base_vertices[index]
     shape[Mesh.ARRAY_VERTEX][index]=vertices[index]+rotation*(shape[Mesh.ARRAY_VERTEX][index]-neutral)
     shape[Mesh.ARRAY_NORMAL][index]=(rotation*shape[Mesh.ARRAY_NORMAL][index]).normalized()
    else:shape[Mesh.ARRAY_NORMAL][index]=(shape[Mesh.ARRAY_NORMAL][index]+normals[index]-fine_base_normals[index]).normalized()
   var moved_groups=changed.duplicate()
   for index in normal_affected:moved_groups[int(K.data.normal_vertex_map[index])]=true
   shape[Mesh.ARRAY_NORMAL]=K.update_normals(shape[Mesh.ARRAY_VERTEX],shape[Mesh.ARRAY_NORMAL],moved_groups)

 if cancelled.is_valid() and cancelled.call():return {'cancelled':true}
 var indices:PackedInt32Array=D.visible_topology(snapshot.visible_indices,bool(snapshot.get('strict_visibility',false)))
 var lods:Dictionary={}
 if reuse:lods=previous.get('lods',{})
 else:
  var canonical=PackedVector3Array();canonical.resize(vertices.size())
  for i in canonical.size():canonical[i]=K.canonical(int(K.data.normal_vertex_map[i]))
  lods=load('res://character_lab/scripts/sculpt/dense_lods.gd').build(vertices,indices,D.data.normal_map,canonical,bool(snapshot.get('strict_visibility',false)))
 var quality=clampi(int(snapshot.get("quality",4)),0,4)
 var shown_indices:PackedInt32Array=indices if quality==4 else lods.get(float(quality+1),indices)
 if not snapshot.get("preview_indices",PackedInt32Array()).is_empty():shown_indices=snapshot.preview_indices
 var display=arrays.duplicate();display[Mesh.ARRAY_INDEX]=shown_indices;var display_shapes=shapes;var render_ids=PackedInt32Array()
 if quality<4:
  var packed=load('res://character_lab/scripts/sculpt/dense_preview_buffer.gd').pack(arrays,shapes,shown_indices);display=packed.arrays;display_shapes=packed.shapes;render_ids=packed.ids
 var mesh=ArrayMesh.new();mesh.blend_shape_mode=Mesh.BLEND_SHAPE_MODE_NORMALIZED
 for name_ in snapshot.names:mesh.add_blend_shape(name_)
 mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,display,display_shapes,{},Mesh.ARRAY_FLAG_USE_DYNAMIC_UPDATE);mesh.surface_set_material(0,snapshot.material)
 var spatial=load('res://character_lab/scripts/sculpt/dense_spatial.gd').new();spatial.initialize(vertices,shown_indices if quality<4 else PackedInt32Array());spatial.set_topology(shown_indices)
 return {'strict_visibility':bool(snapshot.get('strict_visibility',false)),'visibility_key':hash([snapshot.visible_indices,bool(snapshot.get('strict_visibility',false))]),'coarse_normal_map':snapshot.normal_map,'render_arrays':display,'render_ids':render_ids,'full_field_current':not reuse or quality==4,'required_indices':required,'quality':quality,'full_visible_indices':indices,'detail_hash':hash(detail),'coarse_normals':coarse[Mesh.ARRAY_NORMAL],'lods':lods,'head_detail':head_detail,'coarse_vertices':coarse[Mesh.ARRAY_VERTEX],'spatial':spatial,'mesh':mesh,'visible_indices':shown_indices,'arrays':arrays,'shapes':shapes,'fine_base_vertices':fine_base_vertices,'fine_base_normals':fine_base_normals,'worker_ms':(Time.get_ticks_usec()-started)/1000.}

static func _build_compact_fine(snapshot:Dictionary,arrays:Array,previous:Dictionary,reuse:bool,started:int)->Dictionary:
 var D=load('res://character_lab/scripts/sculpt/dense_surface.gd');var K=load('res://character_lab/scripts/sculpt/dense_detail_kernel.gd');K.initialize()
 var cancelled:Callable=snapshot.get('cancelled',Callable());var coarse:Array=snapshot.arrays;var map:Array=snapshot.normal_map
 var vertices:PackedVector3Array=arrays[Mesh.ARRAY_VERTEX];var normals:PackedVector3Array=arrays[Mesh.ARRAY_NORMAL]
 # A retained slider preview can have stale off-screen entries. Complete the
 # neutral authoring field ONCE, never once per expression. Garments, brush
 # candidates, attachments and export retain their stable full dense IDs.
 if reuse and not bool(previous.get('full_field_current',false)):
  vertices=D.evaluate(coarse[Mesh.ARRAY_VERTEX]);normals=D.evaluate(coarse[Mesh.ARRAY_NORMAL])
  for i in normals.size():normals[i]=normals[i].normalized()
 var fine_base_vertices:PackedVector3Array=vertices;var fine_base_normals:PackedVector3Array=normals
 var detail:Dictionary=snapshot.get('detail',{});var changed:Dictionary=K.local_sum(detail);var head_detail=false
 for w in changed:
  if K.canonical(w).y>1.4 and changed[w]!=Vector3.ZERO:head_detail=true;break
 vertices=K.apply(vertices,normals,detail);normals=K.update_normals(vertices,normals,changed)
 arrays[Mesh.ARRAY_VERTEX]=vertices;arrays[Mesh.ARRAY_NORMAL]=normals
 if cancelled.is_valid() and cancelled.call():return {'cancelled':true}
 var indices:PackedInt32Array=D.visible_topology(snapshot.visible_indices,bool(snapshot.get('strict_visibility',false)));var lods:Dictionary={}
 if reuse and previous.get('full_visible_indices',PackedInt32Array())==indices:lods=previous.get('lods',{})
 else:
  var canonical=PackedVector3Array();canonical.resize(vertices.size())
  for i in canonical.size():canonical[i]=K.canonical(int(K.data.normal_vertex_map[i]))
  lods=load('res://character_lab/scripts/sculpt/dense_lods.gd').build(vertices,indices,D.data.normal_map,canonical,bool(snapshot.get('strict_visibility',false)))
 var quality=clampi(int(snapshot.get('quality',4)),0,4)
 var shown_indices:PackedInt32Array=lods.get(float(quality+1),indices)
 if not snapshot.get('preview_indices',PackedInt32Array()).is_empty():shown_indices=snapshot.preview_indices
 var packed=load('res://character_lab/scripts/sculpt/dense_preview_buffer.gd').pack(arrays,[],shown_indices)
 var display:Array=packed.arrays;var render_ids:PackedInt32Array=packed.ids
 # Match the full path exactly: fine normals touch one ring, expression
 # transport then recomputes the next ring. Accumulate from ALL full-topology
 # incident triangles, not the simplified display triangles or one UV chart.
 var normal_affected={};var recomputed={}
 for face in K.local_faces(changed):
  for corner in 3:normal_affected[int(K.data.normal_vertex_map[int(K.data.indices[face+corner])])]=true
 for face in K.local_faces(normal_affected):
  for corner in 3:recomputed[int(K.data.normal_vertex_map[int(K.data.indices[face+corner])])]=true
 var normal_targets={};var support_ids:PackedInt32Array=render_ids.duplicate();var support_reverse:Dictionary=packed.reverse.duplicate()
 for index in render_ids:
  var w=int(K.data.normal_vertex_map[index])
  if not recomputed.has(w):continue
  if not normal_targets.has(w):normal_targets[w]=[]
  normal_targets[w].append(int(packed.reverse[index]))
 for w in normal_targets:
  for face in K.incident[w]:
   for corner in 3:
    var index=int(K.data.indices[face+corner])
    if not support_reverse.has(index):support_reverse[index]=support_ids.size();support_ids.append(index)
 var support_base=PackedVector3Array();support_base.resize(support_ids.size());var patches={};var rotations={};var required={}
 for i in support_ids.size():
  var index=int(support_ids[i]);var w=int(K.data.normal_vertex_map[index]);required[index]=true;support_base[i]=fine_base_vertices[index]
  if changed.has(w):patches[i]=vertices[index]-fine_base_vertices[index]
  if head_detail and normal_affected.has(w):
   var old_normal:Vector3=fine_base_normals[index].normalized();var new_normal:Vector3=normals[index].normalized()
   if old_normal.length_squared()>.5 and new_normal.length_squared()>.5 and old_normal.dot(new_normal)>-.7:rotations[i]=Basis(Quaternion(old_normal,new_normal))
 var shapes=[]
 for shape in snapshot.shapes:
  if cancelled.is_valid() and cancelled.call():return {'cancelled':true}
  var position_changed={};var normal_changed={}
  for i in coarse[Mesh.ARRAY_VERTEX].size():
   if shape[Mesh.ARRAY_VERTEX][i]!=coarse[Mesh.ARRAY_VERTEX][i]:position_changed[int(map[i])]=true
   if shape[Mesh.ARRAY_NORMAL][i]!=coarse[Mesh.ARRAY_NORMAL][i]:normal_changed[int(map[i])]=true
  var p=D.compact_vertices(shape[Mesh.ARRAY_VERTEX],support_base,position_changed,support_reverse)
  var n=D.compact_vertices(shape[Mesh.ARRAY_NORMAL],display[Mesh.ARRAY_NORMAL],normal_changed,packed.reverse)
  for i in n.changed:n.vertices[i]=n.vertices[i].normalized()
  for i in patches:p.vertices[i]+=patches[i]
  for i in rotations:
   var index=int(support_ids[i]);var neutral:Vector3=vertices[index] if patches.has(i) else fine_base_vertices[index]
   p.vertices[i]=vertices[index]+(rotations[i] as Basis)*(p.vertices[i]-neutral)
  for w in normal_targets:
   var normal=Vector3.ZERO
   for face in K.incident[w]:
    var a:int=support_reverse[int(K.data.indices[face])];var b:int=support_reverse[int(K.data.indices[face+1])];var c:int=support_reverse[int(K.data.indices[face+2])]
    normal+=(p.vertices[c]-p.vertices[a]).cross(p.vertices[b]-p.vertices[a])
   normal=normal.normalized()
   for i in normal_targets[w]:n.vertices[i]=normal
  var target=[];target.resize(Mesh.ARRAY_MAX);target[Mesh.ARRAY_VERTEX]=p.vertices.slice(0,render_ids.size());target[Mesh.ARRAY_NORMAL]=n.vertices;shapes.append(target)
 if cancelled.is_valid() and cancelled.call():return {'cancelled':true}
 if quality<2:load('res://character_lab/scripts/sculpt/preview_normals.gd').prepare(display,render_ids,shapes)
 var mesh=ArrayMesh.new();mesh.blend_shape_mode=Mesh.BLEND_SHAPE_MODE_NORMALIZED
 for name_ in snapshot.names:mesh.add_blend_shape(name_)
 mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,display,shapes,{},Mesh.ARRAY_FLAG_USE_DYNAMIC_UPDATE);mesh.surface_set_material(0,snapshot.material)
 # Display topology controls picking; full current neutral data supplies fine
 # brush candidates even if an edge vertex is omitted by the display LOD.
 var spatial=load('res://character_lab/scripts/sculpt/dense_spatial.gd').new();spatial.initialize(vertices);spatial.set_topology(shown_indices)
 return {'strict_visibility':bool(snapshot.get('strict_visibility',false)),'visibility_key':hash([snapshot.visible_indices,bool(snapshot.get('strict_visibility',false))]),'coarse_normal_map':snapshot.normal_map,'render_arrays':display,'render_ids':render_ids,'full_field_current':true,'required_indices':required,'quality':quality,'full_visible_indices':indices,'detail_hash':hash(detail),'coarse_normals':coarse[Mesh.ARRAY_NORMAL],'lods':lods,'head_detail':head_detail,'coarse_vertices':coarse[Mesh.ARRAY_VERTEX],'spatial':spatial,'mesh':mesh,'visible_indices':shown_indices,'arrays':arrays,'shapes':shapes,'shape_vertex_ids':render_ids,'fine_base_vertices':fine_base_vertices,'fine_base_normals':fine_base_normals,'worker_ms':(Time.get_ticks_usec()-started)/1000.}

static func _build_compact(snapshot:Dictionary,arrays:Array,previous:Dictionary,reuse:bool,started:int)->Dictionary:
 var D=load('res://character_lab/scripts/sculpt/dense_surface.gd');var K=load('res://character_lab/scripts/sculpt/dense_detail_kernel.gd');K.initialize()
 var cancelled:Callable=snapshot.get('cancelled',Callable());var coarse:Array=snapshot.arrays;var map:Array=snapshot.normal_map
 var vertices:PackedVector3Array=arrays[Mesh.ARRAY_VERTEX];var normals:PackedVector3Array=arrays[Mesh.ARRAY_NORMAL]
 var indices:PackedInt32Array=D.visible_topology(snapshot.visible_indices,bool(snapshot.get('strict_visibility',false)));var lods:Dictionary={}
 if reuse and previous.get('full_visible_indices',PackedInt32Array())==indices:lods=previous.get('lods',{})
 else:
  var canonical=PackedVector3Array();canonical.resize(vertices.size())
  for i in canonical.size():canonical[i]=K.canonical(int(K.data.normal_vertex_map[i]))
  lods=load('res://character_lab/scripts/sculpt/dense_lods.gd').build(vertices,indices,D.data.normal_map,canonical,bool(snapshot.get('strict_visibility',false)))
 var quality=clampi(int(snapshot.get('quality',4)),0,4)
 var shown_indices:PackedInt32Array=lods.get(float(quality+1),indices)
 if not snapshot.get('preview_indices',PackedInt32Array()).is_empty():shown_indices=snapshot.preview_indices
 var packed=load('res://character_lab/scripts/sculpt/dense_preview_buffer.gd').pack(arrays,[],shown_indices)
 var display:Array=packed.arrays;var shapes=[];var required={}
 for index in packed.ids:required[int(index)]=true
 for shape in snapshot.shapes:
  if cancelled.is_valid() and cancelled.call():return {'cancelled':true}
  var changed={};var normal_changed={}
  for i in coarse[Mesh.ARRAY_VERTEX].size():
   if shape[Mesh.ARRAY_VERTEX][i]!=coarse[Mesh.ARRAY_VERTEX][i]:changed[int(map[i])]=true
   if shape[Mesh.ARRAY_NORMAL][i]!=coarse[Mesh.ARRAY_NORMAL][i]:normal_changed[int(map[i])]=true
  var p=D.compact_vertices(shape[Mesh.ARRAY_VERTEX],display[Mesh.ARRAY_VERTEX],changed,packed.reverse)
  var n=D.compact_vertices(shape[Mesh.ARRAY_NORMAL],display[Mesh.ARRAY_NORMAL],normal_changed,packed.reverse)
  for i in n.changed:n.vertices[i]=n.vertices[i].normalized()
  var target=[];target.resize(Mesh.ARRAY_MAX);target[Mesh.ARRAY_VERTEX]=p.vertices;target[Mesh.ARRAY_NORMAL]=n.vertices;shapes.append(target)
 if cancelled.is_valid() and cancelled.call():return {'cancelled':true}
 if quality<2:load('res://character_lab/scripts/sculpt/preview_normals.gd').prepare(display,packed.ids,shapes)
 var mesh=ArrayMesh.new();mesh.blend_shape_mode=Mesh.BLEND_SHAPE_MODE_NORMALIZED
 for name_ in snapshot.names:mesh.add_blend_shape(name_)
 mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,display,shapes,{},Mesh.ARRAY_FLAG_USE_DYNAMIC_UPDATE);mesh.surface_set_material(0,snapshot.material)
 var spatial=load('res://character_lab/scripts/sculpt/dense_spatial.gd').new();spatial.initialize(vertices);spatial.set_topology(shown_indices)
 return {'strict_visibility':bool(snapshot.get('strict_visibility',false)),'visibility_key':hash([snapshot.visible_indices,bool(snapshot.get('strict_visibility',false))]),'coarse_normal_map':snapshot.normal_map,'render_arrays':display,'render_ids':packed.ids,'full_field_current':not reuse or bool(previous.get('full_field_current',false)),'required_indices':required,'quality':quality,'full_visible_indices':indices,'detail_hash':hash(snapshot.get('detail',{})),'coarse_normals':coarse[Mesh.ARRAY_NORMAL],'lods':lods,'head_detail':false,'coarse_vertices':coarse[Mesh.ARRAY_VERTEX],'spatial':spatial,'mesh':mesh,'visible_indices':shown_indices,'arrays':arrays,'shapes':shapes,'shape_vertex_ids':packed.ids,'fine_base_vertices':vertices,'fine_base_normals':normals,'worker_ms':(Time.get_ticks_usec()-started)/1000.}

# Shape drags retain dense topology/UVs/bones/LODs and evaluate only stencils
# reached by changed coarse welded positions or their normal halo.
static func update(snapshot:Dictionary,previous:Dictionary)->Dictionary:
 var strict_visibility=bool(snapshot.get('strict_visibility',previous.get('strict_visibility',false)))
 var visibility_key=int(previous.get('visibility_key',0))
 if snapshot.has('visible_indices'):
  visibility_key=hash([snapshot.visible_indices,strict_visibility])
  if previous.get('visibility_key',visibility_key)!=visibility_key:return build(snapshot)
 else:strict_visibility=bool(previous.get('strict_visibility',false)) # Retained local-update API may omit topology.
 var D=load('res://character_lab/scripts/sculpt/dense_surface.gd');var K=load('res://character_lab/scripts/sculpt/dense_detail_kernel.gd')
 var coarse:Array=snapshot.arrays;var map:Array=snapshot.normal_map;var positions={};var normal_groups={}
 var coarse_changes:Dictionary=snapshot.get('coarse_changes',{})
 for i in (coarse_changes.positions if coarse_changes.has('positions') else range(coarse[Mesh.ARRAY_VERTEX].size())):
  if coarse[Mesh.ARRAY_VERTEX][i]!=previous.coarse_vertices[i]:positions[int(map[i])]=true
 for i in (coarse_changes.normals if coarse_changes.has('normals') else range(coarse[Mesh.ARRAY_NORMAL].size())):
  if coarse[Mesh.ARRAY_NORMAL][i]!=previous.coarse_normals[i]:normal_groups[int(map[i])]=true
 var evaluation:Dictionary=snapshot.get('preview_evaluation',{})
 var required:Dictionary=evaluation.dense if not evaluation.is_empty() else evaluation_support(previous,snapshot.get('attachment_indices',{}),snapshot.get('detail',{}))
 var p=D.local_vertices(coarse[Mesh.ARRAY_VERTEX],previous.fine_base_vertices,positions,required)
 var normal_required:Dictionary=evaluation.normal_dense if not evaluation.is_empty() else required
 var n={'vertices':previous.fine_base_normals,'changed':{}} if not evaluation.is_empty() and normal_required.is_empty() else D.local_vertices(coarse[Mesh.ARRAY_NORMAL],previous.fine_base_normals,normal_groups,normal_required)
 for i in n.changed.keys():
  n.vertices[i]=n.vertices[i].normalized()
  if n.vertices[i]==previous.fine_base_normals[i]:n.changed.erase(i)
 var sums=K.local_sum(snapshot.get('detail',{}));var changed_welds={};var position_changed={}
 var vertices:PackedVector3Array;var normals:PackedVector3Array
 # Both current layers and the retained authoring buffers must prove that no
 # fine relief is present. Clearing/disabling a prior sculpt never qualifies.
 # Keep authored and fine-base packed buffers independent for later strokes.
 var no_fine=sums.is_empty() and previous.get('detail_hash',-1)==hash(snapshot.get('detail',{})) and previous.arrays[Mesh.ARRAY_VERTEX]==previous.fine_base_vertices and previous.arrays[Mesh.ARRAY_NORMAL]==previous.fine_base_normals
 if no_fine:
  vertices=p.vertices.duplicate();normals=n.vertices.duplicate();position_changed=p.changed.duplicate()
  for i in position_changed:changed_welds[int(K.data.normal_vertex_map[i])]=true
 else:
  vertices=previous.arrays[Mesh.ARRAY_VERTEX].duplicate()
  normals=previous.arrays[Mesh.ARRAY_NORMAL].duplicate()
  var affected=p.changed.duplicate()
  for i in n.changed:affected[i]=true
  for i in affected:
   var w=int(K.data.normal_vertex_map[i])
   vertices[i]=p.vertices[i]
   if sums.has(w):vertices[i]+=K.Frames.frame(n.vertices[i])*sums[w].limit_length(K.limit(w))
   if vertices[i]!=previous.arrays[Mesh.ARRAY_VERTEX][i]:position_changed[i]=true;changed_welds[w]=true
  for i in n.changed:normals[i]=n.vertices[i]
  if not sums.is_empty():
   var fine_changed:Dictionary=sums if not evaluation.is_empty() else changed_welds
   normals=K.update_normals(vertices,normals,fine_changed)
   for face in K.local_faces(fine_changed):
    for corner in 3:
     for i in K.duplicates[int(K.data.normal_vertex_map[int(K.data.indices[face+corner])])]:n.changed[i]=true
  for i in n.changed.keys():
   if normals[i]==previous.arrays[Mesh.ARRAY_NORMAL][i]:n.changed.erase(i)
 var arrays:Array=previous.arrays.duplicate();arrays[Mesh.ARRAY_VERTEX]=vertices;arrays[Mesh.ARRAY_NORMAL]=normals
 var low_normals={}
 if int(previous.get('quality',4))<2:low_normals=load('res://character_lab/scripts/sculpt/preview_normals.gd').evaluate(vertices,previous.get('preview_normal_field',normals),previous.visible_indices,D.data.normal_map,position_changed if previous.has('preview_normal_field') else null)
 return {'strict_visibility':strict_visibility,'visibility_key':visibility_key,'preview_normal_field':low_normals.get('normals',PackedVector3Array()),'coarse_field_current':evaluation.is_empty(),'preview_normals':low_normals,'full_field_current':int(previous.get('quality',4))==4,'required_indices':required,'quality':int(previous.get('quality',4)),'incremental':true,'arrays':arrays,'coarse_vertices':coarse[Mesh.ARRAY_VERTEX],'coarse_normals':coarse[Mesh.ARRAY_NORMAL],'fine_base_vertices':p.vertices,'fine_base_normals':n.vertices,'position_changed':position_changed,'normal_changed':n.changed,'changed_welds':changed_welds,'head_detail':previous.head_detail,'detail_hash':previous.detail_hash}

static var support_cache:Dictionary={}
static func evaluation_support(previous:Dictionary,attachment_indices:Dictionary,detail:Dictionary)->Dictionary:
 if int(previous.get('quality',4))==4:return {}
 var signature=hash([previous.get('visible_indices',PackedInt32Array()),previous.get('garment_indices',{}),attachment_indices,detail])
 if support_cache.has(signature):return support_cache[signature]
 var K=load('res://character_lab/scripts/sculpt/dense_detail_kernel.gd');K.initialize();var required={}
 for i in previous.get('visible_indices',PackedInt32Array()):required[int(i)]=true
 # Garment projection needs only its actual anchor entries, not the entire cage.
 for i in previous.get('garment_indices',{}):required[int(i)]=true
 for i in attachment_indices:required[int(i)]=true
 # A normal halo for existing fine strokes retains their relief and seam normals.
 var sums=K.local_sum(detail)
 for face in K.local_faces(sums):
  for corner in 3:
   var w=int(K.data.normal_vertex_map[int(K.data.indices[face+corner])])
   for i in K.duplicates[w]:required[int(i)]=true
 if support_cache.size()>=6:support_cache.erase(support_cache.keys()[0])
 support_cache[signature]=required
 return required
