class_name PredatorLabCharacterAnatomy
extends RefCounted
## Independent runtime for the CC0 MakeHuman anatomical data library.
const Sculpt=preload('res://character_lab/scripts/sculpt/sculpt_layers.gd')
const ASSET_PATH = "res://character_lab/assets/anatomy/"
var metadata: Dictionary
var catalog: Array
var sparse_bytes: PackedByteArray
var source_base := PackedVector3Array()
var entries: Dictionary = {}
var _morph_record_cache:Dictionary={}
var breast_shapes:Dictionary={}
static var use_smile_contact_corrective := true
var expression_surface_normals=preload("res://character_lab/scripts/anatomy/expression_surface_normals.gd").new()
var hand_details=preload("res://character_lab/scripts/anatomy/hand_details.gd").new()
var expression_transport=preload("res://character_lab/scripts/anatomy/expression_transport.gd").new()
var jaw_action=preload("res://character_lab/scripts/anatomy/jaw_action.gd").new()
var lip_contact=preload("res://character_lab/scripts/anatomy/lip_contact.gd").new()
var _smile_contact_cache:Dictionary={}
var brow_action_correctives:Dictionary={}
var use_muscle_surface := true
var muscle_soft_volume:PackedByteArray=FileAccess.get_file_as_bytes(ASSET_PATH+"muscle_soft_volume.bin")
var muscle_soft_values:PackedFloat32Array=muscle_soft_volume.to_float32_array()
var _expression_sparse_cache:Dictionary={}
var _proxy_expression_reference_cache:Dictionary={}
var expression_normal_cache:Dictionary={}
var use_expression_normals:=true
var preview_arrays:Dictionary={}
var preview_meshes:Dictionary={}
var proxy_dependencies:Dictionary={}
var physical_dimensions=preload("res://character_lab/scripts/anatomy/physical_dimensions.gd").new()
var _last_source := PackedVector3Array()
var canonical_source_cache:=PackedVector3Array()
var canonical_values_cache:Dictionary={}
var source_transform_cache:Dictionary={}
var face_stage_base:=PackedVector3Array()
var face_stage_result:=PackedVector3Array()
const FACE_SCALARS=["nose_tip_height","_mouth_target_sides","chin_size","upper_lip_roll","lower_lip_roll","lower_lip_contour","philtrum_width","philtrum_height","philtrum_projection","philtrum_groove","nose_extrude","nose_extrude_falloff","_face_sides","eye_depth","upper_lid_arch","lower_lid_arch","face_length","jaw_width","ear_size","eye_scale","eye_width","eye_height_scale","eye_opening","forehead_slope","face_age","nostril_definition","lip_alignment"]
var _hidden_body: Dictionary = {}
var region_fields = preload("res://character_lab/scripts/anatomy/region_fields.gd").new()
var curve_fields = preload('res://character_lab/scripts/anatomy/curve_fields.gd').new()
var face_fields = preload('res://character_lab/scripts/anatomy/face_fields.gd').new()

func _init() -> void:
 Sculpt.initialize()
 var brow_data=JSON.parse_string(FileAccess.get_file_as_string(ASSET_PATH+'regions/brow_action_corrective.json'))
 for action in brow_data.actions:
  var row:Dictionary=brow_data.actions[action];var offsets={}
  for i in row.indices.size():
   var d=row.deltas[i];offsets[int(row.indices[i])]=Vector3(d[0],d[1],d[2])
  brow_action_correctives[action]=offsets
 var breast_data=JSON.parse_string(FileAccess.get_file_as_string(ASSET_PATH+"breast_shapes.json"))
 if breast_data is Dictionary:breast_shapes=breast_data.get("targets",{})
 if FileAccess.file_exists(ASSET_PATH+'expression_normals.bin'):
  var f=FileAccess.open_compressed(ASSET_PATH+'expression_normals.bin',FileAccess.READ,FileAccess.COMPRESSION_ZSTD)
  if f:
   var cache=f.get_var();f.close()
   if cache is Dictionary and cache.get('version',0)==1 and cache.get('body_sha256','')==FileAccess.get_sha256(ASSET_PATH+'muscle_surface.res') and cache.get('human_sha256','')==FileAccess.get_sha256(ASSET_PATH+'human.glb'):expression_normal_cache=cache.meshes
 metadata = JSON.parse_string(FileAccess.get_file_as_string(ASSET_PATH + "anatomy_meta.json"))
 catalog = JSON.parse_string(FileAccess.get_file_as_string(ASSET_PATH + "morph_catalog.json"))
 sparse_bytes = FileAccess.get_file_as_bytes(ASSET_PATH + "morphs.bin")
 for p in metadata.source_positions:
  source_base.append(Vector3(p[0],p[1],p[2]))
 var mask: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(ASSET_PATH + "underwear_body_mask.json"))
 for vi in mask.source_delete_vertices:
  _hidden_body[int(vi)] = true
 for entry in catalog:
  entries[entry.id] = entry

func load_character() -> Node3D:
 var character: Node3D = load(ASSET_PATH + "human.glb").instantiate()
 character.name = "Character"
 var mesh_map: Dictionary = {}
 _collect_meshes(character, mesh_map)
 if use_muscle_surface and FileAccess.file_exists(ASSET_PATH+'muscle_surface.res'):
  mesh_map.Body.mesh=load(ASSET_PATH+'muscle_surface.res')
  metadata.meshes.Body=JSON.parse_string(FileAccess.get_file_as_string(ASSET_PATH+'muscle_surface.json'))
 if mesh_map.has("Underwear"):
  var old_suit: Node=mesh_map.Underwear
  old_suit.get_parent().remove_child(old_suit);old_suit.free();mesh_map.erase("Underwear")
 for key in mesh_map:
  var mi: MeshInstance3D = mesh_map[key]
  mi.set_meta("anatomy_base_mesh",mi.mesh)
  preview_arrays[key]=mi.mesh.surface_get_arrays(0)
  preview_meshes[key]=mi.mesh
  var dependencies={}
  if metadata.meshes.has(key):
   for i in metadata.meshes[key].refs.size():
    for ref in metadata.meshes[key].refs[i]:
     var vi=int(ref)
     if not dependencies.has(vi):dependencies[vi]=[]
     dependencies[vi].append(i)
  proxy_dependencies[key]=dependencies
  mi.skin = mi.skin.duplicate()
  if key == "Eyes":
   var eye_material: StandardMaterial3D = mi.mesh.surface_get_material(0).duplicate()
   eye_material.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA_SCISSOR
   eye_material.alpha_scissor_threshold = 0.1
   mi.material_override = eye_material
 character.set_meta("anatomy_mesh_map",mesh_map)
 _create_animations(character)
 return character

func _collect_meshes(node: Node, out: Dictionary) -> void:
 if node is MeshInstance3D:
  out[str(node.name)] = node
 for c in node.get_children():
  _collect_meshes(c,out)

