extends SceneTree
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd")
const C=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ContactValidator.gd")
const A=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/VisualConsistencyAudit.gd")
var errors=[];var records=[]
func _init():call_deferred("run")
func finite_tree(value)->bool:
 if value is float:return is_finite(value)
 if value is Dictionary:
  for v in value.values():
   if not finite_tree(v):return false
 elif value is Array:
  for v in value:
   if not finite_tree(v):return false
 return true
func run():
 for family in R.all():
  for profile in R.profiles(family.id):
   print("CATALOG_CASE ",family.id,"/",profile.id," memory=",OS.get_static_memory_usage())
   var cfg=R.default_config(family.id,profile.id);var result=G.generate(cfg)
   var row={"family":family.id,"profile":profile.id,"declared_available":profile.get("available",false),"status":result.status,"triangles":result.triangles,"generation_ms":result.generation_ms}
   if profile.get("available",false):
    if result.root==null or result.status!="ready" or result.triangles<=0:errors.append([family.id,profile.id,"available profile failed",result.validation])
    elif not finite_tree(result.get("stats",{})):errors.append([family.id,profile.id,"nonfinite stats"])
    else:
     var contacts=C.validate(result.root)
     if not contacts.passed:errors.append([family.id,profile.id,"contacts",contacts.failures])
     var audit:=A.inspect(result.root)
     row["visual_consistency"]=audit
     row["visual_mesh_cleanup"]=result.root.get_meta("visual_mesh_cleanup",{})
     if not audit.errors.is_empty():errors.append([family.id,profile.id,"invalid visual geometry",audit.errors])
   elif result.root!=null:errors.append([family.id,profile.id,"unavailable profile silently substituted"])
   if result.root!=null:result.root.free()
   records.append(row)
   await process_frame
   await process_frame
 var report={"definitions":R.all().size(),"profiles":records.size(),"records":records,"errors":errors,"scope":"Actual public default generation/absence/contact/finite-stats checks; not visual approval or all material extrema"}
 var f=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/schema3_catalog_generation.json",FileAccess.WRITE);f.store_string(JSON.stringify(report,"\t"))
 print("CATALOG_GENERATION ",records.size()," errors ",errors);quit(0 if errors.is_empty() else 1)
