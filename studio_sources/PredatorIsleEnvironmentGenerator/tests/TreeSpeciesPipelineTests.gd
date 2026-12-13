extends SceneTree
## Tests the production dispatch boundary, not only the isolated profile helper.
const Core=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/core/PropGenerator.gd")
const Profiles=preload("res://studio_sources/PredatorIsleEnvironmentGenerator/scripts/geometry/TreeSpeciesProfiles.gd")
var failures:Array=[]
func _initialize() -> void:
	var core:=Core.new();core.prepare();var rows:Array=[];var heights:Dictionary={}
	var definition:Dictionary=core.definitions_by_id["tree_oak"]
	for seed in [0,5,6]:
		var dna:Dictionary={"seed":seed,"quality":1,"size":1.0,"variation":.55,"detail":.65,"params":{}}
		var expected:Dictionary=Profiles.apply(definition,dna)
		var payload:Dictionary=core.generate(definition,dna)
		var metadata:Dictionary=payload.get("metadata",{})
		if metadata.get("seeded_growth_class")!=expected.seeded_growth_class: failures.append("Core overwrote untouched seed profile "+str(seed)+": "+str(metadata.get("seeded_growth_class")))
		if metadata.get("effective_leaf_shape") != "leaf_oak" or not is_equal_approx(float(metadata.get("effective_leaf_size_m",0)),.11): failures.append("Core leaked legacy oak leaf defaults "+str(seed))
		var kinds: Dictionary = metadata.get("components_before_compaction",{})
		if int(kinds.get("leaf_oak",0))+int(kinds.get("leaf_oak_spray",0))<=0 or int(kinds.get("leaf_lobed",0))>0: failures.append("Actual oak component IDs use legacy geometry "+str(seed))
		if not dna.params.is_empty(): failures.append("Core mutated caller explicit overrides")
		var low:=INF;var high:=-INF
		for part in payload.get("parts",[]):
			for vertex in part.vertices:low=minf(low,vertex.y);high=maxf(high,vertex.y)
		var height:float=high-low
		heights[expected.seeded_growth_class]=height
		rows.append({"seed":seed,"expected_class":expected.seeded_growth_class,"actual_class":metadata.get("seeded_growth_class"),"height":height,"metadata":metadata})
	if float(heights.get("old_large",0))<=float(heights.get("young",INF))*1.5:failures.append("Actual production young/large oak bounds do not meaningfully differ")
	var explicit: Dictionary = core.generate(definition,{"seed":5,"quality":1,"params":{"age":.95,"leaf_size":.08,"leaf_shape":"leaf_maple","terminal_sprays":false}})
	var explicit_meta: Dictionary = explicit.get("metadata",{})
	if explicit_meta.get("seeded_growth_class") != "old_large" or explicit_meta.get("effective_leaf_shape") != "leaf_maple" or not is_equal_approx(float(explicit_meta.get("effective_leaf_size_m",0)),.08): failures.append("Production route ignored explicit age/leaf overrides")
	if int(explicit_meta.get("components_before_compaction",{}).get("leaf_maple",0))<=0: failures.append("Explicit blade shape not reflected in geometry")
	var matched_leaf_atlas := false
	for part in explicit.get("parts",[]):
		if "maple_leaf" in str(part.get("material",{}).get("albedo_texture_path","")): matched_leaf_atlas=true
	for component in explicit.get("components",[]):
		if "maple_leaf" in str(component.get("material",{}).get("albedo_texture_path","")): matched_leaf_atlas=true
	if not matched_leaf_atlas: failures.append("Explicit maple blade received wrong species atlas")
	var banana: Dictionary = core.generate(core.definitions_by_id["tree_banana_plant"],{"seed":731,"quality":1,"params":{}})
	if banana.get("metadata",{}).get("growth_form") != "banana_clump": failures.append("Production banana still uses woody route")
	var infected: Dictionary = core.generate(core.definitions_by_id["infected_trees"],{"seed":5,"quality":1,"params":{"infection":.35}})
	var host_meta: Dictionary = infected.get("metadata",{})
	if host_meta.get("host_prop_id") != "tree_oak" or host_meta.get("seeded_growth_class") != "young" or host_meta.get("effective_leaf_shape") != "leaf_oak" or not is_equal_approx(float(host_meta.get("effective_leaf_size_m",0)),.11): failures.append("Infection host route restored legacy tree defaults")
	if int(host_meta.get("components_before_compaction",{}).get("leaf_lobed",0))>0: failures.append("Infection host generated legacy lobed leaf")
	var f:=FileAccess.open("res://studio_sources/PredatorIsleEnvironmentGenerator/reports/tree_repair_096/species_pipeline_tests.json",FileAccess.WRITE)
	f.store_string(JSON.stringify({"passed":failures.is_empty(),"failures":failures,"rows":rows,"note":"Production dispatch and seeded geometry check; still not visual/native-GPU acceptance."},"\t"))
	print("TREE_SPECIES_PIPELINE_TESTS ",JSON.stringify(failures))
	quit(0 if failures.is_empty() else 1)
