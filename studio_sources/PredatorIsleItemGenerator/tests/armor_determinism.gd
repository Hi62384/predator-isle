extends SceneTree
const Armor=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/ArmorSetGenerator.gd")
func _initialize() -> void:
	var out:Dictionary={"cases":[],"failures":[]}
	for id in ["armor_cloth","armor_padded","armor_leather","armor_bone_chitin","armor_metal_plated","armor_light_manufactured","armor_heavy_manufactured","armor_cold_weather","armor_chemical","armor_radiation","armor_cave","armor_diving","armor_crystal_field","armor_alien_contamination"]:
		var cfg:Dictionary={"blueprint_id":id,"seed":731,"parameters":{"body_height":1.78},"lod":1,"attachments":{"belt_pouches":true}}
		var a:Node3D=Armor.generate({"id":id},cfg)
		var b:Node3D=Armor.generate({"id":id},JSON.parse_string(JSON.stringify(cfg)))
		var ha:String=digest(a);var hb:String=digest(b)
		out.cases.append({"id":id,"equal":ha==hb,"sha256":ha})
		if ha!=hb:out.failures.append(id)
		a.free();b.free()
	var f:=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/armor_determinism.json",FileAccess.WRITE);f.store_string(JSON.stringify(out,"  "));f.close();print("ARMOR DETERMINISM ",out.failures);quit(0 if out.failures.is_empty() else 1)
func digest(node:Node) -> String:
	var h:=HashingContext.new();h.start(HashingContext.HASH_SHA256);walk(node,h);return h.finish().hex_encode()
func walk(node:Node,h:HashingContext) -> void:
	h.update(str(node.name).to_utf8_buffer())
	if node is Node3D:h.update(var_to_bytes(node.transform))
	if node is MeshInstance3D:
		for s in range(node.mesh.get_surface_count()):h.update(var_to_bytes(node.mesh.surface_get_arrays(s)))
	for child in node.get_children():walk(child,h)
