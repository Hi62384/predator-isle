extends RefCounted
const NativeMetrics = preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/NativeItemMetrics.gd")
const Registry = preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ProfileBackendRegistry.gd")
const Materials = preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/MaterialLibrary.gd")
const Premade = preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/PremadeAssetLoader.gd")
const Stats = preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemStatCalculator.gd")
const SeedStructure = preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/SeedStructure.gd")
const MeshRepair = preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/StaticVisualMeshRepair.gd")
const VERSION = 1

static func normalize(input: Dictionary) -> Dictionary:
	input = _migrate_legacy(input).config
	var id = str(input.get("blueprint_id", "axe"))
	var config: Dictionary = Registry.default_config(id).duplicate(true)
	if config.is_empty(): return {}
	for key in ["seed", "quality", "condition", "lod"]:
		if input.has(key): config[key] = input[key]
	for key in ["parameters", "materials", "attachments"]:
		if not config.has(key): config[key] = {}
		if input.get(key) is Dictionary:
			for name in input[key]: config[key][name] = input[key][name]
	config.version = VERSION
	config.blueprint_id = id
	config.seed = int(config.get("seed", 42))
	config.quality = float(config.get("quality", 0.8))
	config.condition = float(config.get("condition", 0.9))
	config.lod = int(config.get("lod", 1))
	return config

static func validate(input: Dictionary) -> Dictionary:
	var errors: Array = []
	var migration:Dictionary = _migrate_legacy(input)
	input=migration.config
	var warnings: Array = migration.notes
	if not _finite(input): return {"valid":false,"errors":["Configuration contains non-finite numbers or unsupported values."],"warnings":[]}
	for key in input:
		if not str(key) in ["version","generator_version","blueprint_id","seed","parameters","materials","attachments","quality","condition","lod"]:
			errors.append("Unknown configuration field: "+str(key))
	if input.has("generator_version") and not input.generator_version in ["0.1.0","0.2.0"]:errors.append("Unsupported generator version; explicit migration is required.")
	if input.get("generator_version", "0.2.0")=="0.1.0":warnings.append("Configuration upgraded to generator 0.2.0: corrected construction, material geometry and seeded profiles may change its appearance.")
	var version_value = input.get("version", VERSION)
	if not (version_value is int or version_value is float) or float(version_value) != VERSION: errors.append("Unsupported item configuration version.")
	var id: String = str(input.get("blueprint_id", ""))
	var bp: Dictionary = Registry.get_blueprint(id)
	if not Registry.retired_reason(id).is_empty():return {"valid":false,"errors":["This blueprint was removed from the curated Item Studio catalog: "+id+". "+Registry.retired_reason(id)+" No replacement has been substituted."],"warnings":warnings}
	if bp.is_empty(): return {"valid":false, "errors":["Unknown blueprint: " + id], "warnings":[]}
	for key in ["parameters", "materials", "attachments"]:
		if input.has(key) and not input[key] is Dictionary: errors.append(key + " must be an object.")
	for key in ["quality", "condition"]:
		var value = input.get(key, 1.0)
		if not (value is float or value is int) or float(value)<0.0 or float(value)>1.0: errors.append(key + " must be between 0 and 1.")
	var seed_value = input.get("seed", 42)
	if not (seed_value is int or seed_value is float) or absf(float(seed_value)) > 2147483647.0 or float(seed_value) != floor(float(seed_value)): errors.append("Seed must be an integer within signed 32-bit range.")
	var lod = input.get("lod", 1)
	if not (lod is float or lod is int) or float(lod) != floor(float(lod)) or int(lod) not in [0,1,2]: errors.append("LOD must be 0, 1 or 2.")
	var param_values = input.get("parameters", {})
	if param_values is Dictionary:
		var allowed: Dictionary = {}
		for parameter in bp.get("parameters", []): allowed[str(parameter.id)] = parameter
		for key in param_values:
			if not allowed.has(key):
				errors.append("Unsupported parameter: " + str(key))
				continue
			var value = param_values[key]
			var definition: Dictionary = allowed[key]
			if not (value is float or value is int): errors.append("Parameter must be numeric: " + str(key))
			elif float(value) < float(definition.get("min", -INF)) or float(value) > float(definition.get("max", INF)): errors.append("Parameter outside blueprint limits: " + str(key))
			elif bool(definition.get("integer",false)) and float(value)!=floor(float(value)): errors.append("Parameter must be an integer: "+str(key))
	var material_values = input.get("materials", {})
	if material_values is Dictionary:
		var allowed: Dictionary = bp.get("materials", {})
		for key in material_values:
			if not allowed.has(key) or not material_values[key] in allowed[key]: errors.append("Incompatible material for component: " + str(key))
	var attachment_values = input.get("attachments", {})
	if attachment_values is Dictionary:
		var allowed: Dictionary = {}
		for attachment in bp.get("attachments", []): allowed[str(attachment.id)] = attachment
		for key in attachment_values:
			if not allowed.has(key): errors.append("Unsupported attachment: " + str(key))
			elif not attachment_values[key] is bool: errors.append("Attachment selection must be true or false: " + str(key))
	if id in ["stairs","ramp"] and param_values is Dictionary:
		var defaults=Registry.default_config(id).parameters
		var rise: float=float(param_values.get("length",defaults.get("length",1.0)))
		var run: float=float(param_values.get("depth",defaults.get("depth",1.0)))
		if run>0 and rise/run>.75:warnings.append("Steep traversal geometry: review slope and character movement in your game.")
	return {"valid":errors.is_empty(), "errors":errors, "warnings":warnings}

