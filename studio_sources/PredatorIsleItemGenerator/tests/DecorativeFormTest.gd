extends SceneTree
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd")
var failures:Array[String]=[]
func _init()->void:call_deferred("run")
func digest(root:Node)->String:
	var h:=HashingContext.new();h.start(HashingContext.HASH_SHA256)
	for n in root.find_children("*","MeshInstance3D",true,false):
		for s in n.mesh.get_surface_count():h.update(var_to_bytes(n.mesh.surface_get_arrays(s)))
	return h.finish().hex_encode()
func run()->void:
	for item in [["axe","felling"],["backpack_bag","satchel"],["storage_container","basket"],["water_container","jug"],["cooking_vessel","pot"],["bedroll","sleeping_mat"]]:
		var cfg:=R.default_config(item[0],item[1]);cfg.quality=1.0
		var profile:=R.get_profile(item[0],item[1])
		var forms:Array=profile.get("decorative_forms",[])
		if forms.size()<3:failures.append(str(item)+" missing presets");continue
		var original:=G.generate(cfg)
		if original.root==null:failures.append(str(item)+" missing original");continue
		var hash:=digest(original.root)
		for form in forms.slice(1):
			# The editor can insert StringName dictionary keys through dot syntax.
			# Both this representation and a JSON round trip must be accepted.
			cfg.appearance={&"form":form}
			var validation:=G.validate(cfg)
			if not validation.valid:failures.append(str(item)+" "+str(form)+" validation: "+str(validation.errors));continue
			var decoded:Variant=JSON.parse_string(JSON.stringify(cfg))
			if not decoded is Dictionary or not G.validate(decoded).valid:failures.append(str(item)+" JSON round-trip validation");continue
			var result:=G.generate(cfg)
			if result.root==null:failures.append(str(item)+" "+str(form)+" generation: "+str(result.validation));continue
			var metadata:Dictionary=result.root.get_meta("decorative_form",{})
			if not metadata.get("applied",false) or float(metadata.get("max_displacement_m",0))<.0001:failures.append(str(item)+" "+str(form)+" no geometry change")
			if digest(result.root)==hash:failures.append(str(item)+" identical mesh "+str(form))
			if result.stats!=original.stats:failures.append(str(item)+" decorative form altered nominal stats")
			if float(metadata.get("minimum_jacobian",0))<=.50:failures.append(str(item)+" invalid local deformation")
			result.root.free();G.clear_cache()
		cfg.appearance={1:"classic"}
		if G.validate(cfg).valid:failures.append(str(item)+" accepted non-text key")
		cfg.appearance={&"form":"invalid_test_value"}
		if G.validate(cfg).valid:failures.append(str(item)+" accepted unknown style")
		original.root.free();await process_frame
	print("DECORATIVE_FORM ",failures)
	quit(0 if failures.is_empty() else 1)
