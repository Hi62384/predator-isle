extends SceneTree
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd")
func _init():
 var failures:Array=[]
 var old=R.default_config("axe");old.generator_version="0.1.0";old.parameters.length=1.6;old.parameters.curvature=.08
 var val=G.validate(old);var normalized=G.normalize(old)
 if not val.valid or val.warnings.size()<2 or normalized.parameters.length>1.05 or normalized.parameters.curvature>.035 or normalized.generator_version!="0.2.0":failures.append("legacy axe migration")
 for id in ["hatchet","mining_hammer","sawed_off_double_barrel","snowshoes","portable_receiver"]:
  var result=G.validate({"blueprint_id":id,"generator_version":"0.1.0"})
  if result.valid or not str(result.errors).contains("removed"):failures.append("retired "+id)
 var unknown=R.default_config("axe");unknown.generator_version="99";if G.validate(unknown).valid:failures.append("unknown version accepted")
 if R.all().size()!=154:failures.append("curation count")
 print("MIGRATION_FAILURES ",failures);quit(0 if failures.is_empty() else 1)
