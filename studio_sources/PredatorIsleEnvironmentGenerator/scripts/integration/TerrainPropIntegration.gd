class_name PropStudioTerrainPropIntegration
extends RefCounted
## Public, representation-independent terrain adapter. The caller supplies surface samples.
## A halo of required_halo_spacing(context) makes spacing/exclusions stable at borders.
const BiomeRules = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/biomes/BiomePropRegistry.gd")
const GeologyRules = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/biomes/GeologicalDistribution.gd")
const AssetRegistry = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/assets/PremadeAssetRegistry.gd")
const HarvestState = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/integration/ResourceState.gd")

var definitions: Array = []
var by_id: Dictionary = {}
var biome_rules: RefCounted
var geological_rules: RefCounted
var asset_registry: RefCounted
var curated_eligibility: Dictionary = {}
var uses_default_catalog: bool = false

func _init(catalog: Array = []) -> void:
	biome_rules = BiomeRules.new()
	geological_rules = GeologyRules.new()
	asset_registry = AssetRegistry.new()
	if catalog.is_empty():
		uses_default_catalog = true
		var loaded: Variant = JSON.parse_string(FileAccess.get_file_as_string("res://studio_sources/PredatorIsleEnvironmentGenerator/definitions/props.json"))
		if loaded is Array:
			definitions = loaded
		var curated: Variant = JSON.parse_string(FileAccess.get_file_as_string("res://studio_sources/PredatorIsleEnvironmentGenerator/definitions/curated_catalog.json"))
		if curated is Dictionary:
			for base in curated.get("base_ids", []):
				for member in curated.get("variants", {}).get(base, [base]):
					curated_eligibility[str(member)] = true
	else:
		definitions = catalog
	for definition: Dictionary in definitions:
		by_id[String(definition.prop_id)] = definition

static func vector3(value: Variant, fallback: Vector3 = Vector3.ZERO) -> Vector3:
	if value is Vector3:
		return value
	if value is Vector3i:
		return Vector3(value)
	if value is Array and value.size() >= 3:
		return Vector3(float(value[0]), float(value[1]), float(value[2]))
	return fallback

static func stable_seed(text: String) -> int:
	# Fixed 31-bit FNV-style hashing, independent of dictionary iteration and process state.
	var hash_value: int = 2166136261 & 0x7fffffff
	for byte: int in text.to_utf8_buffer():
		hash_value = ((hash_value ^ byte) * 16777619) & 0x7fffffff
	return hash_value

func select_eligible(context: Dictionary) -> Array:
	var weights: Dictionary = biome_rules.weights_for_context(context)
	var geology: Dictionary = context.get("geological_region", context.get("geological_region_data", {}))
	var result: Array = []
	for definition: Dictionary in definitions:
		if uses_default_catalog and not bool(context.get("include_legacy_catalog", false)) and not curated_eligibility.has(str(definition.prop_id)):
			continue
		var biome_weight: float = biome_rules.weight_for_definition(definition, weights)
		if biome_weight <= 0.0:
			continue
		var geological_weight: float = geological_rules.weight_for_definition(definition, geology)
		if geological_weight <= 0.0:
			continue
		var rules: Dictionary = definition.get("placement_rules", {})
		var required_tags: Array = rules.get("required_site_tags", [])
		var site_tags: Array = context.get("site_tags", [])
		var allowed: bool = true
		for tag: Variant in required_tags:
			if not site_tags.has(tag):
				allowed = false
		if not allowed:
			continue
		if not bool(context.get("include_missing_assets", false)) and not assets_available(definition):
			continue
		var weight: float = biome_weight * geological_weight * float(rules.get("density_weight", 1.0))
		if weight > 0.0:
			result.append({"definition": definition, "weight": weight, "biome_weight": biome_weight, "geology_weight": geological_weight})
	result.sort_custom(func(a: Dictionary, b: Dictionary) -> bool: return String(a.definition.prop_id) < String(b.definition.prop_id))
	return result

func reload_asset_assignments() -> void:
	asset_registry = AssetRegistry.new()

func assets_available(definition: Dictionary) -> bool:
	if definition.get("generation_method", "procedural") == "premade":
		return asset_registry.has_asset(asset_registry.asset_path(definition))
	if definition.get("generation_method", "procedural") == "hybrid":
		for component_id: Variant in definition.get("required_components", []):
			if not asset_registry.has_asset(asset_registry.component_path(String(component_id))):
				return false
	return true

