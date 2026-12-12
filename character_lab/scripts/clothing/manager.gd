extends RefCounted
## Per-character wardrobe owner. Style switches retain config records and art;
## fitted geometry is an exact transport of the current authoring skin surface.
const Catalog=preload('res://character_lab/scripts/clothing/catalog.gd')
const State=preload('res://character_lab/scripts/clothing/state.gd')
const Geometry=preload('res://character_lab/scripts/clothing/geometry.gd')
const DisplayLods=preload('res://character_lab/scripts/clothing/display_lods.gd')
const GloveFit=preload('res://character_lab/scripts/clothing/glove_fit.gd')
const Materials=preload('res://character_lab/scripts/clothing/materials.gd')
const Context=preload('res://character_lab/scripts/markings/paint_surface_context.gd')
const D=preload('res://character_lab/scripts/sculpt/dense_surface.gd')
const K=preload('res://character_lab/scripts/sculpt/dense_detail_kernel.gd')
var character:Node3D
var root:Node3D
var state:Dictionary={}
var detail:Dictionary={}
var display
var installed={}
var contexts={}
var source_arrays:Array=[]
var source_key:int=0
var installed_key:int=0
var evaluation_dependencies={}
var revision:int=0
var last_result={}
var authoring_slots={}

func _display_key(candidate)->int:
 return hash([candidate.get_instance_id(),candidate.quality,candidate.field_revision]) if candidate!=null and is_instance_valid(candidate) and is_instance_valid(candidate.node) else 0
func _find_display(body:MeshInstance3D):
 if body.has_meta('dense_underwear_display'):
  var owner:WeakRef=body.get_meta('dense_underwear_display')
  return owner.get_ref()
 return null
func _fallback_key(info:Dictionary)->int:
 # In-place coarse previews retain their mesh RID. Key actual current shape,
 # not only the resource identity; only active fallback garments use this.
 return hash([info.body.mesh.get_rid().get_id(),hash(info.arrays[Mesh.ARRAY_VERTEX]),info.get('sculpt_revision',0),hash(detail)])
func _source(candidate,force:bool=false)->Array:
 var info:Dictionary=character.get_meta('anatomy');var key=_display_key(candidate)
 if key!=0:
  if force and not candidate.full_field_current:candidate.ensure_authoring_field(detail)
  source_arrays=candidate.arrays;source_key=_display_key(candidate);return source_arrays
 key=_fallback_key(info)
 if key==source_key and source_arrays.size()==Mesh.ARRAY_MAX and not force:return source_arrays
 source_arrays=D.prepare_attributes(info.arrays);var points=D.evaluate(info.arrays[Mesh.ARRAY_VERTEX]);var normals=D.evaluate(info.arrays[Mesh.ARRAY_NORMAL])
 for i in normals.size():normals[i]=normals[i].normalized()
 source_arrays[Mesh.ARRAY_VERTEX]=K.apply(points,normals,detail);source_arrays[Mesh.ARRAY_NORMAL]=K.update_normals(source_arrays[Mesh.ARRAY_VERTEX],normals,K.local_sum(detail));source_key=key;return source_arrays
func _remove(slot:String)->void:
 if not installed.has(slot):return
 var item:Dictionary=installed[slot]
 if is_instance_valid(item.root):item.root.get_parent().remove_child(item.root);item.root.queue_free()
 installed.erase(slot);authoring_slots.erase(slot)
func reset()->void:
 if display!=null and is_instance_valid(display) and display.clothing_owner!=null and display.clothing_owner.get_ref()==self:display.clothing_owner=null
 if is_instance_valid(character) and character.has_meta('clothing_manager'):
  var owner:WeakRef=character.get_meta('clothing_manager')
  if owner.get_ref()==self:character.remove_meta('clothing_manager')
 if is_instance_valid(root):root.get_parent().remove_child(root);root.queue_free()
 character=null;root=null;display=null;state={};detail={};installed={};contexts={};source_arrays=[];source_key=0;installed_key=0;evaluation_dependencies={};authoring_slots={};revision+=1
