extends SceneTree
## Independent headless widget/lifecycle checks. These do NOT verify rendered appearance.
const DNA = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropDNA.gd")
const Exporter = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropExporter.gd")
const Generator = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropGenerator.gd")
const Effects=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropEffects.gd")
var app
var checks: Array = []
var folder = "/tmp/prop_ui_lifecycle_review"
var started: int
func _initialize() -> void:
	call_deferred("run")
func record(name: String, passed: bool, detail: String = "") -> void:
	checks.append({"name":name,"passed":passed,"detail":detail})
	print("UI_QA ", "PASS " if passed else "FAIL ", name," ",detail)
func wait_idle(seconds: float = 20.0) -> bool:
	var deadline = Time.get_ticks_msec()+int(seconds*1000)
	while Time.get_ticks_msec()<deadline:
		await create_timer(0.01).timeout
		if not app.jobs.busy and app.jobs.queue.is_empty() and app.jobs.thread==null and app.debounce.is_stopped():
			await process_frame
			return true
	return false
func digest(node: Node) -> String:
	var data: Array=[]
	for m in Generator._mesh_nodes(node):
		for i in m.mesh.get_surface_count():
			var arrays=m.mesh.surface_get_arrays(i)
			data.append(arrays[Mesh.ARRAY_VERTEX]);data.append(arrays[Mesh.ARRAY_NORMAL]);data.append(arrays[Mesh.ARRAY_INDEX])
	return var_to_bytes(data).hex_encode().sha256_text()
func write_json(path: String, data: Variant) -> void:
	var f=FileAccess.open(path,FileAccess.WRITE)
	f.store_string(JSON.stringify(data));f.close()
func fixture(path: String, with_mesh: bool) -> void:
	var n=Node3D.new();n.name="QA_ONLY_SYNTHETIC_FIXTURE"
	if with_mesh:
		var m=MeshInstance3D.new();m.name="QAOnlyMesh";m.mesh=BoxMesh.new()
		var mat=StandardMaterial3D.new();mat.albedo_color=Color(0.92,0.08,0.14);mat.roughness=0.37
		m.material_override=mat;n.add_child(m);m.owner=n
	var scene=PackedScene.new();scene.pack(n);ResourceSaver.save(scene,path);n.free()
func red_material(node: Node) -> bool:
	var meshes=Generator._mesh_nodes(node)
	if meshes.is_empty():return false
	var material=meshes[0].get_active_material(0)
	return material is BaseMaterial3D and material.albedo_color.r>0.8 and material.albedo_color.g<0.2
