class_name PropStudioResourceState
extends RefCounted
## Serializable harvesting state; no inventory, terrain destruction, or networking side effects.

static func create(definition: Dictionary, generation_seed: int, persistence_id: String = "") -> Dictionary:
	var state: Dictionary = definition.get("resource_definition", {}).duplicate(true)
	state["prop_id"] = String(definition.get("prop_id", ""))
	state["generation_seed"] = generation_seed
	state["world_persistence_id"] = persistence_id
	state["maximum_resources"] = maxf(0.0, float(state.get("maximum_resources", state.get("maximum_resource_amount", 0.0))))
	state["remaining_resources"] = clampf(float(state.get("remaining_resources", state.maximum_resources)), 0.0, float(state.maximum_resources))
	state["maximum_resource_amount"] = state.maximum_resources
	state["current_resource_amount"] = state.remaining_resources
	state["damage_states"] = definition.get("damage_states", ["undamaged", "damaged", "heavily_damaged", "depleted"]).duplicate()
	state["current_condition"] = 1.0 if float(state.maximum_resources) <= 0.0 else float(state.remaining_resources) / float(state.maximum_resources)
	state["damage_state_index"] = 0
	state["damage_state"] = state.damage_states[0]
	state["depletion_state"] = "available" if float(state.remaining_resources) > 0.0 else "not_harvestable"
	state["persistent_removal"] = false
	state["revision"] = 0
	state["last_harvest_time"] = -1.0
	return state

static func apply_harvest(state: Dictionary, requested_amount: float, interaction_method: String, tool_power: float = 1.0, world_time: float = 0.0) -> Dictionary:
	var next: Dictionary = state.duplicate(true)
	var requirements: Dictionary = next.get("harvesting_requirements", {})
	var required_method: String = String(requirements.get("method", "none"))
	if required_method == "none" or float(next.get("maximum_resources", 0.0)) <= 0.0:
		return {"ok": false, "reason": "not_harvestable", "yield_amount": 0.0, "state": next}
	if interaction_method != required_method:
		return {"ok": false, "reason": "wrong_interaction_method", "required_method": required_method, "yield_amount": 0.0, "state": next}
	if tool_power < float(requirements.get("minimum_power", 0.0)):
		return {"ok": false, "reason": "insufficient_tool_power", "yield_amount": 0.0, "state": next}
	if requested_amount <= 0.0 or not is_finite(requested_amount):
		return {"ok": false, "reason": "invalid_amount", "yield_amount": 0.0, "state": next}
	var taken: float = minf(requested_amount, float(next.get("remaining_resources", 0.0)))
	if taken <= 0.0:
		return {"ok": false, "reason": "already_depleted", "yield_amount": 0.0, "state": next}
	next["remaining_resources"] = maxf(0.0, float(next.remaining_resources) - taken)
	next["current_resource_amount"] = next.remaining_resources
	var condition: float = float(next.remaining_resources) / float(next.maximum_resources)
	next["current_condition"] = condition
	var states: Array = next.get("damage_states", ["undamaged", "damaged", "heavily_damaged", "depleted"])
	var index: int = 0 if condition >= 0.9999 else 1 if condition > 0.5 else 2 if condition > 0.0 else states.size() - 1
	index = clampi(index, 0, states.size() - 1)
	next["damage_state_index"] = index
	next["damage_state"] = states[index]
	next["depletion_state"] = "depleted" if condition <= 0.0 else "available"
	next["persistent_removal"] = condition <= 0.0
	next["revision"] = int(next.get("revision", 0)) + 1
	next["last_harvest_time"] = world_time
	return {"ok": true, "yield_amount": taken, "resource_type": next.get("resource_type", ""), "state": next, "visual_damage": 1.0 - condition, "requires_prepared_variant": true, "terrain_excavation": false}

