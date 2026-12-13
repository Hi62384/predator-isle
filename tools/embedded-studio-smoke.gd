extends SceneTree
## Exercise the embedded scenes in the game's actual project, not their
## original standalone settings. Separate CI processes isolate native assets.
func _initialize() -> void:
	call_deferred("_check")

func _check() -> void:
	var args := OS.get_cmdline_user_args()
	var environment_studio := "environment" in args
	var item_studio := "item" in args
	if environment_studio == item_studio:
		push_error("Select exactly one embedded studio.")
		quit(1)
		return
	var studio := "PredatorIsleEnvironmentGenerator" if environment_studio else "PredatorIsleItemGenerator"
	var scene := load("res://studio_sources/" + studio + "/scenes/Main.tscn") as PackedScene
	if scene == null:
		push_error("Embedded scene could not load: " + studio)
		quit(1)
		return
	var app: Variant = scene.instantiate()
	root.add_child(app)
	var deadline := Time.get_ticks_msec() + 90000
	var passed := false
	while Time.get_ticks_msec() < deadline:
		await create_timer(0.05).timeout
		if environment_studio:
			if app.jobs != null and not app.jobs.busy and app.jobs.queue.is_empty() and app.jobs.thread == null and app.debounce.is_stopped() and not app.current_result.is_empty():
				passed = app.startup_errors.is_empty() and app.registry.definitions.size() >= 695 and app.current_result.get("triangles", 0) > 0 and app.current_result.get("node") is Node3D
				break
		else:
			if app.started and not app.busy and not app.result.is_empty():
				passed = app.selected_id == "axe" and app.browser.item_count > 0 and app.result.get("root") is Node3D and app.result.get("triangles", 0) > 0
				break
	if not passed:
		push_error("Embedded studio failed initial catalog/geometry validation: " + studio)
		quit(1)
		return
	app.queue_free()
	await process_frame
	await process_frame
	print("EMBEDDED_STUDIO_PASS ", studio)
	quit(0)
