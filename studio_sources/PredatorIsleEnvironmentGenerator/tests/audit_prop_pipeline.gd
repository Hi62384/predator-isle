extends SceneTree
## Reproducible, fresh-payload CPU pipeline audit. Run with --headless for CPU
## evidence only, or a permitted real renderer for CPU submission timings.
## Does not claim GPU completion/FPS, average-PC latency, or full UI latency.
const Generator = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/tests/AuditProbeGenerator.gd")
const DNA = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropDNA.gd")
const Cache = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/performance/MeshVariantCache.gd")
const Exporter = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropExporter.gd")
var output_path: String = "res://studio_sources/PredatorIsleEnvironmentGenerator/reports/independent_perf_audit.json"
var quality: int = 1
var seeds: Array = [24681]
var ids: Array = []
var max_cases: int = 0
var warm_cache: bool = true
var export_dir: String = ""
var report: Dictionary = {}
var generator
var cache
var failure_count: int = 0
var resume_run: bool = false
var parameter_overrides: Dictionary = {}
var dna_overrides: Dictionary = {}
var progress_file: FileAccess
func _initialize() -> void:
	var args = OS.get_cmdline_user_args()
	for i in args.size():
		if args[i] == "--report" and i + 1 < args.size(): output_path = args[i+1]
		if args[i] == "--quality" and i + 1 < args.size(): quality = clampi(int(args[i+1]), 0, 2)
		if args[i] == "--seeds" and i + 1 < args.size():
			seeds = []
			for seed_text in args[i+1].split(","): seeds.append(int(seed_text))
		if args[i] == "--ids" and i + 1 < args.size(): ids = Array(args[i+1].split(","))
		if args[i] == "--limit" and i + 1 < args.size(): max_cases = int(args[i+1])
		if args[i] == "--no-warm": warm_cache = false
		if args[i] == "--resume": resume_run = true
		if args[i] == "--dna-json" and i + 1 < args.size():
			var parsed = JSON.parse_string(args[i+1])
			if parsed is Dictionary: dna_overrides = parsed
		if args[i] == "--params-json" and i + 1 < args.size():
			var parsed = JSON.parse_string(args[i+1])
			if parsed is Dictionary: parameter_overrides = parsed
		if args[i] == "--export-dir" and i + 1 < args.size(): export_dir = args[i+1]
	call_deferred("run")
func elapsed_ms(started: int) -> float:
	return (Time.get_ticks_usec() - started) / 1000.0
func source_hashes() -> Dictionary:
	var result: Dictionary = {}
	for sub in ["assets", "biomes", "core", "generators", "geometry", "integration", "materials", "performance", "ui"]:
		for filename in DirAccess.get_files_at("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/" + sub):
			if filename.ends_with(".gd"):
				var path = "res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/" + sub + "/" + filename
				result[path] = FileAccess.get_sha256(path)
	for directory in ["res://studio_sources/PredatorIsleEnvironmentGenerator/assets/hybrid_components", "res://studio_sources/PredatorIsleEnvironmentGenerator/assets/hybrid_components/textures", "res://studio_sources/PredatorIsleEnvironmentGenerator/assets/material_surfaces"]:
		for filename in DirAccess.get_files_at(directory):
			if filename.get_extension() in ["obj", "mtl", "png", "json"]:
				var path: String = directory.path_join(filename)
				result[path] = FileAccess.get_sha256(path)
	for path in ["res://studio_sources/PredatorIsleEnvironmentGenerator/definitions/props.json", "res://studio_sources/PredatorIsleEnvironmentGenerator/definitions/premade_assets.json", "res://studio_sources/PredatorIsleEnvironmentGenerator/definitions/curated_catalog.json", "res://studio_sources/PredatorIsleEnvironmentGenerator/definitions/legacy_tree_defaults_095.json"]:
		result[path] = FileAccess.get_sha256(path)
	return result
func read_proc_status() -> String:
	var file = FileAccess.open("/proc/self/status", FileAccess.READ)
	if not file: return ""
	var lines: PackedStringArray = []
	while not file.eof_reached(): lines.append(file.get_line())
	return "\n".join(lines)
func memory_rss() -> int:
	if OS.get_name() != "Linux": return -1
	var text: String = read_proc_status()
	for line in text.split("\n"):
		if line.begins_with("VmRSS:"): return int(line.trim_prefix("VmRSS:").strip_edges().split(" ", false)[0].trim_suffix("kB")) * 1024
	return -1