func refresh(target:Node3D,settings:Dictionary,dense_display=null,detail_layers:Dictionary={})->Dictionary:
 if not is_instance_valid(target) or not target.has_meta('anatomy'):return {'ok':false,'error':'Clothing needs an installed anatomy surface.'}
 if target!=character:reset();character=target
 state=settings;detail=detail_layers;character.set_meta('clothing_manager',weakref(self))
 if not is_instance_valid(root):root=Node3D.new();root.name='FittedClothing';character.add_child(root)
 var info:Dictionary=character.get_meta('anatomy');var body:MeshInstance3D=info.body
 var mesh_to_character=character.global_transform.affine_inverse()*body.global_transform
 var candidate=dense_display if dense_display!=null else _find_display(body)
 if display!=candidate and display!=null and is_instance_valid(display) and display.clothing_owner!=null and display.clothing_owner.get_ref()==self:display.clothing_owner=null
 var display_changed=display!=candidate
 display=candidate
 if display!=null:display.clothing_owner=weakref(self)
 var fresh_key=_display_key(display);var changed_source=fresh_key!=installed_key
 var active_count=0;var active_layouts={};var active_plans={};var new_authoring={};var required=evaluation_dependencies;var source:Array=[];var membership_changed=false;var prior_source_key=source_key
 for slot in Catalog.slots():
  var group:Dictionary=state.get('slots',{}).get(slot,{});var style=str(group.get('active_style','none'))
  if style=='none':
   membership_changed=membership_changed or installed.has(slot);_remove(slot);continue
  active_count+=1
  if source.is_empty():
   if fresh_key==0:changed_source=prior_source_key!=_fallback_key(info)
   source=_source(display,false)
  var item:Dictionary=group.get('items',{}).get(style,{})
  if item.is_empty():return {'ok':false,'error':'Active garment has no retained item record.'}
  var build=not installed.has(slot) or installed[slot].item_uuid!=item.item_uuid or installed[slot].style_id!=style
  membership_changed=membership_changed or build
  var layout=Geometry.layout(slot,style,source) if build else installed[slot]
  if layout.is_empty():return {'ok':false,'error':'Garment construction is missing or stale: '+slot+'/'+style}
  active_layouts[slot]=layout
  var desired=int(display.quality) if display!=null and not authoring_slots.has(slot) else 4
  var plan=DisplayLods.plan(layout,desired);active_plans[slot]=plan
  membership_changed=membership_changed or int(layout.get('display_quality',4))!=int(plan.quality)
  if build:
   for index in layout.evaluation_dependencies:new_authoring[int(index)]=true
 if active_count==0:evaluation_dependencies={};installed_key=fresh_key;last_result={'ok':true,'rebuilt':0,'refitted':0,'active':0};return last_result
 if membership_changed:
  required={}
  for plan in active_plans.values():
   for index in plan.dependencies:required[int(index)]=true
 # A field revision does not mean its retained garment support is missing.
 # Low-quality previews already evaluate these exact roots and normal halos.
 # Restore the full field only when a new layout actually introduces an unseen
 # dependency, never for an ordinary shape refit or material/fit-only edit.
 var restored=false
 if display!=null and not display.full_field_current and (membership_changed or display_changed):
  var needed=required.duplicate()
  for index in new_authoring:needed[int(index)]=true
  for index in needed:
   if not display.required_indices.has(index):
    source=_source(display,true);restored=true;break
  if restored and not display.full_field_current:return {'ok':false,'error':'Full garment authoring support could not be completed.'}
 var rebuilt=0;var refitted=0;evaluation_dependencies=required
 for slot in Catalog.slots():
  var group:Dictionary=state.get('slots',{}).get(slot,{});var style=str(group.get('active_style','none'))
  if style=='none':continue
  var item:Dictionary=group.items[style];var fit_key=hash(item.fit);var material_key=hash(item.material)
  var build=not installed.has(slot) or installed[slot].item_uuid!=item.item_uuid or installed[slot].style_id!=style
  if build:
   _remove(slot);var layout:Dictionary=active_layouts[slot]
   if layout.is_empty():return {'ok':false,'error':'Garment construction is missing or stale: '+slot+'/'+style}
   var item_root=Node3D.new();item_root.name=slot.capitalize();root.add_child(item_root)
   var record={'item':item,'item_uuid':str(item.item_uuid),'slot':slot,'style_id':style,'uv_layout_version':int(item.uv_layout_version),'paint_key':Context.key(item),'root':item_root,'components':[],'authoring_dependencies':layout.evaluation_dependencies,'evaluation_dependencies':active_plans[slot].dependencies,'display_quality':4,'authoring_current':true,'paint_owner':weakref(self),'fit_key':fit_key,'material_key':material_key,'geometry_revision':revision}
   if slot=='gloves':record.corridor_support=layout.get('corridor_support',{});record.glove_fit=GloveFit.prepare(source,body.skin,body.get_node_or_null(body.skeleton),layout)
   var role_materials={}
   for authored in layout.components:
    var node=MeshInstance3D.new();node.name=str(authored.component_id).replace('-','_');item_root.add_child(node);node.skin=body.skin;node.transform=mesh_to_character;var skeleton=body.get_node_or_null(body.skeleton)
    if skeleton!=null:node.skeleton=node.get_path_to(skeleton)
    var component=Geometry.instantiate(authored,node,source,item,slot,record.get('glove_fit',{}))
    if not role_materials.has(str(component.role)):role_materials[str(component.role)]=Materials.create(item,str(component.role))
    var material=role_materials[str(component.role)];node.material_override=material;component.material=material;component.materials=[material];component.authoring_arrays=component.arrays;component.transform=node.transform;component.authoring_refs=component.refs;component.authoring_weights=component.weights
    for pair in [['clothing_item_id',str(item.item_uuid)],['clothing_slot',slot],['clothing_style',style],['clothing_uv_layout',int(item.uv_layout_version)],['clothing_geometry_revision',component.mesh_revision],['clothing_paintable',true],['clothing_component_id',component.component_id]]:node.set_meta(pair[0],pair[1])
    record.components.append(component)
   record.all_components=record.components.duplicate();installed[slot]=record;rebuilt+=1
  var record:Dictionary=installed[slot];record.item=item
  var plan:Dictionary=active_plans[slot];var quality_changed=build or int(record.get('display_quality',4))!=int(plan.quality);record.evaluation_dependencies=plan.dependencies
  var fit_changed=record.fit_key!=fit_key
  if slot=='gloves' and not build and changed_source:record.glove_fit=GloveFit.prepare(source,body.skin,body.get_node_or_null(body.skeleton),record,record.get('glove_fit',{}))
  for component in record.all_components:
   if slot=='gloves':GloveFit.bind(component,record.get('glove_fit',{}))
   component.item=item
   if component.node.skin!=body.skin:component.node.skin=body.skin
   if component.node.transform!=mesh_to_character:component.node.transform=mesh_to_character
   component.transform=mesh_to_character
   if not quality_changed and not build and (changed_source or fit_changed):
    if _update_component(record,component,source):refitted+=1
   if build or record.material_key!=material_key:Materials.update(component.material,item,str(component.role))
  if quality_changed:
   _set_display(record,plan,source,build);refitted+=record.all_components.size() if not build else 0
  if build or record.material_key!=material_key or record.get('paint_record')!=item.paint_layers:
   var paint_key=Context.key(item)
   if not contexts.has(paint_key):var context=Context.new();context.paint_key=paint_key;contexts[paint_key]=context
   record.paint_context=contexts[paint_key]
   var bound={}
   for component in record.all_components:
    var material_id=component.material.get_instance_id()
    if not bound.has(material_id):contexts[paint_key].bind(component.material,item.paint_layers);bound[material_id]=true
  _apply_compatibility(record)
  record.fit_key=fit_key;record.material_key=material_key;record.paint_record=item.paint_layers;record.geometry_revision=revision
 revision+=1;installed_key=_display_key(display);var notices=[]
 for record in installed.values():
  if not str(record.get('compatibility_notice','')).is_empty():notices.append(record.compatibility_notice)
 last_result={'ok':true,'rebuilt':rebuilt,'refitted':refitted,'active':installed.size(),'notices':notices,'restored_full_field':restored};return last_result

