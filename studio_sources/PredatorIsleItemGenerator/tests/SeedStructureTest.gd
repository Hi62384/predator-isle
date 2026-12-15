extends SceneTree
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd")
const S=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/SeedStructure.gd")
const C=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ContactValidator.gd")
var failures:Array[String]=[]
var checks:int=0
func _init()->void:call_deferred("run")
func check(value:bool,message:String)->void:
	checks+=1
	if not value:failures.append(message)
func digest(node:Node)->String:
	var h:=HashingContext.new();h.start(HashingContext.HASH_SHA256)
	var pending:Array=[node]
	while not pending.is_empty():
		var n:Node=pending.pop_back()
		pending.append_array(n.get_children())
		if n is Node3D:h.update(var_to_bytes(n.transform))
		if n is MeshInstance3D and n.mesh:
			for si in n.mesh.get_surface_count():h.update(var_to_bytes(n.mesh.surface_get_arrays(si)))
	return h.finish().hex_encode()
func run()->void:
	var records:Array=[]
	var tested:int=0
	# Use registered public profiles; knife/axe/utility builders deliberately
	# own their structural variation instead of being globally warped twice.
	for item in [["spear_staff","staff"],["spear_staff","short_spear"],["backpack_bag","pouch"],["backpack_bag","satchel"],["backpack_bag","small_backpack"],["backpack_bag","expedition"],["backpack_bag","framed_cargo"]]:
		var cfg:=R.default_config(item[0],item[1])
		if cfg.is_empty():check(false,"missing public profile "+str(item));continue
		cfg.quality=.1
		var plan:=G.design_plan(cfg)
		check(not S.family_for(plan.backend_blueprint).is_empty(),"registered seed pass "+str(item))
		var signatures:Dictionary={}
		var displacement:float=0.0
		for seed_value in [1,2,3,731]:
			cfg.seed=seed_value
			var result:=G.generate(cfg)
			if result.root==null:check(false,"generation "+str(item)+" "+str(result.validation));continue
			var root:Node3D=result.root
			var before:=digest(root)
			var meta:=S.apply(root,plan.backend_blueprint,plan.backend)
			check(bool(meta.get("supported",false)),"seed pass "+str(item))
			check(float(meta.get("minimum_jacobian",0.0))>.65,"positive Jacobian "+str(item))
			check(before==digest(root),"idempotence "+str(item))
			check(int(root.get_meta("item_config").seed)==seed_value,"seed saved "+str(item))
			displacement=maxf(displacement,float(meta.get("max_displacement_m",0.0)))
			signatures[before]=true
			# Validate the same actual configuration again without a cached root.
			G.clear_cache()
			var again:=G.generate(cfg)
			check(again.root!=null,"repeat generation "+str(item))
			if again.root:
				check(digest(again.root)==before,"deterministic geometry "+str(item))
				again.root.free()
			root.free()
			G.clear_cache()
		check(signatures.size()>=3,"visible structural variation "+str(item))
		check(displacement>.001,"nonmicroscopic displacement "+str(item))
		tested+=1
		records.append({"family":item[0],"profile":item[1],"unique_meshes":signatures.size(),"maximum_profile_displacement_m":displacement})
		await process_frame
	# Separately-owned public builders must remain excluded from the global pass.
	for item in [["axe","felling"],["blade_weapon","knife"],["pickaxe","long_pickaxe"],["digging_tool","shovel"],["hammer_club","utility_hammer"]]:
		var cfg:=R.default_config(item[0],item[1])
		var plan:=G.design_plan(cfg)
		check(S.family_for(plan.backend_blueprint).is_empty(),"no double deformation "+str(item))
	check(tested==7,"public profile coverage")
	# Newer schema3 families used to bypass the coherent seed pass entirely.
	# Test structural differences and the quality response independently of
	# material noise and of the separate decorative-form selection.
	for item in [["storage_container","basket"],["water_container","jug"],["cooking_vessel","pot"],["bedroll","sleeping_mat"],["shelter","lean_to"],["rope_cordage","braided"]]:
		var cfg:=R.default_config(item[0],item[1])
		cfg.quality=.1;cfg.seed=1
		var a:=G.generate(cfg)
		cfg.seed=2
		var b:=G.generate(cfg)
		check(a.root!=null and b.root!=null,"quality family generation "+str(item))
		if a.root!=null and b.root!=null:
			var ma:Dictionary=a.root.get_meta("seed_structure",{})
			var mb:Dictionary=b.root.get_meta("seed_structure",{})
			check(bool(ma.get("supported",false)) and bool(mb.get("supported",false)),"quality family enabled "+str(item))
			check(digest(a.root)!=digest(b.root),"quality family seed changes geometry "+str(item))
			check(float(ma.get("minimum_jacobian",0.0))>.65 and float(mb.get("minimum_jacobian",0.0))>.65,"quality family positive Jacobian "+str(item))
			check(float(ma.get("max_displacement_m",0.0))>.0001,"quality family visible shape "+str(item))
			var plan:=G.design_plan(cfg)
			var low:Dictionary=S.descriptor(plan.backend_blueprint,plan.backend)
			cfg.quality=.95;plan=G.design_plan(cfg)
			var high:Dictionary=S.descriptor(plan.backend_blueprint,plan.backend)
			check(float(high.get("strength",1.0))<float(low.get("strength",0.0)),"quality family continuous refinement "+str(item))
		for result in [a,b]:
			if result.root:result.root.free()
		G.clear_cache()
		await process_frame
	var file:=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/seed_structure_test.json",FileAccess.WRITE)
	if file:file.store_string(JSON.stringify({"checks":checks,"failures":failures,"records":records,"profile_version":S.PROFILE_VERSION,"scope":"Public profiles with coherent post-pass; dedicated builders are separately tested."},"\t"));file.close()
	print("SEED STRUCTURE ",checks," checks; failures=",failures)
	quit(0 if failures.is_empty() else 1)