func cpu_info() -> Dictionary:
	var result: Dictionary = {"processor_name": OS.get_processor_name(), "logical_processor_count": OS.get_processor_count(), "os": OS.get_name(), "headless": DisplayServer.get_name() == "headless", "display_server": DisplayServer.get_name(), "rendering_method": RenderingServer.get_current_rendering_method()}
	if OS.get_name() == "Linux":
		for line in read_proc_status().split("\n"):
			if line.begins_with("Cpus_allowed_list:"): result.cpu_affinity = line.split(":", true, 1)[1].strip_edges()
	return result
func mesh_check(node: Node) -> Dictionary:
	var errors: Array = []
	var bytes: int = 0
	var degenerate: int = 0
	var tiny_area: int = 0
	var opposed: int = 0
	for mesh_node in Generator._mesh_nodes(node):
		for surface in mesh_node.mesh.get_surface_count():
			var a = mesh_node.mesh.surface_get_arrays(surface)
			var v = a[Mesh.ARRAY_VERTEX]
			var n = a[Mesh.ARRAY_NORMAL]
			var ix = a[Mesh.ARRAY_INDEX]
			for pair in [[Mesh.ARRAY_VERTEX,12],[Mesh.ARRAY_NORMAL,12],[Mesh.ARRAY_TANGENT,4],[Mesh.ARRAY_TEX_UV,8],[Mesh.ARRAY_COLOR,16],[Mesh.ARRAY_INDEX,4]]:
				if a[pair[0]] != null: bytes += a[pair[0]].size() * pair[1]
			if v == null or v.is_empty(): errors.append("empty_vertices"); continue
			if n == null or n.size() != v.size(): errors.append("invalid_normal_count"); continue
			for point in v:
				if not point.is_finite(): errors.append("nonfinite_vertex"); break
			for normal in n:
				if not normal.is_finite() or normal.length_squared() < 0.00001: errors.append("invalid_normal"); break
			for channel in [Mesh.ARRAY_TEX_UV, Mesh.ARRAY_TANGENT]:
				if a[channel] != null:
					if a[channel].size() != v.size() * (4 if channel == Mesh.ARRAY_TANGENT else 1): errors.append("attribute_count_mismatch")
					for value in a[channel]:
						if (value is Vector2 and not value.is_finite()) or (value is float and not is_finite(value)): errors.append("nonfinite_attribute"); break
			if ix == null or ix.is_empty(): ix = range(v.size())
			if ix.size() % 3 != 0: errors.append("nontriangular_indices"); continue
			var bad_index: bool = false
			for index in ix:
				if index < 0 or index >= v.size(): errors.append("index_out_of_range"); bad_index = true; break
			if bad_index: continue
			for i in range(0, ix.size(), 3):
				var x = ix[i]; var y = ix[i+1]; var z = ix[i+2]
				var ab: Vector3 = v[z] - v[x]
				var ac: Vector3 = v[y] - v[x]
				var face: Vector3 = ab.cross(ac)
				var cross_squared: float = face.length_squared()
				var edge_product: float = ab.length_squared() * ac.length_squared()
				if cross_squared < 1.0e-18: tiny_area += 1
				# Degeneracy must be scale-independent: tiny valid isosurface
				# triangles must not be removed and turn a closed surface into holes.
				if edge_product == 0.0 or cross_squared / edge_product < 1.0e-10: degenerate += 1; continue
				if face.normalized().dot((n[x]+n[y]+n[z]).normalized()) < -0.15: opposed += 1
	return {"errors": errors, "mesh_buffer_bytes_estimate": bytes, "degenerate_triangles": degenerate, "tiny_area_triangles_advisory": tiny_area, "degeneracy_criterion": "zero-length edge or sin(angle)^2 < 1e-10; absolute cross^2<1e-18 recorded separately", "opposed_face_normals": opposed}
func build_timed(definition: Dictionary, dna: Dictionary, payload: Dictionary) -> Dictionary:
	generator.audit_reset()
	var started: int = Time.get_ticks_usec()
	var result: Dictionary = generator.build_result(definition, dna, payload)
	var metrics: Dictionary = {"build_result_ms": elapsed_ms(started)}
	metrics.merge(generator.audit_stage_ms())
	if not result.has("error"):
		started = Time.get_ticks_usec()
		root.add_child(result.node)
		metrics.attach_node_ms = elapsed_ms(started)
		metrics.synchronous_main_thread_ms = metrics.build_result_ms + metrics.attach_node_ms
		metrics.triangles = result.triangles; metrics.vertices = result.vertices; metrics.surfaces = result.surfaces
	else: metrics.error = str(result.error)
	return {"result": result, "metrics": metrics}
