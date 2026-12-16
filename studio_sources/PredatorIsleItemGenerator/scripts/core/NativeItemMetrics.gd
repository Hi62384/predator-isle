extends RefCounted

const METRICS_PATH = "res://scripts/csharp/items/ItemGenerationMetrics.cs"

static var instance = _create()

static func _create() -> RefCounted:
	# The standalone Item Studio package uses standard Godot.
	if not OS.has_feature("mono") or not ResourceLoader.exists(METRICS_PATH):
		return null
	var implementation = load(METRICS_PATH)
	if implementation != null and implementation.can_instantiate():
		return implementation.new()
	return null
