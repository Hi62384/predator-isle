extends SceneTree
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd")
const B=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ProfileBackendRegistry.gd")
var errors=[];var models=0;var materials=0
func _init():call_deferred("run")
func run():
 for family in R.all():
  if family.get("kind")!="firearm" or not family.get("geometry_available",false):continue
  var result=G.generate(R.default_config(family.id))
  if result.root==null:errors.append([family.id,"No available model"]);continue
  models+=1
  for node in result.root.find_children("*","MeshInstance3D",true,false):
   for surface in node.mesh.get_surface_count():
    var material=node.get_active_material(surface)
    if material is BaseMaterial3D:
     materials+=1
     if material.cull_mode!=BaseMaterial3D.CULL_BACK:errors.append([family.id,node.name,"Runtime culling disabled"])
  result.root.free();await process_frame;await process_frame
 if models!=34:errors.append(["Model count",models])
 FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/firearm_runtime_culling.json",FileAccess.WRITE).store_string(JSON.stringify({"models":models,"materials":materials,"errors":errors,"scope":"Runtime material copies only; not a replacement for source geometry integrity or art approval."},"\t"))
 print("FIREARM_RUNTIME_CULLING ",models," models ",materials," materials errors ",errors);quit(0 if errors.is_empty() else 1)
