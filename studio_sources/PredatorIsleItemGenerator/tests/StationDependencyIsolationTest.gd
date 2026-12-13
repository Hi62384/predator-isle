extends SceneTree
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd")
var errors=[]
func _init():call_deferred("run")
func run():
 R.all();var saved=R._profiles.crafting_station.duplicate(true)
 for id in ["sewing","armor","anvil","forge","processing"]:
  R._profiles.crafting_station=saved.duplicate(true)
  var cfg=R.default_config("crafting_station",id)
  var warm=G.generate(cfg)
  if warm.root==null:errors.append([id,"warm missing"])
  if warm.root!=null:warm.root.free()
  for p in R._profiles.crafting_station:
   if p.id==id:p.required_assets=["res://studio_sources/PredatorIsleItemGenerator/assets/modules/stations/DOES_NOT_EXIST_"+id+".glb"]
  var result=G.generate(cfg)
  if result.root!=null or result.status!="missing_asset":errors.append([id,"missing profile dependency did not block cached model",result.status])
  if result.root!=null:result.root.free()
  var unaffected=G.generate(R.default_config("crafting_station","workbench"))
  if unaffected.root==null:errors.append([id,"unrelated workbench hidden"])
  if unaffected.root!=null:unaffected.root.free()
 R._profiles.crafting_station=saved.duplicate(true)
 for p in R._profiles.crafting_station:
  if p.id=="processing":
   for c in p.components:
    if c.id=="collection_tray":c.required_assets=["res://studio_sources/PredatorIsleItemGenerator/assets/modules/stations/DOES_NOT_EXIST_optional_tray.glb"]
 var cfg=R.default_config("crafting_station","processing");cfg.components.collection_tray.enabled=false
 var result=G.generate(cfg)
 if result.root==null:errors.append("Missing disabled tray hides bare processing station")
 if result.root!=null:result.root.free()
 cfg.components.collection_tray.enabled=true;result=G.generate(cfg)
 if result.root!=null or result.status!="missing_asset":errors.append("Missing selected tray silently substituted")
 if result.root!=null:result.root.free()
 R._profiles.crafting_station=saved;G.clear_cache();await process_frame
 FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/station_dependency_isolation.json",FileAccess.WRITE).store_string(JSON.stringify({"errors":errors,"scope":"5 absent required modules +unrelated profile isolation +optional tray selected/off; in-memory registry fixtures, no assets renamed"},"  "))
 print("STATION_DEPENDENCY_ISOLATION ",errors);quit(0 if errors.is_empty() else 1)
