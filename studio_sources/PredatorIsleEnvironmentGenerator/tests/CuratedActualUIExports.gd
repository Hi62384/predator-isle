extends SceneTree
## Production Main selection→variant widget→read_dna→worker→assembly→GLB.
## CPU/headless only. This is not a native GUI render or all-art acceptance.
const Exporter=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropExporter.gd")
const DNA=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropDNA.gd")
var app
var folder="res://studio_sources/PredatorIsleEnvironmentGenerator/reports/curated_actual_ui_096"
var selected_ids:Array=[]
var records:Array=[]
var errors:Array=[]
var seed_value=731
var quality=1
var bases_only=false
func _initialize():
	var args=OS.get_cmdline_user_args()
	for i in args.size():
		if args[i]=="--ids" and i+1<args.size():selected_ids=Array(args[i+1].split(","))
		if args[i]=="--output" and i+1<args.size():folder=args[i+1]
		if args[i]=="--seed" and i+1<args.size():seed_value=int(args[i+1])
		if args[i]=="--quality" and i+1<args.size():quality=int(args[i+1])
		if args[i]=="--bases-only":bases_only=true
	call_deferred("run")
func idle():
	var deadline=Time.get_ticks_msec()+30000
	while Time.get_ticks_msec()<deadline:
		await create_timer(.01).timeout
		if not app.jobs.busy and app.jobs.queue.is_empty() and app.jobs.thread==null and app.debounce.is_stopped():return true
	return false
func checkpoint():
	var f=FileAccess.open(folder.path_join("manifest.json"),FileAccess.WRITE)
	f.store_string(JSON.stringify({"generator_version":DNA.GENERATOR_VERSION,"mode":"actual Main UI data/mesh path, headless; visual quality not automatically accepted","records":records,"errors":errors,"seed":seed_value,"quality":quality,"curated_base_count":app.registry.curated_ids.size()},"\t"));f.close()
func run():
	DirAccess.make_dir_recursive_absolute(folder)
	app=load("res://studio_sources/PredatorIsleEnvironmentGenerator/scenes/Main.tscn").instantiate();root.add_child(app);await idle()
	app.jobs.cache.directory="/tmp/prop_curated_ui_fresh_%d"%Time.get_ticks_usec();app.jobs.cache.clear()
	if selected_ids.is_empty():
		for base_id in app.registry.curated_ids:
			var members:Array=[base_id] if bases_only else app.registry.variant_groups.get(base_id,[base_id])
			for member in members:
				if not selected_ids.has(member):selected_ids.append(member)
	for prop_id in selected_ids:
		var definition=app.registry.get_definition(str(prop_id))
		if definition.is_empty():errors.append(str(prop_id)+": unknown definition");continue
		var base=str(prop_id)
		var members=app.registry.variant_groups.get(prop_id,[])
		if not members.is_empty():base=str(members[0])
		if not app.select_prop_id(base):errors.append(str(prop_id)+": base selection failed");continue
		var via_variant=false
		if prop_id!=base:
			for index in app.variant_select.item_count:
				if app.variant_select.get_item_metadata(index)==prop_id:
					app.variant_select.select(index);app.variant_select.item_selected.emit(index);via_variant=true;break
			if not via_variant:errors.append(str(prop_id)+": unavailable variant");continue
		app.seed_input.value=seed_value;app.quality_select.select(quality);var started=Time.get_ticks_usec();app.regenerate();var done=await idle();var elapsed=(Time.get_ticks_usec()-started)/1000.0
		if not done or app.current_definition.prop_id!=prop_id or not app.current_result.has("node") or app.current_result.get("definition",{}).get("prop_id")!=prop_id or int(app.current_dna.get("seed",-1))!=seed_value:
			errors.append(str(prop_id)+": no completed matching preview: "+str(app.status_label.text));checkpoint();continue
		var dna=app.read_dna();var path=folder.path_join(str(prop_id)+".glb");var result=Exporter.export_prop(app.current_result.node,path)
		if result.has("error"):errors.append(str(prop_id)+": "+str(result.error))
		var bounds:AABB=app.current_result.bounds
		records.append({"prop_id":prop_id,"base_id":base,"selected_through_variant_widget":via_variant,"family":definition.generator_family,"dna":dna,"actual_metadata":app.current_result.get("metadata",{}),"triangles":app.current_result.triangles,"surfaces":app.current_result.get("surfaces",-1),"bounds_min":[bounds.position.x,bounds.position.y,bounds.position.z],"bounds_size":[bounds.size.x,bounds.size.y,bounds.size.z],"ui_wait_ms_not_pure_generation":elapsed,"export":result,"path":path,"sha256":FileAccess.get_sha256(path)})
		checkpoint();print("ACTUAL_UI_EXPORT ",prop_id," ",app.current_result.triangles)
	app.cancel_generation();await idle();app.queue_free();await process_frame;quit(0 if errors.is_empty() else 1)
