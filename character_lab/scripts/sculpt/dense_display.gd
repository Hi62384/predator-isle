extends RefCounted
## Dense display companion: retains the authoritative coarse cage for serialization.
## Call install/update only on main thread; preparation is dense_refiner worker work.
var node:MeshInstance3D
var arrays:Array
var spatial
var garments=[]
var clothing_owner:WeakRef
var field_revision:int=0
var attachments=[]
var covered_welds={}
var expression_mesh:ArrayMesh
var lods:Dictionary={}
var head_detail=false
var neutral_cache_enabled=true
var edit_mesh:ArrayMesh
var strict_visibility=false
var visibility_key:int=0
var quality:int=4
var full_field_current=true
var coarse_field_current=true
var required_indices:Dictionary={}
var render_arrays:Array=[]
var render_ids=PackedInt32Array()
var render_reverse:Dictionary={}
var coarse_normal_map:Array=[]
var full_visible_indices:PackedInt32Array
var visible_indices:PackedInt32Array
var source:MeshInstance3D
var detail_hash:int=0
var preview_normal_field=PackedVector3Array()
var coarse_normals:PackedVector3Array
var coarse_vertices:PackedVector3Array
var fine_base_vertices:PackedVector3Array
var fine_base_normals:PackedVector3Array
func install(body:MeshInstance3D,result:Dictionary)->void:
 render_arrays=result.get("render_arrays",result.arrays);render_ids=result.get("render_ids",PackedInt32Array());coarse_normal_map=result.get("coarse_normal_map",[])
 for i in render_ids.size():render_reverse[int(render_ids[i])]=i
 strict_visibility=bool(result.get("strict_visibility",false));visibility_key=int(result.get("visibility_key",0))
 full_field_current=bool(result.get("full_field_current",true));required_indices=result.get("required_indices",{})
 quality=int(result.get("quality",4));full_visible_indices=result.get("full_visible_indices",result.visible_indices)
 source=body;arrays=result.arrays;coarse_vertices=result.coarse_vertices;expression_mesh=result.mesh;visible_indices=result.visible_indices;fine_base_vertices=result.fine_base_vertices;fine_base_normals=result.fine_base_normals
 detail_hash=int(result.get("detail_hash",0));coarse_normals=result.get("coarse_normals",PackedVector3Array())
 if quality<2:
  preview_normal_field=arrays[Mesh.ARRAY_NORMAL].duplicate()
  for i in render_ids.size():preview_normal_field[render_ids[i]]=render_arrays[Mesh.ARRAY_NORMAL][i]
 lods=result.get("lods",{})
 head_detail=result.get("head_detail",false)
 spatial=result.spatial
 node=MeshInstance3D.new();node.name='DenseSkinPreview';body.get_parent().add_child(node);node.transform=body.transform;node.skeleton=body.skeleton;node.skin=body.skin;node.mesh=result.mesh;node.material_override=body.material_override;body.visible=false
 load("res://character_lab/scripts/sculpt/dense_surface.gd").upload_normals(node.mesh,render_arrays[Mesh.ARRAY_NORMAL],{}) # Prime packed upload buffer before interaction.
 _fit_underwear_initial()
 field_revision+=1
 _fit_clothing_initial()
 if not result.get("skip_attachment_fit",false):_fit_head_initial()
func sync_pose()->void:
 if not is_instance_valid(node) or not is_instance_valid(source):return
 node.material_override=source.material_override
 var active=false
 for i in source.mesh.get_blend_shape_count():
  if source.get_blend_shape_value(i)!=0.:active=true;break
 if neutral_cache_enabled:set_editing(not active)
 for i in mini(node.mesh.get_blend_shape_count(),source.mesh.get_blend_shape_count()):
  var value=source.get_blend_shape_value(i)
  if node.get_blend_shape_value(i)!=value:node.set_blend_shape_value(i,value)
