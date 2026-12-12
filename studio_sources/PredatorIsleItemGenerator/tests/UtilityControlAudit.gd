extends SceneTree
const Registry=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const Generator=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd")
var issues:Array=[]
var checks=0
var tested=0
func _init()->void:call_deferred("run")
func run()->void:
	for bp in Registry.all():
		if bp.id not in ["pickaxe","mining_hammer","shovel","hoe","sickle","scythe","hand_saw","chisel"]:continue
		var cfg=Registry.default_config(bp.id)
		var base=Generator.generate(cfg)
		if base.root==null:continue
		tested+=1
		var fingerprint=digest(base.root)
		for p in bp.parameters:
			var v=cfg.duplicate(true)
			v.parameters[p.id]=p.min if float(cfg.parameters[p.id])==float(p.max) else p.max
			_test(bp.id,"parameter",p.id,v,fingerprint)
		var material_cfg=cfg.duplicate(true)
		for attachment in bp.attachments:material_cfg.attachments[attachment.id]=true
		var material_base=Generator.generate(material_cfg)
		var material_fingerprint=digest(material_base.root) if material_base.root!=null else fingerprint
		for key in bp.materials:
			if bp.materials[key].size()<2:continue
			var v=material_cfg.duplicate(true);v.materials[key]=bp.materials[key][-1]
			_test(bp.id,"material",key,v,material_fingerprint)
		if material_base.root!=null:material_base.root.free()
		for attachment in bp.attachments:
			var v=cfg.duplicate(true);v.attachments[attachment.id]=not cfg.attachments[attachment.id]
			_test(bp.id,"attachment",attachment.id,v,fingerprint)
		for key in ["condition","quality"]:
			var v=cfg.duplicate(true);v[key]=0.1
			_test(bp.id,"finish",key,v,fingerprint)
		base.root.free()
		print("CONTROL AUDIT ",bp.id)
	var report={"tested_blueprints":tested,"checks":checks,"inert_or_failed_controls":issues,"note":"A control must alter actual geometry or material properties, not only a displayed statistic."}
	var file=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/utility_control_audit.json",FileAccess.WRITE);file.store_string(JSON.stringify(report,"\t"));file.close()
	print("CONTROL AUDIT ",tested," items, ",checks," controls, ",issues.size()," issues")
	quit(0 if issues.is_empty() else 1)
func _test(id:String,kind:String,key:String,cfg:Dictionary,baseline:String)->void:
	checks+=1
	var result=Generator.generate(cfg)
	if result.root==null:issues.append({"id":id,"kind":kind,"control":key,"issue":"generation_failed"});return
	if digest(result.root)==baseline:issues.append({"id":id,"kind":kind,"control":key,"issue":"inert_visual_control"})
	result.root.free()
func digest(node:Node)->String:
	var hash=HashingContext.new();hash.start(HashingContext.HASH_SHA256)
	_walk(node,hash)
	return hash.finish().hex_encode()
func _walk(node:Node,hash:HashingContext)->void:
	if bool(node.get_meta("preview_only",false)):return
	if node is Node3D:hash.update(var_to_bytes(node.transform))
	if node is MeshInstance3D and node.mesh:
		for s in node.mesh.get_surface_count():
			var arrays=node.mesh.surface_get_arrays(s)
			for index in [Mesh.ARRAY_VERTEX,Mesh.ARRAY_NORMAL,Mesh.ARRAY_TEX_UV,Mesh.ARRAY_INDEX]:hash.update(var_to_bytes(arrays[index]))
			var m=node.get_active_material(s)
			if m is StandardMaterial3D:
				for value in [m.albedo_color,m.metallic,m.roughness,m.normal_scale,m.uv1_scale,m.emission,m.emission_energy_multiplier]:hash.update(var_to_bytes(value))
				for texture in [m.albedo_texture,m.normal_texture,m.roughness_texture]:
					if texture!=null:hash.update(str(texture.resource_path).to_utf8_buffer())
	for child in node.get_children():_walk(child,hash)