func apply_morphs(character: Node3D, values: Dictionary, prepared:Dictionary={},cancelled:Callable=Callable()) -> Dictionary:
 prepared=load('res://character_lab/scripts/anatomy/preview_evaluation.gd').complete_authoring(self,values,prepared)
 var started := Time.get_ticks_msec()
 var physical_factors:Dictionary=prepared.get('physical_factors',{}).duplicate()
 var source:PackedVector3Array=prepared.source_positions if not prepared.is_empty() else compute_source(values,physical_factors)
 _last_source=source
 var mesh_map: Dictionary = character.get_meta("anatomy_mesh_map")
 var expression_scales=face_fields.get_expression_scales(values)
 var jaw_pivot=jaw_action.current_pivot(source)
 if physical_factors.is_empty() and values.has("_height_m"):physical_factors=physical_dimensions.offset_factors(values)
 var tissue_weights=curve_fields.tissue_weights(values.get("_curves",{}),source.size(),values.has("_height_m"),1.+.56*clampf(float(values.get("body_feminine",0.)),0.,1.))
 var arrays_out: Dictionary = {}
 for key in mesh_map:
  if cancelled.is_valid() and cancelled.call():return {'cancelled':true}
  if not metadata.meshes.has(key):
   continue
  var mi: MeshInstance3D = mesh_map[key]
  var base: ArrayMesh = mi.get_meta("anatomy_base_mesh")
  var arrays: Array = base.surface_get_arrays(0)
  var verts:PackedVector3Array
  var normals:PackedVector3Array
  var contact_displacement:PackedVector3Array=prepared.get("contact_displacement",PackedVector3Array()) if key=="Body" else PackedVector3Array()
  if prepared.has('surfaces') and prepared.surfaces.has(key):
   arrays=prepared.surfaces[key].duplicate()
   verts=arrays[Mesh.ARRAY_VERTEX];normals=arrays[Mesh.ARRAY_NORMAL]
   if key=='Body' and prepared.has('sculpt_base'):
    mi.set_meta('sculpt_base_vertices',prepared.sculpt_base.vertices);mi.set_meta('sculpt_base_normals',prepared.sculpt_base.normals)
  else:
   var base_vertices: PackedVector3Array = arrays[Mesh.ARRAY_VERTEX]
   var base_normals: PackedVector3Array = arrays[Mesh.ARRAY_NORMAL]
   verts = PackedVector3Array()
   var refs: Array = metadata.meshes[key].refs
   var weights: Array = metadata.meshes[key].weights
   var offsets: Array = metadata.meshes[key].offsets
   verts.resize(refs.size())
   for i in refs.size():
    var r: Array = refs[i]
    var w: Array = weights[i]
    var o: Array = offsets[i]
    var offset_scale=1.0
    if key=='Body' and metadata.meshes.Body.has('normal_vertex_map'):
     offset_scale=tissue_weights[int(r[0])]*w[0]+tissue_weights[int(r[1])]*w[1]+tissue_weights[int(r[2])]*w[2]
    var offset=(_covered_muscle_offset(i,Vector3(o[0],o[1],o[2]),values) if key=="Body" else Vector3(o[0],o[1],o[2]))*offset_scale
    if key=='Eyes':offset*=Vector3(clampf(float(values.get('eye_scale',1.)),.65,1.5),clampf(float(values.get('eye_scale',1.)),.65,1.5),1.0)
    if not physical_factors.is_empty() and offset.length_squared()>1.e-18:
     var reference=source_base[int(r[0])]*w[0]+source_base[int(r[1])]*w[1]+source_base[int(r[2])]*w[2]
     var aw=float(physical_dimensions.arm_weights[int(r[0])])*w[0]+float(physical_dimensions.arm_weights[int(r[1])])*w[1]+float(physical_dimensions.arm_weights[int(r[2])])*w[2]
     offset=physical_dimensions.transform_offset(offset,reference,aw,physical_factors)
    verts[i]=source[int(r[0])]*w[0]+source[int(r[1])]*w[1]+source[int(r[2])]*w[2]+offset
   if key=='Body':
    var before_contact=verts.duplicate()
    verts=lip_contact.translate_profiles(verts,source,source_base,face_fields.lip_profiles,face_fields.lip_translation,metadata.meshes.Body,values,float(physical_factors.get('head',1.)))
    verts=lip_contact.apply(verts,float(physical_factors.get('head',1.)))
    contact_displacement=verts.duplicate()
    for i in verts.size():contact_displacement[i]-=before_contact[i]
   normals = _normals(verts,arrays[Mesh.ARRAY_INDEX],metadata.meshes[key].get("normal_vertex_map",metadata.meshes[key].source_vertex_map))
   if key=='Body':
    mi.set_meta('sculpt_base_vertices',verts);mi.set_meta('sculpt_base_normals',normals)
    if Sculpt.enabled(values.get('_sculpt_layers',{})):
     verts=Sculpt.apply(verts,normals,values.get('_sculpt_layers',{}))
     normals=_normals(verts,arrays[Mesh.ARRAY_INDEX],metadata.meshes[key].get('normal_vertex_map',metadata.meshes[key].source_vertex_map))
   if key == "Underwear":
    for i in verts.size():
     verts[i] += normals[i] * 0.004
   if key == "Body":
    mi.set_meta("full_indices",arrays[Mesh.ARRAY_INDEX])
   arrays[Mesh.ARRAY_VERTEX] = verts
   arrays[Mesh.ARRAY_NORMAL] = normals
   # Rebuild tangent frames for the actually deformed surface, not the imported
   # neutral mesh. This is required by baked anatomical tangent-space relief.
   var tangent_mesh=ArrayMesh.new()
   tangent_mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,arrays)
   var tangent_tool=SurfaceTool.new();tangent_tool.create_from(tangent_mesh,0)
   tangent_tool.generate_tangents()
   arrays[Mesh.ARRAY_TANGENT]=tangent_tool.commit_to_arrays()[Mesh.ARRAY_TANGENT]
  # Imported GLTF uses NORMALIZED absolute morph shapes. Move each shape with base.
  var sparse_shapes=_expression_sparse(base)
  var contact_indices=PackedInt32Array()
  if key=='Body' and use_smile_contact_corrective:
   contact_indices.append_array(_smile_contact_offsets('mouthSmileLeft').indices);contact_indices.append_array(_smile_contact_offsets('mouthSmileRight').indices)
  # The rest-contact guard is a collision correction, not a change of facial
  # anatomy. Feeding its compressed lip edges into the deformation gradient
  # multiplies authored opening/smile offsets by artificial near-contact shear.
  # Keep the corrected neutral surface, but transport actions through anatomical
  # shape + user sculpt without that guard displacement.
  var transport_vertices=verts
  var transport_normals=normals
  if key=='Body' and contact_displacement.size()==verts.size():
   transport_vertices=verts.duplicate()
   var moved_contact=PackedInt32Array()
   for i in verts.size():
    if contact_displacement[i]!=Vector3.ZERO:
     transport_vertices[i]-=contact_displacement[i];moved_contact.append(i)
   # Undoing lip contact changes only the local normal halo, not all torso,
   # hand and leg normals on every release-finalization job.
   if not moved_contact.is_empty():transport_normals=expression_surface_normals.update(base,metadata.meshes.Body.get('normal_vertex_map',metadata.meshes.Body.source_vertex_map),transport_vertices,normals,moved_contact).normals
  var expression_frames=expression_transport.frames(base,transport_vertices,transport_normals,sparse_shapes,expression_normal_cache.get(key,[]),contact_indices) if not sparse_shapes.is_empty() else {}
  var original_normals:PackedVector3Array=base.surface_get_arrays(0)[Mesh.ARRAY_NORMAL]
  var original_points:PackedVector3Array=base.surface_get_arrays(0)[Mesh.ARRAY_VERTEX]
  var expression_references=_proxy_expression_references(key) if key!='Body' and not physical_factors.is_empty() else {}
  var shapes:Array=[]
  for shape_index in sparse_shapes.size():
   if cancelled.is_valid() and cancelled.call():return {'cancelled':true}
   var sparse=sparse_shapes[shape_index]
   var brow_extra:Dictionary=brow_action_correctives.get(str(base.get_blend_shape_name(shape_index)),{}) if key=='Body' else {}
   var sv=verts.duplicate()
   for j in sparse.indices.size():
    var i:int=sparse.indices[j];var delta:Vector3=sparse.deltas[j]+brow_extra.get(int(sparse.indices[j]),Vector3.ZERO)
    if str(base.get_blend_shape_name(shape_index))=='jawOpen' and key in ['Body','Teeth','Tongue']:
     delta=jaw_action.transport(original_points[i],verts[i],delta,jaw_pivot,float(physical_factors.get('head',1.)))
    elif key=='Body' and bool(sparse.get('coherent_oral',false)):
     delta*=float(physical_factors.get('head',1.))
    elif key in ['Teeth','Tongue']:
     # Rigid teeth / oral actions must not inherit independent one-ring shear.
     delta*=float(physical_factors.get('head',1.))
    elif expression_transport.has_frame(expression_frames,i):delta=expression_transport.delta(expression_frames,i,delta)
    else:
     if key=='Body':delta*=expression_scales[int(metadata.meshes[key].source_vertex_map[i])]
     if not physical_factors.is_empty():
      if key=='Body':
       var source_index=int(metadata.meshes[key].source_vertex_map[i]);delta=physical_dimensions.transform_offset(delta,source_base[source_index],float(physical_dimensions.arm_weights[source_index]),physical_factors)
      else:delta=physical_dimensions.transform_offset(delta,expression_references.positions[i],expression_references.arm_weights[i],physical_factors)
    sv[i]+=delta
   if key=='Body' and str(base.get_blend_shape_name(shape_index)) in ['eyeBlinkLeft','eyeBlinkRight']:
    sv=load('res://character_lab/scripts/anatomy/eyelid_action_fields.gd').close_current(sv,source,face_fields.eye_helper_indices,str(base.get_blend_shape_name(shape_index)))
   if key=='Body' and face_fields.use_fullness_corrective and face_fields.use_fullness_jaw_transfer and base.get_blend_shape_name(shape_index)=='jawOpen':
    var fat=clampf(float(values.get('head-fat-incr',0.)),0.,2.);var transfer=face_fields.jaw_transfer
    for j in transfer.indices.size():
     var d=transfer.deltas[j];sv[int(transfer.indices[j])]+=Vector3(d[0],d[1],d[2])*fat
   var contact_corrected=key=='Body' and use_smile_contact_corrective and str(base.get_blend_shape_name(shape_index)) in ['mouthSmileLeft','mouthSmileRight']
   if contact_corrected:
    var contact=_smile_contact_offsets(str(base.get_blend_shape_name(shape_index)))
    for j in contact.indices.size():
     var i:int=contact.indices[j];var source_index=int(metadata.meshes.Body.source_vertex_map[i]);var delta:Vector3=contact.deltas[j]
     if expression_transport.has_frame(expression_frames,i):delta=expression_transport.delta(expression_frames,i,delta)
     else:
      delta*=expression_scales[source_index]
      if not physical_factors.is_empty():delta=physical_dimensions.transform_offset(delta,source_base[source_index],float(physical_dimensions.arm_weights[source_index]),physical_factors)
     sv[i]+=delta
   var shape:Array=[];shape.resize(Mesh.ARRAY_MAX)
   shape[Mesh.ARRAY_VERTEX]=sv
   var shape_normals=normals
   var shape_tangents=arrays[Mesh.ARRAY_TANGENT]
   if key not in ['Body','Teeth','Tongue'] and use_expression_normals and expression_normal_cache.has(key) and shape_index<expression_normal_cache[key].size():
    var detail=expression_normal_cache[key][shape_index]
    if not detail.indices.is_empty():
     shape_normals=normals.duplicate();shape_tangents=arrays[Mesh.ARRAY_TANGENT].duplicate()
     for n in detail.indices.size():
      var vertex:int=detail.indices[n]
      if vertex>=shape_normals.size():continue
      var normal_change:Vector3=detail.deltas[n]
      if expression_transport.has_frame(expression_frames,vertex):normal_change=expression_transport.normal_delta(expression_frames,vertex,original_normals[vertex],normal_change)
      var normal:Vector3=(normals[vertex]+normal_change).normalized();shape_normals[vertex]=normal
      var t=Vector3(shape_tangents[vertex*4],shape_tangents[vertex*4+1],shape_tangents[vertex*4+2])
      t=(t-normal*normal.dot(t)).normalized()
      shape_tangents[vertex*4]=t.x;shape_tangents[vertex*4+1]=t.y;shape_tangents[vertex*4+2]=t.z
   if key in ['Body','Teeth','Tongue'] and use_expression_normals:
    var moved:PackedInt32Array=sparse.indices.duplicate()
    if contact_corrected:moved.append_array(_smile_contact_offsets(str(base.get_blend_shape_name(shape_index))).indices)
    var actual=expression_surface_normals.update(base,metadata.meshes[key].get('normal_vertex_map',metadata.meshes[key].source_vertex_map),sv,normals,moved)
    shape_normals=actual.normals;shape_tangents=arrays[Mesh.ARRAY_TANGENT].duplicate()
    for i in actual.indices:
     var normal:Vector3=shape_normals[i];var tangent=Vector3(shape_tangents[i*4],shape_tangents[i*4+1],shape_tangents[i*4+2]);tangent=(tangent-normal*normal.dot(tangent)).normalized()
     shape_tangents[i*4]=tangent.x;shape_tangents[i*4+1]=tangent.y;shape_tangents[i*4+2]=tangent.z
   shape[Mesh.ARRAY_NORMAL]=shape_normals
   shape[Mesh.ARRAY_TANGENT]=shape_tangents
   shapes.append(shape)
  var mesh := ArrayMesh.new()
  mesh.blend_shape_mode = Mesh.BLEND_SHAPE_MODE_NORMALIZED
  for i in base.get_blend_shape_count():
   mesh.add_blend_shape(base.get_blend_shape_name(i))
  var display_arrays=arrays
  if key=='Body' and mi.has_meta('underwear_visible_indices'):
   display_arrays=arrays.duplicate();display_arrays[Mesh.ARRAY_INDEX]=mi.get_meta('underwear_visible_indices')
  mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,display_arrays,shapes)
  mesh.surface_set_material(0,base.surface_get_material(0))
  mi.mesh = mesh
  if key=="Body":mi.set_meta("expression_arrays",shapes);mi.set_meta("expression_reference_vertices",verts);mi.set_meta("expression_reference_normals",normals)
  arrays_out[key] = arrays
 var skeleton := _find_skeleton(character)
 if skeleton:
  _fit_skeleton(skeleton,mesh_map,source,values.has("_height_m"))
  skeleton.reset_bone_poses()
 var body: MeshInstance3D = mesh_map.Body
 var body_vertices:PackedVector3Array=arrays_out.Body[Mesh.ARRAY_VERTEX]
 var aabb := AABB(body_vertices[0],Vector3.ZERO)
 for position in body_vertices:aabb=aabb.expand(position)
 var marks := _landmarks(source)
 marks["height"] = aabb.size.y
 marks["head_center"] = marks.get("head",Vector3(0,1.55,0)) + Vector3(0,0.08,0)
 return {"physical_factors":physical_factors,"body":body,"arrays":arrays_out.Body,"surfaces":arrays_out,"meshes":mesh_map,"landmarks":marks,"skeleton":skeleton,"source_positions":source,"bounds":aabb,"build_ms":Time.get_ticks_msec()-started}

