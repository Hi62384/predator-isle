extends SceneTree
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd")
func _init():call_deferred("run")
func run():
 var failures:Array=[];var report:Array=[]
 for id in ["axe","club","improvised_melee_weapon","knife","shovel","hoe","sickle"]:
  for seed_value in [4,731]:
   var cfg=R.default_config(id);cfg.seed=seed_value
   var result=G.generate(cfg)
   if result.root==null or result.triangles<=0 or not result.validation.valid:failures.append({"id":id,"errors":result.validation.errors})
   else:
    report.append({"id":id,"seed":seed_value,"triangles":result.triangles,"ms":result.generation_ms,"mass":result.stats.mass_kg});result.root.free()
 for id in ["hatchet","mining_hammer","sawed_off_double_barrel"]:
  var result=G.generate({"blueprint_id":id,"generator_version":"0.1.0"})
  if result.root!=null or not str(result.validation.errors).contains("removed"):failures.append({"removed_id":id,"failed_clear_error":true})
 var f=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/smoke.json",FileAccess.WRITE);f.store_string(JSON.stringify({"items":report,"failures":failures},"\t"));print("REVISION_SMOKE ",report.size()," failures ",failures);quit(0 if failures.is_empty() else 1)