func update_local(coarse:Array,position_welds:Dictionary,normal_welds:Dictionary)->Dictionary:
 var started=Time.get_ticks_usec();var D=load('res://character_lab/scripts/sculpt/dense_surface.gd');var p=D.local_vertices(coarse[Mesh.ARRAY_VERTEX],arrays[Mesh.ARRAY_VERTEX],position_welds);var n=D.local_vertices(coarse[Mesh.ARRAY_NORMAL],arrays[Mesh.ARRAY_NORMAL],normal_welds)
 for i in n.changed:n.vertices[i]=n.vertices[i].normalized()
 var eval_ms=(Time.get_ticks_usec()-started)/1000.;arrays[Mesh.ARRAY_VERTEX]=p.vertices;arrays[Mesh.ARRAY_NORMAL]=n.vertices;_upload_positions(p.vertices,p.changed);var position_ms=(Time.get_ticks_usec()-started)/1000.-eval_ms;_upload_shape_normals(n.vertices,n.changed,p.changed);D.invalidate_skin_cache(node)
 field_revision+=1
 _update_underwear(p.changed,n.changed)
 _update_clothing(p.changed,n.changed)
 return {'ms':(Time.get_ticks_usec()-started)/1000.,'eval_ms':eval_ms,'position_ms':position_ms,'positions':p.changed.size(),'normals':n.changed.size()}
func clear()->void:
 for item in attachments:
  if is_instance_valid(item):load("res://character_lab/scripts/sculpt/dense_attachments.gd").restore(item)
 attachments=[]
 for item in garments:
  if is_instance_valid(item.node):item.node.mesh=item.original;item.node.custom_aabb=item.get('original_aabb',AABB())
 garments=[]
 if is_instance_valid(source) and source.has_meta('dense_underwear_display'):
  var owner:WeakRef=source.get_meta('dense_underwear_display')
  if owner.get_ref()==self:source.remove_meta('dense_underwear_display')
 if is_instance_valid(source):source.visible=true
 if is_instance_valid(node):node.get_parent().remove_child(node);node.queue_free()

func update_fine(vertices:PackedVector3Array,normals:PackedVector3Array,changed:Dictionary)->void:
 var K=load('res://character_lab/scripts/sculpt/dense_detail_kernel.gd');var D=load('res://character_lab/scripts/sculpt/dense_surface.gd');var positions={};var normal_indices={}
 for w in changed:
  for i in K.duplicates[w]:positions[i]=true
 for face in K.local_faces(changed):
  for corner in 3:
   var w=int(K.data.normal_vertex_map[int(K.data.indices[face+corner])])
   for i in K.duplicates[w]:normal_indices[i]=true
 arrays[Mesh.ARRAY_VERTEX]=vertices;arrays[Mesh.ARRAY_NORMAL]=normals;_upload_positions(vertices,positions);_upload_shape_normals(normals,normal_indices,positions)
 load("res://character_lab/scripts/sculpt/dense_surface.gd").invalidate_skin_cache(node)
 spatial.update(vertices,changed)
 node.custom_aabb=spatial.bounds
 field_revision+=1
 _update_underwear(positions,normal_indices)
 _update_clothing(positions,normal_indices)
 var head_changed=false
 for w in changed:
  if K.canonical(w).y>1.4:head_changed=true;break
 if head_changed:
  head_detail=true
  for item in attachments:
   if is_instance_valid(item):load("res://character_lab/scripts/sculpt/dense_attachments.gd").fit(item,self,false,positions)

func set_editing(enabled:bool)->void:
 if not is_instance_valid(node):return
 if enabled and edit_mesh==null:
  var display=render_arrays.duplicate() if quality<4 else arrays.duplicate();display[Mesh.ARRAY_INDEX]=render_arrays[Mesh.ARRAY_INDEX] if quality<4 else visible_indices;edit_mesh=ArrayMesh.new();edit_mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,display,[],{},Mesh.ARRAY_FLAG_USE_DYNAMIC_UPDATE);edit_mesh.surface_set_material(0,expression_mesh.surface_get_material(0));load('res://character_lab/scripts/sculpt/dense_surface.gd').upload_normals(edit_mesh,display[Mesh.ARRAY_NORMAL],{})
 var target=edit_mesh if enabled else expression_mesh
 if node.mesh!=target:node.mesh=target

func _fit_underwear_initial()->void:
 # A weak owner binding also lets a coverage change reattach new garment nodes
 # without leaving them on the coarse body while this dense preview remains.
 source.set_meta('dense_underwear_display',weakref(self))
 for item in garments:
  if is_instance_valid(item.node):item.node.mesh=item.original;item.node.custom_aabb=item.get('original_aabb',AABB())
 garments=[];covered_welds={}
 var parent=source.get_parent();var garment_root:Node
 while parent!=null:
  garment_root=parent.get_node_or_null('FittedUnderwear')
  if garment_root!=null:break
  parent=parent.get_parent()
 if garment_root==null or not garment_root.has_meta('projection_template'):return
 var template=garment_root.get_meta('projection_template');var fitter=load('res://character_lab/scripts/underwear/dense_garments.gd');var kernel=load('res://character_lab/scripts/sculpt/dense_detail_kernel.gd');kernel.initialize()
 for g in template.garments:
  var target=garment_root.get_node_or_null(NodePath(str(g.title)))
  if not target is MeshInstance3D:continue
  var item:Dictionary=fitter.attach(target,str(g.title),self)
  if item.is_empty():continue
  garments.append(item)
  for index in item.dependencies:covered_welds[int(kernel.data.normal_vertex_map[int(index)])]=true
 for w in covered_welds.keys():
  for neighbor in kernel.neighbors[w]:covered_welds[neighbor]=true

