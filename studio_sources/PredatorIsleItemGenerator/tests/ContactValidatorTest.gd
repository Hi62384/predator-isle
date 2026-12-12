extends SceneTree
const Contact=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ContactValidator.gd")
func _init()->void:
	var root:=Node3D.new()
	var mesh:=MeshInstance3D.new();mesh.name="Target";mesh.mesh=BoxMesh.new();root.add_child(mesh)
	mesh.position=Vector3(2,0,0);mesh.scale=Vector3(2,1,1)
	root.set_meta("intended_contacts",[{"id":"touch","point":[3,0,0],"target_path":"Target","max_gap_m":.001}])
	var touching=Contact.validate(root)
	root.set_meta("intended_contacts",[{"id":"floating","point":[3.1,0,0],"target_path":"Target","max_gap_m":.001}])
	var floating=Contact.validate(root)
	root.free()
	var passed: bool=touching.passed and not floating.passed and floating.checked==1
	print(JSON.stringify({"passed":passed,"touching":touching,"floating":floating}))
	quit(0 if passed else 1)
