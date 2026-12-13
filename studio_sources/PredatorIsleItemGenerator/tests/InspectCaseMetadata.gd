extends SceneTree
func _init()->void:
	var scene=load("res://studio_sources/PredatorIsleItemGenerator/assets/crystal/crystal_containment_case.glb").instantiate()
	walk(scene);scene.free();quit()
func walk(n:Node)->void:
	if str(n.name).to_lower().contains("root") or str(n.name).to_lower().contains("lid") or n.get_parent()==null:
		print(n.name," KEYS ",n.get_meta_list())
		for k in n.get_meta_list():print(k," = ",n.get_meta(k))
	for c in n.get_children():walk(c)
