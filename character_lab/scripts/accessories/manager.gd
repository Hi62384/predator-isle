extends Node
## Independent accessory lifecycle: one latest-wins job per edited item.
## Never calls character anatomy generation or rebuilds a body mesh.
const D=preload('res://character_lab/scripts/accessories/definitions.gd')
const M=preload('res://character_lab/scripts/accessories/materials.gd')
var studio
var thread:Thread
var pending:Dictionary={}
var revisions:Dictionary={}
var applied_revisions:Dictionary={}
var fit_cache:Dictionary={}
var fine_cache:Dictionary={}
var current_job:Dictionary={}
var epoch=0
var hair_revision:int=0
var closing=false
var observed_display_token:int=-1
var display_refit_count:int=0
var stale_surface_results:int=0
var fit_authoring_barriers:int=0
func collection()->Dictionary:return studio.config.get('accessory_collection',D.defaults())
func item(id:String)->Dictionary:
 for entry in collection().items:
  if entry.id==id:return entry
 return {}
func root()->Node3D:
 if not is_instance_valid(studio.character):return null
 var result=studio.character.get_node_or_null('ProceduralAccessories')
 if result==null:result=Node3D.new();result.name='ProceduralAccessories';studio.character.add_child(result)
 return result
func find(id:String)->Node3D:
 var r=root();return r.get_node_or_null(NodePath(id)) if r else null
func request(id:String,parts:Array=[])->void:
 if closing:return
 var entry=item(id)
 if entry.is_empty():return
 revisions[id]=int(revisions.get(id,0))+1
 # Preserve dirty unions while displaying completed intermediate jobs in order.
 if thread!=null and str(current_job.get('id',''))==id and not parts.is_empty():
  if current_job.parts.is_empty():parts=[]
  else:
   for part in current_job.parts:
    if not part in parts:parts.append(part)
 if pending.has(id) and not parts.is_empty():
  if pending[id].is_empty():parts=[]
  else:
   for part in pending[id]:if not part in parts:parts.append(part)
 pending[id]=parts
func rebuild_all()->void:
 epoch+=1;fit_cache={};pending={}
 var r=root()
 if r:
  var active={}
  for entry in collection().items:active[entry.id]=true;request(entry.id)
  for child in r.get_children():
   if not active.has(str(child.name)):child.queue_free()
func _process(_delta:float)->void:
 if studio==null or not is_instance_valid(studio.character):return
 var display=studio.dense_skin_display;var installed=hash([display.get_instance_id(),int(display.quality)]) if display!=null else hash([0,-1])
 if installed!=observed_display_token:
  observed_display_token=installed;display_refit_count+=1;fit_cache={};fine_cache={}
  # One latest-wins refit per installed surface, not per sculpt dab. A request
  # may have committed just before this async replacement and needs recontact.
  for entry in collection().items:request(entry.id)
 if thread!=null and not thread.is_alive():
  var result:Dictionary=thread.wait_to_finish();thread=null
  var entry=item(str(result.id))
  if result.epoch==epoch and not entry.is_empty() and int(result.revision)>int(applied_revisions.get(result.id,-1)) and str(result.family)==str(entry.family):
   if _shape_key()==int(result.shape_key):_commit(result,entry);applied_revisions[result.id]=int(result.revision)
   else:stale_surface_results+=1;request(str(result.id),result.parts)
 if thread==null and not pending.is_empty() and not studio.applying and not studio.preview_active and studio.preview_thread==null:
  var id=str(pending.keys()[0]);var parts:Array=pending[id]
  if not _ensure_fit_authoring():
   pending.erase(id);studio._status('Accessory fitting could not complete authoring geometry; the previous accessory is retained.');return
  pending.erase(id);var entry=item(id)
  if entry.is_empty():return
  current_job={'id':id,'revision':revisions[id],'epoch':epoch,'item':entry.duplicate(true),'parts':parts,'fit':_fit_snapshot(),'shape_key':_shape_key()}
  thread=Thread.new()
  if thread.start(prepare.bind(current_job))!=OK:thread=null;studio._status('Could not start accessory update.')
func _ensure_fit_authoring()->bool:
 var display=studio.dense_skin_display
 if display==null or (display.coarse_field_current and display.full_field_current):return true
 # A NEW fit can select dense triangles outside the current display support.
 # Existing attachments already use retained preview dependencies; do not run
 # this on shape-key changes or during slider drags.
 if not studio._complete_preview_authoring():return false
 display=studio.dense_skin_display
 if display==null:return false
 display.ensure_authoring_field(studio._dense_detail_layers())
 if not display.coarse_field_current or not display.full_field_current:return false
 fit_cache={};fine_cache={};fit_authoring_barriers+=1;return true
func _shape_key()->int:
 var info:Dictionary=studio.character.get_meta('anatomy');var display=studio.dense_skin_display
 # Requested generation advances before its async display is installed. Include
 # the installed identity/quality so an interim old-surface fit cannot survive.
 var installed=[display.get_instance_id(),int(display.quality),int(display.field_revision),bool(display.coarse_field_current),bool(display.full_field_current)] if display!=null else [0,-1,0,true,true]
 return hash([info.arrays[Mesh.ARRAY_VERTEX],studio.dense_skin_generation,int(info.get('sculpt_revision',0)),hair_revision,installed])
