extends SceneTree
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd")
var errors=[]
func _init():call_deferred("run")
func run():
 R.all();var saved=R._profiles.powered_light.duplicate(true)
 for profile in R._profiles.powered_light:
  if profile.id=="headlamp":profile.required_assets=["res://studio_sources/PredatorIsleItemGenerator/assets/modules/devices/DOES_NOT_EXIST_fixture.glb"]
 if R.get_profile("powered_light","headlamp").get("available",true):errors.append("Missing exact asset declared available")
 if not R.get_profile("powered_light","flashlight").get("available",false):errors.append("Unrelated available light disabled")
 var out=G.generate(R.default_config("powered_light","headlamp"))
 if out.root!=null or out.status!="missing_asset":errors.append("Missing profile substituted or misclassified")
 R._profiles.powered_light=saved;G.clear_cache()
 var report={"passed":errors.is_empty(),"errors":errors};FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/profile_asset_isolation_test.json",FileAccess.WRITE).store_string(JSON.stringify(report,"\t"));print(report);quit(0 if errors.is_empty() else 1)
