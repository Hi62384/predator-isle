extends SceneTree
const Generator = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropGenerator.gd")

func _initialize() -> void:
	var gen = Generator.new()
	gen.prepare()
	var catalog: Array = JSON.parse_string(FileAccess.get_file_as_string("res://studio_sources/PredatorIsleEnvironmentGenerator/definitions/props.json"))
	var records: Array = []
	var failures: Array = []
	for label in ["Oak","Pine","Ferns"]:
		var definition: Dictionary = {}
		for item in catalog:
			if item.display_name == label: definition = item; break
		var prior := 0
		for quality in range(3):
			var dna := {"seed":731,"size":1.0,"variation":.6,"detail":.7,"weathering":.15,"quality":quality,"params":{}}
			var start := Time.get_ticks_usec()
			var result: Dictionary = gen.build_result(definition,dna,gen.generate(definition,dna))
			if result.has("error"): failures.append(str(label)+": "+str(result.error)); continue
			var triangles: int = result.triangles
			if triangles<prior: failures.append(str(label)+": non-monotonic LOD")
			if label == "Ferns" and triangles>int([1000,4000,40000][quality]): failures.append("Fern assembled LOD exceeds budget "+str(quality))
			if label == "Oak" and triangles>int([20000,45000,90000][quality]): failures.append("Oak assembled LOD exceeds budget "+str(quality))
			records.append({"name":label,"quality":quality,"triangles_including_components":triangles,"vertices":result.vertices,"total_build_ms":float(Time.get_ticks_usec()-start)/1000.0})
			prior = triangles
			result.node.free()
	var report := {"passed":failures.is_empty(),"failures":failures,"records":records,"note":"Production assembled mesh counts include imported authored component geometry."}
	var file := FileAccess.open("res://studio_sources/PredatorIsleEnvironmentGenerator/reports/botanical_lod.json",FileAccess.WRITE)
	file.store_string(JSON.stringify(report,"\t"))
	print("BOTANICAL_LOD ",JSON.stringify(report))
	quit(0 if failures.is_empty() else 1)
