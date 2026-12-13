extends SceneTree
## Independent audit of actual GenerationJobs dispatch, worker/cache path and
## synchronous scene assembly. Headless frame gaps are CPU evidence, NOT GPU FPS.
const Generator = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/tests/AuditProbeGenerator.gd")
const Jobs = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/performance/GenerationJobs.gd")
const DNA = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropDNA.gd")
var generator
var jobs
var output_path: String = "res://studio_sources/PredatorIsleEnvironmentGenerator/reports/independent_perf_audit_async.json"
var ids: Array = ["tree_oak", "plant_ferns", "rock_pebble_clusters", "ore_placer_mineral_collections", "ore_titanium__gravel", "cave_cave_popcorn_deposits", "insect_cocoon_clusters", "alien_sponge_like_organic_tissue", "infected_trees"]
var quality: int = 1
var seeds: Array = [24681,785122,963173]
var rows: Array = []
var active: Dictionary = {}
var last_tick: int = 0
var completed_row: Dictionary = {}
var completed_node: Node
var failures: int = 0
func _initialize() -> void:
	var args = OS.get_cmdline_user_args()
	for i in args.size():
		if args[i] == "--report" and i+1 < args.size(): output_path = args[i+1]
		if args[i] == "--quality" and i+1 < args.size(): quality = clampi(int(args[i+1]),0,2)
		if args[i] == "--ids" and i+1 < args.size(): ids = Array(args[i+1].split(","))
		if args[i] == "--seeds" and i+1 < args.size():
			seeds=[]
			for item in args[i+1].split(","): seeds.append(int(item))
	call_deferred("run")
func _process(_delta: float) -> bool:
	var now: int = Time.get_ticks_usec()
	if not active.is_empty() and last_tick > 0:
		active.max_headless_process_frame_gap_ms = maxf(active.max_headless_process_frame_gap_ms,(now-last_tick)/1000.0)
	last_tick = now
	return false
func _completed(_ticket: int, definition: Dictionary, dna: Dictionary, payload: Dictionary, _context: Dictionary) -> void:
	completed_row = {"worker_dispatch_to_completion_ms": (Time.get_ticks_usec()-active.started_us)/1000.0, "cache_hit": payload.get("cache_hit",false)}
	if payload.has("error"):
		completed_row.error = str(payload.error); failures += 1; return
	generator.audit_reset()
	var start: int = Time.get_ticks_usec()
	var result = generator.build_result(definition,dna,payload)
	completed_row.build_result_ms = (Time.get_ticks_usec()-start)/1000.0
	completed_row.merge(generator.audit_stage_ms())
	if result.has("error"):
		completed_row.error = str(result.error); failures += 1; return
	start = Time.get_ticks_usec()
	root.add_child(result.node)
	completed_row.scene_attach_ms = (Time.get_ticks_usec()-start)/1000.0
	completed_row.request_to_scene_attached_ms = (Time.get_ticks_usec()-active.started_us)/1000.0
	completed_row.triangles = result.triangles; completed_row.surfaces = result.surfaces
	completed_row.actual_payload_timing = {}
	for key in ["generation_ms","worker_ms","cache_read_ms","cache_write_ms","cache_hit"]:
		if payload.has(key): completed_row.actual_payload_timing[key] = payload[key]
	completed_node = result.node
func run() -> void:
	generator = Generator.new(); generator.prepare()
	jobs = Jobs.new(); jobs.generator = generator
	jobs.cache.directory = "user://independent_async_audit_%d" % OS.get_process_id()
	DirAccess.make_dir_recursive_absolute(jobs.cache.directory); jobs.cache.clear()
	jobs.completed.connect(_completed); root.add_child(jobs)
	for id in ids:
		if not generator.definitions_by_id.has(id): failures += 1; continue
		var definition: Dictionary = generator.definitions_by_id[id]
		for seed_value in seeds:
			var dna = DNA.normalize({"seed":seed_value,"quality":quality})
			var key = generator.runtime_cache_key(definition,dna) if generator.has_method("runtime_cache_key") else DNA.cache_key(definition,dna)
			jobs.cache.invalidate(key)
			for mode in ["fresh","memory_cached"]:
				completed_row = {}; completed_node = null
				active = {"prop_id":id,"seed":seed_value,"quality":quality,"mode":mode,"started_us":Time.get_ticks_usec(),"max_headless_process_frame_gap_ms":0.0}
				last_tick = active.started_us
				jobs.submit(definition,dna,{"kind":"preview"})
				while completed_row.is_empty(): await process_frame
				# Wait one further process interval so the synchronous build is visible
				# in the observed CPU frame gap instead of only the worker interval.
				await process_frame
				await process_frame
				var row = active.duplicate(); row.erase("started_us"); row.merge(completed_row)
				rows.append(row); active={}
				if completed_node: completed_node.free()
			jobs.cache.invalidate(key)
		print("ASYNC_AUDIT ",id," cases=",rows.size())
	jobs.cache.clear(); jobs.queue_free(); await process_frame
	var report = {"generator_version":DNA.GENERATOR_VERSION,"quality":quality,"seeds":seeds,"engine":Engine.get_version_info(),"cpu":OS.get_processor_name(),"headless":DisplayServer.get_name()=="headless","scope":"Actual GenerationJobs submit→worker/cache→completed signal→production build_result→scene attach; headless frame-gap observation. No UI debounce, visible frame, GPU completion/FPS, desktop or average-PC claim.","definitions":rows,"failures":failures,"complete":true}
	var f=FileAccess.open(output_path,FileAccess.WRITE);f.store_string(JSON.stringify(report,"\t"));f.close()
	generator=null
	print("ASYNC_AUDIT_COMPLETE failures=",failures)
	quit(0 if failures==0 else 1)
