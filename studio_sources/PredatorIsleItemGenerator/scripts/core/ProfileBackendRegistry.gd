extends RefCounted
## Explicit blueprint catalog; registration never implies a missing model is available.
static var _catalog: Array = []
static var _by_id: Dictionary = {}
static var _generators: Dictionary = {}

static func _ensure() -> void:
	if not _catalog.is_empty():
		return
	var parsed = JSON.parse_string(FileAccess.get_file_as_string("res://studio_sources/PredatorIsleItemGenerator/definitions/profile_backends.json"))
	if not parsed is Array:
		push_error("Cannot read blueprint catalog")
		return
	for value in parsed:
		if value is Dictionary:
			_catalog.append(value)
			_by_id[str(value.get("id",""))] = value

static func all() -> Array:
	_ensure()
	var result: Array = []
	for bp in _catalog:
		result.append(_resolved(bp))
	return result

static func get_blueprint(id: String) -> Dictionary:
	_ensure()
	return _resolved(_by_id.get(id,{}))

static func _resolved(source: Dictionary) -> Dictionary:
	var bp: Dictionary = source.duplicate(true)
	if bp.is_empty():
		return bp
	if str(bp.id) in ["axe","hatchet","pickaxe","hammer_weapon","mining_hammer","shovel","hoe","sickle","chisel","knife","torch_profile_backend"] and "hardwood" in bp.get("materials",{}).get("handle",[]):
		bp.materials.handle.append("stick")
	var path: String = str(bp.get("asset_path",""))
	if str(bp.get("method","")) == "premade" or str(bp.get("family","")) == "handmade_firearm":
		bp["availability"] = "available" if not path.is_empty() and (ResourceLoader.exists(path) or FileAccess.file_exists(path)) else "missing_asset"
		bp["availability_note"] = "Assigned authored asset available" if bp.availability == "available" else "Required asset missing: " + path
	else:
		var supported: bool = false
		var modules:Array=[str(bp.required_generator)] if bp.has("required_generator") else ["ArcheryFamilyProfiles","SpearShieldProfiles","UtilityToolProfiles","ProceduralEquipment","HybridEquipment","ArmorSetGenerator"]
		for module in modules:
			if not _generators.has(module):
				var script_path: String = "res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/" + module + ".gd"
				if ResourceLoader.exists(script_path):
					_generators[module] = load(script_path)
			if _generators.has(module) and _generators[module].has_method("supports") and _generators[module].supports(str(bp.id)):
				supported = true
				break
		bp["availability"] = "available" if supported else "not_implemented"
		bp["availability_note"] = "Generator implemented; see visual QA status separately" if supported else "Blueprint registered; required geometry not implemented"

	for dependency in bp.get("required_assets",[]):
		if not ResourceLoader.exists(str(dependency)) and not FileAccess.file_exists(str(dependency)):
			bp["availability"] = "missing_asset"
			bp["availability_note"] = "Required authored component missing: " + str(dependency)
			break
	return bp

static func default_config(id: String) -> Dictionary:
	var bp: Dictionary = get_blueprint(id)
	if bp.is_empty():
		return {}
	var parameters: Dictionary = {}
	for parameter in bp.get("parameters",[]):
		parameters[str(parameter.id)] = parameter.get("default",0.0)
	var materials: Dictionary = {}
	for component in bp.get("materials",{}):
		var options: Array = bp.materials[component]
		if not options.is_empty():
			materials[component] = options[0]
	var attachments: Dictionary = {}
	for attachment in bp.get("attachments",[]):
		attachments[str(attachment.id)] = attachment.get("default",false)
	return {"version":1,"generator_version":"0.2.0","blueprint_id":id,"seed":731,"parameters":parameters,"materials":materials,"attachments":attachments,"quality":0.8,"condition":0.92,"lod":1}

static func retired_reason(_id:String)->String:
	return "" # Internal profiles are not the public curated catalog.