func _fit_snapshot()->Dictionary:
 var key=_shape_key()
 if int(fit_cache.get('key',-1))==key:
  fit_cache.body_mesh=studio.character.get_meta('anatomy').body.mesh
  return fit_cache
 var info:Dictionary=studio.character.get_meta('anatomy');var arrays:Array=info.arrays.duplicate();var body:MeshInstance3D=info.body;var points:PackedVector3Array=arrays[Mesh.ARRAY_VERTEX]
 var centers=[Vector3(-.032,1.568,.132),Vector3(.032,1.568,.132)];var eyes=info.meshes.get('Eyes');var eye_bounds=[]
 if eyes!=null:
  # Retained iris/cornea surfaces can have streamed GPU vertices while their
  # ArrayMesh CPU arrays remain cached. The raw source metadata is current.
  var eye_source:Mesh=eyes.get_meta('appearance_eye_source',eyes.mesh)
  var v:PackedVector3Array=eye_source.surface_get_arrays(0)[Mesh.ARRAY_VERTEX]
  for side in 2:
   var sum_=Vector3.ZERO;var count=0;var eye_box=AABB()
   for p in v:
    if (p.x<0.)==(side==0):
     eye_box=AABB(p,Vector3.ZERO) if count==0 else eye_box.expand(p)
     sum_+=p;count+=1
   if count>0:centers[side]=sum_/count;eye_bounds.append(eye_box)
 var ey=(centers[0].y+centers[1].y)*.5;var middle=(centers[0]+centers[1])*.5;var query=load('res://character_lab/scripts/surface_query.gd').for_arrays(arrays,key)
 var bridge=load('res://character_lab/scripts/surface_query.gd').project(query,Vector3(0,ey+.005,middle.z+.02),Vector3.BACK,.07)
 var front=maxf(middle.z+.018,float(bridge.get('position',middle).z)+.004);var ears=[]
 for sign_ in [-1.,1.]:
  var hit=load('res://character_lab/scripts/surface_query.gd').project(query,Vector3(sign_*.092,ey-.008,middle.z-.095),Vector3.RIGHT*sign_,.08)
  ears.append(hit.get('position',Vector3(sign_*.08,ey-.008,middle.z-.09))+Vector3(sign_*.003,.006,0))
 var head_top=ey;var head_rx=.07;var head_rz=.08
 for p in points:
  if p.y>ey+.03:head_top=maxf(head_top,p.y);head_rx=maxf(head_rx,absf(p.x));head_rz=maxf(head_rz,absf(p.z-(middle.z-.08)))
 var hair_arrays=[];var hair_bundles=[]
 var hair_top=head_top;var hair_rx=head_rx;var hair_rz=head_rz
 for node in studio.character.find_children('*','MeshInstance3D',true,false):
  if not node.has_meta('hair_mesh_layer') and str(node.name)!='Hair':continue
  if node.mesh==null or not node.visible:continue
  if not node.is_visible_in_tree():continue
  for surface in node.mesh.get_surface_count():
   var hair:Array=node.get_meta('hair_layer_arrays',node.mesh.surface_get_arrays(surface)).duplicate()
   if not node.has_meta('hair_layer_arrays') and node.has_meta('live_attachment_vertices'):hair[Mesh.ARRAY_VERTEX]=node.get_meta('live_attachment_vertices')
   hair_arrays.append(hair)
   var bundle=load('res://character_lab/scripts/accessories/hair_bundle.gd').prepare(str(node.get_meta('hair_asset','')),hair,node.get_meta('skin_anchor_positions',PackedVector3Array()),int(node.get_meta('hair_mesh_layer',0)))
   if str(node.get_meta('hair_preset',''))=='Bun':bundle=load('res://character_lab/scripts/accessories/hair_bundle.gd').prepare_bun(hair,node.get_meta('skin_anchor_positions',PackedVector3Array()),int(node.get_meta('hair_mesh_layer',0)))
   if not bundle.is_empty():hair_bundles.append(bundle)
   for p in hair[Mesh.ARRAY_VERTEX]:
    if p.y>ey+.035 and absf(p.x)<.19 and absf(p.z-(middle.z-.08))<.16:hair_top=maxf(hair_top,p.y);hair_rx=maxf(hair_rx,absf(p.x));hair_rz=maxf(hair_rz,absf(p.z-(middle.z-.08)))
 var lobes=[]
 for sign_ in [-1.,1.]:
  var target=Vector3(sign_*.082,ey-.051,middle.z-.105);var best=INF;var anchor=target
  for p in points:
   if p.x*sign_<.05 or p.y>ey-.02 or p.y<ey-.085:continue
   var distance_=p.distance_squared_to(target)
   if distance_<best:best=distance_;anchor=p
  lobes.append(anchor)
 var fingers={};var sk:Skeleton3D=info.skeleton
 for side in ['L','R']:
  for number in range(1,6):
   var name_='finger%d-1.%s'%[number,side];var index=sk.find_bone(name_);var next=sk.find_bone('finger%d-2.%s'%[number,side])
   if index>=0 and next>=0:fingers[str(number)+side]={'a':sk.get_bone_global_rest(index).origin,'b':sk.get_bone_global_rest(next).origin,'bone':load('res://character_lab/scripts/wearables/wearables.gd')._bind_index(body,name_)}
 var toes={};var fingertips={};var source:PackedVector3Array=info.source_positions;var bone_sources={}
 for entry in studio.anatomy_api.metadata.bones:bone_sources[entry.name]=entry
 for side in ['L','R']:
  for number in range(1,6):
   var toe_name='toe%d-1.%s'%[number,side];var toe_next='toe%d-2.%s'%[number,side];var index=sk.find_bone(toe_name);var next=sk.find_bone(toe_next)
   if index>=0 and next>=0:toes[str(number)+side]={'a':sk.get_bone_global_rest(index).origin,'b':sk.get_bone_global_rest(next).origin,'bone':load('res://character_lab/scripts/wearables/wearables.gd')._bind_index(body,toe_name)}
   var name_='finger%d-3.%s'%[number,side];index=sk.find_bone(name_)
   if index<0 or not bone_sources.has(name_):continue
   var tail=Vector3.ZERO;var refs:Array=bone_sources[name_].tail_vertices
   for vi in refs:tail+=source[int(vi)]
   tail/=maxi(refs.size(),1);var rest=sk.get_bone_global_rest(index)
   fingertips[str(number)+side]={'a':rest.origin,'b':tail,'normal':-rest.basis.z.normalized(),'bone':load('res://character_lab/scripts/wearables/wearables.gd')._bind_index(body,name_)}
 var limbs={}
 for side in ['L','R']:
  for family in ['Bracelet','Arm band','Anklet','Thigh']:
   var start='lowerarm01.' if family=='Bracelet' else 'upperarm01.' if family=='Arm band' else 'upperleg01.' if family=='Thigh' else 'lowerleg01.';var end='wrist.' if family=='Bracelet' else 'lowerarm01.' if family=='Arm band' else 'lowerleg01.' if family=='Thigh' else 'foot.'
   var a=sk.find_bone(start+side);var b=sk.find_bone(end+side)
   if a>=0 and b>=0:limbs[family+side]={'a':sk.get_bone_global_rest(a).origin,'b':sk.get_bone_global_rest(b).origin,'bone':load('res://character_lab/scripts/wearables/wearables.gd')._bind_index(body,start+side if family in ['Arm band','Thigh'] else end+side)}
 var landmarks={};var authored=JSON.parse_string(FileAccess.get_file_as_string('res://character_lab/assets/accessories/anchors.json'))
 for name_ in authored:
  var point=Vector3.ZERO
  for i in authored[name_].indices.size():point+=source[int(authored[name_].indices[i])]*float(authored[name_].weights[i])
  landmarks[name_]=point
 var torso={'hip':sk.get_bone_global_rest(sk.find_bone('spine05')).origin,'waist':sk.get_bone_global_rest(sk.find_bone('spine03')).origin,'bone':load('res://character_lab/scripts/wearables/wearables.gd')._bind_index(body,'spine04')}
 lobes=[landmarks['Ear lobeRight'],landmarks['Ear lobeLeft']]
 var binding=load('res://character_lab/scripts/wearables/wearables.gd')._bind_index(body,'head')
 var fine:Dictionary=fine_cache.get('data',{}) if fine_cache.get('key',-1)==key else {}
 if fine.is_empty() and studio.dense_skin_display!=null:
  var display=studio.dense_skin_display;var kernel=load('res://character_lab/scripts/sculpt/dense_detail_kernel.gd');kernel.initialize()
  fine={'base':display.fine_base_vertices,'current':display.arrays[Mesh.ARRAY_VERTEX],'normals':display.fine_base_normals,'current_normals':display.arrays[Mesh.ARRAY_NORMAL],'bones':display.arrays[Mesh.ARRAY_BONES],'weights':display.arrays[Mesh.ARRAY_WEIGHTS],'representatives':kernel.representatives,'indices':PackedInt32Array(kernel.data.indices),'vertex_map':kernel.data.normal_vertex_map,'incident':kernel.incident};fine_cache={'key':key,'data':fine}
 var visible_query=query;var visible_arrays=arrays
 if studio.dense_skin_display!=null:
  var display=studio.dense_skin_display;var displayed:Array=display.render_arrays.duplicate() if display.quality<4 else display.arrays.duplicate()
  if display.quality==4:displayed[Mesh.ARRAY_INDEX]=display.visible_indices
  visible_query=load('res://character_lab/scripts/surface_query.gd').for_arrays(displayed,hash([key,'accessory-visible',display.quality]));visible_arrays=displayed
 var garment_arrays=[]
 if studio.dense_skin_display!=null:
  for garment in studio.dense_skin_display.garments:garment_arrays.append(garment.arrays.duplicate())
 else:
  var underwear=studio.character.get_node_or_null('FittedUnderwear')
  if underwear!=null:
   for node in underwear.get_children():
    if node is MeshInstance3D and node.visible and node.mesh!=null:garment_arrays.append(node.mesh.surface_get_arrays(0))
 fit_cache={'hair_bundles':hair_bundles,'visible_arrays':visible_arrays,'garment_arrays':garment_arrays,'toes':toes,'fingertips':fingertips,'neck_center':sk.get_bone_global_rest(sk.find_bone('neck01')).origin,'visible_query':visible_query,'body_mesh':body.mesh,'fine':fine,'key':key,'arrays':arrays,'query':query,'hair_arrays':hair_arrays,'hair_top':hair_top,'hair_rx':hair_rx,'hair_rz':hair_rz,'head_top':head_top,'head_rx':head_rx,'head_rz':head_rz,'torso':torso,'landmarks':landmarks,'limbs':limbs,'fingers':fingers,'ear_lobes':lobes,'eyes':centers,'eye_bounds':eye_bounds,'eye_y':ey,'front':front,'ears':ears,'neck_binding':load('res://character_lab/scripts/wearables/wearables.gd')._bind_index(body,'neck01'),'head_binding':binding,'center':middle-Vector3(0,0,.08)}
 return fit_cache
