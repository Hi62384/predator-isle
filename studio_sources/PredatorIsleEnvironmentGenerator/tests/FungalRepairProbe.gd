extends SceneTree
const Core=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropGenerator.gd")
const Exporter=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropExporter.gd")
func _initialize() -> void:
	var core:=Core.new();core.prepare()
	var records:Array=[];var failures:Array=[]
	var ids:Array=["fungus_puffballs","fungus_coral_like_fungi","fungus_mycelium_threads","fungus_mushroom_clusters","insect_egg_clusters","insect_cocoon_clusters","alien_alien_biomass_masses"]
	DirAccess.make_dir_recursive_absolute("res://studio_sources/PredatorIsleEnvironmentGenerator/reports/fungal_repair096")
	for id:String in ids:
		assert(core.definitions_by_id.has(id),id)
		for q in [0,1,2]:
			var dna:Dictionary={"seed":785122,"quality":q,"size":1.0,"detail":.65,"variation":.55,"damage":0.0,"weathering":.15,"material_variation":.25,"params":{}}
			var definition:Dictionary=core.definitions_by_id[id]
			var payload:Dictionary=core.generate(definition,dna)
			var result:Dictionary=core.build_result(definition,dna,payload)
			if result.has("error"):failures.append({"id":id,"quality":q,"error":result.error});continue
			var record:Dictionary={"id":id,"quality":q,"triangles":result.triangles,"surfaces":result.surfaces,"generation_ms":result.generation_ms}
			if q==1:
				var path:="res://studio_sources/PredatorIsleEnvironmentGenerator/reports/fungal_repair096/"+id+".glb"
				var exported:Dictionary=Exporter.export_prop(result.node,path)
				if exported.has("error"):failures.append(exported.error)
				record["path"]=path;record["sha256"]=FileAccess.get_sha256(path)
			result.node.free();records.append(record)
	var sources:Dictionary={}
	for path:String in ["scripts/generators/FungusGenerator.gd","scripts/generators/AlienGrowthGenerator.gd","scripts/generators/InsectNestGenerator.gd","scripts/geometry/OrganicGeometry.gd","scripts/materials/MaterialLibrary.gd","scripts/geometry/TreeVariantDetails.gd"]:sources[path]=FileAccess.get_sha256("res://studio_sources/PredatorIsleEnvironmentGenerator/"+path)
	var f:=FileAccess.open("res://studio_sources/PredatorIsleEnvironmentGenerator/reports/fungal_repair096/probe.json",FileAccess.WRITE)
	f.store_string(JSON.stringify({"passed":failures.is_empty(),"failures":failures,"records":records,"source_sha256":sources},"\t"))
	print("FUNGAL_REPAIR_PROBE ",JSON.stringify(failures));quit(0 if failures.is_empty() else 1)