func rebind_underwear()->void:
 _fit_underwear_initial()

func _update_underwear(changed:Dictionary,normal_changed:Dictionary={})->void:
 var fitter=load('res://character_lab/scripts/underwear/dense_garments.gd')
 for item in garments:fitter.update(item,self,changed,normal_changed)

func _fit_clothing_initial()->void:
 var root=source.get_parent()
 while root!=null and not root.has_meta('anatomy'):root=root.get_parent()
 if root!=null and root.has_meta('clothing_manager'):
  var owner:WeakRef=root.get_meta('clothing_manager')
  if owner.get_ref()!=null:clothing_owner=owner;owner.get_ref().on_display_installed(self)

func _update_clothing(changed:Dictionary,normal_changed:Dictionary)->void:
 if clothing_owner!=null and clothing_owner.get_ref()!=null:clothing_owner.get_ref().on_display_updated(self,changed,normal_changed)

func _fit_head_initial()->void:
 var root=source.get_parent()
 while root!=null and not root.has_meta('anatomy'):root=root.get_parent()
 if root==null:return
 attachments=load('res://character_lab/scripts/sculpt/dense_attachments.gd').collect(root)
 for item in attachments:load('res://character_lab/scripts/sculpt/dense_attachments.gd').fit(item,self,true)

func shape_snapshot()->Dictionary:
 var garment_indices={}
 for garment in garments:
  for index in garment.evaluation_dependencies:garment_indices[int(index)]=true
 if clothing_owner!=null and clothing_owner.get_ref()!=null:
  for index in clothing_owner.get_ref().evaluation_dependencies:garment_indices[int(index)]=true
 return {'strict_visibility':strict_visibility,'visibility_key':visibility_key,'preview_normal_field':preview_normal_field,'coarse_field_current':coarse_field_current,'garment_indices':garment_indices,'full_field_current':full_field_current,'required_indices':required_indices,'visible_indices':visible_indices,'full_visible_indices':full_visible_indices,'lods':lods,'quality':quality,'arrays':arrays.duplicate(),'coarse_vertices':coarse_vertices,'coarse_normals':coarse_normals,'fine_base_vertices':fine_base_vertices,'fine_base_normals':fine_base_normals,'head_detail':head_detail,'detail_hash':detail_hash}
func commit_shape(result:Dictionary)->void:
 coarse_field_current=bool(result.get('coarse_field_current',true))
 var D=load('res://character_lab/scripts/sculpt/dense_surface.gd')
 strict_visibility=bool(result.get("strict_visibility",false));visibility_key=int(result.get("visibility_key",0))
 full_field_current=bool(result.get("full_field_current",true));required_indices=result.get("required_indices",{})
 arrays=result.arrays;coarse_vertices=result.coarse_vertices;coarse_normals=result.coarse_normals
 fine_base_vertices=result.fine_base_vertices;fine_base_normals=result.fine_base_normals
 set_editing(true)
 _upload_positions(arrays[Mesh.ARRAY_VERTEX],result.position_changed)
 var preview_normals:Dictionary=result.get('preview_normals',{})
 if preview_normals.is_empty():_upload_normals(arrays[Mesh.ARRAY_NORMAL],result.normal_changed)
 else:preview_normal_field=preview_normals.normals;_upload_normals(preview_normals.normals,preview_normals.changed)
 D.invalidate_skin_cache(node)
 spatial.update(arrays[Mesh.ARRAY_VERTEX],result.changed_welds);node.custom_aabb=spatial.bounds
 field_revision+=1
 if not result.position_changed.is_empty() or not result.normal_changed.is_empty():
  _update_underwear(result.position_changed,result.normal_changed)
  _update_clothing(result.position_changed,result.normal_changed)

func paint_arrays()->Array:
 var out=arrays.duplicate();out[Mesh.ARRAY_INDEX]=visible_indices;return out