func _normals(vertices: PackedVector3Array, indices: PackedInt32Array, source_map: Array = []) -> PackedVector3Array:
 var n := PackedVector3Array()
 n.resize(vertices.size())
 for i in range(0,indices.size(),3):
  var a := indices[i]
  var b := indices[i+1]
  var c := indices[i+2]
  # Godot importer reverses winding from glTF; face cross needs reversal.
  var normal := (vertices[c]-vertices[a]).cross(vertices[b]-vertices[a])
  n[a]+=normal; n[b]+=normal; n[c]+=normal
 if not source_map.is_empty():
  var sums: Dictionary = {}
  for i in n.size():
   var key := int(source_map[i])
   sums[key] = sums.get(key,Vector3.ZERO) + n[i]
  for i in n.size():
   n[i] = sums[int(source_map[i])]
 for i in n.size():
  n[i]=n[i].normalized()
 return n

func _find_skeleton(node: Node) -> Skeleton3D:
 if node is Skeleton3D:
  return node
 for c in node.get_children():
  var found := _find_skeleton(c)
  if found:
   return found
 return null

func _fit_skeleton(skeleton: Skeleton3D, meshes: Dictionary, source: PackedVector3Array, align_segments:bool=false) -> void:
 var globals: Dictionary = {}
 for bone in metadata.bones:
  var name: String = bone.name
  var idx := skeleton.find_bone(name)
  if idx < 0:
   continue
  var head := Vector3.ZERO
  for vi in bone.head_vertices:
   head += source[int(vi)]
  head /= bone.head_vertices.size()
  var m: Array = bone.world
  var basis := Basis(Vector3(m[0],m[4],m[8]),Vector3(m[1],m[5],m[9]),Vector3(m[2],m[6],m[10]))
  if align_segments:
   var old_head=Vector3.ZERO;var old_tail=Vector3.ZERO;var new_tail=Vector3.ZERO
   for vi in bone.head_vertices:old_head+=source_base[int(vi)]/bone.head_vertices.size()
   for vi in bone.tail_vertices:
    old_tail+=source_base[int(vi)]/bone.tail_vertices.size();new_tail+=source[int(vi)]/bone.tail_vertices.size()
   var old_axis=old_tail-old_head;var new_axis=new_tail-head
   if old_axis.length_squared()>1.e-10 and new_axis.length_squared()>1.e-10:basis=Basis(Quaternion(old_axis.normalized(),new_axis.normalized()))*basis
  var global_rest := Transform3D(basis,head)
  globals[name] = global_rest
  var parent_name = bone.parent
  var local_rest:Transform3D=globals[parent_name].affine_inverse()*global_rest if parent_name != null and globals.has(parent_name) else global_rest
  if skeleton.get_bone_rest(idx)!=local_rest:skeleton.set_bone_rest(idx,local_rest)
 for mi in meshes.values():
  var skin: Skin = mi.skin
  if skin == null:
   continue
  for i in skin.get_bind_count():
   var name := String(skin.get_bind_name(i))
   var idx := skeleton.find_bone(name) if not name.is_empty() else skin.get_bind_bone(i)
   if idx >= 0:
    var bind:Transform3D=skeleton.get_bone_global_rest(idx).affine_inverse()
    if skin.get_bind_pose(i)!=bind:skin.set_bind_pose(i,bind)

