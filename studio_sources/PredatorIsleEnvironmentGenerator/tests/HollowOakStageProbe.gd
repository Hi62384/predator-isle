extends SceneTree
## Structural, bare-wood fixture export. Run through tools/run_guarded.py.
## Every record fingerprints both generator and skin sources; visual QA remains separate.
## PREDATOR_WOOD_DIAGNOSTICS=1 adds optional source-span attribution.
const T=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/TreeGenerator.gd")
const PG=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropGenerator.gd")
const EX=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropExporter.gd")
func _initialize():
	var export_enabled:=true
	var selected_cases: PackedStringArray=[]
	var seed_value:=731
	var quality_value:=1
	var hollow_stage:="mature"
	var output_dir:="res://studio_sources/PredatorIsleEnvironmentGenerator/reports/wood_cases"
	for argument in OS.get_cmdline_user_args():
		if argument=="--no-export":export_enabled=false
		elif argument.begins_with("--cases="):selected_cases=argument.trim_prefix("--cases=").split(",")
		elif argument.begins_with("--seed="):seed_value=int(argument.trim_prefix("--seed="))
		elif argument.begins_with("--stage="):hollow_stage=argument.trim_prefix("--stage=")
		elif argument.begins_with("--quality="):quality_value=clampi(int(argument.trim_prefix("--quality=")),0,2)
		elif argument.begins_with("--output="):output_dir=argument.trim_prefix("--output=")
	var catalog: Array=JSON.parse_string(FileAccess.get_file_as_string("res://studio_sources/PredatorIsleEnvironmentGenerator/definitions/props.json"))
	var cases=[{"name":"Oak","key":"young_oak","params":{"growth_stage":"young","canopy_density":0.0}},{"name":"Oak","key":"mature_oak","params":{"growth_stage":"mature","canopy_density":0.0}},{"name":"Oak","key":"old_oak","params":{"growth_stage":"old_large","canopy_density":0.0}},{"name":"Oak","key":"hollow_oak","params":{"growth_stage":"mature","hollow":true,"canopy_density":0.0}},{"name":"Pine","key":"pine","params":{"canopy_density":0.0}},{"name":"Maple","key":"maple","params":{"canopy_density":0.0}},{"name":"Birch","key":"birch","params":{"canopy_density":0.0}},{"name":"Beech","key":"beech","params":{"canopy_density":0.0}},{"name":"Willow","key":"willow","params":{"canopy_density":0.0}},{"name":"Acacia","key":"acacia","params":{"canopy_density":0.0}},{"name":"Mangrove","key":"mangrove","params":{"canopy_density":0.0}}]
	DirAccess.make_dir_recursive_absolute(output_dir)
	var records=[]
	var generator=PG.new()
	if export_enabled:generator.prepare()
	for item in cases:
		if not selected_cases.is_empty() and not item.key in selected_cases:continue
		var definition: Dictionary={}
		for d in catalog:
			if d.display_name==item.name:definition=d;break
		if definition.is_empty():print("MISSING ",item.name);continue
		if item.key=="hollow_oak":item.params.growth_stage=hollow_stage
		var dna={"seed":seed_value,"quality":quality_value,"detail":.65,"variation":.55,"weathering":.15,"material_variation":.25,"params":item.params}
		var time=Time.get_ticks_usec();var payload=T.generate(definition,dna)
		var ms=(Time.get_ticks_usec()-time)/1000.0
		var wood=payload.parts[0]
		var vertices=[];var normals=[]
		for v in wood.vertices:vertices.append([v.x,v.y,v.z])
		for v in wood.normals:normals.append([v.x,v.y,v.z])
		var file=FileAccess.open(output_dir+"/"+item.key+".json",FileAccess.WRITE)
		file.store_string(JSON.stringify({"qa_spans":wood.get("_qa_spans",[]),"vertices":vertices,"normals":normals,"indices":Array(wood.indices),"metadata":payload.metadata,"generation_ms":ms,"tree_source_sha256":FileAccess.get_sha256("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/generators/TreeGenerator.gd"),"profile_source_sha256":FileAccess.get_sha256("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/geometry/TreeSpeciesProfiles.gd"),"skin_source_sha256":FileAccess.get_sha256("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/geometry/WoodyJunctionGeometry.gd")}))
		if export_enabled:
			var result=generator.build_result(definition,dna,payload)
			var export=EX.export_prop(result.node,output_dir+"/"+item.key+".glb")
			print("CASE ",item.key," ",ms,"ms ",wood.indices.size()/3,"tri ",export)
			result.node.free()
		else:print("CASE ",item.key," ",ms,"ms ",wood.indices.size()/3,"tri raw woody payload")
	quit()