static func regenerate(state: Dictionary, world_time: float, elapsed_seconds: float) -> Dictionary:
	var next: Dictionary = state.duplicate(true)
	var rules: Dictionary = next.get("regeneration_rules", {})
	if not bool(rules.get("enabled", false)) or world_time - float(next.get("last_harvest_time", -1.0)) < float(rules.get("delay_seconds", 0.0)):
		return next
	var old: float = float(next.get("remaining_resources", 0.0))
	var amount: float = minf(float(next.get("maximum_resources", 0.0)), old + maxf(0.0, elapsed_seconds) * float(rules.get("rate_per_second", 0.0)))
	if amount <= old:
		return next
	next["remaining_resources"] = amount
	next["current_resource_amount"] = amount
	next["current_condition"] = amount / maxf(0.0001, float(next.maximum_resources))
	next["depletion_state"] = "available"
	next["persistent_removal"] = false
	var states: Array = next.get("damage_states", ["undamaged", "damaged", "heavily_damaged", "depleted"])
	var condition: float = float(next.current_condition)
	var index: int = 0 if condition >= 0.9999 else 1 if condition > 0.5 else 2
	next["damage_state_index"] = mini(index, states.size() - 1)
	next["damage_state"] = states[int(next.damage_state_index)]
	next["revision"] = int(next.get("revision", 0)) + 1
	return next

static func serialize(state: Dictionary) -> String:
	return JSON.stringify(state, "\t", true, true)

static func restore(serialized: String) -> Dictionary:
	var parsed: Variant = JSON.parse_string(serialized)
	if not parsed is Dictionary:
		return {}
	for key: String in ["prop_id", "world_persistence_id"]:
		if not parsed.get(key) is String or String(parsed[key]).length() > 512:
			return {}
	for key: String in ["maximum_resources", "remaining_resources"]:
		if not valid_number(parsed.get(key)) or float(parsed[key]) < 0.0:
			return {}
	if float(parsed.remaining_resources) > float(parsed.maximum_resources):
		return {}
	for key: String in ["maximum_resource_amount", "current_resource_amount", "richness", "hardness", "size", "current_condition", "generation_seed", "damage_state_index", "revision", "last_harvest_time"]:
		if parsed.has(key) and not valid_number(parsed[key]):
			return {}
	for key: String in ["damage_state", "depletion_state", "resource_type", "host_rock"]:
		if parsed.has(key) and not parsed[key] is String:
			return {}
	if parsed.has("persistent_removal") and not parsed.persistent_removal is bool:
		return {}
	if not parsed.get("damage_states") is Array or parsed.damage_states.is_empty():
		return {}
	for value: Variant in parsed.damage_states:
		if not value is String:
			return {}
	for key: String in ["resource_types", "secondary_minerals"]:
		if parsed.has(key):
			if not parsed[key] is Array:
				return {}
			for value: Variant in parsed[key]:
				if not value is String:
					return {}
	if parsed.has("harvesting_requirements"):
		if not parsed.harvesting_requirements is Dictionary:
			return {}
		var requirements: Dictionary = parsed.harvesting_requirements
		if requirements.has("method") and not requirements.method is String:
			return {}
		if requirements.has("minimum_power") and not valid_number(requirements.minimum_power):
			return {}
	if parsed.has("regeneration_rules"):
		if not parsed.regeneration_rules is Dictionary:
			return {}
		var regeneration: Dictionary = parsed.regeneration_rules
		if regeneration.has("enabled") and not regeneration.enabled is bool:
			return {}
		for key: String in ["delay_seconds", "rate_per_second"]:
			if regeneration.has(key) and (not valid_number(regeneration[key]) or float(regeneration[key]) < 0.0):
				return {}
	var restored: Dictionary = parsed.duplicate(true)
	restored.maximum_resources = float(restored.maximum_resources)
	restored.remaining_resources = float(restored.remaining_resources)
	restored.current_resource_amount = restored.remaining_resources
	return restored

static func valid_number(value: Variant) -> bool:
	return (value is int or value is float) and is_finite(float(value))
