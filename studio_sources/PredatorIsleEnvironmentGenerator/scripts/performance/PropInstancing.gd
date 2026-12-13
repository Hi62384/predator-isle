class_name PropStudioPropInstancing
extends RefCounted
## Spatially bounded MultiMesh rendering and on-demand interactive promotion.
## Scene-tree and resource operations must run on Godot's main thread.
const HarvestState = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/integration/ResourceState.gd")

var batches: Dictionary = {}
var records: Dictionary = {}
var promoted: Dictionary = {}
var persistent_states: Dictionary = {}
var region_size: float = 32.0

func clear() -> void:
	for value: Variant in batches.values():
		var node: MultiMeshInstance3D = value.node
		if is_instance_valid(node):
			node.queue_free()
	for node: Variant in promoted.values():
		if is_instance_valid(node):
			node.queue_free()
	batches.clear()
	records.clear()
	promoted.clear()

func build_batches(parent: Node3D, placements: Array, cached_meshes: Dictionary, spatial_region_size: float = 32.0) -> Dictionary:
	clear()
	region_size = maxf(4.0, spatial_region_size)
	var grouped: Dictionary = {}
	var missing: Array = []
	for placement: Dictionary in placements:
		var cache_key: String = String(placement.get("mesh_cache_key", placement.get("prop_id", "")))
		var source: Variant = cached_meshes.get(cache_key, cached_meshes.get(String(placement.get("prop_id", ""))))
		var lod_meshes: Dictionary = resolve_lod_meshes(source)
		var resolved: Dictionary = mesh_for_quality(lod_meshes, 2)
		var mesh: Mesh = resolved.get("mesh")
		if mesh == null:
			missing.append({"prop_id":placement.get("prop_id",""),"mesh_cache_key":cache_key,"reason":"No cached mesh; missing assets are never replaced by primitives."})
			continue
		var transform: Transform3D = placement.get("transform", Transform3D.IDENTITY)
		var region: Vector3i = Vector3i(floori(transform.origin.x / region_size), floori(transform.origin.y / region_size), floori(transform.origin.z / region_size))
		var material_value: Variant = source.get("material") if source is Dictionary else null
		var material: Material = material_value if material_value is Material else null
		var lod_profile: Dictionary = placement.get("lod_profile", {})
		var lod_key: String = JSON.stringify(lod_profile, "", true).sha256_text().substr(0,12)
		var material_key: String = str(material.get_instance_id()) if material != null else "mesh_materials"
		var key: String = "%s:%d:%d:%d:%s:%s" % [cache_key, region.x, region.y, region.z, material_key, lod_key]
		if not grouped.has(key):
			var triangle_counts: Dictionary = {}
			for quality: Variant in lod_meshes:
				triangle_counts[quality]=mesh_triangle_count(lod_meshes[quality])
			grouped[key] = {"mesh":mesh,"lod_meshes":lod_meshes,"lod_triangle_counts":triangle_counts,"lod_profile":lod_profile,"current_quality":int(resolved.get("quality",2)),"material":material,"region":region,"placements":[]}
		grouped[key].placements.append(placement)
	var total_instances: int = 0
	for key: String in grouped:
		var group: Dictionary = grouped[key]
		var items: Array = group.placements
		var multimesh: MultiMesh = MultiMesh.new()
		multimesh.transform_format = MultiMesh.TRANSFORM_3D
		multimesh.use_colors = true
		multimesh.mesh = group.mesh
		multimesh.instance_count = items.size()
		var cpu_buffer: PackedFloat32Array = PackedFloat32Array()
		cpu_buffer.resize(items.size()*16) # 12 row-major transform floats + 4 RGBA floats.
		var node: MultiMeshInstance3D = MultiMeshInstance3D.new()
		node.name = "Props_%d" % batches.size()
		node.multimesh = multimesh
		node.position = Vector3(group.region) * region_size
		if group.material != null:
			node.material_override = group.material
		var max_cull: float = 0.0
		var world_bounds: AABB = AABB()
		var have_bounds: bool = false
		for index: int in range(items.size()):
			var placement: Dictionary = items[index]
			var world_transform: Transform3D = placement.get("transform",Transform3D.IDENTITY)
			var local_transform: Transform3D = world_transform
			local_transform.origin -= node.position
			var instance_bounds: AABB = world_transform * group.mesh.get_aabb()
			world_bounds = world_bounds.merge(instance_bounds) if have_bounds else instance_bounds
			have_bounds = true
			var persistence_id: String = String(placement.get("world_persistence_id", "%s:%d" % [key,index]))
			var state: Dictionary = persistent_states.get(persistence_id,placement.get("resource_metadata",{})).duplicate(true)
			state["world_persistence_id"] = persistence_id
			if bool(state.get("persistent_removal",false)):
				local_transform.basis = Basis.IDENTITY.scaled(Vector3.ZERO)
			var color: Color = placement.get("material_variation",{}).get("tint",Color.WHITE)
			write_buffer_transform(cpu_buffer,index,local_transform)
			var offset: int = index*16+12
			cpu_buffer[offset]=color.r;cpu_buffer[offset+1]=color.g;cpu_buffer[offset+2]=color.b;cpu_buffer[offset+3]=color.a
			records[persistence_id] = {"batch_key":key,"index":index,"placement":placement,"local_transform":local_transform,"world_transform":world_transform,"render_transform":local_transform,"mesh":group.mesh,"material":group.material,"state":state}
			max_cull = maxf(max_cull,float(placement.get("lod_profile",{}).get("cull_distance",180.0)))
		multimesh.buffer=cpu_buffer
		node.set_meta("cpu_instance_buffer",cpu_buffer)
		# update_lod owns precise region-bound distance culling, not the batch origin.
		node.visibility_range_end = 0.0
		var local_bounds: AABB = AABB(world_bounds.position-node.position,world_bounds.size)
		multimesh.custom_aabb = local_bounds
		node.set_meta("lod_meshes",group.lod_meshes)
		node.set_meta("lod_profile",group.lod_profile)
		node.set_meta("lod_triangle_counts",group.lod_triangle_counts)
		node.set_meta("lod_local_bounds",local_bounds)
		node.set_meta("current_lod_quality",group.current_quality)
		node.set_meta("region",group.region)
		node.set_meta("instance_count",items.size())
		parent.add_child(node)
		node.global_transform = Transform3D(Basis.IDENTITY,Vector3(group.region)*region_size)
		batches[key] = {"node":node,"placements":items,"cpu_buffer":cpu_buffer,"lod_meshes":group.lod_meshes,"lod_triangle_counts":group.lod_triangle_counts,"lod_profile":group.lod_profile,"local_bounds":local_bounds,"current_quality":group.current_quality}
		total_instances += items.size()
	return {"batch_count":batches.size(),"instance_count":total_instances,"missing":missing,"spatial_region_size":region_size,"active_physics_bodies":0}

