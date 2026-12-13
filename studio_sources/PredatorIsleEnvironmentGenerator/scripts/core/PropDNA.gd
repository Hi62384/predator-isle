extends RefCounted
## Versioned, JSON-safe, deterministic reconstruction data.
const SCHEMA_VERSION = 1
const GENERATOR_VERSION = "0.9.7"
static func normalize(source: Dictionary) -> Dictionary:
	var d: Dictionary = {"seed": 785122, "size": 1.0, "variation": 0.55, "detail": 0.65, "material_variation": 0.25, "weathering": 0.15, "damage": 0.0, "quality": 1, "params": {}}
	d.merge(source, true)
	d.seed = clampi(int(d.seed) if (d.seed is int or d.seed is float) and is_finite(float(d.seed)) else 785122, 0, 2147483646)
	d.size = clampf(float(d.size) if (d.size is int or d.size is float) and is_finite(float(d.size)) else 1.0, 0.05, 100.0)
	for key in ["variation", "detail", "material_variation", "weathering", "damage"]:
		d[key] = clampf(float(d[key]) if (d[key] is int or d[key] is float) and is_finite(float(d[key])) else 0.0, 0.0, 1.0)
	d.quality = clampi(int(d.quality) if (d.quality is int or d.quality is float) and is_finite(float(d.quality)) else 1, 0, 2)
	if not d.params is Dictionary: d.params = {}
	return d
static func canonical(value: Variant) -> Variant:
	if value is Dictionary:
		var out = {}
		var keys = value.keys()
		keys.sort()
		for key in keys: out[str(key)] = canonical(value[key])
		return out
	if value is Array:
		var out = []
		for item in value: out.append(canonical(item))
		return out
	return value
static func cache_key(definition: Dictionary, dna: Dictionary) -> String:
	var data = {"version": GENERATOR_VERSION, "definition": definition, "dna": normalize(dna)}
	return JSON.stringify(canonical(data)).sha256_text()
static func save_configuration(path: String, prop_id: String, dna: Dictionary, extra: Dictionary = {}) -> Error:
	var file = FileAccess.open(path, FileAccess.WRITE)
	if not file: return FileAccess.get_open_error()
	file.store_string(JSON.stringify({"schema_version": SCHEMA_VERSION, "generator_version": GENERATOR_VERSION, "prop_id": prop_id, "dna": normalize(dna), "context": extra}, "\t"))
	return OK
static func load_configuration(path: String) -> Dictionary:
	var file = FileAccess.open(path, FileAccess.READ)
	if not file: return {"error": "Cannot read configuration: " + path}
	var json = JSON.new()
	if json.parse(file.get_as_text()) != OK: return {"error": "Invalid configuration JSON: " + json.get_error_message()}
	var data = json.data
	if not data is Dictionary or not data.has("prop_id") or not data.get("dna") is Dictionary: return {"error": "Not a prop configuration"}
	if not data.get("schema_version") is int and not data.get("schema_version") is float: return {"error": "Configuration schema version must be numeric"}
	if not data.prop_id is String or str(data.prop_id).length() > 256: return {"error": "Configuration prop_id must be a short string"}
	if float(data.get("schema_version", 0)) != float(SCHEMA_VERSION): return {"error": "Unsupported configuration schema version"}
	if data.has("generator_version") and (not data.generator_version is String or str(data.generator_version).length() > 128): return {"error": "Configuration generator version must be a short string"}
	var error = validate_input(data.dna)
	if not error.is_empty(): return {"error": error}
	data.dna = normalize(data.dna)
	if str(data.get("generator_version", "unknown")) != GENERATOR_VERSION:
		data["warning"] = "Parameters restored using %s; appearance may differ from saved generator %s." % [GENERATOR_VERSION, str(data.get("generator_version", "unknown"))]
	return data

static func validate_input(dna: Dictionary) -> String:
	for key in ["seed", "size", "variation", "detail", "material_variation", "weathering", "damage", "quality"]:
		if not dna.has(key): continue
		if not dna[key] is int and not dna[key] is float: return "Configuration field '%s' must be a number" % key
		if not is_finite(float(dna[key])): return "Configuration field '%s' must be finite" % key
	if dna.has("params") and not dna.params is Dictionary: return "Configuration params must be an object"
	for key in dna.get("params", {}):
		var value = dna.params[key]
		if value is float and (not is_finite(value) or abs(value) > 1000000.0): return "Parameter '%s' is outside safe bounds" % key
		if value is int and abs(value) > 1000000: return "Parameter '%s' is outside safe bounds" % key
		if not value is String and not value is float and not value is int and not value is bool and not value is Array and not value is Dictionary: return "Unsupported parameter type: " + str(key)
	return ""

static func validate_parameters(params: Dictionary, defaults: Dictionary = {}) -> String:
	var numeric_keys = ["height", "length", "radius", "trunk_radius", "trunk_taper", "trunk_curvature", "branch_count", "branch_angle", "branch_angle_degrees", "branch_length", "canopy_density", "leaf_density", "leaf_size", "root_density", "buttress_intensity", "damage_level", "age", "count", "density", "blade_count", "blade_width", "blade_curvature", "seed_head_probability", "cap_width", "cap_radius_ratio", "cluster_count", "cluster_density", "facets", "richness", "hardness", "angularity", "strata", "fracture", "curve", "infection", "luminescence"]
	for key in params:
		var value = params[key]
		var expected = defaults.get(key)
		if key in numeric_keys or expected is int or expected is float:
			if not value is int and not value is float: return "Parameter '%s' must be numeric" % key
			if not is_finite(float(value)) or abs(float(value)) > 1000000.0: return "Parameter '%s' is outside safe bounds" % key
			if key in ["height", "length", "radius", "trunk_radius", "leaf_size", "cap_width"] and float(value) <= 0.0: return "Parameter '%s' must be positive" % key
		elif expected is bool and not value is bool: return "Parameter '%s' must be true or false" % key
		elif expected is String and not value is String: return "Parameter '%s' must be text" % key
		elif expected is Array and not value is Array: return "Parameter '%s' must be an array" % key
		if key == "canopy_dimensions":
			if not value is Array or value.size() != 3: return "canopy_dimensions must contain three numbers"
			for dimension in value:
				if not dimension is float and not dimension is int: return "canopy_dimensions must contain three numbers"
	return ""