func _landmarks(source: PackedVector3Array) -> Dictionary:
 var result: Dictionary = {}
 for bone in metadata.bones:
  var p := Vector3.ZERO
  for vi in bone.head_vertices:
   p += source[int(vi)]
  result[bone.name] = p / bone.head_vertices.size()
 result["eye_left"] = result.get("eye.L",Vector3(.03,1.55,.10))
 result["eye_right"] = result.get("eye.R",Vector3(-.03,1.55,.10))
 result["chin"] = result.get("jaw",Vector3(0,1.43,.10)) + Vector3(0,-.035,.025)
 result["crown"] = Vector3(0,source[0].y,0)
 var max_y := -INF
 for p in source:
  max_y = maxf(max_y,p.y)
 result["crown"] = Vector3(0,max_y,0)
 return result

func set_expression(character: Node3D, expression: String, value: float) -> void:
 var meshes: Dictionary = character.get_meta("anatomy_mesh_map")
 for mi in meshes.values():
  var index: int = mi.find_blend_shape_by_name(expression)
  if index >= 0:
   mi.set_blend_shape_value(index,clampf(value,0,1))

func get_catalog() -> Array:
 return catalog

func get_region_controls() -> Array:
 return region_fields.get_controls()

func get_controls() -> Array:
 return region_fields.get_controls()

func animate(character: Node3D, time: float, pose: String = "Idle", expressions: Dictionary = {}) -> void:
 var skeleton := _find_skeleton(character)
 if skeleton:
  skeleton.reset_bone_poses()
  if pose in ["Idle","Walk"]:_relaxed_arms(skeleton,0.)
  if pose == "Idle":
   _world_rotation(skeleton,"spine03",Vector3.RIGHT,sin(time*TAU/4.)*.009)
   _world_rotation(skeleton,"head",Vector3.UP,sin(time*TAU/8.)*.035)
  elif pose == "Reach":
   # Scapulohumeral contribution avoids rotating the humerus against a fixed shoulder girdle.
   _world_rotation(skeleton,"clavicle.L",Vector3.FORWARD,-.25)
   _world_rotation(skeleton,"clavicle.R",Vector3.FORWARD,.25)
   _world_rotation(skeleton,"shoulder01.L",Vector3.FORWARD,-.125)
   _world_rotation(skeleton,"shoulder01.R",Vector3.FORWARD,.125)
   _world_orientation(skeleton,"upperarm01.L",Quaternion(Vector3.RIGHT,-.7)*Quaternion(Vector3.UP,-1.15))
   _world_orientation(skeleton,"upperarm01.R",Quaternion(Vector3.RIGHT,-.7)*Quaternion(Vector3.UP,1.15))
   _reach_forearms(skeleton)
  elif pose == "Seated":
   _world_rotation(skeleton,"upperleg01.L",Vector3.RIGHT,-PI*.48)
   _world_rotation(skeleton,"upperleg01.R",Vector3.RIGHT,-PI*.48)
   _world_rotation(skeleton,"lowerleg01.L",Vector3.RIGHT,PI*.48)
   _world_rotation(skeleton,"lowerleg01.R",Vector3.RIGHT,PI*.48)
   _world_rotation(skeleton,"lowerarm01.L",Vector3.RIGHT,-1.1)
   _world_rotation(skeleton,"lowerarm01.R",Vector3.RIGHT,-1.1)
   var root_index := skeleton.find_bone("root")
   skeleton.set_bone_pose_position(root_index,skeleton.get_bone_rest(root_index).origin+Vector3(0,-.44*float(character.get_meta("anatomy",{}).get("bounds",AABB(Vector3.ZERO,Vector3(1,1.67601,1))).size.y)/1.67601,0))
  elif pose == "Walk":
   var wave := sin(time*4.0)
   _world_rotation(skeleton,"upperleg01.L",Vector3.RIGHT,wave*.28)
   _world_rotation(skeleton,"upperleg01.R",Vector3.RIGHT,-wave*.28)
   _world_rotation(skeleton,"lowerleg01.L",Vector3.RIGHT,maxf(0,-wave)*.35)
   _world_rotation(skeleton,"lowerleg01.R",Vector3.RIGHT,maxf(0,wave)*.35)
   _relaxed_arms(skeleton,wave)
   _world_rotation(skeleton,"lowerarm01.L",Vector3.RIGHT,-.16-maxf(0.,wave)*.12)
   _world_rotation(skeleton,"lowerarm01.R",Vector3.RIGHT,-.16-maxf(0.,-wave)*.12)
   _world_rotation(skeleton,"foot.L",Vector3.RIGHT,-wave*.28-maxf(0.,-wave)*.35)
   _world_rotation(skeleton,"foot.R",Vector3.RIGHT,wave*.28-maxf(0.,wave)*.35)
   _world_rotation(skeleton,"spine04",Vector3.FORWARD,wave*.018)
   _support_ground(skeleton)
   _world_rotation(skeleton,"spine03",Vector3.UP,wave*.035)
 var expression_api=load('res://character_lab/scripts/appearance/expression_values.gd')
 for mesh_node in character.get_meta('anatomy_mesh_map').values():expression_api.apply_mesh(mesh_node,expressions,metadata.expressions)

func _reach_forearms(skeleton:Skeleton3D)->void:
 skeleton.force_update_all_bone_transforms()
 for suffix in ['L','R']:
  var shoulder=skeleton.find_bone('upperarm01.'+suffix)
  var elbow=skeleton.find_bone('lowerarm01.'+suffix)
  var wrist=skeleton.find_bone('wrist.'+suffix)
  if mini(shoulder,mini(elbow,wrist))<0:continue
  var rest_direction=skeleton.get_bone_global_rest(wrist).origin-skeleton.get_bone_global_rest(elbow).origin
  var length=rest_direction.length()
  var origin=skeleton.get_bone_global_pose(elbow).origin
  var lateral=clampf(skeleton.get_bone_global_pose(shoulder).origin.x-origin.x,-length*.8,length*.8)
  var vertical=-length*.08
  var direction=Vector3(lateral,vertical,sqrt(maxf(.000001,length*length-lateral*lateral-vertical*vertical))).normalized()
  var global_basis=Basis(Quaternion(rest_direction.normalized(),direction))*skeleton.get_bone_global_rest(elbow).basis
  var parent=skeleton.get_bone_parent(elbow)
  var local_basis=skeleton.get_bone_global_pose(parent).basis.inverse()*global_basis
  skeleton.set_bone_pose_rotation(elbow,local_basis.get_rotation_quaternion())
  skeleton.force_update_all_bone_transforms()

func _relaxed_arms(skeleton:Skeleton3D,wave:float)->void:
 for suffix in ['L','R']:
  var upper=skeleton.find_bone('upperarm01.'+suffix);var elbow=skeleton.find_bone('lowerarm01.'+suffix)
  if upper<0 or elbow<0:continue
  var sign_=1. if suffix=='L' else -1.
  var direction=(skeleton.get_bone_global_rest(elbow).origin-skeleton.get_bone_global_rest(upper).origin).normalized()
  var lower=Quaternion(direction,Vector3(sign_*.13,-.99,.025).normalized())
  _world_orientation(skeleton,'upperarm01.'+suffix,Quaternion(Vector3.RIGHT,-sign_*wave*.24)*lower)
  _world_rotation(skeleton,'lowerarm01.'+suffix,Vector3.RIGHT,-.16)
  for digit in range(1,6):
   for joint in range(1,4):
    var index=skeleton.find_bone('finger%d-%d.%s' % [digit,joint,suffix])
    if index>=0:
     var curl=(.10 if digit==1 else .19)+(.07 if joint==2 else 0.)
     skeleton.set_bone_pose_rotation(index,skeleton.get_bone_rest(index).basis.get_rotation_quaternion()*Quaternion(Vector3.RIGHT,curl))

func _support_ground(skeleton:Skeleton3D)->void:
 var correction=INF
 for suffix in ['L','R']:
  var index=skeleton.find_bone('foot.'+suffix)
  if index>=0:correction=minf(correction,skeleton.get_bone_global_pose(index).origin.y-skeleton.get_bone_global_rest(index).origin.y)
 var root_index=skeleton.find_bone('root')
 if root_index>=0 and is_finite(correction):skeleton.set_bone_pose_position(root_index,skeleton.get_bone_rest(root_index).origin+Vector3(0.,-correction,0.))

