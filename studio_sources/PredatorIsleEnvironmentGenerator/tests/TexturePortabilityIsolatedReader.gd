extends SceneTree
func _initialize() -> void:call_deferred("run")
func run() -> void:
	var report={"scope":"Fresh process in isolated project with no original source asset or .godot imported texture paths"}
	for ext in ["tscn","res"]:
		var resource=load("/tmp/prop_texture_portability/textured."+ext)
		var mat=null
		var node=null
		if resource is PackedScene:
			node=resource.instantiate()
			if node is MeshInstance3D:mat=node.get_active_material(0)
		elif resource is Mesh:mat=resource.surface_get_material(0)
		var record={"resource_loaded":resource!=null,"material_loaded":mat is BaseMaterial3D,"texture_loaded":false,"alpha_mask":false}
		if mat is BaseMaterial3D:
			record.alpha_mask=mat.transparency==BaseMaterial3D.TRANSPARENCY_ALPHA_SCISSOR
			if mat.albedo_texture:
				var im=mat.albedo_texture.get_image()
				record.texture_loaded=im!=null and not im.is_empty()
				if record.texture_loaded:
					var low=1.0;var high=0.0
					for y in im.get_height():
						for x in im.get_width():
							var a=im.get_pixel(x,y).a;low=minf(low,a);high=maxf(high,a)
					record.alpha_range=[low,high]
		record.all_texture_slots_portable=true
		for slot in ["albedo_texture","normal_texture","roughness_texture"]:
			var tex=mat.get(slot) if mat is BaseMaterial3D else null
			if not tex or not tex.get_image() or tex.get_image().is_empty():record.all_texture_slots_portable=false
		if node:node.free()
		report[ext]=record
	var f=FileAccess.open("/tmp/prop_texture_portability/fresh_process_report.json",FileAccess.WRITE);f.store_string(JSON.stringify(report,"\t"));f.close()
	print("TEXTURE_PORTABILITY ",JSON.stringify(report))
	quit(0 if report.tscn.texture_loaded and report.res.texture_loaded and report.tscn.all_texture_slots_portable and report.res.all_texture_slots_portable else 1)
