extends SubViewportContainer

signal view_changed
var viewport: SubViewport
var world: Node3D
var light_rig: Node3D
var key_light: DirectionalLight3D
var anchor: Node3D
var current: Node3D
var camera: Camera3D
var ground: MeshInstance3D
var grid: MeshInstance3D
var wire: MeshInstance3D
var sockets: Node3D
var target := Vector3.ZERO
var distance := 2.0
var yaw := 0.58
var front_yaw := 0.0
var pitch := 0.22
var base_distance := 2.0
var drag_button := 0
var bounds := AABB()
var mode := "textured"
var isolated_piece := ""
var socket_visible := false
var mannequin_visible := true
var coverage_visible := false
var clay: StandardMaterial3D
var mesh_states: Dictionary = {}

func _ready() -> void:
	stretch = true
	mouse_filter = Control.MOUSE_FILTER_STOP
	viewport = SubViewport.new()
	viewport.size = Vector2i(800,700)
	viewport.own_world_3d = true
	viewport.render_target_update_mode = SubViewport.UPDATE_ALWAYS
	viewport.msaa_3d = Viewport.MSAA_2X
	add_child(viewport)
	world = Node3D.new()
	viewport.add_child(world)
	var env_node := WorldEnvironment.new()
	var env := Environment.new()
	env.background_mode = Environment.BG_COLOR
	env.background_color = Color("20282e")
	env.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
	env.ambient_light_color = Color("c7d0da")
	env.ambient_light_energy = 0.26
	env.tonemap_mode = Environment.TONE_MAPPER_FILMIC
	# A restrained neutral studio reflection field keeps conductive materials
	# readable without changing their exported metalness or adding fake gloss.
	var sky := Sky.new()
	var sky_mat := ProceduralSkyMaterial.new()
	sky_mat.sky_top_color = Color("616d78")
	sky_mat.sky_horizon_color = Color("b8b4aa")
	sky_mat.ground_bottom_color = Color("20272d")
	sky_mat.ground_horizon_color = Color("8c9398")
	sky_mat.sky_energy_multiplier = 0.45
	sky_mat.ground_energy_multiplier = 0.3
	sky.sky_material = sky_mat
	env.sky = sky
	env.reflected_light_source = Environment.REFLECTION_SOURCE_SKY
	env_node.environment = env
	world.add_child(env_node)
	light_rig = Node3D.new()
	light_rig.name = "StudioLighting"
	world.add_child(light_rig)
	key_light = DirectionalLight3D.new()
	var key := key_light
	key.rotation_degrees = Vector3(-42,-32,0)
	key.light_energy = 1.0
	key.light_color = Color("fff5e6")
	key.shadow_enabled = true
	key.shadow_bias = 0.1
	key.shadow_normal_bias = 1.0
	light_rig.add_child(key)
	var fill := DirectionalLight3D.new()
	fill.rotation_degrees = Vector3(-20,130,0)
	fill.light_energy = 0.26
	fill.light_color = Color("d5e4ef")
	light_rig.add_child(fill)
	ground = MeshInstance3D.new()
	ground.name = "StudioGround"
	var plane := PlaneMesh.new()
	plane.size = Vector2(200,200)
	ground.mesh = plane
	ground.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	var gm := StandardMaterial3D.new()
	gm.albedo_color = Color("2d3439")
	gm.roughness = 0.95
	ground.material_override = gm
	world.add_child(ground)
	grid = MeshInstance3D.new()
	var lines := ImmediateMesh.new()
	lines.surface_begin(Mesh.PRIMITIVE_LINES)
	for i in range(-20,21):
		lines.surface_add_vertex(Vector3(i*0.25,0,-5))
		lines.surface_add_vertex(Vector3(i*0.25,0,5))
		lines.surface_add_vertex(Vector3(-5,0,i*0.25))
		lines.surface_add_vertex(Vector3(5,0,i*0.25))
	lines.surface_end()
	grid.mesh = lines
	grid.material_override = _line_material(Color("3b454c"))
	grid.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	world.add_child(grid)
	anchor = Node3D.new()
	world.add_child(anchor)
	camera = Camera3D.new()
	camera.current = true
	camera.fov = 38
	camera.near = 0.002
	camera.far = 1000
	world.add_child(camera)
	clay = StandardMaterial3D.new()
	clay.albedo_color = Color("b9b3a5")
	clay.roughness = 0.8
	gui_input.connect(_view_input)
	_update_camera()