func _world_rotation(skeleton: Skeleton3D, bone_name: String, axis: Vector3, angle: float) -> void:
 var i := skeleton.find_bone(bone_name)
 if i < 0:
  return
 var basis := skeleton.get_bone_global_rest(i).basis
 var local_axis := basis.inverse()*axis
 skeleton.set_bone_pose_rotation(i,skeleton.get_bone_rest(i).basis.get_rotation_quaternion()*Quaternion(local_axis.normalized(),angle))


func _create_animations(character: Node3D) -> void:
 var skeleton := _find_skeleton(character)
 if skeleton == null:
  return
 var player := AnimationPlayer.new()
 player.name = "AnimationPlayer"
 character.add_child(player)
 player.owner = character
 var library := AnimationLibrary.new()
 var path := String(character.get_path_to(skeleton))
 var animated_bones := ["clavicle.L","clavicle.R","shoulder01.L","shoulder01.R","spine03","head","upperleg01.L","upperleg01.R","lowerleg01.L","lowerleg01.R","upperarm01.L","upperarm01.R","lowerarm01.L","lowerarm01.R"]
 for bone in metadata.bones:
  if str(bone.name).begins_with('finger') or str(bone.name) in ['foot.L','foot.R','spine04']:animated_bones.append(str(bone.name))
 for pose in ["Idle","Reach","Walk"]:
  var animation := Animation.new()
  animation.length = TAU / 4.0 if pose == "Walk" else (8.0 if pose == "Idle" else 4.0)
  animation.loop_mode = Animation.LOOP_LINEAR
  for bone in animated_bones:
   var track := animation.add_track(Animation.TYPE_ROTATION_3D)
   animation.track_set_path(track,NodePath(path + ":" + bone))
  var root_track=animation.add_track(Animation.TYPE_POSITION_3D);animation.track_set_path(root_track,NodePath(path+':root'))
  var samples=48 if pose=="Idle" else 24
  for sample in samples+1:
   var t:float = animation.length * float(sample) / float(samples)
   animate(character,t,pose,{})
   animation.position_track_insert_key(root_track,t,skeleton.get_bone_pose_position(skeleton.find_bone("root")))
   for i in animated_bones.size():
    var bone_index := skeleton.find_bone(animated_bones[i])
    animation.rotation_track_insert_key(i,t,skeleton.get_bone_pose_rotation(bone_index))
  library.add_animation(pose,animation)
 player.add_animation_library("",library)
 skeleton.reset_bone_poses()

func _world_orientation(skeleton: Skeleton3D, bone_name: String, rotation: Quaternion) -> void:
 var i := skeleton.find_bone(bone_name)
 if i >= 0:
  var basis := skeleton.get_bone_global_rest(i).basis
  skeleton.set_bone_pose_rotation(i,skeleton.get_bone_rest(i).basis.get_rotation_quaternion()*(basis.inverse()*Basis(rotation)*basis).get_rotation_quaternion())

func get_face_controls()->Array:
 return face_fields.get_controls()+load('res://character_lab/scripts/anatomy/face_details.gd').controls()+load('res://character_lab/scripts/anatomy/lip_shapes.gd').controls()+load('res://character_lab/scripts/anatomy/head_shapes.gd').controls()

func _proxy_expression_references(key:String)->Dictionary:
 if _proxy_expression_reference_cache.has(key):return _proxy_expression_reference_cache[key]
 var proxy=metadata.meshes[key];var positions=PackedVector3Array();var arm_weights=PackedFloat32Array()
 for i in proxy.refs.size():
  var p=Vector3.ZERO;var arm=0.
  for j in proxy.refs[i].size():
   var source_index=int(proxy.refs[i][j]);var weight=float(proxy.weights[i][j]);p+=source_base[source_index]*weight;arm+=float(physical_dimensions.arm_weights[source_index])*weight
  positions.append(p);arm_weights.append(arm)
 var result={'positions':positions,'arm_weights':arm_weights};_proxy_expression_reference_cache[key]=result;return result

func _expression_sparse(base:ArrayMesh)->Array:
 var key=base.get_instance_id()
 if _expression_sparse_cache.has(key):return _expression_sparse_cache[key]
 var vertices:PackedVector3Array=base.surface_get_arrays(0)[Mesh.ARRAY_VERTEX];var out=[]
 var shape_arrays=base.surface_get_blend_shape_arrays(0)
 for shape_index in shape_arrays.size():
  var shape=shape_arrays[shape_index]
  var replacement=load('res://character_lab/scripts/anatomy/mouth_action_fields.gd').replacement(str(base.get_blend_shape_name(shape_index)),vertices.size())
  if replacement.is_empty():replacement=load('res://character_lab/scripts/anatomy/eyelid_action_fields.gd').replacement(str(base.get_blend_shape_name(shape_index)),vertices.size())
  if replacement.is_empty():replacement=load('res://character_lab/scripts/anatomy/orbital_action_fields.gd').replacement(str(base.get_blend_shape_name(shape_index)),vertices.size())
  if not replacement.is_empty():out.append(replacement);continue
  var positions:PackedVector3Array=shape[Mesh.ARRAY_VERTEX];var indices=PackedInt32Array();var deltas=PackedVector3Array()
  for i in positions.size():
   var delta=positions[i]-vertices[i]
   if delta.length_squared()>1.e-16:indices.append(i);deltas.append(delta)
  out.append({'indices':indices,'deltas':deltas})
 _expression_sparse_cache[key]=out
 return out

func _morph_records(key:String)->Dictionary:
 if _morph_record_cache.has(key):return _morph_record_cache[key]
 var row:Dictionary=entries[key];var indices=PackedInt32Array();var deltas=PackedVector3Array();indices.resize(int(row.count));deltas.resize(int(row.count))
 for k in int(row.count):
  var p=int(row.offset)+k*16;indices[k]=sparse_bytes.decode_u32(p);deltas[k]=Vector3(sparse_bytes.decode_float(p+4),sparse_bytes.decode_float(p+8),sparse_bytes.decode_float(p+12))
 var records={'indices':indices,'deltas':deltas};_morph_record_cache[key]=records;return records

