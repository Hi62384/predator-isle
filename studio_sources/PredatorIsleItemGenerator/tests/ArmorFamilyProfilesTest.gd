extends SceneTree
const A=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/ArmorSetGenerator.gd")
var failures:Array=[]
func _initialize():
	var profiles:Dictionary={"armor_cloth":{"light_cloth":"heavy_fabric"},"armor_padded":{"quilted":"heavy_fabric","heavy_padded":"heavy_fabric"},"armor_cold_weather":{"insulated":"wool","cold_weather":"wool"},"armor_leather":{"hunter":"leather","reinforced":"leather","layered":"leather","long_coat":"leather"},"armor_bone_chitin":{"bone":"bone","insect_shell":"chitin","mixed_scavenger":"chitin","alien_shell":"chitin"},"armor_metal_plated":{"wood":"hardwood","stone":"stone","bronze":"bronze","iron":"iron","steel":"steel","titanium":"titanium_alloy","heavy_segmented":"steel"},"armor_light_manufactured":{"tactical":"composite"},"armor_heavy_manufactured":{"heavy":"composite"},"armor_cave":{"cave":"heavy_fabric"},"armor_diving":{"diving":"rubber"},"armor_chemical":{"chemical_biological":"rubber"},"armor_radiation":{"radiation":"heavy_fabric"},"armor_alien_contamination":{"alien_contamination":"rubber"}}
	var records:Array=[]
	for backend in profiles:
		for profile in profiles[backend]:
			var cfg:Dictionary={"blueprint_id":backend,"profile_id":profile,"seed":731,"condition":.9,"quality":.8,"lod":1,"parameters":{},"materials":{"shell":profiles[backend][profile],"underlayer":"cotton","trim":"leather","gloves":"heavy_fabric","boots":"rubber","head":profiles[backend][profile],"padding":"wool"},"attachments":{"belt_pouches":true},"optional_components":{"reinforced_joints":true,"neck_guard":true}}
			var n:Node3D=A.generate({"id":backend},cfg)
			if n==null:failures.append(profile+": missing full set");continue
			for part in ["TorsoAssembly","LeftShoulder","RightShoulder","LeftHip","RightHip","HeadAssembly"]:
				if not n.has_node(part):failures.append(profile+": missing "+part)
			var coverage:Node3D=n.get_node_or_null("CoveragePreview")
			if coverage==null or coverage.visible or not coverage.get_meta("preview_only",false):failures.append(profile+": invalid real coverage preview")
			var mismatch:int=_normal_mismatches(n)
			if mismatch:failures.append(profile+": face-normal disagreement "+str(mismatch))
			var positions:Array=[]
			for pose in [0,1,2]:
				A.set_preview_pose(n,pose)
				for mesh:MeshInstance3D in coverage.get_children():
					if not mesh.transform.is_finite():failures.append(profile+": invalid coverage transform")
			if profile=="wood" and not _source_has(n,"WoodenSplintPlate"):failures.append("wood must have splints")
			if profile=="stone" and not _source_has(n,"StoneSlabPlate"):failures.append("stone must have slabs")
			if profile=="layered" and not _source_has(n,"LayeredLeatherOverlap"):failures.append("missing layered leather")
			if profile=="long_coat" and not _source_has(n,"SplitLeatherCoatSkirt"):failures.append("missing coat skirt")
			records.append({"backend":backend,"profile":profile,"coverage_surfaces":coverage.get_child_count(),"complete_set":true});n.free()
	var cfg:Dictionary={"blueprint_id":"armor_padded","profile_id":"quilted","seed":731,"parameters":{},"materials":{},"attachments":{},"optional_components":{"quilting":false,"hood":false,"padding":false}}
	var n:Node3D=A.generate({"id":"armor_padded"},cfg)
	if _source_has(n,"QuiltChannel") or _source_has(n,"TailoredHood") or _source_has(n,"PaddingLiningHem"):failures.append("disabled component remains")
	if not _source_has(n,"TailoredCloseCap"):failures.append("head covering lost when hood disabled")
	n.free()
	var f:=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/armor_family_profiles.json",FileAccess.WRITE);f.store_string(JSON.stringify({"cases":records,"failures":failures,"native_visual_review":"pending"},"  "));f.close();print("ARMOR PROFILES ",records.size()," failures=",failures);quit(0 if failures.is_empty() else 1)
func _source_has(n:Node,token:String)->bool:
	for node in n.find_children("*","MeshInstance3D",true,false):
		if token in str(node.name):return true
		for source in node.get_meta("batch_source_names",[]):
			if token in str(source):return true
	return false

func _normal_mismatches(root:Node3D)->int:
	var bad:=0
	for mesh:MeshInstance3D in root.find_children("*","MeshInstance3D",true,false):
		var node:Node=mesh;var preview:=false
		while node!=root:
			if node.get_meta("preview_only",false):preview=true
			node=node.get_parent()
		if preview:continue
		for surface in mesh.mesh.get_surface_count():
			var arrays:Array=mesh.mesh.surface_get_arrays(surface);var v:PackedVector3Array=arrays[Mesh.ARRAY_VERTEX];var normals:PackedVector3Array=arrays[Mesh.ARRAY_NORMAL];var ix:PackedInt32Array=arrays[Mesh.ARRAY_INDEX]
			if ix.is_empty():
				for i in v.size():ix.append(i)
			for i in range(0,ix.size(),3):
				var a:int=ix[i];var b:int=ix[i+1];var c:int=ix[i+2];var cross:Vector3=(v[b]-v[a]).cross(v[c]-v[a])
				if cross.length_squared()>1e-16 and cross.normalized().dot((normals[a]+normals[b]+normals[c]).normalized())>.15:bad+=1
	return bad
