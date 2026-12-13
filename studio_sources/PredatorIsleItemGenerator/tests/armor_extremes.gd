extends SceneTree
const Armor=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/ArmorSetGenerator.gd")
func _initialize() -> void:
	var report:Dictionary={"cases":[],"failures":[]}
	for id in ["armor_cloth","armor_padded","armor_leather","armor_bone_chitin","armor_metal_plated","armor_light_manufactured","armor_heavy_manufactured","armor_cold_weather","armor_chemical","armor_radiation","armor_cave","armor_diving","armor_crystal_field","armor_alien_contamination"]:
		for lod in range(3):
			for extreme in [0,1]:
				var cfg:Dictionary={"blueprint_id":id,"seed":-123 if extreme==0 else 2147483647,"parameters":{"body_height":1.55 if extreme==0 else 2.05,"body_width":.85 if extreme==0 else 1.2,"thickness":.003 if extreme==0 else .04,"coverage":.7 if extreme==0 else 1.0},"lod":lod}
				var t:int=Time.get_ticks_usec();var root:Node3D=Armor.generate({"id":id},cfg);var state:Dictionary={"triangles":0,"bad":0,"degenerate":0,"bounds":AABB(),"found":false}
				walk(root,Transform3D.IDENTITY,state)
				var below:bool=state.bounds.position.y<-.005
				if state.bad>0 or state.degenerate>0 or below:report.failures.append({"id":id,"lod":lod,"extreme":extreme,"bad":state.bad,"degenerate":state.degenerate,"below_floor":below})
				report.cases.append({"id":id,"lod":lod,"extreme":extreme,"triangles":state.triangles,"ms":(Time.get_ticks_usec()-t)/1000.0,"floor":state.bounds.position.y})
				root.free()
	var f:=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/armor_extremes.json",FileAccess.WRITE);f.store_string(JSON.stringify(report,"  "));f.close();print("ARMOR EXTREMES ",report.cases.size()," failures ",report.failures);quit(0 if report.failures.is_empty() else 1)
func walk(node:Node,transform:Transform3D,state:Dictionary) -> void:
	if bool(node.get_meta("preview_only",false)):return
	if node is Node3D:transform=transform*node.transform
	if node is MeshInstance3D:
		var b:AABB=transform*node.mesh.get_aabb();state.bounds=state.bounds.merge(b) if state.found else b;state.found=true
		for s in range(node.mesh.get_surface_count()):
			var arrays:Array=node.mesh.surface_get_arrays(s);var v:PackedVector3Array=arrays[Mesh.ARRAY_VERTEX];var n:PackedVector3Array=arrays[Mesh.ARRAY_NORMAL];var ix:PackedInt32Array=arrays[Mesh.ARRAY_INDEX]
			if ix.is_empty():
				for j in range(v.size()):ix.append(j)
			state.triangles+=ix.size()/3
			for k in range(0,ix.size(),3):
				var a:Vector3=v[ix[k]];var b2:Vector3=v[ix[k+1]];var c:Vector3=v[ix[k+2]];var cross:Vector3=(b2-a).cross(c-a)
				if not a.is_finite() or not b2.is_finite() or not c.is_finite():state.bad+=1
				elif cross.length()<1e-10:state.degenerate+=1
				elif cross.normalized().dot((n[ix[k]]+n[ix[k+1]]+n[ix[k+2]]).normalized())>.15:state.bad+=1
	for child in node.get_children():walk(child,transform,state)