static func prepare(job:Dictionary)->Dictionary:
 var constructor=D.constructor(str(job.item.family))
 var meshes=load('res://character_lab/scripts/accessories/'+constructor+'.gd').build(job.item,job.fit,job.parts)
 var components={};var bounds=AABB();var has_bounds=false;var attachment_cache={}
 for part in meshes:
  var mesh=meshes[part]
  if mesh==null or mesh.get_surface_count()==0:components[part]={};continue
  var arrays=mesh.surface_get_arrays(0);var lods:Dictionary=mesh.get_meta('authored_shell_lods',{}).duplicate()
  # Index-only LODs retain the same fitted vertex attributes and skinning.
  var importer=ImporterMesh.new();importer.add_surface(Mesh.PRIMITIVE_TRIANGLES,arrays)
  # Thin inner/outer hat shells must not be collapsed into one another.
  if lods.is_empty() and not mesh.get_meta('protected_thickness_shell',false) and job.item.family not in ['Hat','Head wrap','Neckwear','Hair fastener','Torso ornament']:importer.generate_lods(60.,60.,[])
  arrays=importer.get_surface_arrays(0)
  for level in importer.get_surface_lod_count(0):lods[importer.get_surface_lod_size(0,level)]=importer.get_surface_lod_indices(0,level)
  var refs=PackedInt32Array();var weights=PackedFloat32Array();var anchors=PackedVector3Array();var root_normals=PackedVector3Array();var authored_fine=[];var source_support:Dictionary=mesh.get_meta('authored_fine_support',{})
  for p in arrays[Mesh.ARRAY_VERTEX]:
   authored_fine.append(source_support.get(Vector3i((p/.000001).round()),{}))
   # Normal/UV seams duplicate positions. Reuse their exact correspondence
   # rather than repeating up to eight body ray queries for every duplicate.
   if attachment_cache.has(p):
    var cached:Dictionary=attachment_cache[p];refs.append_array(cached.refs);weights.append_array(cached.weights);anchors.append(cached.position);root_normals.append(cached.normal);continue
   var search_point:Vector3=load('res://character_lab/scripts/accessories/hair_bundle.gd').root_for(p,job.item,job.fit) if job.item.family=='Hair fastener' else p
   var direction=(search_point-job.fit.center).normalized()
   if direction.length_squared()<.1:direction=Vector3.BACK
   var hit={};var best=INF
   for span in [.035,.16]:
    for axis in [direction,Vector3.RIGHT,Vector3.UP,Vector3.BACK]:
     var candidate:Dictionary=job.fit.query.intersect_segment(search_point+axis*span,search_point-axis*span)
     if not candidate.is_empty() and search_point.distance_squared_to(candidate.position)<best:hit=candidate;best=search_point.distance_squared_to(candidate.position)
    if not hit.is_empty():break
   var anchor={'refs':PackedInt32Array([0,0,0]),'weights':PackedFloat32Array([0.,0.,0.]),'position':p,'normal':Vector3.ZERO}
   if not hit.is_empty():
    var data=load('res://character_lab/scripts/markings/paint_layers.gd').anchor(job.fit.arrays,hit)
    var n=Vector3.ZERO
    for k in 3:n+=job.fit.arrays[Mesh.ARRAY_NORMAL][int(data.refs[k])]*float(data.weights[k])
    anchor={'refs':PackedInt32Array(data.refs),'weights':PackedFloat32Array(data.weights),'position':hit.position,'normal':n.normalized()}
   attachment_cache[p]=anchor;refs.append_array(anchor.refs);weights.append_array(anchor.weights);anchors.append(anchor.position);root_normals.append(anchor.normal)
  if job.item.family=='Monocle' and part.begins_with('Chain'):_fit_skin_weights(arrays,job.fit.arrays,refs,weights)
  if job.item.family in ['Torso ornament','Body adornment','Leg adornment','Hand chain','Necklace','Neckwear','Bracelet','Arm band','Anklet','Watch','Belt']:_fit_skin_weights(arrays,job.fit.arrays,refs,weights)
  if job.item.family=='Mask' and job.item.parameters.construction=='Bandana':_fit_skin_weights(arrays,job.fit.arrays,refs,weights)
  if job.item.family=='Neck gaiter' and job.fit.fine.is_empty():_fit_skin_weights(arrays,job.fit.arrays,refs,weights)
  for point in arrays[Mesh.ARRAY_VERTEX]:
   if not has_bounds:bounds=AABB(point,Vector3.ZERO);has_bounds=true
   else:bounds=bounds.expand(point)
  var fine=load('res://character_lab/scripts/accessories/fine_fit.gd').prepare(arrays,anchors,job.fit.fine,root_normals,authored_fine)
  if job.item.family=='Neck gaiter' and not fine.is_empty():
   # The lower gaiter reaches clavicle/shoulder skin. Transfer the same real
   # dense-triangle support used for displacement, not a nearby coarse face.
   # This remains ordinary four-influence skinning, not an exact posed-frame
   # claim: remaining covariance/normal-transport folds have separate gates.
   var dense_refs=PackedInt32Array();var dense_bary=PackedFloat32Array()
   for i in fine.refs.size():
    if fine.refs[i].size()==3:dense_refs.append_array(fine.refs[i]);dense_bary.append_array(fine.weights[i])
    else:dense_refs.append_array(PackedInt32Array([0,0,0]));dense_bary.append_array(PackedFloat32Array([0.,0.,0.]))
   var dense_arrays=[];dense_arrays.resize(Mesh.ARRAY_MAX);dense_arrays[Mesh.ARRAY_VERTEX]=job.fit.fine.current;dense_arrays[Mesh.ARRAY_BONES]=job.fit.fine.bones;dense_arrays[Mesh.ARRAY_WEIGHTS]=job.fit.fine.weights
   _fit_skin_weights(arrays,dense_arrays,dense_refs,dense_bary)
  var shown:Array=fine.get('arrays',arrays)
  if job.item.family=='Monocle' and part.begins_with('Chain'):_fit_skin_weights(arrays,job.fit.arrays,refs,weights)
  if (job.item.family in ['Torso ornament','Hair fastener','Body adornment','Leg adornment','Hand chain','Glasses','Sunglasses','Monocle','Eyepatch','Goggles','Neckwear','Blindfold','Mask','Headset','Necklace','Neck gaiter','Nail ornaments','Head wrap','Headpiece','Botanical headpiece','Hair ornament'] or (job.item.family=='Piercing' and job.item.parameters.construction=='Facial chain')) and not fine.is_empty():
   # These constructors already fit current visible skin/hair. Keep that result
   # and rebase its neutral attachment data, avoiding a second sculpt offset.
   shown=arrays.duplicate();var neutral:PackedVector3Array=arrays[Mesh.ARRAY_VERTEX].duplicate()
   for i in neutral.size():neutral[i]-=fine.offsets[i]
   arrays=arrays.duplicate();arrays[Mesh.ARRAY_VERTEX]=neutral;fine.arrays=shown
  if fine.is_empty():load('res://character_lab/scripts/accessories/components.gd').tangent_arrays(shown)
  var expression_data={'names':[],'shapes':[]}
  if job.item.family=='Piercing' or (job.item.family=='Mask' and job.item.parameters.construction in ['Fitted cloth','Pleated cloth','Bandana']):
   var expression_refs=refs.duplicate();var expression_weights=weights.duplicate()
   if job.item.family=='Piercing' and job.item.parameters.construction!='Facial chain' and refs.size()>=3:
    var sum_=Vector3.ZERO
    for point in anchors:sum_+=point
    sum_/=maxi(anchors.size(),1);var best_index=0;var nearest=INF
    for i in anchors.size():
     var distance_=anchors[i].distance_squared_to(sum_)
     if distance_<nearest:nearest=distance_;best_index=i
    for i in anchors.size():
     for k in 3:expression_refs[i*3+k]=refs[best_index*3+k];expression_weights[i*3+k]=weights[best_index*3+k]
   expression_data=load('res://character_lab/scripts/grooming/groom_builder.gd')._root_expression_shapes(arrays,job.fit.body_mesh,expression_refs,expression_weights,false)
  var display_shapes=expression_data.shapes
  if not fine.is_empty() and not display_shapes.is_empty():display_shapes=_rebase_expression_shapes(display_shapes,arrays,shown)
  var dynamic=ArrayMesh.new();dynamic.blend_shape_mode=Mesh.BLEND_SHAPE_MODE_NORMALIZED
  for name_ in expression_data.names:dynamic.add_blend_shape(name_)
  dynamic.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,shown,display_shapes,lods,Mesh.ARRAY_FLAG_USE_DYNAMIC_UPDATE)
  components[part]={'mesh':dynamic,'arrays':arrays,'refs':refs,'weights':weights,'anchors':anchors,'lods':lods,'fine':fine,'expression_shapes':expression_data.shapes}
 return {'id':job.id,'family':job.item.family,'revision':job.revision,'epoch':job.epoch,'shape_key':job.shape_key,'parts':job.parts,'components':components,'center':bounds.get_center() if has_bounds else job.fit.center}