static func write_buffer_transform(buffer: PackedFloat32Array, index: int, transform: Transform3D) -> void:
	# Godot's documented MultiMesh layout: row-major Transform3D (12) + RGBA (4).
	# https://docs.godotengine.org/en/stable/classes/class_renderingserver.html#class-renderingserver-method-multimesh-set-buffer
	var offset: int = index*16
	buffer[offset]=transform.basis.x.x;buffer[offset+1]=transform.basis.y.x;buffer[offset+2]=transform.basis.z.x;buffer[offset+3]=transform.origin.x
	buffer[offset+4]=transform.basis.x.y;buffer[offset+5]=transform.basis.y.y;buffer[offset+6]=transform.basis.z.y;buffer[offset+7]=transform.origin.y
	buffer[offset+8]=transform.basis.x.z;buffer[offset+9]=transform.basis.y.z;buffer[offset+10]=transform.basis.z.z;buffer[offset+11]=transform.origin.z

static func read_buffer_transform(buffer: PackedFloat32Array, index: int) -> Transform3D:
	var offset: int = index*16
	if offset<0 or offset+11>=buffer.size():return Transform3D.IDENTITY
	return Transform3D(Basis(Vector3(buffer[offset],buffer[offset+4],buffer[offset+8]),Vector3(buffer[offset+1],buffer[offset+5],buffer[offset+9]),Vector3(buffer[offset+2],buffer[offset+6],buffer[offset+10])),Vector3(buffer[offset+3],buffer[offset+7],buffer[offset+11]))

