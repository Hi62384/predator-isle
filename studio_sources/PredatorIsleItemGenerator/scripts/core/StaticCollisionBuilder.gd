extends RefCounted

static var implementation = preload("res://scripts/csharp/items/ItemStaticCollision.cs").new()

static func faces(root: Node3D) -> PackedVector3Array:
	return implementation.GetFaces(root)

static func attach(root: Node3D) -> Dictionary:
	return implementation.Attach(root)