func _commit(result:Dictionary,entry:Dictionary)->void:
 var r=root();var node=find(entry.id)
 if node==null:node=Node3D.new();node.name=entry.id;r.add_child(node)
 node.set_meta('accessory_id',entry.id);node.set_meta('accessory_family',entry.family)
 if result.parts.is_empty() or not node.has_meta('fit_center'):node.set_meta('fit_center',result.center)
 var info:Dictionary=studio.character.get_meta('anatomy')
 if result.parts.is_empty():
  for child in node.get_children():node.remove_child(child);child.queue_free()
 for part in result.components:
  var old=node.get_node_or_null(NodePath(part))
  if old:node.remove_child(old);old.queue_free()
  var data:Dictionary=result.components[part]
  if data.is_empty():continue
  var mi=MeshInstance3D.new();mi.name=part;mi.mesh=data.mesh;mi.skin=info.body.skin;node.add_child(mi);mi.skeleton=mi.get_path_to(info.skeleton)
  mi.set_meta('groom_lods',data.lods);mi.lod_bias=1.5
  mi.set_meta('root_vertex_indices',data.refs);mi.set_meta('root_vertex_weights',data.weights);mi.set_meta('groom_base_arrays',data.arrays)
  mi.set_meta('skin_anchor_positions',data.anchors);mi.set_meta('skin_attachment_base_arrays',data.arrays);mi.set_meta('accessory_id',entry.id);mi.set_meta('skin_attachment_base_shapes',data.expression_shapes)
  M.apply(mi,part,entry)
  if not data.fine.is_empty():
   mi.set_meta('skin_attachment_refs',data.fine.refs);mi.set_meta('skin_attachment_weights',data.fine.weights);mi.set_meta('skin_attachment_offsets',data.fine.offsets);mi.set_meta('live_attachment_vertices',data.fine.arrays[Mesh.ARRAY_VERTEX])
  if studio.dense_skin_display!=null:studio.dense_skin_display.attachments=studio.dense_skin_display.attachments.filter(func(child):return is_instance_valid(child) and not child.is_queued_for_deletion());studio.dense_skin_display.attachments.append(mi)
 update_transform(entry.id);apply_expressions(studio.displayed_expression);studio.preview_attachment_snapshot={}
 if studio.has_method('_accessory_counts_changed'):studio._accessory_counts_changed()
