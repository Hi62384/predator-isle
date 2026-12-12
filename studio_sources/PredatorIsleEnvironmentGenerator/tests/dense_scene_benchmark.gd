extends SceneTree
const Registry = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropRegistry.gd")
const Generator = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropGenerator.gd")
const Exporter = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropExporter.gd")
const DNA = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropDNA.gd")
const Cache = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/performance/MeshVariantCache.gd")
const Instances = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/performance/PropInstancing.gd")
const State = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/integration/ResourceState.gd")
const Viewer = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/integration/DenseSceneViewer.gd")
var failures: Array = []
var report: Dictionary = {}
var checks: int = 0

func _initialize() -> void:
	call_deferred("run")
	create_timer(80).timeout.connect(func() -> void: push_error("Dense benchmark watchdog expired");quit(2))

func check(condition: bool, message: String) -> void:
	checks+=1
	if not condition:failures.append(message)

func mesh_bytes(mesh: Mesh) -> int:
	var bytes: int = 0
	for surface: int in range(mesh.get_surface_count()):
		var arrays: Array = mesh.surface_get_arrays(surface)
		for pair: Array in [[Mesh.ARRAY_VERTEX,12],[Mesh.ARRAY_NORMAL,12],[Mesh.ARRAY_TANGENT,4],[Mesh.ARRAY_TEX_UV,8],[Mesh.ARRAY_TEX_UV2,8],[Mesh.ARRAY_COLOR,16],[Mesh.ARRAY_INDEX,4]]:
			if arrays[int(pair[0])]!=null:bytes+=arrays[int(pair[0])].size()*int(pair[1])
	return bytes

func finish() -> void:
	report["ok"]=failures.is_empty();report["checks"]=checks;report["failures"]=failures
	var file: FileAccess = FileAccess.open("res://studio_sources/PredatorIsleEnvironmentGenerator/reports/dense_scene_benchmark.json",FileAccess.WRITE)
	if file:file.store_string(JSON.stringify(report,"\t",true,true))
	print(JSON.stringify(report))
	quit(0 if failures.is_empty() else 1)

