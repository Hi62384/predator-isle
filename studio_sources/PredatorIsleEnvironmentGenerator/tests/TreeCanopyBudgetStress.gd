extends SceneTree
const Generator=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropGenerator.gd")
const DNA=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropDNA.gd")
func _initialize():call_deferred("run")
func run():
	var generator=Generator.new();generator.prepare()
	var rows:Array=[];var errors:Array=[]
	var source_hashes:Dictionary={}
	for path in ["scripts/generators/TreeGenerator.gd","scripts/geometry/TreeSpeciesProfiles.gd","scripts/geometry/WoodyJunctionGeometry.gd","scripts/geometry/BotanicalGeometry.gd","scripts/geometry/PalmFrondGeometry.gd"]:
		source_hashes[path]=FileAccess.get_sha256("res://studio_sources/PredatorIsleEnvironmentGenerator/"+path)
	for id in ["tree_oak","tree_maple","tree_birch","tree_beech","tree_pine","tree_willow","tree_acacia","tree_mangrove"]:
		for quality in 3:
			var definition=generator.definitions_by_id[id]
			var dna=DNA.normalize({"seed":22,"quality":quality,"params":{"canopy_density":2.0,"leaf_density":2.0}})
			var payload=generator.generate(definition,dna)
			var result=generator.build_result(definition,dna,payload)
			if result.has("error"):errors.append({"id":id,"quality":quality,"error":result.error});continue
			var budget=result.metadata.performance_budget
			var row={"id":id,"quality":quality,"triangles":result.triangles,"budget":budget}
			rows.append(row)
			if budget.triangles_over_target:errors.append(row)
			result.node.free()
	FileAccess.open("res://studio_sources/PredatorIsleEnvironmentGenerator/reports/tree_canopy_budget_stress.json",FileAccess.WRITE).store_string(JSON.stringify({"passed":errors.is_empty(),"source_hashes":source_hashes,"rows":rows,"errors":errors},"\t"))
	print("CANOPY_BUDGET_STRESS ",rows.size()," cases ",errors.size()," failures")
	quit(0 if errors.is_empty() else 1)