func update_materials(id:String)->void:
 var entry=item(id);var node=find(id)
 if node==null or entry.is_empty():return
 for child in node.get_children():
  if child is MeshInstance3D:M.apply(child,str(child.name),entry)
func update_transform(id:String)->void:
 var entry=item(id);var node=find(id)
 if node==null or entry.is_empty():return
 var place:Dictionary=entry.placement;var p:Array=place.position_mm;var rot:Array=place.rotation_deg;var center:Vector3=node.get_meta('fit_center',Vector3.ZERO)
 var basis=Basis.from_euler(Vector3(rot[0],rot[1],rot[2])*PI/180.).scaled(Vector3.ONE*float(place.scale))
 node.transform=Transform3D(basis,center-basis*center+Vector3(p[0],p[1],p[2])*.001);node.visible=bool(entry.enabled)
func remove(id:String)->void:
 revisions[id]=int(revisions.get(id,0))+1;pending.erase(id);var node=find(id)
 if node:node.queue_free()
 studio.preview_attachment_snapshot={}
func finish()->void:
 while thread!=null or not pending.is_empty():
  # Yield the scene/render loop: worker resource creation can need its service.
  # Busy-waiting here would freeze export and can deadlock the renderer.
  await get_tree().process_frame
func _exit_tree()->void:
 pending.clear()
 if thread!=null:thread.wait_to_finish();thread=null

