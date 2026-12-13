extends RefCounted
## Non-destructive optional material variations; original textures and geometry survive.
static func apply(node: Node3D, dna: Dictionary) -> void:
	var variation = clampf(float(dna.get("material_variation", 0.0)), 0, 1)
	var weathering = clampf(float(dna.get("weathering", 0.0)), 0, 1)
	node.rotate_y(deg_to_rad(float(dna.get("params", {}).get("rotation_y_degrees", 0.0))))
	if variation <= 0.0 and weathering <= 0.0: return
	var rng = RandomNumberGenerator.new()
	rng.seed = int(dna.get("seed", 0)) + 3029
	_apply_materials(node, variation, weathering, rng)
static func _apply_materials(node: Node, variation: float, weathering: float, rng: RandomNumberGenerator) -> void:
	if node is MeshInstance3D and node.mesh:
		if node.material_override is StandardMaterial3D:
			node.material_override = _varied(node.material_override, variation, weathering, rng)
		else:
			for index in node.mesh.get_surface_count():
				var source = node.get_active_material(index)
				if source is StandardMaterial3D: node.set_surface_override_material(index, _varied(source, variation, weathering, rng))
	for child in node.get_children(): _apply_materials(child, variation, weathering, rng)
static func _varied(source: StandardMaterial3D, variation: float, weathering: float, rng: RandomNumberGenerator) -> StandardMaterial3D:
	var material = source.duplicate()
	var tint = Color(1.0 + rng.randf_range(-0.15, 0.15) * variation, 1.0 + rng.randf_range(-0.12, 0.12) * variation, 1.0 + rng.randf_range(-0.12, 0.12) * variation)
	material.albedo_color *= tint
	material.albedo_color = material.albedo_color.lerp(Color(0.39, 0.35, 0.27, material.albedo_color.a), weathering * 0.23)
	material.roughness = clampf(material.roughness + weathering * 0.2, 0.03, 1.0)
	material.metallic *= 1.0 - weathering * 0.15
	return material
