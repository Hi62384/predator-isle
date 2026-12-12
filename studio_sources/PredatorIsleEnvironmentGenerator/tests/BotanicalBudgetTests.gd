extends SceneTree
## Production assembled geometry: source-leaf fidelity, strict LOD, parameters and budgets.
const Generator = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropGenerator.gd")
const G = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/geometry/BotanicalGeometry.gd")
const TreeGen = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/TreeGenerator.gd")
const Plant = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/PlantGenerator.gd")
const Fungus = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/FungusGenerator.gd")
var failures: Array = []
var records: Array = []

func _initialize() -> void:
	var generator = Generator.new()
	generator.prepare()
	var catalog: Array = JSON.parse_string(FileAccess.get_file_as_string("res://studio_sources/PredatorIsleEnvironmentGenerator/definitions/props.json"))
	var samples := ["Oak","Pine","Birch","Willow","Giant rainforest tree","Dead deciduous tree","Coconut palm","Ferns","Tree ferns","Flowering bush","Cattails","Coral-like fungi"]
	for label in samples:
		var definition: Dictionary = {}
		for entry in catalog:
			if entry.display_name == label: definition = entry; break
		if definition.is_empty(): failures.append("Missing definition: " + label); continue
		for seed_value in [731,91,884]:
			var previous := 0
			for quality in range(3):
				var dna := {"seed":seed_value,"size":1.0,"variation":.6,"detail":.7,"weathering":.15,"damage":0.0,"quality":quality,"params":{}}
				var started := Time.get_ticks_usec()
				var payload: Dictionary = generator.generate(definition,dna)
				var result: Dictionary = generator.build_result(definition,dna,payload)
				var elapsed := (Time.get_ticks_usec()-started)/1000.0
				if result.has("error"): failures.append(label + ": " + str(result.error)); continue
				var triangles: int = result.triangles
				if triangles <= previous: failures.append(label + ": LOD not strictly lower " + str(quality))
				previous = triangles
				var budget: int = [8000,16000,32000][quality] if definition.generator_family == "tree" else [8000,12000,20000][quality]
				if triangles > budget: failures.append(label + ": assembled triangle budget " + str(triangles) + "/" + str(budget))
				if elapsed > 1000: failures.append(label + ": fresh pipeline exceeded one second on test host")
				records.append({"name":label,"seed":seed_value,"quality":quality,"triangles":triangles,"vertices":result.vertices,"surfaces":result.surfaces,"fresh_pipeline_ms":elapsed,"bounds":str(result.bounds)})
				result.node.free()
	_test_perimeters(generator)
	_test_custom_override()
	_test_bad_params(generator)
	_test_ui_limits(generator,catalog)
	var report := {"passed":failures.is_empty(),"failures":failures,"records":records,"scope":"108 assembled representatives + 9 UI-maximum controls; strict LOD including components, same original leaf boundaries/UVs, custom asset bypass and bounded malformed parameters. Timings only this bounded cloud CPU, not an average PC guarantee."}
	FileAccess.open("res://studio_sources/PredatorIsleEnvironmentGenerator/reports/botanical_budget_tests.json",FileAccess.WRITE).store_string(JSON.stringify(report,"\t"))
	print("BOTANICAL_BUDGET_TESTS ",JSON.stringify(report))
	quit(0 if failures.is_empty() else 1)

func _test_perimeters(generator) -> void:
	for id in ["leaf_lobed","leaf_ovate","leaf_lance","petal"]:
		var path: String = "res://studio_sources/PredatorIsleEnvironmentGenerator/assets/hybrid_components/"+str(id)+".obj"
		var template: Dictionary = G._leaf_perimeter_template(path)
		var companion: String = path + ".txt"
		if not FileAccess.file_exists(companion) or FileAccess.get_sha256(path)!=FileAccess.get_sha256(companion):
			failures.append(id+": exported source companion must be byte-identical")
		elif hash(var_to_bytes(template)) != hash(var_to_bytes(G._leaf_perimeter_template(companion))):
			failures.append(id+": exported source companion template mismatch")
		var source := PackedVector3Array()
		var uvs := PackedVector2Array()
		for line in FileAccess.get_file_as_string(path).split("\n"):
			var f := line.split(" ",false)
			if f.is_empty(): continue
			if f[0] == "v": source.append(Vector3(float(f[1]),float(f[2]),float(f[3])))
			if f[0] == "vt": uvs.append(Vector2(float(f[1]),1.0-float(f[2])))
		var j := 0
		for i in source.size():
			if i%3 == 1: continue
			if template.vertices[j] != source[i] or template.uvs[j] != uvs[i]: failures.append(id+": perimeter/UV changed")
			if not (template.normals[j] as Vector3).is_normalized(): failures.append(id+": normal not normalized")
			j += 1
		if template.indices.size()/3 != (source.size()/3-1)*2: failures.append(id+": expected half-triangle surface")
		var resolved: Dictionary = generator.assets.instantiate_path(path)
		if resolved.has("error"): failures.append(id+": cannot compare imported source"); continue
		var meshes: Array = []
		generator._collect_mesh_arrays(resolved.node,Transform3D.IDENTITY,meshes)
		for i in template.vertices.size():
			var matched := false
			for mesh in meshes:
				var arrays: Array = mesh.arrays
				for k in arrays[Mesh.ARRAY_VERTEX].size():
					if (arrays[Mesh.ARRAY_VERTEX][k] as Vector3).distance_to(template.vertices[i])>.0001: continue
					if (arrays[Mesh.ARRAY_TEX_UV][k] as Vector2).distance_to(template.uvs[i])>.0001: continue
					if (arrays[Mesh.ARRAY_NORMAL][k] as Vector3).dot(template.normals[i])>.995: matched = true; break
			if not matched: failures.append(id+": source-import normal/UV mismatch at "+str(i))
		resolved.node.free()

