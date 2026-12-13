extends SceneTree
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd")
var errors=[];var count=0
func _init():call_deferred("run")
func run():
 for family in ["spear_staff","container","backpack_bag","axe"]:
  var cfg=R.default_config(family)
  if cfg.is_empty():continue
  for key in cfg.components:
   for invalid in ["false",0,1,[],{},null]:
    var bad=cfg.duplicate(true);bad.components[key].enabled=invalid;count+=1
    var result=G.validate(bad)
    if result.get("valid",true) or result.get("errors",[]).is_empty():errors.append([family,key,"bad enabled accepted",invalid])
    if not G.normalize(bad).is_empty():errors.append([family,key,"malformed normalized"])
  for key in cfg.attachments:
   for invalid in ["false",1,[],null]:
    var bad=cfg.duplicate(true);bad.attachments[key]={"enabled":invalid};count+=1
    if G.validate(bad).get("valid",true):errors.append([family,key,"bad attachment enabled accepted"])
 var cfg=R.default_config("axe");var key=cfg.components.keys()[0];cfg.components[key]={"enabled":true}
 if G.validate(cfg).get("valid",true):errors.append("Missing component material accepted")
 FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/schema3_malformed_state.json",FileAccess.WRITE).store_string(JSON.stringify({"cases":count,"errors":errors},"\t"));print("SCHEMA3_MALFORMED_STATE ",count," ",errors);quit(0 if errors.is_empty() else 1)
