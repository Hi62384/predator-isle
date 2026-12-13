extends SceneTree
## Actual Main widget→read_dna→generation path, not hand-authored generator DNA.
## Headless widget/mesh export evidence only, not native GUI pixel verification.
const Exporter=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropExporter.gd")
const Profiles=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/geometry/TreeSpeciesProfiles.gd")
const Botanical=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/geometry/BotanicalGeometry.gd")
var app
var checks:Array=[]
var captures:Array=[]
var folder="res://studio_sources/PredatorIsleEnvironmentGenerator/reports/tree_repair_096/ui_actual"
func _initialize():call_deferred("run")
func check(label:String,passed:bool,detail:Variant=""):
	checks.append({"name":label,"passed":passed,"detail":detail});print("CURATED_UI ",label," ",passed)
func idle():
	var deadline=Time.get_ticks_msec()+30000
	while Time.get_ticks_msec()<deadline:
		await create_timer(.01).timeout
		if not app.jobs.busy and app.jobs.queue.is_empty() and app.jobs.thread==null and app.debounce.is_stopped():return true
	return false
func run():
	DirAccess.make_dir_recursive_absolute(folder)
	check("local_effect_soft_texture_has_mips",preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropEffects.gd")._soft_particle_texture().get_image().has_mipmaps())
	app=load("res://studio_sources/PredatorIsleEnvironmentGenerator/scenes/Main.tscn").instantiate();root.add_child(app)
	await idle();app.jobs.cache.directory="/tmp/prop_profile_ui_fresh_%d"%Time.get_ticks_usec();app.jobs.cache.clear()
	check("curated_default_matches_current_catalog",app.filtered.size()==app.registry.curated_ids.size() and not app.filtered.is_empty(),app.filtered.size())
	check("original_870_exact_ids_retained",app.registry.definitions.size()==870)
	app.advanced_catalog.button_pressed=true
	check("legacy_category_filters_expand",app.category_select.item_count==app.registry.categories(false).size()+1)
	app.advanced_catalog.button_pressed=false
	check("curated_category_filters_restore",app.category_select.item_count==app.registry.categories(true).size()+1 and app.filtered.size()==app.registry.curated_ids.size())
	check("ground_litter_search_label",app.registry.filter("Ground litter","","","",true).size()==1)
	app.select_prop_id("debris_fallen_leaves")
	var litter_ids:Array=[]
	for index in app.variant_select.item_count:litter_ids.append(str(app.variant_select.get_item_metadata(index)))
	check("ground_litter_merged_variants",litter_ids.has("debris_bark_chips") and litter_ids.has("debris_fallen_petals") and litter_ids.has("debris_small_twigs"))
	check("acorn_resource_base_retained",app.registry.is_curated("debris_acorns"))
	var ready=true
	for d in app.filtered:
		if not app.generator.assets.missing_assets([d]).is_empty():ready=false
	check("no_missing_external_models_default",ready)
	var biome_ok=true
	for i in range(1,app.biome_select.item_count):
		app.biome_select.select(i);app._filter_props()
		if app.filtered.is_empty():biome_ok=false
	app.biome_select.select(0);app._filter_props();check("curated_all36_biomes_have_content",biome_ok)
	app.select_prop_id("tree_oak");check("oak_no_untouched_overrides",app.read_dna().params.is_empty(),app.read_dna().params)
	for seed_value in [5,0,6]:
		app.seed_input.value=seed_value;app.regenerate();var done=await idle();var dna=app.read_dna();var prof=Profiles.apply(app.current_definition,dna)
		check("seed_"+str(seed_value)+"_no_forced_age_height",not dna.params.has("age") and not dna.params.has("height"),dna.params)
		check("seed_"+str(seed_value)+"_preview_complete",done and not app.current_result.is_empty(),app.status_label.text)
		var output={}
		if app.current_result.has("node"):output=Exporter.export_prop(app.current_result.node,folder.path_join("oak_ui_seed%d.glb"%seed_value))
		var meta=app.current_result.get("metadata",{})
		var bounds:AABB=app.current_result.get("bounds",AABB())
		check("seed_"+str(seed_value)+"_actual_worker_profile",meta.get("seeded_growth_class")==prof.seeded_growth_class and meta.get("effective_leaf_shape")=="leaf_oak" and is_equal_approx(float(meta.get("effective_leaf_size_m",0)),.11),meta)
		var height_rng=Botanical.rng_for(dna,1057)
		var expected_height=float(prof.height)*float(dna.get("size",1))*height_rng.randf_range(.9,1.13)*lerpf(.6,1.15,float(prof.age))
		check("seed_"+str(seed_value)+"_actual_profile_height",is_equal_approx(float(meta.get("effective_height_m",0)),expected_height),meta.get("effective_height_m"))
		captures.append({"prop_id":app.current_definition.prop_id,"dna":dna,"stage":prof.seeded_growth_class,"profile_height":prof.height,"actual_metadata":meta,"actual_bounds_size":[bounds.size.x,bounds.size.y,bounds.size.z],"export":output,"triangles":app.current_result.get("triangles",-1)})
	check("seeded_three_distinct_stages",captures[0].stage!=captures[1].stage and captures[1].stage!=captures[2].stage and captures[0].stage!=captures[2].stage,captures.map(func(r):return r.stage))
	check("actual_old_oak_taller_and_wider_than_young",captures[2].actual_bounds_size[1]>captures[0].actual_bounds_size[1]*1.5 and maxf(captures[2].actual_bounds_size[0],captures[2].actual_bounds_size[2])>maxf(captures[0].actual_bounds_size[0],captures[0].actual_bounds_size[2])*1.5,captures.map(func(r):return r.actual_bounds_size))
	app.parameter_controls.height.value=12.5;var explicit=app.read_dna();check("explicit_height_pinned",is_equal_approx(explicit.params.get("height",0),12.5))
	app.seed_input.value=9;check("explicit_height_survives_new_seed",is_equal_approx(app.read_dna().params.get("height",0),12.5))
	app.retained_params.clear();app._build_parameters();check("reset_removes_pins",app.read_dna().params.is_empty())
	app.select_prop_id("tree_maple");check("species_selection_clears_old_pins",app.read_dna().params.is_empty())
	check("maple_own_leaf_shape",Profiles.apply(app.current_definition,app.read_dna()).leaf_shape=="leaf_maple")
	app.select_prop_id("tree_banana_plant");app.regenerate();await idle()
	check("banana_default_unpinned",app.read_dna().params.is_empty())
	check("banana_controls_match_herb_generator",app.parameter_controls.size()==2 and app.parameter_controls.has("height") and app.parameter_controls.has("leaf_size") and app.advanced_controls.is_empty() and is_equal_approx(app.parameter_controls.height.value,3.4))
	var banana_bounds:AABB=app.current_result.get("bounds",AABB())
	check("banana_actual_default_bounds",banana_bounds.size.y>2.0 and banana_bounds.size.y<7.0,banana_bounds.size.y)
	app.parameter_controls.height.value=5.0;check("banana_explicit_height_pinned",app.read_dna().params.get("height")==5.0)
	app.select_prop_id("rock_medium_boulders");check("family_change_no_tree_height_or_leaf",not app.read_dna().params.has("leaf_size") and not app.read_dna().params.has("trunk_radius"))
	app.select_prop_id("tree_hollow_tree");check("exact_hidden_legacy_variant_load",app.current_definition.prop_id=="tree_hollow_tree")
	app.select_prop_id("insect_giant_insect_body_shell_remains");check("missing_hybrid_explicit_only",app.current_definition.prop_id=="insect_giant_insect_body_shell_remains" and not app.generator.assets.missing_assets([app.current_definition]).is_empty())
	app.select_prop_id("tree_oak");app.apply_dna({"seed":731,"params":{"height":9.0,"age":.65,"leaf_size":.45}})
	check("old_config_explicit_controls_preserved",app.read_dna().params=={"height":9.0,"age":.65,"leaf_size":.45})
	var legacy_path=folder.path_join("legacy_config_fixture.json")
	var fixture=FileAccess.open(legacy_path,FileAccess.WRITE)
	fixture.store_string(JSON.stringify({"schema_version":1,"generator_version":"0.9.5","prop_id":"tree_oak","dna":{"seed":731,"params":{"height":9.0,"age":.65,"leaf_size":.45,"branch_count":11}}}));fixture.close()
	check("legacy_ui_load_migrates_echoed_defaults",app.load_configuration(legacy_path) and not app.read_dna().params.has("leaf_size") and app.read_dna().params.get("branch_count")==11)
	check("migration_notice_visible",app.configuration_notice.contains("Migrated"))
	app.advanced_catalog.button_pressed=true
	check("legacy_ui_exact_optout",app.load_configuration(legacy_path) and app.read_dna().params.get("leaf_size")==.45 and app.read_dna().params.get("height")==9.0)
	app.advanced_catalog.button_pressed=false
	app.cancel_generation();await idle();app.queue_free();await process_frame
	var passed=checks.all(func(c):return c.passed);var f=FileAccess.open(folder.path_join("report.json"),FileAccess.WRITE);f.store_string(JSON.stringify({"passed":passed,"checks":checks,"actual_ui_mesh_captures":captures,"mode":"headless actual widgets and production meshes; not native GPU screenshot"},"\t"));f.close();quit(0 if passed else 1)
