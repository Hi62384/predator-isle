extends SceneTree
## Regression for adaptive mineral-coat refinement crossing a quality budget.
const Ore = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/OreNodeGenerator.gd")
var failures: Array[String] = []
var records: Array = []
func _initialize() -> void:
	call_deferred("run")
func run() -> void:
	for definition in JSON.parse_string(FileAccess.get_file_as_string("res://studio_sources/PredatorIsleEnvironmentGenerator/definitions/props.json")):
		if definition.generator_family != "ore" or definition.generation_parameters.get("node_shape","") != "loose_fragment": continue
		for seed_value in [24681,785122,963173]:
			var counts: Array = []
			for quality in range(3):
				var started := Time.get_ticks_usec()
				var output: Dictionary = Ore.generate(definition,{"seed":seed_value,"quality":quality,"size":1.0,"variation":0.55,"detail":0.65,"weathering":0.15,"damage":0.0})
				var elapsed := (Time.get_ticks_usec()-started)/1000.0
				var triangles := 0
				var label: String = "%s seed%d q%d" % [definition.prop_id,seed_value,quality]
				for part in output.parts:
					triangles += part.indices.size()/3
					for index in range(part.vertices.size()):
						if not part.vertices[index].is_finite() or not part.normals[index].is_finite() or not part.uvs[index].is_finite() or absf(part.normals[index].length()-1.0)>0.001:
							failures.append(label+": invalid attribute"); break
					for i in range(0,part.indices.size(),3):
						var a: int=part.indices[i]
						var b: int=part.indices[i+1]
						var c: int=part.indices[i+2]
						var face: Vector3=(part.vertices[c]-part.vertices[a]).cross(part.vertices[b]-part.vertices[a])
						if face.length_squared()<1.0e-18 or face.normalized().dot((part.normals[a]+part.normals[b]+part.normals[c]).normalized())<-0.15:
							failures.append(label+": invalid face / opposed normal"); break
				counts.append(triangles)
				if elapsed>=1000: failures.append(label+": fresh CPU generation >=1s")
				records.append({"prop_id":definition.prop_id,"seed":seed_value,"quality":quality,"triangles":triangles,"generation_ms":elapsed})
			if not (counts[0]<counts[1] and counts[1]<counts[2]): failures.append(str(definition.prop_id)+" seed "+str(seed_value)+": nonmonotonic "+str(counts))
	var report := {"scope":"Every registered loose-fragment ore at 3 qualities and 3 seeds; pure CPU generation timings excluding correctness checks","records":records,"failed":failures.size(),"failures":failures,"ore_source_sha256":FileAccess.get_sha256("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/OreNodeGenerator.gd")}
	FileAccess.open("res://studio_sources/PredatorIsleEnvironmentGenerator/reports/geology_fragment_lods.json",FileAccess.WRITE).store_string(JSON.stringify(report,"\t"))
	print("GEOLOGY FRAGMENT LODS: ",records.size()," cases; ",failures.size()," failures")
	for failure in failures: push_error(failure)
	quit(0 if failures.is_empty() else 1)
