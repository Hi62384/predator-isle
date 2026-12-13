extends RefCounted
const Budgets = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/performance/PerformanceBudgets.gd")
const DNA = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropDNA.gd")
const Assets = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/assets/PremadeAssetRegistry.gd")
const Materials = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/materials/MaterialLibrary.gd")
const Effects = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropEffects.gd")
const PremadeVariations = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/assets/PremadeVariations.gd")
const GENERATOR_PATHS = {
	"tree": "TreeGenerator", "plant": "PlantGenerator", "rock": "RockGenerator", "ore": "OreNodeGenerator", "crystal": "CrystalGenerator", "cave": "CaveFormationGenerator", "fungus": "FungusGenerator", "root_vine": "RootVineGenerator", "debris": "DebrisGenerator", "insect": "InsectNestGenerator", "alien": "AlienGrowthGenerator"
}
var generators: Dictionary = {}
var errors: Array = []
var assets = Assets.new()
var materials = Materials.new()
var component_meshes: Dictionary = {}
var definitions_by_id: Dictionary = {}
func prepare() -> void:
	if FileAccess.file_exists("res://studio_sources/PredatorIsleEnvironmentGenerator/definitions/props.json"):
		var catalog = JSON.parse_string(FileAccess.get_file_as_string("res://studio_sources/PredatorIsleEnvironmentGenerator/definitions/props.json"))
		if catalog is Array:
			for definition in catalog: definitions_by_id[definition.prop_id] = definition
	for family in GENERATOR_PATHS:
		var path = "res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/%s.gd" % GENERATOR_PATHS[family]
		if ResourceLoader.exists(path):
			generators[family] = load(path)
			if not generators[family] or not generators[family].has_method("generate"): errors.append("Unusable generator: " + family)
		else: errors.append("Missing generator script: " + family)
func runtime_cache_key(definition: Dictionary, dna: Dictionary) -> String:
	var dependencies = {}
	_collect_asset_dependencies(definition, dependencies, {})
	var base = DNA.cache_key(definition, dna)
	return base if dependencies.is_empty() else (base + JSON.stringify(DNA.canonical(dependencies))).sha256_text()
func _collect_asset_dependencies(definition: Dictionary, out: Dictionary, visited: Dictionary) -> void:
	var id = str(definition.get("prop_id", ""))
	if visited.has(id): return
	visited[id] = true
	var paths: Array = []
	# Botanical shape parameters can select a different authored leaf/petal than
	# the definition's default required_components. Include all eleven tiny sources.
	if definition.get("generator_family") in ["tree", "plant", "fungus"]:
		for component_id in assets.components:
			if str(assets.components[component_id]).begins_with("res://studio_sources/PredatorIsleEnvironmentGenerator/assets/hybrid_components/"):
				paths.append(assets.component_path(str(component_id)))
				out["component:" + str(component_id)] = assets.component_path(str(component_id))
	for component in definition.get("required_components", []):
		paths.append(assets.component_path(str(component)))
		out["component:" + str(component)] = assets.component_path(str(component))
	if definition.get("generation_method") == "premade": paths.append(assets.asset_path(definition))
	for path in paths:
		# Content identity also catches replacements made within one timestamp tick.
		var source_path = path if FileAccess.file_exists(path) else path + ".txt"
		out[path] = FileAccess.get_sha256(source_path) if FileAccess.file_exists(source_path) else "missing_or_imported:" + str(ResourceLoader.exists(path))
	var host_id = str(definition.get("generation_parameters", {}).get("host_prop_id", ""))
	if definitions_by_id.has(host_id): _collect_asset_dependencies(definitions_by_id[host_id], out, visited)
func generate(definition: Dictionary, dna: Dictionary) -> Dictionary:
	# Covers every route, including hybrid arrangements and infected hosts.
	var start = Time.get_ticks_usec()
	var payload = _generate_impl(definition, dna)
	payload["generation_ms"] = float(Time.get_ticks_usec() - start) / 1000.0
	return payload