static func _fit_skin_weights(arrays:Array,body:Array,refs:PackedInt32Array,bary:PackedFloat32Array)->void:
 var count:int=arrays[Mesh.ARRAY_VERTEX].size();var body_count:int=body[Mesh.ARRAY_VERTEX].size();var stride:int=body[Mesh.ARRAY_BONES].size()/maxi(body_count,1)
 if stride<1:return
 var bones=PackedInt32Array();var weights=PackedFloat32Array()
 for i in count:
  var influence={}
  for corner in 3:
   var source=refs[i*3+corner];var factor=bary[i*3+corner]
   for j in stride:
    var bone=int(body[Mesh.ARRAY_BONES][source*stride+j]);influence[bone]=float(influence.get(bone,0.))+float(body[Mesh.ARRAY_WEIGHTS][source*stride+j])*factor
  var keys=influence.keys();keys.sort_custom(func(a,b):return influence[a]>influence[b]);var total=0.
  for j in mini(4,keys.size()):total+=float(influence[keys[j]])
  for j in 4:
   if total>.0001 and j<keys.size():bones.append(keys[j]);weights.append(float(influence[keys[j]])/total)
   else:bones.append(arrays[Mesh.ARRAY_BONES][i*4+j]);weights.append(arrays[Mesh.ARRAY_WEIGHTS][i*4+j] if total<=.0001 else 0.)
 arrays[Mesh.ARRAY_BONES]=bones;arrays[Mesh.ARRAY_WEIGHTS]=weights

