extends SceneTree
## Actual canonical runtime pipeline, including calibrated metric material finish.
const R=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/BlueprintRegistry.gd")
const I=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/ItemGenerator.gd")
const Export=preload("res://studio_sources/PredatorIsleItemGenerator/scripts/core/MeshExporter.gd")
func _init():call_deferred("run")
func run():
 DirAccess.make_dir_recursive_absolute("res://studio_sources/PredatorIsleItemGenerator/reports/revision/archery_exports")
 var manifest=[]
 for family in ["traditional_bow","traditional_crossbow","compound_bow","compound_crossbow"]:
  for profile in R.profiles(family):
   if profile.id not in ["recurve","asymmetric","historical","hunting"]:continue
   for equipped in [false,true]:
    var cfg=R.default_config(family,profile.id);cfg.quality=.9;cfg.condition=.92
    if equipped:
     if cfg.components.has("lever_reload"):cfg.components.lever_reload.enabled=true
     for a in profile.attachments:
      if not a.get("available",false):continue
      var settings={}
      for spec in a.get("parameters",[]):settings[spec.id]=spec.default
      cfg.attachments[a.id]={"enabled":true,"socket_id":a.socket_id,"parameters":settings}
    var generated=I.generate(cfg)
    if generated.root==null:push_error(str(generated.validation));quit(1);return
    var path="res://studio_sources/PredatorIsleItemGenerator/reports/revision/archery_exports/"+family+"_"+profile.id+("_equipped" if equipped else "")+".glb"
    var result=Export.export_mesh(generated.root,path);generated.root.free()
    if result.has("error"):push_error(str(result));quit(1);return
    manifest.append({"file":path,"triangles":generated.triangles,"config":generated.config,"stats":generated.stats,"pipeline":"ItemGenerator.generate"})
 var file=FileAccess.open("res://studio_sources/PredatorIsleItemGenerator/reports/revision/archery_exports/runtime_export_manifest.json",FileAccess.WRITE);file.store_string(JSON.stringify(manifest,"\t"))
 print("ARCHERY_CANONICAL_RUNTIME_EXPORT_COMPLETE");quit()
