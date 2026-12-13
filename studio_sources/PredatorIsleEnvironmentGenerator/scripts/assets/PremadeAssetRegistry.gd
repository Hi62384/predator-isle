extends RefCounted
const RuntimeMips = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/materials/RuntimeTextureMips.gd")
var assignments: Dictionary = {}
var components: Dictionary = {}
var component_assignments: Dictionary = {}
const ASSIGNMENTS_PATH = "user://environment_prop_studio_asset_assignments.json"
func _init() -> void:
	if FileAccess.file_exists(ASSIGNMENTS_PATH):
		var stored = JSON.parse_string(FileAccess.get_file_as_string(ASSIGNMENTS_PATH))
		if stored is Dictionary:
			assignments = _valid_path_map(stored.get("props", stored))
			component_assignments = _valid_path_map(stored.get("component_assignments", {}))
	var path = "res://studio_sources/PredatorIsleEnvironmentGenerator/assets/hybrid_components/components.json"
	if FileAccess.file_exists(path):
		var stored = JSON.parse_string(FileAccess.get_file_as_string(path))
		if stored is Dictionary: components = stored.get("components", stored)
		elif stored is Array:
			for item in stored: components[item.get("component_id", item.get("id", ""))] = item
	var external_path = "res://studio_sources/PredatorIsleEnvironmentGenerator/definitions/premade_assets.json"
	if FileAccess.file_exists(external_path):
		var external = JSON.parse_string(FileAccess.get_file_as_string(external_path))
		if external is Array:
			for entry in external:
				var id = str(entry.get("asset_id", ""))
				if not id.is_empty() and not components.has(id): components[id] = str(entry.get("file_path", entry.get("path", "")))
static func _valid_path_map(value: Variant) -> Dictionary:
	var result = {}
	if value is Dictionary:
		for key in value:
			if key is String and value[key] is String and not key.is_empty(): result[key] = value[key]
	return result
func asset_path(definition: Dictionary) -> String:
	return str(assignments.get(definition.get("prop_id", ""), definition.get("premade_asset_path", "")))
func component_path(component_id: String) -> String:
	var entry = component_assignments.get(component_id, components.get(component_id, ""))
	if entry is Dictionary: return str(entry.get("path", entry.get("file_path", "")))
	return str(entry)
func has_asset(path: String) -> bool:
	return not path.is_empty() and (FileAccess.file_exists(path) or ResourceLoader.exists(path))
func assign(prop_id: String, path: String) -> Dictionary:
	if not path.get_extension().to_lower() in ["glb", "gltf", "tscn"]: return {"error": "Choose a .glb, .gltf or .tscn asset"}
	if not has_asset(path): return {"error": "The selected asset does not exist"}
	var test = instantiate_path(path)
	if test.has("error"): return test
	var validation = _validate_node(test.node)
	test.node.free()
	if not validation.is_empty(): return {"error": validation}
	assignments[prop_id] = path
	var file = FileAccess.open(ASSIGNMENTS_PATH, FileAccess.WRITE)
	if not file: return {"error": "Could not save asset assignment"}
	file.store_string(JSON.stringify({"props": assignments, "component_assignments": component_assignments}, "\t"))
	return {"ok": true}
func instantiate_path(path: String) -> Dictionary:
	if not has_asset(path): return {"error": "Missing asset: " + path, "missing_asset": path}
	if path.get_extension().to_lower() == "tscn":
		var unsafe = _scene_code_error(path, 0)
		if not unsafe.is_empty(): return {"error": unsafe}
	var resource = null
	if (path.begins_with("res://") and ResourceLoader.exists(path)) or path.get_extension().to_lower() in ["tscn", "obj"]:
		resource = load(path)
	if resource is PackedScene: return _filtered_result(resource.instantiate(),path)
	if resource is Mesh:
		var mesh_node = MeshInstance3D.new()
		mesh_node.mesh = resource
		return _filtered_result(mesh_node,path)
	if path.get_extension().to_lower() in ["glb", "gltf"]:
		var document = GLTFDocument.new()
		var state = GLTFState.new()
		var err = document.append_from_file(path, state)
		if err != OK: return {"error": "GLTF import failed (%s): %s" % [err, path]}
		var node = document.generate_scene(state)
		if node: return _filtered_result(node,path)
	return {"error": "Cannot instantiate asset: " + path}
func _filtered_result(node: Node, path: String) -> Dictionary:
	var error := RuntimeMips.repair(node)
	if not error.is_empty():
		node.free()
		return {"error":error,"source":path}
	return {"node":node,"source":path}
func missing_assets(definitions: Array) -> Array:
	var missing = []
	for d in definitions:
		if d.get("generation_method") == "premade":
			var path = asset_path(d)
			if not has_asset(path): missing.append({"prop_id": d.prop_id, "display_name": d.display_name, "path": path})
		elif d.get("generation_method") == "hybrid":
			for component_id in d.get("required_components", []):
				var path = component_path(component_id)
				if not has_asset(path): missing.append({"prop_id": d.prop_id, "display_name": d.display_name, "path": path if not path.is_empty() else "component://" + str(component_id), "component_id": component_id})
	return missing

