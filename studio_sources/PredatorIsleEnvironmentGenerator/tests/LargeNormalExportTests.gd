extends SceneTree
const Exporter = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropExporter.gd")
const Repair = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/materials/GLTFNormalExport.gd")
var checks: Array = []
var failures: Array = []

func _initialize() -> void: call_deferred("run")
func check(condition: bool, label: String, detail: Variant = "") -> void:
	checks.append({"name":label,"passed":condition,"detail":detail})
	if not condition:
		failures.append(label)
		push_error(label+": "+str(detail))

func run() -> void:
	var output = "res://studio_sources/PredatorIsleEnvironmentGenerator/reports/large_normal_exports"
	DirAccess.make_dir_recursive_absolute(output)
	var sample = Image.create(256,256,false,Image.FORMAT_RGBA8)
	for y in 256:
		for x in 256:
			var red = 72 + (x % 112)
			var green = 72 + (y % 112)
			var nx = float(red)/255.0*2.0-1.0
			var ny = float(green)/255.0*2.0-1.0
			var blue = sqrt(1.0-nx*nx-ny*ny)*0.5+0.5
			sample.set_pixel(x,y,Color(float(red)/255.0,float(green)/255.0,blue,1.0))
	var records: Array = []
	for dimension in [1024,2048,4096]:
		var source = sample.duplicate()
		source.resize(dimension,dimension,Image.INTERPOLATE_NEAREST)
		var source_path = output.path_join("source_normal_"+str(dimension)+".png")
		check(source.save_png(source_path) == OK,"save reference normal "+str(dimension))
		var texture = ImageTexture.create_from_image(source)
		var material = StandardMaterial3D.new()
		material.resource_name = "LargeNormal"+str(dimension)
		material.normal_enabled = true
		material.normal_texture = texture
		material.normal_scale = 0.8
		var root = Node3D.new()
		var box = MeshInstance3D.new()
		var mesh = BoxMesh.new()
		mesh.material = material
		box.mesh = mesh
		root.add_child(box)
		for extension in ["glb","gltf"]:
			var path = output.path_join("normal_"+str(dimension)+"."+extension)
			var result = Exporter.export_prop(root,path)
			check(not result.has("error"),str(dimension)+"px normal exports "+extension,result)
			if result.has("error"): continue
			var before = FileAccess.get_file_as_bytes(path)
			check(Repair.repair(path) == OK and before == FileAccess.get_file_as_bytes(path),str(dimension)+"px "+extension+" repair is byte-idempotent",Repair.last_error)
			records.append({"dimension":dimension,"path":path,"source":source_path,"bytes":result.get("bytes",0)})
		root.free()
	# Reject a forged oversized PNG at the header, before any image allocation.
	var forged = sample.save_png_to_buffer()
	forged[16] = 0; forged[17] = 0; forged[18] = 32; forged[19] = 0 # 8192px
	var forged_path = output.path_join("oversized_normal.png")
	var file = FileAccess.open(forged_path,FileAccess.WRITE)
	file.store_buffer(forged); file.close()
	var rejected_path = output.path_join("oversized.gltf")
	var fixture = {"asset":{"version":"2.0"},"images":[{"uri":"oversized_normal.png","name":"oversized"}],"textures":[{"source":0}],"materials":[{"normalTexture":{"index":0}}]}
	file = FileAccess.open(rejected_path,FileAccess.WRITE)
	file.store_string(JSON.stringify(fixture)); file.close()
	var original = FileAccess.get_file_as_bytes(rejected_path)
	var error = Repair.repair(rejected_path)
	check(error != OK and "4096" in Repair.last_error and "Resize" in Repair.last_error,"oversize map explicitly rejected with actionable message",Repair.last_error)
	check(original == FileAccess.get_file_as_bytes(rejected_path),"rejected map does not rewrite source export")
	# Sparse oversized source is rejected by file length before reading into RAM.
	var budget_path = output.path_join("oversized_file.glb")
	file = FileAccess.open(budget_path,FileAccess.WRITE)
	file.seek(Repair.MAX_SOURCE_BYTES); file.store_8(0); file.close()
	error = Repair.repair(budget_path)
	check(error != OK and "128MiB" in Repair.last_error,"file budget checked before reading",Repair.last_error)
	DirAccess.remove_absolute(budget_path)
	var report = {"passed":failures.is_empty(),"checks":checks,"failures":failures,"records":records,"scope":"Actual engine export and normal-image correction at1K/2K/4K; bounded failures and idempotence. Pixel comparison is separate Python test."}
	file = FileAccess.open(output.path_join("large_normal_export_tests.json"),FileAccess.WRITE)
	file.store_string(JSON.stringify(report,"\t")); file.close()
	print("LARGE_NORMAL_EXPORT_TESTS checks=",checks.size()," failures=",failures.size())
	quit(0 if failures.is_empty() else 1)