func _generate_impl(definition: Dictionary, dna: Dictionary) -> Dictionary:
	if definition.is_empty(): return {"error": "No prop selected"}
	if definition.get("generation_method") == "premade": return {"parts": [], "components": [], "metadata": {"source": "premade"}}
	for component_id in definition.get("required_components", []):
		if not assets.has_asset(assets.component_path(str(component_id))):
			return {"error": "Missing hybrid component: " + assets.component_path(str(component_id)), "missing_asset": assets.component_path(str(component_id))}
	var family = str(definition.get("generator_family", ""))
	if family == "premade" and definition.get("generation_method") == "hybrid": return _hybrid_arrangement(definition, DNA.normalize(dna))
	var host_id = str(definition.get("generation_parameters", {}).get("host_prop_id", ""))
	if not host_id.is_empty(): return _generate_infected(definition, dna, host_id)
	if not generators.has(family) or not generators[family] or not generators[family].has_method("generate"): return {"error": "Generator not available: " + family}
	var normalized = DNA.normalize(dna)
	# Trees resolve species/seed defaults inside TreeSpeciesProfiles. Passing the
	# old catalog placeholders as explicit DNA pins silently defeats that resolver.
	# Other families retain their established catalog merge contract.
	if family != "tree":
		var params = definition.get("generation_parameters", {}).duplicate(true)
		params.merge(normalized.params, true)
		normalized.params = params
	var start = Time.get_ticks_usec()
	var payload = generators[family].generate(definition, normalized)
	if not payload is Dictionary: return {"error": "Generator returned an invalid payload"}
	payload["generation_ms"] = float(Time.get_ticks_usec() - start) / 1000.0
	return payload
func validate_payload(payload: Dictionary) -> Dictionary:
	if payload.has("error"): return {"error": str(payload.error)}
	if not payload.get("parts", []) is Array: return {"error": "Mesh parts must be an array"}
	if not payload.get("components", []) is Array: return {"error": "Hybrid components must be an array"}
	if not payload.get("metadata", {}) is Dictionary: return {"error": "Prop metadata must be an object"}
	if payload.get("parts", []).size() > 4096 or payload.get("components", []).size() > 50000: return {"error": "Payload exceeds safe element limits"}
	var triangles = 0
	var total_vertices = 0
	for part in payload.get("parts", []):
		if not part is Dictionary: return {"error": "Mesh part must be an object"}
		if not part.get("vertices") is PackedVector3Array: return {"error": "Vertices must be packed Vector3 data"}
		if not part.get("normals") is PackedVector3Array: return {"error": "Normals must be packed Vector3 data"}
		if part.has("indices") and not part.indices is PackedInt32Array: return {"error": "Indices must be packed integer data"}
		if part.has("uvs") and not part.uvs is PackedVector2Array: return {"error": "UVs must be packed Vector2 data"}
		if part.has("colors") and not part.colors is PackedColorArray: return {"error": "Vertex colors must be packed color data"}
		if part.has("material") and not part.material is Dictionary: return {"error": "Worker material descriptor must be an object"}
		for numeric_key in ["roughness", "metallic", "emission_energy", "scale", "alpha_scissor"]:
			if not part.get("material", {}).has(numeric_key): continue
			var value = part.material[numeric_key]
			if not value is float and not value is int: return {"error": "Material numeric parameter has wrong type"}
			if not is_finite(float(value)): return {"error": "Material numeric parameter is not finite"}
		var texture_path = str(part.get("material", {}).get("albedo_texture_path", ""))
		if not texture_path.is_empty() and not assets.has_asset(texture_path): return {"error": "Missing material texture: " + texture_path}
		var vertices = part.vertices
		var indices = part.get("indices", PackedInt32Array())
		if vertices.is_empty(): return {"error": "Empty generated mesh part: " + str(part.get("name", ""))}
		total_vertices += vertices.size()
		if total_vertices > 5000000: return {"error": "Payload exceeds vertex safety budget"}
		if vertices.size() != part.normals.size(): return {"error": "Normal count does not match vertex count"}
		if part.has("uvs") and part.uvs.size() != vertices.size(): return {"error": "UV count does not match vertex count"}
		if part.has("colors") and part.colors.size() != vertices.size(): return {"error": "Color count does not match vertex count"}
		if indices.size() % 3 != 0: return {"error": "Triangle index count is invalid"}
		if indices.is_empty() and vertices.size() % 3 != 0: return {"error": "Unindexed vertex count is not triangular"}
		for point in vertices:
			if not point.is_finite(): return {"error": "Non-finite mesh vertex"}
		for normal in part.normals:
			if not normal.is_finite() or normal.length_squared() < 0.00001: return {"error": "Invalid mesh normal"}
		for uv in part.get("uvs", []):
			if not uv.is_finite(): return {"error": "Non-finite mesh UV"}
		for index in indices:
			if index < 0 or index >= vertices.size(): return {"error": "Mesh index is out of bounds"}
		triangles += indices.size() / 3 if not indices.is_empty() else vertices.size() / 3
	for component in payload.get("components", []):
		if not component is Dictionary: return {"error": "Hybrid component must be an object"}
		if not component.get("component_id", "") is String: return {"error": "Hybrid component ID must be text"}
		if not component.get("transform", Transform3D.IDENTITY) is Transform3D: return {"error": "Hybrid transform must be Transform3D"}
		var transform: Transform3D = component.get("transform", Transform3D.IDENTITY)
		if not transform.origin.is_finite() or not transform.basis.is_finite(): return {"error": "Hybrid transform is not finite"}
	return {"ok": true, "triangles": triangles}
