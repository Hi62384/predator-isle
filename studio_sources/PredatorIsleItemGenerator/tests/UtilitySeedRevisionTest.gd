extends "res://studio_sources/PredatorIsleItemGenerator/tests/UtilityMaterialRevisionTest.gd"
func run()->void:
	var metrics:Array=[]
	for id in ["pickaxe","hammer_weapon","shovel","hoe","sickle","hand_saw","chisel"]:
		var baseline:Dictionary={};var movement:=0.0;var digests:Dictionary={}
		for seed_value in [1,42,731,1234]:
			var c=R.default_config(id);c.seed=seed_value;c.materials.handle="steel"
			var first=U.generate(R.get_blueprint(id),c);var second=U.generate(R.get_blueprint(id),c)
			if digest(first)!=digest(second):failures.append(id+" nondeterminism")
			digests[digest(first)]=true;var shape=positions(first)
			if baseline.is_empty():baseline=shape
			else:movement=maxf(movement,displacement(baseline,shape))
			first.free();second.free()
		if digests.size()<3 or movement<.001:failures.append(id+" no meaningful vertex movement")
		metrics.append({"id":id,"distinct_meshes":digests.size(),"max_matched_vertex_change_m":movement})
	var f=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/utility_seed_revision.json",FileAccess.WRITE);f.store_string(JSON.stringify({"metrics":metrics,"failures":failures},"\t"));print("UTILITY_SEED_REVISION ",metrics," failures ",failures);quit(0 if failures.is_empty() else 1)