func run_case(definition: Dictionary, seed_value: int) -> Dictionary:
	var input_dna: Dictionary = dna_overrides.duplicate(true)
	input_dna.seed = seed_value; input_dna.quality = quality; input_dna.params = parameter_overrides
	var dna: Dictionary = DNA.normalize(input_dna)
	var row: Dictionary = {"prop_id": definition.prop_id, "family": definition.generator_family, "method": definition.generation_method, "seed": seed_value, "quality": quality, "status": "not_run", "rss_before": memory_rss(), "params": parameter_overrides, "dna": dna}
	var missing: Array = generator.assets.missing_assets([definition])
	var started: int = Time.get_ticks_usec()
	var key: String = generator.runtime_cache_key(definition, dna) if generator.has_method("runtime_cache_key") else DNA.cache_key(definition, dna)
	var key_ms: float = elapsed_ms(started)
	cache.invalidate(key)
	started = Time.get_ticks_usec()
	var payload: Dictionary = cache.get_payload(key)
	var miss_ms: float = elapsed_ms(started)
	if not payload.is_empty(): row.error = "isolated fresh cache unexpectedly hit"; row.status = "failed"; return row
	generator.audit_reset()
	started = Time.get_ticks_usec()
	payload = generator.generate(definition, dna)
	var generate_ms: float = elapsed_ms(started)
	started = Time.get_ticks_usec()
	var valid: Dictionary = generator.validate_payload(payload)
	var validate_ms: float = elapsed_ms(started)
	if valid.has("error"):
		row.error = str(valid.error); row.status = "missing_external_asset" if not missing.is_empty() else "failed"
		row.missing_dependencies = missing
		return row
	started = Time.get_ticks_usec()
	cache.put_payload(key, payload)
	var write_ms: float = elapsed_ms(started)
	var built: Dictionary = build_timed(definition, dna, payload)
	var result: Dictionary = built.result
	if result.has("error"):
		row.error = str(result.error); row.status = "missing_external_asset" if not missing.is_empty() else "failed"; row.missing_dependencies = missing
		cache.invalidate(key)
		return row
	row.status = "generated"
	row.fresh = {"cache_key_ms": key_ms, "cache_miss_ms": miss_ms, "generate_wrapper_ms": generate_ms, "internal_geometry_reported_ms": payload.get("generation_ms", -1.0), "worker_validation_ms": validate_ms, "cache_write_ms": write_ms}
	row.fresh.merge(built.metrics)
	row.fresh.worker_cpu_ms = key_ms + miss_ms + generate_ms + validate_ms + write_ms
	row.fresh.full_cpu_pipeline_ms = row.fresh.worker_cpu_ms + row.fresh.synchronous_main_thread_ms
	row.parts = payload.get("parts", []).size(); row.component_instances = payload.get("components", []).size()
	row.payload_bytes_estimate = cache._estimate_bytes(payload)
	row.static_memory_bytes = int(Performance.get_monitor(Performance.MEMORY_STATIC))
	row.rss_after_build = memory_rss()
	started = Time.get_ticks_usec()
	row.mesh_check = mesh_check(result.node)
	row.correctness_check_ms_excluded = elapsed_ms(started)
	if not row.mesh_check.errors.is_empty() or not missing.is_empty(): row.status = "failed"
	if not export_dir.is_empty():
		DirAccess.make_dir_recursive_absolute(export_dir)
		row.visual_export = Exporter.export_prop(result.node, export_dir.path_join("%s_q%d_s%d.glb" % [definition.prop_id,quality,seed_value]))
	result.node.free()
	if warm_cache:
		for mode in ["memory", "disk"]:
			if mode == "disk":
				cache.memory.clear(); cache.memory_order.clear(); cache.memory_weights.clear(); cache.memory_bytes = 0
			started = Time.get_ticks_usec()
			payload = cache.get_payload(key)
			var read_ms: float = elapsed_ms(started)
			started = Time.get_ticks_usec()
			valid = generator.validate_payload(payload)
			var cached_validation_ms: float = elapsed_ms(started)
			started = Time.get_ticks_usec()
			payload = payload.duplicate(true)
			var duplicate_ms: float = elapsed_ms(started)
			built = build_timed(definition, dna, payload)
			row[mode+"_cached"] = {"cache_read_ms": read_ms, "worker_validation_ms": cached_validation_ms, "payload_duplicate_ms": duplicate_ms}
			row[mode+"_cached"].merge(built.metrics)
			row[mode+"_cached"].full_cpu_pipeline_ms = key_ms + read_ms + cached_validation_ms + duplicate_ms + built.metrics.get("synchronous_main_thread_ms",0.0)
			if built.result.has("error") or valid.has("error"):
				row.status = "failed"; row.error = "cached rebuild failed"
			else: built.result.node.free()
	cache.invalidate(key)
	return row
