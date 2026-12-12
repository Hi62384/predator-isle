class_name PropStudioGeologicalDistribution
extends RefCounted
## Ores require an explicit region resource declaration, never merely a biome name.

var profiles: Dictionary = {}

func _init() -> void:
	var data: Variant = JSON.parse_string(FileAccess.get_file_as_string("res://studio_sources/PredatorIsleEnvironmentGenerator/definitions/geology.json"))
	if data is Array:
		for profile: Dictionary in data:
			profiles[String(profile.geology_id)] = profile

func weight_for_definition(definition: Dictionary, region: Dictionary) -> float:
	var requirements: Array = definition.get("geology_tags", [])
	var declared: Variant = region.get("resource_weights", region.get("resources", {}))
	var hosts: Array = region.get("host_rocks", [])
	var region_tags: Array = region.get("tags", region.get("geology_tags", []))
	var weight: float = 1.0
	for raw: Variant in requirements:
		var requirement: String = String(raw)
		if requirement.begins_with("resource:"):
			var resource_id: String = requirement.trim_prefix("resource:")
			var resource_weight: float = 0.0
			if declared is Dictionary:
				resource_weight = float(declared.get(resource_id, 0.0))
			elif declared is Array:
				resource_weight = 1.0 if declared.has(resource_id) else 0.0
			if resource_weight <= 0.0:
				return 0.0
			weight *= resource_weight
		elif requirement.begins_with("host:"):
			# An absent host context permits ordinary decorative rocks, not ores.
			if not hosts.is_empty() and not hosts.has(requirement.trim_prefix("host:")):
				return 0.0
		elif not region_tags.has(requirement):
			return 0.0
	return weight

func region_from_profile(profile_id: String, resource_overrides: Dictionary = {}) -> Dictionary:
	## Explicit opt-in helper; calling this declares the resource-bearing geological region.
	if not profiles.has(profile_id):
		return {"tags": [], "host_rocks": [], "resource_weights": {}}
	var profile: Dictionary = profiles[profile_id]
	return {"region_id": profile_id, "tags": [profile_id], "host_rocks": profile.host_rocks.duplicate(), "resource_weights": resource_overrides.duplicate() if not resource_overrides.is_empty() else profile.resource_weights.duplicate(), "ordinary_rock_weight": profile.get("ordinary_rock_weight", 4.0)}