static func generate(input: Dictionary, resolved_bp:Dictionary={}) -> Dictionary:
	var started = Time.get_ticks_usec()
	var checked = validate(input) if resolved_bp.is_empty() else {"valid":true,"errors":[],"warnings":[]}
	var output = {"root":null,"config":{},"blueprint":{},"stats":{},"validation":checked,"generation_ms":0.0,"triangles":0,"status":"invalid"}
	if not checked.valid: return output
	var config = normalize(input) if resolved_bp.is_empty() else input.duplicate(true)
	var bp = Registry.get_blueprint(str(config.blueprint_id)) if resolved_bp.is_empty() else resolved_bp.duplicate(true)
	output.config = config
	output.blueprint = bp
	# Construction quality controls finish refinement independently of saved wear.
	# Gameplay condition remains the original value in statistics and persistence.
	var render_config: Dictionary = config.duplicate(true)
	# At perfect construction the selected seed must not alter any visual backend,
	# including fixed authored assets, condition maps, or generated components.
	# Keep the user seed in output.config and saved metadata for later edits.
	if float(render_config.get("quality",1.0)) >= 1.0: render_config.seed = 731
	# Wear and workmanship remain independent inputs; do not multiply them.
	var node: Node3D = null
	var family: String = str(bp.get("family", ""))
	if family == "armor": node = _call_generator("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/ArmorSetGenerator.gd", bp, render_config)
	elif family == "handmade_firearm": node = _call_generator("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/HandmadeFirearmGenerator.gd", bp, render_config)
	elif str(bp.get("method", "")) == "premade": node = Premade.generate(bp, render_config)
	elif bp.has("required_generator"):
		node = _call_generator("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/"+str(bp.required_generator)+".gd", bp, render_config)
	else:
		node = _call_generator("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/SpearShieldProfiles.gd", bp, render_config)
		if node == null: node = _call_generator("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/UtilityToolProfiles.gd", bp, render_config)
		if node == null: node = _call_generator("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/ProceduralEquipment.gd", bp, render_config)
		if node == null: node = _call_generator("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/ArcheryFamilyProfiles.gd", bp, render_config)
		if node == null: node = _call_generator("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/SurvivalFiberProfiles.gd", bp, render_config)
		if node == null: node = _call_generator("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/HybridEquipment.gd", bp, render_config)
	if node == null:
		output.status = "missing_asset" if str(bp.get("method", "")) == "premade" else "unavailable"
		checked.valid = false
		checked.errors.append("This blueprint is registered but its required authored asset or generator is not available. No placeholder has been substituted.")
	else:
		var seed_result:=SeedStructure.apply(node,bp,render_config)
		if seed_result.has("errors"):
			node.free();output.status="invalid_geometry";checked.valid=false
			checked.errors.append(str(seed_result.reason)+": "+str(seed_result.errors));return output
		Materials.apply_workmanship(node,render_config)
		node.set_meta("item_config", config.duplicate(true))
		node.set_meta("blueprint_id", str(bp.id))
		node.set_meta("config_version", VERSION)
		var assemblies = node.get_meta("assemblies", {})
		if assemblies is Dictionary and not assemblies.is_empty():
			for required in bp.get("required_components",[]):
				var paths = assemblies.get(str(required),[])
				var found: bool = paths is Array and not paths.is_empty()
				if paths is Array:
					for path in paths:
						if not node.has_node(NodePath(str(path))): found = false
				if not found:
					node.set_meta("complete",false)
					checked.warnings.append("Required assembly has no valid component geometry: " + str(required))
		output.root = node
		output.triangles = triangle_count(node)
		if int(output.triangles) == 0:
			node.free()
			output.root = null
			output.status = "invalid_geometry"
			checked.valid = false
			checked.errors.append("The generator did not produce a valid visible mesh.")
			return output
		output.stats = Stats.calculate(bp, config, node)
		var decoration:=SeedStructure.apply_decorative(node,bp,render_config)
		if not bool(decoration.get("applied",false)) and str(render_config.get("visual_form","classic"))!="classic":
			node.free();output.root=null;output.triangles=0;output.stats={};output.status="invalid_geometry";checked.valid=false
			checked.errors.append(str(decoration.get("reason","Requested decorative form was not applied."))+": "+str(decoration.get("errors",[])));return output
		# Imported visual assets and the tailored armor batches account for the
		# remaining catalog normal/degenerate warnings. Repair only these paths
		# to avoid extra triangle scans on interactive procedural sliders.
		if family=="armor" or str(bp.get("method",""))=="premade":
			MeshRepair.apply(node)
			output.triangles=triangle_count(node)
		output.status = "ready" if bool(node.get_meta("complete", true)) else "incomplete"
		checked.warnings.append_array(node.get_meta("warnings", []))
		if output.status == "incomplete": checked.warnings.append("Required assemblies are incomplete; do not treat this preview as a completed item.")
	output.generation_ms = float(Time.get_ticks_usec()-started)/1000.0
	return output