func required_halo_spacing(context: Dictionary = {}) -> float:
	# Global catalog bound also covers an adjacent biome absent from this chunk's blend.
	var radius: float = 0.0
	for definition: Dictionary in definitions:
		if uses_default_catalog and not bool(context.get("include_legacy_catalog", false)) and not curated_eligibility.has(str(definition.prop_id)):
			continue
		var scales: Array = definition.get("allowed_scale_range", [1.0, 1.0])
		radius = maxf(radius, float(definition.get("placement_rules", {}).get("minimum_spacing", 0.0)) * float(scales[1]))
	return radius

func plan_chunk(context: Dictionary, surface_samples: Array) -> Array:
	var eligible: Array = select_eligible(context)
	if surface_samples.is_empty():
		return []
	var seed: int = int(context.get("world_seed", 0))
	var density_data: Variant = context.get("placement_density_context", {})
	var density: float = float(context.get("density", 1.0))
	if density_data is Dictionary:
		density *= float(density_data.get("density_multiplier", 1.0))
	density = clampf(density, 0.0, 1.0)
	var candidates: Array = []
	var seen: Dictionary = {}
	for raw_sample: Variant in surface_samples:
		var sample: Dictionary = raw_sample if raw_sample is Dictionary else {"position": raw_sample}
		var pos: Vector3 = vector3(sample.get("position", context.get("world_position", context.get("world_space_placement_position", Vector3.ZERO))))
		if not pos.is_finite():
			continue
		var surface: String = String(sample.get("surface_id", context.get("surface_id", "ground")))
		var sample_key: String = "%s:%d:%d:%d" % [surface, roundi(pos.x * 1000.0), roundi(pos.y * 1000.0), roundi(pos.z * 1000.0)]
		if seen.has(sample_key):
			continue
		seen[sample_key] = true
		var sample_seed: int = stable_seed("%d:%s" % [seed, sample_key])
		var rng: RandomNumberGenerator = RandomNumberGenerator.new()
		rng.seed = sample_seed
		var local: Dictionary = context.duplicate(true)
		local.merge(sample, true)
		local["world_position"] = pos
		var sample_density: float = density
		if sample.has("density") or sample.has("placement_density_context"):
			sample_density = float(local.get("density", 1.0))
			var local_density_context: Variant = local.get("placement_density_context", {})
			if local_density_context is Dictionary:
				sample_density *= float(local_density_context.get("density_multiplier", 1.0))
		if rng.randf() > clampf(sample_density, 0.0, 1.0):
			continue
		var sample_eligible: Array = select_eligible(local) if sample.has("biome_weights") or sample.has("geological_region") or sample.has("geological_region_data") or sample.has("cave_biome") or sample.has("underground") or sample.has("site_tags") else eligible
		var options: Array = []
		var total_weight: float = 0.0
		for entry: Dictionary in sample_eligible:
			if placement_allowed(entry.definition, local):
				options.append(entry)
				total_weight += float(entry.weight)
		if options.is_empty():
			continue
		var draw: float = rng.randf() * total_weight
		var chosen: Dictionary = options[-1].definition
		for entry: Dictionary in options:
			draw -= float(entry.weight)
			if draw <= 0.0:
				chosen = entry.definition
				break
		var scale_range: Array = chosen.get("allowed_scale_range", [1.0, 1.0])
		var uniform_scale: float = rng.randf_range(float(scale_range[0]), float(scale_range[1]))
		var normal: Vector3 = vector3(local.get("normal", local.get("surface_normal", Vector3.UP)), Vector3.UP).normalized()
		if normal.length_squared() < 0.5:
			normal = Vector3.UP
		var yaw: float = rng.randf_range(0.0, TAU)
		var basis: Basis = (wall_upright_basis(normal) if chosen.placement_rules.get("orientation", "surface_normal") == "wall_upright" else surface_basis(normal, yaw)).scaled(Vector3.ONE * uniform_scale)
		var variant_count: int = maxi(1, int(chosen.get("lod_profile", {}).get("variant_pool_size", 8)))
		var variant_index: int = rng.randi_range(0, variant_count - 1)
		var variant_seed: int = stable_seed("variant:%d:%s:%d" % [seed, chosen.prop_id, variant_index])
		var persistence_id: String = "prop:%d:%s:%s" % [seed, sample_key, chosen.prop_id]
		var state: Dictionary = HarvestState.create(chosen, variant_seed, persistence_id)
		var record: Dictionary = {"prop_id":chosen.prop_id,"generation_method":chosen.generation_method,"generation_seed":variant_seed,"placement_seed":sample_seed,"variant_index":variant_index,"variant_pool_size":variant_count,"mesh_cache_key":"%s:%d:%d" % [chosen.prop_id, variant_seed, int(local.get("quality", 1))],"transform":Transform3D(basis,pos),"position":pos,"surface_normal":normal,"attachment":local.get("attachment","floor"),"world_persistence_id":persistence_id,"dna":{"seed":variant_seed,"size":1.0,"variation":0.5,"detail":0.6,"weathering":0.25,"damage":0.0,"quality":int(local.get("quality",1)),"params":{}},"material_variation":{"tint":Color.from_hsv(rng.randf(),0.025,rng.randf_range(.9,1.0)),"coatings":biome_rules.coatings_for_context(local)},"resource_metadata":state,"interaction_metadata":{"interaction_type":chosen.get("interaction_type","none"),"promote_distance":12.0,"collision_active":false,"persistent":true,"light_sensitive":chosen.get("interaction_metadata",{}).get("light_sensitive",false)},"collision_profile":chosen.get("collision_profile",{}),"lod_profile":chosen.get("lod_profile",{}),"minimum_spacing":float(chosen.placement_rules.get("minimum_spacing",.0))*uniform_scale,"_priority":sample_seed,"_sample_key":sample_key}
		candidates.append(record)
	# Pairwise priority suppression uses halo samples even when they belong to a neighbor chunk.
	# This is order-independent and avoids the border dependence of greedy scatter.
	var accepted: Array = []
	var max_spacing: float = 0.01
	for candidate: Dictionary in candidates:
		max_spacing = maxf(max_spacing, float(candidate.minimum_spacing))
	var buckets: Dictionary = {}
	for candidate: Dictionary in candidates:
		var p: Vector3 = vector3(candidate.position)
		var cell: Vector3i = Vector3i(floori(p.x / max_spacing), floori(p.y / max_spacing), floori(p.z / max_spacing))
		if not buckets.has(cell):
			buckets[cell] = []
		buckets[cell].append(candidate)
	for candidate: Dictionary in candidates:
		var blocked: bool = false
		var p: Vector3 = vector3(candidate.position)
		var cell: Vector3i = Vector3i(floori(p.x / max_spacing), floori(p.y / max_spacing), floori(p.z / max_spacing))
		var neighbors: Array = []
		for dx: int in range(-1, 2):
			for dy: int in range(-1, 2):
				for dz: int in range(-1, 2):
					neighbors.append_array(buckets.get(cell + Vector3i(dx, dy, dz), []))
		for other: Dictionary in neighbors:
			if String(candidate._sample_key) == String(other._sample_key):
				continue
			var lower_priority: bool = int(other._priority) < int(candidate._priority) or (int(other._priority) == int(candidate._priority) and String(other._sample_key) < String(candidate._sample_key))
			if lower_priority:
				var spacing: float = maxf(float(candidate.minimum_spacing),float(other.minimum_spacing))
				if vector3(candidate.position).distance_squared_to(vector3(other.position)) < spacing * spacing:
					blocked = true
					break
		if not blocked and owned_by_chunk(vector3(candidate.position),context):
			var output: Dictionary = candidate.duplicate(true)
			output.erase("_priority")
			output.erase("_sample_key")
			accepted.append(output)
	accepted.sort_custom(func(a: Dictionary,b: Dictionary) -> bool: return String(a.world_persistence_id)<String(b.world_persistence_id))
	return accepted

