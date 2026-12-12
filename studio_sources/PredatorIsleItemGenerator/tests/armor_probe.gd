extends SceneTree
const Armor = preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/ArmorSetGenerator.gd")
func _initialize() -> void:
	var report:Dictionary={"cases":[],"failures":[]}
	for id in ["armor_cloth","armor_padded","armor_leather","armor_bone_chitin","armor_metal_plated","armor_light_manufactured","armor_heavy_manufactured","armor_cold_weather","armor_chemical","armor_radiation","armor_cave","armor_diving","armor_crystal_field","armor_alien_contamination"]:
		for height in [1.55,1.78,2.05]:
			var t:int=Time.get_ticks_usec()
			var root:Node3D=Armor.generate({"id":id},{"blueprint_id":id,"seed":731,"parameters":{"body_height":height},"lod":1})
			var total:int=0;var bad:int=0;var stack:Array=[root];var components:Dictionary={}
			while not stack.is_empty():
				var n:Node=stack.pop_back();stack.append_array(n.get_children())
				if n is MeshInstance3D:
					components[n.get_meta("component_id","")]=true
					for s in range(n.mesh.get_surface_count()):
						var a:Array=n.mesh.surface_get_arrays(s);var v:PackedVector3Array=a[Mesh.ARRAY_VERTEX];var norm:PackedVector3Array=a[Mesh.ARRAY_NORMAL];var indices:PackedInt32Array=a[Mesh.ARRAY_INDEX]
						total+=indices.size()/3
						for vv in v:
							if not vv.is_finite():bad+=1
						for nn in norm:
							if not nn.is_finite() or nn.length()<.5:bad+=1
			if components.size()<6 or bad>0:report.failures.append({"id":id,"height":height,"bad":bad,"components":components})
			report.cases.append({"id":id,"height":height,"triangles":total,"ms":(Time.get_ticks_usec()-t)/1000.0,"components":components.keys()})
			for pose in range(3):Armor.set_preview_pose(root,pose)
			root.free()
	var f:=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/armor_probe.json",FileAccess.WRITE);f.store_string(JSON.stringify(report,"  "));f.close()
	print("ARMOR CASES ",report.cases.size()," FAILURES ",report.failures.size())
	quit(0 if report.failures.is_empty() else 1)
