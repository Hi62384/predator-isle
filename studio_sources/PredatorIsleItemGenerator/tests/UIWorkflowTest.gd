extends SceneTree
var failures: Array = []
var checks := 0
var app
func _initialize() -> void:
	call_deferred("run")
func check(condition: bool, message: String) -> void:
	checks += 1
	if not condition:
		failures.append(message)
		push_error(message)
func settle(frames: int=5) -> void:
	for i in range(frames): await process_frame
func run() -> void:
	app = load("res://studio_sources/PredatorIsleItemGenerator/scenes/Main.tscn").instantiate()
	root.add_child(app)
	await settle(8)
	check(app.started,"App initialized registry and UI")
	check(app.selected_id == "axe","Default axe selected")
	check(app.result.get("root") is Node3D,"Initial real geometry generated")
	var count: int = app.browser.item_count
	app.search.text = "unmatchable_name_1234"
	app._refresh_browser()
	check(app.browser.item_count == 0,"Empty search clears browser safely")
	app.search.text = ""
	app._refresh_browser()
	check(app.browser.item_count == count,"Clearing search restores full browser")
	app.availability.select(1)
	app._refresh_browser()
	check(app.browser.item_count > 0,"Available filter contains items")
	for bp in app.filtered: check(bp.availability == "available","Available filter excludes missing definitions")
	app.availability.select(0)
	app._refresh_browser()
	app._select_id("axe")
	app._select_id("knife")
	await settle(30)
	check(app.selected_id == "knife" and app.config.blueprint_id == "knife","Rapid selection retains newest blueprint")
	check(not app.busy,"Repeated generation leaves UI responsive")
	app.viewer.set_mode("clay")
	check(app.viewer.mode == "clay","Clay preview switch")
	app.viewer.set_mode("wireframe")
	check(is_instance_valid(app.viewer.wire),"Wireframe generated from real geometry")
	app.viewer.set_mode("textured")
	check(app.viewer.wire == null,"Wireframe removed on textured return")
	app.viewer.set_sockets_visible(true)
	app.viewer.set_angle("back")
	app.viewer.reset_camera()
	check(is_finite(app.viewer.camera.position.x),"View controls preserve finite camera")
	app._open_file("save")
	check(app.file_dialog.visible,"Save dialog opens")
	app.file_dialog.hide()
	app.file_dialog.canceled.emit()
	check(app.config.blueprint_id == "knife","Canceled save preserves current item")
	var path := "user://ui_test.item.json"
	app.dialog_action = "save"
	app._file_selected(path)
	check(FileAccess.file_exists(path),"UI saves configuration")
	app._select_id("axe")
	await settle(8)
	app.dialog_action = "load"
	app._file_selected(path)
	await settle(8)
	check(app.config.blueprint_id == "knife","UI loads saved configuration")
	var invalid := FileAccess.open("user://ui_bad.json",FileAccess.WRITE)
	invalid.store_string("not valid JSON")
	invalid.close()
	app.dialog_action = "load"
	app._file_selected("user://ui_bad.json")
	check(app.notice.visible,"Invalid JSON produces clear dialog")
	check(app.config.blueprint_id == "knife","Invalid load leaves current item intact")
	app.notice.hide()
	app.viewer.set_mode("clay")
	app.dialog_action = "export"
	app._file_selected("user://ui_test.glb")
	await settle(5)
	check(FileAccess.file_exists("user://ui_test.glb"),"UI exports actual GLB")
	check(FileAccess.file_exists("user://ui_test.item.json"),"Export sidecar written")
	app.viewer.set_mode("textured")
	var missing_id := ""
	for bp in app.blueprints:
		if bp.availability == "missing_asset": missing_id = bp.id; break
	if missing_id != "":
		app._select_id(missing_id)
		await settle(8)
		check(app.viewer.current == null,"Missing asset shows no substituted model")
		check(app.empty_message.visible and app.export_button.disabled,"Missing asset status visible and export disabled")
	app._select_id("axe")
	await settle(8)
	check(is_instance_valid(app.viewer.current),"Returning from missing item restores generation")
	if not app.registry.get_blueprint("armor_padded").is_empty():
		app._select_id("armor_padded")
		await settle(8)
		check(app.armor_bar.visible,"Armor-specific controls shown")
		check(app.piece_select.item_count >= 7,"Armor full set and six regions available")
		check(is_equal_approx(app.viewer.front_yaw,PI),"Armor front convention uses negative Z")
		check(is_equal_approx(app.viewer.light_rig.rotation.y,PI),"Studio key follows armor front axis")
		app.viewer.set_angle("front")
		check(app.viewer.camera.position.z < app.viewer.target.z,"Front view sees armor front")
		app.viewer.set_angle("back")
		check(app.viewer.camera.position.z > app.viewer.target.z,"Back view sees armor back")
		app._set_pose(1)
		app.viewer.set_isolated_piece("torso")
		app.viewer.set_mannequin_visible(false)
		check(app.viewer.isolated_piece == "torso","Armor piece isolation selected")
		app.viewer.set_mode("wireframe")
		check(is_instance_valid(app.viewer.wire),"Isolated armor wireframe generated")
		app.viewer.set_mode("textured")
		app._set_pose(0)
		app.viewer.set_isolated_piece("")
		app.viewer.set_mannequin_visible(true)
	var output := {"checks":checks,"failures":failures,"passed":failures.is_empty()}
	print(JSON.stringify(output))
	var report := FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/ui_workflow_test.json",FileAccess.WRITE)
	if report: report.store_string(JSON.stringify(output,"\t"))
	app.queue_free()
	await settle(2)
	quit(0 if failures.is_empty() else 1)
