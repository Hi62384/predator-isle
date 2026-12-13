extends SceneTree
const Rock = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/RockGenerator.gd")
const Ore = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/OreNodeGenerator.gd")
const Crystal = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/CrystalGenerator.gd")
const Generator = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropGenerator.gd")
const Exporter = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropExporter.gd")
var failures: Array = []
func _initialize() -> void: call_deferred("run")
func run() -> void:
	var catalog: Dictionary = {}
	for d in JSON.parse_string(FileAccess.get_file_as_string("res://studio_sources/PredatorIsleEnvironmentGenerator/definitions/props.json")): catalog[d.prop_id] = d
	var generator := Generator.new()
	var records: Array = []
	DirAccess.make_dir_recursive_absolute("res://studio_sources/PredatorIsleEnvironmentGenerator/reports/geology_native_followthrough")
	for entry in [[Rock,"rock_gravel_clusters"],[Rock,"rock_pebble_clusters"],[Rock,"rock_obsidian"],[Ore,"ore_titanium"],[Ore,"ore_iron"],[Ore,"ore_gold"],[Ore,"ore_silver"],[Ore,"ore_sulfur"],[Ore,"ore_quartz"],[Crystal,"crystal_crystal_clusters"]]:
		var dna := {"seed":785122,"size":1.0,"quality":1,"variation":0.55,"detail":0.65,"weathering":0.15,"material_variation":0.25,"params":{}}
		var out: Dictionary = entry[0].generate(catalog[entry[1]],dna)
		var result := generator.build_result(catalog[entry[1]],dna,out)
		var record := {"prop_id":entry[1],"triangles":result.triangles,"parts":out.parts.size(),"metadata":out.metadata}
		if entry[1] in ["rock_gravel_clusters","rock_pebble_clusters"]:
			if out.metadata.block_count < 18: failures.append("Too few scatter stones: "+entry[1])
			if result.triangles>3000: failures.append("Medium gravel/pebble exceeds3000tri")
			var low:=Vector3.INF
			var high:=-Vector3.INF
			for part in out.parts:
				for point in part.vertices:
					low=low.min(point)
					high=high.max(point)
			if absf(low.y)>0.00001 or high.y>0.09: failures.append("Scatter is ungrounded or boulder-sized")
			record["bounds"]=[str(low),str(high)]
		if entry[1]=="ore_titanium" and out.parts.size()>6: failures.append("Titanium exceeds6surfaces")
		if entry[1]=="rock_obsidian" and out.parts.size()!=1: failures.append("Obsidian has per-triangle material labels")
		if entry[1]=="crystal_crystal_clusters" and out.parts[0].material.transparent: failures.append("Default ordinary crystal still alpha-batched")
		var path: String="res://studio_sources/PredatorIsleEnvironmentGenerator/reports/geology_native_followthrough/"+entry[1]+".glb"
		record["export"]=Exporter.export_prop(result.node,path)
		result.node.free()
		records.append(record)
	for seed_value in [785122,24681,963173]:
		var previous:=-1
		for quality in range(3):
			var out:=Rock.generate(catalog.rock_gravel_clusters,{"seed":seed_value,"quality":quality,"size":1.0})
			var triangles:=0
			for part in out.parts:triangles+=part.indices.size()/3
			if triangles<=previous:failures.append("Gravel LODs not increasing: "+str(seed_value))
			previous=triangles
	var report:={"records":records,"failures":failures,"passed":failures.is_empty()}
	FileAccess.open("res://studio_sources/PredatorIsleEnvironmentGenerator/reports/geology_native_followthrough/report.json",FileAccess.WRITE).store_string(JSON.stringify(report,"\t"))
	print("NATIVE GEOLOGY REGRESSION ",records.size()," exports ",failures.size()," failures")
	for failure in failures:push_error(failure)
	quit(0 if failures.is_empty() else 1)
