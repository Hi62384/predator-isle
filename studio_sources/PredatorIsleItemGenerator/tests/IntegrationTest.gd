extends SceneTree
const Registry = preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const Generator = preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd")
const IO = preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemIO.gd")
var failures: Array = []
var records: Array = []
var checks = 0

func _init() -> void:
	call_deferred("run")

func check(condition: bool, message: String) -> void:
	checks += 1
	if not condition:
		failures.append(message)
		printerr("FAIL: ",message)

func run() -> void:
	var options = OS.get_cmdline_user_args()
	var all_mode = "--all" in options
	var requested: Array = ["axe","knife","spear","sword","pickaxe","small_backpack","expedition_backpack","cooking_pot","armor_padded","armor_leather","pipe_pistol","glock_17"]
	if all_mode:
		requested.clear()
		for bp in Registry.all(): requested.append(str(bp.id))
	var ids: Dictionary = {}
	for bp in Registry.all():
		check(not ids.has(str(bp.id)),"Duplicate blueprint ID " + str(bp.id))
		ids[str(bp.id)] = true
		for field in ["id","name","category","method","family","required_components","materials","parameters","attachments"]: check(bp.has(field),str(bp.id)+" missing schema "+field)
		check(Generator.validate(Registry.default_config(str(bp.id))).valid,str(bp.id)+" invalid default configuration")
	var base = Registry.default_config("axe")
	if not base.is_empty():
		for bad in [NAN,INF,-INF]:
			var invalid = base.duplicate(true); invalid.quality=bad
			check(not Generator.validate(invalid).valid,"Nonfinite rejected")
		var invalid = base.duplicate(true); invalid.quality=2.0
		check(not Generator.validate(invalid).valid,"Out of range quality rejected")
		invalid=base.duplicate(true);invalid.parameters["unapproved_mechanism"]=1.0
		check(not Generator.validate(invalid).valid,"Unknown parameter rejected")
		invalid=base.duplicate(true);invalid.attachments["unrelated_module"]=true
		check(not Generator.validate(invalid).valid,"Incompatible attachment rejected")
		invalid=base.duplicate(true);invalid.materials["fake_component"]="gold"
		check(not Generator.validate(invalid).valid,"Incompatible material rejected")
		invalid=base.duplicate(true);invalid.version=2
		check(not Generator.validate(invalid).valid,"Future version rejected")
	for id in requested:
		if not ids.has(id): continue
		var cfg = Registry.default_config(id)
		var result = Generator.generate(cfg)
		var row = {"id":id,"status":result.status,"triangles":result.triangles,"generation_ms":result.generation_ms,"warnings":result.validation.warnings}
		if result.root == null:
			check(result.status in ["missing_asset","unavailable"],id+" invalid default generation")
			check(not result.validation.errors.is_empty(),id+" missing item must explain why")
			records.append(row)
			continue
		check(result.triangles>0,id+" must contain mesh")
		check(result.status=="ready",id+" required assemblies incomplete: "+"; ".join(result.validation.warnings))
		check(result.triangles<150000,id+" exceeds generous game asset cap")
		mesh_checks(result.root,id)
		var digest = mesh_digest(result.root)
		var path = "user://integration_roundtrip.item.json"
		check(IO.save_config(cfg,path)==OK,id+" save configuration")
		var restored = IO.load_config(path)
		check(not restored.has("error"),id+" load configuration")
		var second = Generator.generate(restored)
		check(second.root != null,id+" regenerate after load")
		if second.root != null:
			check(digest==mesh_digest(second.root),id+" deterministic round-trip geometry")
			check(JSON.stringify(result.stats)==JSON.stringify(second.stats),id+" deterministic round-trip stats")
			second.root.free()
		# Resource/cache independence after an unrelated material/condition variant.
		var variant = cfg.duplicate(true);variant.condition=0.21
		var changed = Generator.generate(variant)
		if changed.root != null: changed.root.free()
		check(digest==mesh_digest(result.root),id+" original mesh immutable after another instance")
		if id in ["axe","knife","spear","sword","pickaxe"]:
			var bp = Registry.get_blueprint(id)
			for parameter in bp.parameters:
				if str(parameter.id) in ["length","handle_length","blade_length","size","scale"]:
					variant=cfg.duplicate(true);variant.parameters[parameter.id]=parameter.min if float(cfg.parameters[parameter.id])==float(parameter.max) else parameter.max
					changed=Generator.generate(variant)
					if changed.root != null:
						check(digest!=mesh_digest(changed.root),id+" dimensional control changes geometry")
						changed.root.free()
					break
		result.root.free()
		records.append(row)
		print("PASS ITEM ",id," ",row.triangles," triangles, ",row.generation_ms,"ms")
	var report = {"checks":checks,"failures":failures,"records":records,"engine":Engine.get_version_info(),"note":"CPU timings on this cloud executor; not laptop or native Windows performance."}
	DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path("res://studio_sources/PredatorIsleItemGenerator/reports"))
	var file=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/integration_test.json",FileAccess.WRITE)
	if file:file.store_string(JSON.stringify(report,"\t"));file.close()
	print("INTEGRATION: ",checks," checks; ",failures.size()," failures")
	quit(0 if failures.is_empty() else 1)

func mesh_checks(node: Node, id: String) -> void:
	if node is MeshInstance3D and node.mesh:
		for s in node.mesh.get_surface_count():
			var arrays=node.mesh.surface_get_arrays(s)
			var vertices:PackedVector3Array=arrays[Mesh.ARRAY_VERTEX]
			var normals=arrays[Mesh.ARRAY_NORMAL]
			var uv=arrays[Mesh.ARRAY_TEX_UV]
			check(normals!=null and normals.size()==vertices.size(),id+" vertex normals")
			check(uv!=null and uv.size()==vertices.size(),id+" UV coordinates")
			var finite=true
			for p in vertices:
				if not p.is_finite():finite=false
			check(finite,id+" finite vertex data")
	for child in node.get_children():mesh_checks(child,id)

func mesh_digest(node: Node) -> String:
	var context=HashingContext.new();context.start(HashingContext.HASH_SHA256)
	_digest_node(node,context)
	return context.finish().hex_encode()

func _digest_node(node: Node, context: HashingContext) -> void:
	context.update(str(node.name).to_utf8_buffer())
	if node is Node3D:context.update(var_to_bytes(node.transform))
	if node is MeshInstance3D and node.mesh:
		for s in node.mesh.get_surface_count():
			var arrays=node.mesh.surface_get_arrays(s)
			for a in [Mesh.ARRAY_VERTEX,Mesh.ARRAY_NORMAL,Mesh.ARRAY_TEX_UV,Mesh.ARRAY_INDEX]:context.update(var_to_bytes(arrays[a]))
	for child in node.get_children():_digest_node(child,context)
