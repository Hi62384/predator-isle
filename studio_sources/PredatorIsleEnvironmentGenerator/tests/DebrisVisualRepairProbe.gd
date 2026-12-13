extends SceneTree
const Generator=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropGenerator.gd")
const Debris=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/DebrisGenerator.gd")
const Exporter=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropExporter.gd")
func _initialize():call_deferred("run")
func run():
	var records:Array=[]
	var generator=Generator.new()
	DirAccess.make_dir_recursive_absolute("res://studio_sources/PredatorIsleEnvironmentGenerator/reports/debris096")
	for definition in JSON.parse_string(FileAccess.get_file_as_string("res://studio_sources/PredatorIsleEnvironmentGenerator/definitions/props.json")):
		if not definition.prop_id in ["debris_acorns","debris_bark_chips","debris_fallen_leaves","debris_fallen_petals"]:continue
		for q in 3:
			var dna={"seed":785122,"quality":q,"size":1.0,"params":{}}
			var raw=Debris.generate(definition,dna)
			var result=generator.build_result(definition,dna,raw)
			var record={"id":definition.prop_id,"quality":q,"triangles":result.triangles,"parts":raw.parts.size(),"metadata":raw.metadata}
			if q==1:record["export"]=Exporter.export_prop(result.node,"res://studio_sources/PredatorIsleEnvironmentGenerator/reports/debris096/"+definition.prop_id+".glb")
			records.append(record)
			result.node.free()
	FileAccess.open("res://studio_sources/PredatorIsleEnvironmentGenerator/reports/debris096/report.json",FileAccess.WRITE).store_string(JSON.stringify(records,"\t"))
	print("DEBRIS_VISUAL_PROBE ",JSON.stringify(records))
	quit()
