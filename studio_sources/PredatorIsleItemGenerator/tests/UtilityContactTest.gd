extends SceneTree
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const U=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/equipment/UtilityToolProfiles.gd")
var failures:Array=[]
const C=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ContactValidator.gd")
var checks:=0
func _init():call_deferred("run")
func run():
	for id in ["pickaxe","mining_hammer","shovel","hoe","sickle","scythe","hand_saw","chisel"]:
		var bp=R.get_blueprint(id);var base=R.default_config(id);var variants:Array=[base]
		for param in bp.parameters:
			for extremum in ["min","max"]:
				var cfg=base.duplicate(true);cfg.parameters[param.id]=param[extremum];variants.append(cfg)
		for extreme in ["min","max"]:
			var combined=base.duplicate(true)
			for param in bp.parameters:combined.parameters[param.id]=param[extreme]
			variants.append(combined)
		var lod_variants=variants.duplicate(true)
		for variant in lod_variants:
			for level in [0,2]:
				var changed=variant.duplicate(true);changed.lod=level;variants.append(changed)
		for cfg in variants:
			var root=U.generate(bp,cfg)
			var actual=C.validate(root);checks+=actual.checked
			for error in actual.failures:failures.append([id,error,cfg.parameters])
			for pair in root.get_meta("intended_connections",[]):
				checks+=1;var a=root.get_node_or_null(pair[0]);var b=root.get_node_or_null(pair[1])
				if a==null or b==null:failures.append([id,"missing",pair]);continue
				var aa:AABB=a.transform*a.mesh.get_aabb();var bb:AABB=b.transform*b.mesh.get_aabb()
				if not aa.grow(.0005).intersects(bb):failures.append([id,"separated contact bounds",pair,cfg.parameters])
			root.free()
	var report={"checks":checks,"failures":failures,"scope":"Conservative transformed mesh contact volumes, all per-parameter extrema. Not a watertight union or mechanical validation."}
	var f=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/utility_contacts.json",FileAccess.WRITE);f.store_string(JSON.stringify(report,"\t"));print(report);quit(0 if failures.is_empty() else 1)
