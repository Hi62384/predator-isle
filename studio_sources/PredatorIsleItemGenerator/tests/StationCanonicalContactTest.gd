extends SceneTree
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd")
const IO=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemIO.gd")
var errors=[]
func _init():call_deferred("run")
func run():
 for id in ["sewing","armor","anvil","forge","processing"]:
  var cfg=R.default_config("crafting_station",id);var result=G.generate(cfg)
  if result.root==null:errors.append([id,result.status]);continue
  if id=="sewing":
   for n in result.root.find_children("*","MeshInstance3D",true,false):
    if "Shelf" in str(n.name):errors.append([id,str(n.name),"shelf obstructs fixed treadle"])
  var exported=IO.export_item(result,"res://studio_sources/PredatorIsleItemGenerator/reports/revision/construction_exports/"+id+".glb")
  if not exported.get("ok",false):errors.append([id,"canonical export",exported])
  result.root.free()
 G.clear_cache();await process_frame
 FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/station_canonical_contacts.json",FileAccess.WRITE).store_string(JSON.stringify({"profiles":5,"errors":errors,"scope":"Canonical schema defaults; sewing hard-excludes shelf even when omitted from backend config; current exact five GLB exports"},"  "))
 print("STATION_CANONICAL_CONTACTS ",errors);quit(0 if errors.is_empty() else 1)
