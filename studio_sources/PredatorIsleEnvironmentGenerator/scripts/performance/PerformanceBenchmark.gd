extends RefCounted
## Portable end-to-end CPU benchmark. Never treats cached geometry as fresh work.
const Registry = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropRegistry.gd")
const Generator = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropGenerator.gd")
const DNA = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropDNA.gd")
const Jobs = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/performance/GenerationJobs.gd")
const SAMPLES = ["tree_oak", "tree_pine", "plant_ferns", "rock_medium_boulders", "ore_copper", "ore_gold", "ore_coal", "crystal_crystal_clusters", "cave_stalactites", "fungus_mushroom_clusters", "root_vine_fallen_logs", "insect_giant_termite_mounds", "alien_sponge_like_organic_tissue", "insect_cocoon_clusters", "alien_alien_biomass_masses", "ore_titanium__gravel", "fungus_coral_like_fungi"]
func run(tree: SceneTree, output_path: String, all_catalog: bool = false) -> int:
	var registry = Registry.new()
	if not registry.load_catalog(): return _save(output_path, {"error": registry.errors}, 1)
	var report = {"generator_version": DNA.GENERATOR_VERSION, "cpu": OS.get_processor_name(), "logical_processors": OS.get_processor_count(), "os": OS.get_name(), "engine": Engine.get_version_info().string, "renderer": RenderingServer.get_current_rendering_method(), "all_catalog": all_catalog, "seeds": [785122, 24681, 985417], "catalog_sha256": FileAccess.get_sha256("res://studio_sources/PredatorIsleEnvironmentGenerator/definitions/props.json"), "quality": 1, "target_ms": 1000.0, "rows": [], "missing": [], "errors": [], "scope": "CPU elapsed from fresh worker invocation through validation, cache lookup/write, hybrid assembly, material and mesh resource construction, collision and metadata. Each case has a new generator/material/component cache. Engine imports may remain warm. No GPU synchronization, frame-rate, export, startup or queue-wait measurement. Cache timings separate. Not a guarantee for other computers."}
	var directory = "user://environment_prop_studio_performance_probe_%d" % Time.get_ticks_usec()
	DirAccess.make_dir_recursive_absolute(directory)
	for definition in registry.definitions:
		if not all_catalog and not definition.prop_id in SAMPLES: continue
		for seed in report.seeds:
			var generator = Generator.new()
			generator.prepare()
			var jobs = Jobs.new()
			jobs.generator = generator
			jobs.cache.directory = directory
			var dna = DNA.normalize({"seed": seed, "quality": 1})
			var request = {"definition": definition, "dna": dna}
			var start = Time.get_ticks_usec()
			var payload = jobs._run(request)
			var raw_finished = Time.get_ticks_usec()
			var result = generator.build_result(definition, dna, payload)
			var elapsed = float(Time.get_ticks_usec() - start) / 1000.0
			if result.has("error"):
				var entry = {"prop_id": definition.prop_id, "seed": seed, "error": result.error}
				if result.has("missing_asset") and not generator.assets.has_asset(str(result.missing_asset)): report.missing.append(entry)
				else: report.errors.append(entry)
				jobs.cache.clear(); jobs.free()
				break
			if payload.get("cache_source") != "fresh": report.errors.append({"prop_id": definition.prop_id, "error": "Fresh probe unexpectedly reused a cache"})
			var row = {"prop_id": definition.prop_id, "family": definition.generator_family, "seed": seed, "triangles": result.triangles, "surfaces": result.surfaces, "fresh_ms": elapsed, "geometry_ms": payload.get("generation_ms", 0.0), "worker_ms": float(raw_finished - start) / 1000.0, "assembly_ms": result.assembly_ms, "under_one_second": elapsed <= 1000.0}
			result.node.free()
			# Measure genuine memory and then disk hits, including rebuilding resources.
			for source in ["memory", "disk"]:
				if source == "disk":
					jobs.cache = load("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/performance/MeshVariantCache.gd").new()
					jobs.cache.directory = directory
				start = Time.get_ticks_usec()
				payload = jobs._run(request)
				result = generator.build_result(definition, dna, payload)
				row[source + "_ms"] = float(Time.get_ticks_usec() - start) / 1000.0
				if result.has("error") or payload.get("cache_source") != source:
					report.errors.append({"prop_id": definition.prop_id, "error": "Cache probe did not execute expected " + source + " route"})
				if result.has("node"): result.node.free()
			jobs.cache.clear(); jobs.free()
			report.rows.append(row)
			print("BENCHMARK ", definition.prop_id, " seed=", seed, " fresh_ms=", elapsed, " triangles=", row.triangles)
			await tree.process_frame
	DirAccess.remove_absolute(directory)
	var timings: Array = []
	var over = 0
	var unique = {}
	var missing_unique = {}
	var assemblies: Array = []
	for entry in report.missing: missing_unique[entry.prop_id] = true
	for row in report.rows:
		unique[row.prop_id] = true
		assemblies.append(row.assembly_ms)
		timings.append(row.fresh_ms)
		if not row.under_one_second: over += 1
	timings.sort()
	assemblies.sort()
	report["summary"] = {"unique_generated": unique.size(), "unique_missing": missing_unique.size(), "median_fresh_ms": timings[timings.size() / 2] if not timings.is_empty() else 0.0, "max_assembly_ms": assemblies.back() if not assemblies.is_empty() else 0.0, "p95_assembly_ms": assemblies[mini(assemblies.size() - 1, int(ceil(assemblies.size() * 0.95)) - 1)] if not assemblies.is_empty() else 0.0, "cases": timings.size(), "over_one_second": over, "max_fresh_ms": timings.back() if not timings.is_empty() else 0.0, "p95_fresh_ms": timings[mini(timings.size() - 1, int(ceil(timings.size() * 0.95)) - 1)] if not timings.is_empty() else 0.0, "errors": report.errors.size()}
	return _save(output_path, report, 0 if report.errors.is_empty() and not timings.is_empty() else 1)
func _save(path: String, data: Dictionary, code: int) -> int:
	var file = FileAccess.open(path, FileAccess.WRITE)
	if not file:
		push_error("Cannot write benchmark report: " + path)
		return 1
	file.store_string(JSON.stringify(data, "\t"))
	print("BENCHMARK_REPORT ", ProjectSettings.globalize_path(path))
	return code
