extends SceneTree
const Registry = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropRegistry.gd")
const Generator = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropGenerator.gd")
const DNA = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropDNA.gd")
const Jobs = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/performance/GenerationJobs.gd")
const Cache = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/performance/MeshVariantCache.gd")
var checks: Array = []
var failures: Array = []
func _initialize() -> void: call_deferred("run")
func check(ok: bool, name: String) -> void:
	checks.append({"name": name, "passed": ok})
	if not ok: failures.append(name); push_error(name)
func run() -> void:
	var registry = Registry.new(); registry.load_catalog()
	var generator = Generator.new(); generator.prepare()
	var definition = registry.get_definition("rock_medium_boulders")
	var dna = DNA.normalize({"seed": 66284, "quality": 0})
	var key = DNA.cache_key(definition, dna)
	var jobs = Jobs.new(); jobs.generator = generator
	jobs.cache.directory = "user://cache_safety_regression"
	DirAccess.make_dir_recursive_absolute(jobs.cache.directory)
	var invalid = [{"parts": 3}, {"parts": [3]}, {"parts": [{"vertices": 3}]}, {"parts": [{"vertices": PackedVector3Array([Vector3.ZERO]), "normals": 3}]}, {"parts": [], "components": [3]}, {"parts": [], "components": [{"component_id": "leaf_ovate", "transform": "bad"}]}, {"parts": [], "metadata": []}, {"parts": null}]
	for index in invalid.size():
		var payload: Dictionary = invalid[index]
		check(generator.validate_payload(payload).has("error"), "reject malformed payload %d" % index)
		jobs.cache.clear()
		var file = FileAccess.open(jobs.cache.directory.path_join(key + ".cache"), FileAccess.WRITE)
		file.store_var({"key": key, "version": DNA.GENERATOR_VERSION, "payload": payload}, false)
		file.close()
		var rebuilt = jobs._run({"definition": definition, "dna": dna})
		check(not rebuilt.has("error") and not generator.validate_payload(rebuilt).has("error"), "recover valid-key malformed cache %d" % index)
	jobs.cache.clear()
	var sparse = FileAccess.open(jobs.cache.directory.path_join(key + ".cache"), FileAccess.WRITE)
	sparse.seek(129 * 1024 * 1024); sparse.store_8(0); sparse.close()
	var recovered = jobs._run({"definition": definition, "dna": dna})
	check(not recovered.has("error"), "oversized disk cache is ignored and regenerated")
	jobs.cache.max_memory_bytes = 50000
	for i in 10: jobs.cache.put_payload("budget_" + str(i), recovered)
	check(jobs.cache.memory_bytes <= jobs.cache.max_memory_bytes, "memory cache respects byte budget")
	var malformed = "user://cache_safety_config.json"
	for record in [{"schema_version": [], "prop_id": definition.prop_id, "dna": {}}, {"schema_version": 1, "prop_id": [], "dna": {}}, {"schema_version": 1.5, "prop_id": definition.prop_id, "dna": {}}, {"schema_version": 1, "generator_version": [], "prop_id": definition.prop_id, "dna": {}}]:
		var f = FileAccess.open(malformed, FileAccess.WRITE); f.store_string(JSON.stringify(record)); f.close()
		check(DNA.load_configuration(malformed).has("error"), "configuration header rejects wrong types")
	var legacy = FileAccess.open(malformed, FileAccess.WRITE)
	legacy.store_string(JSON.stringify({"schema_version": 1, "generator_version": "0.1.0", "prop_id": definition.prop_id, "dna": dna})); legacy.close()
	var restored = DNA.load_configuration(malformed)
	check(not restored.has("error") and restored.has("warning"), "older generator config restores with appearance warning")
	check(restored.get("dna", {}) == dna, "older generator warning does not alter saved parameters")
	check(not DNA.validate_parameters({"height": {}}, {"height": 2.0}).is_empty(), "numeric family parameter rejects object")
	check(not DNA.validate_parameters({"canopy_dimensions": [1, {}, 3]}, {}).is_empty(), "vector family parameter rejects object")
	jobs.cache.clear(); jobs.free()
	var report = {"passed": failures.is_empty(), "checks": checks, "failures": failures}
	var file = FileAccess.open("res://studio_sources/PredatorIsleEnvironmentGenerator/reports/cache_safety_tests.json", FileAccess.WRITE); file.store_string(JSON.stringify(report, "\t")); file.close()
	print("CACHE_SAFETY ", checks.size(), " checks / ", failures.size(), " failures")
	quit(0 if failures.is_empty() else 1)
