extends SceneTree
const Armor=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/ArmorSetGenerator.gd")
const Registry=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const Contacts=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ContactValidator.gd")
func _initialize()->void:
	var out:Dictionary={"cases":[],"failures":[],"scope":"Actual triangle proximity at four upper garment joint-ring samples and retention strap endpoints, default body in all three inspection poses. Not a cloth collision, watertightness or protective certification."}
	for id in ["armor_cloth","armor_padded","armor_leather","armor_bone_chitin","armor_metal_plated","armor_light_manufactured","armor_heavy_manufactured","armor_cold_weather","armor_chemical","armor_radiation","armor_cave","armor_diving","armor_crystal_field","armor_alien_contamination"]:
		var cfg:Dictionary=Registry.default_config(id);cfg._diagnostic_unbatched=true
		var item:Node3D=Armor.generate({"id":id},cfg)
		for pose in range(3):
			Armor.set_preview_pose(item,pose)
			var records:Array=[]
			for side in ["Left","Right"]:
				add(records,item,item.get_node(side+"Shoulder/UpperSleeve"),item.get_node(side+"Shoulder/"+side+"Elbow/FlexibleElbowGusset"),"joint_end_ring",.015)
				add(records,item,item.get_node(side+"Hip/TrouserThigh"),item.get_node(side+"Hip/"+side+"Knee/FlexibleKneeGusset"),"joint_end_ring",.015)
			for node in item.find_children("*","MeshInstance3D",true,false):
				var label:String=str(node.name)
				if label.begins_with("CarrierShoulderWebbing"):add(records,item,node,item.get_node("TorsoAssembly/TailoredTorso"),"contact_endpoints",.01)
				if label=="HelmetChinStrap":add(records,item,node,item.get_node("HeadAssembly/ProtectiveHelmetShell"),"contact_endpoints",.008)
				if label=="HelmetRetentionWebbing":add(records,item,node,item.get_node("HeadAssembly/HelmetTempleRearProtection"),"contact_endpoints",.008)
				if label=="RespiratorRetentionStrap":
					var fitting:Node=item.get_node("HeadAssembly/Respirator")
					var targets:Array=fitting.find_children("*","MeshInstance3D",true,false)
					add(records,item,node,targets[0],"contact_endpoints",.001)
			item.set_meta("intended_contacts",records)
			var result:Dictionary=Contacts.validate(item);result.id=id;result.pose=pose;out.cases.append(result)
			if not result.passed:out.failures.append({"id":id,"pose":pose,"failures":result.failures})
		item.free()
	var f:=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/armor_contacts.json",FileAccess.WRITE);f.store_string(JSON.stringify(out,"  "));f.close();print("CONTACT FAILURES ",out.failures);quit(0 if out.failures.is_empty() else 1)
func add(records:Array,root:Node3D,source:Node3D,target:Node3D,key:String,tolerance:float)->void:
	var xf:Transform3D=source.transform;var parent:Node=source.get_parent()
	while parent!=root and parent is Node3D:xf=parent.transform*xf;parent=parent.get_parent()
	var i:int=0
	for p in source.get_meta(key,[]):
		var point:Vector3=xf*Vector3(p[0],p[1],p[2]);records.append({"id":str(root.get_path_to(source))+":"+str(i),"target_path":str(root.get_path_to(target)),"point":[point.x,point.y,point.z],"max_gap_m":tolerance});i+=1
