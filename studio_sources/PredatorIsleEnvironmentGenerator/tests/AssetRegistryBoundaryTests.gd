extends SceneTree
const Registry = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/assets/PremadeAssetRegistry.gd")
var failures: Array = []
var checks = 0
func _initialize() -> void: call_deferred("run")
func check(value: bool, label: String) -> void:
	checks += 1
	if not value: failures.append(label)
func run() -> void:
	# This script must use an isolated test user profile; never mutate real assignments.
	var existing = FileAccess.get_file_as_bytes(Registry.ASSIGNMENTS_PATH) if FileAccess.file_exists(Registry.ASSIGNMENTS_PATH) else null
	for malformed in [{"props": [], "component_assignments": 3}, {"props": {"bad": [], "good": "/tmp/good.glb"}, "component_assignments": {"bad": {}, "good": "/tmp/component.glb"}}, [3], "bad"]:
		var file = FileAccess.open(Registry.ASSIGNMENTS_PATH, FileAccess.WRITE)
		file.store_string(JSON.stringify(malformed)); file.close()
		var registry = Registry.new()
		check(registry.assignments is Dictionary and registry.component_assignments is Dictionary, "Malformed assignment schema rejected safely")
		check(not registry.assignments.has("bad") and not registry.component_assignments.has("bad"), "Non-string paths discarded")
	if existing == null: DirAccess.remove_absolute(Registry.ASSIGNMENTS_PATH)
	else:
		var file = FileAccess.open(Registry.ASSIGNMENTS_PATH, FileAccess.WRITE)
		file.store_buffer(existing); file.close()
	var registry = Registry.new()
	var root = Node3D.new()
	var mesh = MeshInstance3D.new()
	mesh.mesh = BoxMesh.new()
	root.add_child(mesh)
	check(registry._validate_node(root).is_empty(), "Visible real triangle mesh accepted")
	mesh.visible = false
	check(not registry._validate_node(root).is_empty(), "Hidden mesh rejected")
	mesh.visible = true; root.visible = false
	check(not registry._validate_node(root).is_empty(), "Hidden ancestor rejected")
	root.visible = true; mesh.mesh = PointMesh.new()
	check(not registry._validate_node(root).is_empty(), "Point primitive is not a triangle model")
	root.free()
	var report = {"checks": checks, "failures": failures, "passed": failures.is_empty()}
	var out = FileAccess.open("res://studio_sources/PredatorIsleEnvironmentGenerator/reports/asset_registry_boundaries.json", FileAccess.WRITE)
	out.store_string(JSON.stringify(report, "\t")); out.close()
	print("ASSET_REGISTRY_BOUNDARIES ", JSON.stringify(report))
	quit(0 if failures.is_empty() else 1)
