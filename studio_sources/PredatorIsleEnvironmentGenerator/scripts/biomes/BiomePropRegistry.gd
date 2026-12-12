class_name PropStudioBiomePropRegistry
extends RefCounted
## Environmental biome weights only. Geological eligibility is deliberately separate.

var biomes: Array = []
var by_id: Dictionary = {}

func _init() -> void:
	var data: Variant = JSON.parse_string(FileAccess.get_file_as_string("res://studio_sources/PredatorIsleEnvironmentGenerator/definitions/biomes.json"))
	if data is Array:
		biomes = data
		for b: Dictionary in biomes:
			by_id[String(b.biome_id)] = b

func normalize_id(value: String, underground: bool = false) -> String:
	if by_id.has(value):
		return value
	var key: String = value.to_lower().replace(" / ", "_").replace(" ", "_").replace("-", "_")
	var prefixed: String = ("cave_" if underground else "surface_") + key
	return prefixed if by_id.has(prefixed) else value

func weights_for_context(context: Dictionary) -> Dictionary:
	var underground: bool = bool(context.get("underground", context.get("is_underground", false)))
	var weights: Dictionary = {}
	var source: Variant = context.get("biome_weights", {})
	if source is Dictionary:
		for key: Variant in source:
			var id: String = normalize_id(String(key), underground)
			if by_id.has(id) and bool(by_id[id].underground) == underground:
				weights[id] = maxf(0.0, float(source[key]))
	if underground and weights.is_empty():
		var cave: String = normalize_id(String(context.get("cave_biome", "")), true)
		if by_id.has(cave):
			weights[cave] = 1.0
	var total: float = 0.0
	for weight: Variant in weights.values():
		total += float(weight)
	if total > 0.0:
		for id: Variant in weights:
			weights[id] = float(weights[id]) / total
	return weights

func weight_for_definition(definition: Dictionary, weights: Dictionary) -> float:
	var weight: float = 0.0
	var accepted: Array = definition.get("biome_tags", [])
	for id: Variant in weights:
		if accepted.has(id):
			weight += float(weights[id]) * float(by_id.get(id, {}).get("density_multiplier", 1.0))
	return weight

func coatings_for_context(context: Dictionary) -> Dictionary:
	var weights: Dictionary = weights_for_context(context)
	var result: Dictionary = {}
	for id: Variant in weights:
		for coating: Variant in by_id.get(id, {}).get("default_coatings", []):
			result[coating] = float(result.get(coating, 0.0)) + float(weights[id])
	return result