func _test_custom_override() -> void:
	var path := "user://environment_prop_studio_asset_assignments.json"
	var existed := FileAccess.file_exists(path)
	var backup := FileAccess.get_file_as_string(path) if existed else ""
	var instances: Array = []
	G.component(instances,"leaf_lobed",Vector3.ZERO,Vector3.UP,Vector3.ONE,0,G.foliage_material({}))
	FileAccess.open(path,FileAccess.WRITE).store_string(JSON.stringify({"component_assignments":{"leaf_lobed":"res://studio_sources/PredatorIsleEnvironmentGenerator/assets/hybrid_components/leaf_fan.obj"}}))
	var result: Dictionary = G.compact_foliage(instances)
	if result.components.size()!=1 or not result.parts.is_empty() or result.retained_instances!=1: failures.append("Custom leaf assignment was not preserved")
	if existed: FileAccess.open(path,FileAccess.WRITE).store_string(backup)
	else: DirAccess.remove_absolute(ProjectSettings.globalize_path(path))

func _test_bad_params(generator) -> void:
	var hostile := {"height":-10000,"trunk_radius":NAN,"branch_count":1000000000,"branch_angle_degrees":INF,"canopy_density":1000000000,"leaf_density":INF,"leaf_size":-100,"canopy_dimensions":[NAN,-100,"invalid"],"blade_count":1000000000,"blade_width":NAN,"count":1000000000,"cap_width":INF,"density":1000000000}
	for sample in [[TreeGen,"Oak"],[Plant,"Flowering bush"],[Fungus,"Coral-like fungi"]]:
		for q in range(3):
			var dna := {"seed":731,"quality":q,"params":hostile}
			var definition := {"display_name":sample[1],"generation_parameters":{}}
			var first: Dictionary = sample[0].generate(definition,dna)
			var second: Dictionary = sample[0].generate(definition,dna)
			if hash(var_to_bytes(first)) != hash(var_to_bytes(second)): failures.append(str(sample[1])+": invalid parameters nondeterministic")
			var valid: Dictionary = generator.validate_payload(first)
			if valid.has("error"): failures.append(str(sample[1])+": invalid parameters "+str(valid.error))
			if int(valid.get("triangles",0))>45000: failures.append(str(sample[1])+": invalid parameters exceed bounded mesh budget")


func _test_ui_limits(generator, catalog: Array) -> void:
	var samples := {
		"Oak":{"height":40,"branch_count":22,"canopy_density":1,"leaf_density":1,"leaf_size":2,"root_density":14,"age":1},
		"Flowering bush":{"height":10,"density":2,"leaf_size":2,"branch_count":28},
		"Coral-like fungi":{"count":24}}
	for label in samples:
		var definition: Dictionary = {}
		for entry in catalog:
			if entry.display_name == label: definition = entry; break
		var previous := 0
		for quality in range(3):
			var dna := {"seed":731,"quality":quality,"detail":1.0,"params":samples[label]}
			var payload: Dictionary = generator.generate(definition,dna)
			var result: Dictionary = generator.build_result(definition,dna,payload)
			if result.has("error"): failures.append(str(label)+": UI limits "+str(result.error)); continue
			var triangles: int = result.triangles
			var budget: int = [8000,16000,32000][quality] if label=="Oak" else [8000,12000,20000][quality]
			if triangles > budget: failures.append(str(label)+": UI limits exceed budget "+str(triangles)+"/"+str(budget))
			if triangles <= previous: failures.append(str(label)+": UI limits LOD not strict")
			previous = triangles
			records.append({"name":label,"quality":quality,"parameters":"maximum supported UI controls","triangles":triangles,"bounds":str(result.bounds)})
			result.node.free()