func build_result(definition: Dictionary, dna: Dictionary, payload: Dictionary) -> Dictionary:
	var assembly_started = Time.get_ticks_usec()
	if payload.has("error"): return payload
	var validation = validate_payload(payload)
	if validation.has("error"): return validation
	var root = Node3D.new()
	root.name = str(definition.get("prop_id", "Prop")).validate_node_name()
	var source = "procedural"
	if definition.get("generation_method") == "premade" or payload.has("host_asset_path"):
		var path = str(payload.get("host_asset_path", assets.asset_path(definition)))
		var resolved = assets.instantiate_path(path)
		if resolved.has("error"):
			root.free()
			return resolved
		root.add_child(resolved.node)
		resolved.node.scale *= float(dna.get("size", 1.0))
		PremadeVariations.apply(resolved.node, dna)
		source = path
		if payload.has("host_asset_path"):
			var host_parts = _node_to_raw_parts(resolved.node)
			var host_bounds = compute_bounds(root)
			var overlay = generators.alien.infection_overlay(definition, dna, host_bounds, host_parts)
			if overlay.has("error"):
				root.free()
				return overlay
			for part in overlay.get("parts", []):
				var node = MeshInstance3D.new()
				node.name = str(part.get("name", "Infection"))
				node.mesh = mesh_from_part(part, dna)
				root.add_child(node)
			source += " + attached alien growth"
	else:
		for component_id in definition.get("required_components", []):
			if not assets.has_asset(assets.component_path(str(component_id))):
				root.free()
				return {"error": "Missing hybrid component: " + str(component_id), "missing_asset": assets.component_path(str(component_id))}
		for part in payload.get("parts", []):
			var node = MeshInstance3D.new()
			node.name = str(part.get("name", "Surface")).validate_node_name()
			node.mesh = mesh_from_part(part, dna)
			root.add_child(node)
		var component_parts = _flatten_components(payload.get("components", []))
		if component_parts.has("error"):
			root.free()
			return component_parts
		for part in component_parts.get("parts", []):
			var node = MeshInstance3D.new()
			node.name = str(part.get("name", "Hybrid")).validate_node_name()
			node.mesh = mesh_from_part(part, dna)
			root.add_child(node)
		if definition.get("generation_method") == "hybrid": source = "procedural growth + authored reusable components"
	var bounds = compute_bounds(root)
	if bounds.size.length() < 0.0001:
		root.free()
		return {"error": "Asset contains no visible mesh geometry"}
	var resource = definition.get("resource_definition", {}).duplicate(true)
	var metadata = payload.get("metadata", {}).duplicate(true)
	resource.merge(metadata.get("resource", metadata.get("resource_metadata", {})), true)
	metadata.merge({"prop_id": definition.get("prop_id"), "seed": int(dna.get("seed", 0)), "reconstructable_configuration": {"prop_id": definition.get("prop_id"), "dna": DNA.normalize(dna)}, "resource": resource, "interaction_type": definition.get("interaction_type", "none"), "damage_state": int(float(dna.get("damage", 0.0)) * 3.0), "collision_profile": definition.get("collision_profile", "box"), "generator_version": DNA.GENERATOR_VERSION}, true)
	if ResourceLoader.exists("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/integration/ResourceState.gd"):
		var state_script = load("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/integration/ResourceState.gd")
		if state_script and state_script.has_method("create"):
			var state_definition = definition.duplicate(true)
			state_definition.resource_definition = resource
			metadata["resource_state"] = state_script.create(state_definition, int(dna.get("seed", 0)), "preview_" + str(definition.get("prop_id")))
			var state = metadata.resource_state
			var damage_fraction = clampf(float(dna.get("damage", 0.0)), 0.0, 1.0)
			state.remaining_resources = minf(float(state.remaining_resources), float(state.maximum_resources) * (1.0 - damage_fraction))
			state.current_resource_amount = state.remaining_resources
			state.current_condition = 1.0 - damage_fraction
			state.damage_state_index = mini(int(damage_fraction * 3.0), state.damage_states.size() - 1)
			state.damage_state = state.damage_states[state.damage_state_index]
			if state.maximum_resources > 0 and state.remaining_resources <= 0:
				state.depletion_state = "depleted"
				state.persistent_removal = true
	if "ceiling" in definition.get("placement_rules", {}).get("attachments", []) and not "floor" in definition.get("placement_rules", {}).get("attachments", []): metadata["preferred_surface"] = "ceiling"
	root.set_meta("prop_metadata", metadata)
	_add_collision_proxy(root, bounds, definition)
	Effects.attach(root, definition.get("local_effects", []), bounds, int(dna.get("seed", 0)))
	var stats = mesh_statistics(root)
	metadata["performance_budget"] = Budgets.assess(definition, dna, stats.triangles, stats.surfaces)
	root.set_meta("prop_metadata", metadata)
	var assembly_ms = float(Time.get_ticks_usec() - assembly_started) / 1000.0
	# Cache hits must not report a previous seed-generation duration as current work.
	var worker_ms = float(payload.get("worker_ms", 0.0 if payload.get("cache_hit", false) else payload.get("generation_ms", 0.0)))
	return {"assembly_ms": assembly_ms, "full_pipeline_ms": worker_ms + assembly_ms, "worker_ms": worker_ms, "node": root, "bounds": bounds, "triangles": stats.triangles, "vertices": stats.vertices, "surfaces": stats.surfaces, "generation_ms": payload.get("generation_ms", 0.0), "source": source, "metadata": metadata, "materials": stats.materials, "collision": "inactive bounds proxy"}
