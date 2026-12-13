extends RefCounted
## Reusable LOCAL effect nodes. Disabled by default; enable only near an observer.
## No weather, water, terrain or globally running particle simulation.
static func attach(root: Node3D, definitions: Array, bounds: AABB, generation_seed: int) -> void:
	if definitions.is_empty(): return
	var group = Node3D.new()
	group.name = "LocalEffects"
	root.add_child(group)
	for descriptor in definitions:
		if not descriptor is Dictionary: continue
		var kind = str(descriptor.get("type", "spores"))
		var particles = CPUParticles3D.new()
		particles.name = kind.validate_node_name()
		particles.emitting = false
		particles.amount = 12 if kind in ["spores", "steam", "bioluminescent_particles"] else 6
		particles.lifetime = 3.0
		particles.explosiveness = 0.9 if descriptor.has("on_event") else 0.0
		particles.one_shot = descriptor.has("on_event")
		particles.preprocess = 0.0
		particles.fixed_fps = 20
		particles.local_coords = true
		particles.position = bounds.get_center()
		particles.emission_shape = CPUParticles3D.EMISSION_SHAPE_SPHERE
		particles.emission_sphere_radius = minf(float(descriptor.get("radius", 0.3)), maxf(bounds.size.length() * 0.3, 0.04))
		particles.direction = Vector3.UP
		particles.spread = 35.0
		particles.initial_velocity_min = 0.04
		particles.initial_velocity_max = 0.16
		particles.gravity = Vector3(0, 0.035, 0)
		var color = Color(0.81, 0.76, 0.54, 0.55)
		if kind.contains("steam"): color = Color(0.8, 0.85, 0.86, 0.24); particles.gravity.y = 0.16
		if kind.contains("glint") or kind.contains("lumin"): color = Color(0.45, 0.9, 0.72, 0.8)
		if kind.contains("dust"): color = Color(0.48, 0.39, 0.28, 0.4)
		if kind.contains("drip") or kind.contains("resin") or kind.contains("fluid"):
			color = Color(0.46, 0.32, 0.13, 0.7)
			particles.gravity = Vector3(0, -0.8, 0)
		if kind.contains("leaves"):
			color = Color(0.31, 0.46, 0.16, 0.8)
			particles.gravity = Vector3(0.02, -0.18, 0.01)
		particles.color = color
		var mesh = QuadMesh.new()
		mesh.size = Vector2.ONE * maxf(bounds.size.length() * 0.008, 0.018)
		var material = StandardMaterial3D.new()
		material.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
		material.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
		material.billboard_mode = BaseMaterial3D.BILLBOARD_PARTICLES
		material.vertex_color_use_as_albedo = true
		material.albedo_texture = _soft_particle_texture()
		material.texture_filter = BaseMaterial3D.TEXTURE_FILTER_LINEAR_WITH_MIPMAPS
		mesh.material = material
		particles.mesh = mesh
		particles.set_meta("effect_definition", descriptor)
		particles.set_meta("generation_seed", generation_seed)
		particles.set_meta("local_only", true)
		group.add_child(particles)
static func set_enabled(root: Node3D, enabled: bool) -> void:
	var group = root.get_node_or_null("LocalEffects")
	if not group: return
	for particle in group.get_children():
		if particle is CPUParticles3D and not particle.one_shot: particle.emitting = enabled
static func trigger(root: Node3D, event_name: String) -> void:
	var group = root.get_node_or_null("LocalEffects")
	if not group: return
	for particle in group.get_children():
		if particle is CPUParticles3D and particle.get_meta("effect_definition", {}).get("on_event", "") == event_name:
			particle.restart()
			particle.emitting = true
static func _soft_particle_texture() -> ImageTexture:
	var image = Image.create(16, 16, false, Image.FORMAT_RGBA8)
	for y in 16:
		for x in 16:
			var r = Vector2(float(x) - 7.5, float(y) - 7.5).length() / 7.5
			image.set_pixel(x, y, Color(1, 1, 1, pow(clampf(1.0 - r, 0, 1), 2.0)))
	image.generate_mipmaps()
	return ImageTexture.create_from_image(image)