func on_display_installed(candidate)->void:
 if is_instance_valid(character) and not state.is_empty():refresh(character,state,candidate,detail)
func on_display_updated(candidate,changed:Dictionary,normal_changed:Dictionary)->void:
 if candidate!=display:return
 var start=Time.get_ticks_usec();source_arrays=candidate.arrays;source_key=_display_key(candidate);var changed_components=0;var dirty_records=0;var glove_ms=0.;var geometry_ms=0.;var stages=[]
 for record in installed.values():
  if int(record.get('display_quality',4))==0:record.authoring_current=false
  var local_changed={};var local_normals={}
  if record.evaluation_dependencies.size()<changed.size()+normal_changed.size():
   for index in record.evaluation_dependencies:
    if changed.has(index):local_changed[index]=true
    if normal_changed.has(index):local_normals[index]=true
  else:
   for index in changed:
    if record.evaluation_dependencies.has(int(index)):local_changed[int(index)]=true
   for index in normal_changed:
    if record.evaluation_dependencies.has(int(index)):local_normals[int(index)]=true
  # Dense support includes roots, normal halos and opposing corridor faces,
  # but not canonical bone anchors. A changed rest rig still needs the existing
  # full glove fit even when those dense entries did not move. An unchanged key
  # retains the no-fit/no-upload path for unrelated edits.
  if local_changed.is_empty() and local_normals.is_empty():
   if record.slot!='gloves':continue
   var info:Dictionary=character.get_meta('anatomy');var body:MeshInstance3D=info.body
   if int(record.get('glove_fit',{}).get('rig_key',-1))==GloveFit.current_rig_key(body.skin,body.get_node_or_null(body.skeleton)):continue
  dirty_records+=1;var rig_changed=false;var record_components=0
  if record.slot=='gloves':
   var prepare_start=Time.get_ticks_usec();var info:Dictionary=character.get_meta('anatomy');var body:MeshInstance3D=info.body
   record.glove_fit=GloveFit.prepare(source_arrays,body.skin,body.get_node_or_null(body.skeleton),record,record.get('glove_fit',{}),local_changed,local_normals);rig_changed=record.glove_fit.get('rig_changed',false);glove_ms+=(Time.get_ticks_usec()-prepare_start)/1000.;var prepared=record.glove_fit.get('prepare_stages',{}).duplicate();prepared.slot='gloves';prepared.component='source_preparation';stages.append(prepared)
   for root_index in record.glove_fit.get('corridor_changed',{}):local_normals[root_index]=true
  var geometry_start=Time.get_ticks_usec()
  for component in record.all_components:
   if record.slot=='gloves':GloveFit.bind(component,record.get('glove_fit',{}))
   if _update_component(record,component,source_arrays,{} if rig_changed else local_changed,{} if rig_changed else local_normals):changed_components+=1;record_components+=1;var active:Dictionary=component.get('render_proxy',component);var stage=active.last_evaluate.duplicate();stage.slot=record.slot;stage.component=component.component_id;stages.append(stage)
  geometry_ms+=(Time.get_ticks_usec()-geometry_start)/1000.
  if record_components>0:record.geometry_revision=revision
 revision+=1;installed_key=source_key;last_result={'ok':true,'changed_components':changed_components,'dirty_records':dirty_records,'local':true,'glove_prepare_ms':glove_ms,'geometry_ms':geometry_ms,'fit_ms':(Time.get_ticks_usec()-start)/1000.,'stages':stages}

