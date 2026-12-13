extends SceneTree
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd")
var errors=[]
func _init():call_deferred("run")
func run():
 var rows=[]
 for family in R.all():
  if family.kind!="equipment":continue
  for profile in R.profiles(family.id):
   var cfg=R.default_config(family.id,profile.id);var validation=G.validate(cfg)
   var row={"family":family.id,"profile":profile.id,"available":profile.available,"visual_approval":false}
   if not validation.valid:errors.append([family.id,profile.id,validation.errors]);rows.append(row);continue
   if not profile.available:row.status="registered_unavailable";rows.append(row);continue
   var generated=G.generate(cfg);row.status=generated.status;row.triangles=generated.triangles;row.generation_ms=generated.generation_ms
   if generated.root==null or generated.status!="ready" or not numeric_finite(generated.stats):errors.append([family.id,profile.id,generated.status,generated.validation])
   if generated.root!=null:generated.root.free()
   rows.append(row)
   await process_frame
 var file=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/available_family_profiles.json",FileAccess.WRITE);file.store_string(JSON.stringify({"rows":rows,"errors":errors},"\t"))
 print("AVAILABLE_FAMILY_PROFILES ",rows.size()," errors ",errors)
 quit(0 if errors.is_empty() else 1)

func numeric_finite(value:Variant)->bool:
 if value is float:return is_finite(value)
 if value is Dictionary:
  for key in value:
   if not numeric_finite(value[key]):return false
 elif value is Array:
  for item in value:
   if not numeric_finite(item):return false
 return true