func export_mesh()->ArrayMesh:
 # Export always uses full authored geometry, independent of chosen preview LOD.
 if quality==4:return expression_mesh
 var scene=source.get_tree().current_scene;var info=scene.character.get_meta('anatomy');var names=[]
 for i in source.mesh.get_blend_shape_count():names.append(source.mesh.get_blend_shape_name(i))
 return load('res://character_lab/scripts/sculpt/dense_refiner.gd').build({'arrays':info.arrays,'shapes':source.get_meta('expression_arrays'),'normal_map':coarse_normal_map,'visible_indices':scene._body_visible_indices(),'strict_visibility':scene._body_strict_visibility(),'names':names,'material':source.mesh.surface_get_material(0),'detail':scene._dense_detail_layers(),'quality':4}).mesh

func ensure_authoring_field(detail:Dictionary)->void:
 if not coarse_field_current and is_instance_valid(source):
  var scene=source.get_tree().current_scene
  if scene!=null and scene.has_method('_complete_preview_authoring'):scene._complete_preview_authoring()
  if not coarse_field_current:
   push_error('Authoring completion required before fine-surface access.');return
 if full_field_current:return
 # Restore the non-destructive high-resolution authoring field only when a new
 # fine brush actually needs it, not on every low-quality shape-slider input.
 var D=load('res://character_lab/scripts/sculpt/dense_surface.gd');var K=load('res://character_lab/scripts/sculpt/dense_detail_kernel.gd')
 fine_base_vertices=D.evaluate(coarse_vertices);fine_base_normals=D.evaluate(coarse_normals)
 for i in fine_base_normals.size():fine_base_normals[i]=fine_base_normals[i].normalized()
 arrays[Mesh.ARRAY_VERTEX]=K.apply(fine_base_vertices,fine_base_normals,detail)
 arrays[Mesh.ARRAY_NORMAL]=K.update_normals(arrays[Mesh.ARRAY_VERTEX],fine_base_normals,K.local_sum(detail))
 spatial.initialize(arrays[Mesh.ARRAY_VERTEX]);spatial.set_topology(visible_indices);full_field_current=true

func _upload_positions(vertices:PackedVector3Array,changed:Dictionary)->void:
 var D=load('res://character_lab/scripts/sculpt/dense_surface.gd')
 if quality==4:D.upload_positions(node.mesh,vertices,changed);return
 var selected={};var compact:PackedVector3Array=render_arrays[Mesh.ARRAY_VERTEX]
 for index in changed:
  if render_reverse.has(int(index)):
   var mapped=int(render_reverse[int(index)]);compact[mapped]=vertices[index];selected[mapped]=true
 render_arrays[Mesh.ARRAY_VERTEX]=compact;D.upload_positions(node.mesh,compact,selected)
func _upload_normals(normals:PackedVector3Array,changed:Dictionary)->void:
 var D=load('res://character_lab/scripts/sculpt/dense_surface.gd')
 if quality==4:D.upload_normals(node.mesh,normals,changed);return
 var selected={};var compact:PackedVector3Array=render_arrays[Mesh.ARRAY_NORMAL]
 for index in changed:
  if render_reverse.has(int(index)):
   var mapped=int(render_reverse[int(index)]);compact[mapped]=normals[index];selected[mapped]=true
 render_arrays[Mesh.ARRAY_NORMAL]=compact;D.upload_normals(node.mesh,compact,selected)

func adopt_authoring(result:Dictionary)->void:
 # Replace authoring/support fields, not selected display topology/compact IDs.
 arrays=result.arrays;coarse_vertices=result.coarse_vertices;coarse_normals=result.coarse_normals
 fine_base_vertices=result.fine_base_vertices;fine_base_normals=result.fine_base_normals
 full_field_current=bool(result.get('full_field_current',true));coarse_field_current=true
 required_indices=result.get('required_indices',{});spatial=result.spatial;field_revision+=1
 if clothing_owner!=null and clothing_owner.get_ref()!=null and clothing_owner.get_ref().has_method('on_authoring_completed'):clothing_owner.get_ref().on_authoring_completed(self)

func _upload_shape_normals(normals:PackedVector3Array,normal_ids:Dictionary,position_ids:Dictionary)->void:
 if quality>=2:_upload_normals(normals,normal_ids);return
 var result=load('res://character_lab/scripts/sculpt/preview_normals.gd').evaluate(arrays[Mesh.ARRAY_VERTEX],preview_normal_field,visible_indices,load('res://character_lab/scripts/sculpt/dense_surface.gd').data.normal_map,position_ids)
 preview_normal_field=result.normals;_upload_normals(result.normals,result.changed)
