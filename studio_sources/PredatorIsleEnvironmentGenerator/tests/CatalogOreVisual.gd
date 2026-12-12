extends SceneTree
## Authoritative registered presets, not the minimal generator API fixtures.
const Generator = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropGenerator.gd")
const Exporter = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropExporter.gd")
const IDS = ["ore_iron","ore_coal","ore_copper","ore_titanium","ore_gold","ore_sulfur","ore_tin","ore_silver","ore_nickel","ore_uranium","ore_quartz","crystal_crystal_clusters"]
func _initialize() -> void:
	call_deferred("run")
func run() -> void:
	var generator = Generator.new()
	generator.prepare()
	var definitions: Array = JSON.parse_string(FileAccess.get_file_as_string("res://studio_sources/PredatorIsleEnvironmentGenerator/definitions/props.json"))
	var records: Array = []
	var failures: Array = []
	DirAccess.make_dir_recursive_absolute("res://studio_sources/PredatorIsleEnvironmentGenerator/reports/catalog_ore_glb")
	for id in IDS:
		var definition: Dictionary = {}
		for candidate in definitions:
			if candidate.prop_id == id:
				definition = candidate
				break
		if definition.is_empty():
			failures.append("Definition not found: " + id)
			continue
		var dna := {"seed":24681,"quality":2,"size":1.0,"variation":0.6,"detail":0.85,"weathering":0.18,"damage":0.0,"params":{}}
		var payload: Dictionary = generator.generate(definition,dna)
		var result: Dictionary = generator.build_result(definition,dna,payload)
		if result.has("error"):
			failures.append(id + ": " + str(result.error))
			continue
		var path: String = "res://studio_sources/PredatorIsleEnvironmentGenerator/reports/catalog_ore_glb/" + id + ".glb"
		var exported := Exporter.export_prop(result.node,path)
		if exported.has("error"):
			failures.append(id + ": " + str(exported.error))
		records.append({"prop_id":id,"caption":definition.display_name,"path":path,"parameters":definition.generation_parameters,"triangles":result.triangles,"quality":2,"seed":24681,"bytes":exported.get("bytes",0)})
		result.node.free()
	var file := FileAccess.open("res://studio_sources/PredatorIsleEnvironmentGenerator/reports/catalog_ore_glb/manifest.json",FileAccess.WRITE)
	file.store_string(JSON.stringify({"records":records,"failures":failures,"scope":"Actual registered catalog presets; Godot exported GLB; offline rendering is not GUI verification"},"\t"))
	print("REGISTERED ORE EXPORTS ", records.size(), " failures ", failures)
	quit(0 if failures.is_empty() else 1)
