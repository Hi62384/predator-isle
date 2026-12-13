extends SceneTree
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd")
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ProfileBackendRegistry.gd")
const IO=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemIO.gd")
func _init()->void:call_deferred("run")
func run()->void:
	DirAccess.make_dir_recursive_absolute("res://studio_sources/PredatorIsleItemGenerator/reports/axe_revision_exports")
	var variants=[["wood_metal_rope","hardwood","steel","woven_rope",731,.031],["bamboo_metal_leather","bamboo","steel","leather",731,.031],["horn_stone_rope","horn","stone","woven_rope",731,.055],["wood_stone_steel","hardwood","stone","steel",731,.031],["wood_metal_seed2","hardwood","steel","woven_rope",2,.031],["wood_metal_seed3","hardwood","steel","woven_rope",3,.031]]
	for v in variants:
		var c:Dictionary=R.default_config("axe");c.materials={"handle":v[1],"head":v[2],"fittings":v[3]};c.seed=v[4];c.parameters.thickness=v[5]
		var result=G.generate(c);print(v[0]," ",result.status)
		if result.root:print(IO.export_item(result,"res://studio_sources/PredatorIsleItemGenerator/reports/axe_revision_exports/"+v[0]+".glb"));result.root.free()
	quit()
