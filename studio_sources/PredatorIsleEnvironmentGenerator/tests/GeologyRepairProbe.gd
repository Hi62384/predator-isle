extends SceneTree
const Rock = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/RockGenerator.gd")
const Ore = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/OreNodeGenerator.gd")
const Crystal = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/CrystalGenerator.gd")
const Cave = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/CaveFormationGenerator.gd")
const Generator = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropGenerator.gd")
const Exporter = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropExporter.gd")
func _initialize() -> void: call_deferred("run")
func run() -> void:
	var generator := Generator.new()
	var records: Array = []
	var hashes: Dictionary={}
	for file in ["scripts/geometry/GeometryBuilder.gd","scripts/geometry/MineralSurface.gd","scripts/generators/RockGenerator.gd","scripts/generators/OreNodeGenerator.gd","scripts/generators/CrystalGenerator.gd","scripts/generators/CaveFormationGenerator.gd","scripts/materials/MaterialLibrary.gd","assets/material_surfaces/granite_albedo.png","assets/material_surfaces/granite_normal.png","assets/material_surfaces/granite_roughness.png","assets/mineral_surfaces/quartz_albedo.png","assets/mineral_surfaces/quartz_roughness.png"]: hashes[file]=FileAccess.get_sha256("res://studio_sources/PredatorIsleEnvironmentGenerator/"+file)
	var definitions: Dictionary = {}
	for definition in JSON.parse_string(FileAccess.get_file_as_string("res://studio_sources/PredatorIsleEnvironmentGenerator/definitions/props.json")):
		definitions[definition.prop_id] = definition
	DirAccess.make_dir_recursive_absolute("res://studio_sources/PredatorIsleEnvironmentGenerator/reports/geology_repair096")
	for entry in [["rock_granite",Rock],["rock_sandstone",Rock],["rock_basalt",Rock],["rock_gravel_clusters",Rock],["ore_copper",Ore],["ore_iron",Ore],["ore_gold",Ore],["ore_coal",Ore],["crystal_crystal_clusters",Crystal],["crystal_branching_crystals",Crystal],["crystal_geodes",Crystal],["crystal_salt_crystals",Crystal],["cave_cave_curtains",Cave],["cave_stalagmites",Cave],["cave_soda_straws",Cave],["cave_helictites",Cave],["rock_granite",Rock,{"size":0.05}],["ore_copper",Ore,{"size":0.05}],["crystal_branching_crystals",Crystal,{"size":0.05,"params":{"height":100.0}}],["crystal_geodes",Crystal,{"size":100.0}],["cave_soda_straws",Cave,{"size":0.05}]]:
		var definition: Dictionary = definitions.get(entry[0],{"prop_id":entry[0],"display_name":entry[0],"generation_parameters":{}})
		for seed_value in ([4127,24681,1] if entry.size()==2 and entry[0] in ["rock_granite","ore_copper","crystal_crystal_clusters"] else [4127]):
			var dna := {"seed":seed_value,"size":1.0,"quality":1,"variation":0.6,"detail":0.65,"weathering":0.25,"damage":0.0,"params":{}}
			if entry.size()>2: dna.merge(entry[2],true)
			var fixture: String=entry[0]+("_scale"+str(dna.size) if entry.size()>2 else "")
			var started := Time.get_ticks_usec()
			var output: Dictionary = entry[1].generate(definition,dna)
			var elapsed := (Time.get_ticks_usec() - started) / 1000.0
			var merged: Dictionary = output.parts[0].duplicate(true)
			for part in output.parts.slice(1):
				var offset: int = merged.vertices.size()
				merged.vertices.append_array(part.vertices)
				merged.normals.append_array(part.normals)
				merged.uvs.append_array(part.uvs)
				merged.colors.append_array(part.colors)
				for index in part.indices: merged.indices.append(offset + index)
			var result: Dictionary = generator.build_result(definition,dna,output)
			var path: String = "res://studio_sources/PredatorIsleEnvironmentGenerator/reports/geology_repair096/" + fixture+"_s"+str(seed_value)+".glb"
			var exported := Exporter.export_prop(result.node,path)
			records.append({"prop_id":entry[0],"fixture":fixture,"dna":dna,"audit_tolerance":minf(0.0000001,float(dna.size)*0.0000001),"path":path,"seed":seed_value,"triangles":result.triangles,"generation_ms":elapsed,"full_pipeline_ms":elapsed + result.get("assembly_ms",0),"export":exported})
			result.node.free()
			var flat: Dictionary = generator.build_result(definition,dna,{"parts":[merged],"components":[],"metadata":{}})
			Exporter.export_prop(flat.node,path.replace(".glb","_union.glb"))
			flat.node.free()
	FileAccess.open("res://studio_sources/PredatorIsleEnvironmentGenerator/reports/geology_repair096/probe.json",FileAccess.WRITE).store_string(JSON.stringify(records,"\t"))
	FileAccess.open("res://studio_sources/PredatorIsleEnvironmentGenerator/reports/geology_repair096/source_hashes.json",FileAccess.WRITE).store_string(JSON.stringify(hashes,"\t"))
	print("GEOLOGY PROBE: ",records.size())
	quit()