func on_authoring_completed(candidate)->void:
 # Background completion fills unseen vertices. The exact retained garment
 # dependency field already matches; adopt references/revision without a refit.
 if candidate!=display:return
 source_arrays=candidate.arrays;source_key=_display_key(candidate);installed_key=source_key
 # Full body completion does not silently promote preview garment support.
 # Explicit artwork/export/quality transitions complete stale full components.

func refresh_changed(target:Node3D,settings:Dictionary,changed:Dictionary,normal_changed:Dictionary,dense_display=null,detail_layers:Dictionary={})->Dictionary:
 var candidate=dense_display if dense_display!=null else _find_display(target.get_meta('anatomy').body)
 if target!=character or candidate!=display:return refresh(target,settings,candidate,detail_layers)
 state=settings;detail=detail_layers
 if candidate!=null:
  # DenseDisplay already forwarded exact dense IDs and normal halo at install/
  # coarse/fine commits. Do not reinterpret coarse IDs as dense IDs or fit twice.
  if installed_key!=_display_key(candidate):return refresh(target,settings,candidate,detail_layers)
  return {'ok':true,'changed_components':0,'already_current':true}
 # Fallback updates are full exact dense evaluation: this path is only used
 # while no dense display is installed, never per-dab once the display exists.
 source_key=0;return refresh(target,settings,null,detail_layers)