static func _call_generator(path: String, bp: Dictionary, cfg: Dictionary) -> Node3D:
	if not ResourceLoader.exists(path): return null
	var script = load(path)
	if script == null or not script.has_method("generate"): return null
	if script.has_method("supports") and not script.supports(str(bp.id)): return null
	return script.generate(bp, cfg)

static func triangle_count(node: Node) -> int:
	if NativeMetrics.instance != null: return NativeMetrics.instance.TriangleCount(node)
	return _triangle_count_legacy(node)

static func _triangle_count_legacy(node: Node) -> int:
	if bool(node.get_meta("preview_only", false)): return 0
	var count = 0
	if node is MeshInstance3D and node.mesh:
		for surface in node.mesh.get_surface_count():
			var arrays = node.mesh.surface_get_arrays(surface)
			if arrays.size() == Mesh.ARRAY_MAX:
				var indices = arrays[Mesh.ARRAY_INDEX]
				count += int((indices.size() if indices != null and indices.size()>0 else arrays[Mesh.ARRAY_VERTEX].size())/3)
	for child in node.get_children(): count += _triangle_count_legacy(child)
	return count

static func _finite(value: Variant, depth: int=0) -> bool:
	if NativeMetrics.instance != null: return NativeMetrics.instance.IsFiniteConfiguration(value, depth)
	return _finite_legacy(value, depth)

static func _finite_legacy(value: Variant, depth: int) -> bool:
	if depth > 12: return false
	if value is float: return is_finite(value)
	if value is int or value is String or value is bool or value == null: return true
	if value is Dictionary:
		if value.size()>256: return false
		for key in value:
			if not (key is String or key is StringName) or not _finite_legacy(value[key], depth+1): return false
		return true
	if value is Array:
		if value.size()>256: return false
		for item in value:
			if not _finite_legacy(item, depth+1): return false
		return true
	return false

static func _migrate_legacy(original:Dictionary)->Dictionary:
	var cfg:Dictionary=original.duplicate(true);var notes:Array=[]
	if cfg.get("generator_version","")!="0.1.0":return {"config":cfg,"notes":notes}
	var bp:Dictionary=Registry.get_blueprint(str(cfg.get("blueprint_id","")))
	if bp.is_empty():return {"config":cfg,"notes":notes}
	var allowed:Dictionary={}
	for spec in bp.get("parameters",[]):allowed[str(spec.id)]=spec
	if cfg.get("parameters") is Dictionary:
		if cfg.get("blueprint_id","")=="chisel" and cfg.parameters.has("width"):
			cfg.parameters["blade_width"]=cfg.parameters["width"];cfg.parameters.erase("width");notes.append("Migrated chisel width to blade_width.")
		for key in cfg.parameters.keys():
			if key=="curvature" and not allowed.has(key):
				cfg.parameters.erase(key);notes.append("Removed obsolete shaft-curve control from this tool.")
			elif allowed.has(key) and (cfg.parameters[key] is float or cfg.parameters[key] is int) and is_finite(float(cfg.parameters[key])):
				var value:float=clampf(float(cfg.parameters[key]),float(allowed[key].min),float(allowed[key].max))
				if value!=float(cfg.parameters[key]):notes.append("Clamped legacy "+str(key)+" to the revised plausible construction range.");cfg.parameters[key]=value
	var attachment_ids:Array=[]
	for spec in bp.get("attachments",[]):attachment_ids.append(str(spec.id))
	if cfg.get("attachments") is Dictionary:
		for key in cfg.attachments.keys():
			if key in ["grip_wrap","lanyard","bedroll_straps"] and not key in attachment_ids:cfg.attachments.erase(key);notes.append("Removed incompatible legacy attachment: "+str(key))
	if cfg.get("materials") is Dictionary:
		if bp.materials.has("wrap") and not cfg.materials.has("wrap"):
			var old_fittings:String=str(cfg.materials.get("fittings","leather"))
			cfg.materials["wrap"]=old_fittings if old_fittings in bp.materials.wrap else "leather"
			notes.append("Grip cover now has its own material; metal fittings no longer become a wound metal grip.")
		for key in cfg.materials:
			if bp.materials.has(key) and not cfg.materials[key] in bp.materials[key]:cfg.materials[key]=bp.materials[key][0];notes.append("Updated incompatible legacy material for "+str(key)+"; review the regenerated item.")
	cfg.generator_version="0.2.0"
	notes.append("Upgraded 0.1.0 configuration: corrected construction, materials and seed profiles may change its appearance.")
	return {"config":cfg,"notes":notes}
