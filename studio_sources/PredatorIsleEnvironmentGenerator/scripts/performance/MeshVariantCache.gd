extends RefCounted
const DNA = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropDNA.gd")
var directory = "user://environment_prop_studio_mesh_cache"
var memory: Dictionary = {}
var memory_order: Array = []
var max_memory_entries = 24
var max_memory_bytes = 96 * 1024 * 1024
var memory_bytes = 0
var memory_weights: Dictionary = {}
var max_disk_bytes = 512 * 1024 * 1024
var writes = 0
var hits = 0
var disk_hits = 0
var misses = 0
func _init() -> void:
	DirAccess.make_dir_recursive_absolute(directory)
func get_payload(key: String) -> Dictionary:
	if memory.has(key):
		hits += 1
		return memory[key]
	var path = directory.path_join(key + ".cache")
	if FileAccess.file_exists(path):
		var file = FileAccess.open(path, FileAccess.READ)
		if file and file.get_length() <= 128 * 1024 * 1024:
			var record = file.get_var(false)
			if record is Dictionary and record.get("version") == DNA.GENERATOR_VERSION and record.get("key") == key and record.get("payload") is Dictionary:
				disk_hits += 1
				_remember(key, record.payload)
				return record.payload
	misses += 1
	return {}
func put_payload(key: String, payload: Dictionary) -> void:
	if payload.has("error"): return
	_remember(key, payload)
	var target = directory.path_join(key + ".cache")
	var tmp = target + ".tmp"
	var file = FileAccess.open(tmp, FileAccess.WRITE)
	if not file: return
	file.store_var({"version": DNA.GENERATOR_VERSION, "key": key, "payload": payload}, false)
	file.close()
	DirAccess.rename_absolute(tmp, target)
	writes += 1
	if writes % 8 == 1: _prune_disk()
func _remember(key: String, payload: Dictionary) -> void:
	if memory.has(key):
		memory_order.erase(key)
		memory_bytes -= int(memory_weights.get(key, 0))
	memory[key] = payload
	memory_order.append(key)
	var weight = _estimate_bytes(payload)
	memory_weights[key] = weight
	memory_bytes += weight
	while memory_order.size() > max_memory_entries or memory_bytes > max_memory_bytes:
		var old = memory_order.pop_front()
		memory_bytes -= int(memory_weights.get(old, 0))
		memory_weights.erase(old)
		memory.erase(old)
func clear() -> void:
	memory.clear()
	memory_order.clear()
	memory_weights.clear()
	memory_bytes = 0
	var dir = DirAccess.open(directory)
	if dir:
		for filename in dir.get_files():
			if filename.ends_with(".cache") or filename.ends_with(".tmp"): dir.remove(filename)
func statistics() -> Dictionary:
	var disk_bytes = 0
	var disk_entries = 0
	var dir = DirAccess.open(directory)
	if dir:
		for filename in dir.get_files():
			if filename.ends_with(".cache"):
				var f = FileAccess.open(directory.path_join(filename), FileAccess.READ)
				if f: disk_bytes += f.get_length()
				disk_entries += 1
	return {"hits": hits, "disk_hits": disk_hits, "misses": misses, "memory_entries": memory.size(), "memory_bytes": memory_bytes, "disk_entries": disk_entries, "disk_bytes": disk_bytes}

func invalidate(key: String) -> void:
	memory_bytes -= int(memory_weights.get(key, 0))
	memory_weights.erase(key)
	memory.erase(key)
	memory_order.erase(key)
	DirAccess.remove_absolute(directory.path_join(key + ".cache"))
func _prune_disk() -> void:
	var records = []
	var total = 0
	var dir = DirAccess.open(directory)
	if not dir: return
	for filename in dir.get_files():
		if not filename.ends_with(".cache"): continue
		var path = directory.path_join(filename)
		var file = FileAccess.open(path, FileAccess.READ)
		if file:
			var bytes = file.get_length()
			total += bytes
			records.append({"path": path, "bytes": bytes, "time": FileAccess.get_modified_time(path)})
	records.sort_custom(func(a, b): return a.time < b.time)
	for record in records:
		if total <= max_disk_bytes: break
		DirAccess.remove_absolute(record.path)
		total -= record.bytes

func _estimate_bytes(payload: Dictionary) -> int:
	var bytes = 4096
	var parts = payload.get("parts", [])
	if not parts is Array: parts = []
	for part in parts:
		if not part is Dictionary: continue
		for key in ["vertices", "normals", "uvs", "colors", "indices"]:
			var value = part.get(key)
			if value is PackedVector3Array: bytes += value.size() * 12
			elif value is PackedVector2Array: bytes += value.size() * 8
			elif value is PackedColorArray: bytes += value.size() * 16
			elif value is PackedInt32Array: bytes += value.size() * 4
	if payload.get("components") is Array: bytes += payload.components.size() * 192
	return bytes