func set_render_transform(record: Dictionary, transform: Transform3D) -> void:
	var batch: Dictionary = batches[record.batch_key]
	var cpu_buffer: PackedFloat32Array = batch.cpu_buffer
	write_buffer_transform(cpu_buffer,int(record.index),transform)
	batch.cpu_buffer=cpu_buffer
	record.render_transform=transform
	var node: MultiMeshInstance3D = batch.node
	node.multimesh.set_instance_transform(int(record.index),transform)
	node.set_meta("cpu_instance_buffer",cpu_buffer)

func submitted_transform(persistence_id: String) -> Transform3D:
	if not records.has(persistence_id):return Transform3D.IDENTITY
	var record: Dictionary = records[persistence_id]
	return read_buffer_transform(batches[record.batch_key].cpu_buffer,int(record.index))

static func resolve_lod_meshes(source: Variant) -> Dictionary:
	var result: Dictionary = {}
	if source is Dictionary:
		var provided: Variant = source.get("lod_meshes", {})
		if provided is Dictionary:
			for key: Variant in provided:
				var quality: int = int(key)
				if quality >= 0 and quality <= 2 and provided[key] is Mesh:
					result[quality] = provided[key]
		var main: Variant = source.get("mesh")
		if main is Mesh and not result.has(2):
			result[2] = main
	elif source is Mesh:
		result[2] = source
	return result

static func mesh_for_quality(lod_meshes: Dictionary, requested_quality: int) -> Dictionary:
	if lod_meshes.has(requested_quality):
		return {"mesh":lod_meshes[requested_quality],"quality":requested_quality}
	var best_quality: int = -1
	var best_distance: int = 99
	for quality: int in [2,1,0]:
		if lod_meshes.has(quality) and absi(quality-requested_quality)<best_distance:
			best_distance=absi(quality-requested_quality)
			best_quality=quality
	return {"mesh":lod_meshes[best_quality],"quality":best_quality} if best_quality>=0 else {}

static func mesh_triangle_count(mesh: Mesh) -> int:
	var triangles: int = 0
	for surface: int in range(mesh.get_surface_count()):
		var arrays: Array = mesh.surface_get_arrays(surface)
		var indices: Variant = arrays[Mesh.ARRAY_INDEX]
		triangles += int(indices.size()/3) if indices != null and indices.size()>0 else int(arrays[Mesh.ARRAY_VERTEX].size()/3)
	return triangles

static func update_batch_lod(batch: Dictionary, camera_position: Vector3) -> Dictionary:
	var node: MultiMeshInstance3D = batch.node
	if not is_instance_valid(node) or node.multimesh == null:
		return {"valid":false}
	var world_bounds: AABB = node.global_transform * batch.local_bounds
	var low: Vector3 = world_bounds.position
	var high: Vector3 = world_bounds.end
	var closest: Vector3 = Vector3(clampf(camera_position.x,low.x,high.x),clampf(camera_position.y,low.y,high.y),clampf(camera_position.z,low.z,high.z))
	var distance: float = camera_position.distance_to(closest)
	var profile: Dictionary = batch.lod_profile
	var cull_distance: float = float(profile.get("cull_distance",180.0))
	var culled: bool = cull_distance>0.0 and distance>=cull_distance
	node.visible = not culled
	node.multimesh.visible_instance_count = 0 if culled else node.multimesh.instance_count
	var requested: int = quality_for_distance(profile,distance)
	var resolved: Dictionary = mesh_for_quality(batch.lod_meshes,requested)
	var switched: bool = false
	if not resolved.is_empty():
		var next_mesh: Mesh = resolved.mesh
		switched = node.multimesh.mesh != next_mesh
		if switched:
			node.multimesh.mesh = next_mesh
		batch.current_quality = int(resolved.quality)
		node.set_meta("current_lod_quality",batch.current_quality)
	var submitted: int = 0 if culled else node.multimesh.instance_count
	var triangles: int = int(batch.get("lod_triangle_counts",{}).get(int(batch.current_quality),0))
	return {"valid":true,"distance":distance,"culled":culled,"switched":switched,"quality":int(batch.current_quality),"requested_quality":requested,"fallback":int(batch.current_quality)!=requested,"visible_instances":submitted,"submitted_triangles":triangles*submitted}