func descriptor_for(slot:String)->Dictionary:return installed.get(slot,{})
func descriptors(_target=null)->Array:return installed.values()
func targets()->Array:return descriptors()

func _apply_compatibility(record:Dictionary)->void:
 var active=[];var hidden_sides={}
 for component in record.all_components:
  var hidden=false
  if record.slot=='shoes':
   for region in character.get_meta('prosthesis_regions',[]):
    if float(region.sign)==float(component.side):hidden=true;hidden_sides[component.side]=true
  component.node.visible=not hidden;component.node.set_meta('clothing_compatibility_hidden',hidden)
  if not hidden:active.append(component)
 record.components=active
 record.compatibility_notice='Footwear is temporarily hidden on replaced limbs; its fit and artwork are retained. Prosthetic-foot fitting is not supported in this cohort.' if not hidden_sides.is_empty() else ''

func prepare_export(export_root:Node)->Dictionary:
 var completed=prepare_authoring()
 if not completed.ok:return completed
 var live={}
 for record in installed.values():
  for component in record.all_components:live[str(record.item_uuid)+':'+str(component.component_id)]=component
 for node in export_root.find_children('*','MeshInstance3D',true,false):
  if bool(node.get_meta('clothing_compatibility_hidden',false)):node.get_parent().remove_child(node);node.free();continue
  var key=str(node.get_meta('clothing_item_id',''))+':'+str(node.get_meta('clothing_component_id',''))
  if not live.has(key):continue
  # GPU region uploads need not update ArrayMesh's retained CPU arrays. Export
  # the authoritative current fit, then generate portable UV tangents once.
  var component:Dictionary=live[key];var mesh=ArrayMesh.new();mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,component.arrays)
  var surface=SurfaceTool.new();surface.create_from(mesh,0);surface.generate_tangents();var arrays:Array=component.arrays.duplicate();arrays[Mesh.ARRAY_TANGENT]=surface.commit_to_arrays()[Mesh.ARRAY_TANGENT]
  # Do not round-trip UV/skin weights through SurfaceTool's decoded buffers;
  # retain original authoring attributes and only take the new tangent stream.
  var fitted=ArrayMesh.new();fitted.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,arrays);fitted.surface_set_material(0,component.material);node.mesh=fitted;node.custom_aabb=component.bounds

 return {'ok':true}

