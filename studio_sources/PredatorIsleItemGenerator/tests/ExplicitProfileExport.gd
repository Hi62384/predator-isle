extends SceneTree
const P=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/ProceduralEquipment.gd")
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ProfileBackendRegistry.gd")
const M=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/MaterialLibrary.gd")
const Export=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/MeshExporter.gd")
func _init()->void:call_deferred("run")
func run()->void:
	DirAccess.make_dir_recursive_absolute("res://studio_sources/PredatorIsleItemGenerator/reports/revision/profile_exports")
	var data:Dictionary=JSON.parse_string(FileAccess.get_file_as_string("res://studio_sources/PredatorIsleItemGenerator/tools/blade_axe_profiles.json"));var failures:Array=[]
	for family in data:
		for profile in data[family]:
			var cfg:Dictionary=R.default_config(profile.backend_id);cfg.profile_id=profile.id;cfg.optional_components={};cfg.parameters={};cfg.materials={"head":"steel","handle":"hardwood","fittings":"steel","wrap":"leather"};cfg.attachments={};cfg.lod=1
			for spec in profile.parameters:cfg.parameters[spec.id]=spec.default
			for component in profile.components:
				if not component.required:cfg.optional_components[component.id]=component.enabled_default
			var root:=P.generate(R.get_blueprint(profile.backend_id),cfg);M.apply_workmanship(root,cfg)
			var result:=Export.export_mesh(root,"res://studio_sources/PredatorIsleItemGenerator/reports/revision/profile_exports/"+family+"_"+profile.id+".glb");root.free()
			if result.has("error"):failures.append({"profile":profile.id,"error":result.error})
			print(family,"/",profile.id," ",result)
	print("PROFILE EXPORT FAILURES ",failures);quit(0 if failures.is_empty() else 1)