func compute_source(values:Dictionary,physical_factors:Dictionary={})->PackedVector3Array:
 var preview_eval=load('res://character_lab/scripts/anatomy/preview_evaluation.gd')
 var canonical_unchanged=not canonical_values_cache.is_empty() and canonical_source_cache.size()==source_base.size() and preview_eval.canonical_dependency(values)==preview_eval.canonical_dependency(canonical_values_cache)
 if canonical_unchanged and not source_transform_cache.is_empty() and preview_eval.transform_dependency(values)==preview_eval.transform_dependency(canonical_values_cache):
  canonical_values_cache=values.duplicate(true);physical_factors.merge(source_transform_cache.factors,true);return source_transform_cache.output
 var face_only=not face_stage_base.is_empty() and not canonical_values_cache.is_empty()
 if face_only:
  var face_keys=values.keys()
  for key in canonical_values_cache:
   if not values.has(key):face_keys.append(key)
  for key in face_keys:
   if values.get(key,0.)!=canonical_values_cache.get(key,0.) and not key in FACE_SCALARS and not str(key).begins_with('detail_') and not str(key).begins_with('lip_shape_') and not str(key).begins_with('head_shape_'):face_only=false;break
 var curve_only=not canonical_values_cache.is_empty() and canonical_source_cache.size()==source_base.size() and not curve_fields.applied_cache.is_empty()
 if curve_only:
  var keys=values.keys()
  for key in canonical_values_cache:
   if not values.has(key):keys.append(key)
  for key in keys:
   if values.get(key,0.)!=canonical_values_cache.get(key,0.) and key!='_curves':curve_only=false;break
   # Legacy muscle targets depend on the regional override map; preserve the
   # full composition whenever one is active rather than reuse wrong inheritance.
   var current_value=values.get(key,0.)
   if (current_value is float or current_value is int) and not is_zero_approx(float(current_value)):
    if key=='body_muscular' or '-muscle-' in str(key) or region_fields.rows.get(key,{}).get('field_kind','')=='muscle':curve_only=false;break
  if curve_fields.applied_cache.settings[0]!=canonical_values_cache.get('_curves',{}):curve_only=false
  # Chest is composed before the cached curve stage; reject stale early-stage reuse.
  if load('res://character_lab/scripts/anatomy/chest_fields.gd').dependency(values)!=load('res://character_lab/scripts/anatomy/chest_fields.gd').dependency(canonical_values_cache):curve_only=false
 var source=PackedVector3Array();var changes=[];var incremental=is_zero_approx(float(values.get('nose_size',0.))) and not canonical_values_cache.is_empty() and canonical_source_cache.size()==source_base.size() and face_stage_base.size()==source_base.size() and face_stage_result.size()==source_base.size()
 if incremental:
  var keys=values.keys()
  for key in canonical_values_cache:
   if not values.has(key):keys.append(key)
  for key in keys:
   if values.get(key,0.)==canonical_values_cache.get(key,0.):continue
   # These authored targets are additive and do not alter lip-contact, macro
   # muscle inheritance, sculpt layers or canonical support coordinates.
   if not entries.has(key) or not (str(key).begins_with('nose-') or str(key).begins_with('l-eye-') or str(key).begins_with('r-eye-') or str(key).begins_with('l-ear-') or str(key).begins_with('r-ear-')):
    incremental=false;break
   changes.append(key)
 if canonical_unchanged:
  source=canonical_source_cache.duplicate()
 elif curve_only:
  source=canonical_source_cache.duplicate()
  var old_indices:PackedInt32Array=curve_fields.applied_cache.indices;var old_deltas:PackedVector3Array=curve_fields.applied_cache.deltas
  for k in old_indices.size():source[old_indices[k]]-=old_deltas[k]
  source=curve_fields.apply(source,values.get('_curves',{}),values.has('_height_m'),1.+.56*clampf(float(values.get('body_feminine',0.)),0.,1.))
 elif face_only:
  var fresh_face=preview_eval.recompose_face(face_stage_base.duplicate(),source_base,face_stage_result,values,canonical_values_cache,face_fields)
  source=canonical_source_cache.duplicate()
  for i in fresh_face.size():
   if fresh_face[i]!=face_stage_result[i]:source[i]+=fresh_face[i]-face_stage_result[i]
  face_stage_result=fresh_face
 elif incremental:
  # Authored eye/nose/ear targets precede nonlinear orbital/lip correction.
  # Adding raw target deltas to the final corrected cache leaves the old
  # side's correction behind when changing side or reversing a slider.
  # Update the retained input stage, rerun only facial composition and apply
  # its exact delta to the canonical output; body/curve stages stay retained.
  var staged_face=face_stage_base.duplicate()
  source=canonical_source_cache.duplicate()
  for key in changes:
   var limit:float={"chin-prominent-incr":2.5,"chin-prominent-decr":1.5,"mouth-trans-down":2.,"mouth-trans-forward":2.,"mouth-trans-backward":2.,"mouth-trans-up":2.0,"nose-trans-up":2.5,"nose-trans-down":2.5,"nose-scale-depth-incr":2.,"nose-scale-vert-incr":2.,"nose-curve-convex":2.,"nose-point-down":1.5}.get(key,1.)
   var amount=clampf(float(values.get(key,0.)),0.,limit)-clampf(float(canonical_values_cache.get(key,0.)),0.,limit)
   var records=_morph_records(key)
   for k in records.indices.size():staged_face[records.indices[k]]+=records.deltas[k]*amount
  var fresh_face=face_fields.apply(staged_face.duplicate(),source_base,values)
  for i in fresh_face.size():
   if fresh_face[i]!=face_stage_result[i]:source[i]+=fresh_face[i]-face_stage_result[i]
  face_stage_base=staged_face;face_stage_result=fresh_face
 else:source=_compute_canonical_source(values)
 # Exact head-only transport reuses the physical solve when its anchors and
 # measured height are unchanged. Nose/lid/lip edits do not re-walk both legs.
 if face_only and not source_transform_cache.is_empty() and values.has('_height_m'):
  var changed={};var eligible=true;var old_canonical:PackedVector3Array=canonical_source_cache
  var staged:PackedVector3Array=source_transform_cache.staged.duplicate()
  for i in source.size():
   if source[i]!=old_canonical[i]:
    changed[i]=true;staged[i]+=source[i]-old_canonical[i]
    if float(physical_dimensions.arm_weights[i])>0. or staged[i].y<float(source_transform_cache.factors.neck)+float(source_transform_cache.factors.bottom):eligible=false
  if eligible:
   var factors=physical_dimensions.offset_factors(values,staged)
   if factors==source_transform_cache.factors:
    var transported:PackedVector3Array=source_transform_cache.output.duplicate()
    for i in changed:transported[i]+=(source[i]-old_canonical[i])*float(factors.head)
    source_transform_cache.staged=staged;source_transform_cache.output=transported
    canonical_source_cache=source;canonical_values_cache=values.duplicate(true);physical_factors.merge(factors,true)
    return transported
 if values.has('_height_m') and not source_transform_cache.is_empty():
  var local_physical:Dictionary=preview_eval.local_physical(self,source,values)
  if not local_physical.is_empty():
   source_transform_cache=local_physical;canonical_source_cache=source;canonical_values_cache=values.duplicate(true);physical_factors.merge(local_physical.factors,true)
   return local_physical.output
 canonical_source_cache=source;canonical_values_cache=values.duplicate(true)
 var physical_staged=PackedVector3Array()
 # Anatomical stature and breadth move segments and attachment points. They do
 # not nonuniformly scale the head, hands or feet. Legacy size remains uniform.
 if values.has("_height_m"):
  var dimensions=values.duplicate();dimensions.height_scale=1.0;dimensions.overall_scale=1.0
  if values.has("_shoulder_cm"):dimensions.frame_breadth=0.0
  source=region_fields.apply_proportions(source,source_base,dimensions)
  physical_staged=source.duplicate()
  physical_factors.merge(physical_dimensions.offset_factors(values,source),true)
  source=physical_dimensions.apply(source,values,physical_factors)
 else:source = region_fields.apply_proportions(source,source_base,values)
 # Structural separation is applied AFTER measured breadth, otherwise its shoulder solve cancels the edit.
 source=physical_dimensions.apply_leg_length(source,values)
 source=region_fields.apply_spacing(source,source_base,values)
 var size_scale := 1.0 if values.has("_height_m") else clampf(float(values.get("overall_scale",1.0)),0.8,1.2)
 if not is_equal_approx(size_scale,1.0):
  for i in source.size():
   source[i] *= size_scale
 # Ground alignment preserves the feet during proportion edits.
 var floor_y := INF
 for i in metadata.meshes.Body.source_vertex_map:
  floor_y = minf(floor_y,source[int(i)].y)
 for i in source.size():
  source[i].y -= floor_y
 source_transform_cache={'floor':floor_y,'staged':physical_staged,'factors':physical_factors.duplicate(),'output':source} if not physical_factors.is_empty() else {}
 return source