func mesh_from_part(part: Dictionary, dna: Dictionary) -> ArrayMesh:
	var arrays = []
	arrays.resize(Mesh.ARRAY_MAX)
	arrays[Mesh.ARRAY_VERTEX] = part.vertices
	arrays[Mesh.ARRAY_NORMAL] = part.normals
	if part.get("uvs", []).size() == part.vertices.size(): arrays[Mesh.ARRAY_TEX_UV] = part.uvs
	if part.get("colors", []).size() == part.vertices.size(): arrays[Mesh.ARRAY_COLOR] = part.colors
	if not part.get("indices", []).is_empty(): arrays[Mesh.ARRAY_INDEX] = part.indices
	var mesh = ArrayMesh.new()
	mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, arrays)
	var profile = part.get("material", {})
	if profile is Material:
		mesh.surface_set_material(0, profile)
	else:
		if not profile is Dictionary: profile = {"color": profile}
		mesh.surface_set_material(0, materials.get_material(profile, dna))
	mesh.regen_normal_maps()
	mesh.resource_name = str(part.get("name", "Generated Surface"))
	return mesh
func _flatten_components(instances: Array) -> Dictionary:
	var groups = {}
	var dependency_keys = {}
	for instance in instances:
		var id = str(instance.get("component_id", ""))
		var path = assets.component_path(id)
		if not dependency_keys.has(path): dependency_keys[path] = FileAccess.get_sha256(path) if FileAccess.file_exists(path) else str(FileAccess.get_modified_time(path))
		var component_key = id + "|" + path + "|" + str(dependency_keys[path])
		if not component_meshes.has(component_key):
			var resolved = assets.instantiate_path(path)
			if resolved.has("error"): return resolved
			var meshes = []
			_collect_mesh_arrays(resolved.node, Transform3D.IDENTITY, meshes)
			resolved.node.free()
			component_meshes[component_key] = meshes
		var transform: Transform3D = instance.get("transform", Transform3D.IDENTITY)
		for source in component_meshes[component_key]:
			var profile = instance.get("material", source.get("material", {"color": "#a39b81", "roughness": 0.8}))
			if profile is Dictionary:
				var texture_path = str(profile.get("albedo_texture_path", ""))
				if not texture_path.is_empty() and not assets.has_asset(texture_path): return {"error": "Missing hybrid texture: " + texture_path}
			var key = id + str(profile)
			if not groups.has(key): groups[key] = {"name": "Hybrid_" + id, "vertices": PackedVector3Array(), "normals": PackedVector3Array(), "uvs": PackedVector2Array(), "indices": PackedInt32Array(), "material": profile}
			var group: Dictionary = groups[key]
			var t = transform * source.transform
			var normals_basis = t.basis.inverse().transposed()
			var arrays = source.arrays
			var base = group.vertices.size()
			for point in arrays[Mesh.ARRAY_VERTEX]: group.vertices.append(t * point)
			for normal in arrays[Mesh.ARRAY_NORMAL]: group.normals.append((normals_basis * normal).normalized())
			var uv = arrays[Mesh.ARRAY_TEX_UV]
			if uv:
				group.uvs.append_array(uv)
			else:
				for point in arrays[Mesh.ARRAY_VERTEX]: group.uvs.append(Vector2(point.x, point.z))
			var indices = arrays[Mesh.ARRAY_INDEX]
			if indices:
				for index in indices: group.indices.append(base + index)
			else:
				for index in arrays[Mesh.ARRAY_VERTEX].size(): group.indices.append(base + index)
	return {"parts": groups.values()}
