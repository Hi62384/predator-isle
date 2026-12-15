extends SubViewportContainer
const ReviewLighting=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/ui/StudioReviewLighting.gd")

signal view_changed
var viewport: SubViewport
var world: Node3D
var preview_weather: Node
var key_light: DirectionalLight3D
var review_lights:Array[DirectionalLight3D]=[]
var review_environment:Environment
var lighting_mode:String="studio"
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
var grid_visible := false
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
	viewport.msaa_3d = Viewport.MSAA_4X
	add_child(viewport)
	world = Node3D.new()
	viewport.add_child(world)
	# Share the exact game resources, but keep mutable state in this viewport.
	var env_node := WorldEnvironment.new()
	env_node.name = "WorldEnvironment"
	env_node.environment = preload("res://config/world/world_environment.tres").duplicate(true)
	world.add_child(env_node)
	key_light = preload("res://config/world/world_sun.tscn").instantiate() as DirectionalLight3D
	world.add_child(key_light)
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
	grid.visible=grid_visible
	anchor = Node3D.new()
	world.add_child(anchor)
	camera = Camera3D.new()
	camera.current = true
	camera.fov = 38
	camera.keep_aspect=Camera3D.KEEP_HEIGHT
	camera.near = 0.002
	camera.far = 1000
	world.add_child(camera)
	clay = StandardMaterial3D.new()
	clay.albedo_color = Color("b9b3a5")
	clay.roughness = 0.8
	gui_input.connect(_view_input)
	review_environment=ReviewLighting.environment(self)
	review_lights=ReviewLighting.create_lights(world)
	set_studio_lighting()
	_update_camera()

# The original game-light presets are preserved and initialized only when
# requested; default catalog captures don't need a second game weather owner.
func _ensure_game_weather()->void:
	if is_instance_valid(preview_weather):return
	if ClassDB.class_exists("CSharpScript"):
		var weather_script := load("res://scripts/csharp/rendering/WorldWeather.cs") as Script
		if weather_script and weather_script.can_instantiate():
			preview_weather = weather_script.new()
			preview_weather.name = "Weather"
			preview_weather.set("automatic_weather",false)
			preview_weather.set("automatic_day_night",false)
			preview_weather.set("start_hour",14.0)
			world.add_child(preview_weather)
			preview_weather.call("SetStudioPreviewHour",14.0)

func set_studio_lighting()->void:
	lighting_mode="studio"
	if camera:camera.environment=review_environment
	if key_light:key_light.visible=false
	for light in review_lights:light.visible=true
	if ground and ground.material_override is StandardMaterial3D:
		ground.material_override.albedo_color=Color(.19,.20,.22)
	if is_instance_valid(preview_weather):preview_weather.set_process(false)
	_update_camera()

func set_preview_hour(hour:float)->void:
	lighting_mode="game"
	_ensure_game_weather()
	if camera:camera.environment=null
	if key_light:key_light.visible=true
	for light in review_lights:light.visible=false
	if ground and ground.material_override is StandardMaterial3D:
		ground.material_override.albedo_color=Color("2d3439")
	if is_instance_valid(preview_weather):preview_weather.call("SetStudioPreviewHour",hour)
	_update_camera()

func lighting_info()->Dictionary:
	return {"mode":lighting_mode,"source":str(review_environment.get_meta("review_light_source","neutral studio fallback")) if lighting_mode=="studio" and review_environment else "Predator Isle world environment"}

func display(node: Node3D, keep_camera: bool=false) -> void:
	clear()
	current = node
	front_yaw = PI if str(node.get_meta("blueprint_id","")).begins_with("armor_") else 0.0
	anchor.add_child(node)
	bounds = compute_bounds(node)
	var epsilon := clampf(bounds.size.length()*0.00002,0.000005,0.0005)
	ground.position.y = bounds.position.y-epsilon
	grid.position.y = bounds.position.y+maxf(epsilon,.00025)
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
	var family:String=str(current.get_meta("blueprint_id","")) if is_instance_valid(current) else ""
	var profile:String=str(current.get_meta("profile_id","")) if is_instance_valid(current) else ""
	var angles:=overview_angles(bounds.size,front_yaw,family,profile)
	yaw=angles.x;pitch=angles.y
	frame()

static func overview_angles(s:Vector3,front:float,family:String,profile:String)->Vector2:
	# A rising deck slopes toward +Z; inspect it from the low side, not
	# beneath its roof/deck. Keep the full-object fit and manual views.
	if family=="building_module":
		if profile in ["roof","ramp","stairs"]:return Vector2(front+PI-.72,.70)
		if profile in ["floor","foundation","platform","bridge"]:return Vector2(front+.72,.64)
	if family=="rope_cordage":return Vector2(front+.60,.80)
	if family=="compound_bow":return Vector2(front+.22,.16)
	if family=="compound_crossbow":return Vector2(front+.80,.58)
	if s.z>maxf(s.x,s.y)*1.35:return Vector2(front+1.16,.29)
	if s.x>maxf(s.y,s.z)*1.35:return Vector2(front+.30,.29)
	if s.y<maxf(s.x,s.z)*.45:return Vector2(front+.72,.50)
	return Vector2(front+.48,.19)