# Worker entry: immutable input tables only, no SceneTree or node access.
func compute_preview(values:Dictionary,previous:Dictionary={},quality:int=4,evaluation:Dictionary={})->Dictionary:
 var start=Time.get_ticks_usec();var physical_factors={};var source=compute_source(values,physical_factors);var surfaces={};var sculpt_base={};var contact_displacement=PackedVector3Array()
 var tissues=curve_fields.tissue_weights(values.get('_curves',{}),source.size(),values.has('_height_m'),1.+.56*clampf(float(values.get('body_feminine',0.)),0.,1.))
 var sparse=not previous.is_empty() and (not previous.get('partial_body_authoring',false) or not evaluation.is_empty()) and previous.get('physical_factors',{})==physical_factors and previous.get('sculpt_hash',-1)==hash(values.get('_sculpt_layers',{})) and previous.get('eye_scale',1.)==values.get('eye_scale',1.)
 var changed_source={}
 if sparse:
  for i in source.size():
   if source[i]!=previous.source_positions[i] or (previous.get('tissue_weights',PackedFloat32Array()).size()==tissues.size() and tissues[i]!=previous.tissue_weights[i]):changed_source[i]=true
 var surface_changes={}

 for key in preview_arrays:
  if not metadata.meshes.has(key):continue
  var arrays:Array=(previous.surfaces[key] if sparse else preview_arrays[key]).duplicate();var row:Dictionary=metadata.meshes[key]
  var selected={};var verts=PackedVector3Array()
  var prior_vertices:PackedVector3Array=arrays[Mesh.ARRAY_VERTEX]
  var prior_normals:PackedVector3Array=arrays[Mesh.ARRAY_NORMAL]
  if sparse and key=='Body' and previous.has('sculpt_base'):
   prior_vertices=previous.sculpt_base.vertices;prior_normals=previous.sculpt_base.normals
  if sparse:
   verts=prior_vertices.duplicate()
   for vi in changed_source:
    for i in proxy_dependencies[key].get(vi,[]):selected[i]=true
  else:
   verts.resize(row.refs.size())
   for i in verts.size():selected[i]=true
  if sparse and key=='Body' and previous.get('torso_fat',0.)!=values.get('_curves',{}).get('torso',{}).get('fat',0.):
   for i in verts.size():
    if i*4+3<muscle_soft_values.size() and muscle_soft_values[i*4+3]>0.:selected[i]=true
  if key=='Body' and not evaluation.is_empty():
   var supported={}
   for i in selected:
    if evaluation.body.has(i):supported[i]=true
   selected=supported
   if not sparse:verts=(previous.surfaces.Body if not previous.is_empty() else preview_arrays.Body)[Mesh.ARRAY_VERTEX].duplicate()
  verts=load('res://character_lab/scripts/anatomy/preview_evaluation.gd').proxy_vertices(self,key,source,verts,selected,tissues,values,physical_factors)
  if key=='Body':
   var old_contact:PackedVector3Array=previous.get('contact_displacement',PackedVector3Array())
   var contact_needed=not sparse or old_contact.size()!=verts.size() or previous.get('lip_alignment',null)!=values.get('lip_alignment',null)
   if not contact_needed:
    for i in lip_contact.cache_indices:
     if selected.has(i):contact_needed=true;break
   if not contact_needed:
    for i in lip_contact.translation_weights:
     if selected.has(i):contact_needed=true;break
   if not contact_needed:
    for i in face_fields.lip_profiles.indices:
     if changed_source.has(int(i)):contact_needed=true;break
   if contact_needed:
    var oral_indices={}
    for i in lip_contact.cache_indices:oral_indices[int(i)]=true
    for i in lip_contact.translation_weights:oral_indices[int(i)]=true
    if sparse and old_contact.size()==verts.size():
     for i in oral_indices:
      if not selected.has(i):verts[i]-=old_contact[i]
    var before_contact=verts.duplicate()
    verts=lip_contact.translate_profiles(verts,source,source_base,face_fields.lip_profiles,face_fields.lip_translation,metadata.meshes.Body,values,float(physical_factors.get('head',1.)))
    verts=lip_contact.apply(verts,float(physical_factors.get('head',1.)))
    # Translation supports can initialize on this first call.
    for i in lip_contact.translation_weights:oral_indices[int(i)]=true
    contact_displacement=PackedVector3Array();contact_displacement.resize(verts.size())
    for i in oral_indices:
     contact_displacement[i]=verts[i]-before_contact[i]
     if sparse and verts[i]!=prior_vertices[i]:selected[i]=true
   else:
    # Prior sculpt_base already includes exact contact/translation. Unrelated
    # limb, torso or upper-face changes retain it without another body pass.
    contact_displacement=old_contact
  arrays[Mesh.ARRAY_VERTEX]=verts
  if key=='Body' and not evaluation.is_empty():
   var local=load('res://character_lab/scripts/anatomy/preview_evaluation.gd').supported_normals(self,verts,prior_normals,evaluation,selected if sparse and (not previous.get('partial_body_authoring',false) or previous.get('preview_support_key',-1)==evaluation.key) else null)
   arrays[Mesh.ARRAY_NORMAL]=local.normals;surface_changes[key]={'positions':selected,'normals':local.indices}
  elif sparse:
   # Source dependencies plus the exact oral halo cover all changed positions.
   var local=expression_surface_normals.update(preview_meshes[key],row.get('normal_vertex_map',row.source_vertex_map),verts,prior_normals,PackedInt32Array(selected.keys()))
   arrays[Mesh.ARRAY_NORMAL]=local.normals
   surface_changes[key]={'positions':selected,'normals':local.indices}
  else:arrays[Mesh.ARRAY_NORMAL]=_normals(verts,arrays[Mesh.ARRAY_INDEX],row.get('normal_vertex_map',row.source_vertex_map))
  if key=='Body':
   sculpt_base={'vertices':verts,'normals':arrays[Mesh.ARRAY_NORMAL]}
   if Sculpt.enabled(values.get('_sculpt_layers',{})):
    if sparse:
     # A saved sculpt is not a reason to rebuild every proxy/tangent. Rebase
     # only edited source supports and sculpt frames touched by their normals.
     var sculpted:PackedVector3Array=previous.surfaces.Body[Mesh.ARRAY_VERTEX].duplicate()
     var moved:Dictionary=selected.duplicate();var sums=Sculpt.local_sum(values.get('_sculpt_layers',{}))
     var normal_changes={}
     for i in surface_changes.Body.normals:normal_changes[int(i)]=true
     for w in sums:
      var representative:int=Sculpt.representatives[w]
      if normal_changes.has(representative):
       for i in Sculpt.duplicates[w]:moved[i]=true
     for i in moved:
      var w:int=int(Sculpt.data.normal_vertex_map[i]);sculpted[i]=verts[i]
      if sums.has(w):sculpted[i]+=Sculpt.Frames.frame(arrays[Mesh.ARRAY_NORMAL][Sculpt.representatives[w]])*sums[w].limit_length(Sculpt.limit(w))
     var sculpt_normals=expression_surface_normals.update(preview_meshes[key],row.get('normal_vertex_map',row.source_vertex_map),sculpted,previous.surfaces.Body[Mesh.ARRAY_NORMAL],PackedInt32Array(moved.keys()))
     verts=sculpted;arrays[Mesh.ARRAY_VERTEX]=verts;arrays[Mesh.ARRAY_NORMAL]=sculpt_normals.normals
     surface_changes.Body={'positions':moved,'normals':sculpt_normals.indices}
    else:
     verts=Sculpt.apply(verts,arrays[Mesh.ARRAY_NORMAL],values.get('_sculpt_layers',{}));arrays[Mesh.ARRAY_VERTEX]=verts
     arrays[Mesh.ARRAY_NORMAL]=_normals(verts,arrays[Mesh.ARRAY_INDEX],row.get('normal_vertex_map',row.source_vertex_map))
  if key=='Body' and quality<4:
   # Skin derives its frame from current fragment position/UV derivatives.
   arrays[Mesh.ARRAY_TANGENT]=(previous.surfaces.Body if not previous.is_empty() else preview_arrays.Body)[Mesh.ARRAY_TANGENT]
  elif sparse and not (key=='Body' and previous.get('deferred_body_tangents',false)):
   arrays[Mesh.ARRAY_TANGENT]=expression_surface_normals.update_tangents(preview_meshes[key],arrays,previous.surfaces[key][Mesh.ARRAY_TANGENT],surface_changes[key].normals)
  else:
   var tangent_mesh=ArrayMesh.new();tangent_mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,arrays)
   var tangent_tool=SurfaceTool.new();tangent_tool.create_from(tangent_mesh,0);tangent_tool.generate_tangents()
   arrays[Mesh.ARRAY_TANGENT]=tangent_tool.commit_to_arrays()[Mesh.ARRAY_TANGENT]
  surfaces[key]=arrays
 var verts:PackedVector3Array=surfaces.Body[Mesh.ARRAY_VERTEX]
 var bounds_blocks:Array=previous.get('bounds_blocks',[]).duplicate();var block_count=int(ceil(float(verts.size())/128.));var dirty_blocks={}
 if not sparse or bounds_blocks.size()!=block_count:
  bounds_blocks.resize(block_count)
  for block in block_count:dirty_blocks[block]=true
 else:
  for index in surface_changes.Body.positions:dirty_blocks[int(index)/128]=true
 for block in dirty_blocks:
  var begin=int(block)*128;var box=AABB(verts[begin],Vector3.ZERO)
  for i in range(begin+1,mini(begin+128,verts.size())):box=box.expand(verts[i])
  bounds_blocks[block]=box
 var bounds:AABB=bounds_blocks[0]
 for block in range(1,bounds_blocks.size()):bounds=bounds.merge(bounds_blocks[block])
 var marks=_landmarks(source);marks.height=bounds.size.y;marks.head_center=marks.get('head',Vector3(0,1.55,0))+Vector3(0,.08,0)
 return {'preview_support_key':evaluation.get('key',-1),'partial_body_authoring':not evaluation.is_empty(),'evaluated_body_vertices':evaluation.get('body',{}).size() if not evaluation.is_empty() else verts.size(),'deferred_body_tangents':quality<4,'bounds_blocks':bounds_blocks,'lip_alignment':values.get('lip_alignment',null),'sculpt_hash':hash(values.get('_sculpt_layers',{})),'tissue_weights':tissues,'torso_fat':values.get('_curves',{}).get('torso',{}).get('fat',0.),'shape_curve_hash':hash(values.get('_curves',{})),'eye_scale':values.get('eye_scale',1.),'surface_changes':surface_changes,'contact_displacement':contact_displacement,'physical_factors':physical_factors,'sculpt_base':sculpt_base,'source_positions':source,'surfaces':surfaces,'bounds':bounds,'landmarks':marks,'compute_ms':(Time.get_ticks_usec()-start)/1000.,'physical_dimensions':values.has('_height_m')}
