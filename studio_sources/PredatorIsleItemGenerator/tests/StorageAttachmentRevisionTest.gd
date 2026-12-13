extends SceneTree
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ProfileBackendRegistry.gd")
const H=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/HybridEquipment.gd")
const S=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/SeedStructure.gd")
const C=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ContactValidator.gd")
var failures:Array=[]
var records:Array=[]
func _init()->void:call_deferred("run")
func closed_ribbon(node:MeshInstance3D)->bool:
	var edges:Dictionary={};var direction:Dictionary={}
	for surface in node.mesh.get_surface_count():
		var a:Array=node.mesh.surface_get_arrays(surface);var v:PackedVector3Array=a[Mesh.ARRAY_VERTEX];var indices:PackedInt32Array=a[Mesh.ARRAY_INDEX]
		for i in range(0,indices.size() if not indices.is_empty() else v.size(),3):
			var triangle:Array=[]
			for k in range(3):triangle.append(str(v[indices[i+k] if not indices.is_empty() else i+k].snapped(Vector3.ONE*.000001)))
			for k in range(3):
				var p:String=triangle[k];var q:String=triangle[(k+1)%3];var key:=p+"|"+q if p<q else q+"|"+p
				edges[key]=int(edges.get(key,0))+1;direction[key]=int(direction.get(key,0))+(1 if p<q else -1)
	for key in edges:
		if edges[key]!=2 or direction[key]!=0:return false
	return not edges.is_empty()
func run()->void:
	for id in ["satchel","small_backpack","expedition_backpack","heavy_cargo_pack","medical_bag"]:
		var bp:=R.get_blueprint(id)
		if bp.is_empty():continue
		for material_id in ["leather","woven_rope","heavy_fabric"]:
			for extreme in ["default","min","max"]:
				var cfg:=R.default_config(id);cfg.materials.fittings=material_id;cfg.attachments.extra_pouch=true;cfg.attachments.bedroll_straps=true
				if extreme!="default":
					for param in bp.parameters:cfg.parameters[param.id]=param[extreme]
				var root:=H.generate(bp,cfg)
				S.apply(root,bp,cfg)
				var contacts:=C.validate(root)
				if not contacts.passed:failures.append(id+" "+material_id+" "+extreme+": "+str(contacts.failures))
				if not root.has_node("AttachedSidePouch/AccessoryFlap"):failures.append(id+" pouch flap missing")
				if not root.has_meta("attached_bedroll"):failures.append(id+" bedroll absent")
				var retains:=0
				for child in root.get_children():
					if str(child.name).begins_with("AttachedBedrollStrap") or str(child.name).begins_with("AttachedBedrollCord"):retains+=1
					if str(child.name).begins_with("AttachedBedrollStrap") and not closed_ribbon(child):failures.append(id+" ribbon winding/topology")
				if retains<2:failures.append(id+" retention missing")
				var canonical:=false
				for socket in root.get_meta("sockets",[]):
					if socket.id=="extra_pouch":canonical=true
				if not canonical:failures.append(id+" canonical socket missing")
				records.append({"id":id,"material":material_id,"parameters":extreme,"contacts":contacts.checked,"retention_parts":retains})
				root.free()
	var f:=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/storage_attachment_revision.json",FileAccess.WRITE);f.store_string(JSON.stringify({"records":records,"failures":failures},"\t"))
	print("STORAGE ATTACHMENTS ",records.size()," cases; failures=",failures)
	quit(0 if failures.is_empty() else 1)
