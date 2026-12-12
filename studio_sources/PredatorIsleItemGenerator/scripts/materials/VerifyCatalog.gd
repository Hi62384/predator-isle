extends SceneTree
const Registry=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const Materials=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/MaterialLibrary.gd")
func _init():
	var ids: Dictionary={}
	var errors: Array=[]
	for bp in Registry.all():
		if ids.has(bp.id): errors.append("Duplicate ID "+str(bp.id))
		ids[bp.id]=true
		var cfg: Dictionary=Registry.default_config(bp.id)
		for component in cfg.materials:
			if Materials.get_definition(str(cfg.materials[component])).is_empty(): errors.append("Missing material "+str(cfg.materials[component]))
		for param in bp.parameters:
			if float(param.default)<float(param.min) or float(param.default)>float(param.max):errors.append("Invalid default "+str(bp.id)+"/"+str(param.id))
	for id in Materials.definitions():
		var mat=Materials.make(id,.85,731)
		if mat.albedo_texture==null or mat.normal_texture==null:errors.append("Missing texture "+str(id))
	print(JSON.stringify({"blueprints":ids.size(),"materials":Materials.definitions().size(),"expedition_status":Registry.get_blueprint("expedition_backpack").get("availability"),"glock_profile":Registry.get_blueprint("glock_17").get("stat_profile"),"errors":errors}))
	quit(0 if errors.is_empty() else 1)
