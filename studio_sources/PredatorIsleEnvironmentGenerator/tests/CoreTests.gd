extends SceneTree
const Registry = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropRegistry.gd")
const Generator = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropGenerator.gd")
const DNA = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropDNA.gd")
const Cache = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/performance/MeshVariantCache.gd")
const Exporter = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropExporter.gd")
var checks: Array = []
var failures: Array = []
var sample_records: Array = []
func _initialize() -> void: call_deferred("run")
func check(condition: bool, name: String, detail: Variant = "") -> void:
	checks.append({"name": name, "passed": condition, "detail": detail})
	if not condition: failures.append({"name": name, "detail": detail}); push_error(name + ": " + str(detail))
func run() -> void:
	var registry = Registry.new()
	check(registry.load_catalog(), "catalog loads", registry.errors)
	var generator = Generator.new()
	generator.prepare()
	var directory = ProjectSettings.globalize_path("res://studio_sources/PredatorIsleEnvironmentGenerator/reports/core_exports")
	DirAccess.make_dir_recursive_absolute(directory)
	var dna = DNA.normalize({"seed": 785122, "quality": 1})
	var ids = ["tree_oak", "plant_ferns", "rock_medium_boulders", "ore_copper", "ore_gold", "ore_coal", "crystal_crystal_clusters", "cave_stalactites", "fungus_small_mushrooms", "root_vine_fallen_logs", "insect_giant_termite_mounds", "alien_brain_like_neural_masses"]
	for id in ids:
		var d = registry.get_definition(id)
		if d.is_empty():
			check(false, "sample definition exists", id)
			continue
		var payload = generator.generate(d, dna)
		var valid = generator.validate_payload(payload)
		check(not valid.has("error"), id + " valid payload", valid)
		if valid.has("error"): continue
		var result = generator.build_result(d, dna, payload)
		check(not result.has("error"), id + " builds scene", result.get("error", ""))
		if result.has("error"): continue
		check(result.triangles > 0 and result.bounds.size.length() > 0, id + " visible mesh")
		var glb = Exporter.export_prop(result.node, directory.path_join(id + ".glb"))
		check(not glb.has("error"), id + " exports GLB", glb)
		if not glb.has("error"):
			var loaded = generator.assets.instantiate_path(glb.path)
			check(not loaded.has("error"), id + " GLB reimports", loaded.get("error", ""))
			if not loaded.has("error"):
				var before: AABB = result.bounds
				var after: AABB = generator.compute_bounds(loaded.node)
				check(before.size.distance_to(after.size) < 0.01, id + " round-trip bounds", {"before": str(before), "after": str(after)})
				loaded.node.free()
		if id == "rock_medium_boulders":
			for suffix in ["obj", "tscn", "res"]:
				var exported = Exporter.export_prop(result.node, directory.path_join(id + "." + suffix))
				check(not exported.has("error"), "export " + suffix, exported)
		sample_records.append({"prop_id": id, "triangles": result.triangles, "vertices": result.vertices, "ms": result.generation_ms, "bounds": str(result.bounds), "file": id + ".glb"})
		result.node.free()
	var definition = registry.get_definition("rock_medium_boulders")
	var payload = generator.generate(definition, dna)
	var key = DNA.cache_key(definition, dna)
	var cache = Cache.new()
	cache.directory = "user://test_cache_core"
	DirAccess.make_dir_recursive_absolute(cache.directory)
	cache.clear()
	cache.put_payload(key, payload)
	check(not cache.get_payload(key).is_empty(), "memory cache hit")
	cache = Cache.new(); cache.directory = "user://test_cache_core"
	check(not cache.get_payload(key).is_empty(), "persistent disk cache hit")
	check(cache.disk_hits == 1, "disk cache counted")
	var different = dna.duplicate(true); different.quality = 0
	check(DNA.cache_key(definition, different) != key, "quality invalidates cache")
	different = dna.duplicate(true); different.seed += 1
	check(DNA.cache_key(definition, different) != key, "seed invalidates cache")
	var config_path = directory.path_join("test_config.json")
	check(DNA.save_configuration(config_path, definition.prop_id, dna) == OK, "save config")
	var loaded_config = DNA.load_configuration(config_path)
	check(not loaded_config.has("error") and loaded_config.dna == dna, "configuration round-trip")
	var malformed_path = directory.path_join("malformed_config.json")
	var malformed = FileAccess.open(malformed_path, FileAccess.WRITE)
	malformed.store_string('{"schema_version":1,"prop_id":"rock_medium_boulders","dna":{"seed":[],"size":{}}}')
	malformed.close()
	check(DNA.load_configuration(malformed_path).has("error"), "malformed numeric config rejected")
	var report = {"checks": checks, "failures": failures, "samples": sample_records, "passed": failures.is_empty(), "engine": Engine.get_version_info(), "renderer": "headless; images require separate Blender QA"}
	var file = FileAccess.open("res://studio_sources/PredatorIsleEnvironmentGenerator/reports/core_tests.json", FileAccess.WRITE)
	file.store_string(JSON.stringify(report, "\t"))
	print("CORE_TESTS checks=", checks.size(), " failures=", failures.size())
	quit(0 if failures.is_empty() else 1)
