extends SceneTree
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd")
const IO=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemIO.gd")
func _init():call_deferred("run")
func run():
 var errors=[];var records=[]
 for profile in ["armor","anvil"]:
  var result=G.generate(R.default_config("crafting_station",profile))
  if result.get("root")==null:errors.append([profile,result.get("validation")]);continue
  var exported=IO.export_item(result,"res://studio_sources/PredatorIsleItemGenerator/reports/revision/construction_exports/"+profile+".glb")
  if not exported.get("ok",false):errors.append([profile,exported])
  records.append({"profile":profile,"triangles":result.get("triangles"),"export":exported});result.root.free()
 var f=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/station_contact_repair_exports.json",FileAccess.WRITE);f.store_string(JSON.stringify({"records":records,"errors":errors},"  "));f.close()
 print("STATION_CONTACT_EXPORTS ",records.size()," errors ",errors);quit(0 if errors.is_empty() else 1)
