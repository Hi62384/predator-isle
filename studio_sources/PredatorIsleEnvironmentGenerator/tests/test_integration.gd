extends SceneTree
const Integration = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/integration/TerrainPropIntegration.gd")
const ResourceData = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/integration/ResourceState.gd")
const Instancing = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/performance/PropInstancing.gd")
const Geology = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/biomes/GeologicalDistribution.gd")
var failures: Array = []
var checks: int = 0

func _initialize() -> void:
	call_deferred("run")
	create_timer(20.0).timeout.connect(func() -> void:
		push_error("Integration test watchdog: an unexpected script failure prevented orderly completion")
		quit(2))

func expect(condition: bool, message: String) -> void:
	checks += 1
	if not condition:
		failures.append(message)

func fingerprint(plan: Array) -> Array:
	var items: Array = []
	for item: Dictionary in plan:
		items.append([item.world_persistence_id,item.generation_seed,str(item.transform)])
	return items

func run() -> void:
	var start: int = Time.get_ticks_msec()
	var api: RefCounted = Integration.new()
	expect(api.definitions.size() >= 695,"Full catalog is loaded")
	var curated_data=JSON.parse_string(FileAccess.get_file_as_string("res://studio_sources/PredatorIsleEnvironmentGenerator/definitions/curated_catalog.json"))
	var retained_ids:Dictionary={}
	for base in curated_data.base_ids:
		for member in curated_data.variants.get(base,[base]):retained_ids[member]=true
	expect(api.curated_eligibility.size()==retained_ids.size() and not retained_ids.is_empty(),"Default terrain selection uses every currently retained grouped ID")
	var no_ore: Array = api.select_eligible({"biome_weights":{"mountain_range":1.0},"geological_region":{}})
	for item: Dictionary in no_ore:
		expect(not item.definition.geology_tags.any(func(tag: Variant) -> bool: return String(tag).begins_with("resource:")),"Ores must not be inferred from environmental biome")
	var copper: Array = api.select_eligible({"biome_weights":{"mountain_range":1.0},"geological_region":{"resource_weights":{"copper":.7},"host_rocks":["granite"]}})
	var copper_found: bool = false
	for item: Dictionary in copper:
		if item.definition.prop_id == "ore_copper":
			copper_found = true
		if item.definition.generator_family == "ore":
			expect(item.definition.resource_definition.resource_type == "copper","Copper region must not uniformly unlock every ore")
	expect(copper_found,"Explicit copper region enables copper")
	var jungle: Array = api.select_eligible({"biome_weights":{"jungle":1.0}})
	for item: Dictionary in jungle:
		expect(item.definition.prop_id != "tree_snow_covered_conifer","Jungle excludes snow conifers")
		expect(api.curated_eligibility.has(str(item.definition.prop_id)),"Default terrain selection excludes retired and hidden legacy IDs")
	var cave: Array = api.select_eligible({"underground":true,"cave_biome":"Fungal","humidity":.8})
	expect(not cave.is_empty(),"Cave-biome fallback resolves")
	for item: Dictionary in cave:
		expect(item.definition.biome_tags.has("cave_fungal"),"Cave choices belong to cave biome")
		expect(api.curated_eligibility.has(str(item.definition.prop_id)),"Cave selection obeys curated gate too")
	var legacy: Array = api.select_eligible({"biome_weights":{"forest":1.0},"include_legacy_catalog":true})
	expect(legacy.any(func(item):return not api.curated_eligibility.has(str(item.definition.prop_id))),"Explicit legacy opt-in remains available")
	var geological: RefCounted = Geology.new()
	expect(geological.weight_for_definition(api.by_id.ore_gold,{"resource_weights":{"copper":1}}) == 0.0,"Wrong geological resource is excluded")
	expect(geological.weight_for_definition(api.by_id.ore_gold,{"resource_weights":{"gold":.05}}) == .05,"Geological rarity weight preserved")
	var d: Dictionary = api.by_id.rock_small_boulders.duplicate(true)
	d["biome_tags"] = ["surface_forest"]
	d["allowed_scale_range"] = [1.0,1.0]
	d.placement_rules.minimum_spacing = 1.2
	d.placement_rules.slope_degrees = [0,30]
	d.placement_rules.temperature = [0,40]
	d.placement_rules.humidity = [.2,.9]
	d.placement_rules.elevation = [-10,100]
	d.placement_rules.water_depth = [-10000,.15]
	d.placement_rules.density_weight = 1.0
	var small: RefCounted = Integration.new([d])
	expect(not small.uses_default_catalog,"Caller-supplied catalogs are not implicitly pruned")
	var context: Dictionary = {"world_seed":321,"biome_weights":{"forest":1.0},"temperature":20,"humidity":.6,"density":1.0,"chunk_size":[16,16,16]}
	var samples: Array = []
	for x: int in range(-4,37,2):
		for z: int in range(-4,21,2):
			samples.append({"position":Vector3(x,0,z),"normal":Vector3.UP})
	var a: Array = small.plan_chunk(context,samples)
	var reversed: Array = samples.duplicate(true)
	reversed.reverse()
	var b: Array = small.plan_chunk(context,reversed)
	expect(not a.is_empty(),"Deterministic scatter generates placements")
	expect(fingerprint(a)==fingerprint(b),"Sample input ordering cannot alter placement")
	var missing_results: Array = small.instantiate_plan(a.slice(0,1),func(_record: Dictionary) -> Dictionary: return {"error":"Missing fixture asset"})
	expect(not missing_results.is_empty() and not missing_results[0].ok and missing_results[0].error=="Missing fixture asset","Resolver error cannot masquerade as successful renderable")
	var c0: Dictionary = context.duplicate(true)
	c0["chunk_coordinate"] = [0,0,0]
	var c1: Dictionary = context.duplicate(true)
	c1["chunk_coordinate"] = [1,0,0]
	var joined: Array = small.plan_chunk(c0,samples) + small.plan_chunk(c1,samples)
	joined.sort_custom(func(left: Dictionary,right: Dictionary) -> bool:return String(left.world_persistence_id)<String(right.world_persistence_id))
	var wanted: Array = []
	for p: Dictionary in a:
		if p.position.x >= 0 and p.position.x < 32 and p.position.z >= 0 and p.position.z < 16:
			wanted.append(p)
	expect(fingerprint(joined)==fingerprint(wanted),"Chunk borders/halo match global deterministic plan")
	expect(not Integration.owned_by_chunk(Vector3(16,0,0),c0),"Half-open ownership excludes right border")
	expect(Integration.owned_by_chunk(Vector3(16,0,0),c1),"Half-open ownership includes neighbor left border")
	var local_biome: Array = small.plan_chunk({"world_seed":321},[{"position":Vector3.ZERO,"biome_weights":{"forest":1.0}}])
	expect(local_biome.size()==1,"Sample biome works even when chunk has no global eligible props")
	var local_excluded: Array = small.plan_chunk(context,[{"position":Vector3.ZERO,"biome_weights":{"desert":1.0}}])
	expect(local_excluded.is_empty(),"Sample biome overrides chunk biome")
	var zero_density: Dictionary = context.duplicate(true)
	zero_density["placement_density_context"] = {"density_multiplier":0.0}
	expect(small.plan_chunk(zero_density,samples).is_empty(),"Density context can suppress all placements")
	expect(not small.placement_allowed(d,{"slope":60}),"Slope limit enforced")
	expect(not small.placement_allowed(d,{"water_depth":2}),"Water-depth limit enforced")
	expect(not small.placement_allowed(d,{"temperature":-30}),"Temperature limit enforced")
	expect(not small.placement_allowed(d,{"humidity":.05}),"Humidity limit enforced")
	expect(not small.placement_allowed(d,{"position":Vector3(0,200,0)}),"Elevation limit enforced")
	expect(not small.placement_allowed(d,{"position":Vector3.ZERO,"exclusion_zones":[{"center":[0,0,0],"radius":3}]}),"Exclusion spheres enforced")
	expect(not small.placement_allowed(d,{"position":Vector3.ZERO,"exclusion_zones":[{"min":[-1,-1,-1],"max":[1,1,1]}]}),"Exclusion boxes enforced")
	var attached: Dictionary = d.duplicate(true)
	attached.placement_rules.attachments = ["ceiling","wall"]
	expect(small.placement_allowed(attached,{"attachment":"ceiling","normal":Vector3.DOWN}),"Ceiling attachment accepts supplied inward normal")
	var down: Basis = Integration.surface_basis(Vector3.DOWN,.6)
	expect(down.y.dot(Vector3.DOWN)>.999,"Ceiling transform is aligned to normal")
	var wall: Basis = Integration.surface_basis(Vector3.RIGHT,1.2)
	expect(wall.y.dot(Vector3.RIGHT)>.999,"Wall transform is aligned to normal")
	var shelf_basis: Basis = Integration.wall_upright_basis(Vector3.RIGHT)
	expect(shelf_basis.x.dot(Vector3.RIGHT)>.999 and shelf_basis.y.dot(Vector3.UP)>.999,"Shelf fungus attaches outward while remaining upright")
	var state: Dictionary = ResourceData.create(d,123,"world:unit_test")
	expect(not ResourceData.apply_harvest(state,1,"picking",99).ok,"Wrong interaction method rejected")
	expect(not ResourceData.apply_harvest(state,1,"mining",0).ok,"Weak tool rejected")
	var part: Dictionary = ResourceData.apply_harvest(state,10,"mining",99,5)
	expect(part.ok and part.yield_amount==10,"Harvest yields resources")
	expect(part.state.damage_state_index==1 and part.visual_damage>0,"Prepared visual damage metadata transitions")
	expect(state.remaining_resources != part.state.remaining_resources,"Harvest does not mutate caller's prior snapshot")
	var depleted: Dictionary = ResourceData.apply_harvest(part.state,10000,"mining",99,10)
	expect(depleted.state.remaining_resources==0 and depleted.state.persistent_removal,"Resources clamp and deplete persistently")
	expect(not ResourceData.apply_harvest(depleted.state,1,"mining",99).ok,"Depleted object cannot yield twice")
	var restored: Dictionary = ResourceData.restore(ResourceData.serialize(depleted.state))
	expect(restored.world_persistence_id=="world:unit_test" and restored.remaining_resources==0,"Resource save/restore roundtrip")
	var renewable: Dictionary = ResourceData.create(api.by_id.plant_berry_bush,7,"berry")
	var picked: Dictionary = ResourceData.apply_harvest(renewable,999,"picking",99,0)
	var regenerated: Dictionary = ResourceData.regenerate(picked.state,90000,5000)
	expect(regenerated.remaining_resources>0 and not regenerated.persistent_removal,"Explicit renewable resource restores after delay")
	# Minimal fixture mesh tests instancing mechanics, not procedural geometry quality.
	var surface: SurfaceTool = SurfaceTool.new()
	surface.begin(Mesh.PRIMITIVE_TRIANGLES)
	surface.add_vertex(Vector3(0,0,0));surface.add_vertex(Vector3(1,0,0));surface.add_vertex(Vector3(0,1,0))
	surface.generate_normals()
	var mesh: ArrayMesh = surface.commit()
	var scene: Node3D = Node3D.new()
	root.add_child(scene)
	var scatter: RefCounted = Instancing.new()
	if a.is_empty():
		scene.queue_free()
		write_report(start)
		return
	var p0: Dictionary = a[0].duplicate(true)
	var p1: Dictionary = a[0].duplicate(true)
	p0.world_persistence_id="fixture:0";p0.transform=Transform3D(Basis.IDENTITY,Vector3.ZERO)
	p1.world_persistence_id="fixture:1";p1.transform=Transform3D(Basis.IDENTITY,Vector3(40,0,0))
	var medium_mesh: ArrayMesh = mesh.duplicate()
	var low_mesh: ArrayMesh = mesh.duplicate()
	var meshes: Dictionary = {p0.mesh_cache_key:{"mesh":mesh,"lod_meshes":{0:low_mesh,1:medium_mesh,2:mesh}}}
	var stats: Dictionary = scatter.build_batches(scene,[p0,p1],meshes,32)
	expect(stats.batch_count==2 and stats.instance_count==2,"MultiMeshes split by spatial region")
	for id: String in ["fixture:0","fixture:1"]:
		expect(scatter.submitted_transform(id).is_equal_approx(scatter.records[id].local_transform),"Packed CPU submitted buffer preserves exact instance transform")
	var first_batch: Dictionary = scatter.batches[scatter.records["fixture:0"].batch_key]
	var high_lod: Dictionary = scatter.update_lod(Vector3(0,1,0))
	expect(first_batch.node.multimesh.mesh==mesh,"Near camera uses actual high-detail MultiMesh.mesh")
	scatter.update_lod(Vector3(0,1,50))
	expect(first_batch.node.multimesh.mesh==medium_mesh,"Mid camera swaps actual MultiMesh.mesh to cached medium")
	scatter.update_lod(Vector3(0,1,100))
	expect(first_batch.node.multimesh.mesh==low_mesh,"Distant camera swaps actual MultiMesh.mesh to cached low")
	var far_lod: Dictionary = scatter.update_lod(Vector3(0,1,1000))
	expect(not first_batch.node.visible and first_batch.node.multimesh.visible_instance_count==0,"Distant clutter changes visibility and actual visible_instance_count to zero")
	var restored_lod: Dictionary = scatter.update_lod(Vector3(0,1,0))
	expect(first_batch.node.visible and first_batch.node.multimesh.visible_instance_count==1 and first_batch.node.multimesh.mesh==mesh,"Approaching restores rendered instance count and high mesh")
	expect(high_lod.geometry_generated==0 and far_lod.geometry_generated==0 and restored_lod.geometry_generated==0,"Runtime LOD never generates geometry")
	var interactive: Node3D = scatter.promote("fixture:0",scene)
	expect(interactive != null and interactive.has_node("InteractionCollision"),"Promotion creates collision and interaction state")
	expect(scatter.submitted_transform("fixture:0").basis.determinant()==0.0,"Promotion hides original instance in authoritative packed buffer")
	expect(scatter.promote("fixture:0",scene)==interactive,"Repeated promotion does not duplicate nodes")
	var harvested: Dictionary = scatter.harvest("fixture:0",9999,"mining",99)
	expect(harvested.ok and scatter.promoted.is_empty(),"Depletion removes promoted render and keeps instance hidden")
	var second: RefCounted = Instancing.new()
	expect(second.import_persistence(scatter.export_persistence()),"Placement persistence roundtrip")
	expect(second.persistent_states["fixture:0"].remaining_resources==0,"Removed instance remains depleted after restore")
	var last_good_persistence: String = second.export_persistence()
	for invalid: Variant in [[],{},"1",null,true]:
		expect(not second.import_persistence(JSON.stringify({"version":invalid,"states":{}})),"Malformed persistence version type rejected")
		expect(second.export_persistence()==last_good_persistence,"Malformed import preserves last-good state")
	for invalid: Variant in [[],{},"100",null,true]:
		var invalid_state: Dictionary = restored.duplicate(true)
		invalid_state.maximum_resources=invalid
		expect(ResourceData.restore(JSON.stringify(invalid_state)).is_empty(),"Malformed resource maximum type rejected")
		invalid_state.world_persistence_id="bad"
		expect(not second.import_persistence(JSON.stringify({"version":1,"states":{"bad":invalid_state}})),"Malformed resource entry rejected atomically")
		expect(second.export_persistence()==last_good_persistence,"Invalid state import preserves previous valid entries")
	expect(Instancing.quality_for_distance(d.lod_profile,90)==0,"Low LOD chosen at distance")
	scatter.clear()
	scene.queue_free()
	await process_frame
	write_report(start)

func write_report(start: int) -> void:
	var report: Dictionary = {"ok":failures.is_empty(),"checks":checks,"failures":failures,"milliseconds":Time.get_ticks_msec()-start,"scope":"Catalog load, deterministic biome/geological terrain planning, constraints, resource transitions, region instancing and promotion. No terrain geometry or imported model claim."}
	var file: FileAccess = FileAccess.open("res://studio_sources/PredatorIsleEnvironmentGenerator/tests/integration_validation.json",FileAccess.WRITE)
	if file: file.store_string(JSON.stringify(report,"\t",true,true))
	print(JSON.stringify(report))
	quit(0 if failures.is_empty() else 1)
