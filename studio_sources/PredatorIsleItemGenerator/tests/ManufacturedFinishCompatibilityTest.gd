extends SceneTree
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd")
var errors=[];var count=0
func _init():call_deferred("run")
func run():
 for family in R.all():
  if family.get("kind")!="firearm" or family.get("method")!="premade":continue
  count+=1;var cfg=R.default_config(family.id);var profile=R.get_profile(family.id,cfg.profile_id)
  for c in profile.components:
   if c.id=="finish" and (c.materials!=["steel"] or c.material_labels.get("steel")!="Original authored finish"):errors.append([family.id,"unsupported generic finish choice"])
  var alternate=cfg.duplicate(true);alternate.components["finish"]={"enabled":true,"material_id":"titanium_alloy"}
  if G.validate(alternate).valid:errors.append([family.id,"unimplemented authored variant accepted"])
  if profile.get("finish_compatibility")!="original_authored_only":errors.append([family.id,"missing fixed finish contract"])
 if count!=42:errors.append(["Expected42manufactured definitions",count])
 FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/manufactured_finish_compatibility.json",FileAccess.WRITE).store_string(JSON.stringify({"models":count,"errors":errors,"note":"Original authored surface identities only; no alloy/mass substitution."},"\t"))
 print("MANUFACTURED_FINISH ",count," errors ",errors);quit(0 if errors.is_empty() else 1)
