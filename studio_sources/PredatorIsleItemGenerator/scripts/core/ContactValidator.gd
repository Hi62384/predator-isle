extends RefCounted

static var implementation = preload("res://scripts/csharp/items/ItemContactValidator.cs").new()

static func validate(root: Node3D) -> Dictionary:
	return implementation.Validate(root)

static func _triangle_distance(p: Vector3, a: Vector3, b: Vector3, c: Vector3) -> float:
	return implementation.TriangleDistance(p,a,b,c)