# Fit all corners in the current perspective frustum. Respect the actual
# viewport aspect so resizing or inspecting a long horizontal object does
# not waste most of the available screen space.
static func fitted_distance(box:AABB,orbit_yaw:float,orbit_pitch:float,aspect:float,fov_degrees:float,near_clip:float=.002)->float:
	var direction:=Vector3(sin(orbit_yaw)*cos(orbit_pitch),sin(orbit_pitch),cos(orbit_yaw)*cos(orbit_pitch))
	var right:=Vector3.UP.cross(direction).normalized()
	var up:=direction.cross(right).normalized()
	var tangent:float=tan(deg_to_rad(fov_degrees)*.5)
	var fit:float=near_clip*2.0
	for i in range(8):
		var relative:Vector3=box.get_endpoint(i)-box.get_center()
		var depth:float=relative.dot(direction)
		fit=maxf(fit,depth+absf(relative.dot(right))/maxf(.01,tangent*aspect)*1.16)
		fit=maxf(fit,depth+absf(relative.dot(up))/maxf(.01,tangent)*1.16)
		fit=maxf(fit,depth+near_clip*3.0)
	return maxf(fit,.025)

func frame() -> void:
	target=bounds.get_center()
	var aspect:float=float(viewport.size.x)/maxf(1.0,float(viewport.size.y))
	distance=fitted_distance(bounds,yaw,pitch,aspect,camera.fov,camera.near)
	base_distance=distance
	_update_camera()

# Render real closeups of important visible assemblies, without changing
# the generated item or its material state. Return false for unsupported
# families instead of duplicating an overview under a misleading label.
func focus_detail()->bool:
	if not is_instance_valid(current):return false
	var family:String=str(current.get_meta("blueprint_id",""))
	var words:Array=[]
	if family in ["axe","pickaxe","hammer_club","digging_tool"]:words=["head"]
	elif family=="backpack_bag":words=["bagbody","mainbody","flap","pocket"]
	elif family.begins_with("armor_"):words=["torso","chest","breast","cuirass"]
	elif family in ["shelter","bedroll"]:words=["cover","fabric","canvas","mat","quilt"]
	elif family in ["water_container","cooking_vessel","storage_container"]:words=["vessel","shell","body","rim","stave"]
	elif family=="rope_cordage":words=["finishedend0"]
	elif family=="fishing_rod":words=["handle","reel","grip"]
	else:return false
	var found:bool=false
	var detail_bounds:=AABB()
	for state in mesh_states.values():
		var mesh:MeshInstance3D=state.node
		if not is_instance_valid(mesh) or not mesh.mesh or not mesh.visible or _is_preview(mesh) or _is_coverage(mesh):continue
		var label:String=(str(mesh.name)+str(mesh.get_meta("component_id",""))).to_lower().replace("_","")
		var matches:bool=false
		for word in words:
			if str(word) in label:matches=true;break
		if not matches:continue
		var part_bounds:AABB=mesh.global_transform*mesh.get_aabb()
		if part_bounds.size.length()<.001:continue
		if not found:detail_bounds=part_bounds;found=true
		else:detail_bounds=detail_bounds.merge(part_bounds)
	if not found:return false
	var center:Vector3=detail_bounds.get_center()
	var extent:Vector3=detail_bounds.size*1.28
	# Cap closeups for broad cloth or vessel bodies so weave and surface
	# detail can actually be inspected instead of another full-object shot.
	var longest:float=maxf(extent.x,maxf(extent.y,extent.z))
	if longest>.65*bounds.size.length() and longest>.15:
		extent*=.65
	var fit_box:=AABB(center-extent*.5,extent)
	target=center
	var aspect:float=float(viewport.size.x)/maxf(1.0,float(viewport.size.y))
	distance=fitted_distance(fit_box,yaw,pitch,aspect,camera.fov,camera.near)
	_update_camera()
	return true

func set_grid_visible(value:bool)->void:
	grid_visible=value
	if is_instance_valid(grid):grid.visible=value

func set_angle(which: String) -> void:
	pitch = 0.02
	match which:
		"front": yaw = front_yaw
		"back": yaw = front_yaw + PI
		"side": yaw = front_yaw + PI*0.5
		"top": pitch = 1.54
		_: yaw = front_yaw + 0.58; pitch = 0.22
	frame()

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
	var shadow_range:float=maxf(.3,distance+bounds.size.length()*1.5)
	if key_light:key_light.directional_shadow_max_distance=shadow_range
	for light in review_lights:
		if light.shadow_enabled:light.directional_shadow_max_distance=shadow_range
	if lighting_mode=="game" and is_instance_valid(preview_weather):preview_weather.call("RefreshStudioPreviewCamera")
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