func display(node: Node3D, keep_camera: bool=false) -> void:
	clear()
	current = node
	front_yaw = PI if str(node.get_meta("blueprint_id","")).begins_with("armor_") else 0.0
	light_rig.rotation.y = front_yaw
	anchor.add_child(node)
	bounds = compute_bounds(node)
	var epsilon := clampf(bounds.size.length()*0.00002,0.000005,0.0005)
	ground.position.y = bounds.position.y-epsilon
	grid.position.y = bounds.position.y-epsilon*0.5
	grid.scale = Vector3.ONE * maxf(1.0,bounds.size.length()/5.0)
	if not keep_camera:
		reset_camera()
	_capture_states(node)
	_apply_visual_mode()
	_make_sockets()

func clear() -> void:
	if is_instance_valid(current):
		anchor.remove_child(current)
		current.queue_free()
	current = null
	coverage_visible = false
	if is_instance_valid(wire): wire.queue_free()
	wire = null
	if is_instance_valid(sockets): sockets.queue_free()
	sockets = null
	mesh_states.clear()

func reset_camera() -> void:
	yaw = front_yaw + 0.58
	pitch = 0.22
	frame()

func frame() -> void:
	target = bounds.get_center()
	distance = maxf(bounds.size.length()*1.65,0.15)
	base_distance = distance
	_update_camera()

func set_angle(which: String) -> void:
	pitch = 0.02
	match which:
		"front": yaw = front_yaw
		"back": yaw = front_yaw + PI
		"side": yaw = front_yaw + PI*0.5
		"top": pitch = 1.54
		_: yaw = front_yaw + 0.58; pitch = 0.22
	_update_camera()

func set_mode(value: String) -> void:
	mode = value
	_apply_visual_mode()

func set_isolated_piece(value: String) -> void:
	isolated_piece = value
	_apply_visual_mode()

func set_mannequin_visible(value: bool) -> void:
	mannequin_visible = value
	_apply_visual_mode()

func set_coverage_visible(value: bool) -> void:
	coverage_visible = value
	if is_instance_valid(current):
		for node in current.find_children("*","Node3D",true,false):
			if bool(node.get_meta("coverage_preview",false)): node.visible = value
	_apply_visual_mode()

func _is_coverage(node: Node) -> bool:
	while node and node != current:
		if bool(node.get_meta("coverage_preview",false)): return true
		node = node.get_parent()
	return false

func set_sockets_visible(value: bool) -> void:
	socket_visible = value
	if is_instance_valid(sockets): sockets.visible = value

func _capture_states(node: Node) -> void:
	if node is MeshInstance3D:
		mesh_states[node.get_instance_id()] = {"node":node,"visible":node.visible,"material":node.material_override}
	for child in node.get_children(): _capture_states(child)

func _is_preview(node: Node) -> bool:
	while node and node != current:
		if node.get_meta("preview_only",false) or node.name == "PreviewMannequin": return true
		node = node.get_parent()
	return false

func _piece_match(node: Node) -> bool:
	if isolated_piece == "": return true
	while node and node != current:
		if str(node.get_meta("component_id",node.name)) == isolated_piece or str(node.name) == isolated_piece: return true
		node = node.get_parent()
	return false

func _apply_visual_mode() -> void:
	if not is_instance_valid(current): return
	if is_instance_valid(wire):
		wire.queue_free()
		wire = null
	for state in mesh_states.values():
		var mesh: MeshInstance3D = state.node
		if not is_instance_valid(mesh): continue
		var shown: bool = state.visible and _piece_match(mesh)
		if _is_coverage(mesh): shown = coverage_visible and _piece_match(mesh)
		elif _is_preview(mesh): shown = mannequin_visible and isolated_piece == ""
		mesh.visible = shown and mode != "wireframe"
		mesh.material_override = clay if mode == "clay" and not _is_coverage(mesh) else state.material
	if mode == "wireframe": _make_wireframe()

