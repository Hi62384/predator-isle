extends SceneTree
const S = preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/geometry/TreeSpeciesProfiles.gd")
func _initialize() -> void:
	var failures: Array = []
	var classes: Dictionary = {}
	var examples: Array = []
	var oak := {"display_name":"Oak","generation_parameters":{"species":"oak","height":9.0,"leaf_size":.45}}
	for seed in 100:
		var dna := {"seed":seed,"quality":0,"params":{}}
		var a: Dictionary = S.apply(oak,dna)
		dna.quality = 2
		var b: Dictionary = S.apply(oak,dna)
		if a != b: failures.append("LOD changes profile "+str(seed))
		classes[a.seeded_growth_class] = true
		if seed < 10: examples.append({"seed":seed,"stage":a.seeded_growth_class,"height":a.height,"radius":a.trunk_radius,"crown":a.canopy_dimensions})
	if classes.size() != 3: failures.append("Missing seeded growth classes")
	var explicit: Dictionary = S.apply(oak,{"seed":5,"params":{"height":4.5,"trunk_radius":.2,"age":.9,"species":"maple","leaf_size":.08}})
	if explicit.height != 4.5 or explicit.trunk_radius != .2 or explicit.leaf_size != .08 or explicit.species_key != "maple" or explicit.seeded_growth_class != "old_large": failures.append("DNA override precedence")
	var maple: Dictionary = S.apply({"display_name":"Maple","generation_parameters":{"species":"maple"}},{"seed":731,"params":{}})
	var same_oak: Dictionary = S.apply(oak,{"seed":731,"params":{}})
	if maple.branching_pattern == same_oak.branching_pattern or maple.leaf_shape == same_oak.leaf_shape or maple.canopy_dimensions == same_oak.canopy_dimensions: failures.append("Species collapse")
	for seed in 10:
		var banana: Dictionary = S.apply({"display_name":"Banana plant","generation_parameters":{"height":9.0,"growth_form":"deciduous"}},{"seed":seed,"params":{}})
		if banana.height != 3.4 or banana.growth_form != "banana_clump" or banana.seeded_growth_class != "herb_clump": failures.append("Banana inherits woody profile")
	var banana_override: Dictionary = S.apply({"display_name":"Banana plant"},{"seed":5,"params":{"height":4.8}})
	if banana_override.height != 4.8: failures.append("Banana explicit height ignored")
	var f := FileAccess.open("res://studio_sources/PredatorIsleEnvironmentGenerator/reports/tree_repair_096/species_profile_tests.json",FileAccess.WRITE)
	f.store_string(JSON.stringify({"passed":failures.is_empty(),"failures":failures,"classes":classes,"examples":examples,"note":"Pure profile logic, not rendered asset acceptance."},"\t"))
	print("SPECIES_PROFILE_TESTS ",JSON.stringify(failures))
	quit(0 if failures.is_empty() else 1)
