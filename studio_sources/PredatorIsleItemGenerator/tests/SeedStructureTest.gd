extends SceneTree
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ProfileBackendRegistry.gd")
const C=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ContactValidator.gd")
const S=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/SeedStructure.gd")
const E=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/ProceduralEquipment.gd")
const H=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/HybridEquipment.gd")
const U=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/UtilityToolProfiles.gd")
var failures:Array=[]
var checks:=0
func _init()->void:call_deferred("run")
func check(value:bool,message:String)->void:
	checks+=1
	if not value:failures.append(message)
func build(bp:Dictionary,cfg:Dictionary)->Node3D:
	if U.supports(bp.id):return U.generate(bp,cfg)
	if E.supports(bp.id):return E.generate(bp,cfg)
	return H.generate(bp,cfg)
func digest(node:Node)->String:
	var h:=HashingContext.new();h.start(HashingContext.HASH_SHA256);hash_nodes(node,h);return h.finish().hex_encode()
func hash_nodes(node:Node,h:HashingContext)->void:
	if node is MeshInstance3D and node.mesh:
		for s in node.mesh.get_surface_count():h.update(var_to_bytes(node.mesh.surface_get_arrays(s)))
	for child in node.get_children():hash_nodes(child,h)
func mesh_checks(node:Node)->void:
	if node is MeshInstance3D and node.mesh:
		for s in node.mesh.get_surface_count():
			var a:Array=node.mesh.surface_get_arrays(s);var v:PackedVector3Array=a[Mesh.ARRAY_VERTEX];var n:PackedVector3Array=a[Mesh.ARRAY_NORMAL]
			for i in v.size():
				if not v[i].is_finite() or not n[i].is_finite() or n[i].length()<.99:failures.append("non-finite/invalid normal "+str(node.name));break
	for child in node.get_children():mesh_checks(child)
func run()->void:
	var records:Array=[]
	for id in ["knife","dagger","machete","sword","pickaxe","shovel","staff","spear","small_backpack","waterskin","holster","hammock","bedroll"]:
		var bp:=R.get_blueprint(id)
		if bp.is_empty():continue
		var baseline:=R.default_config(id);var cfg_hash:=JSON.stringify(baseline)
		var hashes:Array=[];var max_displacement:=0.0
		for seed_value in [1,2,3,731,1984]:
			var cfg:=baseline.duplicate(true);cfg.seed=seed_value
			var a:=build(bp,cfg);var before:=digest(a);var contact_before:=C.validate(a);var metadata:=S.apply(a,bp,cfg)
			var contact_after:=C.validate(a)
			check(not contact_before.passed or contact_after.passed,id+" contact parity "+str(contact_after.failures))
			check(metadata.get("supported",false),id+" support")
			check(float(metadata.get("minimum_jacobian",0))>.65,id+" positive Jacobian")
			check(digest(a)!=before,id+" geometric profile mutation")
			var first:=digest(a);S.apply(a,bp,cfg);check(digest(a)==first,id+" idempotence")
			var b:=build(bp,cfg);S.apply(b,bp,cfg);check(digest(a)==digest(b),id+" deterministic")
			var c:=build(bp,cfg);check(digest(c)==before,id+" cache isolation")
			mesh_checks(a);hashes.append(first);max_displacement=maxf(max_displacement,float(metadata.max_displacement_m))
			a.free();b.free();c.free()
		var unique:Dictionary={};for h in hashes:unique[h]=true
		check(unique.size()>=4,id+" visible seed family choices")
		check(max_displacement>.001,id+" displacement exceeds microscopic noise")
		check(JSON.stringify(baseline)==cfg_hash,id+" saved parameters untouched")
		records.append({"id":id,"seeds":hashes.size(),"unique_meshes":unique.size(),"maximum_profile_displacement_m":max_displacement})
	var extreme_records:Array=[]
	for id in ["knife","staff","pickaxe","small_backpack","holster","bedroll"]:
		var bp:=R.get_blueprint(id)
		if bp.is_empty():continue
		for high in [false,true]:
			var cfg:=R.default_config(id)
			for spec in bp.get("parameters",[]):cfg.parameters[spec.id]=spec.max if high else spec.min
			for material_id in ["hardwood","bamboo","steel","bone","horn"] if cfg.materials.has("handle") else [""]:
				if material_id!="" and not material_id in bp.materials.handle:continue
				if material_id!="":cfg.materials.handle=material_id
				var a:=build(bp,cfg);var meta:=S.apply(a,bp,cfg)
				check(meta.minimum_jacobian>.65,id+" extrema Jacobian "+material_id);mesh_checks(a)
				extreme_records.append({"id":id,"maximum_parameters":high,"handle":material_id,"jacobian":meta.minimum_jacobian})
				a.free()
	# Accessory switches must not reshape an otherwise identical main mesh.
	var staff_bp:=R.get_blueprint("pickaxe");var staff_cfg:=R.default_config("pickaxe")
	var staff_a:=build(staff_bp,staff_cfg);S.apply(staff_a,staff_bp,staff_cfg)
	staff_cfg.attachments.lanyard=true;staff_cfg.attachments.grip_wrap=true
	var staff_b:=build(staff_bp,staff_cfg);S.apply(staff_b,staff_bp,staff_cfg)
	check(digest(staff_a.get_node("Handle"))==digest(staff_b.get_node("Handle")),"accessory-independent main profile")
	staff_a.free();staff_b.free()
	for id in ["axe","hatchet","club","improvised_melee_weapon","glock_17","armor_cloth"]:check(S.family_for(R.get_blueprint(id)).is_empty(),id+" independently authored excluded")
	var exports:Array=[]
	for id in ["knife","spear","expedition_backpack"]:
		var bp:=R.get_blueprint(id);var cfg:=R.default_config(id);cfg.seed=2
		var a:=build(bp,cfg);S.apply(a,bp,cfg)
		var doc:=GLTFDocument.new();var state:=GLTFState.new()
		var appended:=doc.append_from_scene(a,state)
		check(appended==OK,id+" seeded export append")
		var path:String="res://studio_sources/PredatorIsleItemGenerator/reports/revision/seed_"+id+".glb"
		check(doc.write_to_filesystem(state,path)==OK,id+" seeded actual GLB write")
		var reload_doc:=GLTFDocument.new();var reload_state:=GLTFState.new()
		check(reload_doc.append_from_file(path,reload_state)==OK,id+" seeded GLB parse")
		var reloaded:=reload_doc.generate_scene(reload_state)
		check(reloaded!=null,id+" seeded export reload")
		if reloaded:mesh_checks(reloaded);reloaded.free()
		exports.append(path);a.free()
	var f:=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/seed_structure_test.json",FileAccess.WRITE)
	f.store_string(JSON.stringify({"checks":checks,"failures":failures,"records":records,"extreme_records":extreme_records,"exported_glbs":exports,"profile_version":S.PROFILE_VERSION,"scope":"Curated procedural profiles only; fixed/armor/firearms/bespoke axes and clubs excluded."},"\t"))
	print("SEED STRUCTURE ",checks," checks; failures=",failures)
	quit(0 if failures.is_empty() else 1)
