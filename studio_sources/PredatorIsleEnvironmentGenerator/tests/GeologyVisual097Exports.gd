extends SceneTree
const Rock=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/RockGenerator.gd")
const Ore=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/OreNodeGenerator.gd")
const DNA=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropDNA.gd")
const Generator=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropGenerator.gd")
const Exporter=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropExporter.gd")
func _initialize():call_deferred("run")
func run():
	var catalog: Dictionary={}
	for d in JSON.parse_string(FileAccess.get_file_as_string("res://studio_sources/PredatorIsleEnvironmentGenerator/definitions/props.json")):catalog[d.prop_id]=d
	var rows: Array=[]
	var errors: Array=[]
	var generator:=Generator.new()
	var folder:="res://studio_sources/PredatorIsleEnvironmentGenerator/reports/geology_realism097/export_matrix"
	DirAccess.make_dir_recursive_absolute(folder)
	for id in ["rock_granite","rock_sandstone","rock_basalt","rock_rock_piles","rock_gravel_clusters","ore_tin","ore_copper","ore_titanium","ore_gold","ore_coal","ore_sulfur","ore_quartz"]:
		for quality in range(3):
			for seed_value in [731,785122]:
				var d: Dictionary=catalog[id]
				var dna:=DNA.normalize({"seed":seed_value,"quality":quality})
				var output: Dictionary=(Rock if d.generator_family=="rock" else Ore).generate(d,dna)
				var built:=generator.build_result(d,dna,output)
				var label:="%s_s%d_q%d"%[id,seed_value,quality]
				var path:=folder.path_join(label+".glb")
				var exported:=Exporter.export_prop(built.node,path)
				var bounds: AABB=built.bounds
				rows.append({"prop_id":label,"family":d.generator_family,"triangles":built.triangles,"path":path,"bounds_min":[bounds.position.x,bounds.position.y,bounds.position.z],"bounds_size":[bounds.size.x,bounds.size.y,bounds.size.z]})
				if exported.has("error"):errors.append([label,exported])
				built.node.free()
		print("GEOLOGY097_EXPORT ",id)
	FileAccess.open(folder.path_join("manifest.json"),FileAccess.WRITE).store_string(JSON.stringify({"records":rows,"errors":errors},"\t"))
	quit(0 if errors.is_empty() else 1)
