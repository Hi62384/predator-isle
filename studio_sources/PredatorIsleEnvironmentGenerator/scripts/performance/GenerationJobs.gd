extends Node
signal completed(ticket: int, definition: Dictionary, dna: Dictionary, payload: Dictionary, context: Dictionary)
signal started(ticket: int, context: Dictionary)
const DNA = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropDNA.gd")
const Cache = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/performance/MeshVariantCache.gd")
var generator
var cache = Cache.new()
var thread: Thread
var queue: Array = []
var current: Dictionary = {}
var sequence = 0
var epoch = 0
var busy = false
func submit(definition: Dictionary, dna: Dictionary, context: Dictionary = {}) -> int:
	sequence += 1
	var request = {"ticket": sequence, "epoch": epoch, "definition": definition.duplicate(true), "dna": DNA.normalize(dna), "context": context.duplicate(true)}
	if context.get("kind", "preview") == "preview":
		queue = queue.filter(func(item): return item.context.get("kind", "preview") != "preview")
	queue.append(request)
	return sequence
func cancel_all() -> void:
	epoch += 1
	queue.clear()
func _process(_delta: float) -> void:
	if thread and not thread.is_alive():
		var payload = thread.wait_to_finish()
		thread = null
		busy = false
		if current.epoch == epoch: completed.emit(current.ticket, current.definition, current.dna, payload, current.context)
		current = {}
	if not thread and not queue.is_empty():
		current = queue.pop_front()
		busy = true
		started.emit(current.ticket, current.context)
		thread = Thread.new()
		var err = thread.start(_run.bind(current))
		if err != OK:
			thread = null
			busy = false
			completed.emit(current.ticket, current.definition, current.dna, {"error": "Could not start generation worker"}, current.context)
func _run(request: Dictionary) -> Dictionary:
	var started_usec = Time.get_ticks_usec()
	var family = str(request.definition.get("generator_family", ""))
	if request.definition.get("generation_method") != "premade" and family != "premade":
		if not generator.generators.has(family) or not generator.generators[family] or not generator.generators[family].has_method("generate"):
			return {"error": "Generator is unavailable; cached meshes cannot mask a missing implementation: " + family}
	var key = generator.runtime_cache_key(request.definition, request.dna)
	var disk_hits_before = cache.disk_hits
	var payload = cache.get_payload(key)
	if not payload.is_empty() and generator.validate_payload(payload).has("error"):
		cache.invalidate(key)
		payload = {}
	if not payload.is_empty():
		var copy = payload.duplicate(true)
		copy["cache_hit"] = true
		copy["cache_source"] = "disk" if cache.disk_hits > disk_hits_before else "memory"
		copy["worker_ms"] = float(Time.get_ticks_usec() - started_usec) / 1000.0
		return copy
	payload = generator.generate(request.definition, request.dna)
	var valid = generator.validate_payload(payload)
	if valid.has("error"): return valid
	cache.put_payload(key, payload)
	payload["cache_hit"] = false
	payload["cache_source"] = "fresh"
	payload["worker_ms"] = float(Time.get_ticks_usec() - started_usec) / 1000.0
	return payload
func _exit_tree() -> void:
	cancel_all()
	if thread:
		thread.wait_to_finish()
		thread = null
