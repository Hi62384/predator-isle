extends SceneTree
const Generator=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropGenerator.gd")
const DNA=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropDNA.gd")
func _initialize():call_deferred("run")
func run():
	var generator=Generator.new();generator.prepare()
	var rows:Array=[]
	for id in ["tree_oak","tree_birch","tree_maple","tree_beech"]:
		var seeds:Array=[0,5,6,731,785122] if id=="tree_oak" else [731,785122]
		for seed_value in seeds:
			for quality in 3:
				var definition=generator.definitions_by_id[id]
				var dna=DNA.normalize({"seed":seed_value,"quality":quality})
				var payload=generator.generate(definition,dna)
				var parts:Array=[];var wood:int=0;var leaves:int=0;var other:int=0
				for part in payload.parts:
					var n:String=str(part.name);var count:int=part.indices.size()/3
					parts.append({"name":n,"triangles":count})
					if n=="trunk_and_branches" or n=="root_buttresses" or n=="leaf_petioles":wood+=count
					elif "foliage" in n:leaves+=count
					else:other+=count
				var result=generator.build_result(definition,dna,payload)
				rows.append({"id":id,"seed":seed_value,"quality":quality,"wood":wood,"foliage":leaves,"other":other,"actual_triangles":result.triangles,"parts":parts,"metadata":payload.metadata})
				result.node.free()
	var out={"rows":rows,"source_hash":FileAccess.get_sha256("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/TreeGenerator.gd"),"woody_hash":FileAccess.get_sha256("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/geometry/WoodyJunctionGeometry.gd")}
	FileAccess.open("res://studio_sources/PredatorIsleEnvironmentGenerator/reports/oak_taper097/current_allocation.json",FileAccess.WRITE).store_string(JSON.stringify(out,"\t"))
	print("ALLOCATION_AUDIT ",rows.size())
	quit()
