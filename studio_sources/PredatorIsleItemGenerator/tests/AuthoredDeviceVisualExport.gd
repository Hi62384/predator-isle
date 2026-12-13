extends SceneTree
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const G=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd")
const IO=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemIO.gd")
var errors=[];var rows=[]
func _init():call_deferred("run")
func run():
 DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path("res://studio_sources/PredatorIsleItemGenerator/reports/revision/device_exports"))
 for family in ["powered_light","electronic_crystal_device"]:
  for profile in R.profiles(family):
   var cfg=R.default_config(family,str(profile.id))
   for attachment in profile.attachments:
    if attachment.available:cfg.attachments[attachment.id]=true
   var result=G.generate(cfg)
   if result.root==null:errors.append([family,profile.id,result.validation.errors]);continue
   var path="res://studio_sources/PredatorIsleItemGenerator/reports/revision/device_exports/"+str(profile.id)+".glb"
   var exported=IO.export_item(result,path)
   if not exported.get("ok",false):errors.append([profile.id,exported])
   rows.append({"profile":profile.id,"triangles":result.triangles,"path":path,"config":cfg});result.root.free()
 G.clear_cache();FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/device_public_export.json",FileAccess.WRITE).store_string(JSON.stringify({"rows":rows,"errors":errors},"\t"));print("DEVICE_PUBLIC_EXPORT ",rows.size(),errors);quit(0 if errors.is_empty() else 1)