func run() -> void:
	var start: int = Time.get_ticks_usec()
	report={"scope":"Measured headless CPU generation, cache, actual MultiMesh LOD/culling, instancing, promotion and persistence. This is NOT a GPU FPS or draw-throughput benchmark.","gpu_fps_measured":false,"render_backend":"headless","seed":785122,"counts":{"grass":10000,"stones":2000,"shrubs":500},"variant_pool_per_type":4,"lod_levels":3,"starting_static_memory_bytes":int(Performance.get_monitor(Performance.MEMORY_STATIC))}
	var registry: RefCounted = Registry.new()
	check(registry.load_catalog(),"Catalog load")
	var generator: RefCounted = Generator.new()
	generator.prepare()
	var cache: RefCounted = Cache.new()
	cache.directory="user://dense_benchmark_cache"
	DirAccess.make_dir_recursive_absolute(cache.directory)
	cache.max_memory_entries=64
	cache.clear()
	var specs: Array = [{"prop_id":"plant_short_grass","count":10000,"label":"grass"},{"prop_id":"rock_pebble_clusters","count":2000,"label":"stones"},{"prop_id":"plant_berry_bush","count":500,"label":"shrubs"}]
	var cached_meshes: Dictionary = {}
	var keys: Array = []
	var pools: Array = []
	var mesh_memory: int = 0
	var triangle_budget: Dictionary = {"0":0,"1":0,"2":0}
	var pool_started: int = Time.get_ticks_usec()
	for spec: Dictionary in specs:
		var definition: Dictionary = registry.get_definition(spec.prop_id)
		check(not definition.is_empty(),"Definition exists: "+str(spec.prop_id))
		for variant: int in range(4):
			var base_key: String = "%s:pool:%d" % [spec.prop_id,variant]
			var lod_meshes: Dictionary = {}
			var triangles: Dictionary = {}
			var generation_ms: Dictionary = {}
			for quality: int in range(3):
				var dna: Dictionary = DNA.normalize({"seed":785122+variant*137,"quality":quality,"detail":.6,"weathering":.2,"variation":.65})
				var key: String = DNA.cache_key(definition,dna)
				keys.append(key)
				var payload: Dictionary = cache.get_payload(key)
				check(payload.is_empty(),"Fresh isolated benchmark cache miss")
				var generation_start: int = Time.get_ticks_usec()
				payload=generator.generate(definition,dna)
				check(not payload.has("error"),"Generation "+base_key+" LOD "+str(quality)+": "+str(payload.get("error","")))
				if payload.has("error"):finish();return
				cache.put_payload(key,payload)
				var result: Dictionary = generator.build_result(definition,dna,payload)
				check(not result.has("error"),"Build result "+base_key+": "+str(result.get("error","")))
				if result.has("error"):finish();return
				var mesh: ArrayMesh = Exporter._merge_meshes(result.node)
				result.node.free()
				lod_meshes[quality]=mesh
				triangles[str(quality)]=Instances.mesh_triangle_count(mesh)
				generation_ms[str(quality)]=float(Time.get_ticks_usec()-generation_start)/1000.0
				check(int(triangles[str(quality)])>0,"Real generated triangle mesh")
				triangle_budget[str(quality)]+=int(triangles[str(quality)])*int(spec.count/4)
				mesh_memory+=mesh_bytes(mesh)
			check(int(triangles["0"])<int(triangles["1"]) and int(triangles["1"])<int(triangles["2"]),"Three distinct increasing triangle budgets: "+base_key)
			cached_meshes[base_key]={"mesh":lod_meshes[2],"lod_meshes":lod_meshes}
			pools.append({"prop_id":spec.prop_id,"variant":variant,"triangles":triangles,"generation_build_merge_ms":generation_ms})
	report["pool_generation_build_cache_ms"]=float(Time.get_ticks_usec()-pool_started)/1000.0
	report["pool_meshes"]=pools;report["mesh_buffer_bytes_estimate"]=mesh_memory;report["triangle_budget_all_instances_by_lod"]=triangle_budget
	var hit_started: int = Time.get_ticks_usec()
	for key: String in keys:check(not cache.get_payload(key).is_empty(),"Warm memory cache hit")
	report["warm_cache_lookup_ms"]=float(Time.get_ticks_usec()-hit_started)/1000.0
	cache.memory.clear();cache.memory_order.clear()
	var disk_started: int = Time.get_ticks_usec()
	for key: String in keys:check(not cache.get_payload(key).is_empty(),"Persisted disk cache hit")
	report["disk_cache_reload_ms"]=float(Time.get_ticks_usec()-disk_started)/1000.0
	report["cache_statistics"]=cache.statistics()
	var placements: Array = []
	var ids_by_type: Dictionary = {}
	var rng: RandomNumberGenerator = RandomNumberGenerator.new();rng.seed=785122
	var placement_start: int = Time.get_ticks_usec()
	for spec: Dictionary in specs:
		var definition: Dictionary = registry.get_definition(spec.prop_id)
		ids_by_type[spec.label]=[]
		for index: int in range(int(spec.count)):
			var variant: int = index%4
			var x: float = float(index%100)*.8+.4
			var z: float = float(index/100)*.8+.4
			var scale_value: float = rng.randf_range(.8,1.2)
			if spec.label=="stones":z=float(index/100)*4+.5;scale_value=rng.randf_range(.3,.55)
			if spec.label=="shrubs":x=float(index%25)*3.2+1.5;z=float(index/25)*4+1.5
			var position: Vector3 = Vector3(x+rng.randf_range(-.25,.25),0,z+rng.randf_range(-.25,.25))
			var persistence_id: String = "dense:%s:%d" % [spec.prop_id,index]
			var state: Dictionary = State.create(definition,785122+variant*137,persistence_id)
			var placement: Dictionary = {"prop_id":spec.prop_id,"mesh_cache_key":"%s:pool:%d" % [spec.prop_id,variant],"world_persistence_id":persistence_id,"transform":Transform3D(Basis(Vector3.UP,rng.randf()*TAU).scaled(Vector3.ONE*scale_value),position),"resource_metadata":state,"interaction_metadata":{"interaction_type":definition.interaction_type},"lod_profile":definition.lod_profile,"material_variation":{"tint":Color(rng.randf_range(.9,1),rng.randf_range(.9,1),rng.randf_range(.9,1))},"dna":{"seed":785122+variant*137,"quality":2}}
			placements.append(placement)
			ids_by_type[spec.label].append(persistence_id)
	report["placement_preparation_ms"]=float(Time.get_ticks_usec()-placement_start)/1000.0
	report["placement_count"]=placements.size();report["unique_seed_variants"]=cached_meshes.size();report["average_instances_per_variant"]=float(placements.size())/float(cached_meshes.size())
	var scene: Node3D = Node3D.new();scene.name="DenseSceneBenchmark";root.add_child(scene)
	var batch_root: Node3D = Node3D.new();batch_root.name="RegionBatches";scene.add_child(batch_root)
	var manager: RefCounted = Instances.new()
	var build_start: int = Time.get_ticks_usec()
	var stats: Dictionary = manager.build_batches(batch_root,placements,cached_meshes,32)
	report["batch_build_ms"]=float(Time.get_ticks_usec()-build_start)/1000.0;report["batch_statistics"]=stats
	check(stats.instance_count==12500 and stats.missing.is_empty(),"All 12500 real-mesh instances batched")
	check(stats.batch_count>1 and stats.batch_count<500,"Spatially bounded region batches")
	var buffer_bytes: int = 0
	var resource_buffer_bytes: int = 0
	var cpu_buffer_bytes: int = 0
	for batch: Dictionary in manager.batches.values():
		buffer_bytes+=RenderingServer.multimesh_get_buffer(batch.node.multimesh.get_rid()).size()*4
		resource_buffer_bytes+=batch.node.multimesh.buffer.size()*4
		cpu_buffer_bytes+=batch.cpu_buffer.size()*4
		check(batch.cpu_buffer.size()==batch.node.multimesh.instance_count*16,"Complete authoritative transform+RGBA buffer submitted")
		check(batch.node.multimesh.buffer==batch.cpu_buffer,"Actual MultiMesh resource buffer equals the entire submitted packed data")
	report["rendering_server_buffer_readback_bytes"]=buffer_bytes
	report["multimesh_resource_cached_buffer_bytes"]=resource_buffer_bytes
	report["cpu_submitted_instance_buffer_bytes"]=cpu_buffer_bytes
	report["display_server"]=DisplayServer.get_name()
	report["rendering_server_readback_available"]=DisplayServer.get_name()!="headless"
	report["rendering_server_readback_note"]="DisplayServer=headless: transform getter/draw behavior is unavailable. Buffer APIs retain CPU caches (their returned byte counts are reported), not verified GPU readback. The assigned MultiMesh.resource.buffer values, serialized buffers, CPU submitted transforms and persistence are validated." if DisplayServer.get_name()=="headless" else "Non-headless display: RenderingServer transform readback checks enabled; still no FPS measurement."
	check(cpu_buffer_bytes==12500*16*4,"Exactly 800000 bytes of packed transform+RGBA instance data")
	for placement: Dictionary in placements:
		var record: Dictionary = manager.records[placement.world_persistence_id]
		check(manager.submitted_transform(placement.world_persistence_id).is_equal_approx(record.local_transform),"Submitted packed buffer reconstructs intended local transform")
	var lod_reports: Array = []
	for camera_position: Vector3 in [Vector3(10,3,10),Vector3(40,8,-30),Vector3(40,8,-105),Vector3(500,100,500),Vector3(10,3,10)]:
		var lod: Dictionary = manager.update_lod(camera_position)
		lod["camera_position"]=[camera_position.x,camera_position.y,camera_position.z]
		lod_reports.append(lod)
		check(lod.geometry_generated==0 and lod.fallback_batches==0,"Actual cached 3LOD switching without generation or fallback")
		for batch: Dictionary in manager.batches.values():
			check(batch.node.multimesh.mesh==batch.lod_meshes[int(batch.current_quality)],"Batch mesh resource matches selected cached LOD")
			if not batch.node.visible:check(batch.node.multimesh.visible_instance_count==0,"Culled batch submits zero visible instances")
	report["runtime_lod_updates"]=lod_reports
	check(lod_reports[3].visible_instances==0,"Far camera culls entire dense scene")
	check(lod_reports[4].visible_instances==12500,"Returning camera restores dense instance counts")
	var promote_ids: Array = ids_by_type.grass.slice(0,25)+ids_by_type.stones.slice(0,15)+ids_by_type.shrubs.slice(0,10)
	var promotion_start: int = Time.get_ticks_usec()
	for id: String in promote_ids:check(manager.promote(id,scene)!=null,"Promote existing instance")
	report["promotion_50_ms"]=float(Time.get_ticks_usec()-promotion_start)/1000.0
	check(manager.promoted.size()==50,"Exactly 50 active collision/interaction nodes")
	var harvest_start: int = Time.get_ticks_usec()
	for index: int in range(30):
		var id: String = promote_ids[index]
		var state: Dictionary = manager.records[id].state
		var amount: float = float(state.maximum_resources)+1.0 if index<10 else 1.0
		var harvest: Dictionary = manager.harvest(id,amount,String(state.harvesting_requirements.method),100.0,1000.0)
		check(harvest.ok,"Authorized harvest state transition")
	report["harvest_30_including_10_depletions_ms"]=float(Time.get_ticks_usec()-harvest_start)/1000.0
	var demotion_start: int = Time.get_ticks_usec()
	for id: String in promote_ids:manager.demote(id)
	report["demotion_ms"]=float(Time.get_ticks_usec()-demotion_start)/1000.0
	check(manager.promoted.is_empty(),"All promoted physics nodes demoted")
	var persistence: String = manager.export_persistence()
	report["persistence_bytes"]=persistence.to_utf8_buffer().size();report["persistent_modified_objects"]=manager.persistent_states.size()
	var serialized: FileAccess = FileAccess.open("res://studio_sources/PredatorIsleEnvironmentGenerator/reports/dense_scene_persistence.json",FileAccess.WRITE)
	if serialized:serialized.store_string(persistence);serialized.close()
	manager.clear();await process_frame
	var restored_manager: RefCounted = Instances.new()
	check(restored_manager.import_persistence(persistence),"Dense persistence import validates")
	var reload_start: int = Time.get_ticks_usec()
	restored_manager.build_batches(batch_root,placements,cached_meshes,32)
	report["restore_and_rebatch_ms"]=float(Time.get_ticks_usec()-reload_start)/1000.0
	for index: int in range(10):
		var record: Dictionary = restored_manager.records[promote_ids[index]]
		var batch: MultiMeshInstance3D = restored_manager.batches[record.batch_key].node
		check(record.state.persistent_removal,"Depleted persistent state survives reload")
		check(restored_manager.submitted_transform(promote_ids[index]).basis.determinant()==0.0,"Reload submits zero-scale packed transform for depleted instance")
		check(Instances.read_buffer_transform(batch.multimesh.buffer,int(record.index)).basis.determinant()==0.0,"Actual MultiMesh resource buffer retains zero-scale depleted transform after reload")
		if report.rendering_server_readback_available:
			check(batch.multimesh.get_instance_transform(record.index).basis.determinant()==0.0,"Available RenderingServer confirms hidden depleted transform")
	# Save an executable graphical fixture, but do not measure or claim GPU FPS here.
	var camera: Camera3D = Camera3D.new();camera.name="Camera3D";camera.current=true;camera.far=700;scene.add_child(camera);camera.position=Vector3(100,50,100);camera.look_at(Vector3(40,0,40))
	var light: DirectionalLight3D = DirectionalLight3D.new();light.name="PreviewSun";light.rotation_degrees=Vector3(-48,-32,0);light.light_energy=1.3;scene.add_child(light)
	var environment: WorldEnvironment = WorldEnvironment.new();environment.environment=Environment.new();environment.environment.background_mode=Environment.BG_COLOR;environment.environment.background_color=Color(.12,.16,.19);environment.environment.ambient_light_source=Environment.AMBIENT_SOURCE_COLOR;environment.environment.ambient_light_color=Color(.75,.78,.8);environment.environment.ambient_light_energy=.7;scene.add_child(environment)
	var floor_node: MeshInstance3D = MeshInstance3D.new();floor_node.name="PreviewGround_NotGeneratedTerrain";var plane: PlaneMesh = PlaneMesh.new();plane.size=Vector2(90,90);floor_node.mesh=plane;floor_node.position=Vector3(40,-.03,40);var floor_material: StandardMaterial3D = StandardMaterial3D.new();floor_material.albedo_color=Color(.16,.19,.15);floor_material.roughness=1;floor_node.material_override=floor_material;scene.add_child(floor_node)
	var controller: Node = Node.new();controller.name="CachedLODPreviewController";scene.add_child(controller);controller.set_script(Viewer)
	restored_manager.update_lod(camera.global_position)
	var export_start: int = Time.get_ticks_usec()
	var exported: Dictionary = Exporter.export_prop(scene,"res://studio_sources/PredatorIsleEnvironmentGenerator/scenes/DenseSceneBenchmark.tscn")
	if exported.get("ok",false) and int(exported.get("bytes",0))>20*1024*1024:
		DirAccess.remove_absolute("res://studio_sources/PredatorIsleEnvironmentGenerator/scenes/DenseSceneBenchmark.tscn")
		exported=Exporter.export_prop(scene,"res://studio_sources/PredatorIsleEnvironmentGenerator/scenes/DenseSceneBenchmark.scn")
	if exported.get("ok",false) and int(exported.get("bytes",0))>20*1024*1024:
		DirAccess.remove_absolute(str(exported.path));exported={"ok":false,"reason":"Generated fixture omitted because it exceeds the 20MiB package cap"}
	report["fixture_export"]=exported;report["fixture_export_ms"]=float(Time.get_ticks_usec()-export_start)/1000.0
	check(exported.get("ok",false),"Bounded reusable graphical fixture exported")
	if exported.get("ok",false):
		var packed: PackedScene = load(str(exported.path))
		check(packed!=null,"Graphical fixture loads as PackedScene")
		if packed!=null:
			var roundtrip_scene: Node3D = packed.instantiate()
			root.add_child(roundtrip_scene)
			var rebound: RefCounted = Instances.new()
			check(rebound.attach_existing_batches(roundtrip_scene)==108,"Saved fixture restores all spatial batches")
			var saved_bytes: int = 0
			var saved_instances: int = 0
			for batch: Dictionary in rebound.batches.values():
				saved_bytes+=batch.cpu_buffer.size()*4
				saved_instances+=batch.node.multimesh.instance_count
				check(batch.cpu_buffer.size()==batch.node.multimesh.instance_count*16,"Saved fixture retains every instance buffer for real-renderer upload")
			check(saved_bytes==800000 and saved_instances==12500,"Fixture roundtrip preserves all12500 transforms and colors")
			report["fixture_roundtrip"]={"instances":saved_instances,"cpu_buffer_bytes":saved_bytes,"region_batches":rebound.batches.size(),"rendered_gpu_verified":false}
			roundtrip_scene.queue_free()
	report["ending_static_memory_bytes"]=int(Performance.get_monitor(Performance.MEMORY_STATIC));report["static_memory_peak_bytes"]=int(Performance.get_monitor(Performance.MEMORY_STATIC_MAX));report["total_cpu_work_ms"]=float(Time.get_ticks_usec()-start)/1000.0
	report["memory_notes"]="Mesh buffer estimate counts CPU vertices/normals/UVs/colors/indices. Packed CPU submission buffers and MultiMesh resource cached buffers are measured separately from direct RenderingServer readback (unavailable in headless). Godot allocator monitors and external guarded-process RSS are separate measurements. No GPU memory claim."
	scene.queue_free();await process_frame
	finish()