func hair_changed()->void:
 hair_revision+=1;fit_cache={}
 for entry in collection().items:
  if entry.family in ['Hair fastener','Hat','Hair ornament','Eyepatch','Goggles','Glasses','Sunglasses','Monocle','Head wrap','Headpiece','Blindfold','Headset','Botanical headpiece','Mask']:request(entry.id)

func select_at(screen:Vector2)->bool:
 var r=root()
 if r==null:return false
 var origin:Vector3=studio.camera.project_ray_origin(screen);var direction:Vector3=studio.camera.project_ray_normal(screen);var nearest=INF;var selected=''
 var info:Dictionary=studio.character.get_meta('anatomy');var sk:Skeleton3D=info.skeleton;var skin:Skin=info.body.skin;var transforms=[]
 for i in skin.get_bind_count():
  var bone=skin.get_bind_bone(i)
  if bone<0:bone=sk.find_bone(skin.get_bind_name(i))
  transforms.append(sk.get_bone_global_pose(bone)*skin.get_bind_pose(i) if bone>=0 else Transform3D.IDENTITY)
 var pose_key=hash(transforms)
 for node in r.get_children():
  if not node.visible:continue
  for mesh_node in node.get_children():
   if not mesh_node is MeshInstance3D or mesh_node.mesh==null:continue
   var key=hash([mesh_node.mesh.get_rid(),pose_key]);var query
   if mesh_node.get_meta('accessory_pick_key',-1)==key:query=mesh_node.get_meta('accessory_pick_query')
   else:
    var arrays=mesh_node.mesh.surface_get_arrays(0);var points:PackedVector3Array=arrays[Mesh.ARRAY_VERTEX];var posed=PackedVector3Array();var stride:int=arrays[Mesh.ARRAY_BONES].size()/maxi(points.size(),1)
    for i in points.size():
     var point=Vector3.ZERO
     for j in stride:
      var bone=int(arrays[Mesh.ARRAY_BONES][i*stride+j]);var weight=float(arrays[Mesh.ARRAY_WEIGHTS][i*stride+j])
      if bone<transforms.size():point+=(transforms[bone]*points[i])*weight
     posed.append(point if stride>0 else points[i])
    var faces=PackedVector3Array()
    for index in arrays[Mesh.ARRAY_INDEX]:faces.append(posed[index])
    query=load('res://character_lab/scripts/surface_query.gd').from_faces(faces);mesh_node.set_meta('accessory_pick_key',key);mesh_node.set_meta('accessory_pick_query',query)
   var inverse:Transform3D=mesh_node.global_transform.affine_inverse();var hit=query.intersect_ray(inverse*origin,(inverse.basis*direction).normalized())
   if hit.is_empty():continue
   var distance_=origin.distance_squared_to(mesh_node.global_transform*hit.position)
   if distance_<nearest:nearest=distance_;selected=str(node.name)
 if selected=='':return false
 studio.config.accessory_collection.active=selected;studio.accessory_category=D.category_for(item(selected).family);studio._show_category('Accessories');return true
func overlap_notice(id:String)->String:
 var target=item(id)
 if target.get('family','')=='Hair fastener':
  var bundle=load('res://character_lab/scripts/accessories/hair_bundle.gd').choose(target,_fit_snapshot())
  if bundle.is_empty() and target.parameters.get('construction','')=='Hair sticks':return 'Hair sticks require a visible Bun in the selected hair layer.'
  if bundle.is_empty():return 'Requires a visible Tied ponytail or Braid in the selected hair layer (0 chooses the first compatible layer). No floating fallback is displayed.'
  var start=load('res://character_lab/scripts/accessories/hair_bundle.gd').sample(bundle,float(target.parameters.position))
  if float(start.coverage)<.1:return 'This part of the selected bundle has no visible hair coverage. Move the fastener or restore that hair section.'
  if target.parameters.construction not in ['Hair tie','Scrunchie','Hair sticks'] and start.distance+(int(target.parameters.quantity)-1)*float(target.parameters.spacing)*.001>bundle.length:return 'The requested sequence exceeds this hair bundle. Reduce quantity/spacing or move it nearer the base.'
 var selected=find(id)
 if selected==null:return ''
 var a=_bounds(selected);var names=[];var warnings=[];var entry=item(id)
 if entry.get('family','')=='Leg adornment' and entry.parameters.region!='Thigh':
  var prosthetic=str(studio.config.get('prosthesis',{}).get('side','None'))
  if prosthetic!='None' and (entry.symmetrical or prosthetic=='Both' or prosthetic==entry.side):warnings.append('These wraps fit anatomical lower legs, not prosthetic shells. Hide the incompatible side.')
 if entry.get('family','')=='Toe rings':
  var prosthetic=str(studio.config.get('prosthesis',{}).get('side','None'))
  if prosthetic!='None' and (entry.symmetrical or prosthetic=='Both' or prosthetic==entry.side):warnings.append('Toe rings fit anatomical toes, not the selected prosthetic foot. Hide or remove the incompatible side.')
 for node in root().get_children():
  if node==selected or not node.visible:continue
  if a.intersects(_bounds(node)):names.append(str(item(str(node.name)).get('name',node.name)))
 if not names.is_empty():warnings.append('Placement bounds overlap: '+', '.join(names)+'. Inspect the fit; items remain independent.')
 return '\n'.join(warnings)