func _collect_mesh_arrays(node: Node, transform: Transform3D, out: Array) -> void:
	if node is Node3D: transform = transform * node.transform
	if node is MeshInstance3D and node.mesh:
		for index in node.mesh.get_surface_count(): out.append({"arrays": node.mesh.surface_get_arrays(index), "transform": transform, "material": node.get_active_material(index)})
	for child in node.get_children(): _collect_mesh_arrays(child, transform, out)
func _add_collision_proxy(root: Node3D, bounds: AABB, definition: Dictionary) -> void:
	if definition.get("collision_profile") in ["none", "disabled"]: return
	var body = StaticBody3D.new()
	body.name = "InactiveCollisionProxy"
	body.collision_layer = 0
	body.collision_mask = 0
	var shape_node = CollisionShape3D.new()
	var shape = BoxShape3D.new()
	shape.size = bounds.size.max(Vector3.ONE * 0.01)
	shape_node.shape = shape
	shape_node.position = bounds.get_center()
	body.add_child(shape_node)
	root.add_child(body)
static func compute_bounds(root: Node) -> AABB:
	var boxes = []
	_collect_bounds(root, Transform3D.IDENTITY, boxes)
	if boxes.is_empty(): return AABB()
	var bounds: AABB = boxes[0]
	for box in boxes: bounds = bounds.merge(box)
	return bounds
static func _collect_bounds(node: Node, transform: Transform3D, boxes: Array) -> void:
	if node is Node3D: transform = transform * node.transform
	if node is MeshInstance3D and node.mesh: boxes.append(transform * node.mesh.get_aabb())
	for child in node.get_children(): _collect_bounds(child, transform, boxes)
static func mesh_statistics(root: Node) -> Dictionary:
	var result = {"triangles": 0, "vertices": 0, "surfaces": 0, "materials": []}
	for node in _mesh_nodes(root):
		for index in node.mesh.get_surface_count():
			var arrays = node.mesh.surface_get_arrays(index)
			result.vertices += arrays[Mesh.ARRAY_VERTEX].size()
			result.triangles += (arrays[Mesh.ARRAY_INDEX].size() if arrays[Mesh.ARRAY_INDEX] else arrays[Mesh.ARRAY_VERTEX].size()) / 3
			result.surfaces += 1
			result.materials.append(node.get_active_material(index))
	return result
static func _mesh_nodes(root: Node) -> Array:
	var nodes = []
	if root is MeshInstance3D and root.mesh: nodes.append(root)
	for child in root.get_children(): nodes.append_array(_mesh_nodes(child))
	return nodes