func save_report() -> void:
	var file = FileAccess.open(output_path + ".tmp", FileAccess.WRITE)
	if file:
		file.store_string(JSON.stringify(report, "\t")); file.close()
		DirAccess.rename_absolute(output_path + ".tmp", output_path)
func run() -> void:
	var start: int = Time.get_ticks_usec()
	report = {"schema": 1, "generator_version": DNA.GENERATOR_VERSION, "engine": Engine.get_version_info(), "machine": cpu_info(), "source_hashes_before": source_hashes(), "quality": quality, "seeds": seeds, "definitions": [], "scope": "Fresh payload CPU pipeline including cache key/miss, full generate wrapper, validation, serialization, main-thread build/assembly/material/ArrayMesh/tangents and scene attachment. Mesh correctness checks, startup, UI event queue, frames and export excluded and separately stated. Nested build stage timings overlap; do not sum. Headless ArrayMesh submission is NOT GPU upload completion or rendered-frame performance.", "limits": ["Cloud CPU is not a representative average user's PC.", "Serial benchmark stage sum measures CPU work, not asynchronous UI request-to-first-visible-frame latency.", "Generator/material caches warm naturally across definitions; each geometry payload is freshly generated.", "Memory/disk payload cache hits still rebuild meshes and materials; not ready-to-render mesh hits."]}
	report.parameter_overrides = parameter_overrides
	report.dna_overrides = dna_overrides
	var completed_cases: Dictionary = {}
	if resume_run and FileAccess.file_exists(output_path):
		var prior = JSON.parse_string(FileAccess.get_file_as_string(output_path))
		if not prior is Dictionary or prior.source_hashes_before != report.source_hashes_before or prior.quality != quality or prior.seeds != seeds or prior.get("parameter_overrides", {}) != parameter_overrides or prior.get("dna_overrides", {}) != dna_overrides:
			push_error("Cannot resume against different source hashes, quality, seeds or parameters."); quit(2); return
		report.definitions = prior.definitions
		for row in report.definitions: completed_cases[str(row.prop_id)+":"+str(row.seed)] = true
		if FileAccess.file_exists(output_path + ".jsonl"):
			for line in FileAccess.get_file_as_string(output_path + ".jsonl").split("\n",false):
				var row = JSON.parse_string(line)
				if row is Dictionary and not completed_cases.has(str(row.prop_id)+":"+str(row.seed)):
					report.definitions.append(row); completed_cases[str(row.prop_id)+":"+str(row.seed)] = true
		for row in report.definitions:
			if row.status == "failed": failure_count += 1
		report.resumed_prior_cases = report.definitions.size()
		progress_file = FileAccess.open(output_path + ".jsonl", FileAccess.READ_WRITE)
		if progress_file: progress_file.seek_end()
	else:
		progress_file = FileAccess.open(output_path + ".jsonl", FileAccess.WRITE)
	save_report()
	var prep: int = Time.get_ticks_usec()
	generator = Generator.new(); generator.prepare()
	report.prepare_ms = elapsed_ms(prep)
	cache = Cache.new()
	cache.directory = "user://independent_perf_audit_%d" % OS.get_process_id()
	DirAccess.make_dir_recursive_absolute(cache.directory)
	cache.clear()
	var catalog = JSON.parse_string(FileAccess.get_file_as_string("res://studio_sources/PredatorIsleEnvironmentGenerator/definitions/props.json"))
	report.catalog_total = catalog.size()
	var count: int = report.definitions.size()
	for definition in catalog:
		if not ids.is_empty() and not ids.has(str(definition.prop_id)): continue
		for seed_value in seeds:
			if completed_cases.has(str(definition.prop_id)+":"+str(seed_value)): continue
			var row: Dictionary = run_case(definition, int(seed_value))
			report.definitions.append(row)
			if progress_file:
				progress_file.store_line(JSON.stringify(row)); progress_file.flush()
			if row.status == "failed": failure_count += 1
			count += 1
			if count % 25 == 0:
				print("AUDIT_PROGRESS ", count, " ", definition.prop_id)
				save_report()
			await process_frame
			if max_cases > 0 and count >= max_cases: break
		if max_cases > 0 and count >= max_cases: break
	cache.clear()
	if progress_file: progress_file.close()
	report.source_hashes_after = source_hashes()
	report.source_unchanged = report.source_hashes_before == report.source_hashes_after
	report.failure_count = failure_count
	report.elapsed_seconds = elapsed_ms(start) / 1000.0
	report.complete = true
	save_report()
	print("AUDIT_COMPLETE cases=", count, " failed=", failure_count, " elapsed_s=", report.elapsed_seconds)
	generator = null
	quit(0 if failure_count == 0 and report.source_unchanged else 1)
