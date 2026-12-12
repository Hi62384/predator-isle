extends SceneTree
const Plant=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/PlantGenerator.gd")
const Root=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/RootVineGenerator.gd")
const Generator=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropGenerator.gd")
const Exporter=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropExporter.gd")
func _initialize() -> void:
	call_deferred("run")
func run() -> void:
	var gen=Generator.new(); gen.prepare()
	var catalog: Array=JSON.parse_string(FileAccess.get_file_as_string("res://studio_sources/PredatorIsleEnvironmentGenerator/definitions/props.json"))
	var ids=["plant_prickly_pear_cactus","plant_barrel_cactus","plant_columnar_cactus","tree_banana_plant","root_vine_tree_stumps","root_vine_broken_stumps"]
	var records: Array=[]; var errors: Array=[]
	DirAccess.make_dir_recursive_absolute("res://studio_sources/PredatorIsleEnvironmentGenerator/reports/plant_stump_repair/glb")
	for id in ids:
		var d: Dictionary={}
		for candidate in catalog:
			if candidate.prop_id==id: d=candidate;break
		var dna={"seed":731,"quality":1,"size":1.0,"variation":.55,"detail":.65,"weathering":.15,"damage":0.0,"params":{}}
		var before=Time.get_ticks_usec()
		var payload: Dictionary=Root.generate(d,dna) if str(id).begins_with("root_") else Plant.generate(d,dna)
		var generated_ms=(Time.get_ticks_usec()-before)/1000.0
		var lowest=INF; var triangles=0
		for p in payload.parts:
			triangles+=p.indices.size()/3
			for v in p.vertices:
				lowest=minf(lowest,v.y)
				if not v.is_finite():errors.append(id+":nonfinite")
		var result: Dictionary=gen.build_result(d,dna,payload)
		if result.has("error"):errors.append(id+":"+str(result.error));continue
		var path="res://studio_sources/PredatorIsleEnvironmentGenerator/reports/plant_stump_repair/glb/"+id+".glb"
		var exported: Dictionary=Exporter.export_prop(result.node,path)
		if exported.has("error"):errors.append(id+":"+str(exported.error))
		records.append({"id":id,"dna":dna,"generation_ms":generated_ms,"triangles":triangles,"ground_min_y":lowest,"metadata":payload.metadata,"path":path,"export":exported})
		result.node.free()
	var f=FileAccess.open("res://studio_sources/PredatorIsleEnvironmentGenerator/reports/plant_stump_repair/probe.json",FileAccess.WRITE);f.store_string(JSON.stringify({"records":records,"errors":errors},"\t"))
	print("PLANT_STUMP_REPAIR ",records.size()," ERRORS ",JSON.stringify(errors))
	quit(0 if errors.is_empty() else 1)
