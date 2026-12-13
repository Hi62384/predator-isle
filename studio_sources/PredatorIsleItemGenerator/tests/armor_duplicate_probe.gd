extends SceneTree
const Armor=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/ArmorSetGenerator.gd")
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd")
func _initialize() -> void:
	var a:Node3D=Armor.generate({"id":"armor_padded"},{"blueprint_id":"armor_padded","seed":731})
	var b:Node3D=a.duplicate()
	print("ORIGINAL ",G.triangle_count(a)," DUPLICATE ",G.triangle_count(b))
	a.free();b.free();quit()
