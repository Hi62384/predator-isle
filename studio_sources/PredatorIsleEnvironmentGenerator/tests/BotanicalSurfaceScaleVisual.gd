extends SceneTree
## Coordinator-only HEADLESS export of production Godot meshes for downstream
## Blender CPU pixel review. This is NOT a Godot GUI/rendering screenshot test.
const Generator = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropGenerator.gd")
const Exporter = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropExporter.gd")

func _initialize() -> void:
	var gen = Generator.new()
	gen.prepare()
	DirAccess.make_dir_recursive_absolute("res://studio_sources/PredatorIsleEnvironmentGenerator/reports/botanical_surface_scale_glb")
	var catalog: Array = JSON.parse_string(FileAccess.get_file_as_string("res://studio_sources/PredatorIsleEnvironmentGenerator/definitions/props.json"))
	var samples := ["Hollow logs"]
	var records: Array = []
	var errors: Array = []
	for i in samples.size():
		var definition: Dictionary = {}
		for candidate in catalog:
			if candidate.display_name == samples[i]: definition = candidate; break
		if definition.is_empty():
			errors.append("Definition not found: "+str(samples[i])); continue
		var dna := {"seed":731,"size":1.0,"variation":.6,"detail":.7,"weathering":.15,"damage":0.0,"quality":2,"params":{}}
		var payload: Dictionary = gen.generate(definition,dna)
		# Diagnostic material-only calibration; not a production definition change.
		for part in payload.get("parts", []):
			if part.get("material", {}).get("pattern", "") == "bark": part.material["scale"] = 2.0
		var result: Dictionary = gen.build_result(definition,dna,payload)
		if result.has("error"):
			errors.append(str(samples[i])+": "+str(result.error)); continue
		var path := "res://studio_sources/PredatorIsleEnvironmentGenerator/reports/botanical_surface_scale_glb/%02d_%s.glb" % [i,str(samples[i]).to_snake_case()]
		var output: Dictionary = Exporter.export_prop(result.node,path)
		if output.has("error"): errors.append(str(samples[i])+": "+str(output.error))
		records.append({"name":samples[i],"path":path,"triangles":result.triangles,"bounds":str(result.bounds),"export":output})
		result.node.free()
	var file := FileAccess.open("res://studio_sources/PredatorIsleEnvironmentGenerator/reports/botanical_surface_scale_manifest.json",FileAccess.WRITE)
	file.store_string(JSON.stringify({"mode":"Godot headless production GLB export for Blender CPU pixel QA; not GUI validation","records":records,"errors":errors},"\t"))
	print("BOTANICAL_SURFACE_SCALE_EXPORT_DONE ",records.size()," ERRORS ",JSON.stringify(errors))
	quit(0 if errors.is_empty() else 1)