func _set_display(record:Dictionary,plan:Dictionary,source:Array,fresh_authoring:bool=false)->void:
 for component in record.all_components:
  if plan.indices.has(str(component.component_id)):
   var result=DisplayLods.project(component,plan.indices[str(component.component_id)])
   if result.get('ok',false):
    var proxy:Dictionary=result.component;proxy.item=record.item;Geometry.evaluate(proxy,source,{});DisplayLods.install_mesh(proxy);component.render_proxy=proxy;component.mesh_revision=proxy.mesh_revision;continue
  # Fresh full components were already fitted/installed by instantiate().
  # Avoid a second whole garment fit just to select its unchanged full fallback.
  if not fresh_authoring:
   Geometry.evaluate(component,source,{});component.erase('render_proxy');DisplayLods.install_mesh(component)
  component.authoring_arrays=component.arrays
 record.display_quality=int(plan.quality);record.authoring_current=int(plan.quality)!=0
 record.support_revision=hash([record.item_uuid,record.display_quality,record.evaluation_dependencies])

func _update_component(record:Dictionary,component:Dictionary,source:Array,changed:Dictionary={},normal_changed:Dictionary={})->bool:
 var active:Dictionary=component.get('render_proxy',component);active.item=record.item
 if not Geometry.update(active,source,changed,normal_changed):return false
 if component.has('render_proxy'):
  component.mesh_revision=maxi(int(component.mesh_revision)+1,int(active.mesh_revision));active.mesh_revision=component.mesh_revision;active.node.set_meta('clothing_geometry_revision',active.mesh_revision);record.authoring_current=false
 else:component.authoring_arrays=component.arrays
 return true

func _refresh_dependencies()->void:
 var required={}
 for record in installed.values():
  for index in record.evaluation_dependencies:required[int(index)]=true
 evaluation_dependencies=required

func prepare_authoring(slot:String='',show_full:bool=false,item_uuid:String='')->Dictionary:
 if not slot.is_empty() and (not installed.has(slot) or (not item_uuid.is_empty() and str(installed[slot].item_uuid)!=item_uuid)):return {'ok':false,'error':'The selected garment changed before authoring could begin.'}
 var records=installed.values() if slot.is_empty() else [installed[slot]];var needed=false
 for record in records:needed=needed or not bool(record.get('authoring_current',true)) or (show_full and int(record.get('display_quality',4))==0)
 if not needed:
  if show_full:
   for record in records:authoring_slots[str(record.slot)]=str(record.item_uuid)
  return {'ok':true}
 if display!=null and not display.full_field_current:
  display.ensure_authoring_field(detail)
  if not display.full_field_current:return {'ok':false,'error':'Full garment authoring support is not ready.'}
 var source=_source(display,false)
 for record in records:
  if not bool(record.get('authoring_current',true)):
   for component in record.all_components:
    Geometry.evaluate(component,source,{});component.authoring_arrays=component.arrays
   record.authoring_current=true
  if show_full:
   authoring_slots[str(record.slot)]=str(record.item_uuid)
   for component in record.all_components:
    component.erase('render_proxy');DisplayLods.install_mesh(component)
   record.display_quality=4;record.evaluation_dependencies=record.authoring_dependencies
  record.geometry_revision=revision
 revision+=1;_refresh_dependencies();return {'ok':true}

func end_authoring(slot:String,item_uuid:String='')->Dictionary:
 if not authoring_slots.has(slot):return {'ok':true}
 if not item_uuid.is_empty() and str(authoring_slots[slot])!=item_uuid:return {'ok':false,'error':'Garment authoring target changed before it was released.'}
 var saved=str(authoring_slots[slot]);authoring_slots.erase(slot)
 if not is_instance_valid(character):return {'ok':true}
 var result=refresh(character,state,display,detail)
 if not result.ok:authoring_slots[slot]=saved
 return result
