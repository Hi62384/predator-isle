extends Node
## Preview-only controller for the supplied dense benchmark fixture. No geometry generation.
const Instances = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/performance/PropInstancing.gd")
@export var camera_path: NodePath = NodePath("../Camera3D")
@export var focus: Vector3 = Vector3(40,0,40)
@export var orbit_radius: float = 88.0
@export var orbit_enabled: bool = true
var manager: RefCounted
var camera: Camera3D
var phase: float = 0.75
var accumulated: float = 0.0
var status: Label

func _ready() -> void:
	manager=Instances.new()
	manager.attach_existing_batches(get_parent())
	camera=get_node_or_null(camera_path)
	var canvas: CanvasLayer = CanvasLayer.new()
	status=Label.new()
	status.position=Vector2(18,18)
	status.add_theme_font_size_override("font_size",18)
	canvas.add_child(status)
	add_child(canvas)

func _unhandled_input(event: InputEvent) -> void:
	if event is InputEventKey and event.pressed and event.keycode==KEY_SPACE:
		orbit_enabled=not orbit_enabled
	if event is InputEventMouseButton and event.pressed:
		if event.button_index==MOUSE_BUTTON_WHEEL_UP: orbit_radius=maxf(8.0,orbit_radius*.85)
		if event.button_index==MOUSE_BUTTON_WHEEL_DOWN: orbit_radius=minf(500.0,orbit_radius*1.15)

func _process(delta: float) -> void:
	if camera==null: return
	if orbit_enabled:phase+=delta*.06
	camera.global_position=focus+Vector3(cos(phase)*orbit_radius,maxf(6.0,orbit_radius*.48),sin(phase)*orbit_radius)
	camera.look_at(focus+Vector3(0,.5,0),Vector3.UP)
	accumulated+=delta
	if accumulated<.2:return
	accumulated=0.0
	var report: Dictionary = manager.update_lod(camera.global_position)
	status.text="DENSE SCENE · 12,500 pooled props\nVisible instances %d · region batches %d · cached LOD switches %d\nSpace: pause orbit · wheel: approach / retreat\nRuntime swaps cached meshes only; no generation on frame." % [report.visible_instances,report.visible_batches,report.mesh_switches]