func placement_allowed(definition: Dictionary, context: Dictionary) -> bool:
	var rules: Dictionary = definition.get("placement_rules",{})
	var normal: Vector3 = vector3(context.get("normal",context.get("surface_normal",Vector3.UP)),Vector3.UP).normalized()
	var attachment: String = String(context.get("attachment", "floor"))
	if not rules.get("attachments",["floor"]).has(attachment):
		return false
	var position: Vector3 = vector3(context.get("position",context.get("world_position",Vector3.ZERO)))
	var slope: float = float(context.get("slope", rad_to_deg(acos(clampf(normal.dot(Vector3.UP),-1,1)))))
	# On an explicitly supplied wall/ceiling, slope is relative to its attachment normal.
	if attachment in ["wall","ceiling","prop"] and not context.has("slope"):
		slope = 0.0
	var checks: Dictionary = {"slope_degrees":slope,"elevation":float(context.get("elevation",position.y)),"temperature":float(context.get("temperature",20.0)),"humidity":float(context.get("humidity",.65)),"water_proximity":float(context.get("water_proximity",10000.0)),"water_depth":float(context.get("water_depth",0.0)),"light_level":float(context.get("light_level",.2 if bool(context.get("underground",false)) else .8))}
	for key: String in checks:
		var limits: Array = rules.get(key,[-INF,INF])
		if float(checks[key]) < float(limits[0]) or float(checks[key]) > float(limits[1]):
			return false
	var surface_type: String = String(context.get("surface_material_type",""))
	var allowed_materials: Array = rules.get("surface_materials",[])
	if not allowed_materials.is_empty() and not allowed_materials.has(surface_type):
		return false
	var context_tags: Array = context.get("exclusion_tags",[])
	for tag: Variant in rules.get("exclusion_tags",[]):
		if context_tags.has(tag):
			return false
	var spacing: float = float(rules.get("minimum_spacing",0.0))
	for zone: Dictionary in context.get("exclusion_zones",[]):
		if zone.has("center"):
			if position.distance_to(vector3(zone.center)) < float(zone.get("radius",0.0)) + spacing:
				return false
		elif zone.has("min") and zone.has("max"):
			var low: Vector3 = vector3(zone.min) - Vector3.ONE * spacing
			var high: Vector3 = vector3(zone.max) + Vector3.ONE * spacing
			if AABB(low,high-low).has_point(position):
				return false
	return true

