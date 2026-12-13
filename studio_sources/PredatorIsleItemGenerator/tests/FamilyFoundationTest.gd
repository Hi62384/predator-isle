extends SceneTree
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd")
var errors=[]
func _init():call_deferred("run")
func run():
 var families=0;var guns=0
 for b in R.all():
  if b.kind=="equipment":families+=1
  else:guns+=1
  var cfg=R.default_config(b.id)
  var check=G.validate(cfg)
  if not check.valid:errors.append([b.id,check.errors])
 if families!=32 or guns!=48:errors.append(["count",families,guns])
 for id in ["blade_weapon","axe","pickaxe","hammer_club","digging_tool","barrett_m82"]:
  var cfg=R.default_config(id);var result=G.generate(cfg)
  if id=="barrett_m82":
   if result.root!=null or result.status!="missing_asset":errors.append("missingmodel substitution")
  elif result.root==null:errors.append([id,"generation",result.validation])
  if result.root!=null:result.root.free()
 var bad=R.default_config("axe");bad.parameters.length=INF
 if G.validate(bad).valid:errors.append("nonfinite accepted")
 for id in ["mining_hammer","sawed_off_double_barrel"]:
  if G.validate({"blueprint_id":id,"generator_version":"0.2.0"}).valid:errors.append("removed accepted")
 var json_cfg=JSON.parse_string(JSON.stringify(R.default_config("axe")))
 if not G.validate(json_cfg).valid:errors.append("JSON numeric schema roundtrip rejected")
 for version in [3.5,"3",true,-1,4]:
  var invalid=R.default_config("axe");invalid.schema_version=version
  if G.validate(invalid).valid:errors.append(["invalid version accepted",version])
 for key in ["components","parameters","attachments","body","appearance","materials"]:
  for value in [[],false,"bad",2]:
   var invalid=R.default_config("axe");invalid[key]=value
   if G.validate(invalid).valid:errors.append(["malformed container accepted",key,value])
 for id in ["round_shield","armor_metal_plated"]:
  var migrated=G.normalize({"blueprint_id":id})
  var expected="round" if id=="round_shield" else "steel"
  if migrated.get("profile_id")!=expected:errors.append(["migration mismatch",id,migrated])
 if not R.get_blueprint("building_module").get("supports_static_collision",false):errors.append("collision capability missing")
 var f=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/family_foundation.json",FileAccess.WRITE);f.store_string(JSON.stringify({"families":families,"firearms":guns,"errors":errors},"\t"))
 print("FAMILY_FOUNDATION ",families," + ",guns," errors ",errors);quit(0 if errors.is_empty() else 1)
