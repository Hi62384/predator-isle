extends SceneTree
const Armor=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/ArmorSetGenerator.gd")
func _initialize() -> void:
	var results:Array=[]
	for id in ["armor_cloth","armor_padded","armor_leather","armor_bone_chitin","armor_metal_plated","armor_light_manufactured","armor_heavy_manufactured","armor_cold_weather","armor_chemical","armor_radiation","armor_cave","armor_diving","armor_crystal_field","armor_alien_contamination"]:
		var n:Node3D=Armor.generate({"id":id},{"blueprint_id":id,"parameters":{},"seed":731})
		var counts:Dictionary={"meshes":0,"surfaces":0};walk(n,counts);counts.id=id;results.append(counts);n.free()
	var f:=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/armor_drawcalls.json",FileAccess.WRITE);f.store_string(JSON.stringify(results,"  "));print(results);quit()
func walk(node:Node,counts:Dictionary) -> void:
	if bool(node.get_meta("preview_only",false)):return
	if node is MeshInstance3D:counts.meshes+=1;counts.surfaces+=node.mesh.get_surface_count()
	for child in node.get_children():walk(child,counts)
