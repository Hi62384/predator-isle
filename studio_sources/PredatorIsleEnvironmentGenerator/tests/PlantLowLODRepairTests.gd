extends SceneTree
## Actual Main default-profile Low budget and exact pre-repair Medium/High parity.
## Baseline scripts are external snapshots passed with --baseline; never shipped art.
const Generator=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropGenerator.gd")
const Exporter=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropExporter.gd")
const DNA=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropDNA.gd")
const IDS=["tree_banana_plant","plant_berry_bush","plant_prickly_pear_cactus","plant_columnar_cactus"]
var app
var folder="res://studio_sources/PredatorIsleEnvironmentGenerator/reports/plant_low_lod_repair096"
var baseline_path=""
var records:Array=[]
var errors:Array=[]
func _initialize():
	var args=OS.get_cmdline_user_args()
	for i in args.size():
		if args[i]=="--baseline" and i+1<args.size():baseline_path=args[i+1]
		if args[i]=="--output" and i+1<args.size():folder=args[i+1]
	call_deferred("run")
func idle():
	var deadline=Time.get_ticks_msec()+30000
	while Time.get_ticks_msec()<deadline:
		await create_timer(.01).timeout
		if not app.jobs.busy and app.jobs.queue.is_empty() and app.jobs.thread==null and app.debounce.is_stopped():return true
	return false
func geometry_hash(node):
	var context=HashingContext.new();context.start(HashingContext.HASH_SHA256)
	for mesh_node in Generator._mesh_nodes(node):
		context.update(var_to_bytes(mesh_node.transform))
		for surface in mesh_node.mesh.get_surface_count():context.update(var_to_bytes(mesh_node.mesh.surface_get_arrays(surface)))
	return context.finish().hex_encode()
func payload_art_hash(payload):
	var context=HashingContext.new();context.start(HashingContext.HASH_SHA256)
	for part in payload.get("parts",[]):context.update(var_to_bytes(part))
	context.update(var_to_bytes(payload.get("components",[])))
	return context.finish().hex_encode()
func save_json(path,value):
	var file=FileAccess.open(path,FileAccess.WRITE);file.store_string(JSON.stringify(value,"\t"));file.close()
