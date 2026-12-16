extends RefCounted

const PROFILE_VERSION := 1
static var implementation = preload("res://scripts/csharp/items/ItemSeedStructure.cs").new()

static func family_for(blueprint: Dictionary) -> String:
	return implementation.FamilyFor(blueprint)

static func descriptor(blueprint: Dictionary, config: Dictionary) -> Dictionary:
	return implementation.Descriptor(blueprint, config)

static func apply(root: Node3D, blueprint: Dictionary, config: Dictionary) -> Dictionary:
	return implementation.Apply(root, blueprint, config)