func _bounds(node:Node3D)->AABB:
 var bounds=AABB();var valid=false
 for child in node.get_children():
  if not child is MeshInstance3D or child.mesh==null:continue
  var box:AABB=child.global_transform*child.mesh.get_aabb()
  if valid:bounds=bounds.merge(box)
  else:bounds=box;valid=true
 return bounds

func shutdown()->void:
 closing=true;pending.clear();epoch+=1
 while thread!=null:await get_tree().process_frame

static func prepare_export(root:Node)->void:
 for child in root.get_children():prepare_export(child)
 if not root is MeshInstance3D or not root.has_meta('accessory_id') or root.mesh==null:return
 var original=root.mesh.surface_get_arrays(0);var arrays=original.duplicate();var shapes=root.mesh.surface_get_blend_shape_arrays(0);var values=[]
 for i in root.mesh.get_blend_shape_count():values.append(root.get_blend_shape_value(i))
 if root.has_meta('live_attachment_vertices'):
  arrays[Mesh.ARRAY_VERTEX]=root.get_meta('live_attachment_vertices');arrays[Mesh.ARRAY_NORMAL]=load('res://character_lab/scripts/grooming/hair_mesh_layers.gd').normals(arrays[Mesh.ARRAY_VERTEX],arrays[Mesh.ARRAY_INDEX])
  for shape in shapes:
   var points:PackedVector3Array=shape[Mesh.ARRAY_VERTEX].duplicate()
   for i in points.size():points[i]+=arrays[Mesh.ARRAY_VERTEX][i]-original[Mesh.ARRAY_VERTEX][i]
   shape[Mesh.ARRAY_VERTEX]=points;shape[Mesh.ARRAY_NORMAL]=load('res://character_lab/scripts/grooming/hair_mesh_layers.gd').normals(points,arrays[Mesh.ARRAY_INDEX])
 load('res://character_lab/scripts/accessories/components.gd').tangent_arrays(arrays)
 var mesh=ArrayMesh.new();mesh.blend_shape_mode=Mesh.BLEND_SHAPE_MODE_NORMALIZED
 for i in root.mesh.get_blend_shape_count():mesh.add_blend_shape(root.mesh.get_blend_shape_name(i))
 mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,arrays,shapes,root.get_meta('groom_lods',{}));mesh.surface_set_material(0,root.mesh.surface_get_material(0));root.mesh=mesh
 for i in values.size():root.set_blend_shape_value(i,values[i])
 root.name=str(root.get_meta('accessory_id'))+'_'+str(root.name)

func apply_expressions(values:Dictionary)->void:
 var r=root()
 if r==null:return
 for item_node in r.get_children():
  for node in item_node.get_children():
   if not node is MeshInstance3D or node.mesh==null:continue
   load('res://character_lab/scripts/appearance/expression_values.gd').apply_mesh(node,values)
func expression_surface_changed()->void:
 fit_cache={}
 for entry in collection().items:
  if entry.family=='Hair fastener' or entry.family=='Piercing' or (entry.family=='Mask' and entry.parameters.construction in ['Fitted cloth','Pleated cloth','Bandana']):request(entry.id)

static func _rebase_expression_shapes(shapes:Array,base:Array,shown:Array)->Array:
 var rotations=[]
 for i in base[Mesh.ARRAY_VERTEX].size():
  var a:Vector3=base[Mesh.ARRAY_NORMAL][i].normalized();var b:Vector3=shown[Mesh.ARRAY_NORMAL][i].normalized();rotations.append(Basis(Quaternion(a,b)) if a.length_squared()>.5 and b.length_squared()>.5 and a.dot(b)>-.7 else Basis.IDENTITY)
 var result=[]
 for original in shapes:
  var shape:Array=original.duplicate();var points:PackedVector3Array=original[Mesh.ARRAY_VERTEX].duplicate();var normals:PackedVector3Array=original[Mesh.ARRAY_NORMAL].duplicate()
  for i in points.size():points[i]=shown[Mesh.ARRAY_VERTEX][i]+rotations[i]*(points[i]-base[Mesh.ARRAY_VERTEX][i]);normals[i]=(rotations[i]*normals[i]).normalized()
  shape[Mesh.ARRAY_VERTEX]=points;shape[Mesh.ARRAY_NORMAL]=normals;result.append(shape)
 return result
