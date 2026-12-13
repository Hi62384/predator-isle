extends SceneTree
## Run by the app lead only: godot --headless --path . --script tests/BotanicalTests.gd
const GENERATORS = {
	"tree":preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/TreeGenerator.gd"),
	"plant":preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/PlantGenerator.gd"),
	"fungus":preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/FungusGenerator.gd"),
	"root_vine":preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/RootVineGenerator.gd"),
	"debris":preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/DebrisGenerator.gd")
}
var failures: Array = []
var records: Array = []

func _initialize() -> void:
	var examples := {
		"tree":["Oak","Pine","Coconut palm","Fan palm","Baobab","Acacia","Willow","Mangrove","Bamboo","Dead deciduous tree","Uprooted tree"],
		"plant":["Short grass","Cattails","Berry bush","Daisy","Poppy","Giant ferns","Monstera-like plants","Agave","Columnar cactus","Prickly pear cactus","Water lilies","Kelp","Moss"],
		"fungus":["Giant mushroom trees","Wide-capped mushrooms","Hollow mushroom stalks","Mushroom clusters","Shelf fungi","Puffballs","Coral-like fungi","Mycelium threads","Hanging fungal strands","Club fungi","Bioluminescent fungal variants"],
		"root_vine":["Fallen logs","Hollow logs","Split logs","Broken stumps","Uprooted root balls","Root bridges","Root curtains","Hanging vines","Ivy growth"],
		"debris":["Fallen leaves","Bark chips","Small twigs","Seeds","Seed pods","Fallen petals","Loose moss clumps","Fallen palm fronds"]
	}
	for family in examples:
		for label in examples[family]:
			var definition := {"display_name":label,"prop_id":str(label).to_snake_case(),"generator_family":family,"generation_parameters":{}}
			var dna := {"seed":731,"size":1.0,"variation":.5,"detail":.5,"weathering":.3,"damage":0.0,"quality":1,"params":{}}
			var start := Time.get_ticks_usec()
			var a: Dictionary = GENERATORS[family].generate(definition,dna)
			var elapsed := (Time.get_ticks_usec()-start)/1000.0
			var b: Dictionary = GENERATORS[family].generate(definition,dna)
			if hash(var_to_bytes(a)) != hash(var_to_bytes(b)): failures.append(str(label)+": determinism")
			dna.seed = 912
			var c: Dictionary = GENERATORS[family].generate(definition,dna)
			if hash(var_to_bytes(a)) == hash(var_to_bytes(c)): failures.append(str(label)+": no seed variation")
			_validate(str(label),a)
			dna.seed = 731
			dna.quality = 0
			var low: Dictionary = GENERATORS[family].generate(definition,dna)
			dna.quality = 2
			var high: Dictionary = GENERATORS[family].generate(definition,dna)
			_validate(str(label)+" high",high)
			if _triangles(high)<_triangles(low): failures.append(str(label)+": high LOD below low")
			if _triangles(high)>100000: failures.append(str(label)+": high geometry budget exceeded")
			records.append({"name":label,"family":family,"milliseconds":elapsed,"triangles_low":_triangles(low),"triangles_medium":_triangles(a),"triangles_high":_triangles(high),"components_medium":a.components.size(),"components_high":high.components.size()})
	var report := {"passed":failures.is_empty(),"representatives":records.size(),"failures":failures,"records":records,"note":"CPU geometry only. Does not replace rendered visual review or core hybrid-import/export tests."}
	var file := FileAccess.open("res://studio_sources/PredatorIsleEnvironmentGenerator/reports/botanical_tests.json",FileAccess.WRITE)
	if file: file.store_string(JSON.stringify(report,"\t"))
	print("BOTANICAL_TESTS ",JSON.stringify(report))
	quit(0 if failures.is_empty() else 1)

func _triangles(result: Dictionary) -> int:
	var n := 0
	for part in result.parts: n += part.indices.size()/3
	return n

func _validate(label: String, result: Dictionary) -> void:
	if result.parts.is_empty() and result.components.is_empty(): failures.append(label+": empty")
	for part in result.parts:
		var vertices: PackedVector3Array = part.vertices
		var normals: PackedVector3Array = part.normals
		var uvs: PackedVector2Array = part.uvs
		var indices: PackedInt32Array = part.indices
		if vertices.size()!=normals.size() or vertices.size()!=uvs.size(): failures.append(label+": attribute lengths")
		if not part.has("material"): failures.append(label+": missing material")
		for i in vertices.size():
			if not vertices[i].is_finite() or not normals[i].is_finite() or not uvs[i].is_finite(): failures.append(label+": non-finite"); break
			if normals[i].length()<.95 or normals[i].length()>1.05: failures.append(label+": non-unit normal"); break
		for i in indices:
			if i<0 or i>=vertices.size(): failures.append(label+": invalid index"); break
		for i in range(0,indices.size(),3):
			var a: int = indices[i]
			var b: int = indices[i+1]
			var c: int = indices[i+2]
			var cross := (vertices[b]-vertices[a]).cross(vertices[c]-vertices[a])
			if cross.length_squared()<0.000000000001: failures.append(label+": degenerate triangle"); break
			if cross.dot(normals[a]+normals[b]+normals[c])>0.000001: failures.append(label+": incorrect winding"); break
	for component in result.components:
		if not (component.transform as Transform3D).is_finite(): failures.append(label+": nonfinite component")
		if not FileAccess.file_exists("res://studio_sources/PredatorIsleEnvironmentGenerator/assets/hybrid_components/"+str(component.component_id)+".obj"): failures.append(label+": missing component "+str(component.component_id))
