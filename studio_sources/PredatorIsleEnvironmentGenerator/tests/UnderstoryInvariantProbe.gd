extends SceneTree
const Plant=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/PlantGenerator.gd")
func _initialize() -> void:
	call_deferred("run")
func run() -> void:
	var catalog:Array=JSON.parse_string(FileAccess.get_file_as_string("res://studio_sources/PredatorIsleEnvironmentGenerator/definitions/props.json"))
	var ids=["plant_short_grass","plant_tall_grass","plant_moss","plant_berry_bush","plant_agave","plant_monstera_like_plants"]
	var records:Array=[];var errors:Array=[]
	for definition in catalog:
		if not definition.prop_id in ids:continue
		for q in 3:
			for seed in [22,731,785122]:
				var dna={"seed":seed,"quality":q,"size":1.0,"variation":.55,"detail":.65,"weathering":.15,"damage":0.0,"params":{}}
				var before=Time.get_ticks_usec();var payload:Dictionary=Plant.generate(definition,dna)
				var ms:float=(Time.get_ticks_usec()-before)/1000.0;var tris:int=0;var minimum:float=INF
				for part in payload.parts:
					tris+=part.indices.size()/3
					for v in part.vertices:
						if not v.is_finite():errors.append(str(definition.prop_id)+":nonfinite")
						minimum=minf(minimum,v.y)
					for n in part.normals:
						if not n.is_finite() or n.length_squared()<.5:errors.append(str(definition.prop_id)+":bad_normal")
				if q==1 and tris>4000:errors.append(str(definition.prop_id)+":medium_budget")
				if ms>1000:errors.append(str(definition.prop_id)+":slow")
				if absf(minimum)>.0001:errors.append(str(definition.prop_id)+":placement")
				records.append({"id":definition.prop_id,"seed":seed,"quality":q,"triangles":tris,"milliseconds":ms,"ground_min_y":minimum})
	var f=FileAccess.open("res://studio_sources/PredatorIsleEnvironmentGenerator/reports/understory096/invariants.json",FileAccess.WRITE);f.store_string(JSON.stringify({"records":records,"errors":errors},"\t"))
	print("UNDERSTORY_INVARIANTS ",records.size()," ERRORS ",errors.size())
	quit(0 if errors.is_empty() else 1)
