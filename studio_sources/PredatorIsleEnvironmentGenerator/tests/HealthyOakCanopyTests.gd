extends SceneTree
const Core=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropGenerator.gd")
func _initialize():
	var core=Core.new();core.prepare();var errors=[];var rows=[]
	var d=core.definitions_by_id["tree_oak"]
	for seed in [0,5,6]:
		for q in 3:
			var dna={"seed":seed,"quality":q,"params":{}}
			var payload=core.generate(d,dna);var result=core.build_result(d,dna,payload)
			var m=payload.metadata
			if seed!=5 and int(m.healthy_crown_infill_sprays)<=0:errors.append("missing healthy infill %s/%s"%[seed,q])
			if seed==5 and int(m.healthy_crown_infill_sprays)!=0:errors.append("young modified")
			if result.metadata.performance_budget.triangles_over_target:errors.append("budget %s/%s"%[seed,q])
			rows.append({"seed":seed,"quality":q,"triangles":result.triangles,"infill":m.healthy_crown_infill_sprays})
			result.node.free()
	for params in [{"canopy_density":0.0},{"terminal_sprays":false},{"alive":false}]:
		var payload=core.generate(d,{"seed":6,"quality":1,"params":params})
		if int(payload.metadata.healthy_crown_infill_sprays)!=0:errors.append("infill bypassed explicit control "+str(params))
	FileAccess.open("res://studio_sources/PredatorIsleEnvironmentGenerator/reports/tree_rebuild/healthy_oak_canopy_tests.json",FileAccess.WRITE).store_string(JSON.stringify({"rows":rows,"errors":errors},"\t"))
	print("HEALTHY_OAK_CANOPY 12 cases ",errors)
	quit(0 if errors.is_empty() else 1)
