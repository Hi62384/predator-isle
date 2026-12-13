extends SceneTree
## Production exported GLBs, reviewed with Blender CPU; not a GUI screenshot test.
const Generator = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropGenerator.gd")
const Exporter = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropExporter.gd")
func _initialize() -> void:
	var gen = Generator.new()
	gen.prepare()
	DirAccess.make_dir_recursive_absolute("res://studio_sources/PredatorIsleEnvironmentGenerator/reports/botanical_log_glb")
	var catalog: Array = JSON.parse_string(FileAccess.get_file_as_string("res://studio_sources/PredatorIsleEnvironmentGenerator/definitions/props.json"))
	var records: Array = []
	var errors: Array = []
	for i in 4:
		var definition: Dictionary = {}
		for candidate in catalog:
			if candidate.display_name == ("Fallen logs" if i==3 else "Hollow logs"): definition = candidate; break
		var dna := {"seed":731 if i<3 else 919,"size":1.0,"variation":.6,"detail":.7,"weathering":.15,"damage":0.0,"quality":2 if i<3 else 1,"params":{}}
		var payload: Dictionary = gen.generate(definition,dna)
		var result: Dictionary = gen.build_result(definition,dna,payload)
		if result.has("error"): errors.append(str(result.error)); continue
		# Different true views of exactly the same high-LOD log; no geometry replacement.
		if i==1: result.node.rotation.y = PI
		if i==2: result.node.rotation.y = PI*.43
		var path := "res://studio_sources/PredatorIsleEnvironmentGenerator/reports/botanical_log_glb/%02d_%s.glb" % [i,"hollow_log" if i<3 else "fallen_log_medium"]
		var output: Dictionary = Exporter.export_prop(result.node,path)
		if output.has("error"): errors.append(str(output.error))
		records.append({"path":path,"triangles":result.triangles,"bounds":str(result.bounds),"export":output})
		result.node.free()
	var file := FileAccess.open("res://studio_sources/PredatorIsleEnvironmentGenerator/reports/botanical_log_manifest.json",FileAccess.WRITE)
	file.store_string(JSON.stringify({"mode":"Actual Godot GLBs for Blender CPU pixel QA","records":records,"errors":errors},"\t"))
	print("BOTANICAL_LOG_EXPORT_DONE ",records.size()," ERRORS ",JSON.stringify(errors))
	quit(0 if errors.is_empty() else 1)