func run() -> void:
	started=Time.get_ticks_msec()
	DirAccess.make_dir_recursive_absolute(folder)
	app=load("res://studio_sources/PredatorIsleEnvironmentGenerator/scenes/Main.tscn").instantiate()
	root.add_child(app)
	var idle=await wait_idle()
	record("initial_app_generation",idle and not app.current_result.is_empty(),str(app.status_label.text))
	record("catalog_load",app.registry.definitions.size()>=695 and app.registry.biomes.size()==36,str(app.registry.definitions.size()))
	var biome_filter_ok=true
	for filter_index in range(1,app.biome_select.item_count):
		app.biome_select.select(filter_index);app._filter_props()
		var biome_id=str(app.biome_select.get_item_metadata(filter_index))
		if app.filtered.is_empty():biome_filter_ok=false
		for definition in app.filtered:
			if not biome_id in definition.biome_tags:biome_filter_ok=false
	app.biome_select.select(0);app._filter_props()
	record("all_36_biome_widget_filters",biome_filter_ok and app.biome_select.item_count==37 and app.filtered.size()==app.registry.curated_ids.size())
	var component_manifest=JSON.parse_string(FileAccess.get_file_as_string("res://studio_sources/PredatorIsleEnvironmentGenerator/assets/hybrid_components/components.json"))
	var loaded_components=0
	for component_id in component_manifest:
		var imported_component=app.generator.assets.instantiate_path(component_manifest[component_id])
		if imported_component.has("node"):
			if Generator.mesh_statistics(imported_component.node).triangles>0:loaded_components+=1
			imported_component.node.free()
	record("all_authored_obj_components_actually_load",loaded_components==component_manifest.size() and loaded_components>=8,str(loaded_components))
	# Real input objects exercise mathematical event handling; no visible UI claim.
	var view=app.viewer
	var old_camera=view.camera.transform
	var old_yaw=view.yaw
	var mouse=InputEventMouseButton.new();mouse.button_index=MOUSE_BUTTON_LEFT;mouse.pressed=true;view._input_view(mouse)
	var motion=InputEventMouseMotion.new();motion.relative=Vector2(35,20);view._input_view(motion)
	mouse.pressed=false;view._input_view(mouse)
	record("viewer_orbit_event_changes_camera",view.yaw!=old_yaw and view.camera.transform!=old_camera)
	var old_distance=view.distance
	mouse.button_index=MOUSE_BUTTON_WHEEL_UP;mouse.pressed=true;view._input_view(mouse)
	record("viewer_wheel_zoom_in_event",view.distance<old_distance)
	old_distance=view.distance;mouse.button_index=MOUSE_BUTTON_WHEEL_DOWN;view._input_view(mouse)
	record("viewer_wheel_zoom_out_event",view.distance>old_distance)
	var old_target=view.target
	mouse.button_index=MOUSE_BUTTON_MIDDLE;view._input_view(mouse)
	motion.relative=Vector2(20,-15);view._input_view(motion);mouse.pressed=false;view._input_view(mouse)
	record("viewer_middle_pan_event",view.target!=old_target)
	view.reset_camera()
	record("viewer_reset_camera",is_equal_approx(view.yaw,0.65) and is_equal_approx(view.pitch,0.35) and view.target.is_equal_approx(view.mounted_bounds.get_center()))
	var framed=true
	var viewport_rect=Rect2(Vector2.ZERO,Vector2(view.viewport.size))
	for endpoint in 8:
		var corner=view.mounted_bounds.get_endpoint(endpoint)
		if view.camera.is_position_behind(corner) or not viewport_rect.has_point(view.camera.unproject_position(corner)):framed=false
	record("viewer_auto_frame_bounds_project_inside_viewport",framed,str(view.viewport.size))
	var effect_fixture=Node3D.new();root.add_child(effect_fixture)
	Effects.attach(effect_fixture,[{"type":"spores"},{"type":"dust","on_event":"harvest"}],AABB(Vector3.ZERO,Vector3.ONE),4567)
	var spores=effect_fixture.get_node("LocalEffects/spores")
	var dust=effect_fixture.get_node("LocalEffects/dust")
	record("local_effects_disabled_and_local_by_default",not spores.emitting and not dust.emitting and spores.local_coords and dust.local_coords and bool(spores.get_meta("local_only")))
	Effects.set_enabled(effect_fixture,true)
	record("local_effects_toggle_continuous_only",spores.emitting and not dust.emitting)
	Effects.trigger(effect_fixture,"harvest")
	record("local_effects_event_trigger",dust.emitting and dust.one_shot)
	Effects.set_enabled(effect_fixture,false)
	record("local_effects_disable_continuous",not spores.emitting)
	effect_fixture.free()
	var parsed_families: Array=[]
	for family in app.generator.generators:
		var script=app.generator.generators[family]
		if script and script.can_instantiate(): parsed_families.append(family)
	record("all_generator_scripts_parse",parsed_families.size()==11,str(parsed_families))
	if idle:app.jobs.cache.clear() # Cold-cache first generation; later repeat deliberately exercises cache.
	if app.current_result.is_empty():finish();return
	# Newly implemented plant controls are exposed only where they affect the family.
	app.select_prop_id("plant_meadow_grass")
	record("grass_age_wind_controls_relevant",app.advanced_controls.has("age") and app.advanced_controls.has("wind_response") and app.advanced_controls.wind_response.max_value==2.0 and not app.advanced_controls.has("flower_color"))
	app.select_prop_id("plant_ferns")
	record("fern_irrelevant_blade_wind_controls_hidden",app.advanced_controls.has("age") and not app.advanced_controls.has("wind_response") and not app.advanced_controls.has("blade_count") and not app.advanced_controls.has("flower_color"))
	app.select_prop_id("plant_dandelion")
	record("flower_color_control_relevant",app.advanced_controls.has("flower_color") and not app.advanced_controls.has("wind_response") and not app.advanced_controls.has("blade_count"))
	# Apply/read must preserve custom parameters not exposed by the widget family.
	record("select_tree",app.select_prop_id("tree_oak"))
	app.apply_dna({"seed":4567,"quality":0,"size":1.3,"params":{"height":8.0,"trunk_radius":0.61,"branch_count":9,"root_density":8}})
	var dna=app.read_dna()
	record("apply_read_hidden_parameter",is_equal_approx(float(dna.params.get("trunk_radius",0)),0.61),str(dna.params.get("trunk_radius")))
	record("tree_root_control_range",app.parameter_controls.root_density.max_value>=14 and app.parameter_controls.root_density.step==1)
	app.regenerate();idle=await wait_idle()
	record("tree_generation",idle and not app.current_result.is_empty())
	var before=digest(app.current_result.node) if not app.current_result.is_empty() else ""
	app.regenerate();idle=await wait_idle()
	record("repeat_same_seed_geometry",idle and before==digest(app.current_result.node))
	# Actual save/load through the application, not JSON-only inspection.
	var config=folder.path_join("roundtrip.json")
	DNA.save_configuration(config,"tree_oak",app.read_dna())
	app.apply_dna({"seed":999,"size":0.4,"quality":1,"params":{"height":2.0}})
	app.regenerate();await wait_idle()
	record("load_saved_configuration",app.load_configuration(config))
	idle=await wait_idle()
	record("roundtrip_geometry_and_seed",idle and app.current_dna.seed==4567 and before==digest(app.current_result.node))
	record("roundtrip_hidden_parameter",is_equal_approx(float(app.read_dna().params.get("trunk_radius",0)),0.61))
	# Latest navigation + seed must win; old callbacks must not overwrite selection.
	app.select_prop_id("tree_oak");app.regenerate()
	app.select_prop_id("rock_small_boulders")
	app.apply_dna({"seed":111,"quality":0});app.regenerate()
	app.apply_dna({"seed":222,"quality":0});app.regenerate()
	record("export_disabled_while_pending",app.export_button.disabled)
	idle=await wait_idle()
	record("latest_preview_wins",idle and app.current_result.get("definition",{}).get("prop_id")=="rock_small_boulders" and app.current_dna.seed==222,str(app.current_result.get("definition",{}).get("prop_id")))
	# Cancellation keeps the successful result; its export should remain usable.
	var preserved=app.current_result.node.get_instance_id()
	app.apply_dna({"seed":333,"quality":2});app.regenerate()
	await process_frame
	app.cancel_generation();idle=await wait_idle()
	record("cancel_preserves_preview",idle and not app.current_result.is_empty() and app.current_result.node.get_instance_id()==preserved)
	record("cancel_keeps_valid_preview_exportable",not app.export_button.disabled)
	# Malformed file, wrong schema, unknown prop must be cleanly rejected.
	write_json(folder.path_join("malformed_types.json"),{"schema_version":1,"prop_id":"tree_oak","dna":{"seed":[]}})
	record("malformed_numeric_config_rejected",not app.load_configuration(folder.path_join("malformed_types.json")),str(app.status_label.text))
	write_json(folder.path_join("wrong_schema.json"),{"schema_version":99,"prop_id":"tree_oak","dna":{}})
	record("unsupported_schema_rejected",not app.load_configuration(folder.path_join("wrong_schema.json")))
	write_json(folder.path_join("schema_type.json"),{"schema_version":[],"prop_id":"tree_oak","dna":{}})
	record("malformed_schema_type_rejected",not app.load_configuration(folder.path_join("schema_type.json")))
	write_json(folder.path_join("prop_id_type.json"),{"schema_version":1,"prop_id":[],"dna":{}})
	record("malformed_prop_id_type_rejected",not app.load_configuration(folder.path_join("prop_id_type.json")))
	write_json(folder.path_join("param_type.json"),{"schema_version":1,"prop_id":"tree_oak","dna":{"params":{"height":{}}}})
	record("malformed_numeric_family_param_rejected",not app.load_configuration(folder.path_join("param_type.json")))
	write_json(folder.path_join("unknown_prop.json"),{"schema_version":1,"prop_id":"__not_registered__","dna":{}})
	record("unknown_prop_rejected",not app.load_configuration(folder.path_join("unknown_prop.json")))
	var bad=FileAccess.open(folder.path_join("corrupt.json"),FileAccess.WRITE);bad.store_string("{not json");bad.close()
	record("corrupt_json_rejected",not app.load_configuration(folder.path_join("corrupt.json")))
	# Missing premade clears old successful geometry and disallows export.
	app.generator.assets.assignments.erase("premade_wooden_crates")
	record("select_missing_premade",app.select_prop_id("premade_wooden_crates"))
	idle=await wait_idle()
	record("missing_asset_no_substitute",idle and app.current_result.is_empty() and app.export_button.disabled,str(app.status_label.text))
	record("premade_irrelevant_geometry_controls_hidden",not app.control_rows.variation.visible and not app.control_rows.detail.visible and not app.control_rows.damage.visible and app.quality_select.disabled and app.batch_button.disabled)
	fixture(folder.path_join("empty.tscn"),false)
	record("reject_empty_premade",app.generator.assets.assign("premade_wooden_crates",folder.path_join("empty.tscn")).has("error"))
	var script_file=FileAccess.open(folder.path_join("do_not_execute.gd"),FileAccess.WRITE)
	script_file.store_string('extends Node3D\nfunc _init():\n\tFileAccess.open("'+folder.path_join("SCRIPT_EXECUTED")+'",FileAccess.WRITE).store_string("unsafe")\n');script_file.close()
	var scripted_scene=FileAccess.open(folder.path_join("scripted.tscn"),FileAccess.WRITE)
	scripted_scene.store_string('[gd_scene load_steps=2 format=3]\n[ext_resource type="Script" path="'+folder.path_join("do_not_execute.gd")+'" id="1"]\n[node name="Scripted" type="Node3D"]\nscript = ExtResource("1")\n');scripted_scene.close()
	DirAccess.remove_absolute(folder.path_join("SCRIPT_EXECUTED"))
	var rejected=app.generator.assets.assign("premade_wooden_crates",folder.path_join("scripted.tscn"))
	record("scripted_tscn_rejected_before_execution",rejected.has("error") and not FileAccess.file_exists(folder.path_join("SCRIPT_EXECUTED")),str(rejected))
	fixture(folder.path_join("qa_fixture.tscn"),true)
	var assigned=app.generator.assets.assign("premade_wooden_crates",folder.path_join("qa_fixture.tscn"))
	record("assign_real_test_fixture",not assigned.has("error"),str(assigned))
	app.regenerate();idle=await wait_idle()
	record("assigned_premade_loads",idle and not app.current_result.is_empty())
	if not app.current_result.is_empty():
		record("premade_override_preserved_initially",red_material(app.current_result.node))
		var unchanged_geometry=digest(app.current_result.node)
		var original_material=Generator._mesh_nodes(app.current_result.node)[0].get_active_material(0).duplicate()
		app.apply_dna({"seed":4567,"material_variation":1.0,"weathering":0.0});app.regenerate();await wait_idle()
		var varied_material=Generator._mesh_nodes(app.current_result.node)[0].get_active_material(0)
		record("premade_material_variation_real",varied_material.albedo_color!=original_material.albedo_color and digest(app.current_result.node)==unchanged_geometry)
		app.apply_dna({"seed":4567,"material_variation":0.0,"weathering":1.0});app.regenerate();await wait_idle()
		var weathered_material=Generator._mesh_nodes(app.current_result.node)[0].get_active_material(0)
		record("premade_weathering_real",weathered_material.roughness>original_material.roughness and digest(app.current_result.node)==unchanged_geometry)
		var untouched_source=app.generator.assets.instantiate_path(folder.path_join("qa_fixture.tscn"))
		record("premade_source_material_immutable",not untouched_source.has("error") and is_equal_approx(Generator._mesh_nodes(untouched_source.node)[0].get_active_material(0).roughness,original_material.roughness))
		if untouched_source.has("node"):untouched_source.node.free()
		app.apply_dna({"seed":4567,"material_variation":0.0,"weathering":0.0});app.regenerate();await wait_idle()
		app.viewer.set_mode("clay")
		var export_tscn=Exporter.export_prop(app.current_result.node,folder.path_join("from_clay.tscn"))
		record("scene_export_no_external_source_dependency",not FileAccess.get_file_as_string(folder.path_join("from_clay.tscn")).contains('path="'+folder.path_join("qa_fixture.tscn")+'"'))
		var loaded=app.generator.assets.instantiate_path(folder.path_join("from_clay.tscn"))
		record("clay_export_keeps_original_material",not export_tscn.has("error") and not loaded.has("error") and red_material(loaded.node),str(export_tscn))
		if loaded.has("node"):loaded.node.free()
		app.viewer.set_mode("wireframe")
		var export_glb=Exporter.export_prop(app.current_result.node,folder.path_join("from_wire.glb"))
		loaded=app.generator.assets.instantiate_path(folder.path_join("from_wire.glb"))
		record("wire_export_reimports_with_material",not export_glb.has("error") and not loaded.has("error") and red_material(loaded.node),str(export_glb))
		if loaded.has("node"):
			var meshes=Generator._mesh_nodes(loaded.node)
			record("wire_export_original_visibility",not meshes.is_empty() and meshes[0].visible)
			loaded.node.free()
		app.viewer.set_mode("textured")
		record("viewmode_cycle_restores_premade",red_material(app.current_result.node))
	# Real tiny three-LOD batch and cancellation, rather than code-presence checks.
	app.select_prop_id("rock_small_boulders");app.apply_dna({"seed":7788,"quality":0});app.regenerate();await wait_idle()
	app.apply_dna({"seed":7788,"quality":0,"material_variation":0.0,"weathering":0.0});app.regenerate();await wait_idle()
	var rock_material=Generator._mesh_nodes(app.current_result.node)[0].get_active_material(0).duplicate()
	var rock_geometry=digest(app.current_result.node)
	app.apply_dna({"seed":7788,"quality":0,"material_variation":1.0,"weathering":0.0});app.regenerate();await wait_idle()
	record("procedural_material_variation_real",Generator._mesh_nodes(app.current_result.node)[0].get_active_material(0).albedo_color!=rock_material.albedo_color and digest(app.current_result.node)==rock_geometry)
	app.start_batch(1);idle=await wait_idle(30)
	var batch_path=app.batch_directory
	var manifest_path=batch_path.path_join("batch_manifest.json")
	record("batch_one_variant_three_lods",idle and app.batch_done==3 and app.batch_errors.is_empty() and FileAccess.file_exists(manifest_path),str(app.batch_errors))
	var lod_triangles: Array=[]
	for lod in 3:
		var path=batch_path.path_join("rock_small_boulders_seed7788_lod%d.glb"%lod)
		var imported=app.generator.assets.instantiate_path(path)
		record("batch_lod_%d_reimport"%lod,not imported.has("error"))
		if imported.has("node"):
			lod_triangles.append(Generator.mesh_statistics(imported.node).triangles);imported.node.free()
	record("three_lods_have_decreasing_complexity",lod_triangles.size()==3 and lod_triangles[0]<lod_triangles[1] and lod_triangles[1]<lod_triangles[2],str(lod_triangles))
	app.start_batch(3);app.cancel_generation();idle=await wait_idle()
	record("cancel_batch_clears_queue",idle and app.jobs.queue.is_empty() and app.batch_total==0)
	# Exercise the actual grouped selector, then invalidate its queued preview by
	# rapidly changing families and seeds. A stale result must not replace the last.
	app.select_prop_id("tree_oak")
	var hollow_index=-1
	for index in app.variant_select.item_count:
		if app.variant_select.get_item_metadata(index)=="tree_hollow_tree":hollow_index=index
	if hollow_index>=0:
		app.variant_select.select(hollow_index);app.variant_select.item_selected.emit(hollow_index)
		idle=await wait_idle()
	record("grouped_variant_widget_generates_exact_id",hollow_index>=0 and idle and app.current_definition.prop_id=="tree_hollow_tree" and app.current_result.get("definition",{}).get("prop_id")=="tree_hollow_tree")
	app.seed_input.value=901;app.regenerate()
	app.select_prop_id("plant_prickly_pear_cactus");app.seed_input.value=902;app.regenerate()
	app.select_prop_id("rock_medium_boulders");app.seed_input.value=903;app.regenerate()
	idle=await wait_idle()
	record("rapid_family_variant_switch_discards_stale_jobs",idle and app.current_result.get("definition",{}).get("prop_id")=="rock_medium_boulders" and int(app.current_dna.get("seed",-1))==903 and app.jobs.queue.is_empty())
	finish()
func finish() -> void:
	var failures=checks.filter(func(c):return not c.passed)
	var report={"scope":"Headless instantiated Godot app/control lifecycle; no rendered appearance or Windows runtime verified","engine":Engine.get_version_info(),"elapsed_ms":Time.get_ticks_msec()-started,"checks":checks,"passed":checks.size()-failures.size(),"failed":failures.size(),"synthetic_fixture_note":"Temporary red box used only to test import/export behavior; never a delivered production premade substitute."}
	write_json("res://studio_sources/PredatorIsleEnvironmentGenerator/reports/ui_lifecycle_review.json",report)
	print("UI_QA_SUMMARY ",report.passed," passed / ",report.failed," failed")
	if is_instance_valid(app):app.free()
	app = null
	await process_frame
	await process_frame
	quit(0 if failures.is_empty() else 1)
