extends SceneTree
const Registry = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropRegistry.gd")
const Generator = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropGenerator.gd")
const Jobs = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/performance/GenerationJobs.gd")
const DNA = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropDNA.gd")
func _initialize() -> void: call_deferred("run")
func run() -> void:
	var registry = Registry.new(); registry.load_catalog()
	var generator = Generator.new(); generator.prepare()
	var jobs = Jobs.new(); jobs.generator = generator
	jobs.cache.directory = "user://timing_test_%d" % Time.get_ticks_usec()
	DirAccess.make_dir_recursive_absolute(jobs.cache.directory)
	var request = {"definition": registry.get_definition("rock_medium_boulders"), "dna": DNA.normalize({"seed": 87422})}
	var checks = []
	for source in ["fresh", "memory", "disk"]:
		if source == "disk":
			var directory = jobs.cache.directory
			jobs.cache = load("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/performance/MeshVariantCache.gd").new()
			jobs.cache.directory = directory
		var payload = jobs._run(request)
		var result = generator.build_result(request.definition, request.dna, payload)
		assert(not result.has("error"))
		assert(payload.cache_source == source)
		assert(payload.worker_ms >= 0.0 and result.assembly_ms >= 0.0)
		assert(is_equal_approx(result.full_pipeline_ms, payload.worker_ms + result.assembly_ms))
		assert(result.metadata.has("performance_budget"))
		checks.append({"source": source, "worker_ms": payload.worker_ms, "assembly_ms": result.assembly_ms, "full_pipeline_ms": result.full_pipeline_ms})
		result.node.free()
	jobs.cache.clear(); DirAccess.remove_absolute(jobs.cache.directory); jobs.free()
	var file = FileAccess.open("res://studio_sources/PredatorIsleEnvironmentGenerator/reports/performance_timing_tests.json", FileAccess.WRITE)
	file.store_string(JSON.stringify({"passed": true, "checks": checks}, "\t"))
	print("TIMING_CHECKS_PASSED ", checks)
	quit()