func _hybrid_arrangement(definition: Dictionary, dna: Dictionary) -> Dictionary:
	var components = []
	var required = definition.get("required_components", [])
	if required.is_empty(): return {"error": "Hybrid definition has no assigned components"}
	var rng = RandomNumberGenerator.new(); rng.seed = dna.seed
	var count = clampi(int(dna.params.get("count", 1)), 1, 64)
	for i in count:
		for component_id in required:
			var t = Transform3D.IDENTITY
			t.basis = Basis(Vector3.UP, rng.randf_range(-0.25, 0.25)).scaled(Vector3.ONE * dna.size)
			if count > 1: t.origin = Vector3(float(i % 8) * 1.5, 0, float(i / 8) * 1.5) * dna.size
			components.append({"component_id": str(component_id), "transform": t})
	return {"parts": [], "components": components, "metadata": {"source": "imported component assembly", "anatomy_reconstructed": false}}
func _generate_infected(definition: Dictionary, dna: Dictionary, host_id: String) -> Dictionary:
	if not definitions_by_id.has(host_id) or host_id == definition.prop_id: return {"error": "Invalid infection host: " + host_id}
	var host = definitions_by_id[host_id]
	if host.generation_method == "premade":
		var path = assets.asset_path(host)
		if not assets.has_asset(path): return {"error": "Missing infection host asset: " + path, "missing_asset": path}
		return {"parts": [], "components": [], "host_asset_path": path, "metadata": {"host_prop_id": host_id, "preserves_host": true}}
	var host_dna = DNA.normalize(dna)
	# Infection controls belong to the overlay; the host uses its own defaults.
	# Woody hosts must resolve species/seed defaults, not pin legacy placeholders.
	host_dna.params = {} if host.get("generator_family") == "tree" else host.get("generation_parameters", {}).duplicate(true)
	var original = generate(host, host_dna)
	if original.has("error"): return original
	# Compacted leaves used to be authored components, not structural hosts.
	# Keep infection anchors/bounds on the same wood/stems as earlier versions.
	var structural_parts = original.get("parts", []).filter(func(part): return not str(part.get("name", "")).begins_with("silhouette_foliage_"))
	if structural_parts.is_empty(): structural_parts = original.get("parts", [])
	var bounds = _raw_bounds(structural_parts)
	var overlay = generators.alien.infection_overlay(definition, DNA.normalize(dna), bounds, structural_parts)
	if overlay.has("error"): return overlay
	original.parts.append_array(overlay.get("parts", []))
	original.metadata.merge(overlay.get("metadata", {}), true)
	original.metadata["host_prop_id"] = host_id
	return original
static func _raw_bounds(parts: Array) -> AABB:
	var bounds = AABB()
	var initialized = false
	for part in parts:
		for vertex in part.get("vertices", []):
			if not initialized: bounds = AABB(vertex, Vector3.ZERO); initialized = true
			else: bounds = bounds.expand(vertex)
	return bounds
func _node_to_raw_parts(node: Node) -> Array:
	var sources = []
	_collect_mesh_arrays(node, Transform3D.IDENTITY, sources)
	var parts = []
	for source in sources:
		var arrays = source.arrays
		var points = PackedVector3Array()
		var normals = PackedVector3Array()
		var basis = source.transform.basis.inverse().transposed()
		for p in arrays[Mesh.ARRAY_VERTEX]: points.append(source.transform * p)
		for n in arrays[Mesh.ARRAY_NORMAL]: normals.append((basis * n).normalized())
		parts.append({"vertices": points, "normals": normals, "indices": arrays[Mesh.ARRAY_INDEX], "uvs": arrays[Mesh.ARRAY_TEX_UV], "name": "Host"})
	return parts
func build_lod_result(definition: Dictionary, dna: Dictionary, payloads: Array) -> Dictionary:
	if payloads.size() != 3: return {"error": "Three low/medium/high payloads are required"}
	var root = Node3D.new()
	root.name = str(definition.prop_id) + "_LOD"
	var distances = [85.0, 35.0, 0.0]
	var ends = [float(definition.get("lod_profile", {}).get("cull_distance", 350.0)), 85.0, 35.0]
	for quality in 3:
		var lod_dna = DNA.normalize(dna); lod_dna.quality = quality
		var result = build_result(definition, lod_dna, payloads[quality])
		if result.has("error"): root.free(); return result
		root.add_child(result.node)
		for mesh in _mesh_nodes(result.node):
			mesh.visibility_range_begin = distances[quality]
			mesh.visibility_range_end = ends[quality]
			mesh.visibility_range_begin_margin = 2.0
			mesh.visibility_range_end_margin = 2.0
	root.set_meta("lod_profile", definition.get("lod_profile", {}))
	return {"node": root, "bounds": compute_bounds(root), "lod_levels": 3}
