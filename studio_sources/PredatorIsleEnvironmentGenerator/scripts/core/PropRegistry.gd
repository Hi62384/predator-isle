extends RefCounted
var definitions: Array = []
var biomes: Array = []
var by_id: Dictionary = {}
var errors: Array = []
var curated_ids: Dictionary = {}
var variant_groups: Dictionary = {}
var retirement_notes: Dictionary = {}
var display_labels: Dictionary = {}
func load_catalog() -> bool:
	definitions = _read_array("res://studio_sources/PredatorIsleEnvironmentGenerator/definitions/props.json")
	biomes = _read_array("res://studio_sources/PredatorIsleEnvironmentGenerator/definitions/biomes.json")
	by_id.clear()
	for definition in definitions:
		if not definition is Dictionary or not definition.has("prop_id"):
			errors.append("Invalid prop definition")
			continue
		if by_id.has(definition.prop_id): errors.append("Duplicate prop ID: " + str(definition.prop_id))
		by_id[definition.prop_id] = definition
	curated_ids.clear()
	variant_groups.clear()
	retirement_notes.clear()
	display_labels.clear()
	if FileAccess.file_exists("res://studio_sources/PredatorIsleEnvironmentGenerator/definitions/curated_catalog.json"):
		var curated = JSON.parse_string(FileAccess.get_file_as_string("res://studio_sources/PredatorIsleEnvironmentGenerator/definitions/curated_catalog.json"))
		if curated is Dictionary:
			display_labels = curated.get("display_labels",{}).duplicate(true)
			retirement_notes = curated.get("retired_from_default",{}).duplicate(true)
			for id in curated.get("base_ids",[]):
				if by_id.has(id): curated_ids[id] = true
			for base in curated.get("variants",{}):
				var members: Array = curated.variants[base]
				for member in members: variant_groups[member] = members
	return not definitions.is_empty() and errors.is_empty()
func _read_array(path: String) -> Array:
	if not FileAccess.file_exists(path):
		errors.append("Catalog not found: " + path)
		return []
	var data = JSON.parse_string(FileAccess.get_file_as_string(path))
	if data is Array: return data
	if data is Dictionary:
		for key in ["props", "definitions", "biomes"]:
			if data.get(key) is Array: return data[key]
	errors.append("Expected array in " + path)
	return []
func get_definition(prop_id: String) -> Dictionary:
	return by_id.get(prop_id, {}).duplicate(true)
func categories(curated_only: bool = true) -> Array:
	var found = {}
	for d in definitions:
		if curated_only and not is_curated(str(d.prop_id)): continue
		found[d.get("category", "Other")] = true
	var result = found.keys()
	result.sort()
	return result
func filter(query: String = "", category: String = "", biome: String = "", method: String = "", curated_only: bool = true) -> Array:
	var results = []
	for d in definitions:
		if curated_only and not is_curated(str(d.prop_id)): continue
		if not query.is_empty() and not (str(d.display_name) + " " + str(display_labels.get(d.prop_id,"")) + " " + str(d.prop_id)).to_lower().contains(query.to_lower()): continue
		if not category.is_empty() and d.get("category") != category: continue
		if not method.is_empty() and d.get("generation_method") != method: continue
		if not biome.is_empty() and not biome in d.get("biome_tags", []): continue
		results.append(d)
	return results

func is_curated(prop_id: String) -> bool:
	return curated_ids.has(prop_id)
func variants_for(prop_id: String) -> Array:
	var result: Array = []
	for id in variant_groups.get(prop_id,[prop_id]):
		if by_id.has(id): result.append(by_id[id].duplicate(true))
	return result