func apply_preview(character:Node3D,result:Dictionary)->Dictionary:
 var meshes:Dictionary=character.get_meta('anatomy_mesh_map')
 for key in result.surfaces:
  var mi:MeshInstance3D=meshes[key]
  var deferred_body=key=='Body' and mi.has_meta('deferred_preview_body')
  if result.get('surface_changes',{}).has(key) and result.surface_changes[key].positions.is_empty() and not deferred_body:continue
  var arrays:Array=result.surfaces[key].duplicate()
  if key=='Body':
   if result.has('sculpt_base'):
    mi.set_meta('sculpt_base_vertices',result.sculpt_base.vertices);mi.set_meta('sculpt_base_normals',result.sculpt_base.normals)
   mi.set_meta('full_indices',arrays[Mesh.ARRAY_INDEX])
   if mi.has_meta('underwear_visible_indices'):arrays[Mesh.ARRAY_INDEX]=mi.get_meta('underwear_visible_indices')
  if key=='Eyes' and load('res://character_lab/scripts/anatomy/preview_evaluation.gd').stream_eyes(mi,arrays):
   result.retained_eye_preview=true
   continue
  if key=='Body' and result.has('dense') and int(result.dense.get('quality',4))<4 and not mi.visible:
   mi.custom_aabb=result.bounds;mi.set_meta('deferred_preview_body',true)
   continue
  if key=='Body' and not deferred_body and mi.has_meta('regional_preview_mesh') and mi.get_meta('regional_preview_mesh')==mi.mesh and result.get('surface_changes',{}).has(key):
   var D=load('res://character_lab/scripts/sculpt/dense_surface.gd');var changes:Dictionary=result.surface_changes[key];var normal_indices={}
   for i in changes.normals:normal_indices[int(i)]=true
   D.upload_positions(mi.mesh,arrays[Mesh.ARRAY_VERTEX],changes.positions);D.upload_normals(mi.mesh,arrays[Mesh.ARRAY_NORMAL],normal_indices);D.invalidate_skin_cache(mi)
   mi.custom_aabb=result.bounds
  else:
   var mesh=ArrayMesh.new();mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,arrays,[],{},Mesh.ARRAY_FLAG_USE_DYNAMIC_UPDATE);mesh.surface_set_material(0,mi.get_meta('anatomy_base_mesh').surface_get_material(0));mi.mesh=mesh
   if key=='Body':
    mi.set_meta('regional_preview_mesh',mesh)
    if mi.has_meta('deferred_preview_body'):mi.remove_meta('deferred_preview_body')
 var skeleton=_find_skeleton(character);_fit_skeleton(skeleton,meshes,result.source_positions,result.get('physical_dimensions',false));skeleton.reset_bone_poses()
 var info=result.duplicate();info.body=meshes.Body;info.arrays=result.surfaces.Body;info.meshes=meshes;info.skeleton=skeleton;info.build_ms=result.compute_ms;info.preview=true
 return info

func _smile_contact_offsets(expression:String)->Dictionary:
 if _smile_contact_cache.has(expression):return _smile_contact_cache[expression]
 var data=JSON.parse_string(FileAccess.get_file_as_string(ASSET_PATH+'regions/smile_contact_corrective.json')).expressions[expression]
 var source=PackedVector3Array();source.resize(source_base.size())
 for j in data.source_indices.size():
  var d=data.deltas[j];source[int(data.source_indices[j])]=Vector3(d[0],d[1],d[2])
 var indices=PackedInt32Array();var deltas=PackedVector3Array();var body=metadata.meshes.Body
 for i in body.refs.size():
  var delta=Vector3.ZERO
  for j in body.refs[i].size():delta+=source[int(body.refs[i][j])]*float(body.weights[i][j])
  if delta.length_squared()>1e-18:indices.append(i);deltas.append(delta)
 var result={'indices':indices,'deltas':deltas};_smile_contact_cache[expression]=result;return result

func _covered_muscle_offset(index:int,offset:Vector3,values:Dictionary)->Vector3:
 var fat:float=float(values.get('_curves',{}).get('torso',{}).get('fat',0.))
 if fat<=0. or index*16+16>muscle_soft_volume.size():return offset
 var p:int=index*4;var smooth_volume=Vector3(muscle_soft_values[p],muscle_soft_values[p+1],muscle_soft_values[p+2])
 return offset.lerp(smooth_volume,clampf(fat*muscle_soft_values[p+3]*.95,0.,.95))

func _compute_canonical_source(values:Dictionary)->PackedVector3Array:
 var source := hand_details.apply(source_base.duplicate(),values)
 var muscle_inheritance:PackedFloat32Array=curve_fields.muscle_override_weights(values.get('_curves',{}),source.size())
 # Independent overall nose size; stored profile/width targets retain their own values.
 values=values.duplicate()
 var nose_size=clampf(float(values.get('nose_size',0.)),-.65,.85)
 if not is_zero_approx(nose_size):
  for axis in ['horiz','vert','depth']:
   var key='nose-scale-'+axis+('-incr' if nose_size>0. else '-decr')
   values[key]=float(values.get(key,0.))+absf(nose_size)*(.65 if axis=='horiz' else 1.)
 for key in values:
  if not entries.has(key):
   continue
  var target_limit:float={"chin-prominent-incr":2.5,"chin-prominent-decr":1.5,"mouth-trans-down":2.,"mouth-trans-forward":2.,"mouth-trans-backward":2.,"mouth-trans-up":2.0,"nose-trans-up":2.5,"nose-trans-down":2.5,"nose-scale-depth-incr":2.0,"nose-scale-vert-incr":2.0,"nose-curve-convex":2.0,"nose-point-down":1.5,"head-fat-incr":2.0}.get(key,1.0)
  var amount := clampf(float(values[key]),0.0,target_limit)
  if is_zero_approx(amount):
   continue
  var records:Dictionary=_morph_records(str(key))
  var indices:PackedInt32Array=records.indices;var deltas:PackedVector3Array=records.deltas
  var muscle=key=="body_muscular" or "-muscle-" in key
  for k in indices.size():
   var vi:int=indices[k]
   source[vi]+=deltas[k]*amount*(muscle_inheritance[vi] if muscle else 1.)
 source = _apply_breast_shapes(source,values)
 face_stage_base=source.duplicate()
 source = face_fields.apply(source,source_base,values)
 face_stage_result=source.duplicate()
 source = region_fields.apply(source,values,muscle_inheritance)
 if values.get('_curves',{}) is Dictionary:
  source = curve_fields.apply(source,values.get('_curves',{}),values.has('_height_m'),1.+.56*clampf(float(values.get('body_feminine',0.)),0.,1.))
 return source

func _apply_breast_shapes(source:PackedVector3Array,values:Dictionary)->PackedVector3Array:
 # Kept as the compatibility entry point for existing values/saves. The rib
 # frame, pec bed and overlying breast now share one rooted composition.
 return load('res://character_lab/scripts/anatomy/chest_fields.gd').apply(source,source_base,values)

func brow_source_positions(source:PackedVector3Array,values:Dictionary,measured:Dictionary={})->PackedVector3Array:
 # The authored brow proxy references some upper-lid vertices. Do not let
 # crease/hood/inner-fold targets reshape the painted brow profile itself.
 var out=source.duplicate();var factor=1.
 if values.has('_height_m'):factor=float(measured.get('head',physical_dimensions.offset_factors(values).head))
 else:factor=clampf(float(values.get('overall_scale',1.)),.8,1.2)
 for key in values:
  if not entries.has(key) or not ('eye-eyefold-' in str(key) or 'eye-epicanthus-' in str(key)):continue
  var amount=clampf(float(values[key]),0.,1.)
  if is_zero_approx(amount):continue
  var records=_morph_records(str(key))
  for i in records.indices.size():out[records.indices[i]]-=records.deltas[i]*amount*factor
 return out
