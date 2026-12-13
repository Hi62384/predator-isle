extends SceneTree
const Rock = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/RockGenerator.gd")
const Ore = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/OreNodeGenerator.gd")
const DNA = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropDNA.gd")
const Budgets = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/performance/PerformanceBudgets.gd")
func _initialize(): call_deferred("run")
func run():
	var catalog: Dictionary = {}
	for d in JSON.parse_string(FileAccess.get_file_as_string("res://studio_sources/PredatorIsleEnvironmentGenerator/definitions/props.json")): catalog[d.prop_id]=d
	var curated: Dictionary=JSON.parse_string(FileAccess.get_file_as_string("res://studio_sources/PredatorIsleEnvironmentGenerator/definitions/curated_catalog.json"))
	var ids: Array=[]
	for base in curated.base_ids:
		for id in curated.variants.get(base,[base]):
			if catalog[id].generator_family in ["rock","ore"]: ids.append(id)
	var quick := "--quick" in OS.get_cmdline_user_args()
	if quick: ids=["rock_granite","rock_sandstone","rock_basalt","ore_tin","ore_copper","ore_titanium"]
	var seeds: Array = [731,785122] if quick else [0,731,785122,24681,963173]
	var rows: Array=[]
	var failures: Array=[]
	for id in ids:
		var definition: Dictionary=catalog[id]
		for seed_value in seeds:
			for quality in range(3):
				var dna:=DNA.normalize({"seed":seed_value,"quality":quality})
				var start:=Time.get_ticks_usec()
				var output: Dictionary=(Rock if definition.generator_family=="rock" else Ore).generate(definition,dna)
				var ms:=(Time.get_ticks_usec()-start)/1000.0
				var triangles:=0
				var min_y:=INF
				for part in output.parts:
					triangles+=part.indices.size()/3
					for i in part.vertices.size():
						min_y=minf(min_y,part.vertices[i].y)
						if not part.vertices[i].is_finite() or not part.normals[i].is_finite() or not part.uvs[i].is_finite(): failures.append([id,seed_value,quality,"nonfinite"])
				var budget:=Budgets.assess(definition,dna,triangles,output.parts.size())
				if budget.triangles_over_target or budget.surfaces_over_target: failures.append([id,seed_value,quality,triangles,budget])
				if absf(min_y)>.001: failures.append([id,seed_value,quality,"ungrounded",min_y])
				rows.append({"prop_id":id,"seed":seed_value,"quality":quality,"triangles":triangles,"parts":output.parts.size(),"budget":budget.triangle_target,"generation_ms":ms,"min_y":min_y})
		print("GEOLOGY097 ",id)
	var report:={"records":rows,"failures":failures,"passed":failures.is_empty(),"scope":"All retained rock/ore IDs at five seeds and all LODs; visual acceptance separate"}
	FileAccess.open("res://studio_sources/PredatorIsleEnvironmentGenerator/reports/geology_realism097/" + ("budgets_quick.json" if quick else "budgets.json"),FileAccess.WRITE).store_string(JSON.stringify(report,"\t"))
	print("GEOLOGY097 ",rows.size()," cases ",failures.size()," failures")
	quit(0 if failures.is_empty() else 1)
