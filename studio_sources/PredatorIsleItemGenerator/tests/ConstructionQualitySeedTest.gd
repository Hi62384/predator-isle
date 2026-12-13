extends SceneTree
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd")
const M=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/MaterialLibrary.gd")
var failures:Array[String]=[]
func _init()->void:call_deferred("run")
func digest(root:Node)->String:
	var h:=HashingContext.new()
	h.start(HashingContext.HASH_SHA256)
	var pending:Array=[root]
	while not pending.is_empty():
		var n:Node=pending.pop_back()
		pending.append_array(n.get_children())
		if n is Node3D:h.update(var_to_bytes(n.transform))
		if n is MeshInstance3D and n.mesh:
			for i in n.mesh.get_surface_count():
				h.update(var_to_bytes(n.mesh.surface_get_arrays(i)))
				var mat=n.get_active_material(i)
				if mat is StandardMaterial3D:
					h.update(var_to_bytes([mat.albedo_color,mat.metallic,mat.roughness,mat.normal_scale]))
					for tex in [mat.albedo_texture,mat.normal_texture,mat.roughness_texture,mat.metallic_texture]:
						if tex:
							var img:Image=tex.get_image()
							if img:h.update(img.get_data())
	return h.finish().hex_encode()
func run()->void:
	var checked_count:int=0;var unavailable:int=0
	for family in R.all():
		var id:String=str(family.id)
		var profile:=R.get_profile(id,str(family.default_profile))
		if not profile.get("available",false):unavailable+=1;continue
		var cfg:=R.default_config(id)
		if cfg.is_empty():failures.append(id+" missing");continue
		cfg.quality=1.0
		cfg.seed=12
		var a:=G.generate(cfg)
		G.clear_cache()
		cfg.seed=973
		var b:=G.generate(cfg)
		if a.root==null or b.root==null:failures.append(id+" generation failed")
		else:
			if digest(a.root)!=digest(b.root):failures.append(id+" perfect-quality seed variation")
			if int(b.root.get_meta("item_config").seed)!=973:failures.append(id+" lost selected seed")
		for result in [a,b]:
			if result.root:result.root.free()
		G.clear_cache()
		checked_count+=1
		await process_frame
	if checked_count<30:failures.append("Incomplete public default coverage")
	if M.make("steel",.4,1,1.0)!=M.make("steel",.4,2,1.0):failures.append("Perfect-quality material cache differs by seed")
	print("Construction quality seed parity: ",checked_count," available defaults; ",unavailable," unavailable; failures=",failures)
	quit(0 if failures.is_empty() else 1)