func update_lod(camera_position: Vector3) -> Dictionary:
	## Swaps prebuilt cached resources. Never generates geometry or traverses individual props.
	var started: int = Time.get_ticks_usec()
	var stats: Dictionary = {"visible_batches":0,"culled_batches":0,"mesh_switches":0,"visible_instances":0,"submitted_triangles":0,"fallback_batches":0,"quality_batches":{"0":0,"1":0,"2":0},"geometry_generated":0}
	for batch: Dictionary in batches.values():
		var result: Dictionary = update_batch_lod(batch,camera_position)
		if not result.get("valid",false):
			continue
		stats["culled_batches" if result.culled else "visible_batches"] += 1
		stats.mesh_switches += 1 if result.switched else 0
		stats.visible_instances += result.visible_instances
		stats.submitted_triangles += result.submitted_triangles
		stats.fallback_batches += 1 if result.fallback else 0
		stats.quality_batches[str(result.quality)] += 1
	stats["cpu_ms"] = float(Time.get_ticks_usec()-started)/1000.0
	return stats

func attach_existing_batches(scene_root: Node) -> int:
	## Rebind a saved fixture's MultiMeshes without generating or copying its geometry.
	batches.clear()
	var found: Array = []
	_collect_existing_batches(scene_root,found)
	for node: MultiMeshInstance3D in found:
		if not node.has_meta("lod_meshes") or not node.has_meta("lod_profile"):
			continue
		batches[str(node.get_path())]={"node":node,"placements":[],"cpu_buffer":node.get_meta("cpu_instance_buffer",PackedFloat32Array()),"lod_meshes":node.get_meta("lod_meshes"),"lod_triangle_counts":node.get_meta("lod_triangle_counts",{}),"lod_profile":node.get_meta("lod_profile"),"local_bounds":node.get_meta("lod_local_bounds",node.multimesh.get_aabb()),"current_quality":int(node.get_meta("current_lod_quality",2))}
		var cpu_buffer: PackedFloat32Array = node.get_meta("cpu_instance_buffer",PackedFloat32Array())
		if cpu_buffer.size()==node.multimesh.instance_count*16:
			node.multimesh.buffer=cpu_buffer
	return batches.size()

static func _collect_existing_batches(node: Node, found: Array) -> void:
	if node is MultiMeshInstance3D and node.multimesh != null:
		found.append(node)
	for child: Node in node.get_children():
		_collect_existing_batches(child,found)

func promote(persistence_id: String, parent: Node3D, prepared_collision: Shape3D = null) -> Node3D:
	if promoted.has(persistence_id) and is_instance_valid(promoted[persistence_id]):
		return promoted[persistence_id]
	if not records.has(persistence_id):
		return null
	var record: Dictionary = records[persistence_id]
	if bool(record.state.get("persistent_removal",false)):
		return null
	var hidden: Transform3D = record.local_transform
	hidden.basis = Basis.IDENTITY.scaled(Vector3.ZERO)
	set_render_transform(record,hidden)
	var root: Node3D = Node3D.new()
	root.name = "InteractiveProp"
	parent.add_child(root)
	root.global_transform = record.world_transform
	var mesh_instance: MeshInstance3D = MeshInstance3D.new()
	mesh_instance.name = "Geometry"
	mesh_instance.mesh = record.mesh
	mesh_instance.material_override = record.material
	root.add_child(mesh_instance)
	var body: StaticBody3D = StaticBody3D.new()
	body.name = "InteractionCollision"
	var shape_node: CollisionShape3D = CollisionShape3D.new()
	if prepared_collision != null:
		shape_node.shape = prepared_collision
	else:
		var bounds: AABB = record.mesh.get_aabb()
		var box: BoxShape3D = BoxShape3D.new()
		box.size = Vector3(maxf(bounds.size.x,.05),maxf(bounds.size.y,.05),maxf(bounds.size.z,.05))
		shape_node.shape = box
		shape_node.position = bounds.get_center()
	body.add_child(shape_node)
	root.add_child(body)
	root.set_meta("world_persistence_id",persistence_id)
	root.set_meta("resource_metadata",record.state)
	root.set_meta("interaction_metadata",record.placement.get("interaction_metadata",{}))
	root.set_meta("reconstructable_configuration",record.placement.get("dna",{}))
	promoted[persistence_id] = root
	return root

