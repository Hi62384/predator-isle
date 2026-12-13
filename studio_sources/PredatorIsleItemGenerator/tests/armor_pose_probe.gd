extends SceneTree
const Armor=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/ArmorSetGenerator.gd")
func _initialize() -> void:
	var root:Node3D=Armor.generate({"id":"armor_padded"},{"blueprint_id":"armor_padded","parameters":{},"seed":731})
	var out:Dictionary={"passed":true,"cases":[]}
	for side in ["Left","Right"]:
		var path:NodePath=NodePath(side+"Shoulder/"+side+"Elbow/"+side+"Glove")
		Armor.set_preview_pose(root,0)
		var start:Vector3=world(root.get_node(path)).origin
		Armor.set_preview_pose(root,1)
		var moved:Vector3=world(root.get_node(path)).origin
		var actual:bool=moved.z<start.z-.12
		out.passed=out.passed and actual
		out.cases.append({"side":side,"neutral":[start.x,start.y,start.z],"forward":[moved.x,moved.y,moved.z],"passed":actual})
		var arm:Node3D=root.get_node(side+"Shoulder")
		var mannequin:Node3D=root.get_node("PreviewMannequin/"+side+"Shoulder")
		out.passed=out.passed and arm.transform.is_equal_approx(mannequin.transform)
	Armor.set_preview_pose(root,0)
	root.free()
	var f:=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/armor_pose_probe.json",FileAccess.WRITE);f.store_string(JSON.stringify(out,"  "));f.close();print(out);quit(0 if out.passed else 1)
func world(node:Node3D) -> Transform3D:
	var t:Transform3D=node.transform
	var p:Node=node.get_parent()
	while p is Node3D:t=p.transform*t;p=p.get_parent()
	return t