static func surface_basis(normal: Vector3, yaw: float) -> Basis:
	var up: Vector3 = normal.normalized()
	var reference: Vector3 = Vector3.FORWARD if absf(up.dot(Vector3.FORWARD)) < .95 else Vector3.RIGHT
	var right: Vector3 = up.cross(reference).normalized()
	var forward: Vector3 = right.cross(up).normalized()
	return Basis(right,up,forward).rotated(up,yaw)

static func wall_upright_basis(normal: Vector3) -> Basis:
	var right: Vector3 = normal.normalized()
	var up: Vector3 = Vector3.UP - right * right.dot(Vector3.UP)
	if up.length_squared() < 0.001:
		up = Vector3.FORWARD - right * right.dot(Vector3.FORWARD)
	up = up.normalized()
	return Basis(right, up, right.cross(up).normalized())

static func owned_by_chunk(position: Vector3, context: Dictionary) -> bool:
	if not context.has("chunk_coordinate"):
		return true
	var coord: Vector3 = vector3(context.chunk_coordinate)
	var size: Vector3 = vector3(context.get("chunk_size",[32,32,32]),Vector3(32,32,32))
	if size.x <= 0 or size.z <= 0:
		return false
	# Default chunk terrain is X/Z. 3D cave chunk ownership is explicitly opt-in.
	if floori(position.x/size.x) != int(coord.x) or floori(position.z/size.z) != int(coord.z):
		return false
	if bool(context.get("chunk_3d",false)) and (size.y <= 0 or floori(position.y/size.y) != int(coord.y)):
		return false
	return true

func instantiate_plan(plan: Array, resolver: Callable) -> Array:
	## resolver(record) returns a cached renderable Node3D or Mesh. Missing assets remain errors.
	var results: Array = []
	for record: Dictionary in plan:
		var resolved: Variant = resolver.call(record)
		var renderable: Variant = resolved
		var error: String = ""
		if resolved is Dictionary:
			error = String(resolved.get("error", ""))
			renderable = resolved.get("node", resolved.get("mesh")) if error.is_empty() else null
		var valid: bool = renderable is Node3D or renderable is Mesh
		if not valid and error.is_empty():
			error = "Resolver returned no valid Node3D or Mesh; missing models are not substituted."
		var result: Dictionary = {"placement":record,"renderable":renderable if valid else null,"ok":valid and error.is_empty(),"resource_metadata":record.resource_metadata,"interaction_metadata":record.interaction_metadata}
		if not error.is_empty():
			result["error"] = error
		results.append(result)
	return results
