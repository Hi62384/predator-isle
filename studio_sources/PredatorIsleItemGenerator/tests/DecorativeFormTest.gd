extends SceneTree
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd")
const S=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/SeedStructure.gd")
var failures:Array[String]=[]
func _init()->void:call_deferred("run")
func digest(root:Node)->String:
	var h:=HashingContext.new();h.start(HashingContext.HASH_SHA256)
	for n in root.find_children("*","MeshInstance3D",true,false):
		for s in n.mesh.get_surface_count():h.update(var_to_bytes(n.mesh.surface_get_arrays(s)))
	return h.finish().hex_encode()
func mixed_mesh_fixture()->void:
	var root:=Node3D.new()
	var material:=StandardMaterial3D.new()
	var sources:Array=[BoxMesh.new(),CylinderMesh.new(),SphereMesh.new()]
	var box:BoxMesh=sources[0]
	var array:=ArrayMesh.new()
	for i in range(2):
		array.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,box.surface_get_arrays(0))
		array.surface_set_name(i,"original_"+str(i))
		array.surface_set_material(i,material)
	sources.append(array)
	var meshes:Array[MeshInstance3D]=[]
	for i in sources.size():
		var instance:=MeshInstance3D.new()
		instance.name="Part"+str(i);instance.mesh=sources[i]
		instance.position=Vector3(.25*i,0,.10*i)
		instance.set_surface_override_material(0,material)
		root.add_child(instance);meshes.append(instance)
	var source_arrays:Array=[]
	for source in sources:source_arrays.append(var_to_bytes(source.surface_get_arrays(0)))
	var cfg:Dictionary={"public_family_id":"backpack_bag","profile_id":"satchel","visual_form":"rounded"}
	var metadata:=S.apply_decorative(root,{"method":"procedural"},cfg)
	if not metadata.get("applied",false) or int(metadata.get("mesh_nodes",0))!=sources.size():failures.append("Mixed mesh deformation incomplete: "+str(metadata))
	for i in meshes.size():
		var instance:=meshes[i]
		if not instance.mesh is ArrayMesh:failures.append("Primitive was not converted: "+str(i));continue
		if instance.mesh.get_surface_count()!=sources[i].get_surface_count():failures.append("Surface count changed: "+str(i))
		if instance.get_surface_override_material(0)!=material:failures.append("Surface override lost: "+str(i))
		if var_to_bytes(instance.mesh.surface_get_arrays(0))==source_arrays[i]:failures.append("Mesh was not actually deformed: "+str(i))
		if var_to_bytes(sources[i].surface_get_arrays(0))!=source_arrays[i]:failures.append("Shared source mesh mutated: "+str(i))
		if i==3 and instance.mesh.surface_get_name(1)!="original_1":failures.append("ArrayMesh surface name lost")
	root.free()
	# A bad later mesh must not leave the preceding good mesh partly modified.
	root=Node3D.new()
	var good:=MeshInstance3D.new();good.mesh=BoxMesh.new();root.add_child(good)
	var bad:=MeshInstance3D.new();bad.mesh=BoxMesh.new();bad.scale=Vector3(0,1,1);root.add_child(bad)
	var original:Mesh=good.mesh
	var rejected:=S.apply_decorative(root,{"method":"procedural"},cfg)
	if rejected.get("applied",false) or not rejected.has("errors") or good.mesh!=original or root.has_meta("decorative_form"):failures.append("Failed warp was not atomic")
	root.free()

func run()->void:
	mixed_mesh_fixture()
	for item in [["axe","felling"],["backpack_bag","satchel"],["storage_container","basket"],["water_container","jug"],["cooking_vessel","pot"],["bedroll","sleeping_mat"],["shield","round"],["torch","small"]]:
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
			if result.status!="ready" or not result.validation.valid:failures.append(str(item)+" non-ready decorated output")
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
