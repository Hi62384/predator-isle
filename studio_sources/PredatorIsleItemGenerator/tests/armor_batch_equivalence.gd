extends SceneTree
const Armor=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/ArmorSetGenerator.gd")
const Registry=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const Stats=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemStatCalculator.gd")
func _initialize() -> void:
	var out:Dictionary={"cases":[],"failures":[],"position_tolerance_m":.000001,"normal_tolerance":.0003,"uv_tolerance":.000001,"tangent_tolerance":.0004,"note":"SurfaceTool recommits compressed normals; equivalence is measured numerically, not asserted bitwise."}
	for id in ["armor_cloth","armor_padded","armor_leather","armor_bone_chitin","armor_metal_plated","armor_light_manufactured","armor_heavy_manufactured","armor_cold_weather","armor_chemical","armor_radiation","armor_cave","armor_diving","armor_crystal_field","armor_alien_contamination"]:
		var cfg:Dictionary=Registry.default_config(id);cfg.seed=731;cfg.attachments.belt_pouches=true
		cfg._diagnostic_unbatched=true
		var unbatched:Node3D=Armor.generate({"id":id},cfg)
		cfg._diagnostic_unbatched=false
		var batched:Node3D=Armor.generate({"id":id},cfg)
		var state:Dictionary={"max_position_error":0.0,"max_normal_error":0.0,"max_uv_error":0.0,"max_tangent_error":0.0,"mismatches":[],"triangles_checked":0,"batch_groups":0}
		verify(batched,batched,unbatched,state)
		var sa:Dictionary=Stats.calculate({"id":id,"family":"armor"},cfg,unbatched);var sb:Dictionary=Stats.calculate({"id":id,"family":"armor"},cfg,batched)
		var ca:Dictionary=count(unbatched);var cb:Dictionary=count(batched)
		var equal:bool=state.mismatches.is_empty() and state.max_position_error<=.000001 and state.max_normal_error<=.0003 and state.max_uv_error<=.000001 and state.max_tangent_error<=.0004 and absf(sa.mass_kg-sb.mass_kg)<.002 and ca.triangles==cb.triangles
		state.id=id;state.equivalent=equal;state.before_surfaces=ca.surfaces;state.after_surfaces=cb.surfaces;state.triangles=ca.triangles;state.mass_before=sa.mass_kg;state.mass_after=sb.mass_kg
		out.cases.append(state)
		if not equal:out.failures.append(state)
		unbatched.free();batched.free()
	var f:=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/armor_batch_equivalence.json",FileAccess.WRITE);f.store_string(JSON.stringify(out,"  "));f.close();print("ARMOR BATCH EQUIVALENCE failures ",out.failures);quit(0 if out.failures.is_empty() else 1)
func verify(node:Node,batched_root:Node3D,original_root:Node3D,state:Dictionary) -> void:
	if bool(node.get_meta("preview_only",false)):return
	if node is MeshInstance3D:
		if node.has_meta("batch_source_names"):
			state.batch_groups+=1
			var anchor_path:NodePath=batched_root.get_path_to(node.get_parent())
			var original_anchor:Node3D=original_root.get_node(anchor_path)
			var expected:Array=[]
			for source_path in node.get_meta("batch_source_names"):
				var source:MeshInstance3D=original_anchor.get_node(NodePath(source_path))
				var xf:Transform3D=relative_transform(source,original_anchor)
				for surface in range(source.mesh.get_surface_count()):append_vertices(source.mesh.surface_get_arrays(surface),xf,expected)
			var actual:Array=[]
			append_vertices(node.mesh.surface_get_arrays(0),Transform3D.IDENTITY,actual)
			if actual.size()!=expected.size():state.mismatches.append(str(node.name)+" vertex stream count");return
			for i in range(actual.size()):
				state.max_position_error=maxf(state.max_position_error,actual[i].p.distance_to(expected[i].p))
				state.max_normal_error=maxf(state.max_normal_error,actual[i].n.distance_to(expected[i].n))
				state.max_uv_error=maxf(state.max_uv_error,actual[i].uv.distance_to(expected[i].uv))
				state.max_tangent_error=maxf(state.max_tangent_error,actual[i].t.distance_to(expected[i].t))
				if actual[i].hand!=expected[i].hand:state.mismatches.append(str(node.name)+" tangent handedness")
			state.triangles_checked+=actual.size()/3
		else:
			var original:MeshInstance3D=original_root.get_node_or_null(batched_root.get_path_to(node))
			if original==null or original.mesh.get_surface_count()!=node.mesh.get_surface_count():state.mismatches.append(str(node.name)+" original missing")
			else:
				for surface in range(node.mesh.get_surface_count()):
					if var_to_bytes(node.mesh.surface_get_arrays(surface))!=var_to_bytes(original.mesh.surface_get_arrays(surface)):state.mismatches.append(str(node.name)+" unbatched geometry changed")
	for child in node.get_children():verify(child,batched_root,original_root,state)
func append_vertices(arrays:Array,xf:Transform3D,output:Array) -> void:
	var v:PackedVector3Array=arrays[Mesh.ARRAY_VERTEX];var n:PackedVector3Array=arrays[Mesh.ARRAY_NORMAL];var uv:PackedVector2Array=arrays[Mesh.ARRAY_TEX_UV];var ix:PackedInt32Array=arrays[Mesh.ARRAY_INDEX];var tangent:PackedFloat32Array=arrays[Mesh.ARRAY_TANGENT]
	if ix.is_empty():
		for i in range(v.size()):ix.append(i)
	for i in ix:
		var normal:Vector3=(xf.basis.inverse().transposed()*n[i]).normalized()
		var tan:Vector3=xf.basis*Vector3(tangent[i*4],tangent[i*4+1],tangent[i*4+2])
		tan=(tan-normal*normal.dot(tan)).normalized()
		output.append({"p":xf*v[i],"n":normal,"uv":uv[i] if uv.size()>i else Vector2.ZERO,"t":tan,"hand":tangent[i*4+3]})
func relative_transform(node:Node3D,ancestor:Node3D) -> Transform3D:
	var t:Transform3D=node.transform;var p:Node=node.get_parent()
	while p!=ancestor:t=p.transform*t;p=p.get_parent()
	return t
func count(node:Node) -> Dictionary:
	if bool(node.get_meta("preview_only",false)):return {"surfaces":0,"triangles":0}
	var result:Dictionary={"surfaces":0,"triangles":0}
	if node is MeshInstance3D:
		result.surfaces=node.mesh.get_surface_count()
		for s in range(node.mesh.get_surface_count()):
			var a:Array=node.mesh.surface_get_arrays(s);var ix:PackedInt32Array=a[Mesh.ARRAY_INDEX];result.triangles+=(ix.size() if not ix.is_empty() else a[Mesh.ARRAY_VERTEX].size())/3
	for child in node.get_children():
		var c:Dictionary=count(child);result.surfaces+=c.surfaces;result.triangles+=c.triangles
	return result
