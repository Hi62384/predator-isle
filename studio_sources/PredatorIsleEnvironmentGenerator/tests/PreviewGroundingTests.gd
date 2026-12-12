extends SceneTree
const Viewer=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/ui/PropViewer.gd")
func _initialize():call_deferred("run")
func run():
	var viewer=Viewer.new();root.add_child(viewer)
	await process_frame
	assert(viewer.ground.cast_shadow==GeometryInstance3D.SHADOW_CASTING_SETTING_OFF)
	assert(viewer.grid.cast_shadow==GeometryInstance3D.SHADOW_CASTING_SETTING_OFF)
	# Native Compatibility A/B: low0.03/0.2 offsets caused contour-like acne.
	# Preserve real cast shadows and lock the verified correction against regressions.
	assert(viewer.key.shadow_enabled)
	assert(is_equal_approx(viewer.key.shadow_bias,0.1))
	assert(is_equal_approx(viewer.key.shadow_normal_bias,1.0))
	assert(viewer.viewport.msaa_3d==Viewport.MSAA_2X)
	var rows:Array=[]
	for span in [0.02,0.3,3.0,30.0]:
		var bounds=AABB(Vector3.ZERO,Vector3.ONE*span)
		viewer.set_prop(Node3D.new(),bounds)
		var gap=-viewer.ground.position.y
		assert(gap<=maxf(span*.0001,.000001))
		assert(viewer.key.directional_shadow_max_distance<viewer.distance+bounds.size.length()*2.0)
		var framed_range=viewer.key.directional_shadow_max_distance
		viewer.distance*=0.1;viewer._update_camera()
		assert(viewer.key.directional_shadow_max_distance<framed_range)
		assert(viewer.key.directional_shadow_max_distance>=0.3)
		rows.append({"span":span,"preview_floor_gap":gap,"shadow_range":framed_range,"closeup_shadow_range":viewer.key.directional_shadow_max_distance,"shadow_bias":viewer.key.shadow_bias,"shadow_normal_bias":viewer.key.shadow_normal_bias})
	viewer.queue_free();await process_frame
	DirAccess.make_dir_recursive_absolute("res://studio_sources/PredatorIsleEnvironmentGenerator/reports/debris096")
	FileAccess.open("res://studio_sources/PredatorIsleEnvironmentGenerator/reports/debris096/preview_grounding.json",FileAccess.WRITE).store_string(JSON.stringify(rows,"\t"))
	print("PREVIEW_GROUNDING 4 scales PASS; source assets unchanged")
	quit()
