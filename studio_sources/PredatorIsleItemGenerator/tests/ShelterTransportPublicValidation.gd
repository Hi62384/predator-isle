extends SceneTree
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd")
func _init():call_deferred("run")
func run():
 var errors=[];var checks=0
 for family in ["shelter","bedroll","raft_watercraft"]:
  for profile in R.profiles(family):
   var cfg=R.default_config(family,str(profile.id));var v=G.validate(cfg);checks+=1
   if not v.valid:errors.append([family,profile.id,"default",v.errors])
   for component in profile.components:
    if not component.get("available",true) or component.has("material_source"):continue
    for mid in component.materials:
     var c=cfg.duplicate(true);c.components[component.id].material_id=mid
     v=G.validate(c);checks+=1
     if not v.valid:errors.append([profile.id,component.id,mid,v.errors])
 var file=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/shelter_transport_public_validation.json",FileAccess.WRITE);file.store_string(JSON.stringify({"checks":checks,"errors":errors},"\t"))
 print("SHELTER_TRANSPORT_PUBLIC_VALIDATION ",checks," errors ",errors);quit(0 if errors.is_empty() else 1)