func assign_component(component_id: String, path: String) -> Dictionary:
	if component_id.is_empty(): return {"error": "No hybrid component selected"}
	var result = instantiate_path(path)
	if result.has("error"): return result
	var validation = _validate_node(result.node)
	result.node.free()
	if not validation.is_empty(): return {"error": validation}
	component_assignments[component_id] = path
	var file = FileAccess.open(ASSIGNMENTS_PATH, FileAccess.WRITE)
	if not file: return {"error": "Could not save component assignment"}
	file.store_string(JSON.stringify({"props": assignments, "component_assignments": component_assignments}, "\t"))
	return {"ok": true}
func _validate_node(node: Node) -> String:
	if not node is Node3D: return "Asset root must be a 3D node"
	if not _contains_mesh(node): return "Asset contains no visible triangle mesh"
	return ""
func _contains_mesh(node: Node, inherited_visibility: bool = true) -> bool:
	if node is Node3D: inherited_visibility = inherited_visibility and node.visible
	if not inherited_visibility: return false
	if node is MeshInstance3D and node.mesh:
		for surface in node.mesh.get_surface_count():
			if node.mesh is ArrayMesh and node.mesh.surface_get_primitive_type(surface) != Mesh.PRIMITIVE_TRIANGLES: continue
			var arrays = node.mesh.surface_get_arrays(surface)
			var vertices = arrays[Mesh.ARRAY_VERTEX]
			var indices = arrays[Mesh.ARRAY_INDEX]
			if vertices != null and vertices.size() >= 3 and (indices == null or indices.is_empty() or indices.size() >= 3): return true
	for child in node.get_children():
		if _contains_mesh(child, inherited_visibility): return true
	return false

func _scene_code_error(path: String, depth: int) -> String:
	if depth > 8: return "Nested scene dependency depth exceeds safe import limit"
	if not FileAccess.file_exists(path):
		# Compiled res://studio_sources/PredatorIsleEnvironmentGenerator/ scenes are trusted application resources, not newly selected external files.
		if path.begins_with("res://") and ResourceLoader.exists(path): return ""
		return "Missing scene dependency: " + path
	var content = FileAccess.get_file_as_string(path)
	var script_property = RegEx.new()
	script_property.compile("(?m)^\\s*script\\s*=")
	if script_property.search(content): return "Static model imports cannot contain scripts"
	if content.contains("[connection"): return "Static model imports cannot contain signal connections"
	var allowed_nodes = ["Node3D", "MeshInstance3D", "StaticBody3D", "CollisionShape3D", "CollisionPolygon3D", "MultiMeshInstance3D", "Skeleton3D", "BoneAttachment3D", "CPUParticles3D"]
	var node_regex = RegEx.new()
	node_regex.compile('\\[node[^\\]]*type\\s*=\\s*"([^"]+)"[^\\]]*\\]')
	for node in node_regex.search_all(content):
		if not node.get_string(1) in allowed_nodes: return "Static model import rejects active node type: " + node.get_string(1)
	var allowed_resources = ["ArrayMesh", "BoxMesh", "SphereMesh", "CapsuleMesh", "CylinderMesh", "PlaneMesh", "PrismMesh", "QuadMesh", "TorusMesh", "PointMesh", "StandardMaterial3D", "ORMMaterial3D", "BoxShape3D", "SphereShape3D", "CapsuleShape3D", "CylinderShape3D", "ConcavePolygonShape3D", "ConvexPolygonShape3D", "Image", "ImageTexture", "CompressedTexture2D", "MultiMesh", "Skin", "Curve", "Gradient", "GradientTexture1D", "GradientTexture2D"]
	var resource_regex = RegEx.new()
	resource_regex.compile('\\[sub_resource[^\\]]*type\\s*=\\s*"([^"]+)"[^\\]]*\\]')
	for resource in resource_regex.search_all(content):
		if not resource.get_string(1) in allowed_resources: return "Static model import rejects active/custom resource type: " + resource.get_string(1)
	for marker in ["type=\"Script\"", "type=\"GDScript\"", "script =", ".gd\"", ".cs\"", ".gdextension\""]:
		if content.contains(marker): return "Import only static, script-free .tscn assets. Use .glb for untrusted models."
	if path.get_extension().to_lower() == "tres":
		var root_resource = RegEx.new()
		root_resource.compile('\\[gd_resource[^\\]]*type\\s*=\\s*"([^"]+)"')
		var root_match = root_resource.search(content)
		if root_match and not root_match.get_string(1) in allowed_resources: return "Static model import rejects custom external resource type"
	var regex = RegEx.new()
	regex.compile('\\[ext_resource[^\\]]*\\]')
	var path_regex = RegEx.new()
	path_regex.compile('path="([^"]+)"')
	var safe_extensions = ["tscn", "tres", "glb", "gltf", "obj", "png", "jpg", "jpeg", "webp", "svg", "exr", "hdr", "tga", "bmp"]
	for hit in regex.search_all(content):
		var path_hit = path_regex.search(hit.get_string())
		if not path_hit: return "Scene external resource is missing its path"
		var dependency = path_hit.get_string(1)
		var extension = dependency.get_extension().to_lower()
		if not extension in safe_extensions: return "Unsupported external scene dependency; use GLB or static text resources: " + dependency
		if extension in ["tscn", "tres"]:
			if not dependency.is_absolute_path(): dependency = path.get_base_dir().path_join(dependency)
			var error = _scene_code_error(dependency, depth + 1)
			if not error.is_empty(): return error
	return ""