func demote(persistence_id: String) -> bool:
	if not records.has(persistence_id):
		return false
	if promoted.has(persistence_id):
		var node: Node3D = promoted[persistence_id]
		if is_instance_valid(node):
			node.queue_free()
		promoted.erase(persistence_id)
	var record: Dictionary = records[persistence_id]
	if not bool(record.state.get("persistent_removal",false)):
		set_render_transform(record,record.local_transform)
	return true

func harvest(persistence_id: String, amount: float, method: String, power: float, world_time: float = 0.0) -> Dictionary:
	if not records.has(persistence_id) or not promoted.has(persistence_id):
		return {"ok":false,"reason":"promote_before_interaction"}
	var record: Dictionary = records[persistence_id]
	var result: Dictionary = HarvestState.apply_harvest(record.state,amount,method,power,world_time)
	if not bool(result.ok):
		return result
	record.state = result.state
	persistent_states[persistence_id] = result.state.duplicate(true)
	var node: Node3D = promoted[persistence_id]
	if is_instance_valid(node):
		node.set_meta("resource_metadata",result.state)
		node.set_meta("requested_prepared_damage",result.visual_damage)
	if bool(result.state.persistent_removal):
		demote(persistence_id)
	return result

func replace_promoted_mesh(persistence_id: String, prepared_damage_mesh: Mesh) -> bool:
	## Caller resolves a cached prepared damage/LOD variant, never remeshes on every hit.
	if prepared_damage_mesh == null or not promoted.has(persistence_id):
		return false
	var node: Node3D = promoted[persistence_id]
	var geometry: MeshInstance3D = node.get_node_or_null("Geometry")
	if geometry == null:
		return false
	geometry.mesh = prepared_damage_mesh
	return true

func update_proximity(player_position: Vector3, parent: Node3D, promote_radius: float = 12.0, demote_radius: float = 18.0) -> Dictionary:
	var count_promoted: int = 0
	var count_demoted: int = 0
	for id: String in records:
		var distance: float = records[id].world_transform.origin.distance_to(player_position)
		if distance <= promote_radius and not promoted.has(id):
			if promote(id,parent) != null:
				count_promoted += 1
		elif distance >= maxf(demote_radius,promote_radius) and promoted.has(id):
			demote(id)
			count_demoted += 1
	return {"promoted":count_promoted,"demoted":count_demoted,"active_count":promoted.size()}

func export_persistence() -> String:
	return JSON.stringify({"version":1,"states":persistent_states},"\t",true,true)

func import_persistence(serialized: String) -> bool:
	var parsed: Variant = JSON.parse_string(serialized)
	if not parsed is Dictionary or not HarvestState.valid_number(parsed.get("version")) or float(parsed.version) != 1.0 or not parsed.get("states") is Dictionary:
		return false
	var validated: Dictionary = {}
	for id: Variant in parsed.states:
		if not id is String or not parsed.states[id] is Dictionary:
			return false
		var state: Dictionary = HarvestState.restore(JSON.stringify(parsed.states[id]))
		if state.is_empty() or state.world_persistence_id != id:
			return false
		validated[id] = state
	# Commit only after every entry validates; failure retains the previous good snapshot.
	persistent_states = validated
	return true

static func quality_for_distance(lod_profile: Dictionary, distance: float) -> int:
	var quality: int = 2
	for level: Dictionary in lod_profile.get("levels",[]):
		if distance >= float(level.get("distance",0.0)):
			quality = int(level.get("quality",quality))
	return quality
