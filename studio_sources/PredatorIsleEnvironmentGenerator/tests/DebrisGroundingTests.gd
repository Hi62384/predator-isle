extends SceneTree
const G=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/DebrisGenerator.gd")
func _initialize():
	var catalog=JSON.parse_string(FileAccess.get_file_as_string("res://studio_sources/PredatorIsleEnvironmentGenerator/definitions/props.json"));var count=0
	for definition in catalog:
		if not definition.prop_id in ["debris_acorns","debris_seeds","debris_seed_pods","debris_bark_chips","debris_small_twigs","debris_fallen_leaves","debris_fallen_petals"]:continue
		for seed_value in [0,6,731]:
			for q in 3:
				var result=G.generate(definition,{"seed":seed_value,"quality":q,"size":1,"params":{}})
				var minimum:=INF
				for part in result.parts:
					for vertex in part.vertices:minimum=minf(minimum,vertex.y)
				if minimum<INF:assert(absf(minimum)<.000001,"Procedural debris must contact ground without penetration")
				for instance in result.components:
					minimum=INF
					for v in G._component_vertices(instance.component_id):minimum=minf(minimum,(instance.transform*v).y)
					assert(absf(minimum)<.000001,"Each leaf/petal must contact ground")
				assert(result.metadata.individually_grounded_items==result.metadata.scatter_count)
				count+=1
	print("DEBRIS_GROUNDING_PASSED ",count," actual procedural-piece and component positions")
	quit()
