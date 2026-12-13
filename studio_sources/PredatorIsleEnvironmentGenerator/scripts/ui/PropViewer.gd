extends SubViewportContainer
var viewport: SubViewport
var world: Node3D
var prop_anchor: Node3D
var camera: Camera3D
var ground: MeshInstance3D
var grid: MeshInstance3D
var key: DirectionalLight3D
var current: Node3D
var wire: MeshInstance3D
var target = Vector3.ZERO
var distance = 8.0
var yaw = 0.65
var pitch = 0.35
var mode = "textured"
var drag_button = 0
var base_distance = 8.0
var mounted_bounds = AABB()
var clay: StandardMaterial3D
func _ready() -> void:
	stretch = true
	mouse_filter = Control.MOUSE_FILTER_STOP
	viewport = SubViewport.new()
	viewport.size = Vector2i(900, 700)
	viewport.render_target_update_mode = SubViewport.UPDATE_ALWAYS
	viewport.own_world_3d = true
	viewport.msaa_3d = Viewport.MSAA_2X
	add_child(viewport)
	world = Node3D.new()
	viewport.add_child(world)
	var environment_node = WorldEnvironment.new()
	var environment = Environment.new()
	environment.background_mode = Environment.BG_COLOR
	environment.background_color = Color("18232b")
	environment.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
	# Compatibility preview calibration: neutral single-key illumination avoids
	# clipped multipass highlights. Exported PBR materials remain unchanged.
	environment.ambient_light_color = Color.WHITE
	environment.ambient_light_energy = 0.12
	environment.tonemap_mode = Environment.TONE_MAPPER_FILMIC
	environment_node.environment = environment
	world.add_child(environment_node)
	key = DirectionalLight3D.new()
	key.rotation_degrees = Vector3(-48, -35, 0)
	key.light_color = Color.WHITE
	key.light_energy = 1.0
	key.shadow_enabled = true
	# Too-small offsets made curved surfaces shadow themselves in Compatibility,
	# producing contour-like stripes on unrelated assets. Keep shadows enabled;
	# use a conservative depth offset and normal offset verified in native A/B.
	# These are viewer settings only, never baked into exported PBR materials.
	key.shadow_bias = 0.1
	key.shadow_normal_bias = 1.0
	world.add_child(key)
	ground = MeshInstance3D.new()
	ground.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF # Reference receiver, never a caster.
	var plane = PlaneMesh.new()
	plane.size = Vector2(200, 200)
	ground.mesh = plane
	var ground_material = StandardMaterial3D.new()
	ground_material.albedo_color = Color("26323a")
	ground_material.roughness = 0.95
	ground.material_override = ground_material
	world.add_child(ground)
	var grid_mesh = ImmediateMesh.new()
	grid_mesh.surface_begin(Mesh.PRIMITIVE_LINES)
	for index in range(-20, 21):
		grid_mesh.surface_add_vertex(Vector3(index, 0, -20))
		grid_mesh.surface_add_vertex(Vector3(index, 0, 20))
		grid_mesh.surface_add_vertex(Vector3(-20, 0, index))
		grid_mesh.surface_add_vertex(Vector3(20, 0, index))
	grid_mesh.surface_end()
	grid = MeshInstance3D.new()
	grid.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	grid.mesh = grid_mesh
	var grid_material = StandardMaterial3D.new()
	grid_material.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	grid_material.albedo_color = Color("31414b")
	grid.material_override = grid_material
	world.add_child(grid)
	prop_anchor = Node3D.new()
	world.add_child(prop_anchor)
	camera = Camera3D.new()
	camera.fov = 42.0
	camera.near = 0.01
	camera.far = 5000
	world.add_child(camera)
	camera.current = true
	clay = StandardMaterial3D.new()
	clay.albedo_color = Color("c3bfb1")
	clay.roughness = 0.85
	gui_input.connect(_input_view)
	_update_camera()
func set_prop(node: Node3D, bounds: AABB) -> void:
	if is_instance_valid(current): current.queue_free()
	if is_instance_valid(wire): wire.queue_free()
	current = node
	prop_anchor.add_child(node)
	prop_anchor.transform = Transform3D.IDENTITY
	var metadata = node.get_meta("prop_metadata", {})
	if metadata.get("preferred_surface", "") == "ceiling" or metadata.get("attachment_surface", "") == "ceiling":
		prop_anchor.rotation.x = PI
	mounted_bounds = prop_anchor.transform * bounds
	# A fixed 2cm floor gap made centimetre-sized props visibly float.
	# Keep actual asset positions untouched and offset only the preview floor.
	var floor_epsilon = clampf(mounted_bounds.size.length()*0.00001,0.000001,0.0005)
	ground.position.y = mounted_bounds.position.y - floor_epsilon
	grid.position.y = ground.position.y + floor_epsilon*0.5
	frame(mounted_bounds)
	set_mode(mode)