func run():
	DirAccess.make_dir_recursive_absolute(folder)
	if baseline_path.is_empty() or not FileAccess.file_exists(baseline_path):push_error("Pass readable --baseline PlantGenerator snapshot");quit(2);return
	var baseline_script=load(baseline_path)
	var baseline=Generator.new();baseline.prepare();baseline.generators.plant=baseline_script;baseline.generators.tree=baseline_script
	app=load("res://studio_sources/PredatorIsleEnvironmentGenerator/scenes/Main.tscn").instantiate();root.add_child(app);await idle()
	app.jobs.cache.directory="/tmp/prop_low_plant_ui_fresh_%d"%Time.get_ticks_usec();app.jobs.cache.clear()
	for seed_value in [731,0,785122]:
		for quality in range(3):
			var group=folder.path_join("q%d_s%d"%[quality,seed_value]);DirAccess.make_dir_recursive_absolute(group)
			var group_rows:Array=[]
			for prop_id in IDS:
				if not app.select_prop_id(prop_id):errors.append(prop_id+": selection failed");continue
				app.seed_input.value=seed_value;app.quality_select.select(quality);app.regenerate()
				if not await idle() or not app.current_result.has("node") or app.current_result.get("definition",{}).get("prop_id")!=prop_id or int(app.current_dna.get("seed",-1))!=seed_value:
					errors.append(prop_id+": no matching completed Main result");continue
				var definition=app.registry.get_definition(prop_id);var dna=app.read_dna()
				var old_payload=baseline.generate(definition,dna);var old_result=baseline.build_result(definition,dna,old_payload)
				if old_result.has("error"):errors.append(prop_id+": baseline "+str(old_result.error));continue
				var current_payload=app.generator.generate(definition,dna)
				var current=app.current_result;var before_hash=geometry_hash(old_result.node);var after_hash=geometry_hash(current.node)
				var payload_equal=payload_art_hash(old_payload)==payload_art_hash(current_payload)
				if quality>0 and (before_hash!=after_hash or not payload_equal):errors.append("%s q%d s%d Medium/High art changed"%[prop_id,quality,seed_value])
				var budget=current.metadata.performance_budget
				if budget.triangles_over_target or budget.surfaces_over_target:errors.append("%s q%d s%d budget %d/%d"%[prop_id,quality,seed_value,current.triangles,budget.triangle_target])
				var construction=current.metadata.get("construction",{});var old_construction=old_result.metadata.get("construction",{})
				for key in ["pad_count","arms"]:
					if construction is Dictionary and construction.get(key)!=old_construction.get(key):errors.append(prop_id+": changed "+key)
				if current.metadata.get("pseudostems")!=old_result.metadata.get("pseudostems"):errors.append(prop_id+": changed clump count")
				if construction is Dictionary and int(construction.get("junction_topology",{}).get("port_domain_violations",0))!=0:errors.append(prop_id+": invalid junction domain")
				var path=group.path_join(prop_id+".glb");var exported=Exporter.export_prop(current.node,path)
				if exported.has("error"):errors.append(prop_id+": export failed "+str(exported.error))
				var bounds:AABB=current.bounds
				var row={"prop_id":prop_id,"family":definition.generator_family,"dna":dna,"seed":seed_value,"quality":quality,"triangles_before":old_result.triangles,"triangles":current.triangles,"surfaces":current.surfaces,"before_geometry_sha256":before_hash,"geometry_sha256":after_hash,"exact_geometry_unchanged":before_hash==after_hash,"exact_payload_art_unchanged":payload_equal,"bounds_min":[bounds.position.x,bounds.position.y,bounds.position.z],"bounds_size":[bounds.size.x,bounds.size.y,bounds.size.z],"actual_metadata":current.metadata,"export":exported,"path":path}
				records.append(row);group_rows.append(row);old_result.node.free()
				print("PLANT_LOW_REPAIR ",prop_id," q",quality," s",seed_value," ",row.triangles_before," -> ",row.triangles," exact ",row.exact_geometry_unchanged)
				save_json(group.path_join("manifest.json"),{"records":group_rows,"errors":errors,"seed":seed_value,"quality":quality})
				save_json(folder.path_join("comparison.json"),{"passed":errors.is_empty(),"version":DNA.GENERATOR_VERSION,"records":records,"errors":errors,"scope":"36 actual Main default-profile GLBs; exact pre-repair raw art and assembled buffer equality at Medium/High. Structural topology audited separately; not native visual proof."})
	var stress:Array=[]
	for row in records:
		if row.seed!=731 or row.quality!=0:continue
		var definition=app.registry.get_definition(row.prop_id)
		for seed_value in range(32):
			var dna=row.dna.duplicate(true);dna.seed=seed_value
			var result=app.generator.build_result(definition,dna,app.generator.generate(definition,dna))
			if result.has("error"):errors.append("stress "+row.prop_id+": "+str(result.error));continue
			var budget=result.metadata.performance_budget
			if budget.triangles_over_target or budget.surfaces_over_target:errors.append("stress %s s%d budget %d/%d"%[row.prop_id,seed_value,result.triangles,budget.triangle_target])
			var baseline_diagnostics={}
			if row.prop_id=="plant_columnar_cactus":
				baseline_diagnostics=baseline.generate(definition,dna).get("metadata",{}).get("construction",{})
				if int(result.metadata.get("construction",{}).get("junction_topology",{}).get("port_domain_violations",0))!=0:errors.append("stress %s s%d invalid junction domain"%[row.prop_id,seed_value])
			stress.append({"prop_id":row.prop_id,"seed":seed_value,"triangles":result.triangles,"target":budget.triangle_target,"metadata":result.metadata.get("construction",{}),"baseline_construction":baseline_diagnostics})
			result.node.free()
	var higher_stress:Array=[]
	for row in records:
		if row.prop_id!="plant_columnar_cactus" or row.seed!=731 or row.quality!=0:continue
		var definition=app.registry.get_definition(row.prop_id)
		for quality in [1,2]:
			for seed_value in range(32):
				var dna=row.dna.duplicate(true);dna.seed=seed_value;dna.quality=quality
				var current_payload=app.generator.generate(definition,dna);var old_payload=baseline.generate(definition,dna)
				var result=app.generator.build_result(definition,dna,current_payload);var before=baseline.build_result(definition,dna,old_payload)
				if result.has("error") or before.has("error"):errors.append("Higher columnar stress failed to assemble");continue
				var construction=result.metadata.construction;var budget=result.metadata.performance_budget
				var exact_art=payload_art_hash(current_payload)==payload_art_hash(old_payload)
				var exact_buffers=geometry_hash(result.node)==geometry_hash(before.node)
				if int(construction.arms)<2 and (not exact_art or not exact_buffers):errors.append("q%d s%d single/no-arm reviewed geometry changed"%[quality,seed_value])
				if budget.triangles_over_target or budget.surfaces_over_target:errors.append("q%d s%d higher columnar budget %d/%d"%[quality,seed_value,result.triangles,budget.triangle_target])
				if int(construction.junction_topology.port_domain_violations)!=0:errors.append("q%d s%d higher columnar invalid junction domain"%[quality,seed_value])
				higher_stress.append({"seed":seed_value,"quality":quality,"arms":construction.arms,"triangles":result.triangles,"triangle_target":budget.triangle_target,"exact_payload_art_unchanged":exact_art,"exact_assembled_buffers_unchanged":exact_buffers,"port_domain_violations":construction.junction_topology.port_domain_violations})
				result.node.free();before.node.free()
	save_json(folder.path_join("higher_columnar_stress.json"),{"passed":errors.is_empty(),"records":higher_stress,"errors":errors,"scope":"64 Medium/High columnar cases. Two-arm joins/spine density repaired; every one/no-arm payload and assembled buffer must exactly match pre-repair source."})
	for prop_id in IDS:
		for seed_value in [731,0,785122]:
			var previous=0
			for row in records:
				if row.prop_id!=prop_id or row.seed!=seed_value:continue
				if row.triangles<=previous:errors.append("%s s%d non-increasing LOD"%[prop_id,seed_value])
				previous=row.triangles
	save_json(folder.path_join("stress.json"),{"passed":errors.is_empty(),"records":stress,"errors":errors,"scope":"128 assembled default-profile Low budgets across seeds0–31. Actual Main exercised separately for seeds731/0/785122."})
	save_json(folder.path_join("comparison.json"),{"passed":errors.is_empty(),"version":DNA.GENERATOR_VERSION,"records":records,"errors":errors,"scope":"36 actual Main default-profile GLBs; exact pre-repair raw art and assembled buffer equality at Medium/High. Structural topology audited separately; not native visual proof."})
	app.cancel_generation();await idle();app.queue_free();await process_frame
	print("PLANT_LOW_REPAIR_DONE ",records.size()," errors ",errors.size());quit(0 if errors.is_empty() and records.size()==36 else 1)
