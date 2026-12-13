extends SceneTree
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ProfileBackendRegistry.gd")
const A=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/ArmorSetGenerator.gd")
const C=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ContactValidator.gd")
var failures:Array=[]
var cases:Array=[]
func _initialize():
	for bp in R.all():
		if bp.family!="armor":continue
		for mode in ["default","min","max"]:
			var cfg:Dictionary=R.default_config(bp.id);cfg["_diagnostic_unbatched"]=true;cfg.attachments.belt_pouches=true
			if mode!="default":
				for p in bp.parameters:
					if p.id in ["body_height","body_width","thickness","coverage"]:cfg.parameters[p.id]=p[mode]
			var root:Node3D=A.generate(bp,cfg);var opened:=0;var bad_normals:=0;var gap_max:=0.0
			for mesh:MeshInstance3D in root.find_children("*","MeshInstance3D",true,false):
				if mode=="default" and not mesh.get_meta("garment_openings",false):
					var mismatches:int=_all_mesh_normals(mesh)
					if mismatches:failures.append(bp.id+" "+str(root.get_path_to(mesh))+": other face-normal mismatch "+str(mismatches))
				if not mesh.get_meta("garment_openings",false):continue
				opened+=1
				var arrays:Array=mesh.mesh.surface_get_arrays(0);var v:PackedVector3Array=arrays[Mesh.ARRAY_VERTEX];var n:PackedVector3Array=arrays[Mesh.ARRAY_NORMAL];var idx:PackedInt32Array=arrays[Mesh.ARRAY_INDEX]
				var edges:Dictionary={}
				for i in range(0,idx.size(),3):
					for edge in range(3):
						var ka:=_key(v[idx[i+edge]]);var kb:=_key(v[idx[i+(edge+1)%3]])
						var key:String=(ka+"|"+kb) if ka<kb else (kb+"|"+ka)
						edges[key]=int(edges.get(key,0))+1
					var a:int=idx[i];var b:int=idx[i+1];var c:int=idx[i+2];var cross:Vector3=(v[b]-v[a]).cross(v[c]-v[a]);var normal:Vector3=(n[a]+n[b]+n[c]).normalized()
					if not v[a].is_finite() or not n[a].is_finite():bad_normals+=1
					if cross.length_squared()>1e-16 and cross.normalized().dot(normal)>.10:bad_normals+=1
				for uses in edges.values():
					if uses!=2:failures.append(bp.id+" "+str(mesh.name)+": nonmanifold shell seam");break
			if opened<12:failures.append(bp.id+": missing actual openings")
			if bad_normals:failures.append(bp.id+" "+mode+": outward normal mismatches "+str(bad_normals))
			var torso:MeshInstance3D=root.get_node("TorsoAssembly/TailoredTorso")
			var arrays:Array=torso.mesh.surface_get_arrays(0);var verts:PackedVector3Array=arrays[Mesh.ARRAY_VERTEX];var idx:PackedInt32Array=arrays[Mesh.ARRAY_INDEX]
			for holder:Node3D in root.find_children("BeltPouchAssembly*","Node3D",true,false):
				var seat:Vector3=holder.position;var gap:=INF
				for i in range(0,idx.size(),3):gap=minf(gap,C._triangle_distance(seat,verts[idx[i]],verts[idx[i+1]],verts[idx[i+2]]))
				gap_max=maxf(gap_max,gap)
				if gap>.008:failures.append(bp.id+" pouch seat gap "+str(gap))
				if holder.find_children("PouchBeltRetentionLoop*","MeshInstance3D",true,false).size()!=2:failures.append("missing pouch loops")
				if holder.find_child("OverlappingPouchFlap",true,false)==null:failures.append("missing pouch flap")
			for pose in [0,1,2]:
				A.set_preview_pose(root,pose)
				var contacts:Array=[]
				for side in ["Left","Right"]:
					_joint_contacts(contacts,root,root.get_node(side+"Shoulder/UpperSleeve"),root.get_node(side+"Shoulder/"+side+"Elbow/FlexibleElbowGusset"))
					_joint_contacts(contacts,root,root.get_node(side+"Hip/TrouserThigh"),root.get_node(side+"Hip/"+side+"Knee/FlexibleKneeGusset"))
				root.set_meta("intended_contacts",contacts)
				var contact_result:Dictionary=C.validate(root)
				if not contact_result.passed:failures.append(bp.id+" "+mode+" pose"+str(pose)+": "+str(contact_result.failures))
				for node:Node3D in root.find_children("*","Node3D",true,false):
					if not node.transform.is_finite():failures.append("invalid pose transform")
			cases.append({"id":bp.id,"mode":mode,"openings":opened,"normal_mismatches":bad_normals,"maximum_pouch_seat_gap":gap_max,"poses":[0,1,2]});root.free()
	var cfg:Dictionary=R.default_config("armor_bone_chitin");cfg["_diagnostic_unbatched"]=true;cfg.materials.shell="bone"
	var bone:Node3D=A.generate(R.get_blueprint("armor_bone_chitin"),cfg)
	if bone.find_children("*CarvedBonePanel*","MeshInstance3D",true,false).size()!=16:failures.append("bone must dispatch to 16 broad panels")
	if not bone.find_children("*ChitinLamella*","MeshInstance3D",true,false).is_empty():failures.append("bone incorrectly uses chitin lamella")
	bone.free()
	var f:=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/armor_construction_revision.json",FileAccess.WRITE);f.store_string(JSON.stringify({"cases":cases,"failures":failures,"visual_gate":"Pending actual native closeups"},"  "));f.close()
	print("ARMOR CONSTRUCTION ",cases.size()," cases; failures=",failures);quit(0 if failures.is_empty() else 1)

func _key(v:Vector3)->String:
	return "%d,%d,%d"%[roundi(v.x*1000000),roundi(v.y*1000000),roundi(v.z*1000000)]

func _joint_contacts(records:Array,root:Node3D,source:Node3D,target:Node3D)->void:
	var transform:Transform3D=source.transform;var parent:Node=source.get_parent()
	while parent!=root and parent is Node3D:transform=parent.transform*transform;parent=parent.get_parent()
	for p in source.get_meta("joint_end_ring",[]):
		var point:Vector3=transform*Vector3(p[0],p[1],p[2])
		records.append({"id":str(root.get_path_to(source)),"target_path":str(root.get_path_to(target)),"point":[point.x,point.y,point.z],"max_gap_m":.015})

func _all_mesh_normals(mesh:MeshInstance3D)->int:
	var bad:=0
	for surface in mesh.mesh.get_surface_count():
		var arrays:Array=mesh.mesh.surface_get_arrays(surface);var v:PackedVector3Array=arrays[Mesh.ARRAY_VERTEX];var n:PackedVector3Array=arrays[Mesh.ARRAY_NORMAL];var ix:PackedInt32Array=arrays[Mesh.ARRAY_INDEX]
		if ix.is_empty():
			for j in v.size():ix.append(j)
		for k in range(0,ix.size(),3):
			var cross:Vector3=(v[ix[k+1]]-v[ix[k]]).cross(v[ix[k+2]]-v[ix[k]])
			if cross.length_squared()>1e-16 and cross.normalized().dot((n[ix[k]]+n[ix[k+1]]+n[ix[k+2]]).normalized())>.15:bad+=1
	return bad