func _make_wireframe() -> void:
	var output := ImmediateMesh.new()
	output.surface_begin(Mesh.PRIMITIVE_LINES)
	var count := 0
	for state in mesh_states.values():
		var mesh: MeshInstance3D = state.node
		if not is_instance_valid(mesh) or not mesh.mesh or not state.visible: continue
		if not _piece_match(mesh): continue
		if _is_coverage(mesh): continue
		if _is_preview(mesh) and (not mannequin_visible or isolated_piece != ""): continue
		var relative: Transform3D = current.global_transform.affine_inverse()*mesh.global_transform
		for s in range(mesh.mesh.get_surface_count()):
			var arrays := mesh.mesh.surface_get_arrays(s)
			var vertices: PackedVector3Array = arrays[Mesh.ARRAY_VERTEX]
			var indices: PackedInt32Array = arrays[Mesh.ARRAY_INDEX] if arrays[Mesh.ARRAY_INDEX] != null else PackedInt32Array()
			if indices.is_empty():
				for n in range(vertices.size()): indices.append(n)
			for i in range(0,indices.size()-2,3):
				for e in range(3):
					output.surface_add_vertex(relative*vertices[indices[i+e]])
					output.surface_add_vertex(relative*vertices[indices[i+(e+1)%3]])
					count += 2
	output.surface_end()
	if count == 0: return
	wire = MeshInstance3D.new()
	wire.name = "WirePreviewOnly"
	wire.mesh = output
	wire.material_override = _line_material(Color("a9c4bd"))
	wire.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	anchor.add_child(wire)

func _make_sockets() -> void:
	if not current: return
	sockets = Node3D.new()
	sockets.name = "SocketPreviewOnly"
	anchor.add_child(sockets)
	var socket_data = current.get_meta("sockets",[])
	var marker_size := clampf(bounds.size.length()*0.025,0.008,0.08)
	for data in socket_data:
		if not data is Dictionary: continue
		var pos = data.get("position",[0,0,0])
		var marker := MeshInstance3D.new()
		var mesh := SphereMesh.new()
		mesh.radius = marker_size*0.35
		mesh.height = marker_size*0.7
		mesh.radial_segments = 8
		mesh.rings = 4
		marker.mesh = mesh
		marker.position = Vector3(float(pos[0]),float(pos[1]),float(pos[2]))
		marker.material_override = _line_material(Color("e9bc6c"))
		sockets.add_child(marker)
		var label := Label3D.new()
		label.text = str(data.get("id","socket"))
		label.font_size = 32
		label.pixel_size = marker_size*0.025
		label.billboard = BaseMaterial3D.BILLBOARD_ENABLED
		label.position = marker.position+Vector3(0,marker_size,0)
		sockets.add_child(label)
	sockets.visible = socket_visible

func _line_material(color: Color) -> StandardMaterial3D:
	var mat := StandardMaterial3D.new()
	mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	mat.albedo_color = color
	return mat

func _view_input(event: InputEvent) -> void:
	if event is InputEventMouseButton:
		if event.button_index == MOUSE_BUTTON_WHEEL_UP and event.pressed: distance *= 0.88
		elif event.button_index == MOUSE_BUTTON_WHEEL_DOWN and event.pressed: distance *= 1.12
		elif event.button_index in [MOUSE_BUTTON_LEFT,MOUSE_BUTTON_RIGHT,MOUSE_BUTTON_MIDDLE]:
			drag_button = event.button_index if event.pressed else 0
		distance = clampf(distance,maxf(base_distance*0.04,0.01),base_distance*15.0)
		_update_camera()
	elif event is InputEventMouseMotion and drag_button != 0:
		if drag_button == MOUSE_BUTTON_MIDDLE or (drag_button == MOUSE_BUTTON_LEFT and event.shift_pressed):
			target -= camera.global_basis.x*event.relative.x*distance*0.0016
			target += camera.global_basis.y*event.relative.y*distance*0.0016
		else:
			yaw -= event.relative.x*0.008
			pitch = clampf(pitch+event.relative.y*0.006,-1.45,1.54)
		_update_camera()

func _update_camera() -> void:
	if not camera: return
	camera.position = target + Vector3(sin(yaw)*cos(pitch),sin(pitch),cos(yaw)*cos(pitch))*distance
	camera.look_at(target,Vector3.UP)
	# Concentrate shadow texels on the framed item rather than the default 100m range.
	if key_light: key_light.directional_shadow_max_distance = maxf(0.3,distance+bounds.size.length()*1.5)
	view_changed.emit()

static func compute_bounds(root: Node3D) -> AABB:
	var results: Array = []
	_collect_bounds(root,Transform3D.IDENTITY,results)
	if results.is_empty(): return AABB(Vector3(-0.5,0,-0.5),Vector3.ONE)
	var result: AABB = results[0]
	for i in range(1,results.size()): result = result.merge(results[i])
	return result

static func _collect_bounds(node: Node, transform: Transform3D, output: Array) -> void:
	if node is Node3D: transform = transform*node.transform
	if node is MeshInstance3D and node.mesh and node.visible: output.append(transform*node.get_aabb())
	for child in node.get_children(): _collect_bounds(child,transform,output)
