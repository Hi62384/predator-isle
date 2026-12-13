extends SceneTree
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd")
var errors=[]
var cases=0
func _init():call_deferred("run")
func run():
 for family in R.all():
  for profile in R.profiles(family.id):
   for spec in profile.get("parameters",[]):
    if spec.get("value_type","")!="integer":continue
    var cfg=R.default_config(family.id,profile.id)
    cfg.parameters[spec.id]=float(spec.min)+0.5
    cases+=1
    if G.validate(cfg).valid:errors.append([family.id,profile.id,spec.id,"fraction accepted"])
    cfg.parameters[spec.id]=float(spec.min)
    if not G.validate(cfg).valid:errors.append([family.id,profile.id,spec.id,"integer rejected"])
 var cfg=R.default_config("pickaxe","long_pickaxe")
 if cfg.parameters.has("head_angle"):
  cfg.parameters.head_angle=0.5
  if not G.validate(cfg).valid:errors.append("Continuous angle rejected despite valid half-degree")
 var procedural=R.profiles_for_method("crafting_station","procedural")
 var hybrid=R.profiles_for_method("crafting_station","hybrid")
 if procedural.size()!=2 or hybrid.size()!=5:errors.append(["station method counts",procedural.size(),hybrid.size()])
 for profile in procedural:
  if not profile.id in ["workbench","woodworking"]:errors.append("Wrong procedural station")
 if R.profiles_for_method("axe",str(R.get_blueprint("axe").method)).size()!=R.profiles("axe").size():errors.append("Family method fallback failed")
 FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/schema3_discrete_domains.json",FileAccess.WRITE).store_string(JSON.stringify({"cases":cases,"errors":errors},"\t"))
 print("SCHEMA3_DISCRETE_DOMAINS ",cases," ",errors)
 quit(0 if errors.is_empty() else 1)