func clear_prop() -> void:
	if is_instance_valid(current): current.queue_free()
	if is_instance_valid(wire): wire.queue_free()
	current = null
func frame(bounds: AABB) -> void:
	target = bounds.get_center()
	distance = maxf(bounds.size.length() * 1.4, 0.6)
	base_distance = distance
	_update_camera()
func reset_camera() -> void:
	yaw = 0.65
	pitch = 0.35
	if is_instance_valid(current): frame(prop_anchor.transform * load("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropGenerator.gd").compute_bounds(current))
	else: _update_camera()
func set_mode(value: String) -> void:
	mode = value
	if not is_instance_valid(current): return
	if is_instance_valid(wire):
		wire.queue_free()
		wire = null
	var meshes = load("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropGenerator.gd")._mesh_nodes(current)
	for mesh in meshes:
		if not mesh.has_meta("_studio_preview_state"):
			mesh.set_meta("_studio_preview_state", {"visible": mesh.visible, "material_override": mesh.material_override})
		var state = mesh.get_meta("_studio_preview_state")
		mesh.visible = bool(state.visible) and mode != "wireframe"
		mesh.material_override = clay if mode == "clay" else state.material_override
	if mode == "wireframe": _make_wireframe(current)
func _make_wireframe(root: Node3D) -> void:
	var mesh = ImmediateMesh.new()
	mesh.surface_begin(Mesh.PRIMITIVE_LINES)
	_wire_children(root, Transform3D.IDENTITY, mesh)
	mesh.surface_end()
	wire = MeshInstance3D.new()
	wire.mesh = mesh
	var material = StandardMaterial3D.new()
	material.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	material.albedo_color = Color("a2dbcc")
	wire.material_override = material
	prop_anchor.add_child(wire)
func _wire_children(node: Node, transform: Transform3D, output: ImmediateMesh) -> void:
	if node is Node3D: transform = transform * node.transform
	if node is MeshInstance3D and node.mesh:
		for surface in node.mesh.get_surface_count():
			var arrays = node.mesh.surface_get_arrays(surface)
			var points = arrays[Mesh.ARRAY_VERTEX]
			var indices = arrays[Mesh.ARRAY_INDEX]
			if not indices:
				indices = PackedInt32Array()
				for i in points.size(): indices.append(i)
			for i in range(0, indices.size(), 3):
				for edge in 3:
					output.surface_add_vertex(transform * points[indices[i + edge]])
					output.surface_add_vertex(transform * points[indices[i + (edge + 1) % 3]])
	for child in node.get_children(): _wire_children(child, transform, output)
func _input_view(event: InputEvent) -> void:
	if event is InputEventMouseButton:
		if event.button_index in [MOUSE_BUTTON_LEFT, MOUSE_BUTTON_MIDDLE, MOUSE_BUTTON_RIGHT]: drag_button = event.button_index if event.pressed else 0
		if event.pressed and event.button_index == MOUSE_BUTTON_WHEEL_UP: distance = maxf(distance * 0.9, base_distance * 0.03)
		if event.pressed and event.button_index == MOUSE_BUTTON_WHEEL_DOWN: distance = minf(distance * 1.1, base_distance * 30.0)
		_update_camera()
	if event is InputEventMouseMotion and drag_button != 0:
		if drag_button == MOUSE_BUTTON_MIDDLE or event.shift_pressed:
			target += (-camera.global_basis.x * event.relative.x + camera.global_basis.y * event.relative.y) * distance * 0.0018
		else:
			yaw -= event.relative.x * 0.008
			pitch = clampf(pitch + event.relative.y * 0.008, -1.45, 1.45)
		_update_camera()
func _update_camera() -> void:
	if not camera: return
	camera.position = target + Vector3(sin(yaw) * cos(pitch), sin(pitch), cos(yaw) * cos(pitch)) * distance
	camera.look_at(target, Vector3.UP)
	# Match directional shadow coverage to the framed prop, not the 200m floor.
	if key:key.directional_shadow_max_distance = maxf(0.3,distance+mounted_bounds.size.length()*1.5)
