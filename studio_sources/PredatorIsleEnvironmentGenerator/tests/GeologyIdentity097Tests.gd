extends SceneTree
const Ore=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/OreNodeGenerator.gd")
const DNA=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropDNA.gd")
func _initialize():call_deferred("run")
func run():
	var records:Array=[]
	var failures:Array=[]
	var defs:Dictionary={}
	for d in JSON.parse_string(FileAccess.get_file_as_string("res://studio_sources/PredatorIsleEnvironmentGenerator/definitions/props.json")):defs[d.prop_id]=d
	for mineral in ["gold","silver","tin","lead","zinc","tungsten","nickel","titanium","copper","iron","uranium"]:
		var id="ore_"+mineral
		if not defs.has(id):failures.append([id,"missing"]);continue
		for seed_value in [731,785122]:
			var out=Ore.generate(defs[id],DNA.normalize({"seed":seed_value,"quality":1}))
			var seam_triangles=0
			var exterior_growth=0
			var material:Dictionary={}
			for part in out.parts:
				if str(part.name).contains("seam"):
					seam_triangles+=part.indices.size()/3;material=part.material
				if str(part.name).begins_with("Primary mineral"):exterior_growth+=part.indices.size()/3
			if seam_triangles==0:failures.append([id,seed_value,"missing embedded identity"])
			if exterior_growth!=0:failures.append([id,seed_value,"external metal growth restored"])
			if mineral=="gold" and (material.get("color",Color.WHITE)!=Color("c9a84d") or material.get("metallic",0)<0.5):failures.append([id,"gold identity material"])
			records.append({"id":id,"seed":seed_value,"seam_triangles":seam_triangles,"external_growth_triangles":exterior_growth,"material":material})
	var path="res://studio_sources/PredatorIsleEnvironmentGenerator/reports/geology_realism097/metal_identity.json"
	FileAccess.open(path,FileAccess.WRITE).store_string(JSON.stringify({"records":records,"failures":failures,"passed":failures.is_empty()},"\t"))
	print("METAL_IDENTITY ",records.size()," cases ",failures.size()," failures ",failures)
	quit(0 if failures.is_empty() else 1)
