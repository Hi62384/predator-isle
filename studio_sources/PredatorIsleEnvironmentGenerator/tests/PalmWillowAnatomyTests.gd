extends SceneTree
const Core=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropGenerator.gd")
func _initialize():
	var core=Core.new();core.prepare();var errors=[];var records=[]
	for id in ["tree_coconut_palm","tree_willow"]:
		for seed in [0,5,6]:
			for quality in 3:
				var dna={"seed":seed,"quality":quality,"params":{}}
				var d=core.definitions_by_id[id];var payload=core.generate(d,dna);var result=core.build_result(d,dna,payload)
				if result.has("error"):errors.append(result.error);continue
				if result.metadata.performance_budget.triangles_over_target:errors.append("budget %s/%s/%s"%[id,seed,quality])
				if id=="tree_coconut_palm":
					var anatomy=payload.metadata.palm_anatomy
					if anatomy.maximum_frond_length_m>5.3 or anatomy.frond_width_ratio>.33:errors.append("palm proportions")
					if anatomy.leaflet_roots!="exact parametric rachis positions":errors.append("unattached leaflets")
				for part in payload.parts:
					for normal in part.normals:
						if not normal.is_finite() or absf(normal.length()-1)>.001:errors.append("invalid normal");break
				records.append({"id":id,"seed":seed,"quality":quality,"triangles":result.triangles})
				result.node.free()
	FileAccess.open("res://studio_sources/PredatorIsleEnvironmentGenerator/reports/tree_rebuild/palm_willow_anatomy_tests.json",FileAccess.WRITE).store_string(JSON.stringify({"records":records,"errors":errors},"\t"))
	print("PALM_WILLOW_ANATOMY 18 cases ",errors)
	quit(0 if errors.is_empty() else 1)
