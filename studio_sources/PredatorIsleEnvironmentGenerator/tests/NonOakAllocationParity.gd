extends SceneTree
const PG=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropGenerator.gd")
const DNA=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropDNA.gd")
func _initialize():call_deferred("run")
func digest(value:Variant)->String:
	var h:=HashingContext.new();h.start(HashingContext.HASH_SHA256);h.update(var_to_bytes(value));return h.finish().hex_encode()
func run():
	var generator=PG.new();generator.prepare();var rows:Array=[]
	for id in ["tree_birch","tree_maple","tree_beech","tree_pine","tree_willow","tree_acacia","tree_mangrove","tree_coconut_palm"]:
		for seed_value in [731,785122]:
			for quality in 3:
				var payload=generator.generate(generator.definitions_by_id[id],DNA.normalize({"seed":seed_value,"quality":quality}))
				var parts:Array=[]
				for part in payload.parts:
					var stable:Dictionary={}
					for key in ["name","vertices","indices","normals","uvs","colors","material"]:
						if part.has(key):stable[key]=part[key]
					parts.append(digest(stable))
				rows.append({"id":id,"seed":seed_value,"quality":quality,"parts":parts,"components":digest(payload.components)})
	var destination:=OS.get_cmdline_user_args()[0]
	FileAccess.open(destination,FileAccess.WRITE).store_string(JSON.stringify({"rows":rows,"tree_sha":FileAccess.get_sha256("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/TreeGenerator.gd"),"skin_sha":FileAccess.get_sha256("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/geometry/WoodyJunctionGeometry.gd")},"\t"))
	quit()
