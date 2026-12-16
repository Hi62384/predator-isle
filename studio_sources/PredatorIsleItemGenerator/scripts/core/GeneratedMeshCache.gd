extends RefCounted

static var implementation = preload("res://scripts/csharp/items/ItemGeneratedMeshCache.cs").new()

static func clear() -> void:
	implementation.Clear()

static func fetch(key: String) -> Dictionary:
	return implementation.Fetch(key)

static func store_result(key: String, root: Node3D, triangles: int, stats: Dictionary, warnings: Array) -> void:
	implementation.StoreResult(key, root, triangles, stats, warnings)

static func entry_count() -> int:
	return implementation.EntryCount()

static func _total_triangles() -> int:
	return implementation.TotalTriangles()

# Pass native resources through Variant without creating a managed Mesh or Material owner.
static func _call_native_resource(resource: Resource, method: StringName, arguments: Array) -> Variant:
	return resource.callv(method, arguments)
