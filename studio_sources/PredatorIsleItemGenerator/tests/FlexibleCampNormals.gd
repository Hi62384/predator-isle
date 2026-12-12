extends SceneTree
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const F=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/FlexibleCampProfiles.gd")
func _init():
	var failures:Array=[];var count:=0
	for id in ["tent","tarp_shelter","bedroll"]:
		var root=Node3D.new();F.generate(root,R.default_config(id),id)
		var name="ContinuousRolledBlanketBody" if id=="bedroll" else "FabricCanopy"
		var n=root.get_node(name);var a=n.mesh.surface_get_arrays(0)
		for i in range(a[Mesh.ARRAY_VERTEX].size()):
			var v:Vector3=a[Mesh.ARRAY_VERTEX][i];var normal:Vector3=a[Mesh.ARRAY_NORMAL][i]
			if id!="bedroll" and v.y>.2 and absf(v.x)>.1 and absf(v.z)<.8:
				count+=1
				if normal.y<0:failures.append(id+" inward roof")
			elif id=="bedroll" and v.z>.2 and absf(v.x)<.4:
				count+=1
				if (v.y>.017 and normal.y<0) or (v.y<.017 and normal.y>0):failures.append(id+" inward shell")
		root.free()
	print({"normal_samples":count,"failures":failures});quit(0 if failures.is_empty() else 1)
